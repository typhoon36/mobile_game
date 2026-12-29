// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // Action 대리자 도구입니다.
using System.Collections;           // 코루틴(피격 플래시용)에 필요합니다.
using System.Collections.Generic;   // Dictionary(사전), List(목록) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.SceneManagement;  // 씬 언로드 시 활성 VFX 를 자동 반납하는 도구입니다.

// [23단계 풀링 고도화] 전투 파티클 이펙트, 카메라 흔들림, 피격 플래시를 전담하는 싱글톤입니다.
// 프리팹 VFX, 폴백 Burst 파티클, 원형 파동(VfxFade)을 모두 SimpleObjectPool 로 재사용하여
// 전투 중 Instantiate/Destroy 및 프레임 루프 내 GC 스파이크를 차단합니다.
public class BattleVFXManager : MonoBehaviour
{
    public static BattleVFXManager Instance { get; private set; } // 게임 전체에서 딱 하나만 존재합니다.

    // ===== 켜고 끄는 설정 =====
    [Header("전체 설정")]
    [SerializeField] private bool enableVfx = true;       // 끄면 파티클이 나오지 않습니다.
    [SerializeField] private bool enableShake = true;     // 끄면 카메라가 흔들리지 않습니다.
    [SerializeField] private bool enableHitFlash = true;  // 끄면 피격 플래시가 없습니다.

    // ===== 파티클 프리팹 슬롯 (비워 두면 코드가 기본 이펙트를 풀링해 만듭니다) =====
    [Header("파티클 프리팹 (비워 두면 풀링된 기본 이펙트)")]
    [SerializeField] private GameObject muzzleFlashPrefab;        // 투사체 발사 불꽃입니다.
    [SerializeField] private GameObject hitImpactPrefab;          // 투사체 소멸/적중 스파크입니다.
    [SerializeField] private GameObject explosionPrefab;          // 캡슐/드론 폭발입니다.
    [SerializeField] private GameObject meteorImpactPrefab;       // 유성 폭발입니다.
    [SerializeField] private GameObject bossEnragePrefab;         // 보스 광폭화 오라입니다.
    [SerializeField] private GameObject bossMuzzlePrefab;         // 보스 에너지탄 발사 불꽃입니다.
    [SerializeField] private GameObject bossChargeImpactPrefab;   // 보스 돌진 종료 충격파/폭발입니다.
    [SerializeField] private GameObject gemCollectPrefab;         // 보석 획득 반짝임입니다.
    [SerializeField] private GameObject levelUpPrefab;            // 레벨업 빛기둥입니다.
    [SerializeField] private float defaultPrefabLifetime = 3f;    // 프리팹의 재생 시간을 알 수 없을 때 회수하는 시간(초)입니다.

    // ===== [23단계] VFX 오브젝트 풀 크기 설정 =====
    [Header("VFX 오브젝트 풀 설정 (23단계)")]
    [SerializeField] private int fallbackBurstPrewarm = 16;       // 폴백 파티클 사전 생성 개수입니다.
    [SerializeField] private int fallbackBurstMaxSize = 48;       // 폴백 파티클 최대 보관 개수입니다.
    [SerializeField] private int fallbackRingPrewarm = 8;         // 원형 파동/빛기둥 사전 생성 개수입니다.
    [SerializeField] private int fallbackRingMaxSize = 24;        // 원형 파동/빛기둥 최대 보관 개수입니다.
    [SerializeField] private int prefabVfxMaxSize = 32;           // 프리팹 1종당 최대 보관 개수입니다.

    // ===== 카메라 셰이크 설정 =====
    [Header("카메라 셰이크")]
    [SerializeField] private float maxShakeAmplitude = 0.9f;  // 최대 흔들림 크기(m)입니다.
    [SerializeField] private float shakeFrequency = 22f;      // 흔들리는 빠르기입니다.
    [SerializeField] private float traumaDecayPerSecond = 1.8f; // 흔들림이 가라앉는 속도입니다. (클수록 빨리 멈춤)
    [SerializeField] private float strongShakeRadius = 8f;    // 이 거리 안의 폭발은 강하게 흔듭니다.
    [SerializeField] private float selfHitTrauma = 0.25f;     // 내가 맞았을 때의 약한 흔들림 세기입니다.

    // ===== 피격 플래시 설정 =====
    [Header("피격 플래시")]
    [SerializeField] private float flashDuration = 0.1f;      // 반짝이는 시간(초)입니다.
    [SerializeField] private float flashStrength = 0.75f;     // 색이 얼마나 진해지는지입니다. (0~1)

    // ===== 풀링 래퍼 및 Zero-GC 활성 추적 구조체 =====
    private sealed class PooledPrefabVfx
    {
        public GameObject go;
        public GameObject prefabKey;
        public ParticleSystem[] particles;
        public TrailRenderer[] trails;
        public Vector3 originalScale;
        public float cachedLifetime;
    }

