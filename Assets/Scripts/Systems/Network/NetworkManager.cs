// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;                 // protocol.proto 가 만들어 준 패킷 양식입니다.
using Google.Protobuf;              // 패킷 포장/개봉 도구입니다.
using NativeWebSocket;              // 실시간 통신(WebSocket) 라이브러리입니다.
using System;                       // 기본 도구(예외 처리, Action 등)입니다.
using System.Collections;           // 코루틴에 필요합니다.
using System.Collections.Generic;   // Dictionary, List 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems;     // 마우스가 UI 위에 있는지 확인하는 도구입니다.
using UnityEngine.Networking;       // 유니티의 HTTP 통신 도구입니다.
using UnityEngine.SceneManagement;  // 씬 전환 감지 도구입니다.
using UnityEngine.Serialization;    // 이름을 바꾼 Inspector 칸이 옛 연결을 이어받게 하는 도구입니다.
// [이름 충돌 해결] Vector3 라고만 쓰면 유니티 것을 뜻하도록 정해 둡니다.
using Vector3 = UnityEngine.Vector3;

// [개발/로컬 전용] 로컬(localhost / 127.0.0.1) 또는 에디터 테스트 환경에서 자체 서명 SSL 인증서를 허용하는 CertificateHandler 입니다.
public class DevAcceptAllCertificates : CertificateHandler
{
    protected override bool ValidateCertificate(byte[] certificateData) { return true; } // 지정된 로컬 개발 요청에서만 통과시킵니다.
}

