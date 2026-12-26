// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System.Collections;           // 코루틴(기다렸다가 이어서 실행하는 기능)에 필요합니다.
using System.Collections.Generic;   // Dictionary(사전), List(목록) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.

// 전투 파티클 이펙트, 카메라 흔들림, 피격 플래시를 전담하는 싱글톤입니다. (씬이 바뀌어도 사라지지 않습니다)
public class BattleVFXManager : MonoBehaviour
{
    public static BattleVFXManager Instance { get; private set; } // 게임 전체에서 딱 하나만 존재합니다.

    // ===== 켜고 끄는 설정 =====
    [Header("전체 설정")]
    [SerializeField] private bool enableVfx = true;       // 끄면 파티클이 나오지 않습니다.
    [SerializeField] private bool enableShake = true;     // 끄면 카메라가 흔들리지 않습니다.
    [SerializeField] private bool enableHitFlash = true;  // 끄면 피격 플래시가 없습니다.

    // ===== 파티클 프리팹 슬롯 (비워 두면 코드가 기본 이펙트를 만듭니다) =====
    [Header("파티클 프리팹 (비워 두면 기본 이펙트)")]
    [SerializeField] private GameObject muzzleFlashPrefab;   // 투사체 발사 불꽃입니다.
    [SerializeField] private GameObject hitImpactPrefab;     // 투사체 소멸/적중 스파크입니다.
    [SerializeField] private GameObject explosionPrefab;     // 캡슐/드론 폭발입니다.
    [SerializeField] private GameObject meteorImpactPrefab;  // 유성 폭발입니다.
    [SerializeField] private GameObject bossEnragePrefab;    // 보스 광폭화 오라입니다.
    [SerializeField] private GameObject bossMuzzlePrefab;       // 보스 에너지탄 발사 불꽃입니다.
    [SerializeField] private GameObject bossChargeImpactPrefab; // 보스 돌진 종료 충격파/폭발입니다.
    [SerializeField] private GameObject gemCollectPrefab;    // 보석 획득 반짝임입니다.
    [SerializeField] private GameObject levelUpPrefab;       // 레벨업 빛기둥입니다.
    [SerializeField] private float defaultPrefabLifetime = 3f; // 프리팹의 재생 시간을 알 수 없을 때 지우는 시간(초)입니다.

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

    // ===== 내부 변수 =====
    private float trauma = 0f;                                // 지금 쌓여 있는 흔들림 양입니다. (0~1)
    private float noiseSeed = 0f;                             // 흔들림 무작위 값의 씨앗입니다.
    private Material particleMat;                             // 폴백 파티클에 공용으로 쓰는 머티리얼입니다.
    private Texture2D softDot;                                // 둥근 점 모양 텍스처입니다.
    private readonly Dictionary<string, float> lastPlay = new Dictionary<string, float>(); // 이펙트 종류별 마지막 재생 시각입니다.
    private readonly Dictionary<EntityId, float> flashEnd = new Dictionary<EntityId, float>(); // 플래시 중인 오브젝트의 끝 시각입니다.

    public Vector3 ShakeOffset { get; private set; }          // NetworkManager 가 카메라 위치에 더하는 흔들림 값입니다.