    private sealed class PooledBurstVfx
    {
        public GameObject go;
        public ParticleSystem ps;
        public ParticleSystemRenderer psr;
    }

    private struct ActivePrefabEntry
    {
        public PooledPrefabVfx item;
        public float releaseTime;
    }

    private struct ActiveBurstEntry
    {
        public PooledBurstVfx item;
        public float releaseTime;
    }

    // ===== 내부 변수 =====
    private float trauma = 0f;                                // 지금 쌓여 있는 흔들림 양입니다. (0~1)
    private float noiseSeed = 0f;                             // 흔들림 무작위 값의 씨앗입니다.
    private Material particleMat;                             // 폴백 파티클에 공용으로 쓰는 머티리얼입니다.
    private Texture2D softDot;                                // 둥근 점 모양 텍스처입니다.
    private Gradient cachedFadeGradient;                      // 폴백 파티클 공용 페이드 그라데이션입니다. (1회 할당)
    private ParticleSystem.MinMaxCurve cachedSizeDecayCurve;  // 폴백 파티클 공용 크기 감소 커브입니다. (1회 할당)
    private readonly ParticleSystem.Burst[] reusableBurstArray = new ParticleSystem.Burst[1]; // 매 버스트 재사용 배열 (GC 0)

    private Transform vfxPoolRoot;                            // 비활성·활성 풀링 VFX 를 깔끔하게 묶는 부모입니다.
    private readonly Dictionary<GameObject, SimpleObjectPool<PooledPrefabVfx>> prefabPools = new Dictionary<GameObject, SimpleObjectPool<PooledPrefabVfx>>();
    private SimpleObjectPool<PooledBurstVfx> fallbackBurstPool;
    private SimpleObjectPool<VfxFade> fallbackRingPool;
    private Action<VfxFade> returnRingDelegate;               // 매번 람다 클로저를 만들지 않도록 1회 캐싱한 반납 콜백입니다.

    private readonly List<ActivePrefabEntry> activePrefabs = new List<ActivePrefabEntry>(32);
    private readonly List<ActiveBurstEntry> activeBursts = new List<ActiveBurstEntry>(32);
    private readonly List<VfxFade> activeRings = new List<VfxFade>(16);

    private readonly Dictionary<string, float> lastPlay = new Dictionary<string, float>(); // 이펙트 종류별 마지막 재생 시각입니다.
    private readonly Dictionary<EntityId, float> flashEnd = new Dictionary<EntityId, float>(); // 플래시 중인 오브젝트의 끝 시각입니다.

    public Vector3 ShakeOffset { get; private set; }          // ArenaManager 가 카메라 위치에 더하는 흔들림 값입니다.

