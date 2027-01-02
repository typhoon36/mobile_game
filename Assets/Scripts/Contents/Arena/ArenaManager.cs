// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;                 // PlayerState, MobState, ProjectileState, MeteorZone 등 패킷 양식입니다.
using System.Collections.Generic;   // Dictionary, List, HashSet 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using Vector3 = UnityEngine.Vector3; // GameProtocol.Vector3 와의 이름 충돌을 막습니다.

// NetworkManager 의 Inspector 설정을 ArenaManager 로 전달할 때 쓰는 경량 설정 꾸러미입니다.
// (TitleScene 의 NetworkManager 에 연결된 기존 프리팹 슬롯을 100% 그대로 이어받기 위해 사용합니다)
public sealed class ArenaVisualConfig
{
    public float mapLimitX = 50f;
    public float mapLimitZ = 25f;
    public float fixedTickInterval = 0.05f;

    public bool followCamera = true;
    public Vector3 cameraOffset = new Vector3(0f, 35f, -18f);
    public float spectateFollowSpeed = 8f;

    public GameObject localPlayerPrefab;
    public GameObject remotePlayerPrefab;
    public GameObject playerPrefab;
    public bool tintSharedPlayerPrefab = true;
    public Color localTintColor = new Color(0.4f, 0.6f, 1f, 1f);
    public Color remoteTintColor = new Color(1f, 0.4f, 0.4f, 1f);

    public GameObject itemCapsulePrefab;
    public GameObject monsterPrefab;
    public GameObject bossPrefab;

    public GameObject playerProjectilePrefab;
    public GameObject enemyProjectilePrefab;
    public GameObject bossProjectilePrefab;
    public GameObject expGemPrefab;
    public bool scalePrefabToServerRadius = false;

    public float otherPlayerLerpSpeed = 15f;
    public float mobLerpSpeed = 15f;
    public float bossChargeLerpSpeed = 35f;
    public float projectileLerpSpeed = 30f;
    public float rotateLerpSpeed = 12f;
    public float modelYawOffset = 0f;

    // ===== [21단계] 서버 틱 스냅샷 보간 및 오차 보정 설정 =====
    public float interpolationBackTicks = 2.0f;       // 최신 server_tick 대비 보간 지연 틱 (2틱 = 100ms)
    public float maxExtrapolationTicks = 1.5f;        // 패킷 지연 시 허용하는 최대 외삽 틱 (1.5틱 = 75ms)
    public float maxClockDesyncTicks = 6.0f;          // 보간 시계가 이 값(6틱 = 300ms) 이상 벌어지면 즉시 재동기화합니다.
    public float clockDriftCorrectionRate = 4.0f;     // 미세 지터·시계 편차를 부드럽게 흡수하는 속도 보정 계수입니다.
    public float remoteHardSnapDistance = 4.0f;       // 원격 플레이어·몬스터·보스 강제 스냅(Hard Snap) 오차 임계값(m)입니다.
    public float projectileHardSnapDistance = 8.0f;   // 고속 투사체 강제 스냅(Hard Snap) 오차 임계값(m)입니다.
    public float remoteSoftSnapEpsilon = 0.02f;       // 이 거리(m) 이하의 미세 오차는 추가 오프셋 없이 보간 좌표에 바로 맞춥니다.
    public float remoteSoftCorrectionSpeed = 14.0f;   // 임계값 미만 오차를 부드럽게 흡수(Soft Correction)하는 지수 감쇠 속도입니다.
    public int snapshotBufferCapacity = 16;           // 엔티티별 링 버퍼 크기입니다. (16칸 = 20Hz 기준 0.8초)

    public GameObject healthBarPrefab;
    public float playerHealthBarOffset = 1.8f;
    public float monsterHealthBarOffset = 1.6f;
    public float bossHealthBarOffset = 3.2f;
    public float playerBarWidth = 3f;
    public float mobBarWidth = 2.4f;
    public float bossBarWidth = 5f;
    public Color myBarColor = new Color(0.25f, 0.9f, 0.3f, 1f);
    public Color enemyBarColor = new Color(0.95f, 0.2f, 0.2f, 1f);
    public Color mobBarColor = new Color(1f, 0.6f, 0.1f, 1f);
    public Color bossBarColor = new Color(0.65f, 0.25f, 0.95f, 1f);

    public bool enableFloatingText = true;
    public GameObject floatingTextPrefab;
    public float floatingTextSize = 8f;
    public float floatingTextHeight = 2.2f;
    public Color damageColor = new Color(1f, 0.95f, 0.4f, 1f);
    public Color myDamageColor = new Color(1f, 0.25f, 0.25f, 1f);
    public Color healColor = new Color(0.3f, 1f, 0.4f, 1f);
    public Color expColor = new Color(0.3f, 0.95f, 1f, 1f);

    public float aimIndicatorLength = 8f;
    public Color aimIndicatorColor = new Color(1f, 1f, 0.3f, 0.85f);

    public bool createGuideFloor = true;
    public Color guideFloorColor = new Color(0.12f, 0.14f, 0.18f, 1f);
    public Color guideLineColor = new Color(0.25f, 0.32f, 0.42f, 1f);
    public bool showZoneWalls = true;
    public float zoneWallHeight = 8f;
    public Color zoneWallColor = new Color(1f, 0.14f, 0.24f, 0.34f);
    public Color zoneWallEdgeColor = new Color(1f, 0.42f, 0.25f, 0.95f);
    public float zoneWallIntensity = 1.35f;
    public Material zoneWallMaterial;
    public Shader zoneWallShader;
    public bool showOutsideTint = true;
    public Color outsideTintColor = new Color(1f, 0.1f, 0.1f, 0.22f);
}

// 인게임 씬(Game_BattleRoyale)의 월드 오브젝트(플레이어·몬스터·보스·투사체·보석·수호 구체·유성 장판),
// 사각 안전 구역(SafeZone), 조준선, 체력바, 플로팅 텍스트 및 팔로우/관전 카메라를 전담하는 매니저입니다.
// DontDestroyOnLoad 가 아닌 씬 종속 오브젝트로 동작하여 씬 언로드 시 모든 리소스를 누수 없이 정리합니다.
public class ArenaManager : MonoBehaviour
{
    // ===== 선택적 프리팹 오버라이드 (비워 두면 NetworkManager 의 기존 Inspector 설정을 자동 상속합니다) =====
    [Header("선택적 프리팹 오버라이드 (비워 두면 NetworkManager 설정 상속)")]
    [SerializeField] private GameObject localPlayerPrefabOverride;
    [SerializeField] private GameObject remotePlayerPrefabOverride;
    [SerializeField] private GameObject playerPrefabOverride;
    [SerializeField] private GameObject itemCapsulePrefabOverride;
    [SerializeField] private GameObject monsterPrefabOverride;
    [SerializeField] private GameObject bossPrefabOverride;
    [SerializeField] private GameObject playerProjectilePrefabOverride;
    [SerializeField] private GameObject enemyProjectilePrefabOverride;
    [SerializeField] private GameObject bossProjectilePrefabOverride;
    [SerializeField] private GameObject expGemPrefabOverride;
    [SerializeField] private GameObject healthBarPrefabOverride;
    [SerializeField] private GameObject floatingTextPrefabOverride;
    [SerializeField] private Material zoneWallMaterialOverride;
    [SerializeField] private Shader zoneWallShaderOverride;

    // ===== [19.1] 보스 돌진 전조 경고선(바닥 띠) 화면 정보 =====
    private sealed class ChargeWarningView
    {
        public GameObject root;
        public Transform bgTransform;
        public Transform fillTransform;
        public LineRenderer borderLine;
        public Material bgMat;
        public Material fillMat;
        public Material borderMat;

        public void Dispose()
        {
            if (root != null) Destroy(root);
            if (bgMat != null) Destroy(bgMat);
            if (fillMat != null) Destroy(fillMat);
            if (borderMat != null) Destroy(borderMat);
            root = null; bgTransform = null; fillTransform = null; borderLine = null;
            bgMat = null; fillMat = null; borderMat = null;
        }
    }

    // ===== [19.1] 유성 장판 폭발 추적용 정보 =====
    private struct MeteorTrack
    {
        public Vector3 pos;
        public float radius;
        public uint explodeTick;
    }

    // ===== [21단계] 원격 엔티티 공용 스냅샷 보간 및 오차 보정 상태 (GC 최소화용 1회 할당) =====
    private sealed class RemoteInterpState
    {
        public readonly EntitySnapshotBuffer buffer;
        public Vector3 correctionOffset;
        public Vector3 lastEvaluatedPos;
        public bool hasLastEvaluatedPos;
        public bool wasExtrapolating;
        public bool pendingHardSnap;

        public RemoteInterpState(int capacity)
        {
            buffer = new EntitySnapshotBuffer(capacity);
        }

        public void HardReset(uint tick, Vector3 pos)
        {
            buffer.ResetTo(tick, pos);
            correctionOffset = Vector3.zero;
            lastEvaluatedPos = pos;
            hasLastEvaluatedPos = true;
            wasExtrapolating = false;
            pendingHardSnap = false;
        }

        public void ClearForReconnect()
        {
            buffer.Clear();
            correctionOffset = Vector3.zero;
            hasLastEvaluatedPos = false;
            wasExtrapolating = false;
            pendingHardSnap = true;
        }
    }

    // ===== 몬스터 화면 정보 =====
    private sealed class MobView
    {
        public GameObject go;
        public Renderer rend;
        public Color baseColor;
        public RemoteInterpState interp;
        public bool fusing;
        public int kind;
        public float radius;
        public bool scaleToServer;
        public bool blinkApplied;
        public bool dead;
        public float deadDestroyTime;
        public int bossState;
        public Vector3 chargeTargetPos;
        public uint stateEndTick;
        public float chargeTotalTicks;
        public ChargeWarningView chargeWarning;
        public PlayerVisualController visual;
        public WorldHealthBar bar;
        public Material ownedMat; // 기본 도형 폴백 시 직접 생성한 머티리얼입니다. (파괴 시 함께 해제)
    }

    // ===== [23단계] 투사체 풀 종류 구분 =====
    private enum ProjectileKind
    {
        Player = 0,
        Enemy = 1,
        Boss = 2
    }

    // ===== 투사체 화면 정보 (GameObject + 보간 버퍼 + Trail/Particle 캐시까지 통째로 풀링) =====
    private sealed class ProjView
    {
        public GameObject go;
        public ProjectileKind kind;
        public RemoteInterpState interp;
        public Vector3 originalScale;
        public bool scaleToServer;
        public TrailRenderer[] trails;
        public ParticleSystem[] particles;
    }

    // ===== 공개 상태 프로퍼티 =====
    public bool IsReady { get; private set; }               // 아레나 비주얼이 초기화되었는지 나타냅니다.
    public Transform MyCharacter { get; private set; }      // 내 캐릭터 Transform 입니다.
    public long SpectateTargetId { get { return spectateTargetId; } }
    public int SpectateCandidateCount { get { FillSpectateCache(); return spectateCache.Count; } }

    // ===== 소유자 및 설정 참조 =====
    private NetworkManager owner;                           // 이 아레나를 구동하는 네트워크 담당자입니다.
    private ArenaVisualConfig cfg = new ArenaVisualConfig(); // 적용된 비주얼 설정 꾸러미입니다.

    // ===== 내 캐릭터 비주얼 / 체력바 / 조준선 =====
    private PlayerVisualController myVisual;
    private WorldHealthBar myBar;
    private LineRenderer aimLine;
    private bool hasPrevMy = false;
    private int prevMyLevel = 0;
    private bool prevMyDead = false;

    // ===== 카메라 및 관전 상태 =====
    private long spectateTargetId = 0;
    private readonly List<long> spectateCache = new List<long>();
    private Vector3 cameraFocus = Vector3.zero;
    private bool cameraFocusInit = false;

    // ===== 엔티티 화면 보관함 =====
    private readonly Dictionary<long, GameObject> otherPlayers = new Dictionary<long, GameObject>();
    private readonly Dictionary<long, PlayerVisualController> otherVisuals = new Dictionary<long, PlayerVisualController>();
    private readonly HashSet<long> otherDead = new HashSet<long>();
    private readonly Dictionary<long, RemoteInterpState> otherInterps = new Dictionary<long, RemoteInterpState>();
    private readonly Dictionary<long, WorldHealthBar> otherBars = new Dictionary<long, WorldHealthBar>();
    private readonly Dictionary<long, float> otherHp = new Dictionary<long, float>();

    // ===== [21단계] 전역 서버 틱 보간 시계 상태 =====
    private bool hasInterpClock = false;
    private uint latestClockServerTick = 0;
    private float lastClockSnapshotTime = 0f;
    private double renderTick = 0.0;
    private bool clockResyncedThisFrame = false;
    private bool forceSnapAllRemoteOnNextSnapshot = false;