// 네트워크 통신(HTTP 로그인, WebSocket 송수신, 자동 재접속), 20Hz 클라이언트 예측/서버 재조정,
// 씬 전환 및 HUD 용 권위 상태 관리를 전담하는 싱글톤 매니저입니다.
// 인게임 월드 오브젝트(플레이어·몬스터·보스·투사체·보석·수호 구체·유성 장판·안전 구역·카메라)는
// 씬 종속 매니저인 ArenaManager.cs 로 완전히 위임합니다.
public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance { get; private set; } // 게임 전체에서 딱 한 명만 존재하는 싱글톤입니다.
    public const int MaxRoomPlayers = 6;                        // 서버 방 정원입니다. (서버 maxRoomPlayers 와 같아야 합니다)

    [Header("씬 이름 (Build Settings 에 등록된 이름과 같아야 합니다)")]
    [SerializeField] private string titleSceneName = "TitleScene";       // 로그인 화면 씬 이름입니다.
    [SerializeField] private string lobbySceneName = "LobbyScene";       // 로비 씬 이름입니다.
    [SerializeField] private string gameSceneName = "Game_BattleRoyale"; // 인게임 씬 이름입니다.

    [Header("타이틀")]
    [SerializeField] private bool autoLoginOnTitle = false; // 켜면 TitleScene 시작 때 버튼 없이 자동 로그인합니다.

    [Header("서버 주소")]
    [SerializeField] private string httpBaseUrl = "https://localhost"; // 로그인용 HTTP(S) 주소입니다.
    [SerializeField] private string wsUrl = "wss://localhost/ws";      // 실시간 WebSocket(S) 주소입니다.

    [Header("보안(개발/로컬 테스트용) - 외부 도메인 출시 빌드에는 적용되지 않습니다")]
    [SerializeField] private bool allowSelfSignedInEditor = true;     // 에디터에서 자체 서명 인증서를 신뢰합니다.
    [SerializeField] private bool allowSelfSignedForLocalhost = true; // localhost / 127.0.0.1 요청에 한해 빌드 실행 파일에서도 로컬 자체 서명 인증서를 신뢰합니다.

    [Header("이동 (서버 값과 같아야 합니다)")]
    [SerializeField] private float moveSpeed = 5f;   // 기본 이동 속도(m/초)입니다. 서버 serverMoveSpeed 와 같아야 합니다.
    [SerializeField] private float mapLimitX = 50f;  // 가로(X) 맵 경계입니다. 서버 mapLimitX(50) 와 같아야 합니다. (100m)
    [SerializeField] private float mapLimitZ = 25f;  // 세로(Z) 맵 경계입니다. 서버 mapLimitZ(25) 와 같아야 합니다. (50m)

    [Header("고정 틱 (서버 fixedDeltaTime 0.05초와 같아야 합니다)")]
    [SerializeField] private float fixedTickInterval = 0.05f; // 한 틱의 길이(초)입니다.
    [SerializeField] private int maxCatchUpTicks = 5;         // 한 프레임에 따라잡을 수 있는 최대 틱 수입니다.

    [Header("서버 재조정 설정")]
    [SerializeField] private float reconcileTolerance = 0.05f; // 같은 번호 기준 오차가 이 값(m) 이하면 일치로 봅니다.
    [SerializeField] private float hardSnapDistance = 3f;      // 오차가 이 값(m) 이상이면 즉시 서버 위치로 강제 스냅(Hard Snap)합니다.
    [SerializeField] private float offsetDecay = 12f;          // 임계값 미만 오차(Soft Correction)로 생긴 화면 어긋남이 줄어드는 속도입니다.
    [SerializeField] private float postSnapGraceSeconds = 0.5f; // 재접속·부활 강제 스냅 직후 지연 패킷 오차를 안정화하는 유예 시간(초)입니다.

    [Header("공격 입력")]
    [SerializeField] private float attackSendInterval = 0.1f; // 공격 버튼을 누르고 있을 때 패킷을 보내는 간격(초)입니다.

    [Header("조준선 (ArenaManager 전달용)")]
    [SerializeField] private float aimIndicatorLength = 8f;   // 조준선의 길이(m)입니다.
    [SerializeField] private Color aimIndicatorColor = new Color(1f, 1f, 0.3f, 0.85f); // 조준선 색입니다.

    [Header("레벨업 카드 선택 (서버 choiceTimeout 200틱 = 10초와 같아야 합니다)")]
    [SerializeField] private float levelUpChoiceSeconds = 10f;  // 서버가 자동 선택하기까지의 제한시간(초)입니다.
    [SerializeField] private bool enableLegacyCardKeys = false; // 켜면 NetworkManager 가 1,2,3 키를 직접 처리합니다.

    [Header("카메라 (ArenaManager 전달용)")]
    [SerializeField] private bool followCamera = true;                          // 켜면 Camera.main 이 내 캐릭터를 따라다닙니다.
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 35f, -18f); // 내 캐릭터 기준 카메라 위치입니다.
    [SerializeField] private float spectateFollowSpeed = 8f;                    // 관전 중 카메라가 대상을 따라가는 부드러움입니다.

    [Header("플레이어 프리팹 (ArenaManager 전달용, 비워 두면 기본 큐브)")]
    [FormerlySerializedAs("myCharacterPrefab")]
    [SerializeField] private GameObject localPlayerPrefab;
    [FormerlySerializedAs("otherPlayerPrefab")]
    [SerializeField] private GameObject remotePlayerPrefab;
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private bool tintSharedPlayerPrefab = true;
    [SerializeField] private Color localTintColor = new Color(0.4f, 0.6f, 1f, 1f);
    [SerializeField] private Color remoteTintColor = new Color(1f, 0.4f, 0.4f, 1f);

    [Header("PvE 프리팹 (ArenaManager 전달용, 비워 두면 기본 도형)")]
    [FormerlySerializedAs("mobBoxPrefab")]
    [SerializeField] private GameObject itemCapsulePrefab;
    [FormerlySerializedAs("mobDronePrefab")]
    [SerializeField] private GameObject monsterPrefab;
    [FormerlySerializedAs("mobBossPrefab")]
    [SerializeField] private GameObject bossPrefab;

    [Header("투사체 / 드롭 프리팹 (ArenaManager 전달용)")]
    [FormerlySerializedAs("projectilePrefab")]
    [SerializeField] private GameObject playerProjectilePrefab;
    [SerializeField] private GameObject enemyProjectilePrefab;
    [SerializeField] private GameObject bossProjectilePrefab;
    [FormerlySerializedAs("gemPrefab")]
    [SerializeField] private GameObject expGemPrefab;
    [SerializeField] private bool scalePrefabToServerRadius = false;

    [Header("움직임 보간 / 회전 (ArenaManager 전달용)")]
    [SerializeField] private float otherPlayerLerpSpeed = 15f;
    [SerializeField] private float mobLerpSpeed = 15f;
    [SerializeField] private float bossChargeLerpSpeed = 35f;
    [SerializeField] private float projectileLerpSpeed = 30f;
    [SerializeField] private float rotateLerpSpeed = 12f;
    [SerializeField] private float modelYawOffset = 0f;

    [Header("스냅샷 보간 및 오차 보정 (21단계, ArenaManager 전달용)")]
    [SerializeField] private float interpolationBackTicks = 2.0f;     // 최신 server_tick 대비 보간 지연 틱 (2틱 = 100ms)
    [SerializeField] private float maxExtrapolationTicks = 1.5f;      // 패킷 지연 시 허용하는 최대 외삽 틱 (1.5틱 = 75ms)
    [SerializeField] private float maxClockDesyncTicks = 6.0f;        // 보간 시계가 이 값(6틱 = 300ms) 이상 벌어지면 즉시 재동기화합니다.
    [SerializeField] private float clockDriftCorrectionRate = 4.0f;   // 미세 지터·시계 편차를 부드럽게 흡수하는 속도 보정 계수입니다.
    [SerializeField] private float remoteHardSnapDistance = 4.0f;     // 원격 플레이어·몬스터·보스 강제 스냅 임계값(m)입니다.
    [SerializeField] private float projectileHardSnapDistance = 8.0f; // 고속 투사체 강제 스냅 임계값(m)입니다.
    [SerializeField] private float remoteSoftSnapEpsilon = 0.02f;     // 미세 오차 무시 임계값(m)입니다.
    [SerializeField] private float remoteSoftCorrectionSpeed = 14.0f; // 원격 엔티티 부드러운 보정 감쇠 속도입니다.
    [SerializeField] private int snapshotBufferCapacity = 16;         // 엔티티별 링 버퍼 크기입니다. (16칸 = 0.8초)

    [Header("월드 체력바 (ArenaManager 전달용)")]
    [SerializeField] private GameObject healthBarPrefab;
    [SerializeField] private float playerHealthBarOffset = 1.8f;
    [SerializeField] private float monsterHealthBarOffset = 1.6f;
    [SerializeField] private float bossHealthBarOffset = 3.2f;
    [SerializeField] private float playerBarWidth = 3f;
    [SerializeField] private float mobBarWidth = 2.4f;
    [SerializeField] private float bossBarWidth = 5f;
    [SerializeField] private Color myBarColor = new Color(0.25f, 0.9f, 0.3f, 1f);
    [SerializeField] private Color enemyBarColor = new Color(0.95f, 0.2f, 0.2f, 1f);
    [SerializeField] private Color mobBarColor = new Color(1f, 0.6f, 0.1f, 1f);
    [SerializeField] private Color bossBarColor = new Color(0.65f, 0.25f, 0.95f, 1f);

    [Header("플로팅 텍스트 (ArenaManager 전달용)")]
    [SerializeField] private bool enableFloatingText = true;
    [SerializeField] private GameObject floatingTextPrefab;
    [SerializeField] private float floatingTextSize = 8f;
    [SerializeField] private float floatingTextHeight = 2.2f;
    [SerializeField] private Color damageColor = new Color(1f, 0.95f, 0.4f, 1f);
    [SerializeField] private Color myDamageColor = new Color(1f, 0.25f, 0.25f, 1f);
    [SerializeField] private Color healColor = new Color(0.3f, 1f, 0.4f, 1f);
    [SerializeField] private Color expColor = new Color(0.3f, 0.95f, 1f, 1f);

    [Header("아레나 비주얼 (ArenaManager 전달용)")]
    [SerializeField] private bool createGuideFloor = true;
    [SerializeField] private Color guideFloorColor = new Color(0.12f, 0.14f, 0.18f, 1f);
    [SerializeField] private Color guideLineColor = new Color(0.25f, 0.32f, 0.42f, 1f);
    [SerializeField] private bool showZoneWalls = true;
    [SerializeField] private float zoneWallHeight = 8f;
    [SerializeField] private Color zoneWallColor = new Color(1f, 0.14f, 0.24f, 0.34f);
    [SerializeField] private Color zoneWallEdgeColor = new Color(1f, 0.42f, 0.25f, 0.95f);
    [SerializeField] private float zoneWallIntensity = 1.35f;
    [SerializeField] private Material zoneWallMaterial; // (선택) 직접 연결 시 커스텀 에너지 장막 머티리얼을 우선 사용합니다.
    [SerializeField] private Shader zoneWallShader;     // (권장) SafeZoneWall.shader 연결 시 모바일 빌드 스트리핑을 방지합니다.
    [SerializeField] private bool showOutsideTint = true;
    [SerializeField] private Color outsideTintColor = new Color(1f, 0.1f, 0.1f, 0.22f);

    [Header("안티치트 테스트용 (출시 빌드에서는 반드시 끄세요)")]
    [SerializeField] private bool enableCheatTestKeys = true;
    [SerializeField] private float speedHackMultiplier = 3f;

    [Header("자동 재접속(Auto-Reconnect) 설정")]
    [SerializeField] private int maxReconnectAttempts = 8;
    [SerializeField] private float baseReconnectDelay = 1f;
    [SerializeField] private float maxReconnectDelay = 15f;
    [SerializeField] private float connectTimeout = 5f;
    [SerializeField] private int reLoginEvery = 3;

    // ===== 내 정보 =====
    public long MyPlayerId { get; private set; } = 0;
    public bool IsLoggedIn { get; private set; } = false;
    public PlayerProfileData PlayerProfile { get { return playerProfile; } } // [24단계] 로그인 시 동기화되는 유저 경제·장착 프로필입니다.
    public bool IsConnected { get { return websocket != null && websocket.State == WebSocketState.Open; } }
    public Vector3 MyWorldPosition
    {
        get { return (arena != null && arena.MyCharacter != null) ? arena.MyCharacter.position : predictedPos; }
    }
    public string Nickname { get; private set; } = "";
    private const string NicknamePrefsKey = "player_nickname";
    private const string SelectedGameModePrefsKey = "selected_game_mode";
    private const int MaxNicknameLength = 12;

    // ===== [30단계] 선택 게임 모드 및 현재 방 규칙 메타데이터 =====
    public GameMode SelectedGameMode { get; private set; } = GameMode.BattleRoyale;
    public GameMode ActiveRoomGameMode { get; private set; } = GameMode.BattleRoyale;
    public int LobbyMaxPlayers { get { return lobbyMaxPlayers > 0 ? lobbyMaxPlayers : GameModeCatalog.Find(SelectedGameMode).MaxPlayers; } }
    public float CurrentMatchDurationSeconds { get { return GameModeCatalog.Find(ActiveRoomGameMode).DurationSeconds; } }

    public void SetSelectedGameMode(GameMode mode)
    {
        GameModeDef def = GameModeCatalog.Find(mode);
        SelectedGameMode = def.Mode;
        PlayerPrefs.SetString(SelectedGameModePrefsKey, def.QueryKey);
        PlayerPrefs.Save();
        if (!IsMatchmaking && !arenaReady)
        {
            ActiveRoomGameMode = def.Mode;
            lobbyMaxPlayers = def.MaxPlayers;
        }
        OnGameModeChanged?.Invoke(SelectedGameMode);
    }

    public void SetNickname(string value)
    {
        string v = string.IsNullOrEmpty(value) ? "" : value.Trim();
        if (v.Length > MaxNicknameLength) v = v.Substring(0, MaxNicknameLength);
        Nickname = v;
        PlayerPrefs.SetString(NicknamePrefsKey, v);
        PlayerPrefs.Save();
    }

    // ===== 타이틀/로비 UI 가 조회하는 공개 프로퍼티들 =====
    public bool IsTitleLogging { get { return isTitleLogging; } }
    public bool LoginFailedFinal { get { return loginFailedFinal; } }
    public int LoginAttempt { get { return loginAttempt; } }
    public int MaxLoginAttempts { get { return maxReconnectAttempts; } }
    public bool IsMatchStarting { get { return matchStarting; } }
    public bool IsMatchmaking { get { return matchStarting || isWaitingInLobby; } }
    public int LobbyPlayerCount { get { return lobbyPlayerCount; } }
    public string LastMatchError { get { return lastMatchError; } }

    // ===== HUD 가 조회하는 공개 프로퍼티들 (읽기 전용) =====
    public float MyHp { get { return myHp; } }
    public float MyMaxHp { get { return myMaxHp; } }
    public int MyLevel { get { return myLevel; } }
    public int MyExp { get { return myExp; } }
    public int MyNextExp { get { return myNextExp; } }
    public int CurrentPhase { get { return phase; } }
    public float CurrentMatchTime { get { return matchTime; } }
    public float CurrentSafeBoundX { get { return currentSafeBoundX; } }
    public float CurrentSafeBoundZ { get { return currentSafeBoundZ; } }
    // [22단계] 서버의 stepZoneLocked 판정(|x| > safeBoundX || |z| > safeBoundZ)과 동일하게 자기장 밖 여부를 반환합니다.
    public bool IsOutsideSafeZone
    {
        get
        {
            if (!hasSpawn || myIsDead || matchEnded) return false;
            Vector3 pos = MyWorldPosition;
            return Mathf.Abs(pos.x) > currentSafeBoundX || Mathf.Abs(pos.z) > currentSafeBoundZ;
        }
    }
    public bool IsMyDead { get { return myIsDead; } }
    public bool IsMatchEnded { get { return matchEnded; } }
    public int[] MyCardLevels { get { return myCardLevels; } }
    public IList<string> PendingChoices { get { return pendingChoices; } }
    public MatchEnd LastMatchEnd { get { return lastMatchEnd; } }
    public MatchRewardResult LastMatchReward { get { return lastMatchReward; } } // [25단계] DB 정산 완료된 최근 매치 보상 결과입니다.
    public float LevelUpChoiceStartTime { get { return levelUpChoiceStartTime; } }
    public float LevelUpChoiceDuration { get { return levelUpChoiceSeconds; } }
    public float LevelUpChoiceRemainingRatio
    {
        get
        {
            if (pendingChoices == null || levelUpChoiceSeconds <= 0f) return 0f;
            float elapsed = Time.time - levelUpChoiceStartTime;
            return Mathf.Clamp01(1f - elapsed / levelUpChoiceSeconds);
        }
    }

    // ===== 관전 관련 공개 프로퍼티와 메서드 (ArenaManager 로 위임) =====
    public bool IsSpectating { get { return arenaReady && myIsDead && !matchEnded; } }
    public long SpectateTargetId { get { return arena != null ? arena.SpectateTargetId : 0; } }
    public int SpectateCandidateCount { get { return arena != null ? arena.SpectateCandidateCount : 0; } }
    public void SpectateNext() { if (arena != null) arena.SpectateNext(); }
    public void SpectatePrev() { if (arena != null) arena.SpectatePrev(); }

    // ===== 외부에 알려 주는 신호(이벤트) =====
    public event Action<long, Vector3> OnOtherPlayerMoved;
    public event Action<long> OnOtherPlayerEntered;
    public event Action<long> OnOtherPlayerLeft;
    public event Action<Vector3> OnPositionCorrected;
    public event Action OnReconnecting;
    public event Action OnConnected;
    public event Action OnConnectionFailed;
    public event Action<IList<string>> OnLevelUpChoices;
    public event Action<MatchEnd> OnMatchEnded;
    public event Action<MatchRewardResult> OnMatchRewardSettled; // [25단계] DB 보상 정산 완료 시 결과 UI 갱신용 이벤트입니다.
    public event Action<float, bool> OnMyDamaged; // [22단계] (피해량, 자기장 밖 여부) 를 HUD 경고 비네트에 알립니다.
    public event Action<PlayerProfileData> OnProfileUpdated; // [24단계] 로그인/재화 갱신 시 유저 프로필 변경을 UI 에 알립니다.
    public event Action<GameMode> OnGameModeChanged; // [30단계] 로비에서 선택 게임 모드가 변경되었음을 UI 에 알립니다.

    // ===== 입력 기록(큐) 한 칸의 양식 =====
    private sealed class InputRecord
    {
        public uint seq;
        public Vector2 dir;
        public float mult;
        public Vector3 endPos;
    }

    // ===== 내부 참조 및 네트워크 상태 변수 =====
    private ArenaManager arena;                           // 현재 인게임 씬의 월드 비주얼 담당자입니다.
    private readonly PlayerProfileData playerProfile = new PlayerProfileData(); // [24단계] 유저 경제·인벤토리 프로필 보관함입니다.
    private string deviceId = "";
    private string sessionToken = "";
    private WebSocket websocket;
    private bool isReconnecting = false;
    private volatile bool reconnectRequested = false;
    private volatile bool socketClosedFlag = false;
    private volatile bool authFailed = false;
    private volatile bool connectionJustOpened = false;
    private bool isQuitting = false;

    private volatile bool isIntentionalDisconnect = false;
    private volatile bool wantConnection = false;
    private volatile bool pendingLoadGameScene = false;
    private bool matchStarting = false;
    private bool isReturningToLobby = false;
    private bool isTitleLogging = false;
    private bool loginFailedFinal = false;
    private int loginAttempt = 0;
    private bool arenaReady = false;
    private volatile bool matchCancelRequested = false;
    private bool isWaitingInLobby = false;
    private int lobbyPlayerCount = 0;
    private int lobbyMaxPlayers = MaxRoomPlayers;
    private string lastMatchError = "";
    private readonly List<byte[]> pendingMessages = new List<byte[]>();
    private const int maxPendingMessages = 256;

    // ===== 20Hz 클라이언트 예측 및 서버 재조정 상태 =====
    private bool hasSpawn = false;
    private bool needSnapToServer = true;
    private float postSnapGraceUntil = 0f;
    private Vector3 predictedPos = Vector3.zero;
    private Vector3 prevPredictedPos = Vector3.zero;
    private Vector3 visualOffset = Vector3.zero;
    private readonly List<InputRecord> history = new List<InputRecord>();
    private const int maxHistory = 512;
    private uint nextSeq = 1;
    private Vector2 lastSentDir = Vector2.zero;
    private float tickAccumulator = 0f;
    private Vector2 facingDir = new Vector2(0f, 1f);

    // ===== 내 권위 상태 (HUD 조회용) =====
    private float currentMult = 1f;
    private bool myIsDead = false;
    private bool hasPrevMyState = false;
    private bool matchEnded = false;
    private float myHp, myMaxHp;
    private int myLevel, myExp, myNextExp;
    private int[] myCardLevels = new int[10];
    private int phase;
    private float matchTime;
    private float currentSafeBoundX = 50f;
    private float currentSafeBoundZ = 25f;
    private List<string> pendingChoices = null;
    private float levelUpChoiceStartTime = 0f;
    private MatchEnd lastMatchEnd = null;
    private MatchRewardResult lastMatchReward = null;
    private string lastSettledMatchId = "";

    private uint lastServerTick = 0;
    private float lastSnapshotTime = 0f;
    private float nextAttackSendTime = 0f;

    // ===== ArenaManager 에서 호출하는 이벤트 브리지 =====
    internal void NotifyOtherPlayerEntered(long playerId) { OnOtherPlayerEntered?.Invoke(playerId); }
    internal void NotifyOtherPlayerMoved(long playerId, Vector3 pos) { OnOtherPlayerMoved?.Invoke(playerId, pos); }
    internal void NotifyOtherPlayerLeft(long playerId) { OnOtherPlayerLeft?.Invoke(playerId); }
    internal void NotifyMyDamaged(float damage) { OnMyDamaged?.Invoke(damage, IsOutsideSafeZone); }

    internal void NotifyArenaDestroyed(ArenaManager destroyed)
    {
        if (arena == destroyed)
        {
            arena = null;
            arenaReady = false;
        }
    }

    // ===== Awake =====
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        Nickname = PlayerPrefs.GetString(NicknamePrefsKey, "");
        GameModeDef savedMode = GameModeCatalog.FindByQueryKey(PlayerPrefs.GetString(SelectedGameModePrefsKey, "battle_royale"));
        SelectedGameMode = savedMode.Mode;
        ActiveRoomGameMode = savedMode.Mode;
        lobbyMaxPlayers = savedMode.MaxPlayers;
        currentSafeBoundX = mapLimitX;
        currentSafeBoundZ = mapLimitZ;

        // 로컬 Caddy(localhost / 127.0.0.1) WSS 연결 또는 에디터 개발 환경에서 자체 서명 TLS 인증서를 허용합니다.
        if (ShouldAllowSelfSigned(wsUrl) || ShouldAllowSelfSigned(httpBaseUrl))
        {
            System.Net.ServicePointManager.ServerCertificateValidationCallback = (sender, cert, chain, sslPolicyErrors) => true;
            Debug.LogWarning("[보안] 로컬/개발 환경: localhost(127.0.0.1) 또는 에디터 자체 서명 SSL 인증서를 허용 중입니다.");
        }
    }

    // 요청 주소의 호스트가 localhost 또는 127.0.0.1(::1 포함)인지 검사합니다.
    private static bool IsLocalhostUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return false;
        Uri uri;
        if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
        return string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || uri.Host == "127.0.0.1"
            || uri.Host == "::1";
    }

    // 현재 URL 에 자체 서명 인증서 허용을 적용할지 판별합니다. (실서비스 외부 도메인에는 적용되지 않습니다)
    private bool ShouldAllowSelfSigned(string url)
    {
        if (allowSelfSignedForLocalhost && IsLocalhostUrl(url)) return true;
#if UNITY_EDITOR
        if (allowSelfSignedInEditor) return true;
#endif
        return false;
    }

    // ===== Start =====
    private void Start()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == gameSceneName) { EnterArena(); StartCoroutine(DirectGameStartRoutine()); }
        else if (sceneName == titleSceneName) { if (autoLoginOnTitle) StartCoroutine(TitleLoginRoutine()); }
        else StartCoroutine(LoginOnlyRoutine());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == gameSceneName) { isWaitingInLobby = false; EnterArena(); }
        else LeaveArena();
    }

    // ===== 아레나 진입: 씬에 ArenaManager 가 없으면 자동 생성하여 안전하게 초기화합니다 =====
    private void EnterArena()
    {
        if (arenaReady && arena != null && arena.IsReady) return;

        if (arena == null)
        {
            arena = FindAnyObjectByType<ArenaManager>(); // 씬에 미리 배치된 ArenaManager 가 있으면 우선 사용합니다.
            if (arena == null)
            {
                GameObject arenaGo = new GameObject("ArenaManager"); // 없으면 자동으로 생성해 에디터 수동 배치 없이도 즉시 동작합니다.
                arena = arenaGo.AddComponent<ArenaManager>();
            }
        }

        arena.Initialize(this, BuildArenaConfig());
        arenaReady = true;
        FlushPendingMessages(); // 씬 전환 도중 쌓인 패킷을 중복 스냅샷 압축 후 안전하게 반영합니다.
    }

    // ===== 아레나 이탈: ArenaManager 정리 및 보관함 비우기 =====
    private void LeaveArena()
    {
        arenaReady = false;
        pendingMessages.Clear();
        if (arena != null)
        {
            arena.Cleanup();
            arena = null;
        }
    }

    // 씬 전환 중 쌓인 패킷 중 낡은 RoomSnapshot 은 건너뛰고 최신 스냅샷 1개만 적용해 중복 VFX/SFX 를 방지합니다.
    private void FlushPendingMessages()
    {
        if (pendingMessages.Count == 0) return;

        List<byte[]> copy = new List<byte[]>(pendingMessages);
        pendingMessages.Clear();

        List<ServerMessage> parsed = new List<ServerMessage>(copy.Count);
        int lastSnapshotIdx = -1;
        for (int i = 0; i < copy.Count; i++)
        {
            try
            {
                ServerMessage msg = ServerMessage.Parser.ParseFrom(copy[i]);
                parsed.Add(msg);
                if (msg.PayloadCase == ServerMessage.PayloadOneofCase.Snapshot) lastSnapshotIdx = parsed.Count - 1;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WebSocket] 대기 패킷 해석 실패: " + e.Message);
            }
        }

        for (int i = 0; i < parsed.Count; i++)
        {
            if (parsed[i].PayloadCase == ServerMessage.PayloadOneofCase.Snapshot && i != lastSnapshotIdx)
            {
                continue; // 더 최신 스냅샷이 있으므로 중간 스냅샷은 건너뜁니다.
            }
            DispatchServerMessage(parsed[i]);
        }
    }

    private ArenaVisualConfig BuildArenaConfig()
    {
        return new ArenaVisualConfig
        {
            mapLimitX = mapLimitX,
            mapLimitZ = mapLimitZ,
            fixedTickInterval = fixedTickInterval,
            followCamera = followCamera,
            cameraOffset = cameraOffset,
            spectateFollowSpeed = spectateFollowSpeed,
            localPlayerPrefab = localPlayerPrefab,
            remotePlayerPrefab = remotePlayerPrefab,
            playerPrefab = playerPrefab,
            tintSharedPlayerPrefab = tintSharedPlayerPrefab,
            localTintColor = localTintColor,
            remoteTintColor = remoteTintColor,
            itemCapsulePrefab = itemCapsulePrefab,
            monsterPrefab = monsterPrefab,
            bossPrefab = bossPrefab,
            playerProjectilePrefab = playerProjectilePrefab,
            enemyProjectilePrefab = enemyProjectilePrefab,
            bossProjectilePrefab = bossProjectilePrefab,
            expGemPrefab = expGemPrefab,
            scalePrefabToServerRadius = scalePrefabToServerRadius,
            otherPlayerLerpSpeed = otherPlayerLerpSpeed,
            mobLerpSpeed = mobLerpSpeed,
            bossChargeLerpSpeed = bossChargeLerpSpeed,
            projectileLerpSpeed = projectileLerpSpeed,
            rotateLerpSpeed = rotateLerpSpeed,
            modelYawOffset = modelYawOffset,
            interpolationBackTicks = interpolationBackTicks,
            maxExtrapolationTicks = maxExtrapolationTicks,
            maxClockDesyncTicks = maxClockDesyncTicks,
            clockDriftCorrectionRate = clockDriftCorrectionRate,
            remoteHardSnapDistance = remoteHardSnapDistance,
            projectileHardSnapDistance = projectileHardSnapDistance,
            remoteSoftSnapEpsilon = remoteSoftSnapEpsilon,
            remoteSoftCorrectionSpeed = remoteSoftCorrectionSpeed,
            snapshotBufferCapacity = snapshotBufferCapacity,
            healthBarPrefab = healthBarPrefab,
            playerHealthBarOffset = playerHealthBarOffset,
            monsterHealthBarOffset = monsterHealthBarOffset,
            bossHealthBarOffset = bossHealthBarOffset,
            playerBarWidth = playerBarWidth,
            mobBarWidth = mobBarWidth,
            bossBarWidth = bossBarWidth,
            myBarColor = myBarColor,
            enemyBarColor = enemyBarColor,
            mobBarColor = mobBarColor,
            bossBarColor = bossBarColor,
            enableFloatingText = enableFloatingText,
            floatingTextPrefab = floatingTextPrefab,
            floatingTextSize = floatingTextSize,
            floatingTextHeight = floatingTextHeight,
            damageColor = damageColor,
            myDamageColor = myDamageColor,
            healColor = healColor,
            expColor = expColor,
            aimIndicatorLength = aimIndicatorLength,
            aimIndicatorColor = aimIndicatorColor,
            createGuideFloor = createGuideFloor,
            guideFloorColor = guideFloorColor,
            guideLineColor = guideLineColor,
            showZoneWalls = showZoneWalls,
            zoneWallHeight = zoneWallHeight,
            zoneWallColor = zoneWallColor,
            zoneWallEdgeColor = zoneWallEdgeColor,
            zoneWallIntensity = zoneWallIntensity,
            zoneWallMaterial = zoneWallMaterial,
            zoneWallShader = zoneWallShader,
            showOutsideTint = showOutsideTint,
            outsideTintColor = outsideTintColor
        };
    }

    // ===== Update =====
    private void Update()
    {
        float dt = Time.deltaTime;
        if (connectionJustOpened) { connectionJustOpened = false; ResetPredictionState(); }
#if !UNITY_WEBGL || UNITY_EDITOR
        if (websocket != null) websocket.DispatchMessageQueue();
#endif
        if (pendingLoadGameScene)
        {
            pendingLoadGameScene = false;
            if (!matchCancelRequested && SceneManager.GetActiveScene().name != gameSceneName)
            {
                isWaitingInLobby = false;
                LoadSceneWithFade(gameSceneName);
            }
        }
        if (reconnectRequested && !isReconnecting && !isQuitting)
        {
            reconnectRequested = false;
            if (ShouldAutoReconnect()) StartCoroutine(ReconnectRoutine());
        }
        if (IsConnected && hasSpawn && arenaReady)
        {
            tickAccumulator += dt;
            int ticksDone = 0;
            while (tickAccumulator >= fixedTickInterval && ticksDone < maxCatchUpTicks)
            {
                RunFixedTick();
                tickAccumulator -= fixedTickInterval;
                ticksDone++;
            }
            if (tickAccumulator >= fixedTickInterval) tickAccumulator = 0f;
            HandleAttackInput();
            if (enableLegacyCardKeys) HandleCardKeys();
        }
        if (arenaReady && arena != null)
        {
            SyncMyTransform(dt);
            arena.TickVisuals(dt, lastServerTick, lastSnapshotTime, hasSpawn, myIsDead, matchEnded, Nickname, myLevel, myHp, myMaxHp);
        }
    }

    private bool ShouldAutoReconnect()
    {
        return wantConnection && !isIntentionalDisconnect && !matchEnded && !matchStarting && !isReconnecting && !isQuitting;
    }

    // ===== 공개 메서드: 타이틀 로그인 / 매칭 시작 / 매칭 취소 / 로비 복귀 =====
    public void BeginTitleLogin(string nickname)
    {
        SetNickname(nickname);
        if (isTitleLogging) return;
        if (IsLoggedIn) { LoadSceneWithFade(lobbySceneName); return; }
        StartCoroutine(TitleLoginRoutine());
    }

    public void StartBattleRoyaleMatch()
    {
        if (!IsLoggedIn) { Debug.LogWarning("[매치 시작] 아직 로그인되지 않았습니다."); return; }
        if (matchStarting || IsConnected || isReconnecting || isWaitingInLobby) return;
        GameModeDef modeDef = GameModeCatalog.Find(SelectedGameMode);
        ActiveRoomGameMode = modeDef.Mode;
        lobbyMaxPlayers = modeDef.MaxPlayers;
        isIntentionalDisconnect = false; matchCancelRequested = false; pendingLoadGameScene = false;
        lobbyPlayerCount = 0; lastMatchError = "";
        wantConnection = true; matchStarting = true;
        StartCoroutine(StartMatchRoutine());
    }

    public void CancelMatchmaking()
    {
        if (!IsMatchmaking) return;
        matchCancelRequested = true; isIntentionalDisconnect = true; wantConnection = false;
        reconnectRequested = false; pendingLoadGameScene = false; isWaitingInLobby = false; lobbyPlayerCount = 0;
        WebSocket oldSocket = websocket; websocket = null;
        if (oldSocket != null) CloseQuietly(oldSocket);
        Debug.Log("[매칭 취소] 매칭을 취소하고 연결을 닫았습니다.");
    }

    private IEnumerator StartMatchRoutine()
    {
        bool ready = true;
        if (string.IsNullOrEmpty(sessionToken))
        {
            bool loginOk = false;
            yield return LoginOnce(result => loginOk = result);
            ready = loginOk;
        }
        bool connected = false;
        if (ready && !matchCancelRequested)
        {
            yield return TryConnectOnce(result => connected = result);
            if (!connected && authFailed && !matchCancelRequested)
            {
                sessionToken = "";
                bool reLoginOk = false;
                yield return LoginOnce(result => reLoginOk = result);
                if (reLoginOk && !matchCancelRequested) yield return TryConnectOnce(result => connected = result);
            }
        }
        matchStarting = false;
        if (matchCancelRequested) { wantConnection = false; isWaitingInLobby = false; yield break; }
        if (!connected)
        {
            wantConnection = false;
            lastMatchError = "서버에 연결하지 못했습니다. 잠시 후 다시 시도해 주세요.";
            Debug.LogWarning("[매치 시작] 서버에 연결하지 못했습니다. 로비에서 다시 시도해 주세요.");
            yield break;
        }
        isWaitingInLobby = SceneManager.GetActiveScene().name != gameSceneName;
    }

    public async void ReturnToLobby()
    {
        if (isReturningToLobby) return;
        isReturningToLobby = true; // 비동기 Close 동안 잔여 패킷 처리를 차단합니다.
        isIntentionalDisconnect = true; wantConnection = false;
        reconnectRequested = false; isWaitingInLobby = false; pendingLoadGameScene = false;
        WebSocket oldSocket = websocket; websocket = null;
        LeaveArena();
        ResetPredictionState();
        matchEnded = false;
        if (oldSocket != null) { try { await oldSocket.Close(); } catch (Exception) { } }
        if (!isQuitting) LoadSceneWithFade(lobbySceneName);
        isReturningToLobby = false;
    }

    private IEnumerator TitleLoginRoutine()
    {
        isTitleLogging = true; loginFailedFinal = false;
        bool ok = false;
        yield return LoginWithRetry(result => ok = result);
        isTitleLogging = false;
        if (ok && !isQuitting) LoadSceneWithFade(lobbySceneName);
        else if (!ok) { loginFailedFinal = true; OnConnectionFailed?.Invoke(); }
    }

    private void LoadSceneWithFade(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        SceneTransitionManager.TransitionTo(sceneName);
    }

    private IEnumerator LoginOnlyRoutine()
    {
        bool ok = false;
        yield return LoginWithRetry(result => ok = result);
        if (!ok) OnConnectionFailed?.Invoke();
    }

    private IEnumerator DirectGameStartRoutine()
    {
        if (IsLoggedIn) yield break;
        isIntentionalDisconnect = false; wantConnection = true;
        bool loginOk = false;
        yield return LoginOnce(result => loginOk = result);
        if (loginOk) ConnectWebSocket();
        else { Debug.LogWarning("[로그인 실패] 자동 재시도를 시작합니다."); StartCoroutine(ReconnectRoutine()); }
    }

    private IEnumerator LoginWithRetry(Action<bool> onDone)
    {
        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++)
        {
            loginAttempt = attempt;
            if (isQuitting) { onDone(false); yield break; }
            bool ok = false;
            yield return LoginOnce(result => ok = result);
            if (ok) { onDone(true); yield break; }
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay);
            Debug.Log("[로그인 재시도] " + attempt + "/" + maxReconnectAttempts + "번째 실패, " + delay + "초 후 다시 시도합니다.");
            yield return new WaitForSecondsRealtime(delay);
        }
        onDone(false);
    }

    // ===== 예측 상태 초기화 =====
    private void ResetPredictionState()
    {
        needSnapToServer = true; hasSpawn = false; postSnapGraceUntil = 0f;
        history.Clear(); nextSeq = 1; lastSentDir = Vector2.zero;
        facingDir = new Vector2(0f, 1f); tickAccumulator = 0f; visualOffset = Vector3.zero;
        currentMult = 1f; myIsDead = false; hasPrevMyState = false;
        matchEnded = false; lastMatchEnd = null; lastMatchReward = null; pendingChoices = null;
        myHp = 0f; myMaxHp = 0f; myLevel = 0; myExp = 0; myNextExp = 0;
        Array.Clear(myCardLevels, 0, myCardLevels.Length);
        phase = 0; matchTime = 0f;
        currentSafeBoundX = mapLimitX; currentSafeBoundZ = mapLimitZ;
        BattleVFXManager.ResetShake();
        if (arena != null) arena.ResetMatchVisuals();
    }

    // ===== 20Hz 고정 틱 입력 처리 및 예측 이동 =====
    private void RunFixedTick()
    {
        prevPredictedPos = predictedPos;
        Vector2 sendInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        VirtualJoystick moveStick = VirtualJoystick.MoveStick;
        if (moveStick != null) sendInput += moveStick.Direction;
        if (sendInput.sqrMagnitude > 1f) sendInput = sendInput.normalized;
        if (enableCheatTestKeys && Input.GetKey(KeyCode.LeftShift)) sendInput *= speedHackMultiplier;
        Vector2 dir = sendInput;
        if (dir.sqrMagnitude > 1f) dir = dir.normalized;
        bool hasInput = dir.sqrMagnitude > 0.0001f;
        bool serverThinksMoving = lastSentDir.sqrMagnitude > 0.0001f;
        if (hasInput) facingDir = dir.normalized;
        if (!hasInput && !serverThinksMoving) return;
        SendInputTick(hasInput ? sendInput : Vector2.zero, hasInput ? dir : Vector2.zero);
    }

    private float CurrentStepMult() { return (myIsDead || matchEnded) ? 0f : currentMult; }

    private void SendInputTick(Vector2 rawInput, Vector2 dir)
    {
        if (nextSeq == 0) nextSeq = 1;
        uint seq = nextSeq++;
        float mult = CurrentStepMult();
        predictedPos = StepPosition(predictedPos, dir, mult);
        history.Add(new InputRecord { seq = seq, dir = dir, mult = mult, endPos = predictedPos });
        if (history.Count > maxHistory) history.RemoveAt(0);
        lastSentDir = dir;
        ClientMessage msg = new ClientMessage { Input = new PlayerInput { InputX = rawInput.x, InputZ = rawInput.y, SequenceId = seq } };
        SendBytes(msg.ToByteArray());
    }

    private Vector3 StepPosition(Vector3 pos, Vector2 dir, float mult)
    {
        float step = moveSpeed * fixedTickInterval * mult;
        pos.x = Mathf.Clamp(pos.x + dir.x * step, -mapLimitX, mapLimitX);
        pos.z = Mathf.Clamp(pos.z + dir.y * step, -mapLimitZ, mapLimitZ);
        return pos;
    }

    // ===== 공격 입력 =====
    private void HandleAttackInput()
    {
        VirtualJoystick aimStick = VirtualJoystick.AimStick;
        if (myIsDead || matchEnded) { if (aimStick != null) aimStick.ClearTap(); return; }
        bool mouseHeld = Input.GetMouseButton(0) && Input.touchCount == 0;
        if (mouseHeld && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) mouseHeld = false;
        bool spaceHeld = Input.GetKey(KeyCode.Space);
        bool stickManual = aimStick != null && aimStick.IsPressed && aimStick.IsDragging;
        bool stickAuto = aimStick != null && aimStick.IsPressed && !aimStick.IsDragging;
        bool stickTap = aimStick != null && aimStick.HasPendingTap;
        if (!mouseHeld && !spaceHeld && !stickManual && !stickAuto && !stickTap) return;
        if (Time.time < nextAttackSendTime) return;

        Vector2 aim; bool autoAim;
        if (stickManual) { aim = aimStick.AimDirection; autoAim = false; }
        else if (mouseHeld) { aim = GetAimDirection(); autoAim = false; }
        else { aim = spaceHeld ? GetAimDirection() : Vector2.zero; autoAim = true; }
        if (aim.sqrMagnitude < 0.0001f)
        {
            if (!autoAim) return;
            aim = facingDir;
        }
        else facingDir = aim.normalized;

        nextAttackSendTime = Time.time + attackSendInterval;
        if (aimStick != null) aimStick.ClearTap();
        if (arena != null) arena.NotifyLocalAttack(aim);

        ClientMessage msg = new ClientMessage { Attack = new PlayerAttack { DirX = aim.x, DirZ = aim.y, IsAutoAim = autoAim } };
        SendBytes(msg.ToByteArray());
    }

    private Vector2 GetAimDirection()
    {
        Camera cam = Camera.main;
        if (cam == null) return Vector2.zero;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        Plane ground = new Plane(Vector3.up, new Vector3(0f, predictedPos.y, 0f));
        float enter;
        if (!ground.Raycast(ray, out enter)) return Vector2.zero;
        Vector3 hit = ray.GetPoint(enter);
        Vector2 d = new Vector2(hit.x - predictedPos.x, hit.z - predictedPos.z);
        return d.sqrMagnitude < 0.0001f ? Vector2.zero : d.normalized;
    }

    private void HandleCardKeys()
    {
        if (pendingChoices == null || myIsDead || matchEnded) return;
        int index = -1;
        if (Input.GetKeyDown(KeyCode.Alpha1)) index = 0;
        else if (Input.GetKeyDown(KeyCode.Alpha2)) index = 1;
        else if (Input.GetKeyDown(KeyCode.Alpha3)) index = 2;
        if (index >= 0 && index < pendingChoices.Count) SendSelectCard(index);
    }

    public void SendSelectCard(int index)
    {
        // 사망 또는 매치 종료 상태에서는 카드 선택 요청을 차단합니다.
        if (myIsDead || matchEnded) { pendingChoices = null; return; }
        if (pendingChoices == null || index < 0 || index >= pendingChoices.Count) return;
        ClientMessage msg = new ClientMessage { SelectCard = new SelectCard { CardIndex = index } };
        SendBytes(msg.ToByteArray());
        AudioManager.Sfx(SfxType.CardSelect);
        Debug.Log("[카드 선택] " + index + "번 카드를 선택했습니다.");
        pendingChoices = null;
    }

    private void SyncMyTransform(float dt)
    {
        if (!hasSpawn || arena == null) return;
        visualOffset *= Mathf.Exp(-offsetDecay * dt);
        if (visualOffset.sqrMagnitude < 0.000001f) visualOffset = Vector3.zero;
        float alpha = Mathf.Clamp01(tickAccumulator / fixedTickInterval);
        Vector3 smoothPos = Vector3.Lerp(prevPredictedPos, predictedPos, alpha);
        arena.SyncMyTransform(smoothPos + visualOffset);
    }

    // ===== 로그인 1회 시도 (HTTP) =====
    private IEnumerator LoginOnce(Action<bool> onDone)
    {
        if (string.IsNullOrEmpty(deviceId))
        {
            deviceId = SystemInfo.deviceUniqueIdentifier;
#if UNITY_EDITOR
            deviceId = deviceId + "_" + UnityEngine.Random.Range(1000, 10000);
            Debug.Log("[에디터 테스트] 가상 기기 ID = " + deviceId);
#endif
        }
        LoginRequest loginReq = new LoginRequest
        {
            DeviceId = deviceId,
            Nickname = Nickname ?? ""
        };
        byte[] bodyBytes = loginReq.ToByteArray();
        Debug.Log($"[유니티 전송] URL='{httpBaseUrl}/login', 바이트={bodyBytes.Length}, ID='{loginReq.DeviceId}'");
        using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/login", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyBytes);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/x-protobuf");
            request.timeout = 5;
            if (ShouldAllowSelfSigned(httpBaseUrl))
            {
                // 빌드 실행 파일(WindowsPlayer)에서도 localhost / 127.0.0.1 Caddy 자체 서명 HTTPS 인증서를 허용합니다.
                request.certificateHandler = new DevAcceptAllCertificates();
                request.disposeCertificateHandlerOnDispose = true;
            }
            yield return request.SendWebRequest();
            if (request.responseCode == 401)
            {
                sessionToken = ""; authFailed = true;
                Debug.LogWarning("[보안] 로그인 요청이 401(인증 실패)로 거절되었습니다.");
                onDone(false); yield break;
            }
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[로그인 실패] 서버 통신 오류: " + request.error);
                onDone(false); yield break;
            }
            LoginResponse loginRes;
            try { loginRes = LoginResponse.Parser.ParseFrom(request.downloadHandler.data); }
            catch (Exception e) { Debug.LogError("[로그인 실패] 응답 해석 오류: " + e.Message); onDone(false); yield break; }
            if (!loginRes.Success || string.IsNullOrEmpty(loginRes.SessionToken))
            {
                Debug.LogError("[로그인 거절] " + loginRes.Message);
                onDone(false); yield break;
            }
            MyPlayerId = loginRes.PlayerId; sessionToken = loginRes.SessionToken;
            playerProfile.ApplyFromProto(loginRes.Profile); // [24단계] 서버 PostgreSQL 의 재화·트로피·해금·장착 정보를 동기화합니다.
            authFailed = false; IsLoggedIn = true;
            OnProfileUpdated?.Invoke(playerProfile);
            Debug.Log("[로그인 성공] 내 플레이어 번호 = " + MyPlayerId
                + " / 코인=" + playerProfile.Coins
                + ", 젬=" + playerProfile.Gems
                + ", 트로피=" + playerProfile.Trophies
                + ", 장착=(" + playerProfile.EquippedCharacter + "/" + playerProfile.EquippedSkin + ")"
                + ", 해금=" + playerProfile.UnlockedCount + "개");
        }
        onDone(true);
    }

    // ===== [27단계] 로비 전적(최근 10경기) 및 트로피 리더보드 TOP 10 조회 (HTTP POST + Protobuf) =====
    public void FetchLobbyProfile(Action<GetLobbyProfileRes, string> onDone, int historyLimit = 10, int leaderboardLimit = 10)
    {
        if (onDone == null) return;
        StartCoroutine(FetchLobbyProfileRoutine(onDone, historyLimit, leaderboardLimit));
    }

    private IEnumerator FetchLobbyProfileRoutine(Action<GetLobbyProfileRes, string> onDone, int historyLimit, int leaderboardLimit)
    {
        if (string.IsNullOrEmpty(sessionToken))
        {
            bool loginOk = false;
            yield return LoginOnce(ok => loginOk = ok);
            if (!loginOk)
            {
                onDone(null, "서버 로그인에 실패했습니다.");
                yield break;
            }
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            GetLobbyProfileReq reqMsg = new GetLobbyProfileReq
            {
                HistoryLimit = historyLimit,
                LeaderboardLimit = leaderboardLimit
            };
            byte[] bodyBytes = reqMsg.ToByteArray();

            using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/lobby/profile", UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/x-protobuf");
                request.SetRequestHeader("Authorization", "Bearer " + sessionToken);
                request.timeout = 5;

                if (ShouldAllowSelfSigned(httpBaseUrl))
                {
                    request.certificateHandler = new DevAcceptAllCertificates();
                    request.disposeCertificateHandlerOnDispose = true;
                }

                yield return request.SendWebRequest();

                // 세션 토큰 만료(401) 시 1회 자동 재로그인 후 즉시 재시도합니다.
                if (request.responseCode == 401 && attempt == 0)
                {
                    sessionToken = "";
                    bool reLoginOk = false;
                    yield return LoginOnce(ok => reLoginOk = ok);
                    if (reLoginOk) continue;
                    onDone(null, "세션이 만료되어 재로그인에 실패했습니다.");
                    yield break;
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[로비 조회 실패] HTTP 오류: " + request.error);
                    onDone(null, "서버와 통신하지 못했습니다. 잠시 후 다시 시도해 주세요.");
                    yield break;
                }

                GetLobbyProfileRes res;
                try
                {
                    res = GetLobbyProfileRes.Parser.ParseFrom(request.downloadHandler.data);
                }
                catch (Exception e)
                {
                    Debug.LogError("[로비 조회 실패] 응답 해석 오류: " + e.Message);
                    onDone(null, "서버 응답을 해석하지 못했습니다.");
                    yield break;
                }

                if (res != null && res.Success && res.Profile != null)
                {
                    playerProfile.ApplyFromProto(res.Profile);
                    OnProfileUpdated?.Invoke(playerProfile);
                }

                onDone(res, res != null && !res.Success ? res.Message : "");
                yield break;
            }
        }
    }

    // ===== [28단계] 로비 캐릭터 및 스킨 장착 변경 (HTTP POST /lobby/equip + Protobuf) =====
    public void EquipLobbyItem(string characterId, string skinId, Action<EquipItemRes, string> onDone)
    {
        if (onDone == null) return;
        StartCoroutine(EquipLobbyItemRoutine(characterId, skinId, onDone));
    }

    private IEnumerator EquipLobbyItemRoutine(string characterId, string skinId, Action<EquipItemRes, string> onDone)
    {
        if (string.IsNullOrEmpty(sessionToken))
        {
            bool loginOk = false;
            yield return LoginOnce(ok => loginOk = ok);
            if (!loginOk)
            {
                onDone(null, "서버 로그인에 실패했습니다.");
                yield break;
            }
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            EquipItemReq reqMsg = new EquipItemReq
            {
                CharacterId = characterId ?? "",
                SkinId = skinId ?? ""
            };
            byte[] bodyBytes = reqMsg.ToByteArray();

            using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/lobby/equip", UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/x-protobuf");
                request.SetRequestHeader("Authorization", "Bearer " + sessionToken);
                request.timeout = 5;

                if (ShouldAllowSelfSigned(httpBaseUrl))
                {
                    request.certificateHandler = new DevAcceptAllCertificates();
                    request.disposeCertificateHandlerOnDispose = true;
                }

                yield return request.SendWebRequest();

                // 세션 토큰 만료(401) 시 1회 자동 재로그인 후 즉시 재시도합니다.
                if (request.responseCode == 401 && attempt == 0)
                {
                    sessionToken = "";
                    bool reLoginOk = false;
                    yield return LoginOnce(ok => reLoginOk = ok);
                    if (reLoginOk) continue;
                    onDone(null, "세션이 만료되어 재로그인에 실패했습니다.");
                    yield break;
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[장착 변경 실패] HTTP 오류: " + request.error);
                    onDone(null, "서버와 통신하지 못했습니다. 잠시 후 다시 시도해 주세요.");
                    yield break;
                }

                EquipItemRes res;
                try
                {
                    res = EquipItemRes.Parser.ParseFrom(request.downloadHandler.data);
                }
                catch (Exception e)
                {
                    Debug.LogError("[장착 변경 실패] 응답 해석 오류: " + e.Message);
                    onDone(null, "서버 응답을 해석하지 못했습니다.");
                    yield break;
                }

                if (res != null && res.Profile != null)
                {
                    playerProfile.ApplyFromProto(res.Profile);
                    OnProfileUpdated?.Invoke(playerProfile);
                }

                onDone(res, res != null && !res.Success ? res.Message : "");
                yield break;
            }
        }
    }

    // ===== [29단계] 상점 아이템(캐릭터/스킨) 구매 트랜잭션 (HTTP POST /lobby/purchase + Protobuf) =====
    public void PurchaseLobbyItem(string itemId, Action<PurchaseItemRes, string> onDone)
    {
        if (onDone == null) return;
        StartCoroutine(PurchaseLobbyItemRoutine(itemId, onDone));
    }

    private IEnumerator PurchaseLobbyItemRoutine(string itemId, Action<PurchaseItemRes, string> onDone)
    {
        if (string.IsNullOrEmpty(sessionToken))
        {
            bool loginOk = false;
            yield return LoginOnce(ok => loginOk = ok);
            if (!loginOk)
            {
                onDone(null, "서버 로그인에 실패했습니다.");
                yield break;
            }
        }

        for (int attempt = 0; attempt < 2; attempt++)
        {
            PurchaseItemReq reqMsg = new PurchaseItemReq
            {
                ItemId = itemId ?? ""
            };
            byte[] bodyBytes = reqMsg.ToByteArray();

            using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/lobby/purchase", UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/x-protobuf");
                request.SetRequestHeader("Authorization", "Bearer " + sessionToken);
                request.timeout = 5;

                if (ShouldAllowSelfSigned(httpBaseUrl))
                {
                    request.certificateHandler = new DevAcceptAllCertificates();
                    request.disposeCertificateHandlerOnDispose = true;
                }

                yield return request.SendWebRequest();

                // 세션 토큰 만료(401) 시 1회 자동 재로그인 후 즉시 재시도합니다.
                if (request.responseCode == 401 && attempt == 0)
                {
                    sessionToken = "";
                    bool reLoginOk = false;
                    yield return LoginOnce(ok => reLoginOk = ok);
                    if (reLoginOk) continue;
                    onDone(null, "세션이 만료되어 재로그인에 실패했습니다.");
                    yield break;
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[상점 구매 실패] HTTP 오류: " + request.error);
                    onDone(null, "서버와 통신하지 못했습니다. 잠시 후 다시 시도해 주세요.");
                    yield break;
                }

                PurchaseItemRes res;
                try
                {
                    res = PurchaseItemRes.Parser.ParseFrom(request.downloadHandler.data);
                }
                catch (Exception e)
                {
                    Debug.LogError("[상점 구매 실패] 응답 해석 오류: " + e.Message);
                    onDone(null, "서버 응답을 해석하지 못했습니다.");
                    yield break;
                }

                // 서버 DB 에 영구 반영된 최신 재화·해금 목록을 즉시 클라이언트에 동기화합니다.
                if (res != null && res.Profile != null)
                {
                    playerProfile.ApplyFromProto(res.Profile);
                    OnProfileUpdated?.Invoke(playerProfile);
                }

                onDone(res, res != null && !res.Success ? res.Message : "");
                yield break;
            }
        }
    }

    // ===== 웹소켓 연결 1회 시도 =====
    private async void ConnectWebSocket()
    {
        WebSocket oldSocket = websocket; websocket = null;
        if (oldSocket != null) CloseQuietly(oldSocket);
        socketClosedFlag = false; authFailed = false;

        GameMode targetMode = SelectedGameMode;
        GameModeDef modeDef = GameModeCatalog.Find(targetMode);
        string sep = wsUrl.Contains("?") ? "&" : "?";
        string connectUrl = wsUrl + sep + "mode=" + UnityWebRequest.EscapeURL(modeDef.QueryKey);

        WebSocket socket;
#if UNITY_WEBGL && !UNITY_EDITOR
        socket = new WebSocket(connectUrl + "&token=" + UnityWebRequest.EscapeURL(sessionToken));
#else
        Dictionary<string, string> headers = new Dictionary<string, string>();
        headers["Authorization"] = "Bearer " + sessionToken;
        socket = new WebSocket(connectUrl, headers);
#endif
        websocket = socket;
        socket.OnOpen += () =>
        {
            if (socket != websocket) { CloseQuietly(socket); return; }
            Debug.Log("[WebSocket] 서버 인증 통과 및 실시간 연결 성공! (모드: " + modeDef.DisplayName + ")");
            connectionJustOpened = true;
            // 프로토콜 일관성을 위해 접속 직후 JoinQueueReq 도 함께 전송합니다. (같은 모드면 서버가 멱등 처리)
            ClientMessage joinMsg = new ClientMessage
            {
                JoinQueue = new JoinQueueReq { GameMode = targetMode }
            };
            SendBytes(joinMsg.ToByteArray());
            OnConnected?.Invoke();
        };
        socket.OnError += (errorMsg) =>
        {
            Debug.LogWarning("[WebSocket] 오류: " + errorMsg);
            if (errorMsg != null && (errorMsg.Contains("401") || errorMsg.IndexOf("Unauthorized", StringComparison.OrdinalIgnoreCase) >= 0) && socket == websocket)
            {
                authFailed = true; Debug.LogWarning("[보안] 서버가 토큰을 거절했습니다(401). 새 토큰을 받아 다시 연결합니다.");
            }
        };
        socket.OnClose += (closeCode) =>
        {
            if (socket != websocket) return;
            socketClosedFlag = true;
            Debug.Log("[WebSocket] 연결 종료 (코드: " + closeCode + ")");
            if (ShouldAutoReconnect()) reconnectRequested = true;
        };
        socket.OnMessage += (bytes) => { HandleServerMessage(bytes); };
        try { await socket.Connect(); }
        catch (Exception e)
        {
            Debug.LogWarning("[WebSocket] 연결 시도 실패: " + e.Message);
            if (socket == websocket) { socketClosedFlag = true; if (ShouldAutoReconnect()) reconnectRequested = true; }
        }
    }

    private async void CloseQuietly(WebSocket socket) { try { await socket.Close(); } catch (Exception) { } }

    private IEnumerator TryConnectOnce(Action<bool> onDone)
    {
        ConnectWebSocket();
        float waited = 0f;
        while (waited < connectTimeout && !IsConnected && !socketClosedFlag && !matchCancelRequested) { waited += Time.unscaledDeltaTime; yield return null; }
        onDone(IsConnected);
    }

    // ===== 자동 재접속 루틴 =====
    private IEnumerator ReconnectRoutine()
    {
        isReconnecting = true;
        OnReconnecting?.Invoke();
        Debug.Log("[재접속] 연결이 끊겨 자동 재접속을 시작합니다.");
        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++)
        {
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay);
            Debug.Log("[재접속] " + attempt + "/" + maxReconnectAttempts + "번째 시도 (" + delay + "초 후)");
            yield return new WaitForSecondsRealtime(delay);
            if (isQuitting || isIntentionalDisconnect || !wantConnection) { isReconnecting = false; yield break; }
            bool needLogin = !IsLoggedIn || string.IsNullOrEmpty(sessionToken) || authFailed || (attempt > 1 && attempt % reLoginEvery == 0);
            if (needLogin)
            {
                sessionToken = "";
                bool loginOk = false;
                yield return LoginOnce(result => loginOk = result);
                if (!loginOk) continue;
            }
            bool connected = false;
            yield return TryConnectOnce(result => connected = result);
            if (!connected && authFailed)
            {
                sessionToken = "";
                Debug.LogWarning("[재접속] 토큰이 거절되어 즉시 재로그인 후 다시 연결합니다.");
                bool reLoginOk = false;
                yield return LoginOnce(result => reLoginOk = result);
                if (reLoginOk) yield return TryConnectOnce(result => connected = result);
            }
            if (connected) { Debug.Log("[재접속] 성공! 다시 실시간 연결되었습니다."); isReconnecting = false; yield break; }
            Debug.LogWarning("[재접속] " + attempt + "번째 시도 실패");
        }
        isReconnecting = false;
        if (isWaitingInLobby) { isWaitingInLobby = false; wantConnection = false; lastMatchError = "서버와의 연결이 끊어졌습니다. 다시 시도해 주세요."; }
        Debug.LogError("[재접속] 모든 시도에 실패했습니다. 네트워크 상태를 확인해 주세요.");
        OnConnectionFailed?.Invoke();
    }

    public void RetryNow()
    {
        if (isReconnecting || IsConnected) return;
        isIntentionalDisconnect = false; wantConnection = true;
        StartCoroutine(ReconnectRoutine());
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused && IsLoggedIn && !IsConnected && ShouldAutoReconnect()) reconnectRequested = true;
    }

    // ===== 서버 패킷 수신 및 분배 =====
    private void HandleServerMessage(byte[] bytes)
    {
        if (!Application.isPlaying || isReturningToLobby) return; // 로비 복귀 정리 도중 유입된 잔여 패킷을 차단합니다.
        if (!arenaReady)
        {
            if (isWaitingInLobby || matchStarting)
            {
                try
                {
                    ServerMessage peek = ServerMessage.Parser.ParseFrom(bytes);
                    if (peek.PayloadCase == ServerMessage.PayloadOneofCase.Snapshot)
                    {
                        lobbyPlayerCount = peek.Snapshot.Players.Count;
                        if (peek.Snapshot.MaxPlayers > 0) lobbyMaxPlayers = peek.Snapshot.MaxPlayers;
                        ActiveRoomGameMode = peek.Snapshot.GameMode;
                        if (peek.Snapshot.Phase >= 1)
                        {
                            pendingLoadGameScene = true;
                            if (pendingMessages.Count < maxPendingMessages) pendingMessages.Add(bytes);
                        }
                        return;
                    }
                }
                catch (Exception) { }
            }
            if (pendingMessages.Count < maxPendingMessages) pendingMessages.Add(bytes);
            return;
        }
        ServerMessage msg;
        try { msg = ServerMessage.Parser.ParseFrom(bytes); }
        catch (Exception e) { Debug.LogWarning("[WebSocket] 서버 패킷 해석 실패: " + e.Message); return; }
        DispatchServerMessage(msg);
    }

    private void DispatchServerMessage(ServerMessage msg)
    {
        if (msg == null || !arenaReady || arena == null) return;
        switch (msg.PayloadCase)
        {
            case ServerMessage.PayloadOneofCase.Snapshot: HandleSnapshot(msg.Snapshot); break;
            case ServerMessage.PayloadOneofCase.Enter: arena.HandlePlayerEnter(msg.Enter, MyPlayerId); break;
            case ServerMessage.PayloadOneofCase.Leave: arena.RemoveOtherPlayer(msg.Leave.PlayerId); break;
            case ServerMessage.PayloadOneofCase.Correction: HandleCorrection(msg.Correction); break;
            case ServerMessage.PayloadOneofCase.SpawnGem: arena.HandleSpawnGem(msg.SpawnGem); break;
            case ServerMessage.PayloadOneofCase.CollectGem: arena.HandleCollectGem(msg.CollectGem, MyPlayerId); break;
            case ServerMessage.PayloadOneofCase.LevelUpChoices: HandleLevelUpChoices(msg.LevelUpChoices); break;
            case ServerMessage.PayloadOneofCase.MatchEnd: HandleMatchEnd(msg.MatchEnd); break;
            case ServerMessage.PayloadOneofCase.MatchReward: HandleMatchReward(msg.MatchReward); break;
            default: break;
        }
    }

    private void HandleCorrection(PositionCorrection correction)
    {
        if (correction.Position == null) return;
        Vector3 correctedPos = new Vector3(correction.Position.X, correction.Position.Y, correction.Position.Z);
        predictedPos = correctedPos; prevPredictedPos = correctedPos; visualOffset = Vector3.zero; history.Clear();
        if (arena != null) arena.SnapMyTransform(correctedPos);
        Debug.LogWarning("[안티치트] 서버에 의해 위치가 보정되었습니다 -> " + correctedPos);
        OnPositionCorrected?.Invoke(correctedPos);
    }

    private void HandleLevelUpChoices(LevelUpChoices c)
    {
        if (c.TargetPlayerId != MyPlayerId) return;
        if (myIsDead || matchEnded) return; // 사망 또는 매치 종료 시점의 지연된 카드 선택 패킷은 무시합니다.
        pendingChoices = new List<string>(c.CardIds);
        levelUpChoiceStartTime = Time.time;
        Debug.Log("[레벨업] 카드 선택지: " + string.Join(", ", pendingChoices) + "  (10초 안에 안 고르면 0번 자동 선택)");
        OnLevelUpChoices?.Invoke(pendingChoices);
    }

    private void HandleMatchEnd(MatchEnd end)
    {
        matchEnded = true; lastMatchEnd = end; pendingChoices = null;
        AudioManager.MatchEnded(end.WinnerId == MyPlayerId);
        Debug.Log("[매치 종료] 매치ID=" + end.MatchId + " 우승자=" + end.WinnerId);
        foreach (RankEntry r in end.Rankings)
        {
            Debug.Log("  " + r.Rank + "위  " + GameModeCatalog.FormatPlayerLabel(r.PlayerId) + "  생존 " + r.SurviveTime.ToString("F1")
                + "초  킬 " + r.Kills + "  코인 +" + r.CoinsDelta + "  트로피 " + (r.TrophiesDelta >= 0 ? "+" : "") + r.TrophiesDelta);
        }
        OnMatchEnded?.Invoke(end);
    }

    // [25단계] 서버 DB 트랜잭션 정산 완료 후 전달된 확정 보상 및 최신 누적 프로필을 반영합니다.
    private void HandleMatchReward(MatchRewardResult reward)
    {
        if (reward == null) return;
        if (!string.IsNullOrEmpty(reward.MatchId) && reward.MatchId == lastSettledMatchId)
        {
            Debug.Log("[보상 정산] 동일 매치(" + reward.MatchId + ") 중복 패킷을 무시합니다.");
            return;
        }
        if (!string.IsNullOrEmpty(reward.MatchId)) lastSettledMatchId = reward.MatchId;
        lastMatchReward = reward;

        if (reward.Profile != null)
        {
            playerProfile.ApplyFromProto(reward.Profile);
            OnProfileUpdated?.Invoke(playerProfile);
        }

        string trophySign = reward.TrophiesDelta >= 0 ? "+" : "";
        Debug.Log("[보상 정산 완료] 매치=" + reward.MatchId
            + " 순위=" + reward.Rank + "위"
            + " 코인=+" + reward.CoinsDelta
            + " 트로피=" + trophySign + reward.TrophiesDelta
            + " / 누적(코인=" + playerProfile.Coins + ", 트로피=" + playerProfile.Trophies + ")"
            + (reward.AlreadySettled ? " [중복 차단됨]" : ""));
        OnMatchRewardSettled?.Invoke(reward);
    }

    // ===== 방 스냅샷 처리 (상태 갱신 후 월드 동기화는 ArenaManager 에 위임) =====
    private void HandleSnapshot(RoomSnapshot snapshot)
    {
        if (arena == null) return;
        lastServerTick = snapshot.ServerTick;
        lastSnapshotTime = Time.time;
        phase = snapshot.Phase;
        matchTime = snapshot.MatchTime;
        ActiveRoomGameMode = snapshot.GameMode;
        if (snapshot.MaxPlayers > 0) lobbyMaxPlayers = snapshot.MaxPlayers;
        AudioManager.Phase(phase);

        arena.BeginSnapshot(snapshot.ServerTick);

        float sbX = snapshot.SafeBoundX > 0f ? snapshot.SafeBoundX : snapshot.SafeBound;
        float sbZ = snapshot.SafeBoundZ > 0f ? snapshot.SafeBoundZ : snapshot.SafeBound;
        currentSafeBoundX = sbX > 0f ? sbX : mapLimitX;
        currentSafeBoundZ = sbZ > 0f ? sbZ : mapLimitZ;
        arena.SetSafeBoundsTarget(currentSafeBoundX, currentSafeBoundZ, phase);

        arena.BeginPlayersSync();
        for (int i = 0; i < snapshot.Players.Count; i++)
        {
            PlayerState p = snapshot.Players[i];
            if (p.Position == null) continue;

            int orbLv = (p.CardLevels != null && p.CardLevels.Count > 8) ? p.CardLevels[8] : 0;
            arena.RegisterSnapshotPlayer(p.PlayerId, orbLv);
            Vector3 pos = new Vector3(p.Position.X, p.Position.Y, p.Position.Z);

            if (p.PlayerId == MyPlayerId)
            {
                bool justRespawned = hasPrevMyState && myIsDead && !p.IsDead; // Phase 1 부활 순간 감지
                arena.TrackMyChanges(p, myHp, myLevel, myExp, myNextExp, myIsDead);

                myIsDead = p.IsDead;
                hasPrevMyState = true;
                if (myIsDead) pendingChoices = null; // 사망 시 열려 있던 카드 선택 대기를 즉시 비워 관전 UI 와 겹치지 않게 합니다.
                arena.SetLocalDead(myIsDead);

                currentMult = p.MoveSpeedMult > 0f ? p.MoveSpeedMult : 1f;
                myHp = p.Hp; myMaxHp = p.MaxHp; myLevel = p.Level; myExp = p.Exp; myNextExp = p.NextExp;
                for (int ci = 0; ci < myCardLevels.Length; ci++)
                {
                    myCardLevels[ci] = (p.CardLevels != null && ci < p.CardLevels.Count) ? p.CardLevels[ci] : 0;
                }

                if (justRespawned)
                {
                    // 부활 시 낡은 입력 기록과 보간 잔상을 지우고 새 스폰 위치로 즉시 강제 스냅(Hard Snap)합니다.
                    needSnapToServer = true;
                }
                ReconcileWithServer(pos, p.LastProcessedSeq);
                continue;
            }

            arena.SyncRemotePlayer(p, pos, snapshot.ServerTick);
        }

        arena.FinishPlayersSync();
        arena.SyncMobs(snapshot.Mobs, snapshot.ServerTick, myIsDead);
        arena.SyncProjectiles(snapshot.Projectiles, MyPlayerId, snapshot.ServerTick);
        arena.SyncMeteors(snapshot.Meteors, snapshot.ServerTick);
        arena.EndSnapshot();
    }

    // ===== 서버 재조정 (20Hz 예측 보정 + 재접속/부활 Hard Snap vs Soft Correction 분리) =====
    private void ReconcileWithServer(Vector3 serverPos, uint lastProcessedSeq)
    {
        if (needSnapToServer)
        {
            // [강제 스냅 (Hard Snap)] 최초 스폰·재접속·Phase 1 부활 직후에는 오차 보간 없이 서버 좌표로 즉시 동기화합니다.
            predictedPos = serverPos;
            prevPredictedPos = serverPos;
            visualOffset = Vector3.zero;
            history.Clear();
            tickAccumulator = 0f;
            needSnapToServer = false;
            hasSpawn = true;
            postSnapGraceUntil = Time.time + postSnapGraceSeconds;
            if (arena != null) arena.SnapMyTransform(serverPos);
            Debug.Log("[서버 위치 강제 스냅] 서버가 정해 준 내 위치 = " + serverPos);
            return;
        }

        Vector3 serverFlat = new Vector3(serverPos.x, predictedPos.y, serverPos.z);
        bool inPostSnapGrace = Time.time < postSnapGraceUntil;

        if (lastProcessedSeq == 0)
        {
            if (history.Count == 0)
            {
                float idleError = FlatDistance(serverFlat, predictedPos);
                if (idleError > reconcileTolerance)
                {
                    // 재접속 직후 서버가 processedSeq = 0 을 보내는 구간: 임계값 기준으로 Hard Snap / Soft Correction 을 분기합니다.
                    ApplyReconciledPosition(serverFlat, idleError, false);
                }
            }
            return;
        }

        int idx = -1;
        for (int i = 0; i < history.Count; i++) { if (history[i].seq == lastProcessedSeq) { idx = i; break; } }
        if (idx < 0)
        {
            float driftError = FlatDistance(serverFlat, predictedPos);
            if (history.Count > 0 && (int)(lastProcessedSeq - history[0].seq) < 0)
            {
                // 재접속·부활 직후 유예 구간에서 구 시퀀스와 함께 큰 위치 오차가 들어오면 즉시 강제 스냅으로 복구합니다.
                if (inPostSnapGrace && driftError >= hardSnapDistance)
                {
                    ApplyReconciledPosition(serverFlat, driftError, true);
                    history.Clear();
                }
                return;
            }
            if (driftError >= hardSnapDistance)
            {
                ApplyReconciledPosition(serverFlat, driftError, true);
                history.Clear();
            }
            else if (inPostSnapGrace && history.Count == 0 && driftError > reconcileTolerance)
            {
                ApplyReconciledPosition(serverFlat, driftError, false);
            }
            return;
        }

        if (idx > 0) history.RemoveRange(0, idx);
        InputRecord acked = history[0];
        float error = FlatDistance(serverFlat, acked.endPos);
        if (error <= reconcileTolerance) return;

        acked.endPos = serverFlat;
        Vector3 replayPos = serverFlat;
        for (int i = 1; i < history.Count; i++) { replayPos = StepPosition(replayPos, history[i].dir, history[i].mult); history[i].endPos = replayPos; }
        ApplyReconciledPosition(replayPos, error, false);
        Debug.LogWarning("[재조정] 같은 번호(" + lastProcessedSeq + ") 위치 오차 " + error.ToString("F3") + "m -> " + (error >= hardSnapDistance ? "강제 스냅" : "부드러운 보정"));
    }

    // 오차 임계값(hardSnapDistance)에 따라 강제 스냅(Hard Snap)과 부드러운 보정(Soft Correction)을 명확히 분리합니다.
    private void ApplyReconciledPosition(Vector3 newPos, float error, bool forceHardSnap)
    {
        Vector3 oldPos = predictedPos;
        predictedPos = new Vector3(newPos.x, oldPos.y, newPos.z);
        Vector3 delta = predictedPos - oldPos;

        if (forceHardSnap || error >= hardSnapDistance)
        {
            // [강제 스냅 (Hard Snap)] 화면 오프셋을 즉시 제거하고 Transform 및 시각 컨트롤러 기준 좌표를 스냅합니다.
            visualOffset = Vector3.zero;
            prevPredictedPos = predictedPos;
            if (arena != null) arena.SnapMyTransform(predictedPos);
            return;
        }

        // [부드러운 보정 (Soft Correction)] 논리 좌표는 서버에 맞추되 화면 어긋남(visualOffset)만 지수 감쇠로 부드럽게 흡수합니다.
        prevPredictedPos += delta;
        visualOffset -= delta;
        if (FlatDistance(visualOffset, Vector3.zero) >= hardSnapDistance)
        {
            visualOffset = Vector3.zero;
            prevPredictedPos = predictedPos;
            if (arena != null) arena.SnapMyTransform(predictedPos);
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private async void SendBytes(byte[] data)
    {
        WebSocket socket = websocket;
        if (socket == null || socket.State != WebSocketState.Open) return;
        try { await socket.Send(data); }
        catch (Exception e) { Debug.LogWarning("[전송 실패] " + e.Message); }
    }

    private void OnApplicationQuit()
    {
        if (Instance != this) return;
        isQuitting = true;
        if (websocket != null) { CloseQuietly(websocket); websocket = null; }
    }

    private async void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        isQuitting = true;
        LeaveArena();
        if (websocket != null) { try { await websocket.Close(); } catch (Exception) { } }
    }
}