    // ===== 초기화 =====
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; } // 이미 있으면 중복이니 없앱니다.
        Instance = this;                         // 내가 유일한 담당자입니다.
        DontDestroyOnLoad(gameObject);           // 씬이 바뀌어도 사라지지 않게 합니다.
        noiseSeed = UnityEngine.Random.Range(0f, 100f); // 흔들림 무작위 씨앗을 정합니다.

        InitializeSharedCurves();
        InitializePools();
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (Instance == this) Instance = null;   // 사라질 때 등록을 지웁니다.

        ReleaseAllActiveVfx();
        foreach (KeyValuePair<GameObject, SimpleObjectPool<PooledPrefabVfx>> pair in prefabPools)
        {
            if (pair.Value != null) pair.Value.Clear();
        }
        prefabPools.Clear();
        if (fallbackBurstPool != null) { fallbackBurstPool.Clear(); fallbackBurstPool = null; }
        if (fallbackRingPool != null) { fallbackRingPool.Clear(); fallbackRingPool = null; }

        if (particleMat != null) { Destroy(particleMat); particleMat = null; }
        if (softDot != null) { Destroy(softDot); softDot = null; }
    }

    private void OnSceneUnloaded(Scene unloadedScene)
    {
        // 씬 전환 시 화면에 남아 있던 전투 이펙트를 즉시 풀로 회수합니다.
        ReleaseAllActiveVfx();
    }

    private void InitializeSharedCurves()
    {
        cachedFadeGradient = new Gradient();
        cachedFadeGradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        cachedSizeDecayCurve = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
    }

    private void InitializePools()
    {
        GameObject rootGo = new GameObject("VfxPoolRoot");
        rootGo.transform.SetParent(transform, false);
        vfxPoolRoot = rootGo.transform;

        returnRingDelegate = ReturnRingToPool;

        fallbackBurstPool = new SimpleObjectPool<PooledBurstVfx>(
            createFunc: CreateFallbackBurstInstance,
            destroyFunc: DestroyFallbackBurstInstance,
            maxCapacity: Mathf.Max(8, fallbackBurstMaxSize),
            initialCapacity: Mathf.Max(4, fallbackBurstPrewarm)
        );
        fallbackBurstPool.Prewarm(fallbackBurstPrewarm);

        fallbackRingPool = new SimpleObjectPool<VfxFade>(
            createFunc: CreateFallbackRingInstance,
            destroyFunc: DestroyFallbackRingInstance,
            maxCapacity: Mathf.Max(4, fallbackRingMaxSize),
            initialCapacity: Mathf.Max(2, fallbackRingPrewarm)
        );
        fallbackRingPool.Prewarm(fallbackRingPrewarm);

        // Inspector 에 연결된 프리팹들은 시작 시 소량 Prewarm 해 전투 첫 발사 스파이크를 방지합니다.
        PrewarmPrefabPool(muzzleFlashPrefab, 8);
        PrewarmPrefabPool(hitImpactPrefab, 8);
        PrewarmPrefabPool(bossMuzzlePrefab, 6);
        PrewarmPrefabPool(gemCollectPrefab, 6);
        PrewarmPrefabPool(explosionPrefab, 4);
        PrewarmPrefabPool(meteorImpactPrefab, 3);
        PrewarmPrefabPool(bossEnragePrefab, 2);
        PrewarmPrefabPool(bossChargeImpactPrefab, 2);
        PrewarmPrefabPool(levelUpPrefab, 2);
    }

    // 없으면 새로 만들어 주는 도우미입니다. (씬에 배치해 두지 않았을 때 NetworkManager 가 부릅니다)
    public static void Ensure()
    {
        if (Instance != null) return;                                  // 이미 있으면 끝입니다.
        new GameObject("BattleVFXManager").AddComponent<BattleVFXManager>(); // 빈 오브젝트에 붙여 만듭니다.
    }

    // ===== 다른 스크립트가 부르는 정적 도우미들 (매니저가 없어도 안전합니다) =====
    public static void Muzzle(Vector3 p) { if (Instance != null) Instance.PlayMuzzle(p); }
    public static void Impact(Vector3 p) { if (Instance != null) Instance.PlayImpact(p); }
    public static void Explosion(Vector3 p, float r) { if (Instance != null) Instance.PlayExplosion(p, r); }
    public static void Meteor(Vector3 p, float r) { if (Instance != null) Instance.PlayMeteor(p, r); }
    public static void Enrage(Vector3 p, float r) { if (Instance != null) Instance.PlayEnrage(p, r); }
    public static void BossMuzzle(Vector3 p) { if (Instance != null) Instance.PlayBossMuzzle(p); }
    public static void BossChargeImpact(Vector3 p, float r) { if (Instance != null) Instance.PlayBossChargeImpact(p, r); }
    public static void GemCollect(Vector3 p) { if (Instance != null) Instance.PlayGemCollect(p); }
    public static void LevelUp(Vector3 p) { if (Instance != null) Instance.PlayLevelUp(p); }
    public static void ShakeSelf() { if (Instance != null) Instance.AddTrauma(Instance.selfHitTrauma); }
    public static void ShakeNear(Vector3 p) { if (Instance != null) Instance.ShakeByDistance(p); }
    public static void Flash(GameObject go, Color c) { if (Instance != null) Instance.FlashRenderers(go, c); }
    public static void ResetShake() { if (Instance != null) { Instance.trauma = 0f; Instance.ShakeOffset = Vector3.zero; } }
    public static void ClearActiveVfx() { if (Instance != null) Instance.ReleaseAllActiveVfx(); }

    // ===== Update: 카메라 셰이크 + Zero-GC 활성 VFX 수명 만료 회수 =====
    private void Update()
    {
        float now = Time.time;

        // 1) 수명이 끝난 프리팹 VFX 를 풀로 반납합니다. (역순 스캔, GC 0)
        for (int i = activePrefabs.Count - 1; i >= 0; i--)
        {
            if (now >= activePrefabs[i].releaseTime)
            {
                PooledPrefabVfx item = activePrefabs[i].item;
                int last = activePrefabs.Count - 1;
                activePrefabs[i] = activePrefabs[last];
                activePrefabs.RemoveAt(last);
                ReleasePrefabVfx(item);
            }
        }

        // 2) 수명이 끝난 폴백 파티클을 풀로 반납합니다. (역순 스캔, GC 0)
        for (int i = activeBursts.Count - 1; i >= 0; i--)
        {
            if (now >= activeBursts[i].releaseTime)
            {
                PooledBurstVfx item = activeBursts[i].item;
                int last = activeBursts.Count - 1;
                activeBursts[i] = activeBursts[last];
                activeBursts.RemoveAt(last);
                ReleaseFallbackBurst(item);
            }
        }

        // 3) 카메라 셰이크 갱신
        if (trauma <= 0f) { ShakeOffset = Vector3.zero; return; }       // 흔들림이 없으면 0 입니다.
        trauma = Mathf.Max(0f, trauma - traumaDecayPerSecond * Time.deltaTime); // 시간이 갈수록 가라앉습니다.
        float amp = maxShakeAmplitude * trauma * trauma;                // 세기는 제곱으로 줄어 끝이 부드럽습니다.
        float t = now * shakeFrequency;                                 // 흔들림의 시간 축입니다.
        ShakeOffset = new Vector3(Noise(t, 0f), Noise(t, 10f) * 0.5f, Noise(t, 20f)) * amp; // 세 방향으로 불규칙하게 흔듭니다.
    }

    // 모든 활성 이펙트를 즉시 중지·초기화하고 각 풀로 회수합니다.
    private void ReleaseAllActiveVfx()
    {
        for (int i = activePrefabs.Count - 1; i >= 0; i--)
        {
            ReleasePrefabVfx(activePrefabs[i].item);
        }
        activePrefabs.Clear();

        for (int i = activeBursts.Count - 1; i >= 0; i--)
        {
            ReleaseFallbackBurst(activeBursts[i].item);
        }
        activeBursts.Clear();

        for (int i = activeRings.Count - 1; i >= 0; i--)
        {
            VfxFade ring = activeRings[i];
            if (ring != null) ring.ForceReturnToPool();
        }
        activeRings.Clear();
    }

    private float Noise(float t, float offset)
    {
        return (Mathf.PerlinNoise(t, noiseSeed + offset) - 0.5f) * 2f;  // -1 ~ 1 사이의 부드러운 무작위 값입니다.
    }

    private void AddTrauma(float amount)
    {
        if (!enableShake) return;                                       // 꺼져 있으면 무시합니다.
        trauma = Mathf.Clamp01(trauma + amount);                        // 흔들림을 더하되 1 을 넘지 않게 합니다.
    }

    // 내 캐릭터와 폭발 위치의 거리에 따라 흔듭니다. (반경 안에서만, 가까울수록 강하게)
    private void ShakeByDistance(Vector3 pos)
    {
        if (NetworkManager.Instance == null) return;                    // 내 위치를 모르면 흔들지 않습니다.
        Vector3 me = NetworkManager.Instance.MyWorldPosition;           // 내 캐릭터 위치입니다.
        float dx = pos.x - me.x;
        float dz = pos.z - me.z;
        float d = Mathf.Sqrt(dx * dx + dz * dz);                        // 높이를 뺀 거리입니다.
        if (d > strongShakeRadius) return;                              // 너무 멀면 흔들지 않습니다.
        AddTrauma(0.45f + 0.4f * (1f - d / strongShakeRadius));         // 가까울수록 강합니다.
    }

    // ===== 이펙트 재생: 프리팹이 있으면 풀링 프리팹, 없으면 풀링 기본 이펙트입니다 =====
    private bool Allowed(string key, float interval)
    {
        float last;
        if (lastPlay.TryGetValue(key, out last) && Time.time - last < interval) return false; // 방금 재생했다면 건너뜁니다.
        lastPlay[key] = Time.time;                                      // 재생 시각을 기록합니다.
        return true;
    }

    private void PlayMuzzle(Vector3 p)
    {
        if (!enableVfx || !Allowed("muzzle", 0.04f)) return;
        if (SpawnPrefab(muzzleFlashPrefab, p)) return;
        Burst(p, new Color(1f, 0.95f, 0.5f, 1f), new Color(1f, 0.7f, 0.2f, 1f), 10, 3f, 6f, 0.12f, 0.25f, 0.25f, 0f, 0.1f);
    }

    private void PlayImpact(Vector3 p)
    {
        if (!enableVfx || !Allowed("impact", 0.02f)) return;
        if (SpawnPrefab(hitImpactPrefab, p)) return;
        Burst(p, new Color(1f, 0.9f, 0.4f, 1f), new Color(1f, 0.5f, 0.1f, 1f), 14, 2f, 5f, 0.1f, 0.22f, 0.3f, 0.5f, 0.1f);
    }

    private void PlayExplosion(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        if (SpawnPrefab(explosionPrefab, p)) return;
        float k = Mathf.Max(0.5f, radius / 2.5f);
        Burst(p, new Color(1f, 0.25f, 0.1f, 1f), new Color(1f, 0.65f, 0.1f, 1f), 40, 3f * k, 8f * k, 0.4f * k, 0.9f * k, 0.7f, -0.1f, 0.3f);
        Ring(p, 0.5f, radius * 2f, new Color(1f, 0.45f, 0.1f, 0.7f), 0.45f);
    }

    private void PlayMeteor(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        float k = Mathf.Max(0.5f, radius / 3f);
        if (SpawnPrefab(meteorImpactPrefab, p, k)) return;
        Burst(p, new Color(1f, 0.2f, 0.05f, 1f), new Color(1f, 0.8f, 0.2f, 1f), 70, 4f * k, 10f * k, 0.5f * k, 1.2f * k, 0.9f, -0.15f, 0.4f);
        Ring(p, 0.5f, radius * 2f, new Color(1f, 0.35f, 0.05f, 0.8f), 0.5f);
        Ring(p, 0.3f, radius * 3f, new Color(1f, 0.7f, 0.2f, 0.5f), 0.7f);
    }

    private void PlayEnrage(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        if (SpawnPrefab(bossEnragePrefab, p)) return;
        Burst(p, new Color(1f, 0.1f, 0.1f, 1f), new Color(0.7f, 0.05f, 0.4f, 1f), 30, 1.5f, 3.5f, 0.3f, 0.7f, 0.9f, -0.25f, radius);
        Ring(p, radius, radius * 4f, new Color(1f, 0.1f, 0.1f, 0.7f), 0.8f);
    }

    // [19.1] 보스 에너지탄 발사 불꽃입니다.
    private void PlayBossMuzzle(Vector3 p)
    {
        if (!enableVfx || !Allowed("boss_muzzle", 0.04f)) return;
        if (SpawnPrefab(bossMuzzlePrefab, p)) return;
        Burst(p, new Color(1f, 0.15f, 0.45f, 1f), new Color(0.75f, 0.05f, 0.85f, 1f), 16, 3.5f, 7.5f, 0.18f, 0.36f, 0.32f, 0f, 0.25f);
    }

    // [19.1] 보스 돌진 종료 충격파/폭발입니다.
    private void PlayBossChargeImpact(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        float r = Mathf.Max(1.5f, radius);
        float k = Mathf.Max(0.6f, r / 2f);
        if (SpawnPrefab(bossChargeImpactPrefab, p, k)) return;
        Burst(p + Vector3.up * 0.4f, new Color(1f, 0.15f, 0.1f, 1f), new Color(1f, 0.45f, 0.15f, 1f), 60, 4.5f * k, 11f * k, 0.45f * k, 1.0f * k, 0.8f, -0.15f, r * 0.4f);
        Ring(p, r * 0.6f, r * 3.4f, new Color(1f, 0.15f, 0.1f, 0.85f), 0.45f);
        Ring(p, r * 0.4f, r * 4.5f, new Color(0.9f, 0.1f, 0.45f, 0.55f), 0.65f);
    }

    private void PlayGemCollect(Vector3 p)
    {
        if (!enableVfx || !Allowed("gem", 0.03f)) return;
        if (SpawnPrefab(gemCollectPrefab, p)) return;
        Burst(p, new Color(0.4f, 1f, 1f, 1f), new Color(1f, 0.95f, 0.4f, 1f), 14, 1f, 3f, 0.08f, 0.16f, 0.5f, -0.5f, 0.3f);
    }

    private void PlayLevelUp(Vector3 p)
    {
        if (!enableVfx) return;
        Vector3 feet = new Vector3(p.x, 0f, p.z);
        if (SpawnPrefab(levelUpPrefab, feet)) return;

        // 폴백 레벨업 입자 기둥도 fallbackBurstPool 에서 꺼내 재사용합니다.
        PooledBurstVfx colVfx = fallbackBurstPool.Get();
        if (colVfx != null && colVfx.go != null && colVfx.ps != null)
        {
            colVfx.go.transform.SetPositionAndRotation(feet + Vector3.up * 0.1f, Quaternion.Euler(-90f, 0f, 0f));
            colVfx.go.SetActive(true);

            ParticleSystem ps = colVfx.ps;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.duration = 0.8f; main.loop = false; main.playOnAwake = false;
            main.startLifetime = 0.9f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f, 1f), new Color(0.3f, 0.95f, 1f, 1f));
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;

            ParticleSystem.EmissionModule em = ps.emission;
            em.burstCount = 0;
            em.rateOverTime = 60f;

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 0f; sh.radius = 0.7f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true; col.color = cachedFadeGradient;
            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = false;

            ps.Play();
            activeBursts.Add(new ActiveBurstEntry { item = colVfx, releaseTime = Time.time + 2.0f });
        }

        // 은은한 빛기둥과 발밑 파동 모두 fallbackRingPool 에서 재사용합니다.
        SpawnFadeCylinder(feet + Vector3.up * 2.5f, new Vector3(1.1f, 2.5f, 1.1f), new Vector3(0.3f, 2.5f, 0.3f), new Color(1f, 0.9f, 0.4f, 0.35f), 0.8f);
        Ring(feet, 0.5f, 3f, new Color(0.4f, 0.95f, 1f, 0.6f), 0.6f);
    }

    // ===== 프리팹 VFX 풀 관리 =====
    private void PrewarmPrefabPool(GameObject prefab, int count)
    {
        if (prefab == null) return;
        SimpleObjectPool<PooledPrefabVfx> pool = GetOrCreatePrefabPool(prefab);
        pool.Prewarm(count);
    }

    private SimpleObjectPool<PooledPrefabVfx> GetOrCreatePrefabPool(GameObject prefab)
    {
        SimpleObjectPool<PooledPrefabVfx> pool;
        if (!prefabPools.TryGetValue(prefab, out pool))
        {
            GameObject capturedPrefab = prefab;
            pool = new SimpleObjectPool<PooledPrefabVfx>(
                createFunc: () => CreatePrefabVfxInstance(capturedPrefab),
                destroyFunc: DestroyPrefabVfxInstance,
                maxCapacity: Mathf.Max(4, prefabVfxMaxSize),
                initialCapacity: 8
            );
            prefabPools[prefab] = pool;
        }
        return pool;
    }

    private PooledPrefabVfx CreatePrefabVfxInstance(GameObject prefab)
    {
        GameObject go = Instantiate(prefab, vfxPoolRoot);
        ParticleSystem[] psList = go.GetComponentsInChildren<ParticleSystem>(true);
        TrailRenderer[] trList = go.GetComponentsInChildren<TrailRenderer>(true);
        for (int i = 0; i < psList.Length; i++)
        {
            if (psList[i] != null) psList[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        go.SetActive(false);

        return new PooledPrefabVfx
        {
            go = go,
            prefabKey = prefab,
            particles = psList,
            trails = trList,
            originalScale = go.transform.localScale,
            cachedLifetime = ComputeLifetime(psList)
        };
    }

    private static void DestroyPrefabVfxInstance(PooledPrefabVfx item)
    {
        if (item != null && item.go != null) Destroy(item.go);
    }

    // 프리팹 풀에서 이펙트를 꺼내 이전 파티클·트레일·스케일을 완벽히 초기화한 뒤 재생합니다.
    private bool SpawnPrefab(GameObject prefab, Vector3 pos, float scale = 1f)
    {
        if (prefab == null) return false;
        SimpleObjectPool<PooledPrefabVfx> pool = GetOrCreatePrefabPool(prefab);
        PooledPrefabVfx item = pool.Get();
        if (item == null || item.go == null) return false;

        float safeScale = scale > 0.01f ? scale : 1f;
        item.go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        item.go.transform.localScale = item.originalScale * safeScale;
        item.go.SetActive(true);

        // 재사용 시 이전 잔여 트레일과 파티클을 완전히 지우고 처음부터 재생합니다.
        for (int i = 0; i < item.trails.Length; i++)
        {
            if (item.trails[i] != null) item.trails[i].Clear();
        }
        for (int i = 0; i < item.particles.Length; i++)
        {
            ParticleSystem ps = item.particles[i];
            if (ps == null) continue;
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Clear(false);
            ps.Play(false);
        }

        activePrefabs.Add(new ActivePrefabEntry { item = item, releaseTime = Time.time + item.cachedLifetime });
        return true;
    }

    private void ReleasePrefabVfx(PooledPrefabVfx item)
    {
        if (item == null || item.go == null) return;
        for (int i = 0; i < item.particles.Length; i++)
        {
            if (item.particles[i] != null) item.particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        for (int i = 0; i < item.trails.Length; i++)
        {
            if (item.trails[i] != null) item.trails[i].Clear();
        }
        item.go.transform.localScale = item.originalScale;
        item.go.SetActive(false);

        SimpleObjectPool<PooledPrefabVfx> pool;
        if (item.prefabKey != null && prefabPools.TryGetValue(item.prefabKey, out pool))
        {
            pool.Release(item);
        }
        else
        {
            Destroy(item.go);
        }
    }

    private float ComputeLifetime(ParticleSystem[] psList)
    {
        float best = 0f;
        for (int i = 0; i < psList.Length; i++)
        {
            if (psList[i] == null) continue;
            ParticleSystem.MainModule m = psList[i].main;
            best = Mathf.Max(best, m.duration + m.startLifetime.constantMax);
        }
        return best > 0.1f ? best + 0.35f : defaultPrefabLifetime;
    }

    // ===== 폴백 파티클 풀 관리 (GC 0) =====
    private PooledBurstVfx CreateFallbackBurstInstance()
    {
        GameObject go = new GameObject("PooledFallbackBurst");
        go.transform.SetParent(vfxPoolRoot, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = GetParticleMat();
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }
        go.SetActive(false);

        return new PooledBurstVfx { go = go, ps = ps, psr = psr };
    }

    private static void DestroyFallbackBurstInstance(PooledBurstVfx item)
    {
        if (item != null && item.go != null) Destroy(item.go);
    }

    private void ReleaseFallbackBurst(PooledBurstVfx item)
    {
        if (item == null || item.go == null) return;
        if (item.ps != null) item.ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        item.go.SetActive(false);
        if (fallbackBurstPool != null) fallbackBurstPool.Release(item);
        else Destroy(item.go);
    }

    // 한 번에 터지는 폴백 입자 이펙트를 풀에서 꺼내 재사용합니다. (매 호출 할당 0 B)
    private void Burst(Vector3 pos, Color a, Color b, int count, float speedMin, float speedMax,
                       float sizeMin, float sizeMax, float life, float gravity, float shapeRadius)
    {
        if (fallbackBurstPool == null) return;
        PooledBurstVfx item = fallbackBurstPool.Get();
        if (item == null || item.go == null || item.ps == null) return;

        item.go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        item.go.SetActive(true);

        ParticleSystem ps = item.ps;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f; main.loop = false; main.playOnAwake = false;
        main.startLifetime = life;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count + 10;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        reusableBurstArray[0] = new ParticleSystem.Burst(0f, (short)count);
        em.SetBursts(reusableBurstArray);

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = Mathf.Max(0.01f, shapeRadius);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true; col.color = cachedFadeGradient;

        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true; sz.size = cachedSizeDecayCurve;

        ps.Play();
        activeBursts.Add(new ActiveBurstEntry { item = item, releaseTime = Time.time + life + 0.5f });
    }

    // ===== 폴백 원형 파동 / 빛기둥(VfxFade) 풀 관리 =====
    private VfxFade CreateFallbackRingInstance()
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "PooledVfxRing";
        Collider c = ring.GetComponent<Collider>(); if (c != null) Destroy(c);
        ring.transform.SetParent(vfxPoolRoot, false);
        Renderer rend = ring.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        VfxFade fade = ring.AddComponent<VfxFade>();
        fade.InitializePooled();
        ring.SetActive(false);
        return fade;
    }

    private static void DestroyFallbackRingInstance(VfxFade fade)
    {
        if (fade != null && fade.gameObject != null) Destroy(fade.gameObject);
    }

    private void ReturnRingToPool(VfxFade fade)
    {
        if (fade == null) return;
        activeRings.Remove(fade);
        if (fallbackRingPool != null) fallbackRingPool.Release(fade);
        else if (fade.gameObject != null) Destroy(fade.gameObject);
    }

    private void Ring(Vector3 pos, float startDiameter, float endDiameter, Color color, float duration)
    {
        SpawnFadeCylinder(
            new Vector3(pos.x, 0.05f, pos.z),
            new Vector3(startDiameter, 0.01f, startDiameter),
            new Vector3(endDiameter, 0.01f, endDiameter),
            color,
            duration
        );
    }

    private void SpawnFadeCylinder(Vector3 pos, Vector3 fromScale, Vector3 toScale, Color color, float duration)
    {
        if (fallbackRingPool == null) return;
        VfxFade fade = fallbackRingPool.Get();
        if (fade == null) return;
        activeRings.Add(fade);
        fade.PlayPooled(pos, fromScale, toScale, color, duration, returnRingDelegate);
    }

    private Material GetParticleMat()
    {
        if (particleMat != null) return particleMat;
        Shader sh = Shader.Find("Sprites/Default");
        particleMat = new Material(sh != null ? sh : Shader.Find("Standard"));
        if (softDot == null) softDot = MakeSoftDot();
        particleMat.mainTexture = softDot;
        return particleMat;
    }

    private static Texture2D MakeSoftDot()
    {
        int n = 32;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d)));
            }
        t.Apply(false, true);
        return t;
    }

    // ===== 피격 플래시 =====
    private sealed class FlashData
    {
        public Material mat;            // 이 렌더러의 머티리얼 사본입니다.
        public string colorProp;        // 색 속성 이름입니다. (_BaseColor 또는 _Color)
        public Color origColor;         // 원래 색입니다.
        public bool hasEmission;        // Emission 속성이 있는지 나타냅니다.
        public Color origEmission;      // 원래 Emission 색입니다.
        public bool emissionWasOn;      // 원래 Emission 이 켜져 있었는지 나타냅니다.
    }

    private void FlashRenderers(GameObject go, Color color)
    {
        if (!enableHitFlash || go == null) return;
        EntityId id = go.GetEntityId();
        bool already = flashEnd.ContainsKey(id);
        flashEnd[id] = Time.time + flashDuration;
        if (!already) StartCoroutine(FlashRoutine(go, id, color));
    }

    private IEnumerator FlashRoutine(GameObject go, EntityId id, Color color)
    {
        List<FlashData> list = new List<FlashData>();
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is LineRenderer) continue;
            Material m = r.material;
            FlashData d = new FlashData { mat = m };
            d.colorProp = m.HasProperty("_BaseColor") ? "_BaseColor" : (m.HasProperty("_Color") ? "_Color" : null);
            if (d.colorProp != null)
            {
                d.origColor = m.GetColor(d.colorProp);
                m.SetColor(d.colorProp, Color.Lerp(d.origColor, color, flashStrength));
            }
            if (m.HasProperty("_EmissionColor"))
            {
                d.hasEmission = true;
                d.origEmission = m.GetColor("_EmissionColor");
                d.emissionWasOn = m.IsKeywordEnabled("_EMISSION");
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 0.8f);
            }
            list.Add(d);
        }
        while (go != null && flashEnd.ContainsKey(id) && Time.time < flashEnd[id]) yield return null;
        foreach (FlashData d in list)
        {
            if (d.mat == null) continue;
            if (d.colorProp != null) d.mat.SetColor(d.colorProp, d.origColor);
            if (d.hasEmission)
            {
                d.mat.SetColor("_EmissionColor", d.origEmission);
                if (!d.emissionWasOn) d.mat.DisableKeyword("_EMISSION");
            }
        }
        flashEnd.Remove(id);
    }
}