    // ===== 초기화 =====
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; } // 이미 있으면 중복이니 없앱니다.
        Instance = this;                         // 내가 유일한 담당자입니다.
        DontDestroyOnLoad(gameObject);           // 씬이 바뀌어도 사라지지 않게 합니다.
        noiseSeed = Random.Range(0f, 100f);      // 흔들림 무작위 씨앗을 정합니다.
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;   // 사라질 때 등록을 지웁니다.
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

    // ===== 카메라 셰이크 =====
    private void Update()
    {
        if (trauma <= 0f) { ShakeOffset = Vector3.zero; return; }       // 흔들림이 없으면 0 입니다.
        trauma = Mathf.Max(0f, trauma - traumaDecayPerSecond * Time.deltaTime); // 시간이 갈수록 가라앉습니다.
        float amp = maxShakeAmplitude * trauma * trauma;                // 세기는 제곱으로 줄어 끝이 부드럽습니다.
        float t = Time.time * shakeFrequency;                           // 흔들림의 시간 축입니다.
        ShakeOffset = new Vector3(Noise(t, 0f), Noise(t, 10f) * 0.5f, Noise(t, 20f)) * amp; // 세 방향으로 불규칙하게 흔듭니다.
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
        float d = new Vector2(pos.x - me.x, pos.z - me.z).magnitude;    // 높이를 뺀 거리입니다.
        if (d > strongShakeRadius) return;                              // 너무 멀면 흔들지 않습니다.
        AddTrauma(0.45f + 0.4f * (1f - d / strongShakeRadius));         // 가까울수록 강합니다.
    }

    // ===== 이펙트 재생: 프리팹이 있으면 프리팹, 없으면 코드로 만든 기본 이펙트입니다 =====
    private bool Allowed(string key, float interval)
    {
        float last;
        if (lastPlay.TryGetValue(key, out last) && Time.time - last < interval) return false; // 방금 재생했다면 건너뜁니다.
        lastPlay[key] = Time.time;                                      // 재생 시각을 기록합니다.
        return true;
    }

    private void PlayMuzzle(Vector3 p)
    {
        if (!enableVfx || !Allowed("muzzle", 0.04f)) return;            // 꺼져 있거나 너무 잦으면 건너뜁니다.
        if (SpawnPrefab(muzzleFlashPrefab, p)) return;                  // 프리팹이 있으면 그것을 씁니다.
        Burst("Muzzle", p, new Color(1f, 0.95f, 0.5f, 1f), new Color(1f, 0.7f, 0.2f, 1f), 10, 3f, 6f, 0.12f, 0.25f, 0.25f, 0f, 0.1f);
    }

    private void PlayImpact(Vector3 p)
    {
        if (!enableVfx || !Allowed("impact", 0.02f)) return;
        if (SpawnPrefab(hitImpactPrefab, p)) return;
        Burst("Impact", p, new Color(1f, 0.9f, 0.4f, 1f), new Color(1f, 0.5f, 0.1f, 1f), 14, 2f, 5f, 0.1f, 0.22f, 0.3f, 0.5f, 0.1f);
    }

    private void PlayExplosion(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        if (SpawnPrefab(explosionPrefab, p)) return;
        float k = Mathf.Max(0.5f, radius / 2.5f);                       // 반경에 맞춘 크기 배율입니다.
        Burst("Explosion", p, new Color(1f, 0.25f, 0.1f, 1f), new Color(1f, 0.65f, 0.1f, 1f), 40, 3f * k, 8f * k, 0.4f * k, 0.9f * k, 0.7f, -0.1f, 0.3f);
        Ring(p, 0.5f, radius * 2f, new Color(1f, 0.45f, 0.1f, 0.7f), 0.45f); // 바닥으로 퍼지는 파동입니다.
    }

    private void PlayMeteor(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        float k = Mathf.Max(0.5f, radius / 3f);                         // 서버 반경(2.5m/3.0m)에 맞춘 크기 배율입니다.
        if (SpawnPrefab(meteorImpactPrefab, p, k)) return;              // 프리팹도 실제 반경 배율을 적용합니다.
        Burst("MeteorFire", p, new Color(1f, 0.2f, 0.05f, 1f), new Color(1f, 0.8f, 0.2f, 1f), 70, 4f * k, 10f * k, 0.5f * k, 1.2f * k, 0.9f, -0.15f, 0.4f);
        Ring(p, 0.5f, radius * 2f, new Color(1f, 0.35f, 0.05f, 0.8f), 0.5f);
        Ring(p, 0.3f, radius * 3f, new Color(1f, 0.7f, 0.2f, 0.5f), 0.7f); // 바깥으로 한 겹 더 퍼집니다.
    }

    private void PlayEnrage(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        if (SpawnPrefab(bossEnragePrefab, p)) return;
        Burst("Enrage", p, new Color(1f, 0.1f, 0.1f, 1f), new Color(0.7f, 0.05f, 0.4f, 1f), 30, 1.5f, 3.5f, 0.3f, 0.7f, 0.9f, -0.25f, radius);
        Ring(p, radius, radius * 4f, new Color(1f, 0.1f, 0.1f, 0.7f), 0.8f); // 붉은 오라 파동입니다.
    }

    // [19.1] 보스 에너지탄 발사 불꽃입니다. (프리팹 미연결 시 붉은/자주색 폴백 버스트를 씁니다)
    private void PlayBossMuzzle(Vector3 p)
    {
        if (!enableVfx || !Allowed("boss_muzzle", 0.04f)) return;       // 꺼져 있거나 너무 잦으면 건너뜁니다.
        if (SpawnPrefab(bossMuzzlePrefab, p)) return;                   // 전용 프리팹이 있으면 그것을 씁니다.
        Burst("BossMuzzle", p, new Color(1f, 0.15f, 0.45f, 1f), new Color(0.75f, 0.05f, 0.85f, 1f), 16, 3.5f, 7.5f, 0.18f, 0.36f, 0.32f, 0f, 0.25f);
    }

    // [19.1] 보스 돌진 종료 충격파/폭발입니다. (프리팹 미연결 시 버스트 + 2중 파동 링 폴백을 씁니다)
    private void PlayBossChargeImpact(Vector3 p, float radius)
    {
        if (!enableVfx) return;
        float r = Mathf.Max(1.5f, radius);                              // 너무 작아 보이지 않게 하한을 둡니다.
        float k = Mathf.Max(0.6f, r / 2f);                              // 보스 반경에 맞춘 크기 배율입니다.
        if (SpawnPrefab(bossChargeImpactPrefab, p, k)) return;          // 전용 프리팹이 있으면 배율을 맞춰 씁니다.
        Burst("BossChargeImpact", p + Vector3.up * 0.4f, new Color(1f, 0.15f, 0.1f, 1f), new Color(1f, 0.45f, 0.15f, 1f), 60, 4.5f * k, 11f * k, 0.45f * k, 1.0f * k, 0.8f, -0.15f, r * 0.4f);
        Ring(p, r * 0.6f, r * 3.4f, new Color(1f, 0.15f, 0.1f, 0.85f), 0.45f); // 안쪽 붉은 충격파입니다.
        Ring(p, r * 0.4f, r * 4.5f, new Color(0.9f, 0.1f, 0.45f, 0.55f), 0.65f); // 바깥쪽 자주색 잔향 파동입니다.
    }

    private void PlayGemCollect(Vector3 p)
    {
        if (!enableVfx || !Allowed("gem", 0.03f)) return;
        if (SpawnPrefab(gemCollectPrefab, p)) return;
        Burst("GemCollect", p, new Color(0.4f, 1f, 1f, 1f), new Color(1f, 0.95f, 0.4f, 1f), 14, 1f, 3f, 0.08f, 0.16f, 0.5f, -0.5f, 0.3f);
    }

    private void PlayLevelUp(Vector3 p)
    {
        if (!enableVfx) return;
        Vector3 feet = new Vector3(p.x, 0f, p.z);                       // 발밑입니다.
        if (SpawnPrefab(levelUpPrefab, feet)) return;
        GameObject go = new GameObject("LevelUpColumn");                // 위로 올라가는 입자 기둥입니다.
        go.transform.position = feet + Vector3.up * 0.1f;
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);         // 원뿔이 위쪽을 향하게 눕힙니다.
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 설정을 바꾸기 전에 멈춥니다.
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.8f; main.loop = false; main.playOnAwake = false;
        main.startLifetime = 0.9f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.2f, 1f), new Color(0.3f, 0.95f, 1f, 1f)); // 황금과 시안 중 무작위입니다.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 60f;                                          // 0.8초 동안 꾸준히 뿜습니다.
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 0f; sh.radius = 0.7f; // 곧게 위로 뻗는 원뿔입니다.
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true; col.color = FadeGradient();
        go.GetComponent<ParticleSystemRenderer>().material = GetParticleMat();
        ps.Play();
        Destroy(go, 2.5f);                                              // 끝나면 지웁니다.
        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 은은한 빛기둥입니다.
        beam.name = "LevelUpBeam";
        Collider c = beam.GetComponent<Collider>(); if (c != null) Destroy(c);
        beam.transform.position = feet + Vector3.up * 2.5f;
        beam.AddComponent<VfxFade>().Setup(new Vector3(1.1f, 2.5f, 1.1f), new Vector3(0.3f, 2.5f, 0.3f), new Color(1f, 0.9f, 0.4f, 0.35f), 0.8f);
        Ring(feet, 0.5f, 3f, new Color(0.4f, 0.95f, 1f, 0.6f), 0.6f);  // 발밑 파동입니다.
    }

    // 프리팹을 만들고 시간이 지나면 지웁니다. 프리팹이 없으면 false 를 돌려줍니다.
    private bool SpawnPrefab(GameObject prefab, Vector3 pos, float scale = 1f)
    {
        if (prefab == null) return false;                               // 없으면 폴백을 쓰라고 알립니다.
        GameObject go = Instantiate(prefab, pos, Quaternion.identity);
        if (scale > 0.01f && Mathf.Abs(scale - 1f) > 0.001f) go.transform.localScale *= scale; // 서버 반경 배율을 적용합니다.
        Destroy(go, GetLifetime(go));                                   // 재생이 끝날 즈음 지웁니다.
        return true;
    }

    private float GetLifetime(GameObject go)
    {
        float best = 0f;
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule m = ps.main;
            best = Mathf.Max(best, m.duration + m.startLifetime.constantMax); // 가장 오래 사는 입자를 기준으로 삼습니다.
        }
        return best > 0.1f ? best + 0.5f : defaultPrefabLifetime;       // 알 수 없으면 기본 시간을 씁니다.
    }

    // ===== 폴백 이펙트 만들기 =====
    // 한 번에 터지는 입자 이펙트를 코드로 만듭니다.
    private void Burst(string name, Vector3 pos, Color a, Color b, int count, float speedMin, float speedMax,
                       float sizeMin, float sizeMax, float life, float gravity, float shapeRadius)
    {
        GameObject go = new GameObject(name);                           // 이펙트 오브젝트입니다.
        go.transform.position = pos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();          // 입자 시스템을 붙입니다.
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 설정을 바꾸기 전에 멈춥니다.
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.5f; main.loop = false; main.playOnAwake = false; // 한 번만 재생합니다.
        main.startLifetime = life;                                      // 입자 수명입니다.
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = new ParticleSystem.MinMaxGradient(a, b);      // 두 색 사이 무작위입니다.
        main.gravityModifier = gravity;                                 // 양수면 떨어지고 음수면 떠오릅니다.
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count + 10;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)count) }); // 시작하자마자 한꺼번에 터집니다.
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Max(0.01f, shapeRadius); // 구 모양으로 퍼집니다.
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true; col.color = FadeGradient();                 // 점점 투명해집니다.
        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f)); // 점점 작아집니다.
        go.GetComponent<ParticleSystemRenderer>().material = GetParticleMat();
        ps.Play();
        Destroy(go, life + 1f);                                         // 끝나면 지웁니다.
    }

    // 바닥으로 퍼져 나가며 사라지는 원형 파동을 만듭니다.
    private void Ring(Vector3 pos, float startDiameter, float endDiameter, Color color, float duration)
    {
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 납작한 원판을 씁니다.
        ring.name = "VfxRing";
        Collider c = ring.GetComponent<Collider>(); if (c != null) Destroy(c); // 판정은 필요 없습니다.
        ring.transform.position = new Vector3(pos.x, 0.05f, pos.z);
        ring.AddComponent<VfxFade>().Setup(new Vector3(startDiameter, 0.01f, startDiameter), new Vector3(endDiameter, 0.01f, endDiameter), color, duration);
    }

    private static Gradient FadeGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }); // 1 에서 0 으로 투명해집니다.
        return g;
    }

    private Material GetParticleMat()
    {
        if (particleMat != null) return particleMat;                    // 이미 만들었다면 재사용합니다.
        Shader sh = Shader.Find("Sprites/Default");                     // 어떤 렌더 파이프라인에서도 투명도가 되는 셰이더입니다.
        particleMat = new Material(sh != null ? sh : Shader.Find("Standard"));
        if (softDot == null) softDot = MakeSoftDot();
        particleMat.mainTexture = softDot;                              // 둥근 점 모양을 씌웁니다.
        return particleMat;
    }

    private static Texture2D MakeSoftDot()
    {
        int n = 32;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f); // 중심에서의 거리(0~1)입니다.
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d))); // 가장자리로 갈수록 투명합니다.
            }
        t.Apply();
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
        if (!enableHitFlash || go == null) return;                      // 꺼져 있거나 대상이 없으면 끝냅니다.
        EntityId id = go.GetEntityId();
        bool already = flashEnd.ContainsKey(id);                        // 이미 반짝이는 중인지 확인합니다.
        flashEnd[id] = Time.time + flashDuration;                       // 끝나는 시각을 새로 늘립니다.
        if (!already) StartCoroutine(FlashRoutine(go, id, color));      // 처음일 때만 코루틴을 시작합니다.
    }

    private IEnumerator FlashRoutine(GameObject go, EntityId id, Color color)
    {
        List<FlashData> list = new List<FlashData>();
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())  // 모델의 모든 그리기 도구를 모읍니다.
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is LineRenderer) continue; // 이펙트/선은 제외합니다.
            Material m = r.material;                                    // 이 렌더러만의 사본입니다.
            FlashData d = new FlashData { mat = m };
            d.colorProp = m.HasProperty("_BaseColor") ? "_BaseColor" : (m.HasProperty("_Color") ? "_Color" : null);
            if (d.colorProp != null)
            {
                d.origColor = m.GetColor(d.colorProp);                  // 원래 색을 기억합니다.
                m.SetColor(d.colorProp, Color.Lerp(d.origColor, color, flashStrength)); // 플래시 색으로 밉니다.
            }
            if (m.HasProperty("_EmissionColor"))
            {
                d.hasEmission = true;
                d.origEmission = m.GetColor("_EmissionColor");          // 원래 Emission 을 기억합니다.
                d.emissionWasOn = m.IsKeywordEnabled("_EMISSION");
                m.EnableKeyword("_EMISSION");                           // 흰 모델도 번쩍이게 빛을 더합니다.
                m.SetColor("_EmissionColor", color * 0.8f);
            }
            list.Add(d);
        }
        while (go != null && flashEnd.ContainsKey(id) && Time.time < flashEnd[id]) yield return null; // 끝 시각까지 기다립니다.
        foreach (FlashData d in list)                                   // 원래대로 되돌립니다.
        {
            if (d.mat == null) continue;
            if (d.colorProp != null) d.mat.SetColor(d.colorProp, d.origColor);
            if (d.hasEmission)
            {
                d.mat.SetColor("_EmissionColor", d.origEmission);
                if (!d.emissionWasOn) d.mat.DisableKeyword("_EMISSION");
            }
        }
        flashEnd.Remove(id);                                            // 기록을 지웁니다.
    }
}