    private readonly Dictionary<long, MobView> mobViews = new Dictionary<long, MobView>();
    private readonly Dictionary<long, float> mobHp = new Dictionary<long, float>();
    private readonly Dictionary<long, ProjView> projViews = new Dictionary<long, ProjView>();
    private readonly Dictionary<long, GameObject> gemViews = new Dictionary<long, GameObject>();

    // ===== [23단계] 투사체·경험치 젬 오브젝트 풀 및 공용 폴백 머티리얼 =====
    private Transform poolRoot;
    private SimpleObjectPool<ProjView> playerProjPool;
    private SimpleObjectPool<ProjView> enemyProjPool;
    private SimpleObjectPool<ProjView> bossProjPool;
    private SimpleObjectPool<GameObject> gemPool;
    private Vector3 gemOriginalScale = Vector3.one;
    private Material sharedPlayerProjMat;
    private Material sharedEnemyProjMat;
    private Material sharedBossProjCoreMat;
    private Material sharedBossProjAuraMat;
    private Material sharedGemFallbackMat;

    private const int PlayerProjPrewarm = 16;
    private const int PlayerProjMaxSize = 64;
    private const int EnemyProjPrewarm = 16;
    private const int EnemyProjMaxSize = 64;
    private const int BossProjPrewarm = 12;
    private const int BossProjMaxSize = 48;
    private const int ExpGemPrewarm = 24;
    private const int ExpGemMaxSize = 96;
    private const int FloatingTextPrewarm = 20;
    private const int FloatingTextMaxSize = 64;

    private readonly Dictionary<long, int> orbLevels = new Dictionary<long, int>();
    private readonly Dictionary<long, List<GameObject>> orbViews = new Dictionary<long, List<GameObject>>();
    private readonly List<GameObject> meteorViews = new List<GameObject>();
    private readonly List<Material> meteorMats = new List<Material>();
    private readonly List<MeteorTrack> activeMeteors = new List<MeteorTrack>();

    // ===== 안전 구역 / 바닥 비주얼 =====
    private LineRenderer safeBoundLine;
    private LineRenderer mapBorderLine;
    private float targetSafeBoundX = 50f;
    private float targetSafeBoundZ = 25f;
    private float displayedSafeBoundX = 50f;
    private float displayedSafeBoundZ = 25f;
    private GameObject arenaVisualsRoot;
    private readonly GameObject[] zoneWalls = new GameObject[4];
    private readonly GameObject[] outsideTints = new GameObject[4];
    private Material sharedZoneWallMaterial;   // [22단계] 사각 에너지 장막 4면이 공용으로 쓰는 SRP 배칭 머티리얼입니다.
    private bool usingEnergyWallShader = false;
    private int lastAppliedZonePhase = -1;

    // ===== [22단계] 셰이더 프로퍼티 ID 정적 캐싱 (GC 0) =====
    private const string SafeZoneShaderName = "ArenaRogue/URP/SafeZoneWall";
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
    private static readonly int PropPulseSpeed = Shader.PropertyToID("_PulseSpeed");
    private static readonly int PropScanSpeed = Shader.PropertyToID("_ScanSpeed");
    private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");

    // ===== 동적 리소스 누수 방지용 추적 목록 =====
    private readonly List<Material> arenaOwnedMaterials = new List<Material>();
    private readonly List<Texture2D> arenaOwnedTextures = new List<Texture2D>();
    private Material sharedOrbMaterial; // C09 수호 구체 공용 머티리얼입니다.

    // ===== 프레임/스냅샷 GC 최소화용 재사용 버퍼 =====
    private readonly HashSet<long> snapOtherIds = new HashSet<long>();
    private readonly HashSet<long> snapAllPlayerIds = new HashSet<long>();
    private readonly HashSet<long> snapSeenIds = new HashSet<long>();
    private readonly List<long> reusableRemoveIds = new List<long>();

    // ===== 서버 규격 상수 =====
    private const float MeteorDelayTicks = 30f;
    private const float OrbStep = 0.15f;
    private const float OrbOrbit = 2.0f;
    private const long BossOwnerIdThreshold = 1L << 40;

    // ===== 초기화: NetworkManager.EnterArena() 에서 호출합니다 =====
    public void Initialize(NetworkManager networkManager, ArenaVisualConfig visualConfig)
    {
        if (IsReady) return; // 이미 초기화되어 있다면 중복 생성하지 않습니다.
        owner = networkManager;
        cfg = visualConfig != null ? visualConfig : new ArenaVisualConfig();

        // 내 캐릭터 비주얼을 생성하고 컨트롤러를 붙입니다.
        if (MyCharacter == null)
        {
            GameObject me = CreatePlayerVisual(true);
            me.name = "MyCharacter";
            MyCharacter = me.transform;
            myVisual = AttachVisual(me, true, true, false, 0f);
        }

        // 아레나 바닥·안전 구역 경계선·벽·덮개를 구축합니다.
        CreateArenaVisuals();
        mapBorderLine = CreateSquareLine("MapBorderLine", new Color(0.6f, 0.6f, 0.6f, 1f), 0.2f);
        safeBoundLine = CreateSquareLine("SafeBoundLine", new Color(1f, 0.15f, 0.15f, 1f), 0.4f);
        targetSafeBoundX = cfg.mapLimitX;
        targetSafeBoundZ = cfg.mapLimitZ;
        displayedSafeBoundX = cfg.mapLimitX;
        displayedSafeBoundZ = cfg.mapLimitZ;
        SetRectLine(mapBorderLine, cfg.mapLimitX, cfg.mapLimitZ);
        SetRectLine(safeBoundLine, displayedSafeBoundX, displayedSafeBoundZ);
        UpdateZoneVisuals(displayedSafeBoundX, displayedSafeBoundZ);

        // [23단계] 투사체 3종·경험치 젬·플로팅 텍스트 오브젝트 풀을 사전 워밍업합니다.
        InitializeEntityPools();
        if (cfg.enableFloatingText)
        {
            FloatingText3D.PrewarmPool(ResolveFloatingTextPrefab(), FloatingTextPrewarm, FloatingTextMaxSize);
        }

        // 조준선과 내 머리 위 월드 체력바를 만듭니다.
        aimLine = CreateAimLine();
        myBar = CreateWorldBar(MyCharacter, cfg.playerHealthBarOffset, cfg.playerBarWidth, cfg.myBarColor);
        cameraFocusInit = false;
        IsReady = true;
    }