// [23단계 풀링 고도화] 시간이 지나며 커지고(또는 작아지고) 투명해지다 풀로 자동 반납되는 도형 효과입니다. (원형 파동, 빛기둥용)
public class VfxFade : MonoBehaviour
{
    private Vector3 fromScale, toScale; // 처음 크기와 끝 크기입니다.
    private Color baseColor;            // 처음 색입니다.
    private float duration, age;        // 지속 시간과 지금까지 흐른 시간입니다.
    private Material mat;               // 이 효과 전용 머티리얼입니다. (1회 생성 후 재사용)
    private Action<VfxFade> onComplete; // 완료 시 풀로 반납하는 콜백입니다.
    private bool isPooled;              // 풀링 객체인지 여부입니다.
    private bool isPlaying;             // 현재 재생 중인지 여부입니다.

    // 풀 생성 시 1회 호출해 전용 머티리얼을 준비합니다.
    public void InitializePooled()
    {
        isPooled = true;
        EnsureMaterial();
    }

    // 풀에서 꺼내 재사용할 때 위치·스케일·색·알파·경과시간을 완전히 초기화합니다.
    public void PlayPooled(Vector3 pos, Vector3 from, Vector3 to, Color color, float seconds, Action<VfxFade> releaseCallback)
    {
        isPooled = true;
        onComplete = releaseCallback;
        EnsureMaterial();

        fromScale = from;
        toScale = to;
        baseColor = color;
        duration = Mathf.Max(0.05f, seconds);
        age = 0f;
        isPlaying = true;

        transform.SetPositionAndRotation(pos, Quaternion.identity);
        transform.localScale = from;
        if (mat != null) mat.color = color;
        gameObject.SetActive(true);
    }