// 시간이 지나며 커지고(또는 작아지고) 투명해지다 스스로 사라지는 도형 효과입니다. (원형 파동, 빛기둥용)
public class VfxFade : MonoBehaviour
{
    private Vector3 fromScale, toScale; // 처음 크기와 끝 크기입니다.
    private Color baseColor;            // 처음 색입니다.
    private float duration, age;        // 지속 시간과 지금까지 흐른 시간입니다.
    private Material mat;               // 이 효과 전용 머티리얼입니다.

    public void Setup(Vector3 from, Vector3 to, Color color, float seconds)
    {
        fromScale = from; toScale = to; baseColor = color; duration = Mathf.Max(0.05f, seconds);
        transform.localScale = from;                                    // 처음 크기로 시작합니다.
        Shader sh = Shader.Find("Sprites/Default");
        mat = new Material(sh != null ? sh : Shader.Find("Standard"));
        mat.color = color;
        Renderer r = GetComponent<Renderer>();
        if (r != null) r.material = mat;                                // 머티리얼을 적용합니다.
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / duration);                        // 0(시작) ~ 1(끝)입니다.
        transform.localScale = Vector3.Lerp(fromScale, toScale, 1f - (1f - t) * (1f - t)); // 처음엔 빠르게 퍼집니다.
        Color c = baseColor; c.a = baseColor.a * (1f - t);              // 점점 투명해집니다.
        if (mat != null) mat.color = c;
        if (t >= 1f) Destroy(gameObject);                               // 끝나면 사라집니다.
    }

    private void OnDestroy()
    {
        if (mat != null) Destroy(mat);                                  // 머티리얼 사본도 지웁니다.
    }
}