    // ===== 정리: 씬 이탈 시 모든 월드 오브젝트와 풀·동적 Material/Texture2D 를 완전히 해제합니다 =====
    public void Cleanup()
    {
        IsReady = false;

        foreach (KeyValuePair<long, GameObject> pair in otherPlayers) { if (pair.Value != null) Destroy(pair.Value); }
        otherPlayers.Clear();
        otherVisuals.Clear();
        otherDead.Clear();
        otherInterps.Clear();
        otherHp.Clear();

        hasInterpClock = false;
        latestClockServerTick = 0;
        lastClockSnapshotTime = 0f;
        renderTick = 0.0;
        clockResyncedThisFrame = false;
        forceSnapAllRemoteOnNextSnapshot = false;

        foreach (KeyValuePair<long, WorldHealthBar> pair in otherBars) DestroyBar(pair.Value);
        otherBars.Clear();

        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.chargeWarning != null) v.chargeWarning.Dispose();
            if (v.ownedMat != null) Destroy(v.ownedMat);
            if (v.go != null) Destroy(v.go);
            DestroyBar(v.bar);
        }
        mobViews.Clear();
        mobHp.Clear();

        ReleaseAllProjectiles();
        ClearGemViews();
        DestroyEntityPools();
        FloatingText3D.ClearPool();

        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews)
        {
            foreach (GameObject orb in pair.Value) { if (orb != null) Destroy(orb); }
        }
        orbViews.Clear();
        orbLevels.Clear();
        if (sharedOrbMaterial != null) { Destroy(sharedOrbMaterial); sharedOrbMaterial = null; }

        for (int i = 0; i < meteorViews.Count; i++) { if (meteorViews[i] != null) Destroy(meteorViews[i]); }
        meteorViews.Clear();
        for (int i = 0; i < meteorMats.Count; i++) { if (meteorMats[i] != null) Destroy(meteorMats[i]); }
        meteorMats.Clear();
        activeMeteors.Clear();

        hasPrevMy = false;
        prevMyLevel = 0;
        prevMyDead = false;

        DestroyBar(myBar);
        myBar = null;
        if (aimLine != null) Destroy(aimLine.gameObject);
        aimLine = null;
        spectateTargetId = 0;
        cameraFocusInit = false;

        if (MyCharacter != null) Destroy(MyCharacter.gameObject);
        MyCharacter = null;
        myVisual = null;

        if (mapBorderLine != null) Destroy(mapBorderLine.gameObject);
        mapBorderLine = null;
        if (safeBoundLine != null) Destroy(safeBoundLine.gameObject);
        safeBoundLine = null;

        DestroyArenaVisuals();
        DisposeOwnedAssets();
    }

    // ===== 씬 언로드로 오브젝트가 파괴될 때 누수 및 댕글링 참조를 자동으로 차단합니다 =====
    private void OnDestroy()
    {
        Cleanup();
        if (owner != null)
        {
            owner.NotifyArenaDestroyed(this);
            owner = null;
        }
    }

    // ===== 재접속/매치 리셋 시 이전 잔여 추적 데이터·보간 시계·버퍼와 보석을 초기화합니다 =====
    public void ResetMatchVisuals()
    {
        hasPrevMy = false;
        prevMyLevel = 0;
        prevMyDead = false;
        otherHp.Clear();
        mobHp.Clear();
        activeMeteors.Clear();
        spectateTargetId = 0;
        cameraFocusInit = false;
        if (myVisual != null) myVisual.SetDead(false);
        ReleaseAllProjectiles();
        ResetInterpolationState();
        ClearGemViews();
        BattleVFXManager.ClearActiveVfx();
    }

    // [21단계] 재접속 직후 과거 스냅샷 궤적이 섞이지 않도록 보간 시계와 모든 원격 엔티티 버퍼를 리셋합니다.
    public void ResetInterpolationState()
    {
        hasInterpClock = false;
        latestClockServerTick = 0;
        lastClockSnapshotTime = 0f;
        renderTick = 0.0;
        clockResyncedThisFrame = false;
        forceSnapAllRemoteOnNextSnapshot = true;

        foreach (KeyValuePair<long, RemoteInterpState> pair in otherInterps)
        {
            if (pair.Value != null) pair.Value.ClearForReconnect();
        }
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            if (pair.Value != null && pair.Value.interp != null) pair.Value.interp.ClearForReconnect();
        }
        foreach (KeyValuePair<long, ProjView> pair in projViews)
        {
            if (pair.Value != null && pair.Value.interp != null) pair.Value.interp.ClearForReconnect();
        }
    }

    // [21단계] RoomSnapshot 수신 시작 시 전역 서버 틱 보간 시계를 갱신합니다.
    public void BeginSnapshot(uint serverTick)
    {
        double backTicks = Mathf.Max(0f, cfg.interpolationBackTicks);
        double targetRenderTick = serverTick > backTicks ? (double)serverTick - backTicks : 0.0;

        if (!hasInterpClock)
        {
            hasInterpClock = true;
            latestClockServerTick = serverTick;
            lastClockSnapshotTime = Time.time;
            renderTick = targetRenderTick;
            clockResyncedThisFrame = true;
            return;
        }

        int tickDelta = unchecked((int)(serverTick - latestClockServerTick));
        if (tickDelta < 0)
        {
            // 방 틱이 역전된 경우(재접속·새 매치 전환 등): 보간 시계를 재초기화하고 이번 스냅샷을 강제 스냅합니다.
            latestClockServerTick = serverTick;
            lastClockSnapshotTime = Time.time;
            renderTick = targetRenderTick;
            clockResyncedThisFrame = true;
            forceSnapAllRemoteOnNextSnapshot = true;
            return;
        }

        latestClockServerTick = serverTick;
        lastClockSnapshotTime = Time.time;

        double desync = targetRenderTick - renderTick;
        double maxDesync = Mathf.Max(1f, cfg.maxClockDesyncTicks);
        if (desync > maxDesync || desync < -maxDesync)
        {
            // 긴 정지·네트워크 단절 복구로 시계가 크게 이탈한 경우 목표 렌더 틱으로 즉시 재동기화합니다.
            renderTick = targetRenderTick;
            clockResyncedThisFrame = true;
        }
    }

    // [21단계] RoomSnapshot 처리 완료 시 재접속 1회성 강제 스냅 플래그를 해제합니다.
    public void EndSnapshot()
    {
        forceSnapAllRemoteOnNextSnapshot = false;
    }

    // ===== 내 캐릭터 비주얼 명령 =====
    public void SyncMyTransform(Vector3 worldPos)
    {
        if (MyCharacter != null) MyCharacter.position = worldPos;
    }

    // [21단계] 내 캐릭터 강제 스냅(재접속·부활·임계값 초과 재조정) 시 Transform 과 시각 컨트롤러 기준점을 즉시 동기화합니다.
    public void SnapMyTransform(Vector3 worldPos)
    {
        if (MyCharacter != null) MyCharacter.position = worldPos;
        if (myVisual != null) myVisual.NotifyTeleport(worldPos);
    }

    public void NotifyLocalAttack(Vector2 aimDir)
    {
        if (myVisual == null) return;
        myVisual.SetLookDirection(new Vector3(aimDir.x, 0f, aimDir.y));
        myVisual.TriggerAttack();
    }

    public void SetLocalDead(bool dead)
    {
        if (myVisual != null) myVisual.SetDead(dead);
    }

    // ===== 매 프레임 화면 보간·이펙트·안전 구역·조준선 갱신 (NetworkManager.Update 에서 호출) =====
    public void TickVisuals(float dt, uint lastServerTick, float lastSnapshotTime, bool hasSpawn, bool myIsDead, bool matchEnded, string nickname, int myLevel, float myHp, float myMaxHp)
    {
        if (!IsReady) return;
        AdvanceInterpolationClock(dt);
        SmoothMoveOthers(dt);
        clockResyncedThisFrame = false;
        UpdateMobBlink();
        UpdateBossChargeWarnings(lastServerTick, lastSnapshotTime);
        UpdateOrbs(lastServerTick, lastSnapshotTime, myIsDead);
        UpdateSafeBoundLine(dt);
        UpdateMyBar(hasSpawn, myIsDead, nickname, myLevel, myHp, myMaxHp);
        UpdateAimIndicator(myIsDead, matchEnded);
        HandleSpectateKeys();
    }

    // ===== LateUpdate: 팔로우 및 관전 카메라 =====
    private void LateUpdate()
    {
        if (!IsReady || owner == null || !cfg.followCamera) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Transform focusTarget = MyCharacter;
        bool spectating = owner.IsSpectating;
        if (spectating)
        {
            UpdateSpectateTarget();
            GameObject targetGo;
            if (spectateTargetId != 0 && otherPlayers.TryGetValue(spectateTargetId, out targetGo) && targetGo != null)
            {
                focusTarget = targetGo.transform;
            }
        }
        if (focusTarget == null) return;

        Vector3 desired = focusTarget.position;
        if (!cameraFocusInit || !spectating)
        {
            cameraFocus = desired;
            cameraFocusInit = true;
        }
        else
        {
            cameraFocus = Vector3.Lerp(cameraFocus, desired, 1f - Mathf.Exp(-cfg.spectateFollowSpeed * Time.deltaTime));
        }

        Vector3 shake = BattleVFXManager.Instance != null ? BattleVFXManager.Instance.ShakeOffset : Vector3.zero;
        cam.transform.position = cameraFocus + cfg.cameraOffset + shake;
        cam.transform.LookAt(cameraFocus);
    }

    // ===== 안전 구역 목표 크기 및 페이즈 에너지 강도 갱신 =====
    public void SetSafeBoundsTarget(float halfX, float halfZ, int currentPhase = 0)
    {
        targetSafeBoundX = halfX;
        targetSafeBoundZ = halfZ;
        UpdateSafeZonePhaseVisual(currentPhase);
    }

    // [22단계] 페이즈(파밍기 → 압박기 → 서든데스)가 올라갈 때만 공용 장막 머티리얼의 맥동·광도를 갱신합니다. (평소 0회 호출, GC 0)
    private void UpdateSafeZonePhaseVisual(int currentPhase)
    {
        if (!usingEnergyWallShader || sharedZoneWallMaterial == null) return;
        if (currentPhase == lastAppliedZonePhase) return;
        lastAppliedZonePhase = currentPhase;

        Color baseCol = cfg.zoneWallColor;
        Color edgeCol = cfg.zoneWallEdgeColor;
        float pulseSpeed = 2.6f;
        float scanSpeed = 1.4f;
        float intensity = cfg.zoneWallIntensity;

        if (currentPhase == 2)
        {
            baseCol = Color.Lerp(baseCol, new Color(1f, 0.10f, 0.28f, Mathf.Min(0.55f, baseCol.a + 0.06f)), 0.5f);
            pulseSpeed = 4.2f;
            scanSpeed = 2.2f;
            intensity *= 1.15f;
        }
        else if (currentPhase >= 3)
        {
            baseCol = Color.Lerp(baseCol, new Color(1f, 0.06f, 0.36f, Mathf.Min(0.65f, baseCol.a + 0.12f)), 0.75f);
            edgeCol = Color.Lerp(edgeCol, new Color(1f, 0.28f, 0.55f, 1f), 0.5f);
            pulseSpeed = 6.5f;
            scanSpeed = 3.2f;
            intensity *= 1.35f;
        }

        sharedZoneWallMaterial.SetColor(PropBaseColor, baseCol);
        sharedZoneWallMaterial.SetColor(PropEdgeColor, edgeCol);
        sharedZoneWallMaterial.SetFloat(PropPulseSpeed, pulseSpeed);
        sharedZoneWallMaterial.SetFloat(PropScanSpeed, scanSpeed);
        sharedZoneWallMaterial.SetFloat(PropIntensity, intensity);
    }

    // ===== 스냅샷 처리용 플레이어 목록 시작 / 개별 갱신 / 종료 =====
    public void BeginPlayersSync()
    {
        snapOtherIds.Clear();
        snapAllPlayerIds.Clear();
    }

    public void RegisterSnapshotPlayer(long playerId, int orbLevel)
    {
        snapAllPlayerIds.Add(playerId);
        orbLevels[playerId] = orbLevel;
    }

    // 내 체력·경험치·레벨·사망 변화에 맞춰 플로팅 텍스트, 피격 플래시, 셰이크, 효과음을 연출합니다.
    public void TrackMyChanges(PlayerState p, float prevHp, int prevLevel, int prevExp, int prevNextExp, bool prevDead)
    {
        if (hasPrevMy && MyCharacter != null)
        {
            Vector3 head = MyCharacter.position + Vector3.up * cfg.floatingTextHeight;
            if (!prevDead) // 이전에 살아 있었을 때만 피격/회복 연출을 재생합니다. (부활 회복 제외)
            {
                if (p.Hp < prevHp - 0.01f)
                {
                    float dmg = prevHp - p.Hp;
                    SpawnFloatingSigned(head, Mathf.CeilToInt(dmg), true, cfg.myDamageColor);
                    BattleVFXManager.Flash(MyCharacter.gameObject, cfg.myDamageColor);
                    BattleVFXManager.ShakeSelf();
                    AudioManager.Sfx(SfxType.Hit, 0.8f);
                    if (owner != null) owner.NotifyMyDamaged(dmg);
                }
                else if (p.Hp > prevHp + 0.01f && !p.IsDead && prevHp > 0f)
                {
                    SpawnFloatingSigned(head, Mathf.CeilToInt(p.Hp - prevHp), false, cfg.healColor);
                }
            }

            int gain = 0;
            if (p.Level == prevLevel && p.Exp > prevExp) gain = p.Exp - prevExp;
            else if (p.Level == prevLevel + 1) gain = (prevNextExp - prevExp) + p.Exp;
            if (gain > 0) SpawnFloatingExp(head + Vector3.up * 0.8f, gain, cfg.expColor);

            if (p.Level > prevMyLevel && prevMyLevel > 0)
            {
                BattleVFXManager.LevelUp(MyCharacter.position);
                AudioManager.Sfx(SfxType.LevelUp);
            }
            if (!prevMyDead && p.IsDead)
            {
                AudioManager.Sfx(SfxType.Death);
            }
        }
        hasPrevMy = true;
        prevMyLevel = p.Level;
        prevMyDead = p.IsDead;
    }

    public void SyncRemotePlayer(PlayerState p, Vector3 pos, uint serverTick)
    {
        snapOtherIds.Add(p.PlayerId);
        GameObject existing;
        bool found = otherPlayers.TryGetValue(p.PlayerId, out existing) && existing != null;
        bool wasDead = otherDead.Contains(p.PlayerId);
        bool justRespawned = found && wasDead && !p.IsDead;

        if (!found) existing = SpawnOtherPlayer(p.PlayerId, pos);

        RemoteInterpState interp;
        if (!otherInterps.TryGetValue(p.PlayerId, out interp) || interp == null)
        {
            interp = new RemoteInterpState(cfg.snapshotBufferCapacity);
            otherInterps[p.PlayerId] = interp;
        }

        PlayerVisualController ov;
        otherVisuals.TryGetValue(p.PlayerId, out ov);

        // 신규 생성, 부활 직후, 재접속 첫 스냅샷이면 강제 스냅(Hard Snap)으로 버퍼와 좌표를 즉시 동기화합니다.
        bool forceSnap = !found || justRespawned || forceSnapAllRemoteOnNextSnapshot;
        PushEntitySample(interp, existing.transform, ov, serverTick, pos, forceSnap, cfg.remoteHardSnapDistance);

        float prevHp;
        if (found && otherHp.TryGetValue(p.PlayerId, out prevHp) && prevHp > 0f && !wasDead)
        {
            Vector3 head = pos + Vector3.up * cfg.floatingTextHeight;
            if (p.Hp < prevHp - 0.01f)
            {
                SpawnFloatingSigned(head, Mathf.CeilToInt(prevHp - p.Hp), true, cfg.damageColor);
                BattleVFXManager.Flash(existing, Color.white);
                AudioManager.SfxAt(SfxType.Hit, pos);
            }
            else if (p.Hp > prevHp + 0.01f && !p.IsDead)
            {
                SpawnFloatingSigned(head, Mathf.CeilToInt(p.Hp - prevHp), false, cfg.healColor);
            }
        }
        otherHp[p.PlayerId] = p.Hp;

        if (p.IsDead) otherDead.Add(p.PlayerId);
        else otherDead.Remove(p.PlayerId);

        if (ov != null)
        {
            ov.SetDead(p.IsDead);
            if (justRespawned) ov.NotifyTeleport(pos);
        }

        WorldHealthBar otherBar;
        if (otherBars.TryGetValue(p.PlayerId, out otherBar) && otherBar != null)
        {
            otherBar.SetInfo(p.Level, p.Hp, p.MaxHp, !p.IsDead);
        }

        if (owner != null) owner.NotifyOtherPlayerMoved(p.PlayerId, pos);
    }

    public void FinishPlayersSync()
    {
        reusableRemoveIds.Clear();
        foreach (long id in otherPlayers.Keys)
        {
            if (!snapOtherIds.Contains(id)) reusableRemoveIds.Add(id);
        }
        for (int i = 0; i < reusableRemoveIds.Count; i++) RemoveOtherPlayer(reusableRemoveIds[i]);

        reusableRemoveIds.Clear();
        foreach (long id in orbLevels.Keys)
        {
            if (!snapAllPlayerIds.Contains(id)) reusableRemoveIds.Add(id);
        }
        for (int i = 0; i < reusableRemoveIds.Count; i++) orbLevels.Remove(reusableRemoveIds[i]);
    }

    // ===== 상대 입장 / 퇴장 =====
    public void HandlePlayerEnter(PlayerEnter enter, long myPlayerId)
    {
        if (enter == null || enter.PlayerId == myPlayerId) return;
        GameObject existing;
        if (otherPlayers.TryGetValue(enter.PlayerId, out existing) && existing != null) return;
        Vector3 pos = enter.Position == null ? Vector3.zero : new Vector3(enter.Position.X, enter.Position.Y, enter.Position.Z);
        SpawnOtherPlayer(enter.PlayerId, pos);
    }

    public void RemoveOtherPlayer(long playerId)
    {
        GameObject obj;
        if (!otherPlayers.TryGetValue(playerId, out obj)) return;
        if (obj != null) Destroy(obj);
        otherPlayers.Remove(playerId);
        otherVisuals.Remove(playerId);
        otherDead.Remove(playerId);
        otherInterps.Remove(playerId);
        otherHp.Remove(playerId);

        WorldHealthBar bar;
        if (otherBars.TryGetValue(playerId, out bar))
        {
            DestroyBar(bar);
            otherBars.Remove(playerId);
        }
        Debug.Log("[상대 퇴장] 플레이어 " + playerId + " 캐릭터를 삭제했습니다.");
        if (owner != null) owner.NotifyOtherPlayerLeft(playerId);
    }

    // ===== 경험치 보석 (23단계 오브젝트 풀링 적용) =====
    public void HandleSpawnGem(SpawnGem g)
    {
        if (g == null || g.Position == null || gemViews.ContainsKey(g.GemId)) return;
        if (gemPool == null) InitializeEntityPools();

        Vector3 pos = new Vector3(g.Position.X, 0.3f, g.Position.Z);
        GameObject go = gemPool.Get();
        if (go == null) return;

        go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        go.transform.localScale = gemOriginalScale;
        go.SetActive(true);
        gemViews[g.GemId] = go;
    }

    public void HandleCollectGem(CollectGem c, long myPlayerId)
    {
        if (c == null) return;
        GameObject go;
        if (gemViews.TryGetValue(c.GemId, out go))
        {
            if (go != null)
            {
                BattleVFXManager.GemCollect(go.transform.position);
                AudioManager.SfxAt(SfxType.Pickup, go.transform.position);
                ReleaseGem(go);
            }
            gemViews.Remove(c.GemId);
        }
        if (c.CollectorId == myPlayerId) Debug.Log("[보석] 내가 보석 " + c.GemId + " 을(를) 주웠습니다.");
    }

    public void ClearGemViews()
    {
        foreach (KeyValuePair<long, GameObject> pair in gemViews)
        {
            if (pair.Value != null) ReleaseGem(pair.Value);
        }
        gemViews.Clear();
    }

    // ===== 몬스터 / 보스 동기화 =====
    public void SyncMobs(IList<MobState> list, uint serverTick, bool myIsDead)
    {
        snapSeenIds.Clear();
        GameObject capsulePrefab = ResolveItemCapsulePrefab();
        GameObject dronePrefab = ResolveMonsterPrefab();
        GameObject bossPrefab = ResolveBossPrefab();

        for (int idx = 0; idx < list.Count; idx++)
        {
            MobState ms = list[idx];
            if (ms.Position == null) continue;
            snapSeenIds.Add(ms.MobId);

            float diameter = ms.Radius * 2f;
            bool hasPrefab = (ms.Kind == 1 && capsulePrefab != null) || (ms.Kind == 2 && dronePrefab != null) || (ms.Kind == 3 && bossPrefab != null);
            float y = hasPrefab ? 0f : (ms.Kind == 3 ? 1f : ms.Radius);
            Vector3 pos = new Vector3(ms.Position.X, y, ms.Position.Z);

            MobView v;
            bool isNewMob = !mobViews.TryGetValue(ms.MobId, out v) || v.go == null;
            if (isNewMob)
            {
                v = CreateMobView(ms.Kind, pos, ms.Radius);
                float barHeight = ms.Kind == 3 ? cfg.bossHealthBarOffset : cfg.monsterHealthBarOffset;
                float barWidth = ms.Kind == 3 ? cfg.bossBarWidth : cfg.mobBarWidth;
                Color barColor = ms.Kind == 3 ? cfg.bossBarColor : cfg.mobBarColor;
                v.bar = CreateWorldBar(v.go.transform, barHeight, barWidth, barColor);
                v.bar.SetName(MobName(ms.Kind));
                mobViews[ms.MobId] = v;
            }
            v.radius = ms.Radius;

            float prevHp;
            if (mobHp.TryGetValue(ms.MobId, out prevHp) && prevHp > 0f)
            {
                Vector3 head = pos + Vector3.up * (ms.Kind == 3 ? 3f : ms.Radius + 1f);
                if (ms.Hp < prevHp - 0.01f)
                {
                    SpawnFloatingSigned(head, Mathf.CeilToInt(prevHp - ms.Hp), true, cfg.damageColor);
                    BattleVFXManager.Flash(v.go, Color.white);
                    AudioManager.SfxAt(SfxType.Hit, pos);
                }
                else if (ms.Hp > prevHp + 0.01f && ms.IsAlive)
                {
                    SpawnFloatingSigned(head, Mathf.CeilToInt(ms.Hp - prevHp), false, cfg.healColor);
                }
            }
            mobHp[ms.MobId] = ms.Hp;

            if (!v.fusing && ms.IsFusing)
            {
                if (v.visual != null) v.visual.TriggerAttack();
                if (ms.Kind == 3) BattleVFXManager.Enrage(pos, ms.Radius);
            }

            if (ms.Kind == 3) // 보스 돌진 상태 기계(0=일반, 1=돌진 전조, 2=돌진 중) 동기화
            {
                int prevBossState = v.bossState;
                v.bossState = ms.IsAlive ? ms.BossState : 0;
                v.stateEndTick = ms.StateEndTick;

                if (ms.IsAlive)
                {
                    if (ms.BossState == 1)
                    {
                        if (ms.TargetPosition != null)
                        {
                            v.chargeTargetPos = new Vector3(ms.TargetPosition.X, 0f, ms.TargetPosition.Z);
                            Vector3 chargeDir = v.chargeTargetPos - pos; chargeDir.y = 0f;
                            if (v.visual != null && chargeDir.sqrMagnitude > 0.0001f) v.visual.SetLookDirection(chargeDir);
                        }
                        if (prevBossState != 1)
                        {
                            long remain = (long)ms.StateEndTick - (long)serverTick;
                            v.chargeTotalTicks = remain > 0 ? (float)remain : 20f;
                            AudioManager.SfxAt(SfxType.BossChargeWarn, pos);
                        }
                    }
                    else if (ms.BossState == 2)
                    {
                        if (ms.TargetPosition != null)
                        {
                            v.chargeTargetPos = new Vector3(ms.TargetPosition.X, 0f, ms.TargetPosition.Z);
                            Vector3 chargeDir = v.chargeTargetPos - pos; chargeDir.y = 0f;
                            if (v.visual != null && chargeDir.sqrMagnitude > 0.0001f) v.visual.SetLookDirection(chargeDir);
                        }
                        if (prevBossState != 2 && v.visual != null) v.visual.TriggerAttack();
                    }
                    else if (prevBossState == 2 && ms.BossState == 0)
                    {
                        BattleVFXManager.BossChargeImpact(pos, ms.Radius);
                        BattleVFXManager.ShakeNear(pos);
                        AudioManager.SfxAt(SfxType.BossChargeImpact, pos);
                        if (v.visual != null) v.visual.TriggerAttack();
                    }
                }
            }

            // 일반 상태 보스의 근접 강타 시선 연동
            if (ms.Kind == 3 && ms.IsAlive && ms.BossState == 0 && v.visual != null)
            {
                Vector3 nearestDir = Vector3.zero;
                float bestSq = 3.2f * 3.2f;
                if (!myIsDead && MyCharacter != null)
                {
                    Vector3 d = MyCharacter.position - pos; d.y = 0f;
                    if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; nearestDir = d; }
                }
                foreach (KeyValuePair<long, GameObject> op in otherPlayers)
                {
                    if (op.Value == null || otherDead.Contains(op.Key)) continue;
                    Vector3 d = op.Value.transform.position - pos; d.y = 0f;
                    if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; nearestDir = d; }
                }
                if (nearestDir.sqrMagnitude > 0.0001f)
                {
                    v.visual.SetLookDirection(nearestDir);
                    v.visual.TriggerAttack();
                }
            }

            bool justRespawned = !isNewMob && ms.IsAlive && v.dead;
            v.fusing = ms.IsFusing;
            if (v.scaleToServer) v.go.transform.localScale = ms.Kind == 3 ? new Vector3(diameter, 1f, diameter) : Vector3.one * diameter;
            if (v.bar != null) v.bar.SetInfo(0, ms.Hp, ms.MaxHp, ms.IsAlive);

            if (justRespawned)
            {
                v.dead = false;
                v.deadDestroyTime = 0f;
                if (v.visual != null) v.visual.SetDead(false);
            }
            else if (!ms.IsAlive && !v.dead)
            {
                v.dead = true;
                v.deadDestroyTime = Time.time + 1.5f;
                if (v.chargeWarning != null && v.chargeWarning.root != null) v.chargeWarning.root.SetActive(false);
                if (v.visual != null) v.visual.SetDead(true);
                if (ms.Kind == 1 || ms.Kind == 2)
                {
                    BattleVFXManager.Explosion(pos, ms.Radius * 2.5f);
                    BattleVFXManager.ShakeNear(pos);
                    AudioManager.SfxAt(SfxType.Explosion, pos);
                }
            }

            // 몬스터·보스 스냅샷 샘플 기록 (신규 스폰, 리스폰, 재접속 첫 스냅샷이면 강제 스냅)
            bool forceSnapMob = isNewMob || justRespawned || forceSnapAllRemoteOnNextSnapshot;
            PushEntitySample(v.interp, v.go.transform, v.visual, serverTick, pos, forceSnapMob, cfg.remoteHardSnapDistance);
        }

        reusableRemoveIds.Clear();
        foreach (long id in mobViews.Keys)
        {
            if (!snapSeenIds.Contains(id)) reusableRemoveIds.Add(id);
        }
        for (int i = 0; i < reusableRemoveIds.Count; i++)
        {
            long id = reusableRemoveIds[i];
            MobView v = mobViews[id];
            if (!v.dead)
            {
                v.dead = true;
                v.deadDestroyTime = Time.time + 1.5f;
                if (v.bar != null) v.bar.SetInfo(0, 0f, 1f, false);
                if (v.chargeWarning != null && v.chargeWarning.root != null) v.chargeWarning.root.SetActive(false);
                if (v.visual != null) v.visual.SetDead(true);
            }
            if (Time.time >= v.deadDestroyTime)
            {
                if (v.chargeWarning != null) { v.chargeWarning.Dispose(); v.chargeWarning = null; }
                if (v.ownedMat != null) Destroy(v.ownedMat);
                if (v.go != null) Destroy(v.go);
                DestroyBar(v.bar);
                mobViews.Remove(id);
                mobHp.Remove(id);
            }
        }
    }

    // ===== 투사체 동기화 (23단계 오브젝트 풀링 적용, 발사/소멸 GC 0) =====
    public void SyncProjectiles(IList<ProjectileState> list, long myPlayerId, uint serverTick)
    {
        if (playerProjPool == null) InitializeEntityPools();
        snapSeenIds.Clear();
        bool bossAimedThisTick = false;

        for (int idx = 0; idx < list.Count; idx++)
        {
            ProjectileState ps = list[idx];
            if (ps.Position == null) continue;
            snapSeenIds.Add(ps.ProjectileId);
            Vector3 pos = new Vector3(ps.Position.X, 0.5f, ps.Position.Z);

            ProjView v;
            bool isNewProj = !projViews.TryGetValue(ps.ProjectileId, out v) || v.go == null;
            if (isNewProj)
            {
                MobView bossView;
                bool isBossProj = IsBossProjectileOwner(ps.OwnerId, out bossView);
                bool mine = !isBossProj && ps.OwnerId == myPlayerId;
                ProjectileKind projKind = isBossProj ? ProjectileKind.Boss : (mine ? ProjectileKind.Player : ProjectileKind.Enemy);

                v = AcquireProjectile(projKind, pos);
                if (v == null || v.go == null) continue;
                projViews[ps.ProjectileId] = v;

                if (isBossProj)
                {
                    BattleVFXManager.BossMuzzle(pos);
                    AudioManager.SfxAt(SfxType.BossShoot, pos);

                    if (bossView != null && bossView.go != null && !bossView.dead && bossView.visual != null)
                    {
                        if (!bossAimedThisTick && bossView.bossState == 0)
                        {
                            Vector3 shotDir = pos - bossView.go.transform.position;
                            shotDir.y = 0f;
                            if (shotDir.sqrMagnitude > 0.0001f)
                            {
                                bossView.visual.SetLookDirection(shotDir);
                                bossAimedThisTick = true;
                            }
                        }
                        bossView.visual.TriggerAttack();
                    }
                }
                else
                {
                    BattleVFXManager.Muzzle(pos);
                    AudioManager.SfxAt(SfxType.Shoot, pos);

                    PlayerVisualController shooter;
                    if (!mine && otherVisuals.TryGetValue(ps.OwnerId, out shooter) && shooter != null)
                    {
                        shooter.SetLookDirection(pos - shooter.transform.position);
                        shooter.TriggerAttack();
                    }
                }
            }

            PushEntitySample(v.interp, v.go.transform, null, serverTick, pos, isNewProj || forceSnapAllRemoteOnNextSnapshot, cfg.projectileHardSnapDistance);
            if (v.scaleToServer) v.go.transform.localScale = Vector3.one * (Mathf.Max(ps.Radius, 0.1f) * 2f);
        }

        reusableRemoveIds.Clear();
        foreach (long id in projViews.Keys)
        {
            if (!snapSeenIds.Contains(id)) reusableRemoveIds.Add(id);
        }
        for (int i = 0; i < reusableRemoveIds.Count; i++)
        {
            long id = reusableRemoveIds[i];
            ProjView v = projViews[id];
            if (v != null && v.go != null)
            {
                BattleVFXManager.Impact(v.go.transform.position);
            }
            ReleaseProjectile(v);
            projViews.Remove(id);
        }
    }

    // ===== 유성 예고 장판 동기화 =====
    public void SyncMeteors(IList<MeteorZone> list, uint serverTick)
    {
        for (int p = 0; p < activeMeteors.Count; p++)
        {
            MeteorTrack prev = activeMeteors[p];
            bool stillActive = false;
            for (int j = 0; j < list.Count; j++)
            {
                MeteorZone mz = list[j];
                if (mz.Position == null) continue;
                if (mz.ExplodeTick != prev.explodeTick) continue;
                if (Mathf.Abs(mz.Radius - prev.radius) >= 0.05f) continue;
                float dx = mz.Position.X - prev.pos.x;
                float dz = mz.Position.Z - prev.pos.z;
                if (dx * dx + dz * dz < 0.15f * 0.15f) { stillActive = true; break; }
            }
            if (!stillActive)
            {
                float r = prev.radius > 0.01f ? prev.radius : 3f;
                BattleVFXManager.Meteor(prev.pos, r);
                BattleVFXManager.ShakeNear(prev.pos);
                AudioManager.SfxAt(SfxType.Explosion, prev.pos);
            }
        }

        while (meteorViews.Count < list.Count)
        {
            Material mat;
            GameObject z = CreatePrimitiveVisual(PrimitiveType.Cylinder, new Color(1f, 0.3f, 0f, 0.3f), Vector3.one, out mat);
            z.name = "MeteorZone";
            meteorViews.Add(z);
            meteorMats.Add(mat);
        }

        activeMeteors.Clear();
        for (int i = 0; i < meteorViews.Count; i++)
        {
            GameObject z = meteorViews[i];
            if (z == null) continue;
            if (i >= list.Count) { z.SetActive(false); continue; }
            MeteorZone mz = list[i];
            if (mz.Position == null) { z.SetActive(false); continue; }

            z.SetActive(true);
            Vector3 mPos = new Vector3(mz.Position.X, 0.06f, mz.Position.Z);
            z.transform.position = mPos;
            z.transform.localScale = new Vector3(mz.Radius * 2f, 0.01f, mz.Radius * 2f);
            activeMeteors.Add(new MeteorTrack { pos = mPos, radius = mz.Radius, explodeTick = mz.ExplodeTick });

            long remain = (long)mz.ExplodeTick - (long)serverTick;
            float t = Mathf.Clamp01(1f - remain / MeteorDelayTicks);
            if (i < meteorMats.Count && meteorMats[i] != null)
            {
                meteorMats[i].color = new Color(1f, Mathf.Lerp(0.6f, 0.1f, t), 0f, Mathf.Lerp(0.15f, 0.85f, t));
            }
        }
    }

    // ===== 관전 대상 제어 =====
    public void SpectateNext() { StepSpectate(1); }
    public void SpectatePrev() { StepSpectate(-1); }

    private void FillSpectateCache()
    {
        spectateCache.Clear();
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            if (pair.Value != null && !otherDead.Contains(pair.Key)) spectateCache.Add(pair.Key);
        }
        spectateCache.Sort();
    }

    private void UpdateSpectateTarget()
    {
        FillSpectateCache();
        if (spectateCache.Count == 0) { spectateTargetId = 0; return; }
        if (spectateCache.Contains(spectateTargetId)) return;
        long next = spectateCache[0];
        for (int i = 0; i < spectateCache.Count; i++)
        {
            if (spectateCache[i] > spectateTargetId) { next = spectateCache[i]; break; }
        }
        spectateTargetId = next;
    }

    private void StepSpectate(int direction)
    {
        FillSpectateCache();
        int count = spectateCache.Count;
        if (count == 0) return;
        int idx = spectateCache.IndexOf(spectateTargetId);
        if (idx < 0) idx = 0;
        else idx = (idx + direction + count) % count;
        spectateTargetId = spectateCache[idx];
    }

    private void HandleSpectateKeys()
    {
        if (owner == null || !owner.IsSpectating) return;
        if (IsKeyPressedThisFrame(KeyCode.Q)) SpectatePrev();
        else if (IsKeyPressedThisFrame(KeyCode.E)) SpectateNext();
    }

    // ===== [21단계] 서버 틱 보간 시계 전진 및 원격 엔티티 정밀 보간 / 오차 보정 (GC 0) =====
    private void AdvanceInterpolationClock(float dt)
    {
        if (!hasInterpClock || dt <= 0f) return;

        double tickInterval = Mathf.Max(0.001f, cfg.fixedTickInterval);
        double backTicks = Mathf.Max(0f, cfg.interpolationBackTicks);
        double maxExtrap = Mathf.Max(0f, cfg.maxExtrapolationTicks);

        // 마지막 스냅샷 도착 이후 경과 시간으로 현재 서버 틱을 추정하고, 보간 지연(backTicks)만큼 뒤처진 목표 렌더 틱을 계산합니다.
        double elapsedSinceSnap = Mathf.Clamp((Time.time - lastClockSnapshotTime) / (float)tickInterval, 0f, (float)(maxExtrap + 2.0));
        double targetRenderTick = (double)latestClockServerTick + elapsedSinceSnap - backTicks;
        if (targetRenderTick < 0.0) targetRenderTick = 0.0;

        // 미세 지터·시계 편차는 단조 증가(0.85x ~ 1.25x) 속도 보정으로 부드럽게 흡수해 역행이나 튐을 방지합니다.
        double drift = targetRenderTick - renderTick;
        double rateAdjust = drift * (double)cfg.clockDriftCorrectionRate * 0.1;
        if (rateAdjust < -0.15) rateAdjust = -0.15;
        else if (rateAdjust > 0.25) rateAdjust = 0.25;

        double step = (dt / tickInterval) * (1.0 + rateAdjust);
        if (step > 0.0) renderTick += step;

        // 패킷이 오래 끊겨도 최신 스냅샷 기준 최대 외삽 상한을 넘겨 무한히 앞서가지 않도록 제한합니다.
        double maxAllowedRenderTick = (double)latestClockServerTick + maxExtrap;
        if (renderTick > maxAllowedRenderTick) renderTick = maxAllowedRenderTick;
    }

    // 스냅샷 수신 시 샘플을 버퍼에 기록하며, 부활·재접속·임계값 초과 점프가 감지되면 즉시 강제 스냅(Hard Snap)합니다.
    private static void PushEntitySample(RemoteInterpState state, Transform tr, PlayerVisualController visual, uint serverTick, Vector3 pos, bool forceHardSnap, float hardSnapDistance)
    {
        if (state == null) return;

        if (forceHardSnap || state.pendingHardSnap || !state.buffer.HasSamples)
        {
            state.HardReset(serverTick, pos);
            if (tr != null) tr.position = pos;
            if (visual != null) visual.NotifyTeleport(pos);
            return;
        }

        // 직전 서버 샘플과 새 샘플 사이의 단발 이동 거리가 임계값 이상이면 순간이동/부활/장기 이탈로 보고 강제 스냅합니다.
        if (FlatDistance(state.buffer.LatestPos, pos) >= hardSnapDistance)
        {
            state.HardReset(serverTick, pos);
            if (tr != null) tr.position = pos;
            if (visual != null) visual.NotifyTeleport(pos);
            return;
        }

        state.buffer.Push(serverTick, pos);
    }

    private void SmoothMoveOthers(float dt)
    {
        if (!hasInterpClock) return;

        // 1. 원격 플레이어 정밀 보간 및 오차 보정
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            GameObject go = pair.Value;
            if (go == null) continue;
            RemoteInterpState state;
            if (!otherInterps.TryGetValue(pair.Key, out state) || state == null) continue;
            PlayerVisualController ov;
            otherVisuals.TryGetValue(pair.Key, out ov);
            EvaluateAndApplyPosition(state, go.transform, ov, dt, cfg.remoteHardSnapDistance, 18f, false);
        }

        // 2. 몬스터 / 보스 정밀 보간 및 오차 보정
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.go == null || !v.go.activeSelf || v.dead || v.interp == null) continue;
            float maxSpeed = (v.kind == 3 && v.bossState == 2) ? 28f : 18f;
            EvaluateAndApplyPosition(v.interp, v.go.transform, v.visual, dt, cfg.remoteHardSnapDistance, maxSpeed, false);
        }

        // 3. 투사체 정밀 보간 및 비행 방향 회전
        foreach (KeyValuePair<long, ProjView> pair in projViews)
        {
            ProjView v = pair.Value;
            if (v.go == null || v.interp == null) continue;
            EvaluateAndApplyPosition(v.interp, v.go.transform, null, dt, cfg.projectileHardSnapDistance, 45f, true);
        }
    }

    // 스냅샷 버퍼에서 현재 renderTick 좌표를 계산하고, 임계값에 따라 강제 스냅(Hard Snap) vs 부드러운 보정(Soft Correction)을 분리 적용합니다.
    private void EvaluateAndApplyPosition(RemoteInterpState state, Transform tr, PlayerVisualController visual, float dt, float hardSnapDistance, float maxExpectedSpeed, bool rotateByVelocity)
    {
        Vector3 evaluatedPos;
        bool isExtrapolating;
        if (!state.buffer.Evaluate(renderTick, cfg.maxExtrapolationTicks, out evaluatedPos, out isExtrapolating)) return;

        Vector3 curPos = tr.position;
        float directError = FlatDistance(curPos, evaluatedPos);

        // [강제 스냅 (Hard Snap)] 현재 화면 위치와 목표 보간 좌표의 오차가 임계값 이상이면 즉시 이동합니다.
        if (directError >= hardSnapDistance)
        {
            state.correctionOffset = Vector3.zero;
            tr.position = evaluatedPos;
            if (visual != null) visual.NotifyTeleport(evaluatedPos);
            state.lastEvaluatedPos = evaluatedPos;
            state.hasLastEvaluatedPos = true;
            state.wasExtrapolating = isExtrapolating;
            return;
        }

        // [불연속 구간 감지] 외삽 복귀, 시계 재동기화, 또는 정상 속도를 벗어난 궤적 단차가 생기면 부드러운 보정(Soft Correction)으로 흡수합니다.
        bool exitedExtrapolation = state.wasExtrapolating && !isExtrapolating;
        bool unexpectedJump = state.hasLastEvaluatedPos && FlatDistance(state.lastEvaluatedPos, evaluatedPos) > (maxExpectedSpeed * dt + 0.35f);
        if (exitedExtrapolation || clockResyncedThisFrame || unexpectedJump)
        {
            Vector3 diff = curPos - evaluatedPos;
            diff.y = 0f;
            float err = diff.magnitude;
            if (err >= hardSnapDistance)
            {
                state.correctionOffset = Vector3.zero;
                tr.position = evaluatedPos;
                if (visual != null) visual.NotifyTeleport(evaluatedPos);
                state.lastEvaluatedPos = evaluatedPos;
                state.hasLastEvaluatedPos = true;
                state.wasExtrapolating = isExtrapolating;
                return;
            }
            if (err > cfg.remoteSoftSnapEpsilon)
            {
                state.correctionOffset = diff;
            }
        }

        // 누적된 오차 오프셋이 있다면 지수 감쇠로 부드럽게 0 으로 수렴시킵니다.
        if (state.correctionOffset.sqrMagnitude > 0.000001f)
        {
            state.correctionOffset *= Mathf.Exp(-cfg.remoteSoftCorrectionSpeed * dt);
            if (state.correctionOffset.sqrMagnitude < 0.000001f) state.correctionOffset = Vector3.zero;
        }

        Vector3 finalPos = evaluatedPos + state.correctionOffset;
        if (rotateByVelocity)
        {
            Vector3 moveDelta = finalPos - curPos;
            if (moveDelta.x * moveDelta.x + moveDelta.z * moveDelta.z > 0.00001f)
            {
                RotateToward(tr, moveDelta, dt * 3f);
            }
        }

        tr.position = finalPos;
        state.lastEvaluatedPos = evaluatedPos;
        state.hasLastEvaluatedPos = true;
        state.wasExtrapolating = isExtrapolating;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private void RotateToward(Transform t, Vector3 flatDir, float dt)
    {
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude < 0.0001f) return;
        Quaternion want = Quaternion.LookRotation(flatDir.normalized, Vector3.up) * Quaternion.Euler(0f, cfg.modelYawOffset, 0f);
        t.rotation = Quaternion.Slerp(t.rotation, want, 1f - Mathf.Exp(-cfg.rotateLerpSpeed * dt));
    }

    private void UpdateMobBlink()
    {
        float blink = Mathf.PingPong(Time.time * 6f, 1f);
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.rend == null || v.dead) continue;
            if (v.fusing)
            {
                SetRendColor(v.rend, Color.Lerp(v.baseColor, Color.red, blink));
                v.blinkApplied = true;
            }
            else if (v.blinkApplied)
            {
                SetRendColor(v.rend, v.baseColor);
                v.blinkApplied = false;
            }
        }
    }

    private void UpdateOrbs(uint lastServerTick, float lastSnapshotTime, bool myIsDead)
    {
        float sinceSnap = Mathf.Min(Time.time - lastSnapshotTime, cfg.fixedTickInterval * 2f);
        float tickF = lastServerTick + sinceSnap / Mathf.Max(0.001f, cfg.fixedTickInterval);

        reusableRemoveIds.Clear();
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews)
        {
            int lv;
            if (!orbLevels.TryGetValue(pair.Key, out lv) || lv <= 0) reusableRemoveIds.Add(pair.Key);
        }
        for (int i = 0; i < reusableRemoveIds.Count; i++)
        {
            long id = reusableRemoveIds[i];
            List<GameObject> list = orbViews[id];
            for (int j = 0; j < list.Count; j++) { if (list[j] != null) Destroy(list[j]); }
            orbViews.Remove(id);
        }

        long myId = owner != null ? owner.MyPlayerId : 0;
        Vector3 myPos = owner != null ? owner.MyWorldPosition : Vector3.zero;

        foreach (KeyValuePair<long, int> pair in orbLevels)
        {
            if (pair.Value <= 0) continue;
            Vector3 center;
            bool visible = true;
            if (pair.Key == myId)
            {
                center = MyCharacter != null ? MyCharacter.position : myPos;
                visible = !myIsDead;
            }
            else
            {
                GameObject go;
                if (!otherPlayers.TryGetValue(pair.Key, out go) || go == null) continue;
                center = go.transform.position;
                visible = !otherDead.Contains(pair.Key);
            }

            int n = pair.Value + 1;
            List<GameObject> list;
            if (!orbViews.TryGetValue(pair.Key, out list))
            {
                list = new List<GameObject>();
                orbViews[pair.Key] = list;
            }
            while (list.Count < n) list.Add(CreateOrbPrimitive());
            while (list.Count > n)
            {
                GameObject extra = list[list.Count - 1];
                if (extra != null) Destroy(extra);
                list.RemoveAt(list.Count - 1);
            }
            for (int i = 0; i < n; i++)
            {
                if (list[i] == null) continue;
                if (list[i].activeSelf != visible) list[i].SetActive(visible);
                if (!visible) continue;
                float a = tickF * OrbStep + 2f * Mathf.PI * i / n;
                list[i].transform.position = new Vector3(center.x + OrbOrbit * Mathf.Cos(a), center.y, center.z + OrbOrbit * Mathf.Sin(a));
            }
        }
    }

    private GameObject CreateOrbPrimitive()
    {
        if (sharedOrbMaterial == null) sharedOrbMaterial = CreateRawMaterial(new Color(0.3f, 1f, 1f, 1f));
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "GuardianOrb";
        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.localScale = Vector3.one * 0.8f;
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null) rend.sharedMaterial = sharedOrbMaterial;
        return go;
    }

    // ===== 보스 돌진 전조 바닥 경고 띠 =====
    private ChargeWarningView CreateChargeWarning()
    {
        ChargeWarningView w = new ChargeWarningView();
        w.root = new GameObject("BossChargeWarning");

        GameObject bgObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bgObj.name = "WarningBg";
        Collider bgCol = bgObj.GetComponent<Collider>(); if (bgCol != null) Destroy(bgCol);
        bgObj.transform.SetParent(w.root.transform, false);
        bgObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        w.bgMat = CreateRawMaterial(new Color(1f, 0.1f, 0.1f, 0.2f));
        bgObj.GetComponent<Renderer>().sharedMaterial = w.bgMat;
        w.bgTransform = bgObj.transform;

        GameObject fillObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        fillObj.name = "WarningFill";
        Collider fillCol = fillObj.GetComponent<Collider>(); if (fillCol != null) Destroy(fillCol);
        fillObj.transform.SetParent(w.root.transform, false);
        fillObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        w.fillMat = CreateRawMaterial(new Color(1f, 0.2f, 0.05f, 0.55f));
        fillObj.GetComponent<Renderer>().sharedMaterial = w.fillMat;
        w.fillTransform = fillObj.transform;

        GameObject borderObj = new GameObject("WarningBorder");
        borderObj.transform.SetParent(w.root.transform, false);
        LineRenderer lr = borderObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 4; lr.widthMultiplier = 0.14f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        w.borderMat = CreateRawMaterial(new Color(1f, 0.15f, 0.15f, 0.85f));
        lr.sharedMaterial = w.borderMat;
        w.borderLine = lr;

        w.root.SetActive(false);
        return w;
    }

    private void UpdateBossChargeWarnings(uint lastServerTick, float lastSnapshotTime)
    {
        float sinceSnap = Mathf.Min(Time.time - lastSnapshotTime, cfg.fixedTickInterval * 2f);
        float currentTickF = lastServerTick + sinceSnap / Mathf.Max(0.001f, cfg.fixedTickInterval);

        foreach (MobView v in mobViews.Values)
        {
            bool show = v.kind == 3 && !v.dead && v.bossState == 1 && v.go != null;
            if (!show)
            {
                if (v.chargeWarning != null && v.chargeWarning.root != null && v.chargeWarning.root.activeSelf)
                    v.chargeWarning.root.SetActive(false);
                continue;
            }

            Vector3 start = new Vector3(v.go.transform.position.x, 0f, v.go.transform.position.z);
            Vector3 end = new Vector3(v.chargeTargetPos.x, 0f, v.chargeTargetPos.z);
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.05f)
            {
                if (v.chargeWarning != null && v.chargeWarning.root != null && v.chargeWarning.root.activeSelf)
                    v.chargeWarning.root.SetActive(false);
                continue;
            }

            if (v.chargeWarning == null) v.chargeWarning = CreateChargeWarning();
            ChargeWarningView w = v.chargeWarning;
            if (!w.root.activeSelf) w.root.SetActive(true);

            w.root.transform.position = new Vector3(start.x, 0.07f, start.z);
            w.root.transform.rotation = Quaternion.LookRotation(delta / dist, Vector3.up);

            float remain = Mathf.Max(0f, (float)v.stateEndTick - currentTickF);
            float progress = Mathf.Clamp01(1f - remain / Mathf.Max(1f, v.chargeTotalTicks));
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 24f, progress));

            float width = Mathf.Max(v.radius * 2f, 2f);
            float halfW = width * 0.5f;

            w.bgTransform.localPosition = new Vector3(0f, 0f, dist * 0.5f);
            w.bgTransform.localScale = new Vector3(width, dist, 1f);

            float fillLen = Mathf.Max(0.05f, dist * progress);
            w.fillTransform.localPosition = new Vector3(0f, 0.005f, fillLen * 0.5f);
            w.fillTransform.localScale = new Vector3(width * 0.92f, fillLen, 1f);

            w.borderLine.SetPosition(0, new Vector3(-halfW, 0.01f, 0f));
            w.borderLine.SetPosition(1, new Vector3(-halfW, 0.01f, dist));
            w.borderLine.SetPosition(2, new Vector3(halfW, 0.01f, dist));
            w.borderLine.SetPosition(3, new Vector3(halfW, 0.01f, 0f));

            Color bgCol = new Color(1f, 0.08f, 0.08f, Mathf.Lerp(0.12f, 0.35f, progress) + 0.1f * pulse);
            Color fillCol = new Color(1f, Mathf.Lerp(0.35f, 0.05f, progress), 0.05f, Mathf.Lerp(0.35f, 0.78f, progress));
            Color borderCol = new Color(1f, Mathf.Lerp(0.35f, 0.1f, progress), 0.1f, Mathf.Lerp(0.55f, 1f, progress) * (0.75f + 0.25f * pulse));
            w.bgMat.color = bgCol;
            w.fillMat.color = fillCol;
            w.borderMat.color = borderCol;
            w.borderLine.startColor = borderCol;
            w.borderLine.endColor = borderCol;
        }
    }

    // ===== 사각 안전 구역 및 바닥 비주얼 =====
    private void UpdateSafeBoundLine(float dt)
    {
        float k = 1f - Mathf.Exp(-10f * dt);
        displayedSafeBoundX = Mathf.Lerp(displayedSafeBoundX, targetSafeBoundX, k);
        displayedSafeBoundZ = Mathf.Lerp(displayedSafeBoundZ, targetSafeBoundZ, k);
        SetRectLine(safeBoundLine, displayedSafeBoundX, displayedSafeBoundZ);
        UpdateZoneVisuals(displayedSafeBoundX, displayedSafeBoundZ);
    }

    private LineRenderer CreateSquareLine(string objName, Color color, float width)
    {
        GameObject go = new GameObject(objName);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.loop = true; lr.positionCount = 4; lr.useWorldSpace = true; lr.widthMultiplier = width;
        lr.sharedMaterial = CreateTrackedArenaMaterial(color);
        lr.startColor = color; lr.endColor = color;
        return lr;
    }

    private void SetRectLine(LineRenderer lr, float halfX, float halfZ)
    {
        if (lr == null) return;
        float y = 0.08f;
        lr.SetPosition(0, new Vector3(-halfX, y, -halfZ));
        lr.SetPosition(1, new Vector3(-halfX, y, halfZ));
        lr.SetPosition(2, new Vector3(halfX, y, halfZ));
        lr.SetPosition(3, new Vector3(halfX, y, -halfZ));
    }

    private void CreateArenaVisuals()
    {
        DestroyArenaVisuals();
        arenaVisualsRoot = new GameObject("ArenaVisuals");
        if (cfg.createGuideFloor)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "GuideFloor";
            Collider fc = floor.GetComponent<Collider>(); if (fc != null) Destroy(fc);
            floor.transform.SetParent(arenaVisualsRoot.transform, false);
            floor.transform.position = new Vector3(0f, -0.02f, 0f);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(cfg.mapLimitX * 2f, cfg.mapLimitZ * 2f, 1f);
            Material mat = CreateTrackedArenaMaterial(Color.white);
            Texture2D gridTex = MakeGridTexture();
            arenaOwnedTextures.Add(gridTex);
            mat.mainTexture = gridTex;
            mat.mainTextureScale = new Vector2(cfg.mapLimitX * 2f / 5f, cfg.mapLimitZ * 2f / 5f);
            floor.GetComponent<Renderer>().sharedMaterial = mat;
        }
        if (cfg.showZoneWalls)
        {
            sharedZoneWallMaterial = CreateZoneWallMaterial();
            lastAppliedZonePhase = -1;
            UpdateSafeZonePhaseVisual(0);
            // 4면 모두 단일 Quad(2트라이앵글)로 구성해 Cube 대비 오버드로우 50% 절감 및 앞뒷면 알파 겹침을 제거합니다.
            zoneWalls[0] = CreateZoneWallQuad("ZoneWall_North", Quaternion.identity);
            zoneWalls[1] = CreateZoneWallQuad("ZoneWall_South", Quaternion.Euler(0f, 180f, 0f));
            zoneWalls[2] = CreateZoneWallQuad("ZoneWall_East", Quaternion.Euler(0f, 90f, 0f));
            zoneWalls[3] = CreateZoneWallQuad("ZoneWall_West", Quaternion.Euler(0f, -90f, 0f));
        }
        for (int i = 0; i < 4; i++)
        {
            if (cfg.showOutsideTint) outsideTints[i] = MakeBox("OutsideTint_" + i, cfg.outsideTintColor);
        }
    }

    // [22단계] 반투명 에너지 장막 공용 머티리얼을 생성합니다. (Inspector 오버라이드 → URP 에너지 셰이더 → 기본 반투명 폴백)
    private Material CreateZoneWallMaterial()
    {
        usingEnergyWallShader = false;
        Material overrideMat = zoneWallMaterialOverride != null ? zoneWallMaterialOverride : cfg.zoneWallMaterial;
        if (overrideMat != null)
        {
            Material cloned = new Material(overrideMat);
            arenaOwnedMaterials.Add(cloned);
            usingEnergyWallShader = cloned.HasProperty(PropPulseSpeed) && cloned.HasProperty(PropBaseColor);
            return cloned;
        }

        Shader wallShader = zoneWallShaderOverride != null ? zoneWallShaderOverride : cfg.zoneWallShader;
        if (wallShader == null) wallShader = Shader.Find(SafeZoneShaderName);
        if (wallShader != null)
        {
            Material energyMat = new Material(wallShader);
            energyMat.SetColor(PropBaseColor, cfg.zoneWallColor);
            energyMat.SetColor(PropEdgeColor, cfg.zoneWallEdgeColor);
            energyMat.SetFloat(PropIntensity, cfg.zoneWallIntensity);
            arenaOwnedMaterials.Add(energyMat);
            usingEnergyWallShader = true;
            return energyMat;
        }

        return CreateTrackedArenaMaterial(cfg.zoneWallColor);
    }

    private GameObject CreateZoneWallQuad(string objName, Quaternion rotation)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = objName;
        Collider c = quad.GetComponent<Collider>(); if (c != null) Destroy(c);
        quad.transform.SetParent(arenaVisualsRoot.transform, false);
        quad.transform.localRotation = rotation;
        Renderer rend = quad.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = sharedZoneWallMaterial;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        return quad;
    }

    private Texture2D MakeGridTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                tex.SetPixel(x, y, (x < 2 || y < 2) ? cfg.guideLineColor : cfg.guideFloorColor);
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        return tex;
    }

    private GameObject MakeBox(string objName, Color color)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objName;
        Collider c = box.GetComponent<Collider>(); if (c != null) Destroy(c);
        box.transform.SetParent(arenaVisualsRoot.transform, false);
        Renderer rend = box.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = CreateTrackedArenaMaterial(color);
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        return box;
    }

    private void UpdateZoneVisuals(float halfX, float halfZ)
    {
        float h = cfg.zoneWallHeight;
        float outerX = Mathf.Max(0f, cfg.mapLimitX - halfX);
        float outerZ = Mathf.Max(0f, cfg.mapLimitZ - halfZ);
        // 4개 에너지 장막 Quad 를 사각 안전 구역 경계에 맞춥니다. (스케일 변경 시에도 월드 좌표 셰이더 패턴이 일정하게 유지됩니다)
        SetBox(zoneWalls[0], new Vector3(0f, h * 0.5f, halfZ), new Vector3(halfX * 2f, h, 1f));
        SetBox(zoneWalls[1], new Vector3(0f, h * 0.5f, -halfZ), new Vector3(halfX * 2f, h, 1f));
        SetBox(zoneWalls[2], new Vector3(halfX, h * 0.5f, 0f), new Vector3(halfZ * 2f, h, 1f));
        SetBox(zoneWalls[3], new Vector3(-halfX, h * 0.5f, 0f), new Vector3(halfZ * 2f, h, 1f));

        float midX = halfX + outerX * 0.5f, midZ = halfZ + outerZ * 0.5f, flat = 0.04f;
        SetBox(outsideTints[0], new Vector3(0f, flat, midZ), new Vector3(cfg.mapLimitX * 2f, flat, outerZ));
        SetBox(outsideTints[1], new Vector3(0f, flat, -midZ), new Vector3(cfg.mapLimitX * 2f, flat, outerZ));
        SetBox(outsideTints[2], new Vector3(midX, flat, 0f), new Vector3(outerX, flat, halfZ * 2f));
        SetBox(outsideTints[3], new Vector3(-midX, flat, 0f), new Vector3(outerX, flat, halfZ * 2f));
    }

    private static void SetBox(GameObject box, Vector3 pos, Vector3 scale)
    {
        if (box == null) return;
        bool visible = scale.x > 0.01f && scale.y > 0.001f && scale.z > 0.01f;
        if (box.activeSelf != visible) box.SetActive(visible);
        if (!visible) return;
        box.transform.position = pos;
        box.transform.localScale = scale;
    }

    private void DestroyArenaVisuals()
    {
        if (arenaVisualsRoot != null) Destroy(arenaVisualsRoot);
        arenaVisualsRoot = null;
        sharedZoneWallMaterial = null;
        usingEnergyWallShader = false;
        lastAppliedZonePhase = -1;
        for (int i = 0; i < 4; i++) { zoneWalls[i] = null; outsideTints[i] = null; }
    }

    // ===== 조준선 / 체력바 / 플로팅 텍스트 =====
    private LineRenderer CreateAimLine()
    {
        GameObject go = new GameObject("AimIndicator");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2; lr.useWorldSpace = true; lr.widthMultiplier = 0.15f;
        lr.sharedMaterial = CreateTrackedArenaMaterial(cfg.aimIndicatorColor);
        lr.startColor = cfg.aimIndicatorColor; lr.endColor = cfg.aimIndicatorColor;
        lr.enabled = false;
        return lr;
    }

    private void UpdateAimIndicator(bool myIsDead, bool matchEnded)
    {
        if (aimLine == null) return;
        VirtualJoystick aim = VirtualJoystick.AimStick;
        bool show = aim != null && aim.IsPressed && aim.IsDragging && !myIsDead && !matchEnded && MyCharacter != null;
        if (aimLine.enabled != show) aimLine.enabled = show;
        if (!show) return;
        Vector2 d = aim.AimDirection;
        Vector3 start = MyCharacter.position; start.y = 0.15f;
        aimLine.SetPosition(0, start);
        aimLine.SetPosition(1, start + new Vector3(d.x, 0f, d.y) * cfg.aimIndicatorLength);
    }

    private void UpdateMyBar(bool hasSpawn, bool myIsDead, string nickname, int myLevel, float myHp, float myMaxHp)
    {
        if (myBar == null) return;
        myBar.SetName(string.IsNullOrEmpty(nickname) ? "나" : nickname);
        myBar.SetInfo(myLevel, myHp, myMaxHp, hasSpawn && !myIsDead);
    }

    private WorldHealthBar CreateWorldBar(Transform target, float height, float widthMeters, Color color)
    {
        GameObject prefab = ResolveHealthBarPrefab();
        WorldHealthBar bar;
        if (prefab != null)
        {
            GameObject g = Instantiate(prefab);
            bar = g.GetComponent<WorldHealthBar>();
            if (bar == null) bar = g.AddComponent<WorldHealthBar>();
        }
        else bar = WorldHealthBar.CreateDefault();
        bar.Bind(target, height, widthMeters);
        bar.SetColor(color);
        return bar;
    }

    private static void DestroyBar(WorldHealthBar bar)
    {
        if (bar != null) Destroy(bar.gameObject);
    }

    private void SpawnFloatingSigned(Vector3 pos, int amount, bool isNegative, Color color)
    {
        if (!cfg.enableFloatingText || !IsReady) return;
        FloatingText3D.SpawnSignedInt(ResolveFloatingTextPrefab(), pos, amount, isNegative, color, cfg.floatingTextSize);
    }

    private void SpawnFloatingExp(Vector3 pos, int gain, Color color)
    {
        if (!cfg.enableFloatingText || !IsReady) return;
        FloatingText3D.SpawnExp(ResolveFloatingTextPrefab(), pos, gain, color, cfg.floatingTextSize);
    }

    // ===== [23단계] 투사체·경험치 젬 오브젝트 풀 초기화, 대여, 반납, 정리 =====
    private void InitializeEntityPools()
    {
        if (poolRoot == null)
        {
            GameObject rootGo = new GameObject("ArenaPoolRoot");
            poolRoot = rootGo.transform;
        }

        if (playerProjPool == null)
        {
            playerProjPool = new SimpleObjectPool<ProjView>(
                () => CreateProjectileView(ProjectileKind.Player),
                DestroyProjectileView,
                PlayerProjMaxSize,
                PlayerProjPrewarm
            );
            playerProjPool.Prewarm(PlayerProjPrewarm);
        }

        if (enemyProjPool == null)
        {
            enemyProjPool = new SimpleObjectPool<ProjView>(
                () => CreateProjectileView(ProjectileKind.Enemy),
                DestroyProjectileView,
                EnemyProjMaxSize,
                EnemyProjPrewarm
            );
            enemyProjPool.Prewarm(EnemyProjPrewarm);
        }

        if (bossProjPool == null)
        {
            bossProjPool = new SimpleObjectPool<ProjView>(
                () => CreateProjectileView(ProjectileKind.Boss),
                DestroyProjectileView,
                BossProjMaxSize,
                BossProjPrewarm
            );
            bossProjPool.Prewarm(BossProjPrewarm);
        }

        if (gemPool == null)
        {
            gemPool = new SimpleObjectPool<GameObject>(
                CreateGemObject,
                DestroyGemObject,
                ExpGemMaxSize,
                ExpGemPrewarm
            );
            gemPool.Prewarm(ExpGemPrewarm);
        }
    }

    private void DestroyEntityPools()
    {
        if (playerProjPool != null) { playerProjPool.Clear(); playerProjPool = null; }
        if (enemyProjPool != null) { enemyProjPool.Clear(); enemyProjPool = null; }
        if (bossProjPool != null) { bossProjPool.Clear(); bossProjPool = null; }
        if (gemPool != null) { gemPool.Clear(); gemPool = null; }

        sharedPlayerProjMat = null;
        sharedEnemyProjMat = null;
        sharedBossProjCoreMat = null;
        sharedBossProjAuraMat = null;
        sharedGemFallbackMat = null;

        if (poolRoot != null)
        {
            Destroy(poolRoot.gameObject);
            poolRoot = null;
        }
    }

    private SimpleObjectPool<ProjView> GetProjectilePool(ProjectileKind kind)
    {
        if (kind == ProjectileKind.Boss) return bossProjPool;
        return kind == ProjectileKind.Player ? playerProjPool : enemyProjPool;
    }

    private ProjView CreateProjectileView(ProjectileKind kind)
    {
        GameObject go;
        bool scaleToServer;

        if (kind == ProjectileKind.Boss)
        {
            GameObject bossProjPrefab = ResolveBossProjectilePrefab();
            if (bossProjPrefab != null)
            {
                go = Instantiate(bossProjPrefab, poolRoot);
                scaleToServer = cfg.scalePrefabToServerRadius;
            }
            else
            {
                go = CreateBossProjectileFallbackPooled();
                scaleToServer = true;
            }
            go.name = "PooledProjectile_Boss";
        }
        else
        {
            GameObject playerProjPrefab = ResolvePlayerProjectilePrefab();
            GameObject enemyProjPrefab = ResolveEnemyProjectilePrefab();
            GameObject prefab = kind == ProjectileKind.Player
                ? playerProjPrefab
                : (enemyProjPrefab != null ? enemyProjPrefab : playerProjPrefab);

            if (prefab != null)
            {
                go = Instantiate(prefab, poolRoot);
                scaleToServer = cfg.scalePrefabToServerRadius;
            }
            else
            {
                Material sharedMat = GetSharedProjectileMaterial(kind);
                go = CreateSharedPrimitiveVisual(PrimitiveType.Sphere, sharedMat, Vector3.one, poolRoot);
                scaleToServer = true;
            }
            go.name = kind == ProjectileKind.Player ? "PooledProjectile_Player" : "PooledProjectile_Enemy";
        }

        TrailRenderer[] trails = go.GetComponentsInChildren<TrailRenderer>(true);
        ParticleSystem[] particles = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            if (particles[i] != null) particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        go.SetActive(false);

        return new ProjView
        {
            go = go,
            kind = kind,
            interp = new RemoteInterpState(cfg.snapshotBufferCapacity),
            originalScale = go.transform.localScale,
            scaleToServer = scaleToServer,
            trails = trails,
            particles = particles
        };
    }

    private ProjView AcquireProjectile(ProjectileKind kind, Vector3 pos)
    {
        SimpleObjectPool<ProjView> pool = GetProjectilePool(kind);
        if (pool == null) return null;
        ProjView v = pool.Get();
        if (v == null || v.go == null) return null;

        v.go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        v.go.transform.localScale = v.originalScale;
        if (v.interp != null) v.interp.ClearForReconnect();
        v.go.SetActive(true);

        // 재사용 시 직전 투사체의 TrailRenderer 잔상과 ParticleSystem 잔여 입자를 완벽히 비웁니다.
        if (v.trails != null)
        {
            for (int i = 0; i < v.trails.Length; i++)
            {
                if (v.trails[i] != null) v.trails[i].Clear();
            }
        }
        if (v.particles != null)
        {
            for (int i = 0; i < v.particles.Length; i++)
            {
                ParticleSystem ps = v.particles[i];
                if (ps == null) continue;
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Clear(false);
                ps.Play(false);
            }
        }
        return v;
    }

    private void ReleaseProjectile(ProjView v)
    {
        if (v == null || v.go == null) return;
        if (v.particles != null)
        {
            for (int i = 0; i < v.particles.Length; i++)
            {
                if (v.particles[i] != null) v.particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        if (v.trails != null)
        {
            for (int i = 0; i < v.trails.Length; i++)
            {
                if (v.trails[i] != null) v.trails[i].Clear();
            }
        }
        if (v.interp != null) v.interp.ClearForReconnect();
        v.go.transform.localScale = v.originalScale;
        v.go.SetActive(false);

        SimpleObjectPool<ProjView> pool = GetProjectilePool(v.kind);
        if (pool != null) pool.Release(v);
        else Destroy(v.go);
    }

    private void ReleaseAllProjectiles()
    {
        foreach (KeyValuePair<long, ProjView> pair in projViews)
        {
            ReleaseProjectile(pair.Value);
        }
        projViews.Clear();
    }

    private static void DestroyProjectileView(ProjView v)
    {
        if (v != null && v.go != null) Destroy(v.go);
    }

    private GameObject CreateGemObject()
    {
        GameObject prefab = ResolveExpGemPrefab();
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, poolRoot);
        }
        else
        {
            if (sharedGemFallbackMat == null) sharedGemFallbackMat = CreateTrackedArenaMaterial(new Color(1f, 0.9f, 0.1f, 1f));
            go = CreateSharedPrimitiveVisual(PrimitiveType.Sphere, sharedGemFallbackMat, Vector3.one * 0.5f, poolRoot);
        }
        go.name = "PooledExpGem";
        gemOriginalScale = go.transform.localScale;
        go.SetActive(false);
        return go;
    }

    private void ReleaseGem(GameObject go)
    {
        if (go == null) return;
        go.transform.localScale = gemOriginalScale;
        go.SetActive(false);
        if (gemPool != null) gemPool.Release(go);
        else Destroy(go);
    }

    private static void DestroyGemObject(GameObject go)
    {
        if (go != null) Destroy(go);
    }

    private Material GetSharedProjectileMaterial(ProjectileKind kind)
    {
        if (kind == ProjectileKind.Player)
        {
            if (sharedPlayerProjMat == null) sharedPlayerProjMat = CreateTrackedArenaMaterial(new Color(1f, 0.9f, 0.2f, 1f));
            return sharedPlayerProjMat;
        }
        if (sharedEnemyProjMat == null) sharedEnemyProjMat = CreateTrackedArenaMaterial(new Color(1f, 0.2f, 0.8f, 1f));
        return sharedEnemyProjMat;
    }

    private GameObject CreateBossProjectileFallbackPooled()
    {
        if (sharedBossProjCoreMat == null) sharedBossProjCoreMat = CreateTrackedArenaMaterial(new Color(1f, 0.15f, 0.45f, 1f));
        if (sharedBossProjAuraMat == null) sharedBossProjAuraMat = CreateTrackedArenaMaterial(new Color(0.85f, 0.05f, 0.6f, 0.42f));

        GameObject root = CreateSharedPrimitiveVisual(PrimitiveType.Sphere, sharedBossProjCoreMat, Vector3.one, poolRoot);
        GameObject aura = CreateSharedPrimitiveVisual(PrimitiveType.Sphere, sharedBossProjAuraMat, Vector3.one * 1.45f, root.transform);
        aura.name = "Aura";
        aura.transform.localPosition = Vector3.zero;
        return root;
    }

    private static GameObject CreateSharedPrimitiveVisual(PrimitiveType type, Material sharedMat, Vector3 scale, Transform parent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Collider col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localScale = scale;
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = sharedMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }
        return go;
    }

    // ===== 엔티티 생성 내부 도우미 =====
    private GameObject SpawnOtherPlayer(long playerId, Vector3 pos)
    {
        GameObject obj = CreatePlayerVisual(false);
        obj.transform.position = pos;
        obj.name = "OtherPlayer_" + playerId;
        otherPlayers[playerId] = obj;
        RemoteInterpState interp = new RemoteInterpState(cfg.snapshotBufferCapacity);
        interp.HardReset(latestClockServerTick, pos);
        if (!hasInterpClock) interp.pendingHardSnap = true;
        otherInterps[playerId] = interp;
        otherVisuals[playerId] = AttachVisual(obj, true, false, false, 0f);
        WorldHealthBar bar = CreateWorldBar(obj.transform, cfg.playerHealthBarOffset, cfg.playerBarWidth, cfg.enemyBarColor);
        string displayLabel = GameModeCatalog.FormatPlayerLabel(playerId);
        bar.SetName(displayLabel);
        otherBars[playerId] = bar;
        Debug.Log("[상대 입장] " + displayLabel + " 캐릭터를 생성했습니다. 위치 = " + pos);
        if (owner != null) owner.NotifyOtherPlayerEntered(playerId);
        return obj;
    }

    private PlayerVisualController AttachVisual(GameObject go, bool isPlayer, bool isLocal, bool isBoss, float radius)
    {
        PlayerVisualController pv = go.GetComponent<PlayerVisualController>();
        if (pv == null) pv = go.AddComponent<PlayerVisualController>();
        pv.Init(isPlayer, isLocal, isBoss, radius);
        pv.SetTuning(cfg.rotateLerpSpeed, cfg.modelYawOffset);
        return pv;
    }

    private GameObject CreatePlayerVisual(bool isLocal)
    {
        GameObject specific = isLocal ? ResolveLocalPlayerPrefab() : ResolveRemotePlayerPrefab();
        if (specific != null) return Instantiate(specific);
        GameObject sharedPrefab = ResolvePlayerPrefab();
        if (sharedPrefab != null)
        {
            GameObject shared = Instantiate(sharedPrefab);
            if (cfg.tintSharedPlayerPrefab) TintRenderers(shared, isLocal ? cfg.localTintColor : cfg.remoteTintColor);
            return shared;
        }
        Material mat;
        GameObject fallback = CreatePrimitiveVisual(PrimitiveType.Cube, isLocal ? new Color(0.2f, 0.4f, 1f, 1f) : new Color(1f, 0.2f, 0.2f, 1f), Vector3.one, out mat);
        if (mat != null) arenaOwnedMaterials.Add(mat);
        return fallback;
    }

    private MobView CreateMobView(int kind, Vector3 pos, float serverRadius)
    {
        GameObject prefab = kind == 1 ? ResolveItemCapsulePrefab() : (kind == 2 ? ResolveMonsterPrefab() : ResolveBossPrefab());
        GameObject go;
        Color baseColor;
        bool scaleToServer;
        Material ownedMat = null;

        if (prefab != null)
        {
            go = Instantiate(prefab, pos, Quaternion.identity);
            scaleToServer = cfg.scalePrefabToServerRadius;
            baseColor = Color.white;
        }
        else
        {
            scaleToServer = true;
            if (kind == 1) { baseColor = new Color(0.2f, 0.9f, 1f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Cube, baseColor, Vector3.one, out ownedMat); }
            else if (kind == 2) { baseColor = new Color(1f, 0.6f, 0.1f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Sphere, baseColor, Vector3.one, out ownedMat); }
            else { baseColor = new Color(0.6f, 0.2f, 0.9f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Cylinder, baseColor, Vector3.one, out ownedMat); }
        }
        go.transform.position = pos;
        go.name = "Mob_kind" + kind;
        Renderer rend = go.GetComponentInChildren<Renderer>();
        if (prefab != null && rend != null) baseColor = GetRendColor(rend);
        PlayerVisualController pv = AttachVisual(go, false, false, kind == 3, kind == 3 ? serverRadius : 0f);
        RemoteInterpState interp = new RemoteInterpState(cfg.snapshotBufferCapacity);
        interp.HardReset(latestClockServerTick, pos);
        if (!hasInterpClock) interp.pendingHardSnap = true;
        return new MobView
        {
            go = go, rend = rend, baseColor = baseColor, interp = interp, fusing = false,
            kind = kind, radius = serverRadius, scaleToServer = scaleToServer, visual = pv, ownedMat = ownedMat
        };
    }

    private bool IsBossProjectileOwner(long ownerId, out MobView bossView)
    {
        MobView mv;
        if (mobViews.TryGetValue(ownerId, out mv) && mv != null && mv.kind == 3)
        {
            bossView = mv;
            return true;
        }
        if (ownerId >= BossOwnerIdThreshold)
        {
            bossView = null;
            foreach (MobView candidate in mobViews.Values)
            {
                if (candidate != null && candidate.kind == 3 && !candidate.dead && candidate.go != null)
                {
                    bossView = candidate;
                    break;
                }
            }
            return true;
        }
        bossView = null;
        return false;
    }

    // ===== 머티리얼 / 기본 도형 / 리소스 정리 도우미 =====
    private Material CreateTrackedArenaMaterial(Color color)
    {
        Material mat = CreateRawMaterial(color);
        arenaOwnedMaterials.Add(mat);
        return mat;
    }

    private static Material CreateRawMaterial(Color color)
    {
        Shader sh = Shader.Find("Sprites/Default");
        Material mat = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
        mat.color = color;
        return mat;
    }

    private static GameObject CreatePrimitiveVisual(PrimitiveType type, Color color, Vector3 scale, out Material createdMat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Collider col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
        go.transform.localScale = scale;
        createdMat = CreateRawMaterial(color);
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null) rend.sharedMaterial = createdMat;
        return go;
    }

    private void DisposeOwnedAssets()
    {
        for (int i = 0; i < arenaOwnedMaterials.Count; i++)
        {
            if (arenaOwnedMaterials[i] != null) Destroy(arenaOwnedMaterials[i]);
        }
        arenaOwnedMaterials.Clear();

        for (int i = 0; i < arenaOwnedTextures.Count; i++)
        {
            if (arenaOwnedTextures[i] != null) Destroy(arenaOwnedTextures[i]);
        }
        arenaOwnedTextures.Clear();
    }

    private static void TintRenderers(GameObject go, Color color)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < rends.Length; i++) SetRendColor(rends[i], color);
    }

    private static void SetRendColor(Renderer r, Color c)
    {
        if (r == null) return;
        Material m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    private static Color GetRendColor(Renderer r)
    {
        if (r == null) return Color.white;
        Material m = r.sharedMaterial;
        if (m == null) return Color.white;
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }

    private static string MobName(int kind)
    {
        if (kind == 1) return "에너지 캡슐";
        if (kind == 2) return "경비 드론";
        return "아레나 워든";
    }

    // Unity Input System 과 레거시 입력 설정 모두에서 안전하게 Q/E 관전 전환 키를 감지합니다.
    private static bool IsKeyPressedThisFrame(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (key == KeyCode.Q && kb.qKey.wasPressedThisFrame) return true;
            if (key == KeyCode.E && kb.eKey.wasPressedThisFrame) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(key)) return true;
#endif
        return false;
    }

    // ===== 프리팹 오버라이드 해석기 (오버라이드 우선, 없으면 NetworkManager 설정 사용) =====
    private GameObject ResolveLocalPlayerPrefab() { return localPlayerPrefabOverride != null ? localPlayerPrefabOverride : cfg.localPlayerPrefab; }
    private GameObject ResolveRemotePlayerPrefab() { return remotePlayerPrefabOverride != null ? remotePlayerPrefabOverride : cfg.remotePlayerPrefab; }
    private GameObject ResolvePlayerPrefab() { return playerPrefabOverride != null ? playerPrefabOverride : cfg.playerPrefab; }
    private GameObject ResolveItemCapsulePrefab() { return itemCapsulePrefabOverride != null ? itemCapsulePrefabOverride : cfg.itemCapsulePrefab; }
    private GameObject ResolveMonsterPrefab() { return monsterPrefabOverride != null ? monsterPrefabOverride : cfg.monsterPrefab; }
    private GameObject ResolveBossPrefab() { return bossPrefabOverride != null ? bossPrefabOverride : cfg.bossPrefab; }
    private GameObject ResolvePlayerProjectilePrefab() { return playerProjectilePrefabOverride != null ? playerProjectilePrefabOverride : cfg.playerProjectilePrefab; }
    private GameObject ResolveEnemyProjectilePrefab() { return enemyProjectilePrefabOverride != null ? enemyProjectilePrefabOverride : cfg.enemyProjectilePrefab; }
    private GameObject ResolveBossProjectilePrefab() { return bossProjectilePrefabOverride != null ? bossProjectilePrefabOverride : cfg.bossProjectilePrefab; }
    private GameObject ResolveExpGemPrefab() { return expGemPrefabOverride != null ? expGemPrefabOverride : cfg.expGemPrefab; }
    private GameObject ResolveHealthBarPrefab() { return healthBarPrefabOverride != null ? healthBarPrefabOverride : cfg.healthBarPrefab; }
    private GameObject ResolveFloatingTextPrefab() { return floatingTextPrefabOverride != null ? floatingTextPrefabOverride : cfg.floatingTextPrefab; }
}