    // 씬 전환 등으로 강제 회수될 때 호출합니다.
    public void ForceReturnToPool()
    {
        if (!isPlaying) return;
        CompleteAndReturn();
    }

    // 기존 비풀링 호출 호환용입니다.
    public void Setup(Vector3 from, Vector3 to, Color color, float seconds)
    {
        isPooled = false;
        onComplete = null;
        EnsureMaterial();
        fromScale = from; toScale = to; baseColor = color; duration = Mathf.Max(0.05f, seconds);
        age = 0f; isPlaying = true;
        transform.localScale = from;
        if (mat != null) mat.color = color;
    }

    private void EnsureMaterial()
    {
        if (mat != null) return;
        Shader sh = Shader.Find("Sprites/Default");
        mat = new Material(sh != null ? sh : Shader.Find("Standard"));
        Renderer r = GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
    }

    private void Update()
    {
        if (!isPlaying) return;
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / duration);
        transform.localScale = Vector3.Lerp(fromScale, toScale, 1f - (1f - t) * (1f - t));
        Color c = baseColor;
        c.a = baseColor.a * (1f - t);
        if (mat != null) mat.color = c;
        if (t >= 1f) CompleteAndReturn();
    }

    private void CompleteAndReturn()
    {
        isPlaying = false;
        age = 0f;
        if (mat != null) mat.color = Color.clear;
        if (isPooled)
        {
            gameObject.SetActive(false);
            if (onComplete != null) onComplete(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);
    }
}
