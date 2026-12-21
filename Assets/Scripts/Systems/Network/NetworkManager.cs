// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // 기본 도구(예외 처리, Action 등)입니다.
using System.Collections;           // 코루틴(기다렸다가 이어서 실행하는 기능)에 필요합니다.
using System.Collections.Generic;   // Dictionary(사전), List(목록), HashSet(집합) 도구입니다.
using Google.Protobuf;              // 패킷 포장/개봉 도구입니다. (Google.Protobuf.dll)
using GameProtocol;                 // protocol.proto 가 만들어 준 패킷 양식입니다. (csharp_namespace)
using NativeWebSocket;              // 실시간 통신(WebSocket) 라이브러리입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems;     // 마우스가 UI 위에 있는지 확인하는 도구입니다.
using UnityEngine.Networking;       // 유니티의 HTTP 통신(UnityWebRequest) 도구입니다.
using UnityEngine.SceneManagement;  // 씬(장면) 전환 도구입니다.

// [이름 충돌 해결] Vector3 라고만 쓰면 유니티 것을 뜻하도록 정해 둡니다.
using Vector3 = UnityEngine.Vector3;

#if UNITY_EDITOR
// [보안/개발 전용] 로컬 자체 서명 인증서를 "그냥 믿어 주는" 도우미입니다. 에디터에서만 존재하며 빌드(출시)본에는 포함되지 않습니다.
public class DevAcceptAllCertificates : CertificateHandler
{
    // 서버가 보여 준 인증서를 검사하는 함수입니다.
    protected override bool ValidateCertificate(byte[] certificateData)
    {
        // 개발 중에는 무조건 통과시킵니다. (실서버에서는 절대 이렇게 하면 안 됩니다)
        return true;
    }
}
#endif

// 네트워크 담당자 스크립트입니다. 오브젝트에 붙여서 쓰는 MonoBehaviour 입니다.
public class NetworkManager : MonoBehaviour
{
    // ===== 싱글톤: 게임 전체에서 딱 한 명만 존재하는 네트워크 담당자입니다 =====
    public static NetworkManager Instance { get; private set; }

    // ===== 서버 방 정원입니다. (서버 maxRoomPlayers 와 같아야 합니다) =====
    public const int MaxRoomPlayers = 6;

    // ===== 씬 이름 설정 (Build Settings 의 씬 이름과 똑같아야 합니다) =====
    [Header("씬 이름 (Build Settings 에 등록된 이름과 같아야 합니다)")]
    [SerializeField] private string titleSceneName = "TitleScene";     // 로그인 화면 씬 이름입니다.
    [SerializeField] private string lobbySceneName = "LobbyScene";     // 로비(매칭 대기) 씬 이름입니다.
    [SerializeField] private string gameSceneName = "Game_BattleRoyale"; // 인게임 전투 씬 이름입니다.

    // ===== 타이틀 설정 =====
    [Header("타이틀")]
    [SerializeField] private bool autoLoginOnTitle = false; // 켜면 TitleScene 시작 때 버튼 없이 자동 로그인합니다. (기본은 꺼짐: 닉네임 입력 후 버튼으로 접속)

    // ===== 서버 주소 설정 (유니티 Inspector 창에서 바꿀 수 있습니다) =====
    // 주의1) https 는 wss 와, http 는 ws 와 짝을 맞추세요.
    // 주의2) 로컬 Caddy 인증서는 자체 서명이라 'Allow Self Signed In Editor' 를 켜야 에디터에서 통과합니다.
    // 주의3) 출시 빌드에서는 자체 서명 인증서가 통하지 않습니다. 실제 도메인 + 정식 인증서를 쓰세요.
    [Header("서버 주소")]
    [SerializeField] private string httpBaseUrl = "https://localhost"; // 로그인용 HTTP(S) 주소입니다.
    [SerializeField] private string wsUrl = "wss://localhost/ws";      // 실시간 WebSocket(S) 주소입니다. (토큰은 헤더로 보냅니다)

    // ===== [보안] 개발용 인증서 설정 =====
    [Header("보안(개발용) - 출시 빌드에는 적용되지 않습니다")]
    [SerializeField] private bool allowSelfSignedInEditor = true; // 에디터에서만 자체 서명 인증서를 신뢰합니다.

    // ===== 내 캐릭터 설정 =====
    [Header("내 캐릭터 (프리팹을 비워 두면 파란 큐브가 자동으로 만들어집니다)")]
    [SerializeField] private GameObject myCharacterPrefab; // 내 캐릭터 프리팹입니다. 아레나 씬이 로드될 때마다 이것으로 만듭니다.
    [SerializeField] private float moveSpeed = 5f;         // 기본 이동 속도(m/초)입니다. 서버 serverMoveSpeed(5.0) 와 반드시 같아야 합니다.
    [SerializeField] private float mapLimit = 40f;         // 맵 경계입니다. 서버 mapLimit(40) 과 같아야 합니다. (80m x 80m)

    // ===== 고정 틱 설정 =====
    [Header("고정 틱 (서버 fixedDeltaTime 0.05초와 같아야 합니다)")]
    [SerializeField] private float fixedTickInterval = 0.05f; // 한 틱의 길이(초)입니다. (20Hz)
    [SerializeField] private int maxCatchUpTicks = 5;         // 한 프레임에 따라잡을 수 있는 최대 틱 수입니다.

    // ===== 서버 재조정(Reconciliation) 설정 =====
    [Header("서버 재조정 설정")]
    [SerializeField] private float reconcileTolerance = 0.05f; // 같은 번호 기준 오차가 이 값(m) 이하면 "일치"로 봅니다.
    [SerializeField] private float hardSnapDistance = 3f;      // 오차가 이 값(m)을 넘으면 즉시 서버 위치로 이동합니다.
    [SerializeField] private float offsetDecay = 12f;          // 재조정으로 생긴 화면 어긋남이 줄어드는 속도입니다.

    // ===== 공격 입력 설정 =====
    [Header("공격 입력")]
    [SerializeField] private float attackSendInterval = 0.1f; // 공격 버튼을 누르고 있을 때 패킷을 보내는 간격(초)입니다. (쿨타임은 서버가 검사합니다)

    // ===== [17단계] 조준선 설정 =====
    [Header("조준선 (공격 스틱을 드래그할 때 표시)")]
    [SerializeField] private float aimIndicatorLength = 8f;   // 조준선의 길이(m)입니다.
    [SerializeField] private Color aimIndicatorColor = new Color(1f, 1f, 0.3f, 0.85f); // 조준선 색입니다.

    // ===== 레벨업 카드 선택 설정 =====
    [Header("레벨업 카드 선택 (서버 choiceTimeout 200틱 = 10초와 같아야 합니다)")]
    [SerializeField] private float levelUpChoiceSeconds = 10f;   // 서버가 자동 선택하기까지의 제한시간(초)입니다. (UI 게이지 계산용)
    [SerializeField] private bool enableLegacyCardKeys = false;  // 켜면 NetworkManager 가 1,2,3 키를 직접 처리합니다. (HUD 가 처리하므로 기본은 끕니다)

    // ===== 카메라 설정 =====
    [Header("카메라")]
    [SerializeField] private bool followCamera = true;                          // 켜면 Camera.main 이 내 캐릭터를 따라다닙니다.
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 35f, -18f); // 내 캐릭터 기준 카메라 위치입니다.
    [SerializeField] private float spectateFollowSpeed = 8f;                    // [17단계] 관전 중 카메라가 대상을 따라가는 부드러움입니다. (클수록 빠름)

    // ===== [17단계] 월드 체력바 설정 =====
    [Header("월드 체력바 (프리팹을 비워 두면 코드가 기본 체력바를 만듭니다)")]
    [SerializeField] private GameObject healthBarPrefab;     // WorldHealthBar 가 붙은 프리팹입니다. (선택)
    [SerializeField] private float playerBarHeight = 1.8f;   // 플레이어 위치에서 체력바까지의 높이(m)입니다.
    [SerializeField] private float playerBarWidth = 3f;      // 플레이어 체력바의 월드 가로 길이(m)입니다.
    [SerializeField] private float mobBarWidth = 2.4f;       // 캡슐/드론 체력바의 월드 가로 길이(m)입니다.
    [SerializeField] private float bossBarWidth = 5f;        // 보스 체력바의 월드 가로 길이(m)입니다.
    [SerializeField] private Color myBarColor = new Color(0.25f, 0.9f, 0.3f, 1f);    // 내 체력바 색(초록)입니다.
    [SerializeField] private Color enemyBarColor = new Color(0.95f, 0.2f, 0.2f, 1f); // 적 플레이어 체력바 색(빨강)입니다.
    [SerializeField] private Color mobBarColor = new Color(1f, 0.6f, 0.1f, 1f);      // 캡슐/드론 체력바 색(주황)입니다.
    [SerializeField] private Color bossBarColor = new Color(0.65f, 0.25f, 0.95f, 1f); // 보스 체력바 색(보라)입니다.

    // ===== 안티치트 테스트 설정 =====
    [Header("안티치트 테스트용 (출시 빌드에서는 반드시 끄세요)")]
    [SerializeField] private bool enableCheatTestKeys = true; // 켜면 Left Shift 를 누른 채 이동할 때 입력값을 부풀려 보냅니다.
    [SerializeField] private float speedHackMultiplier = 3f;  // 부풀리는 배율입니다. (서버가 정규화하므로 속도는 그대로여야 정상입니다)

    // ===== 상대 캐릭터 설정 =====
    [Header("상대 캐릭터 / 에셋 (비워 두면 기본 도형을 씁니다)")]
    [SerializeField] private GameObject otherPlayerPrefab;  // 상대 캐릭터 프리팹입니다. 비우면 빨간 큐브입니다.
    [SerializeField] private GameObject mobBoxPrefab;       // 에너지 캡슐 프리팹입니다. 비우면 하늘색 큐브입니다.
    [SerializeField] private GameObject mobDronePrefab;     // 경비 드론 프리팹입니다. 비우면 주황 구입니다.
    [SerializeField] private GameObject mobBossPrefab;      // 보스 프리팹입니다. 비우면 보라색 원기둥입니다.
    [SerializeField] private GameObject projectilePrefab;   // 투사체 프리팹입니다. 비우면 작은 구입니다.
    [SerializeField] private GameObject gemPrefab;          // 보석 프리팹입니다. 비우면 노란 작은 구입니다.
    [SerializeField] private float otherPlayerLerpSpeed = 15f; // 상대 캐릭터가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float mobLerpSpeed = 15f;         // 몬스터가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float projectileLerpSpeed = 30f;  // 투사체가 목표 위치를 따라가는 속도입니다. (빠르게 날아가므로 큽니다)

    // ===== 자동 재접속 설정 =====
    [Header("자동 재접속(Auto-Reconnect) 설정")]
    [SerializeField] private int maxReconnectAttempts = 8;  // 재접속(및 타이틀 로그인 재시도)을 최대 몇 번까지 시도할지 정합니다.
    [SerializeField] private float baseReconnectDelay = 1f; // 첫 재접속 시도 전에 기다리는 시간(초)입니다. 실패할 때마다 2배가 됩니다.
    [SerializeField] private float maxReconnectDelay = 15f; // 대기 시간의 상한(초)입니다.
    [SerializeField] private float connectTimeout = 5f;     // 연결 1회 시도에서 성공을 기다려 주는 최대 시간(초)입니다.
    [SerializeField] private int reLoginEvery = 3;          // 몇 번 시도할 때마다 HTTP 로 재로그인할지 정합니다.

    // ===== 내 정보 =====
    public long MyPlayerId { get; private set; } = 0;     // 서버가 붙여 준 내 플레이어 번호입니다. 로그인 전에는 0 입니다. (씬을 넘나들어도 유지됩니다)
    public bool IsLoggedIn { get; private set; } = false; // 로그인이 성공했는지 나타냅니다.
    // 지금 웹소켓이 정상적으로 열려 있는지 알려 주는 표시입니다.
    public bool IsConnected
    {
        get { return websocket != null && websocket.State == WebSocketState.Open; } // 만들어져 있고 상태가 "열림"이면 true 입니다.
    }

    // ===== 닉네임 (내 기기에만 저장되며 서버로는 보내지 않습니다) =====
    public string Nickname { get; private set; } = "";    // 내가 정한 닉네임입니다. 비어 있으면 아직 정하지 않은 것입니다.
    private const string NicknamePrefsKey = "player_nickname"; // PlayerPrefs 에 저장할 때 쓰는 이름표입니다.
    private const int MaxNicknameLength = 12;             // 닉네임 최대 글자 수입니다.

    // 닉네임을 정하고 기기에 저장합니다. (앞뒤 공백 제거, 최대 12자)
    public void SetNickname(string value)
    {
        string v = string.IsNullOrEmpty(value) ? "" : value.Trim();         // 앞뒤 공백을 지웁니다.
        if (v.Length > MaxNicknameLength) v = v.Substring(0, MaxNicknameLength); // 너무 길면 자릅니다.
        Nickname = v;                                                       // 메모리에 기억합니다.
        PlayerPrefs.SetString(NicknamePrefsKey, v);                         // 기기에 저장합니다.
        PlayerPrefs.Save();                                                 // 바로 디스크에 씁니다.
    }

    // ===== 타이틀/로비 UI 가 조회하는 공개 프로퍼티들 =====
    public bool IsTitleLogging { get { return isTitleLogging; } }          // 타이틀에서 로그인 시도 중인지 나타냅니다.
    public bool LoginFailedFinal { get { return loginFailedFinal; } }      // 타이틀 로그인이 모두 실패했는지 나타냅니다.
    public int LoginAttempt { get { return loginAttempt; } }               // 지금 몇 번째 로그인 시도인지입니다.
    public int MaxLoginAttempts { get { return maxReconnectAttempts; } }   // 로그인 최대 시도 횟수입니다.
    public bool IsMatchStarting { get { return matchStarting; } }          // 매칭 서버에 연결을 시도하는 중인지 나타냅니다.
    public bool IsMatchmaking { get { return matchStarting || isWaitingInLobby; } } // 매칭 중(연결 시도 + 방에서 대기)인지 나타냅니다.
    public int LobbyPlayerCount { get { return lobbyPlayerCount; } }      // 대기 중인 방의 현재 인원입니다. (첫 스냅샷 전에는 0)
    public string LastMatchError { get { return lastMatchError; } }       // 마지막 매칭 실패 이유입니다. (없으면 빈 글자)

    // ===== HUD 가 조회하는 공개 프로퍼티들 (읽기 전용) =====
    public float MyHp { get { return myHp; } }                       // 내 현재 체력입니다.
    public float MyMaxHp { get { return myMaxHp; } }                 // 내 최대 체력입니다.
    public int MyLevel { get { return myLevel; } }                   // 내 현재 레벨입니다.
    public int MyExp { get { return myExp; } }                       // 현재 레벨에서 모은 경험치입니다.
    public int MyNextExp { get { return myNextExp; } }               // 다음 레벨까지 필요한 경험치입니다.
    public int CurrentPhase { get { return phase; } }                // 현재 페이즈입니다. (0=대기, 1=파밍기, 2=압박기, 3=서든데스)
    public float CurrentMatchTime { get { return matchTime; } }      // 매치 경과 시간(초)입니다.
    public bool IsMyDead { get { return myIsDead; } }                // 내가 죽어 있는지 나타냅니다.
    public bool IsMatchEnded { get { return matchEnded; } }          // 매치가 끝났는지 나타냅니다.
    public int[] MyCardLevels { get { return myCardLevels; } }       // 내 카드 C01~C10 의 현재 레벨 10칸입니다. (0=없음, 1~3)
    public IList<string> PendingChoices { get { return pendingChoices; } } // 고르지 않은 카드 후보 목록입니다. (없으면 null)
    public MatchEnd LastMatchEnd { get { return lastMatchEnd; } }    // 마지막으로 받은 매치 종료 정보입니다. (없으면 null)
    public float LevelUpChoiceStartTime { get { return levelUpChoiceStartTime; } }   // 카드 선택지를 받은 유니티 시각(초)입니다.
    public float LevelUpChoiceDuration { get { return levelUpChoiceSeconds; } }      // 자동 선택까지의 제한시간(초)입니다.
    // 남은 선택 시간 비율입니다. 1 = 방금 시작, 0 = 시간 끝. 선택지가 없으면 0 입니다.
    public float LevelUpChoiceRemainingRatio
    {
        get
        {
            if (pendingChoices == null || levelUpChoiceSeconds <= 0f) return 0f;          // 선택지가 없으면 0 입니다.
            float elapsed = Time.time - levelUpChoiceStartTime;                           // 선택지를 받은 뒤 흐른 시간입니다.
            return Mathf.Clamp01(1f - elapsed / levelUpChoiceSeconds);                    // 1 에서 0 으로 줄어드는 비율입니다.
        }
    }

    // ===== [17단계] 관전 관련 공개 프로퍼티와 메서드 (BattleHUDManager 가 사용합니다) =====
    // 지금 관전 중인지 나타냅니다. (아레나가 열려 있고, 내가 죽었고, 매치가 안 끝났을 때)
    public bool IsSpectating { get { return arenaReady && myIsDead && !matchEnded; } }
    // 지금 관전 중인 플레이어 번호입니다. (대상이 없으면 0)
    public long SpectateTargetId { get { return spectateTargetId; } }
    // 지금 관전할 수 있는(살아 있는) 상대 플레이어 수입니다.
    public int SpectateCandidateCount
    {
        get
        {
            FillSpectateCache();            // 살아 있는 상대 목록을 새로 채웁니다.
            return spectateCache.Count;     // 그 수를 돌려줍니다.
        }
    }
    // 다음 플레이어로 관전 대상을 바꿉니다.
    public void SpectateNext() { StepSpectate(1); }
    // 이전 플레이어로 관전 대상을 바꿉니다.
    public void SpectatePrev() { StepSpectate(-1); }

    // ===== 외부에 알려 주는 신호(이벤트) =====
    public event Action<long, Vector3> OnOtherPlayerMoved;   // 다른 플레이어의 위치를 받았을 때 알려 줍니다.
    public event Action<long> OnOtherPlayerEntered;          // 다른 플레이어 캐릭터가 만들어졌을 때 알려 줍니다.
    public event Action<long> OnOtherPlayerLeft;             // 다른 플레이어 캐릭터가 삭제되었을 때 알려 줍니다.
    public event Action<Vector3> OnPositionCorrected;        // (구버전 호환) 서버가 내 위치를 강제로 보정했을 때 알려 줍니다.
    public event Action OnReconnecting;                      // 재접속을 시작할 때 알려 줍니다.
    public event Action OnConnected;                         // 연결(또는 재접속)에 성공했을 때 알려 줍니다.
    public event Action OnConnectionFailed;                  // 재접속(또는 로그인)을 모두 실패해서 포기했을 때 알려 줍니다.
    public event Action<IList<string>> OnLevelUpChoices;     // 레벨업 카드 선택지를 받았을 때 알려 줍니다. (카드 ID 목록)
    public event Action<MatchEnd> OnMatchEnded;              // 매치 종료 패킷을 받았을 때 알려 줍니다.

    // ===== 입력 기록(큐) 한 칸의 양식 =====
    private sealed class InputRecord
    {
        public uint seq;        // 이 입력의 순서 번호입니다. (서버로 보낸 sequence_id 와 같습니다)
        public Vector2 dir;     // 이 입력의 방향입니다. (x = 좌우, y = 앞뒤, 길이 1 이하)
        public float mult;      // 이 입력을 적용할 때 쓴 이동 속도 배율입니다. (재조정 때 같은 값으로 다시 재생합니다)
        public Vector3 endPos;  // 이 입력 1틱을 적용한 "직후"의 내 예측 위치입니다. (서버 확정 좌표와 점 대 점으로 비교합니다)
    }

    // ===== 몬스터 화면 정보 한 칸의 양식 =====
    private sealed class MobView
    {
        public GameObject go;       // 화면에 있는 몬스터 오브젝트입니다.
        public Renderer rend;       // 색을 바꾸기 위한 그리기 도구입니다.
        public Color baseColor;     // 평상시 색입니다.
        public Vector3 target;      // 서버가 알려 준 최신 위치입니다. (이쪽으로 부드럽게 따라갑니다)
        public bool fusing;         // 자폭 경고/광폭화 중인지 나타냅니다.
        public int kind;            // 종류입니다. (1=캡슐, 2=드론, 3=보스)
        public WorldHealthBar bar;  // [17단계] 이 몬스터 머리 위의 체력바입니다.
    }

    // ===== 투사체 화면 정보 한 칸의 양식 =====
    private sealed class ProjView
    {
        public GameObject go;    // 화면에 있는 투사체 오브젝트입니다.
        public Vector3 target;   // 서버가 알려 준 최신 위치입니다.
    }

    // ===== 내부에서 쓰는 변수 =====
    private Transform myCharacter;                // 내 캐릭터의 Transform 입니다. 아레나 씬이 로드될 때마다 새로 만듭니다.
    private string deviceId = "";                 // 이 기기를 서버에 알려 주는 ID입니다. (재로그인 때도 같은 값을 씁니다)
    private string sessionToken = "";             // 서버가 발급한 세션 토큰입니다. (메모리에만 보관하며 씬을 넘어도 유지됩니다)
    private WebSocket websocket;                  // 서버와 연결된 웹소켓 통로입니다.
    private bool isReconnecting = false;          // 재접속 작업이 진행 중인지 나타냅니다.
    private volatile bool reconnectRequested = false;   // "재접속이 필요하다"는 요청 표시입니다.
    private volatile bool socketClosedFlag = false;     // 이번에 시도한 웹소켓이 닫혔는지 나타냅니다.
    private volatile bool authFailed = false;           // 서버가 토큰을 거절(401)했는지 나타냅니다.
    private volatile bool connectionJustOpened = false; // 연결이 막 열려서 예측 상태를 초기화해야 한다는 표시입니다.
    private bool isQuitting = false;              // 게임을 끝내는 중인지 나타냅니다.

    // ----- 씬 흐름 제어 변수 -----
    private volatile bool isIntentionalDisconnect = false; // 유저가 일부러 로비로 나간 것인지 나타냅니다. true 면 자동 재접속을 하지 않습니다.
    private volatile bool wantConnection = false;          // "지금은 서버에 연결되어 있어야 하는 상태"인지 나타냅니다. (매치 시작 ~ 로비 복귀 사이에 true)
    private volatile bool pendingLoadGameScene = false;    // 매치가 시작되어 인게임 씬으로 넘어가야 한다는 표시입니다. (실제 전환은 Update 에서 합니다)
    private bool matchStarting = false;                    // 로비에서 "매칭 시작"을 눌러 연결을 시도하는 중인지 나타냅니다.
    private bool isReturningToLobby = false;               // 로비 복귀 작업이 진행 중인지 나타냅니다. (버튼 연타 방지)
    private bool isTitleLogging = false;                   // 타이틀 씬에서 로그인 시도 중인지 나타냅니다.
    private bool loginFailedFinal = false;                 // 타이틀 씬에서 로그인을 모두 실패했는지 나타냅니다. (재시도 안내용)
    private int loginAttempt = 0;                          // 로그인 재시도 중 현재 몇 번째 시도인지입니다.
    private bool arenaReady = false;                       // 아레나 오브젝트(내 캐릭터, 경계선)가 만들어져 있는지 나타냅니다.
    private volatile bool matchCancelRequested = false;    // 유저가 매칭 취소를 눌렀는지 나타냅니다.
    private bool isWaitingInLobby = false;                 // 서버 방에 들어가 로비 씬에서 매치 시작을 기다리는 중인지 나타냅니다.
    private int lobbyPlayerCount = 0;                      // 대기 중인 방의 인원입니다. (스냅샷에서 읽습니다)
    private string lastMatchError = "";                    // 마지막 매칭 실패 이유입니다.
    private readonly List<byte[]> pendingMessages = new List<byte[]>(); // 아레나가 준비되기 전에 도착한 서버 패킷을 임시로 쌓아 두는 곳입니다.
    private const int maxPendingMessages = 256;            // 임시 보관함의 최대 크기입니다.

    private bool hasSpawn = false;                // 서버가 정한 내 시작 위치를 받았는지 나타냅니다. false 인 동안은 입력을 보내지 않습니다.
    private bool needSnapToServer = true;         // 다음 스냅샷에서 내 위치를 서버 값으로 맞춰야 하는지 나타냅니다.
    private Vector3 predictedPos = Vector3.zero;     // 내 캐릭터의 "논리적" 위치입니다.
    private Vector3 prevPredictedPos = Vector3.zero; // 바로 직전 틱이 끝났을 때의 논리 위치입니다. (화면 보간용)
    private Vector3 visualOffset = Vector3.zero;     // 재조정으로 생긴 화면상의 어긋남입니다. (시간이 지나면 0 으로 줄어듭니다)
    private readonly List<InputRecord> history = new List<InputRecord>(); // 서버로 보낸 입력들의 기록(큐)입니다.
    private const int maxHistory = 512;           // 기록의 최대 개수입니다.
    private uint nextSeq = 1;                     // 다음에 보낼 입력 순서 번호입니다. (1부터 시작, 0 은 서버가 무시)
    private Vector2 lastSentDir = Vector2.zero;   // 마지막으로 보낸 입력 방향입니다.
    private float tickAccumulator = 0f;           // 흐른 시간을 모아 두는 누적기입니다.
    private Vector2 facingDir = new Vector2(0f, 1f); // [17단계] 내가 마지막으로 바라본 방향입니다. (적이 없을 때 오토에임이 쏘는 방향)

    // ----- 내 상태와 매치 정보 (HUD, 예측에 사용) -----
    private float currentMult = 1f;               // 서버가 알려 준 내 이동 속도 배율입니다. (C03, C06 반영)
    private bool myIsDead = false;                // 내가 죽어 있는지 나타냅니다. (죽으면 서버가 위치를 움직이지 않습니다)
    private bool matchEnded = false;              // 매치가 끝났는지 나타냅니다. (끝나면 서버가 위치를 움직이지 않습니다)
    private float myHp, myMaxHp;                  // 내 체력과 최대 체력입니다.
    private int myLevel, myExp, myNextExp;        // 내 레벨, 경험치, 다음 레벨 필요 경험치입니다.
    private string myCardsText = "";              // 내가 가진 카드 목록 글자입니다.
    private int[] myCardLevels = new int[10];     // 내 카드 C01~C10 의 현재 레벨입니다. (0 = 없음)
    private int phase;                            // 현재 페이즈입니다. (0=대기, 1~3)
    private float matchTime;                      // 매치 경과 시간(초)입니다.
    private List<string> pendingChoices = null;   // 아직 고르지 않은 레벨업 카드 후보 목록입니다. (없으면 null)
    private float levelUpChoiceStartTime = 0f;    // 카드 선택지를 받은 유니티 시각(초)입니다.
    private MatchEnd lastMatchEnd = null;         // 마지막으로 받은 매치 종료 정보입니다.

    // ----- 스냅샷 시간 정보 (수호 구체 보간에 사용) -----
    private uint lastServerTick = 0;              // 마지막으로 받은 스냅샷의 서버 틱입니다.
    private float lastSnapshotTime = 0f;          // 그 스냅샷을 받은 유니티 시각(초)입니다.

    // ----- 공격 입력 -----
    private float nextAttackSendTime = 0f;        // 다음에 공격 패킷을 보낼 수 있는 유니티 시각입니다.

    // ----- [17단계] 관전과 카메라 -----
    private long spectateTargetId = 0;            // 지금 관전 중인 플레이어 번호입니다. (0 이면 없음)
    private readonly List<long> spectateCache = new List<long>(); // 관전 가능한(살아 있는) 상대 번호를 잠깐 담아 두는 목록입니다. (매번 새로 만들지 않으려고 재사용합니다)
    private Vector3 cameraFocus = Vector3.zero;   // 카메라가 바라보는 지점입니다. (관전 중에는 부드럽게 이동합니다)
    private bool cameraFocusInit = false;         // cameraFocus 가 한 번이라도 정해졌는지 나타냅니다.

    // ----- 화면 오브젝트 보관함들 (아레나를 벗어나면 모두 비웁니다) -----
    private readonly Dictionary<long, GameObject> otherPlayers = new Dictionary<long, GameObject>(); // 상대 캐릭터 (번호 -> 오브젝트)
    private readonly Dictionary<long, Vector3> targetPositions = new Dictionary<long, Vector3>();     // 상대 캐릭터의 목표 위치
    private readonly Dictionary<long, WorldHealthBar> otherBars = new Dictionary<long, WorldHealthBar>(); // [17단계] 상대 캐릭터의 체력바
    private readonly Dictionary<long, MobView> mobViews = new Dictionary<long, MobView>();            // 몬스터 (번호 -> 화면 정보)
    private readonly Dictionary<long, ProjView> projViews = new Dictionary<long, ProjView>();         // 투사체 (번호 -> 화면 정보)
    private readonly Dictionary<long, GameObject> gemViews = new Dictionary<long, GameObject>();      // 경험치 보석 (번호 -> 오브젝트)
    private readonly Dictionary<long, int> orbLevels = new Dictionary<long, int>();                   // 플레이어별 C09 수호 구체 레벨
    private readonly Dictionary<long, List<GameObject>> orbViews = new Dictionary<long, List<GameObject>>(); // 플레이어별 수호 구체 오브젝트들
    private readonly List<GameObject> meteorViews = new List<GameObject>();                           // 유성 장판 오브젝트 풀입니다.
    private WorldHealthBar myBar;                 // [17단계] 내 캐릭터 머리 위 체력바입니다.
    private LineRenderer aimLine;                 // [17단계] 공격 스틱을 드래그할 때 보이는 조준선입니다.

    // ----- 자기장 선 -----
    private LineRenderer safeBoundLine;           // 줄어드는 안전 구역 사각 선입니다.
    private LineRenderer mapBorderLine;           // 맵 경계 사각 선입니다. (고정)
    private float targetSafeBound = 40f;          // 서버가 알려 준 안전 구역 반변 길이입니다.
    private float displayedSafeBound = 40f;       // 화면에 그리는 안전 구역 반변 길이입니다. (부드럽게 따라갑니다)

    // 유성 장판이 예고되는 총 틱 수입니다. (서버 meteorDelay = 30틱과 같습니다)
    private const float meteorDelayTicks = 30f;
    // C09 수호 구체 상수입니다. (서버 orbStep, orbOrbit 와 같아야 합니다)
    private const float orbStep = 0.15f;
    private const float orbOrbit = 2.0f;

    // ===== Awake: 오브젝트가 만들어지는 가장 첫 순간에 한 번 실행됩니다 =====
    private void Awake()
    {
        // 이미 다른 네트워크 담당자가 있다면
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); // 중복이니 이 오브젝트를 없앱니다.
            return;              // 여기서 끝냅니다. (씬 로드 신호도 구독하지 않습니다)
        }
        Instance = this;                // 내가 유일한 담당자로 등록됩니다.
        DontDestroyOnLoad(gameObject);  // 씬이 바뀌어도 사라지지 않게 합니다.
        SceneManager.sceneLoaded += OnSceneLoaded; // 씬이 로드될 때마다 OnSceneLoaded 가 불리도록 신청합니다.
        Nickname = PlayerPrefs.GetString(NicknamePrefsKey, ""); // 기기에 저장된 닉네임을 불러옵니다.

#if UNITY_EDITOR
        // [보안/개발 전용] 에디터에서 자체 서명 인증서 허용이 켜져 있다면
        if (allowSelfSignedInEditor)
        {
            // 웹소켓(wss) 연결 때 서버 인증서 검사를 통과시킵니다. (에디터 실행 중에만 적용됩니다)
            System.Net.ServicePointManager.ServerCertificateValidationCallback =
                (sender, certificate, chain, sslPolicyErrors) => true;
            Debug.LogWarning("[보안] 에디터 전용: 자체 서명 인증서를 허용 중입니다. 출시 빌드에는 적용되지 않습니다.");
        }
#endif
    }

    // ===== Start: 게임이 시작될 때 한 번 실행됩니다 =====
    private void Start()
    {
        string sceneName = SceneManager.GetActiveScene().name; // 지금 열려 있는 씬의 이름입니다.

        // 인게임 씬에서 바로 시작했다면 (에디터에서 Game_BattleRoyale 을 열고 Play 를 누른 경우)
        if (sceneName == gameSceneName)
        {
            EnterArena();                              // 아레나 오브젝트를 만듭니다. (이미 만들어졌다면 아무 일도 하지 않습니다)
            StartCoroutine(DirectGameStartRoutine());  // 로그인과 웹소켓 연결을 연속으로 실행합니다. (테스트 편의 기능)
        }
        // 타이틀 씬이라면
        else if (sceneName == titleSceneName)
        {
            if (autoLoginOnTitle)                      // 자동 로그인이 켜져 있을 때만
            {
                StartCoroutine(TitleLoginRoutine());   // 로그인 후 로비로 넘어갑니다. (꺼져 있으면 TitleUIManager 의 버튼이 BeginTitleLogin 을 부릅니다)
            }
        }
        // 그 밖의 씬(로비 씬을 직접 연 경우 등)이라면
        else
        {
            StartCoroutine(LoginOnlyRoutine());        // 로그인만 하고 그 씬에서 대기합니다.
        }
    }

    // ===== 씬이 로드될 때마다 호출되는 함수 =====
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 인게임 씬이 로드되었다면
        if (scene.name == gameSceneName)
        {
            isWaitingInLobby = false; // 로비 대기 상태는 끝났습니다.
            EnterArena();             // 아레나 오브젝트(내 캐릭터, 경계선)를 만들고 보관해 둔 패킷을 처리합니다.
        }
        // 인게임이 아닌 다른 씬이 로드되었다면
        else
        {
            LeaveArena(); // 아레나에서 쓰던 오브젝트 참조와 보관함을 모두 비웁니다.
        }
    }

    // ===== 아레나에 들어갈 때: 내 캐릭터와 경계선을 만듭니다 =====
    private void EnterArena()
    {
        if (arenaReady) // 이미 만들어져 있다면
        {
            return;     // 중복으로 만들지 않습니다.
        }

        // 내 캐릭터가 없다면 (씬이 바뀌어 사라졌거나 처음이라면)
        if (myCharacter == null)
        {
            GameObject me;                                         // 만들 캐릭터입니다.
            if (myCharacterPrefab != null)                         // 프리팹이 연결되어 있다면
            {
                me = Instantiate(myCharacterPrefab);               // 프리팹을 복제해서 만듭니다.
            }
            else                                                   // 없다면
            {
                me = CreatePrimitiveVisual(PrimitiveType.Cube, new Color(0.2f, 0.4f, 1f, 1f), Vector3.one); // 파란 큐브를 만듭니다.
            }
            me.name = "MyCharacter";                               // 하이어라키에서 알아보기 쉽게 이름을 붙입니다.
            myCharacter = me.transform;                            // 내 캐릭터로 등록합니다.
        }
        // 맵 경계선(회색)과 안전 구역 선(빨강)을 만듭니다.
        mapBorderLine = CreateSquareLine("MapBorderLine", new Color(0.6f, 0.6f, 0.6f, 1f), 0.2f);
        safeBoundLine = CreateSquareLine("SafeBoundLine", new Color(1f, 0.15f, 0.15f, 1f), 0.4f);
        targetSafeBound = mapLimit;                 // 안전 구역 목표를 맵 전체로 시작합니다.
        displayedSafeBound = mapLimit;              // 화면에 그리는 안전 구역도 맵 전체로 시작합니다.
        SetSquareLine(mapBorderLine, mapLimit);     // 맵 경계선 위치를 정합니다. (고정)
        SetSquareLine(safeBoundLine, displayedSafeBound); // 안전 구역 선의 시작 위치를 정합니다.

        // [17단계] 조준선과 내 체력바를 만듭니다.
        aimLine = CreateAimLine();                                                       // 조준선을 만듭니다. (처음에는 숨김)
        myBar = CreateWorldBar(myCharacter, playerBarHeight, playerBarWidth, myBarColor); // 내 머리 위 체력바입니다. (초록)
        cameraFocusInit = false;                                                         // 카메라 시선을 새로 잡게 합니다.

        arenaReady = true;                          // 아레나 준비 완료 표시를 켭니다.

        // 아레나가 준비되기 전에 도착해서 보관해 둔 패킷이 있다면 순서대로 처리합니다.
        if (pendingMessages.Count > 0)
        {
            List<byte[]> copy = new List<byte[]>(pendingMessages); // 처리 중에 목록이 바뀌어도 안전하도록 복사합니다.
            pendingMessages.Clear();                               // 보관함을 비웁니다.
            foreach (byte[] bytes in copy)                         // 복사본을 순서대로
            {
                HandleServerMessage(bytes);                        // 하나씩 처리합니다.
            }
        }
    }

    // ===== 아레나를 벗어날 때: 만들어 둔 오브젝트 참조와 보관함을 모두 비웁니다 =====
    private void LeaveArena()
    {
        arenaReady = false;      // 아레나가 준비되지 않은 상태로 되돌립니다.
        pendingMessages.Clear(); // 임시 보관해 둔 패킷도 버립니다.

        // 상대 캐릭터를 모두 지웁니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            if (pair.Value != null) Destroy(pair.Value); // 오브젝트가 아직 있다면 삭제합니다.
        }
        otherPlayers.Clear();     // 보관함을 비웁니다.
        targetPositions.Clear();  // 목표 위치 기록도 비웁니다.

        // [17단계] 상대 체력바를 모두 지웁니다.
        foreach (KeyValuePair<long, WorldHealthBar> pair in otherBars)
        {
            DestroyBar(pair.Value); // 체력바를 삭제합니다.
        }
        otherBars.Clear();        // 보관함을 비웁니다.

        // 몬스터를 모두 지웁니다.
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            if (pair.Value.go != null) Destroy(pair.Value.go); // 오브젝트가 아직 있다면 삭제합니다.
            DestroyBar(pair.Value.bar);                        // [17단계] 몬스터 체력바도 삭제합니다.
        }
        mobViews.Clear();         // 보관함을 비웁니다.

        // 투사체를 모두 지웁니다.
        foreach (KeyValuePair<long, ProjView> pair in projViews)
        {
            if (pair.Value.go != null) Destroy(pair.Value.go); // 오브젝트가 아직 있다면 삭제합니다.
        }
        projViews.Clear();        // 보관함을 비웁니다.

        ClearGemViews();          // 보석을 모두 지웁니다.

        // 수호 구체를 모두 지웁니다.
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews)
        {
            foreach (GameObject orb in pair.Value)
            {
                if (orb != null) Destroy(orb); // 구체가 아직 있다면 삭제합니다.
            }
        }
        orbViews.Clear();         // 보관함을 비웁니다.
        orbLevels.Clear();        // 카드 레벨 기록도 비웁니다.

        // 유성 장판을 모두 지웁니다.
        foreach (GameObject z in meteorViews)
        {
            if (z != null) Destroy(z); // 장판이 아직 있다면 삭제합니다.
        }
        meteorViews.Clear();      // 풀을 비웁니다.

        // [17단계] 내 체력바와 조준선을 지웁니다.
        DestroyBar(myBar);                                         // 내 체력바를 삭제합니다.
        myBar = null;                                              // 참조를 비웁니다.
        if (aimLine != null) Destroy(aimLine.gameObject);          // 조준선을 삭제합니다.
        aimLine = null;                                            // 참조를 비웁니다.
        spectateTargetId = 0;                                      // 관전 대상을 비웁니다.
        cameraFocusInit = false;                                   // 카메라 시선 기록을 비웁니다.

        // 내 캐릭터와 경계선을 지우고 참조를 비웁니다.
        if (myCharacter != null) Destroy(myCharacter.gameObject); // 내 캐릭터를 삭제합니다.
        myCharacter = null;                                       // 참조를 비웁니다.
        if (mapBorderLine != null) Destroy(mapBorderLine.gameObject); // 맵 경계선을 삭제합니다.
        mapBorderLine = null;                                         // 참조를 비웁니다.
        if (safeBoundLine != null) Destroy(safeBoundLine.gameObject); // 안전 구역 선을 삭제합니다.
        safeBoundLine = null;                                         // 참조를 비웁니다.
    }

    // ===== Update: 매 프레임 실행됩니다 =====
    private void Update()
    {
        float dt = Time.deltaTime; // 이번 프레임에 흐른 시간(초)입니다.

        // 연결이 막 열렸다면 (서버가 첫 스냅샷을 보내기 전에 먼저 처리해야 하므로 메시지 처리보다 앞에 둡니다)
        if (connectionJustOpened)
        {
            connectionJustOpened = false; // 한 번만 처리하기 위해 표시를 끕니다.
            ResetPredictionState();       // 예측 상태를 처음 상태로 되돌립니다.
        }

        // 웹소켓은 아래 줄을 매 프레임 호출해야 받은 메시지를 처리합니다. (WebGL 이 아닌 환경에서만 필요)
#if !UNITY_WEBGL || UNITY_EDITOR
        if (websocket != null)
        {
            websocket.DispatchMessageQueue(); // 서버에서 받은 메시지를 처리합니다. (스냅샷 렌더링과 재조정이 여기서 일어납니다)
        }
#endif

        // 매치가 시작되어 인게임 씬으로 넘어가야 한다면
        if (pendingLoadGameScene)
        {
            pendingLoadGameScene = false; // 한 번만 처리하기 위해 표시를 끕니다.
            // 취소하지 않았고, 지금 인게임 씬이 아니라면
            if (!matchCancelRequested && SceneManager.GetActiveScene().name != gameSceneName)
            {
                isWaitingInLobby = false;                  // 로비 대기를 끝냅니다.
                SceneManager.LoadScene(gameSceneName);     // 인게임 씬으로 전환합니다.
            }
        }

        // 재접속 요청이 들어왔고, 아직 재접속 중이 아니며, 게임을 끝내는 중도 아니라면
        if (reconnectRequested && !isReconnecting && !isQuitting)
        {
            reconnectRequested = false;               // 표시를 끕니다.
            if (ShouldAutoReconnect())                // 자동 재접속을 해도 되는 상태라면 (일부러 나간 경우 등은 제외)
            {
                StartCoroutine(ReconnectRoutine());   // 백그라운드에서 재접속을 시작합니다.
            }
        }

        // 연결되어 있고 서버가 정해 준 시작 위치를 이미 받았고 아레나가 준비되었다면
        if (IsConnected && hasSpawn && arenaReady)
        {
            tickAccumulator += dt; // 흐른 시간을 누적기에 모읍니다.
            int ticksDone = 0;     // 이번 프레임에 처리한 틱 수입니다.
            // 누적 시간이 1틱(0.05초) 이상이고 따라잡기 상한을 넘지 않았다면 반복합니다.
            while (tickAccumulator >= fixedTickInterval && ticksDone < maxCatchUpTicks)
            {
                RunFixedTick();                      // 정확히 1틱만큼의 입력 처리와 예측 이동을 합니다.
                tickAccumulator -= fixedTickInterval; // 1틱 분량의 시간을 덜어 냅니다.
                ticksDone++;                          // 처리한 틱 수를 올립니다.
            }
            // 상한까지 처리했는데도 시간이 1틱 이상 남아 있다면 (앱이 오래 멈췄다 돌아온 경우)
            if (tickAccumulator >= fixedTickInterval)
            {
                tickAccumulator = 0f; // 밀린 시간은 버립니다.
            }
            HandleAttackInput(); // 공격 입력(마우스/스페이스/공격 스틱)을 처리합니다.
            if (enableLegacyCardKeys) // 옛 방식 카드 키 처리가 켜져 있을 때만
            {
                HandleCardKeys();     // 카드 선택 키(1, 2, 3)를 처리합니다. (기본은 HUD 가 처리합니다)
            }
        }

        // 아레나가 준비되어 있다면 화면 갱신 작업을 합니다.
        if (arenaReady)
        {
            SyncMyTransform(dt);     // 내 캐릭터의 화면 위치를 갱신합니다.
            SmoothMoveOthers(dt);    // 상대 캐릭터, 몬스터, 투사체를 목표 위치로 부드럽게 움직입니다.
            UpdateMobBlink();        // 자폭 경고/광폭화 중인 몬스터를 붉게 깜빡이게 합니다.
            UpdateOrbs();            // C09 수호 구체를 공전시킵니다.
            UpdateSafeBoundLine(dt); // 안전 구역 선을 부드럽게 줄입니다.
            UpdateMyBar();           // [17단계] 내 체력바를 갱신합니다.
            UpdateAimIndicator();    // [17단계] 조준선을 갱신합니다.
            HandleSpectateKeys();    // [17단계] 관전 대상 전환 키(Q/E)를 처리합니다.
        }
    }

    // ===== LateUpdate: 모든 이동이 끝난 뒤 카메라를 움직입니다 (평소에는 내 캐릭터, 죽으면 관전 대상) =====
    private void LateUpdate()
    {
        // 아레나가 준비되었고, 카메라 따라가기가 켜져 있고, 메인 카메라가 있다면
        if (!arenaReady || !followCamera || Camera.main == null)
        {
            return; // 할 일이 없습니다.
        }
        Camera cam = Camera.main;               // 메인 카메라입니다.
        Transform focusTarget = myCharacter;    // 기본은 내 캐릭터를 따라갑니다.
        bool spectating = IsSpectating;         // 지금 관전 중인지 확인합니다.
        if (spectating)                         // 죽어서 관전 중이라면
        {
            UpdateSpectateTarget();             // 대상이 아직 살아 있는지 확인하고, 아니면 다음 사람으로 바꿉니다.
            GameObject targetGo;                // 관전 대상의 오브젝트입니다.
            if (spectateTargetId != 0 && otherPlayers.TryGetValue(spectateTargetId, out targetGo) && targetGo != null)
            {
                focusTarget = targetGo.transform; // 관전 대상을 따라갑니다.
            }
        }
        if (focusTarget == null)                // 따라갈 대상이 없다면
        {
            return;                             // 끝냅니다.
        }
        Vector3 desired = focusTarget.position; // 카메라가 바라보고 싶은 지점입니다.
        if (!cameraFocusInit || !spectating)    // 처음이거나 관전 중이 아니라면
        {
            cameraFocus = desired;              // 바로 그 지점을 바라봅니다. (내 캐릭터는 즉시 따라갑니다)
            cameraFocusInit = true;             // 초기화 완료 표시를 켭니다.
        }
        else                                    // 관전 중이라면
        {
            cameraFocus = Vector3.Lerp(cameraFocus, desired, 1f - Mathf.Exp(-spectateFollowSpeed * Time.deltaTime)); // 부드럽게 따라갑니다.
        }
        cam.transform.position = cameraFocus + cameraOffset; // 바라보는 지점 위쪽 뒤에 놓습니다.
        cam.transform.LookAt(cameraFocus);                   // 그 지점을 바라봅니다.
    }

    // [17단계] 임시 OnGUI 는 없습니다. 타이틀은 TitleUIManager, 로비는 LobbyUIManager, 인게임은 BattleHUDManager 가 담당합니다.

    // ===== [17단계] 관전 대상 관련 도우미들 =====

    // 지금 관전할 수 있는(화면에 켜져 있는 = 살아 있는) 상대 번호를 spectateCache 에 채웁니다. (작은 번호부터)
    private void FillSpectateCache()
    {
        spectateCache.Clear();                                   // 이전 목록을 비웁니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers) // 모든 상대를 살펴봅니다.
        {
            if (pair.Value != null && pair.Value.activeSelf)     // 오브젝트가 있고 켜져 있다면 (죽은 상대는 꺼 둡니다)
            {
                spectateCache.Add(pair.Key);                     // 후보에 넣습니다.
            }
        }
        spectateCache.Sort();                                    // 번호 순서로 정렬합니다. (전환 순서가 일정해집니다)
    }

    // 관전 대상이 아직 유효한지 확인하고, 아니면 다음 사람으로 자동 전환합니다.
    private void UpdateSpectateTarget()
    {
        FillSpectateCache();                                     // 후보 목록을 채웁니다.
        if (spectateCache.Count == 0)                            // 관전할 사람이 아무도 없다면
        {
            spectateTargetId = 0;                                // 대상을 비웁니다.
            return;
        }
        if (spectateCache.Contains(spectateTargetId))            // 지금 대상이 아직 살아 있다면
        {
            return;                                              // 그대로 둡니다.
        }
        long next = spectateCache[0];                            // 기본은 가장 작은 번호입니다.
        for (int i = 0; i < spectateCache.Count; i++)            // 이전 대상보다 큰 번호 중 가장 가까운 사람을 찾습니다.
        {
            if (spectateCache[i] > spectateTargetId)
            {
                next = spectateCache[i];
                break;
            }
        }
        spectateTargetId = next;                                 // 새 대상으로 정합니다.
    }

    // 관전 대상을 한 칸씩 이동합니다. (direction: +1 다음, -1 이전)
    private void StepSpectate(int direction)
    {
        FillSpectateCache();                                     // 후보 목록을 채웁니다.
        int count = spectateCache.Count;                         // 후보 수입니다.
        if (count == 0) return;                                  // 후보가 없으면 끝냅니다.
        int idx = spectateCache.IndexOf(spectateTargetId);       // 지금 대상의 위치입니다.
        if (idx < 0) idx = 0;                                    // 목록에 없다면 처음부터 시작합니다.
        else idx = (idx + direction + count) % count;            // 한 칸 이동합니다. (끝에서 처음으로 이어집니다)
        spectateTargetId = spectateCache[idx];                   // 새 대상으로 정합니다.
    }

    // PC 테스트용: Q = 이전 플레이어, E = 다음 플레이어
    private void HandleSpectateKeys()
    {
        if (!IsSpectating) return;                               // 관전 중이 아니면 무시합니다.
        if (Input.GetKeyDown(KeyCode.Q)) SpectatePrev();         // Q 는 이전입니다.
        else if (Input.GetKeyDown(KeyCode.E)) SpectateNext();    // E 는 다음입니다.
    }

    // ===== [17단계] 월드 체력바 도우미들 =====

    // 체력바를 만들어 대상에 연결합니다. (프리팹이 있으면 그것을, 없으면 코드로 만든 기본 체력바를 씁니다)
    private WorldHealthBar CreateWorldBar(Transform target, float height, float widthMeters, Color color)
    {
        WorldHealthBar bar;                                      // 만들 체력바입니다.
        if (healthBarPrefab != null)                             // 프리팹이 연결되어 있다면
        {
            GameObject g = Instantiate(healthBarPrefab);         // 프리팹을 복제합니다.
            bar = g.GetComponent<WorldHealthBar>();              // 체력바 스크립트를 찾습니다.
            if (bar == null) bar = g.AddComponent<WorldHealthBar>(); // 없다면 붙입니다.
        }
        else                                                     // 없다면
        {
            bar = WorldHealthBar.CreateDefault();                // 코드로 기본 체력바를 만듭니다.
        }
        bar.Bind(target, height, widthMeters);                   // 대상을 따라다니게 하고 크기를 맞춥니다.
        bar.SetColor(color);                                     // 색을 정합니다.
        return bar;                                              // 완성된 체력바를 돌려줍니다.
    }

    // 체력바를 안전하게 삭제합니다.
    private void DestroyBar(WorldHealthBar bar)
    {
        if (bar != null) Destroy(bar.gameObject);                // 체력바 오브젝트를 삭제합니다.
    }

    // 몬스터 종류 번호를 이름으로 바꿉니다.
    private static string MobName(int kind)
    {
        if (kind == 1) return "에너지 캡슐";                     // 1 = 캡슐입니다.
        if (kind == 2) return "경비 드론";                       // 2 = 드론입니다.
        return "아레나 워든";                                    // 그 밖에는 보스입니다.
    }

    // 내 체력바의 이름, 레벨, 체력, 표시 여부를 매 프레임 갱신합니다.
    private void UpdateMyBar()
    {
        if (myBar == null) return;                               // 체력바가 없으면 끝냅니다.
        myBar.SetName(string.IsNullOrEmpty(Nickname) ? "나" : Nickname); // 내 닉네임입니다. (비어 있으면 "나")
        myBar.SetInfo(myLevel, myHp, myMaxHp, hasSpawn && !myIsDead);    // 죽었거나 아직 시작 위치를 못 받았다면 숨깁니다.
    }

    // ===== [17단계] 조준선 도우미들 =====

    // 조준선(LineRenderer)을 만듭니다. (처음에는 꺼 둡니다)
    private LineRenderer CreateAimLine()
    {
        GameObject go = new GameObject("AimIndicator");          // 빈 오브젝트를 만듭니다.
        LineRenderer lr = go.AddComponent<LineRenderer>();       // 선 그리기 도구를 붙입니다.
        lr.positionCount = 2;                                    // 점 2개(시작, 끝)로 이루어진 직선입니다.
        lr.useWorldSpace = true;                                 // 월드 좌표를 씁니다.
        lr.widthMultiplier = 0.15f;                              // 선 굵기입니다.
        lr.material = MakeMaterial(aimIndicatorColor);           // 선 색입니다.
        lr.startColor = aimIndicatorColor;                       // 시작 색입니다.
        lr.endColor = aimIndicatorColor;                         // 끝 색입니다.
        lr.enabled = false;                                      // 처음에는 숨깁니다.
        return lr;                                               // 만든 선을 돌려줍니다.
    }

    // 공격 스틱을 드래그하는 동안 내 캐릭터에서 조준 방향으로 선을 그립니다.
    private void UpdateAimIndicator()
    {
        if (aimLine == null) return;                             // 조준선이 없으면 끝냅니다.
        VirtualJoystick aim = VirtualJoystick.AimStick;          // 공격 스틱입니다.
        bool show = aim != null && aim.IsPressed && aim.IsDragging && !myIsDead && !matchEnded && myCharacter != null; // 드래그 중일 때만 보입니다.
        if (aimLine.enabled != show) aimLine.enabled = show;     // 바뀔 때만 켜고 끕니다.
        if (!show) return;                                       // 숨길 때는 여기까지입니다.
        Vector2 d = aim.AimDirection;                            // 조준 방향입니다.
        Vector3 start = myCharacter.position;                    // 내 위치에서 시작합니다.
        start.y = 0.15f;                                         // 바닥 위로 살짝 띄웁니다.
        Vector3 end = start + new Vector3(d.x, 0f, d.y) * aimIndicatorLength; // 조준 방향으로 뻗은 끝점입니다.
        aimLine.SetPosition(0, start);                           // 시작점을 정합니다.
        aimLine.SetPosition(1, end);                             // 끝점을 정합니다.
    }

    // ===== 자동 재접속을 해도 되는 상태인지 판단하는 함수 =====
    private bool ShouldAutoReconnect()
    {
        // 연결되어 있어야 하는 상태이고, 일부러 나간 게 아니고, 매치가 끝나지 않았고, 시작 연결 시도 중이 아니고, 이미 재접속 중이 아니고, 끝내는 중이 아니라면 true 입니다.
        return wantConnection && !isIntentionalDisconnect && !matchEnded && !matchStarting && !isReconnecting && !isQuitting;
    }

    // ===== 공개 메서드: 타이틀에서 닉네임을 정하고 서버에 접속(로그인)합니다 =====
    // 로그인에 성공하면 LobbyScene 으로 자동 전환됩니다. (TitleUIManager 의 버튼이 호출합니다)
    public void BeginTitleLogin(string nickname)
    {
        SetNickname(nickname);                        // 닉네임을 기기에 저장합니다.
        if (isTitleLogging)                           // 이미 로그인 시도 중이라면
        {
            return;                                   // 중복으로 시작하지 않습니다.
        }
        if (IsLoggedIn)                               // 이미 로그인되어 있다면
        {
            SceneManager.LoadScene(lobbySceneName);   // 바로 로비로 넘어갑니다.
            return;
        }
        StartCoroutine(TitleLoginRoutine());          // 로그인 과정을 시작합니다.
    }

    // ===== 공개 메서드: 로비에서 배틀로얄 매칭을 시작합니다 =====
    // 웹소켓 연결을 시작하고, 서버 방에서 매치가 시작(Phase 1)되면 Update 가 Game_BattleRoyale 씬으로 전환합니다.
    public void StartBattleRoyaleMatch()
    {
        if (!IsLoggedIn)                 // 아직 로그인이 안 되었다면
        {
            Debug.LogWarning("[매치 시작] 아직 로그인되지 않았습니다.");
            return;                      // 시작할 수 없습니다.
        }
        if (matchStarting || IsConnected || isReconnecting || isWaitingInLobby) // 이미 연결 중이거나 대기 중이라면
        {
            return;                      // 중복으로 시작하지 않습니다.
        }
        isIntentionalDisconnect = false; // 일부러 나간 상태를 해제합니다. (이제 끊기면 자동 재접속이 가능합니다)
        matchCancelRequested = false;    // 이전 취소 표시를 지웁니다.
        pendingLoadGameScene = false;    // 남아 있던 씬 전환 요청을 지웁니다.
        lobbyPlayerCount = 0;            // 대기 인원을 비웁니다.
        lastMatchError = "";             // 이전 실패 메시지를 지웁니다.
        wantConnection = true;           // 이제부터 서버에 연결되어 있어야 하는 상태입니다.
        matchStarting = true;            // 연결 시도 중이라고 표시합니다.
        StartCoroutine(StartMatchRoutine()); // 연결 과정을 시작합니다.
    }

    // ===== 공개 메서드: 매칭을 취소합니다 (연결 시도 중이든, 방에서 대기 중이든 가능) =====
    // 연결을 정상 종료하므로 서버는 즉시 퇴장 처리합니다. 로그인 정보(토큰, 플레이어 번호)는 유지됩니다.
    public void CancelMatchmaking()
    {
        if (!IsMatchmaking)                   // 매칭 중이 아니라면
        {
            return;                           // 할 일이 없습니다.
        }
        matchCancelRequested = true;          // 취소 표시를 켭니다. (연결 과정 코루틴이 보고 멈춥니다)
        isIntentionalDisconnect = true;       // 의도적인 퇴장 표시를 켭니다. (자동 재접속을 막습니다)
        wantConnection = false;               // 연결되어 있어야 하는 상태를 해제합니다.
        reconnectRequested = false;           // 대기 중인 재접속 요청도 취소합니다.
        pendingLoadGameScene = false;         // 예정된 씬 전환도 취소합니다.
        isWaitingInLobby = false;             // 로비 대기 상태를 끝냅니다.
        lobbyPlayerCount = 0;                 // 대기 인원을 비웁니다.
        WebSocket oldSocket = websocket;      // 닫을 웹소켓을 챙겨 둡니다.
        websocket = null;                     // 참조를 먼저 비웁니다. (옛 연결의 OnClose 가 영향을 못 주게 합니다)
        if (oldSocket != null)                // 닫을 연결이 있다면
        {
            CloseQuietly(oldSocket);          // 정상 종료 코드로 조용히 닫습니다.
        }
        Debug.Log("[매칭 취소] 매칭을 취소하고 연결을 닫았습니다.");
    }

    // ===== 로비에서의 연결 과정: 필요하면 로그인 -> 웹소켓 연결 =====
    private IEnumerator StartMatchRoutine()
    {
        bool ready = true; // 연결을 시도할 준비가 되었는지 나타냅니다.

        // 토큰이 없다면 (만료로 버려졌거나 처음이라면) 먼저 로그인합니다.
        if (string.IsNullOrEmpty(sessionToken))
        {
            bool loginOk = false;                               // 로그인 성공 여부입니다.
            yield return LoginOnce(result => loginOk = result); // 로그인을 시도합니다.
            ready = loginOk;                                    // 성공해야 연결을 시도할 수 있습니다.
        }

        bool connected = false; // 연결 성공 여부입니다.
        if (ready && !matchCancelRequested) // 준비되었고 취소되지 않았다면
        {
            yield return TryConnectOnce(result => connected = result); // 웹소켓 연결을 1번 시도합니다.

            // 연결에 실패했는데 이유가 "토큰 거절(401)"이라면 새 토큰을 받아 한 번 더 시도합니다.
            if (!connected && authFailed && !matchCancelRequested)
            {
                sessionToken = "";                                    // 낡은 토큰을 버립니다.
                bool reLoginOk = false;                               // 재로그인 성공 여부입니다.
                yield return LoginOnce(result => reLoginOk = result); // 즉시 재로그인합니다.
                if (reLoginOk && !matchCancelRequested)               // 성공했고 취소되지 않았다면
                {
                    yield return TryConnectOnce(result => connected = result); // 새 토큰으로 다시 연결합니다.
                }
            }
        }

        matchStarting = false; // 연결 시도가 끝났습니다.
        if (matchCancelRequested) // 그 사이 유저가 취소했다면
        {
            wantConnection = false;   // 연결되어 있어야 하는 상태를 해제합니다.
            isWaitingInLobby = false; // 대기 상태도 해제합니다.
            yield break;              // 여기서 끝냅니다. (취소 시 이미 정리했으므로 추가 작업은 없습니다)
        }
        if (!connected)        // 끝내 연결하지 못했다면
        {
            wantConnection = false; // 연결되어 있어야 하는 상태를 해제합니다.
            lastMatchError = "서버에 연결하지 못했습니다. 잠시 후 다시 시도해 주세요."; // UI 가 보여 줄 이유입니다.
            Debug.LogWarning("[매치 시작] 서버에 연결하지 못했습니다. 로비에서 다시 시도해 주세요.");
            yield break;            // 끝냅니다.
        }
        // 연결에 성공했다면 서버 방에서 매치가 시작될 때까지 로비 씬에서 대기합니다. (인원은 스냅샷에서 읽습니다)
        isWaitingInLobby = SceneManager.GetActiveScene().name != gameSceneName;
    }

    // ===== 공개 메서드: 매치 종료 후 로비로 돌아갑니다 =====
    // 자동 재접속을 막고, 웹소켓을 정상 종료한 뒤 LobbyScene 으로 전환합니다. (sessionToken 과 MyPlayerId 는 유지됩니다)
    public async void ReturnToLobby()
    {
        if (isReturningToLobby) // 이미 돌아가는 중이라면
        {
            return;             // 중복으로 실행하지 않습니다.
        }
        isReturningToLobby = true;        // 돌아가는 중이라고 표시합니다.
        isIntentionalDisconnect = true;   // 의도적인 퇴장 표시를 켭니다. (자동 재접속 루틴이 돌지 않게 합니다)
        wantConnection = false;           // 연결되어 있어야 하는 상태를 해제합니다.
        reconnectRequested = false;       // 대기 중인 재접속 요청도 취소합니다.
        isWaitingInLobby = false;         // 로비 대기 상태도 해제합니다.
        pendingLoadGameScene = false;     // 예정된 씬 전환도 취소합니다.

        WebSocket oldSocket = websocket;  // 닫을 웹소켓을 챙겨 둡니다.
        websocket = null;                 // 참조를 먼저 비웁니다. (옛 연결의 OnClose 가 아무 영향도 못 주게 합니다)

        LeaveArena();                     // 아레나 오브젝트와 보관함을 정리합니다.
        ResetPredictionState();           // 예측 상태와 HUD 값을 처음으로 되돌립니다.
        matchEnded = false;               // 매치 종료 표시도 지웁니다. (다음 매치를 위해)

        if (oldSocket != null)            // 닫을 연결이 있었다면
        {
            try { await oldSocket.Close(); } // 정상 종료 코드로 연결을 닫습니다. (서버는 유예 없이 즉시 퇴장 처리합니다)
            catch (Exception) { }            // 이미 닫혀 있는 등의 오류는 무시합니다.
        }

        if (!isQuitting)                  // 게임이 끝나는 중이 아니라면
        {
            SceneManager.LoadScene(lobbySceneName); // 로비 씬으로 전환합니다.
        }
        isReturningToLobby = false;       // 돌아가는 작업이 끝났습니다.
    }

    // ===== 타이틀 씬: 로그인 후 로비로 넘어가는 과정 =====
    private IEnumerator TitleLoginRoutine()
    {
        isTitleLogging = true;       // 로그인 시도 중이라고 표시합니다.
        loginFailedFinal = false;    // 실패 표시를 지웁니다.
        bool ok = false;             // 로그인 성공 여부입니다.
        yield return LoginWithRetry(result => ok = result); // 로그인을 (여러 번 재시도하며) 실행합니다.
        isTitleLogging = false;      // 시도가 끝났습니다.
        if (ok && !isQuitting)       // 성공했다면
        {
            SceneManager.LoadScene(lobbySceneName); // 로비 씬으로 전환합니다.
        }
        else if (!ok)                // 끝내 실패했다면
        {
            loginFailedFinal = true;           // 실패 표시를 켭니다. (TitleUIManager 가 안내 문구를 보여 줍니다)
            OnConnectionFailed?.Invoke();      // 포기 사실을 알립니다.
        }
    }

    // ===== 로비 등을 직접 열었을 때: 로그인만 하고 대기하는 과정 =====
    private IEnumerator LoginOnlyRoutine()
    {
        bool ok = false;                                   // 로그인 성공 여부입니다.
        yield return LoginWithRetry(result => ok = result); // 로그인을 (여러 번 재시도하며) 실행합니다.
        if (!ok)                                           // 끝내 실패했다면
        {
            OnConnectionFailed?.Invoke();                  // 포기 사실을 알립니다.
        }
    }

    // ===== 에디터 단독 테스트: 인게임 씬에서 바로 시작했을 때 로그인 + 웹소켓 연결을 연속 실행합니다 =====
    private IEnumerator DirectGameStartRoutine()
    {
        if (IsLoggedIn) // 이미 로그인된 상태라면 (정상적으로 씬을 넘어온 경우)
        {
            yield break; // 아무것도 하지 않습니다.
        }
        isIntentionalDisconnect = false; // 일부러 나간 상태가 아닙니다.
        wantConnection = true;           // 연결되어 있어야 하는 상태입니다.
        bool loginOk = false;                                 // 로그인 성공 여부입니다.
        yield return LoginOnce(result => loginOk = result);   // 로그인을 실행하고 결과를 받습니다.
        if (loginOk)                                          // 성공했다면
        {
            ConnectWebSocket();                               // 곧바로 실시간 연결을 시작합니다.
        }
        else                                                  // 실패했다면 (서버가 꺼져 있는 경우 등)
        {
            Debug.LogWarning("[로그인 실패] 자동 재시도를 시작합니다.");
            StartCoroutine(ReconnectRoutine());               // 재접속 루틴으로 서버가 켜질 때까지 다시 시도합니다.
        }
    }

    // ===== 로그인을 여러 번 재시도하는 도우미 (웹소켓은 연결하지 않습니다) =====
    private IEnumerator LoginWithRetry(Action<bool> onDone)
    {
        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++) // 최대 시도 횟수만큼 반복합니다.
        {
            loginAttempt = attempt;  // 지금 몇 번째 시도인지 UI 가 읽을 수 있게 기록합니다.
            if (isQuitting)          // 게임이 끝나는 중이라면
            {
                onDone(false);       // 실패로 알리고
                yield break;         // 끝냅니다.
            }
            bool ok = false;                                // 이번 시도의 성공 여부입니다.
            yield return LoginOnce(result => ok = result);  // 로그인을 1번 시도합니다.
            if (ok)                                         // 성공했다면
            {
                onDone(true);                               // 성공을 알리고
                yield break;                                // 끝냅니다.
            }
            // 실패했다면 점점 길어지는 대기 시간 후 다시 시도합니다. (1초, 2초, 4초... 상한 있음)
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay);
            Debug.Log("[로그인 재시도] " + attempt + "/" + maxReconnectAttempts + "번째 실패, " + delay + "초 후 다시 시도합니다.");
            yield return new WaitForSecondsRealtime(delay); // 정해진 시간만큼 기다립니다.
        }
        onDone(false); // 모든 시도에 실패했습니다.
    }

    // ===== [예측] 예측 상태를 처음으로 되돌리는 함수 =====
    // 접속/재접속 직후와 로비 복귀 때 호출합니다. 서버는 새 연결의 입력 번호를 0부터 다시 세기 때문에 클라이언트도 맞춰야 합니다.
    private void ResetPredictionState()
    {
        needSnapToServer = true;        // 첫 스냅샷의 위치로 내 위치를 맞춰야 합니다.
        hasSpawn = false;               // 시작 위치를 받기 전까지 입력을 보내지 않습니다.
        history.Clear();                // 보냈던 입력 기록을 모두 지웁니다.
        nextSeq = 1;                    // 입력 순서 번호를 1부터 다시 시작합니다.
        lastSentDir = Vector2.zero;     // 마지막 방향을 "정지"로 되돌립니다.
        facingDir = new Vector2(0f, 1f); // [17단계] 바라보는 방향도 기본값으로 되돌립니다.
        tickAccumulator = 0f;           // 틱 누적기를 비웁니다.
        visualOffset = Vector3.zero;    // 화면상의 어긋남을 없앱니다.
        currentMult = 1f;               // 이동 배율을 기본값으로 되돌립니다.
        myIsDead = false;               // 사망 표시를 지웁니다.
        matchEnded = false;             // 매치 종료 표시를 지웁니다.
        lastMatchEnd = null;            // 지난 매치 결과도 지웁니다.
        pendingChoices = null;          // 카드 선택 대기를 지웁니다. (서버가 재접속 때 다시 보내 줍니다)
        spectateTargetId = 0;           // [17단계] 관전 대상을 비웁니다.
        myHp = 0f; myMaxHp = 0f;        // HUD 체력 값을 비웁니다.
        myLevel = 0; myExp = 0; myNextExp = 0; // HUD 성장 값을 비웁니다.
        myCardsText = "";               // HUD 카드 글자를 비웁니다.
        Array.Clear(myCardLevels, 0, myCardLevels.Length); // 카드 레벨 10칸을 모두 0 으로 비웁니다.
        phase = 0; matchTime = 0f;      // HUD 페이즈와 시간을 비웁니다.
        ClearGemViews();                // 보석을 지웁니다. (서버가 재접속 때 현재 보석을 다시 보내 줍니다)
    }

    // ===== [고정 틱] 정확히 1틱(0.05초)만큼 입력을 읽고, 전송하고, 예측 이동하고, 기록하는 함수 =====
    private void RunFixedTick()
    {
        prevPredictedPos = predictedPos; // 화면 보간을 위해 이동 전 논리 위치를 "직전 틱 위치"로 저장합니다.

        // 키보드 입력을 읽습니다. (A/D, 좌우 화살표 / W/S, 위아래 화살표)
        Vector2 sendInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        // [17단계] 이동 스틱 입력을 더합니다. (키보드와 동시에 써도 됩니다)
        VirtualJoystick moveStick = VirtualJoystick.MoveStick; // 현재 켜져 있는 이동 스틱입니다.
        if (moveStick != null)                                  // 있다면
        {
            sendInput += moveStick.Direction;                   // 스틱이 민 방향을 더합니다. (길이 0~1)
        }
        if (sendInput.sqrMagnitude > 1f)                        // 합쳐서 길이가 1 을 넘으면
        {
            sendInput = sendInput.normalized;                   // 길이를 1 로 줄입니다. (대각선이라 빨라지지 않게)
        }

        // [안티치트 테스트] 치트 키가 켜져 있고 Left Shift 를 누르고 있다면
        if (enableCheatTestKeys && Input.GetKey(KeyCode.LeftShift))
        {
            sendInput *= speedHackMultiplier; // 입력값을 부풀려 보냅니다. (서버가 길이를 1로 줄이므로 속도는 그대로여야 정상)
        }

        // 서버와 똑같이, 입력 길이가 1을 넘으면 길이를 1로 줄입니다. (내 예측이 서버 계산과 일치하게 하는 핵심)
        Vector2 dir = sendInput;
        if (dir.sqrMagnitude > 1f)
        {
            dir = dir.normalized; // 방향은 유지하고 길이를 정확히 1로 맞춥니다.
        }

        bool hasInput = dir.sqrMagnitude > 0.0001f;                    // 지금 방향 입력이 있는지 확인합니다.
        bool serverThinksMoving = lastSentDir.sqrMagnitude > 0.0001f;  // 서버가 아직 "움직이는 중"으로 알고 있는지 확인합니다.

        if (hasInput)                    // [17단계] 움직이고 있다면
        {
            facingDir = dir.normalized;  // 바라보는 방향을 기억합니다. (오토에임이 적을 못 찾았을 때 이쪽으로 쏩니다)
        }

        // 키도 안 눌렀고, 서버도 이미 멈춘 상태라면
        if (!hasInput && !serverThinksMoving)
        {
            return; // 보낼 것이 없습니다.
        }

        // 입력을 1개 보냅니다. 눌렀다면 해당 방향, 막 뗐다면 정지 (0,0) 이 1번 갑니다.
        SendInputTick(hasInput ? sendInput : Vector2.zero, hasInput ? dir : Vector2.zero);
    }

    // ===== 이번 틱에 적용할 이동 배율을 정하는 함수 =====
    // 서버는 죽었거나 매치가 끝난 사람의 위치를 움직이지 않으므로, 이때는 0 을 돌려줍니다.
    private float CurrentStepMult()
    {
        if (myIsDead || matchEnded) // 죽었거나 매치가 끝났다면
        {
            return 0f; // 이동하지 않습니다.
        }
        return currentMult; // 서버가 알려 준 배율을 씁니다.
    }

    // ===== [입력 전송 + 예측] 입력 1개를 서버로 보내고, 내 위치를 1틱 이동시키고, 기록하는 함수 =====
    // rawInput: 서버에 실제로 보낼 입력값 / dir: 정규화된 방향(내 예측에 쓰는 값)
    private void SendInputTick(Vector2 rawInput, Vector2 dir)
    {
        if (nextSeq == 0) // 번호가 한 바퀴 돌아 0 이 되면 (서버는 0 을 무시합니다)
        {
            nextSeq = 1;  // 1 로 건너뜁니다.
        }
        uint seq = nextSeq++; // 이번 입력의 순서 번호를 정하고 다음 번호를 올립니다.

        float mult = CurrentStepMult();                         // 이번 틱의 이동 배율입니다.
        predictedPos = StepPosition(predictedPos, dir, mult);   // [예측] 서버 응답을 기다리지 않고 "정확히 1틱 분량"만 이동합니다.

        // 입력 기록 1개를 만듭니다. (이동 직후 위치와 쓴 배율을 함께 저장합니다)
        InputRecord rec = new InputRecord { seq = seq, dir = dir, mult = mult, endPos = predictedPos };
        history.Add(rec);                  // 기록 큐의 맨 뒤에 추가합니다.
        if (history.Count > maxHistory)    // 너무 많이 쌓였다면
        {
            history.RemoveAt(0);           // 가장 오래된 기록을 버립니다.
        }
        lastSentDir = dir; // 마지막으로 보낸 방향을 기억합니다. (정지 입력이면 0)

        // 이동 입력을 ClientMessage 포장지에 담습니다. (좌표는 보내지 않습니다)
        ClientMessage msg = new ClientMessage
        {
            Input = new PlayerInput { InputX = rawInput.x, InputZ = rawInput.y, SequenceId = seq }
        };
        SendBytes(msg.ToByteArray()); // 직렬화해서 웹소켓으로 보냅니다.
    }

    // ===== [예측] 위치를 입력 방향으로 "정확히 1틱" 이동시킨 결과를 계산하는 함수 =====
    // 서버 공식: 새 위치 = 현재 위치 + 입력 방향 × (속도 × 0.05 = 0.25) × 이동 배율. 맵 경계 밖으로는 나가지 못합니다.
    private Vector3 StepPosition(Vector3 pos, Vector2 dir, float mult)
    {
        float step = moveSpeed * fixedTickInterval * mult;                 // 한 틱에 움직이는 거리입니다. (0.25칸 × 배율)
        pos.x = Mathf.Clamp(pos.x + dir.x * step, -mapLimit, mapLimit);    // 좌우를 이동하고 맵 경계 안으로 가둡니다.
        pos.z = Mathf.Clamp(pos.z + dir.y * step, -mapLimit, mapLimit);    // 앞뒤를 이동하고 맵 경계 안으로 가둡니다. (높이 y 는 그대로)
        return pos;                                                         // 계산된 위치를 돌려줍니다.
    }

    // ===== [17단계] 공격 입력(공격 스틱 / 마우스 좌클릭 / 스페이스바)을 처리하는 함수 =====
    // 우선순위: 스틱 드래그(수동 조준) > 마우스 클릭(수동 조준) > 스페이스·스틱 누름·스틱 탭(오토에임)
    private void HandleAttackInput()
    {
        VirtualJoystick aimStick = VirtualJoystick.AimStick; // 현재 켜져 있는 공격 스틱입니다. (없을 수 있습니다)

        // 죽었거나 매치가 끝났다면 공격하지 않습니다.
        if (myIsDead || matchEnded)
        {
            if (aimStick != null) aimStick.ClearTap(); // 쌓여 있던 탭 표시도 지웁니다. (부활 직후 엉뚱하게 발사되지 않게)
            return;
        }

        // 모바일에서는 터치가 마우스 클릭으로도 흉내 내지므로, 터치 중에는 마우스 공격을 무시합니다.
        bool mouseHeld = Input.GetMouseButton(0) && Input.touchCount == 0;
        // 마우스가 UI(버튼, 팝업 등) 위에 있다면 클릭은 UI 조작이므로 공격으로 보내지 않습니다.
        if (mouseHeld && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            mouseHeld = false;                             // 이번 클릭은 공격이 아닙니다.
        }
        bool spaceHeld = Input.GetKey(KeyCode.Space);      // 스페이스바를 누르고 있는지 확인합니다.
        bool stickManual = aimStick != null && aimStick.IsPressed && aimStick.IsDragging;  // 공격 스틱을 드래그 중인지 확인합니다.
        bool stickAuto = aimStick != null && aimStick.IsPressed && !aimStick.IsDragging;   // 공격 스틱을 드래그 없이 누르고 있는지 확인합니다.
        bool stickTap = aimStick != null && aimStick.HasPendingTap;                        // 짧게 탭하고 뗀 것이 남아 있는지 확인합니다.

        if (!mouseHeld && !spaceHeld && !stickManual && !stickAuto && !stickTap) // 아무 공격 입력도 없다면
        {
            return;                                        // 할 일이 없습니다.
        }
        if (Time.time < nextAttackSendTime)                // 아직 보낼 시간이 아니라면
        {
            return;                                        // 기다립니다. (탭 표시는 남겨 둡니다)
        }

        Vector2 aim;       // 보낼 조준 방향입니다.
        bool autoAim;      // 오토에임으로 보낼지 나타냅니다.
        if (stickManual)                                   // 스틱을 드래그 중이라면
        {
            aim = aimStick.AimDirection;                   // 스틱이 가리키는 방향입니다.
            autoAim = false;                               // 수동 조준입니다.
        }
        else if (mouseHeld)                                // 마우스 클릭 중이라면
        {
            aim = GetAimDirection();                       // 마우스 커서가 가리키는 바닥 방향입니다.
            autoAim = false;                               // 수동 조준입니다.
        }
        else                                               // 스페이스 / 스틱 누름 / 스틱 탭이라면
        {
            aim = spaceHeld ? GetAimDirection() : Vector2.zero; // 스페이스일 때만 마우스 방향을 참고용으로 보냅니다.
            autoAim = true;                                // 서버가 가까운 적 방향으로 보정합니다.
        }
        if (aim.sqrMagnitude < 0.0001f)                    // 방향을 알 수 없다면
        {
            if (!autoAim) return;                          // 수동 조준인데 방향이 없으면 보내지 않습니다.
            aim = facingDir;                               // 오토에임이면 마지막으로 바라본 방향을 참고용으로 보냅니다. (적이 없을 때 그쪽으로 쏩니다)
        }
        else
        {
            facingDir = aim.normalized;                    // 조준한 방향을 바라보는 방향으로 기억합니다.
        }
        nextAttackSendTime = Time.time + attackSendInterval; // 다음 전송 가능 시각을 정합니다.
        if (aimStick != null) aimStick.ClearTap();         // 처리한 탭 표시를 지웁니다.

        // 공격 입력을 ClientMessage 포장지에 담습니다.
        ClientMessage msg = new ClientMessage
        {
            Attack = new PlayerAttack { DirX = aim.x, DirZ = aim.y, IsAutoAim = autoAim }
        };
        SendBytes(msg.ToByteArray()); // 직렬화해서 보냅니다.
    }

    // ===== 마우스 커서가 가리키는 바닥 지점으로 향하는 방향(x, z)을 구하는 함수 =====
    private Vector2 GetAimDirection()
    {
        Camera cam = Camera.main; // 메인 카메라가 필요합니다.
        if (cam == null)          // 없다면
        {
            return Vector2.zero;  // 방향을 알 수 없습니다.
        }
        Ray ray = cam.ScreenPointToRay(Input.mousePosition);               // 마우스 위치에서 화면 안쪽으로 쏘는 광선입니다.
        Plane ground = new Plane(Vector3.up, new Vector3(0f, predictedPos.y, 0f)); // 내 캐릭터 높이의 수평 바닥면입니다.
        float enter;                                                       // 광선이 바닥에 닿기까지의 거리입니다.
        if (!ground.Raycast(ray, out enter))                               // 바닥에 닿지 않는다면 (하늘을 보는 경우)
        {
            return Vector2.zero;                                           // 방향을 알 수 없습니다.
        }
        Vector3 hit = ray.GetPoint(enter);                                 // 바닥에 닿은 지점입니다.
        Vector2 d = new Vector2(hit.x - predictedPos.x, hit.z - predictedPos.z); // 내 위치에서 그 지점까지의 방향입니다.
        if (d.sqrMagnitude < 0.0001f)                                      // 거의 같은 위치라면
        {
            return Vector2.zero;                                           // 방향이 없습니다.
        }
        return d.normalized;                                               // 길이 1 로 정리해서 돌려줍니다.
    }

    // ===== 레벨업 카드 선택 키(1, 2, 3)를 처리하는 함수 (옛 방식. 기본은 꺼져 있고 HUD 가 대신 처리합니다) =====
    private void HandleCardKeys()
    {
        if (pendingChoices == null) // 고를 카드가 없다면
        {
            return;                 // 할 일이 없습니다.
        }
        int index = -1;                                              // 선택한 번호입니다.
        if (Input.GetKeyDown(KeyCode.Alpha1)) index = 0;             // 1번 키는 0번 카드입니다.
        else if (Input.GetKeyDown(KeyCode.Alpha2)) index = 1;        // 2번 키는 1번 카드입니다.
        else if (Input.GetKeyDown(KeyCode.Alpha3)) index = 2;        // 3번 키는 2번 카드입니다.
        if (index >= 0 && index < pendingChoices.Count)              // 유효한 선택이라면
        {
            SendSelectCard(index);                                   // 서버로 보냅니다.
        }
    }

    // ===== 카드 선택을 서버로 보내는 공개 함수입니다. (HUD 의 카드 버튼과 단축키가 호출합니다) =====
    public void SendSelectCard(int index)
    {
        if (pendingChoices == null || index < 0 || index >= pendingChoices.Count) // 고를 수 없는 상태나 범위 밖이면
        {
            return;                                                  // 보내지 않습니다.
        }
        ClientMessage msg = new ClientMessage { SelectCard = new SelectCard { CardIndex = index } }; // 카드 순번을 포장합니다.
        SendBytes(msg.ToByteArray());                                                                // 서버로 보냅니다.
        Debug.Log("[카드 선택] " + index + "번 카드를 선택했습니다.");                                   // 기록을 남깁니다.
        pendingChoices = null;                                                                       // 선택 대기를 지웁니다. (다음 레벨업 선택지는 서버가 다시 보냅니다)
    }

    // ===== [예측] 내 캐릭터의 화면 위치를 갱신하는 함수 =====
    private void SyncMyTransform(float dt)
    {
        if (!hasSpawn) // 서버가 정해 준 시작 위치를 아직 받지 못했다면
        {
            return;    // 건드리지 않습니다.
        }
        visualOffset *= Mathf.Exp(-offsetDecay * dt);            // 화면상의 어긋남을 0 으로 줄입니다.
        if (visualOffset.sqrMagnitude < 0.000001f)               // 눈에 안 보일 만큼 작아졌다면
        {
            visualOffset = Vector3.zero;                         // 완전히 0 으로 만듭니다.
        }
        float alpha = Mathf.Clamp01(tickAccumulator / fixedTickInterval);       // 현재 틱이 얼마나 진행됐는지(0~1)입니다.
        Vector3 smoothPos = Vector3.Lerp(prevPredictedPos, predictedPos, alpha); // 직전 틱과 현재 틱 사이를 이어 줍니다.
        if (myCharacter != null)                                 // 내 캐릭터가 있다면
        {
            myCharacter.position = smoothPos + visualOffset;     // 화면 위치 = 보간된 논리 위치 + 줄어드는 어긋남입니다.
        }
    }

    // ===== 상대 캐릭터, 몬스터, 투사체를 목표 위치로 부드럽게 움직이는 함수 =====
    private void SmoothMoveOthers(float dt)
    {
        float tPlayer = 1f - Mathf.Exp(-otherPlayerLerpSpeed * dt); // 상대 캐릭터용 보간 비율입니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers) // 모든 상대 캐릭터를 살펴봅니다.
        {
            if (pair.Value == null) continue;                        // 이미 파괴되었다면 건너뜁니다.
            Vector3 target;                                          // 목표 위치입니다.
            if (targetPositions.TryGetValue(pair.Key, out target))   // 목표가 있다면
            {
                pair.Value.transform.position = Vector3.Lerp(pair.Value.transform.position, target, tPlayer); // 조금 이동합니다.
            }
        }
        float tMob = 1f - Mathf.Exp(-mobLerpSpeed * dt);             // 몬스터용 보간 비율입니다.
        foreach (KeyValuePair<long, MobView> pair in mobViews)       // 모든 몬스터를 살펴봅니다.
        {
            MobView v = pair.Value;                                  // 몬스터 화면 정보입니다.
            if (v.go == null || !v.go.activeSelf) continue;          // 없거나 숨겨져 있다면 건너뜁니다.
            v.go.transform.position = Vector3.Lerp(v.go.transform.position, v.target, tMob); // 목표로 이동합니다.
        }
        float tProj = 1f - Mathf.Exp(-projectileLerpSpeed * dt);     // 투사체용 보간 비율입니다.
        foreach (KeyValuePair<long, ProjView> pair in projViews)     // 모든 투사체를 살펴봅니다.
        {
            ProjView v = pair.Value;                                 // 투사체 화면 정보입니다.
            if (v.go == null) continue;                              // 없다면 건너뜁니다.
            v.go.transform.position = Vector3.Lerp(v.go.transform.position, v.target, tProj); // 목표로 이동합니다.
        }
    }

    // ===== 자폭 경고/광폭화 중인 몬스터를 붉게 깜빡이게 하는 함수 =====
    private void UpdateMobBlink()
    {
        float blink = Mathf.PingPong(Time.time * 6f, 1f); // 0~1 을 왕복하는 값입니다. (초당 3번쯤 깜빡임)
        foreach (KeyValuePair<long, MobView> pair in mobViews) // 모든 몬스터를 살펴봅니다.
        {
            MobView v = pair.Value;                         // 몬스터 화면 정보입니다.
            if (v.rend == null) continue;                   // 그리기 도구가 없다면 건너뜁니다.
            // 경고 중이면 평상시 색과 빨간색 사이를 오가고, 아니면 평상시 색입니다.
            v.rend.material.color = v.fusing ? Color.Lerp(v.baseColor, Color.red, blink) : v.baseColor;
        }
    }

    // ===== C09 수호 구체를 플레이어 둘레로 공전시키는 함수 =====
    // 서버 공식: 각도 = server_tick × 0.15 + 2π × i / n, 위치 = 플레이어 위치 + 2.0 × (cos, sin) (x, z 평면)
    private void UpdateOrbs()
    {
        // 스냅샷 사이의 시간을 틱으로 환산해 부드럽게 만듭니다. (너무 오래되면 2틱까지만 인정합니다)
        float sinceSnap = Mathf.Min(Time.time - lastSnapshotTime, fixedTickInterval * 2f);
        float tickF = lastServerTick + sinceSnap / fixedTickInterval; // 소수점이 있는 현재 틱입니다.

        List<long> removeIds = new List<long>(); // 구체를 지울 플레이어 목록입니다.
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews) // 이미 구체가 있는 플레이어를 살펴봅니다.
        {
            int lv;                                                      // 그 플레이어의 C09 레벨입니다.
            if (!orbLevels.TryGetValue(pair.Key, out lv) || lv <= 0)     // 레벨이 없거나 0 이라면
            {
                removeIds.Add(pair.Key);                                 // 구체를 지울 목록에 넣습니다.
            }
        }
        foreach (long id in removeIds)                                   // 지울 구체들을 처리합니다.
        {
            foreach (GameObject orb in orbViews[id]) { if (orb != null) Destroy(orb); } // 오브젝트를 삭제하고
            orbViews.Remove(id);                                         // 보관함에서도 뺍니다.
        }

        foreach (KeyValuePair<long, int> pair in orbLevels)              // 모든 플레이어의 C09 레벨을 살펴봅니다.
        {
            if (pair.Value <= 0) continue;                               // 카드가 없으면 건너뜁니다.
            Vector3 center;                                              // 구체가 도는 중심(플레이어 위치)입니다.
            bool visible = true;                                         // 구체를 보여 줄지 나타냅니다.
            if (pair.Key == MyPlayerId)                                  // 나라면
            {
                center = myCharacter != null ? myCharacter.position : predictedPos; // 내 화면 위치를 씁니다.
                visible = !myIsDead;                                     // 죽었으면 숨깁니다.
            }
            else                                                         // 상대라면
            {
                GameObject go;                                           // 상대 캐릭터 오브젝트입니다.
                if (!otherPlayers.TryGetValue(pair.Key, out go) || go == null) continue; // 없으면 건너뜁니다.
                center = go.transform.position;                          // 상대의 화면 위치를 씁니다.
                visible = go.activeSelf;                                 // 상대가 숨겨져(사망) 있으면 같이 숨깁니다.
            }

            int n = pair.Value + 1;                                      // 구체 개수입니다. (레벨 1 = 2개, 2 = 3개, 3 = 4개)
            List<GameObject> list;                                       // 이 플레이어의 구체 목록입니다.
            if (!orbViews.TryGetValue(pair.Key, out list))               // 아직 없다면
            {
                list = new List<GameObject>();                           // 새로 만듭니다.
                orbViews[pair.Key] = list;                               // 보관함에 등록합니다.
            }
            while (list.Count < n)                                       // 모자라면 만듭니다.
            {
                list.Add(CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(0.3f, 1f, 1f, 1f), Vector3.one * 0.8f)); // 청록색 구입니다. (지름 0.8 = 반경 0.4)
            }
            while (list.Count > n)                                       // 남으면 지웁니다.
            {
                GameObject extra = list[list.Count - 1];                 // 마지막 구체입니다.
                if (extra != null) Destroy(extra);                       // 삭제합니다.
                list.RemoveAt(list.Count - 1);                           // 목록에서도 뺍니다.
            }
            for (int i = 0; i < n; i++)                                  // 구체마다
            {
                if (list[i] == null) continue;                           // 없다면 건너뜁니다.
                list[i].SetActive(visible);                              // 보일지 정합니다.
                float a = tickF * orbStep + 2f * Mathf.PI * i / n;       // 서버와 같은 각도 공식입니다.
                list[i].transform.position = new Vector3(center.x + orbOrbit * Mathf.Cos(a), center.y, center.z + orbOrbit * Mathf.Sin(a)); // 플레이어 둘레의 위치입니다.
            }
        }
    }

    // ===== 안전 구역 사각 선을 부드럽게 줄이는 함수 =====
    private void UpdateSafeBoundLine(float dt)
    {
        displayedSafeBound = Mathf.Lerp(displayedSafeBound, targetSafeBound, 1f - Mathf.Exp(-10f * dt)); // 목표 값 쪽으로 부드럽게 따라갑니다.
        SetSquareLine(safeBoundLine, displayedSafeBound); // 선의 네 꼭짓점을 새 크기로 맞춥니다.
    }

    // ===== 사각 선(LineRenderer)을 만드는 도우미 =====
    private LineRenderer CreateSquareLine(string objName, Color color, float width)
    {
        GameObject go = new GameObject(objName);       // 빈 오브젝트를 만듭니다.
        LineRenderer lr = go.AddComponent<LineRenderer>(); // 선 그리기 도구를 붙입니다.
        lr.loop = true;                                // 끝점과 시작점을 이어 사각형을 만듭니다.
        lr.positionCount = 4;                          // 꼭짓점은 4개입니다.
        lr.useWorldSpace = true;                       // 월드 좌표를 씁니다.
        lr.widthMultiplier = width;                    // 선 굵기입니다.
        lr.material = MakeMaterial(color);             // 선 색입니다.
        lr.startColor = color;                         // 시작 색입니다.
        lr.endColor = color;                           // 끝 색입니다.
        return lr;                                     // 만든 선을 돌려줍니다.
    }

    // ===== 사각 선의 네 꼭짓점을 중심 (0,0) 기준 ±half 크기로 놓는 도우미 =====
    private void SetSquareLine(LineRenderer lr, float half)
    {
        if (lr == null) return;                              // 선이 없다면 끝냅니다.
        float y = 0.05f;                                     // 바닥에 묻히지 않게 살짝 띄웁니다.
        lr.SetPosition(0, new Vector3(-half, y, -half));     // 왼쪽 아래입니다.
        lr.SetPosition(1, new Vector3(-half, y, half));      // 왼쪽 위입니다.
        lr.SetPosition(2, new Vector3(half, y, half));       // 오른쪽 위입니다.
        lr.SetPosition(3, new Vector3(half, y, -half));      // 오른쪽 아래입니다.
    }

    // ===== 투명도가 되는 단색 머티리얼을 만드는 도우미 =====
    private Material MakeMaterial(Color color)
    {
        Shader sh = Shader.Find("Sprites/Default");          // 어떤 렌더 파이프라인에서도 투명도가 되는 단순 셰이더입니다.
        Material mat = sh != null ? new Material(sh) : new Material(Shader.Find("Standard")); // 없으면 표준 셰이더로 대체합니다.
        mat.color = color;                                   // 색을 정합니다.
        return mat;                                          // 만든 머티리얼을 돌려줍니다.
    }

    // ===== 기본 도형(큐브, 구 등)을 만들어 색과 크기를 정하는 도우미 =====
    private GameObject CreatePrimitiveVisual(PrimitiveType type, Color color, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(type);    // 기본 도형을 만듭니다.
        Collider col = go.GetComponent<Collider>();          // 충돌 도구를 찾아
        if (col != null) Destroy(col);                       // 없앱니다. (판정은 서버가 하며, 충돌이 끼어들지 않게 합니다)
        go.transform.localScale = scale;                     // 크기를 정합니다.
        Renderer rend = go.GetComponent<Renderer>();         // 그리기 도구를 찾아
        if (rend != null) rend.material = MakeMaterial(color); // 색을 입힙니다.
        return go;                                           // 만든 오브젝트를 돌려줍니다.
    }

    // ===== 로그인 1회 시도 (HTTP) =====
    private IEnumerator LoginOnce(Action<bool> onDone)
    {
        // 기기 ID가 아직 정해지지 않았다면 (처음 한 번만 만듭니다)
        if (string.IsNullOrEmpty(deviceId))
        {
            deviceId = SystemInfo.deviceUniqueIdentifier; // 이 기기의 고유 ID를 가져옵니다.
#if UNITY_EDITOR
            // [멀티 테스트용] 에디터에서만 기기 ID 뒤에 무작위 4자리 숫자를 붙입니다.
            deviceId = deviceId + "_" + UnityEngine.Random.Range(1000, 10000);
            Debug.Log("[에디터 테스트] 가상 기기 ID = " + deviceId);
#endif
        }

        LoginRequest loginReq = new LoginRequest { DeviceId = deviceId }; // 로그인 요청 양식에 기기 ID를 채웁니다.
        byte[] bodyBytes = loginReq.ToByteArray();                        // 전송 가능한 바이너리로 포장합니다.

        Debug.Log($"[유니티 전송] URL='{httpBaseUrl}/login', 바이트={bodyBytes.Length}, ID='{loginReq.DeviceId}'");

        // 서버의 /login 주소로 보낼 HTTP(S) 요청을 만듭니다. (POST 방식)
        using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/login", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyBytes);          // 보낼 데이터를 실어 줍니다.
            request.downloadHandler = new DownloadHandlerBuffer();            // 응답을 받아 둘 그릇을 준비합니다.
            request.SetRequestHeader("Content-Type", "application/x-protobuf"); // 프로토콜 버퍼 데이터라고 표시합니다.
            request.timeout = 5;                                              // 5초 안에 답하지 않으면 실패로 처리합니다.

#if UNITY_EDITOR
            // [보안/개발 전용] 에디터에서 자체 서명 인증서 허용이 켜져 있다면
            if (allowSelfSignedInEditor)
            {
                request.certificateHandler = new DevAcceptAllCertificates(); // 로컬 Caddy 의 자체 서명 인증서를 통과시킵니다.
                request.disposeCertificateHandlerOnDispose = true;           // 요청이 끝나면 도우미도 정리합니다.
            }
#endif
            yield return request.SendWebRequest(); // 요청을 보내고 응답이 올 때까지 기다립니다.

            // [보안] 서버가 401(인증 실패)을 돌려줬다면
            if (request.responseCode == 401)
            {
                sessionToken = "";       // 낡은 토큰을 버립니다.
                authFailed = true;       // 인증 실패 표시를 켭니다.
                Debug.LogWarning("[보안] 로그인 요청이 401(인증 실패)로 거절되었습니다.");
                onDone(false);           // 실패를 알립니다.
                yield break;             // 끝냅니다.
            }
            // 통신 자체가 실패했다면 (서버 꺼짐, 주소 오류, 인터넷 끊김, 인증서 문제, 429 제한 등)
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("[로그인 실패] 서버 통신 오류: " + request.error);
                onDone(false);           // 실패를 알립니다.
                yield break;             // 끝냅니다.
            }

            byte[] responseBytes = request.downloadHandler.data; // 서버가 돌려준 데이터를 꺼냅니다.
            LoginResponse loginRes;                              // 응답 양식을 담을 변수입니다.
            try
            {
                loginRes = LoginResponse.Parser.ParseFrom(responseBytes); // 바이너리를 응답 양식으로 개봉합니다.
            }
            catch (Exception e)                                           // 양식에 맞지 않는 데이터라면
            {
                Debug.LogError("[로그인 실패] 응답 해석 오류: " + e.Message);
                onDone(false);
                yield break;
            }
            // 서버가 "실패"라고 답했거나 토큰을 비워서 보냈다면
            if (!loginRes.Success || string.IsNullOrEmpty(loginRes.SessionToken))
            {
                Debug.LogError("[로그인 거절] " + loginRes.Message);
                onDone(false);
                yield break;
            }

            MyPlayerId = loginRes.PlayerId;           // 서버가 준 플레이어 번호를 저장합니다.
            sessionToken = loginRes.SessionToken;     // 서버가 준 새 토큰을 기억합니다. (낡은 토큰은 덮어써집니다)
            authFailed = false;                       // 인증 실패 표시를 끕니다.
            IsLoggedIn = true;                        // 로그인 완료 표시를 켭니다.
            Debug.Log("[로그인 성공] 내 플레이어 번호 = " + MyPlayerId + " / 새 토큰 수령 완료");
        }
        onDone(true); // 성공을 알립니다.
    }

    // ===== 실시간 연결 1회 시도 (WebSocket) =====
    private async void ConnectWebSocket()
    {
        WebSocket oldSocket = websocket; // 이전 연결이 남아 있다면 챙겨 둡니다.
        websocket = null;                // 이전 연결 참조를 비웁니다. (옛 연결의 OnClose 가 재접속을 일으키지 않게 함)
        if (oldSocket != null)
        {
            CloseQuietly(oldSocket);     // 조용히 닫아서 정리합니다.
        }
        socketClosedFlag = false;        // 이번 시도의 "닫힘" 표시를 초기화합니다.
        authFailed = false;              // 이번 시도의 "인증 실패" 표시도 초기화합니다.

        WebSocket socket; // 이번에 만들 웹소켓 통로입니다.
#if UNITY_WEBGL && !UNITY_EDITOR
        // [WebGL 빌드 전용] 브라우저는 웹소켓에 헤더를 붙일 수 없어서 ?token= 방식으로 보냅니다. (서버에서 ALLOW_QUERY_TOKEN=true 필요)
        string urlWithToken = wsUrl + "?token=" + UnityWebRequest.EscapeURL(sessionToken);
        socket = new WebSocket(urlWithToken);
#else
        // [보안] 토큰을 주소가 아니라 HTTP 헤더(Authorization: Bearer 토큰)에 숨겨서 보냅니다.
        Dictionary<string, string> headers = new Dictionary<string, string>();
        headers["Authorization"] = "Bearer " + sessionToken;
        socket = new WebSocket(wsUrl, headers); // 한 번 닫힌 통로는 재사용할 수 없어서 매번 새로 만듭니다.
#endif
        websocket = socket; // 새 통로를 현재 사용 중인 통로로 등록합니다.

        // 연결이 성공적으로 열렸을 때 실행할 내용입니다.
        socket.OnOpen += () =>
        {
            if (socket != websocket) // 그 사이 취소되거나 교체된 "옛 통로"가 뒤늦게 열렸다면
            {
                CloseQuietly(socket); // 서버 방에 남지 않도록 바로 닫고
                return;               // 아무 처리도 하지 않습니다.
            }
            Debug.Log("[WebSocket] 서버 인증 통과 및 실시간 연결 성공!");
            connectionJustOpened = true;  // 예측 상태 초기화를 요청합니다. (실제 처리는 Update 에서 합니다)
            OnConnected?.Invoke();        // 연결 성공을 알립니다. (씬 전환은 매치가 시작되면 스냅샷 처리에서 요청합니다)
        };

        // 오류가 났을 때 실행할 내용입니다. (토큰이 거절된 경우도 여기로 옵니다)
        socket.OnError += (errorMsg) =>
        {
            Debug.LogWarning("[WebSocket] 오류: " + errorMsg);
            // 오류 문구에 401 또는 Unauthorized 가 들어 있다면 (서버가 인증 실패로 거절한 경우)
            if (errorMsg != null && (errorMsg.Contains("401") || errorMsg.IndexOf("Unauthorized", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (socket == websocket) // 이번 통로가 현재 통로라면
                {
                    authFailed = true;   // 재접속 루틴이 보고 즉시 재로그인하게 합니다.
                    Debug.LogWarning("[보안] 서버가 토큰을 거절했습니다(401). 새 토큰을 받아 다시 연결합니다.");
                }
            }
        };

        // 연결이 닫혔을 때 실행할 내용입니다. (지하철 터널 등으로 끊긴 경우도 여기로 옵니다)
        socket.OnClose += (closeCode) =>
        {
            if (socket != websocket) // 이미 새 통로로 교체되었거나 일부러 닫은 "옛 통로"의 종료 알림이라면
            {
                return;              // 무시합니다.
            }
            socketClosedFlag = true; // 이번 통로가 닫혔다고 표시합니다.
            Debug.Log("[WebSocket] 연결 종료 (코드: " + closeCode + ")");
            if (ShouldAutoReconnect()) // 자동 재접속을 해도 되는 상태라면 (일부러 나간 경우, 매치 종료 후 등은 제외)
            {
                reconnectRequested = true; // 재접속이 필요하다고 표시합니다. (시작은 Update 에서)
            }
        };

        // 서버에서 메시지가 도착했을 때 실행할 내용입니다.
        socket.OnMessage += (bytes) =>
        {
            HandleServerMessage(bytes); // 도착한 데이터를 처리하는 함수로 넘깁니다.
        };

        // 연결을 시도합니다. 연결이 유지되는 동안은 여기서 기다리고, 끝나면 아래로 내려갑니다.
        try
        {
            await socket.Connect();
        }
        catch (Exception e) // 연결 시도 중 예외가 터졌다면
        {
            Debug.LogWarning("[WebSocket] 연결 시도 실패: " + e.Message);
            if (socket == websocket)
            {
                socketClosedFlag = true; // 실패했다고 표시합니다.
                if (ShouldAutoReconnect())
                {
                    reconnectRequested = true; // 재접속이 필요하다고 표시합니다.
                }
            }
        }
    }

    // ===== 옛 웹소켓을 조용히 닫는 도우미 =====
    private async void CloseQuietly(WebSocket socket)
    {
        try { await socket.Close(); } // 연결을 닫습니다.
        catch (Exception) { }         // 이미 닫혀 있는 등의 오류는 무시합니다.
    }

    // ===== 웹소켓 연결을 1번 시도하고, 열릴 때까지(또는 실패/시간초과/취소까지) 기다리는 도우미 =====
    private IEnumerator TryConnectOnce(Action<bool> onDone)
    {
        ConnectWebSocket();      // 현재 저장된 토큰으로 연결을 시도합니다.
        float waited = 0f;       // 기다린 시간입니다.
        // 연결이 열리거나, 닫혀 버리거나, 제한 시간이 지나거나, 유저가 취소할 때까지 매 프레임 확인합니다.
        while (waited < connectTimeout && !IsConnected && !socketClosedFlag && !matchCancelRequested)
        {
            waited += Time.unscaledDeltaTime; // 지난 프레임만큼 시간을 더합니다.
            yield return null;                // 다음 프레임까지 쉽니다.
        }
        onDone(IsConnected); // 연결이 열렸는지 알립니다.
    }

    // ===== 자동 재접속 루틴 (끊김 대응의 핵심) =====
    // 서버가 토큰을 거절(401)하면 낡은 토큰을 버리고 즉시 재로그인해서 새 토큰으로 다시 연결합니다.
    private IEnumerator ReconnectRoutine()
    {
        isReconnecting = true;       // 재접속 진행 표시를 켭니다. (중복 시작 방지)
        OnReconnecting?.Invoke();    // 재접속 시작을 알립니다.
        Debug.Log("[재접속] 연결이 끊겨 자동 재접속을 시작합니다.");

        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++) // 최대 시도 횟수만큼 반복합니다.
        {
            // 대기 시간을 계산합니다. 1배, 2배, 4배, 8배... 로 늘어나되 상한을 넘지 않습니다.
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay);
            Debug.Log("[재접속] " + attempt + "/" + maxReconnectAttempts + "번째 시도 (" + delay + "초 후)");
            yield return new WaitForSecondsRealtime(delay); // 정해진 시간만큼 기다립니다.

            // 기다리는 사이 게임이 종료되었거나, 유저가 일부러 로비로 나갔다면
            if (isQuitting || isIntentionalDisconnect || !wantConnection)
            {
                isReconnecting = false; // 표시를 끄고
                yield break;            // 끝냅니다.
            }

            // 새로 로그인이 필요한지 판단합니다. (로그인 기록 없음 / 토큰 없음 / 직전에 401 / 정해진 횟수마다)
            bool needLogin = !IsLoggedIn || string.IsNullOrEmpty(sessionToken) || authFailed
                             || (attempt > 1 && attempt % reLoginEvery == 0);
            if (needLogin)
            {
                sessionToken = "";                                  // 낡은 토큰을 먼저 버립니다.
                bool loginOk = false;                               // 로그인 성공 여부입니다.
                yield return LoginOnce(result => loginOk = result); // 로그인을 시도합니다.
                if (!loginOk)                                       // 실패했다면 (아직 서버/인터넷이 복구되지 않음)
                {
                    continue;                                       // 다음 시도로 넘어갑니다.
                }
            }

            bool connected = false;                                       // 연결 성공 여부입니다.
            yield return TryConnectOnce(result => connected = result);    // 연결을 1번 시도합니다.

            // 연결에 실패했는데 이유가 "서버가 토큰을 거절(401)"이었다면
            if (!connected && authFailed)
            {
                sessionToken = "";                                        // 낡은 토큰을 버립니다.
                Debug.LogWarning("[재접속] 토큰이 거절되어 즉시 재로그인 후 다시 연결합니다.");
                bool reLoginOk = false;                                   // 재로그인 성공 여부입니다.
                yield return LoginOnce(result => reLoginOk = result);     // 즉시 재로그인합니다.
                if (reLoginOk)                                            // 성공했다면
                {
                    yield return TryConnectOnce(result => connected = result); // 새 토큰으로 한 번 더 연결합니다.
                }
            }

            if (connected)             // 연결에 성공했다면
            {
                Debug.Log("[재접속] 성공! 다시 실시간 연결되었습니다.");
                isReconnecting = false; // 재접속 진행 표시를 끕니다.
                yield break;            // 끝냅니다.
            }
            Debug.LogWarning("[재접속] " + attempt + "번째 시도 실패");
        }

        isReconnecting = false; // 모든 시도에 실패했다면 포기합니다.
        // 로비에서 대기 중이었다면 대기 상태를 풀고 이유를 남깁니다. (UI 가 오버레이를 닫고 안내합니다)
        if (isWaitingInLobby)
        {
            isWaitingInLobby = false;   // 대기 상태를 풉니다.
            wantConnection = false;     // 연결되어 있어야 하는 상태를 해제합니다.
            lastMatchError = "서버와의 연결이 끊어졌습니다. 다시 시도해 주세요."; // 안내 문구입니다.
        }
        Debug.LogError("[재접속] 모든 시도에 실패했습니다. 네트워크 상태를 확인해 주세요.");
        OnConnectionFailed?.Invoke(); // 포기 사실을 알립니다. ("연결 실패 팝업"에 쓰세요)
    }

    // ===== 포기한 뒤 유저가 "다시 시도" 버튼을 눌렀을 때 호출하는 함수 =====
    public void RetryNow()
    {
        if (isReconnecting || IsConnected) // 이미 재접속 중이거나 연결되어 있다면
        {
            return;                        // 할 일이 없습니다.
        }
        isIntentionalDisconnect = false;    // 일부러 나간 상태를 해제합니다.
        wantConnection = true;              // 연결되어 있어야 하는 상태로 되돌립니다.
        StartCoroutine(ReconnectRoutine()); // 재접속 루틴을 새로 시작합니다.
    }

    // ===== 모바일 앱이 백그라운드로 갔다가 돌아왔을 때 실행됩니다 =====
    private void OnApplicationPause(bool paused)
    {
        // 앱으로 돌아왔고, 로그인한 적이 있으며, 연결이 끊겨 있고, 자동 재접속을 해도 되는 상태라면
        if (!paused && IsLoggedIn && !IsConnected && ShouldAutoReconnect())
        {
            reconnectRequested = true; // 재접속이 필요하다고 표시합니다. (로비에서는 wantConnection 이 false 라 아무 일도 일어나지 않습니다)
        }
    }

    // ===== 서버에서 받은 패킷 처리 (ServerMessage 포장지를 열어서 종류별로 나눕니다) =====
    private void HandleServerMessage(byte[] bytes)
    {
        if (!Application.isPlaying) return; // 플레이 모드가 종료된 뒤 뒤늦게 도착한 패킷은 무시합니다.

        // 아레나가 아직 준비되지 않았다면 (로비 대기 중이거나 씬 전환 중)
        if (!arenaReady)
        {
            // 로비에서 매치 시작을 기다리는 중이라면 스냅샷은 인원 확인에만 씁니다.
            if (isWaitingInLobby)
            {
                try
                {
                    ServerMessage peek = ServerMessage.Parser.ParseFrom(bytes); // 내용을 엿봅니다.
                    if (peek.PayloadCase == ServerMessage.PayloadOneofCase.Snapshot) // 방 스냅샷이라면
                    {
                        lobbyPlayerCount = peek.Snapshot.Players.Count;          // 대기 인원을 기록합니다.
                        if (peek.Snapshot.Phase >= 1)                            // 매치가 시작되었다면
                        {
                            pendingLoadGameScene = true;                         // 인게임 씬으로 넘어가도록 요청합니다. (스냅샷은 씬 로드 후 새로 옵니다)
                        }
                        return;                                                  // 스냅샷은 보관하지 않습니다. (오래되면 쓸모없고 보관함만 채웁니다)
                    }
                }
                catch (Exception) { }                                            // 해석 실패는 아래 보관 처리로 넘깁니다.
            }
            if (pendingMessages.Count < maxPendingMessages) // 보관함에 자리가 있다면
            {
                pendingMessages.Add(bytes);                 // 나중에 처리하도록 보관합니다.
            }
            return;                                         // 지금은 처리하지 않습니다.
        }

        ServerMessage msg; // 개봉한 결과를 담을 변수입니다.
        try
        {
            msg = ServerMessage.Parser.ParseFrom(bytes); // 바이너리를 서버 포장지로 개봉합니다.
        }
        catch (Exception e) // 양식에 맞지 않는 데이터라면
        {
            Debug.LogWarning("[WebSocket] 서버 패킷 해석 실패: " + e.Message);
            return;         // 이 메시지는 무시합니다.
        }

        // 포장지 안에 어떤 종류가 들어 있는지에 따라 처리를 나눕니다.
        switch (msg.PayloadCase)
        {
            case ServerMessage.PayloadOneofCase.Snapshot:        // 방 전체 상태(스냅샷)
                HandleSnapshot(msg.Snapshot);
                break;
            case ServerMessage.PayloadOneofCase.Enter:           // 새 플레이어 입장
                HandleEnter(msg.Enter);
                break;
            case ServerMessage.PayloadOneofCase.Leave:           // 플레이어 퇴장
                RemoveOtherPlayer(msg.Leave.PlayerId);
                break;
            case ServerMessage.PayloadOneofCase.Correction:      // (구버전 호환) 위치 강제 보정
                HandleCorrection(msg.Correction);
                break;
            case ServerMessage.PayloadOneofCase.SpawnGem:        // 경험치 보석 생성
                HandleSpawnGem(msg.SpawnGem);
                break;
            case ServerMessage.PayloadOneofCase.CollectGem:      // 경험치 보석 획득
                HandleCollectGem(msg.CollectGem);
                break;
            case ServerMessage.PayloadOneofCase.LevelUpChoices:  // 레벨업 카드 선택지 (나에게만 옵니다)
                HandleLevelUpChoices(msg.LevelUpChoices);
                break;
            case ServerMessage.PayloadOneofCase.MatchEnd:        // 매치 종료
                HandleMatchEnd(msg.MatchEnd);
                break;
            default:                                             // 아무것도 없거나 모르는 종류라면
                break;                                           // 무시합니다.
        }
    }

    // ===== 위치 보정 처리 (구버전 호환용) =====
    private void HandleCorrection(PositionCorrection correction)
    {
        if (correction.Position == null) return; // 좌표가 비어 있으면 무시합니다.
        Vector3 correctedPos = new Vector3(correction.Position.X, correction.Position.Y, correction.Position.Z); // 유니티 좌표로 바꿉니다.
        predictedPos = correctedPos;      // 내 논리 위치를 즉시 바꿉니다.
        prevPredictedPos = correctedPos;  // 직전 틱 위치도 같게 맞춥니다.
        visualOffset = Vector3.zero;      // 화면상의 어긋남을 없앱니다.
        history.Clear();                  // 이전 입력 기록은 의미가 없으므로 지웁니다.
        Debug.LogWarning("[안티치트] 서버에 의해 위치가 보정되었습니다 -> " + correctedPos);
        OnPositionCorrected?.Invoke(correctedPos); // 알립니다.
    }

    // ===== 경험치 보석 생성 처리 =====
    private void HandleSpawnGem(SpawnGem g)
    {
        if (g.Position == null) return;                     // 위치가 없으면 무시합니다.
        if (gemViews.ContainsKey(g.GemId)) return;          // 이미 있는 보석이면 중복 생성하지 않습니다. (재접속 때 다시 오기도 합니다)
        Vector3 pos = new Vector3(g.Position.X, 0.3f, g.Position.Z); // 바닥에서 살짝 띄운 위치입니다.
        GameObject go;                                      // 만들 오브젝트입니다.
        if (gemPrefab != null)                              // 프리팹이 연결되어 있다면
        {
            go = Instantiate(gemPrefab, pos, Quaternion.identity); // 복제해서 만듭니다.
        }
        else                                                // 없다면
        {
            go = CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(1f, 0.9f, 0.1f, 1f), Vector3.one * 0.5f); // 노란 작은 구를 만듭니다.
            go.transform.position = pos;                    // 위치에 놓습니다.
        }
        go.name = "Gem_" + g.GemId;                         // 이름을 붙입니다.
        gemViews[g.GemId] = go;                             // 보관함에 등록합니다.
    }

    // ===== 경험치 보석 획득 처리 =====
    private void HandleCollectGem(CollectGem c)
    {
        GameObject go;                                      // 지울 보석 오브젝트입니다.
        if (gemViews.TryGetValue(c.GemId, out go))          // 보관함에 있다면
        {
            if (go != null) Destroy(go);                    // 화면에서 지웁니다.
            gemViews.Remove(c.GemId);                       // 보관함에서도 뺍니다.
        }
        if (c.CollectorId == MyPlayerId)                    // 내가 주웠다면
        {
            Debug.Log("[보석] 내가 보석 " + c.GemId + " 을(를) 주웠습니다.");
        }
    }

    // ===== 보석을 모두 지우는 도우미 =====
    private void ClearGemViews()
    {
        foreach (KeyValuePair<long, GameObject> pair in gemViews) // 모든 보석을
        {
            if (pair.Value != null) Destroy(pair.Value);           // 지웁니다.
        }
        gemViews.Clear();                                          // 보관함을 비웁니다.
    }

    // ===== 레벨업 카드 선택지 처리 (나에게만 옵니다. 화면은 BattleHUDManager 가 그립니다) =====
    private void HandleLevelUpChoices(LevelUpChoices c)
    {
        if (c.TargetPlayerId != MyPlayerId) return;         // 내 것이 아니면 무시합니다. (서버가 본인에게만 보내지만 한 번 더 확인합니다)
        pendingChoices = new List<string>(c.CardIds);       // 카드 후보 목록을 기억합니다. (순서가 곧 카드 번호입니다)
        levelUpChoiceStartTime = Time.time;                 // 선택지를 받은 시각을 기록합니다. (10초 게이지 계산용)
        Debug.Log("[레벨업] 카드 선택지: " + string.Join(", ", pendingChoices) + "  (10초 안에 안 고르면 0번 자동 선택)");
        OnLevelUpChoices?.Invoke(pendingChoices);           // UI 가 구독할 수 있게 알립니다.
    }

    // ===== 매치 종료 처리 =====
    private void HandleMatchEnd(MatchEnd end)
    {
        matchEnded = true;                                   // 매치가 끝났다고 표시합니다. (이후 예측 이동을 멈추고, 연결이 끊겨도 자동 재접속을 하지 않습니다)
        lastMatchEnd = end;                                  // 결과를 보관합니다. (HUD 가 늦게 켜져도 그릴 수 있게)
        pendingChoices = null;                               // 고르지 않은 카드 선택지가 있어도 비웁니다. (레벨업 팝업이 닫힙니다)
        Debug.Log("[매치 종료] 우승자 = " + end.WinnerId);   // 우승자를 기록합니다.
        foreach (RankEntry r in end.Rankings)                // 순위표를 기록합니다.
        {
            Debug.Log("  " + r.Rank + "위  플레이어 " + r.PlayerId + "  생존 " + r.SurviveTime.ToString("F1") + "초  킬 " + r.Kills);
        }
        OnMatchEnded?.Invoke(end);                           // 결과 화면이 구독할 수 있게 알립니다.
    }

    // ===== 방 스냅샷 처리: 내 위치는 재조정하고, 나머지는 화면에 반영합니다 =====
    private void HandleSnapshot(RoomSnapshot snapshot)
    {
        lastServerTick = snapshot.ServerTick;   // 서버 틱을 기억합니다. (수호 구체 보간용)
        lastSnapshotTime = Time.time;           // 받은 시각을 기억합니다.
        phase = snapshot.Phase;                 // 페이즈를 기억합니다. (HUD)
        matchTime = snapshot.MatchTime;         // 매치 시간을 기억합니다. (HUD)
        targetSafeBound = snapshot.SafeBound;   // 안전 구역 목표 크기를 기억합니다.

        HashSet<long> idsInSnapshot = new HashSet<long>(); // 이번 스냅샷에 있는 상대 플레이어 번호들입니다.
        HashSet<long> allIds = new HashSet<long>();        // 이번 스냅샷의 모든 플레이어 번호입니다. (수호 구체 정리용)

        foreach (PlayerState p in snapshot.Players) // 플레이어를 한 명씩 살펴봅니다.
        {
            if (p.Position == null) continue;       // 위치가 없으면 건너뜁니다.
            allIds.Add(p.PlayerId);                 // 전체 명단에 적습니다.
            Vector3 pos = new Vector3(p.Position.X, p.Position.Y, p.Position.Z); // 유니티 좌표로 바꿉니다.

            // C09 수호 구체 레벨을 기억합니다. (card_levels 의 인덱스 8)
            int orbLv = (p.CardLevels != null && p.CardLevels.Count > 8) ? p.CardLevels[8] : 0;
            orbLevels[p.PlayerId] = orbLv;

            if (p.PlayerId == MyPlayerId) // 나 자신이라면
            {
                // 내 상태를 HUD 와 예측에 반영합니다.
                myIsDead = p.IsDead;                                            // 사망 여부입니다.
                currentMult = p.MoveSpeedMult > 0f ? p.MoveSpeedMult : 1f;      // 이동 배율입니다. (0 이하이면 구버전 서버로 보고 1)
                myHp = p.Hp; myMaxHp = p.MaxHp;                                 // 체력입니다.
                myLevel = p.Level; myExp = p.Exp; myNextExp = p.NextExp;        // 레벨과 경험치입니다.
                myCardsText = string.Join(",", p.ActiveCards);                  // 카드 목록 글자입니다.
                for (int ci = 0; ci < myCardLevels.Length; ci++)                // 카드 10칸을 모두 살펴봅니다.
                {
                    myCardLevels[ci] = (p.CardLevels != null && ci < p.CardLevels.Count) ? p.CardLevels[ci] : 0; // 서버가 준 레벨을 복사합니다. (없으면 0)
                }
                ReconcileWithServer(pos, p.LastProcessedSeq);                   // 서버가 확정한 내 위치로 재조정합니다.
                continue;                                                       // 상대 캐릭터 처리는 하지 않습니다.
            }

            idsInSnapshot.Add(p.PlayerId);   // 상대 명단에 적습니다.
            GameObject existing;             // 이 상대의 화면 오브젝트입니다.
            bool found = otherPlayers.TryGetValue(p.PlayerId, out existing) && existing != null;
            if (!found)                      // 화면에 없다면
            {
                existing = SpawnOtherPlayer(p.PlayerId, pos); // 새로 만듭니다.
            }
            else
            {
                targetPositions[p.PlayerId] = pos; // 목표 위치만 갱신합니다. (이동은 Update 에서 부드럽게)
            }
            existing.SetActive(!p.IsDead);   // 죽은 상대는 숨깁니다.
            WorldHealthBar otherBar;         // [17단계] 이 상대의 체력바입니다.
            if (otherBars.TryGetValue(p.PlayerId, out otherBar) && otherBar != null) // 체력바가 있다면
            {
                otherBar.SetInfo(p.Level, p.Hp, p.MaxHp, !p.IsDead); // 레벨, 체력을 갱신하고 죽었다면 숨깁니다.
            }
            OnOtherPlayerMoved?.Invoke(p.PlayerId, pos); // 알립니다.
        }

        // 스냅샷 명단에 없는데 화면에는 남아 있는 상대 캐릭터를 삭제합니다.
        List<long> toRemove = new List<long>();
        foreach (long id in otherPlayers.Keys)
        {
            if (!idsInSnapshot.Contains(id)) toRemove.Add(id);
        }
        foreach (long id in toRemove)
        {
            RemoveOtherPlayer(id); // 하나씩 지웁니다. (반복 중에 사전을 고치면 오류가 나서 따로 모아 지웁니다)
        }
        // 명단에 없는 플레이어의 수호 구체 레벨 기록도 지웁니다.
        List<long> orbRemove = new List<long>();
        foreach (long id in orbLevels.Keys)
        {
            if (!allIds.Contains(id)) orbRemove.Add(id);
        }
        foreach (long id in orbRemove)
        {
            orbLevels.Remove(id);
        }

        SyncProjectiles(snapshot.Projectiles);                 // 투사체를 화면에 맞춥니다.
        SyncMobs(snapshot.Mobs);                               // 몬스터를 화면에 맞춥니다.
        SyncMeteors(snapshot.Meteors, snapshot.ServerTick);    // 유성 장판을 화면에 맞춥니다.
    }

    // ===== 투사체를 서버 목록에 맞춰 만들고, 갱신하고, 지우는 함수 =====
    private void SyncProjectiles(IList<ProjectileState> list)
    {
        HashSet<long> seen = new HashSet<long>(); // 이번에 있는 투사체 번호들입니다.
        foreach (ProjectileState ps in list)      // 서버의 투사체를 하나씩 살펴봅니다.
        {
            if (ps.Position == null) continue;    // 위치가 없으면 건너뜁니다.
            seen.Add(ps.ProjectileId);            // 명단에 적습니다.
            Vector3 pos = new Vector3(ps.Position.X, 0.5f, ps.Position.Z); // 바닥에서 살짝 띄운 위치입니다.
            ProjView v;                           // 이 투사체의 화면 정보입니다.
            if (!projViews.TryGetValue(ps.ProjectileId, out v) || v.go == null) // 화면에 없다면
            {
                GameObject go;                    // 만들 오브젝트입니다.
                if (projectilePrefab != null)     // 프리팹이 연결되어 있다면
                {
                    go = Instantiate(projectilePrefab, pos, Quaternion.identity); // 복제해서 만듭니다.
                }
                else                              // 없다면
                {
                    // 내 투사체는 노랑, 남의 것은 자홍색 구입니다.
                    Color c = ps.OwnerId == MyPlayerId ? new Color(1f, 0.9f, 0.2f, 1f) : new Color(1f, 0.2f, 0.8f, 1f);
                    go = CreatePrimitiveVisual(PrimitiveType.Sphere, c, Vector3.one);
                    go.transform.position = pos;  // 처음에는 바로 그 위치에 놓습니다.
                }
                go.name = "Projectile_" + ps.ProjectileId;      // 이름을 붙입니다.
                v = new ProjView { go = go, target = pos };     // 화면 정보를 만듭니다.
                projViews[ps.ProjectileId] = v;                 // 보관함에 등록합니다.
            }
            v.target = pos;                                     // 목표 위치를 갱신합니다.
            v.go.transform.localScale = Vector3.one * (ps.Radius * 2f); // 서버 반경(반지름)에 맞춰 크기를 정합니다.
        }
        List<long> gone = new List<long>(); // 사라진 투사체 번호들입니다.
        foreach (long id in projViews.Keys)
        {
            if (!seen.Contains(id)) gone.Add(id); // 이번 목록에 없으면 사라진 것입니다.
        }
        foreach (long id in gone)
        {
            if (projViews[id].go != null) Destroy(projViews[id].go); // 화면에서 지웁니다.
            projViews.Remove(id);                                     // 보관함에서도 뺍니다.
        }
    }

    // ===== 몬스터를 서버 목록에 맞춰 만들고, 갱신하고, 숨기는 함수 =====
    private void SyncMobs(IList<MobState> list)
    {
        HashSet<long> seen = new HashSet<long>(); // 이번에 있는 몬스터 번호들입니다.
        foreach (MobState ms in list)             // 서버의 몬스터를 하나씩 살펴봅니다.
        {
            if (ms.Position == null) continue;    // 위치가 없으면 건너뜁니다.
            seen.Add(ms.MobId);                   // 명단에 적습니다.
            float diameter = ms.Radius * 2f;      // 지름입니다. (화면 크기)
            float y = ms.Kind == 3 ? 1f : ms.Radius; // 바닥에 닿도록 높이를 정합니다. (보스 원기둥은 높이 2 이므로 1)
            Vector3 pos = new Vector3(ms.Position.X, y, ms.Position.Z); // 화면 위치입니다.

            MobView v;                            // 이 몬스터의 화면 정보입니다.
            if (!mobViews.TryGetValue(ms.MobId, out v) || v.go == null) // 화면에 없다면
            {
                v = CreateMobView(ms.Kind, pos);  // 종류에 맞게 새로 만듭니다.
                // [17단계] 머리 위 체력바를 만듭니다. (보스는 더 크고 높게, 색은 종류별로)
                float barHeight = ms.Kind == 3 ? 2.2f : ms.Radius + 0.8f;            // 몬스터 위치에서 체력바까지의 높이입니다.
                float barWidth = ms.Kind == 3 ? bossBarWidth : mobBarWidth;          // 체력바 가로 길이입니다.
                Color barColor = ms.Kind == 3 ? bossBarColor : mobBarColor;          // 보스는 보라, 나머지는 주황입니다.
                v.bar = CreateWorldBar(v.go.transform, barHeight, barWidth, barColor); // 체력바를 만들어 연결합니다.
                v.bar.SetName(MobName(ms.Kind));                                     // 몬스터 이름을 정합니다.
                mobViews[ms.MobId] = v;           // 보관함에 등록합니다.
            }
            v.target = pos;                       // 목표 위치를 갱신합니다.
            v.fusing = ms.IsFusing;               // 경고/광폭화 상태를 갱신합니다.
            // 종류별 크기를 정합니다. (보스 원기둥은 높이 1 → 실제 높이 2)
            v.go.transform.localScale = ms.Kind == 3 ? new Vector3(diameter, 1f, diameter) : Vector3.one * diameter;
            if (v.bar != null) v.bar.SetInfo(0, ms.Hp, ms.MaxHp, ms.IsAlive); // [17단계] 체력을 갱신하고 죽었다면 체력바를 숨깁니다. (레벨은 표시 안 함)

            if (ms.IsAlive && !v.go.activeSelf)   // 되살아났다면
            {
                v.go.SetActive(true);             // 보이게 하고
                v.go.transform.position = pos;    // 제자리에서 바로 나타나게 합니다. (보간 없이)
            }
            else if (!ms.IsAlive && v.go.activeSelf) // 죽었다면
            {
                v.go.SetActive(false);            // 숨깁니다.
            }
        }
        // 서버 목록에 없는 몬스터가 화면에 남아 있다면 지웁니다. (보통은 없습니다)
        List<long> gone = new List<long>();
        foreach (long id in mobViews.Keys)
        {
            if (!seen.Contains(id)) gone.Add(id);
        }
        foreach (long id in gone)
        {
            if (mobViews[id].go != null) Destroy(mobViews[id].go);
            DestroyBar(mobViews[id].bar);   // [17단계] 체력바도 함께 지웁니다.
            mobViews.Remove(id);
        }
    }

    // ===== 몬스터 종류에 맞는 화면 오브젝트를 만드는 도우미 =====
    private MobView CreateMobView(int kind, Vector3 pos)
    {
        GameObject go;      // 만들 오브젝트입니다.
        Color baseColor;    // 평상시 색입니다.
        if (kind == 1)      // 에너지 캡슐
        {
            baseColor = new Color(0.2f, 0.9f, 1f, 1f); // 하늘색
            go = mobBoxPrefab != null ? Instantiate(mobBoxPrefab, pos, Quaternion.identity) : CreatePrimitiveVisual(PrimitiveType.Cube, baseColor, Vector3.one);
        }
        else if (kind == 2) // 경비 드론
        {
            baseColor = new Color(1f, 0.6f, 0.1f, 1f); // 주황색
            go = mobDronePrefab != null ? Instantiate(mobDronePrefab, pos, Quaternion.identity) : CreatePrimitiveVisual(PrimitiveType.Sphere, baseColor, Vector3.one);
        }
        else                // 보스(아레나 워든)
        {
            baseColor = new Color(0.6f, 0.2f, 0.9f, 1f); // 보라색
            go = mobBossPrefab != null ? Instantiate(mobBossPrefab, pos, Quaternion.identity) : CreatePrimitiveVisual(PrimitiveType.Cylinder, baseColor, Vector3.one);
        }
        go.transform.position = pos;               // 위치에 놓습니다.
        go.name = "Mob_kind" + kind;               // 이름을 붙입니다.
        Renderer rend = go.GetComponentInChildren<Renderer>(); // 색을 바꿀 그리기 도구를 찾습니다. (프리팹이면 자식에 있을 수 있습니다)
        return new MobView { go = go, rend = rend, baseColor = baseColor, target = pos, fusing = false, kind = kind };
    }

    // ===== 유성 장판을 서버 목록에 맞춰 표시하는 함수 =====
    // 장판은 폭발이 가까울수록 진해집니다. 남은 틱 = explode_tick - server_tick
    private void SyncMeteors(IList<MeteorZone> list, uint serverTick)
    {
        while (meteorViews.Count < list.Count) // 장판 오브젝트가 모자라면
        {
            GameObject z = CreatePrimitiveVisual(PrimitiveType.Cylinder, new Color(1f, 0.3f, 0f, 0.3f), Vector3.one); // 얇은 원판을 만듭니다.
            z.name = "MeteorZone";             // 이름을 붙입니다.
            meteorViews.Add(z);                // 풀에 추가합니다.
        }
        for (int i = 0; i < meteorViews.Count; i++) // 풀의 모든 오브젝트를 살펴봅니다.
        {
            GameObject z = meteorViews[i];     // 이 오브젝트입니다.
            if (z == null) continue;           // 없다면 건너뜁니다.
            if (i >= list.Count)               // 이번에 쓰지 않는 오브젝트라면
            {
                z.SetActive(false);            // 숨깁니다.
                continue;
            }
            MeteorZone mz = list[i];           // 서버의 장판 정보입니다.
            if (mz.Position == null) { z.SetActive(false); continue; } // 위치가 없으면 숨깁니다.
            z.SetActive(true);                 // 보이게 합니다.
            z.transform.position = new Vector3(mz.Position.X, 0.03f, mz.Position.Z); // 바닥 위에 놓습니다.
            z.transform.localScale = new Vector3(mz.Radius * 2f, 0.01f, mz.Radius * 2f); // 원 크기를 정합니다. (원기둥 높이는 거의 0)
            long remain = (long)mz.ExplodeTick - (long)serverTick;       // 남은 틱입니다. (음수가 될 수 있어 long 으로 계산합니다)
            float t = Mathf.Clamp01(1f - remain / meteorDelayTicks);     // 0(막 예약됨) ~ 1(곧 폭발) 진행도입니다.
            Renderer rend = z.GetComponent<Renderer>();                  // 그리기 도구입니다.
            if (rend != null)
            {
                // 진행될수록 투명도가 높아지고 색이 붉어집니다.
                rend.material.color = new Color(1f, Mathf.Lerp(0.6f, 0.1f, t), 0f, Mathf.Lerp(0.15f, 0.85f, t));
            }
        }
    }

    // ===== [서버 재조정] 서버가 확정한 내 위치와 "같은 번호의 내 예측"을 점 대 점으로 비교하고, 틀렸을 때만 고치는 함수 =====
    // serverPos: 서버가 계산한 내 위치 / lastProcessedSeq: 서버가 마지막으로 반영한 내 입력 번호(= 이 위치는 그 입력이 끝난 직후)
    private void ReconcileWithServer(Vector3 serverPos, uint lastProcessedSeq)
    {
        // [시작 위치 맞추기] 접속/재접속 직후 첫 스냅샷이라면 서버 위치를 그대로 내 위치로 삼습니다.
        if (needSnapToServer)
        {
            predictedPos = serverPos;       // 내 논리 위치를 서버가 정해 준 위치로 정합니다.
            prevPredictedPos = serverPos;   // 직전 틱 위치도 같게 맞춥니다.
            visualOffset = Vector3.zero;    // 화면상의 어긋남을 없앱니다.
            history.Clear();                // 이전 입력 기록을 지웁니다.
            tickAccumulator = 0f;           // 틱 누적기를 비웁니다.
            needSnapToServer = false;       // 이제 맞출 필요가 없습니다.
            hasSpawn = true;                // 입력을 보내도 된다고 표시합니다.
            Debug.Log("[서버 위치 동기화] 서버가 정해 준 내 위치 = " + serverPos);
            return;
        }

        // 서버 위치에서 높이를 뺀 평면(x, z) 위치를 따로 준비합니다. (높이는 내 예측값을 그대로 둡니다)
        Vector3 serverFlat = new Vector3(serverPos.x, predictedPos.y, serverPos.z);

        // ---------- 경우 1: 서버가 아직 내 입력을 하나도 처리하지 않은 상태 (번호가 0) ----------
        if (lastProcessedSeq == 0)
        {
            // 보낸 입력이 없는데 서버 위치와 내 위치가 다르다면 (정상이라면 같아야 합니다. 부활·매치 시작 이동 등)
            if (history.Count == 0 && FlatDistance(serverFlat, predictedPos) > reconcileTolerance)
            {
                ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos)); // 서버 위치를 받아들입니다.
            }
            return; // 보낸 입력이 있다면 아직 비교할 기준이 없으니 다음 스냅샷을 기다립니다.
        }

        // ---------- 경우 2: 서버가 입력을 처리한 상태 → 같은 번호의 내 기록을 찾습니다 ----------
        int idx = -1; // 찾은 기록의 위치입니다.
        for (int i = 0; i < history.Count; i++)
        {
            if (history[i].seq == lastProcessedSeq) { idx = i; break; } // 번호가 같은 기록을 찾았다면 멈춥니다.
        }

        if (idx < 0) // 같은 번호의 기록이 없다면
        {
            // 가장 오래된 기록보다도 더 옛 번호라면 (이미 정리된 옛 스냅샷)
            if (history.Count > 0 && (int)(lastProcessedSeq - history[0].seq) < 0)
            {
                return; // 무시합니다.
            }
            // 비교할 근거가 없으므로, 오차가 아주 클 때만 서버 위치로 즉시 이동합니다.
            if (FlatDistance(serverFlat, predictedPos) > hardSnapDistance)
            {
                ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos));
                history.Clear(); // 의미 없어진 기록을 지웁니다.
            }
            return;
        }

        // 서버가 이미 처리한 옛 기록(이 번호보다 앞선 것)은 지웁니다. 같은 번호 기록은 다음 스냅샷의 기준점으로 남깁니다.
        if (idx > 0)
        {
            history.RemoveRange(0, idx);
        }

        InputRecord acked = history[0];                         // 이제 0번 기록이 "서버가 마지막으로 처리한 입력"입니다.
        float error = FlatDistance(serverFlat, acked.endPos);   // [점 대 점 비교] 그때 예측한 위치와 서버 확정 위치의 거리입니다.

        if (error <= reconcileTolerance) // 오차가 허용 범위 안이라면 예측이 맞은 것입니다.
        {
            return;                      // 아무것도 고치지 않습니다. (떨림 방지의 핵심)
        }

        // ----- 예측이 틀렸으므로 재조정(Reconciliation)과 재적용(Replay)을 합니다 -----
        acked.endPos = serverFlat;       // 기준 기록의 위치를 서버가 확정한 위치로 고칩니다.
        Vector3 replayPos = serverFlat;  // 서버 위치에서 출발합니다.
        // 서버가 아직 처리하지 못한 이후 입력들을 순서대로 한 걸음씩 다시 적용합니다. (기록해 둔 배율로 재생)
        for (int i = 1; i < history.Count; i++)
        {
            replayPos = StepPosition(replayPos, history[i].dir, history[i].mult); // 그 입력 방향과 배율로 1틱 이동합니다.
            history[i].endPos = replayPos;                                        // 이동 직후 위치를 새 값으로 고쳐 둡니다.
        }
        ApplyReconciledPosition(replayPos, error); // 재조정 결과를 내 논리 위치에 적용합니다.
        Debug.LogWarning("[재조정] 같은 번호(" + lastProcessedSeq + ") 위치 오차 " + error.ToString("F3") + "m -> 서버 기준으로 다시 맞춥니다.");
    }

    // ===== [서버 재조정] 재조정된 위치를 내 논리 위치에 적용하는 함수 =====
    private void ApplyReconciledPosition(Vector3 newPos, float error)
    {
        Vector3 oldPos = predictedPos;                                   // 바뀌기 전의 논리 위치입니다.
        predictedPos = new Vector3(newPos.x, oldPos.y, newPos.z);        // 논리 위치를 새 위치로 바꿉니다. (높이는 그대로)
        Vector3 delta = predictedPos - oldPos;                           // 위치가 얼마나 바뀌었는지입니다.
        if (error > hardSnapDistance)                                    // 오차가 아주 크다면
        {
            visualOffset = Vector3.zero;                                 // 부드럽게 맞추지 않고 즉시 이동합니다.
            prevPredictedPos = predictedPos;                             // 직전 틱 위치도 같게 맞춥니다.
        }
        else                                                             // 오차가 크지 않다면
        {
            prevPredictedPos += delta;                                   // 직전 틱 위치도 같은 만큼 옮겨 보간이 끊기지 않게 합니다.
            visualOffset -= delta;                                       // 화면은 예전 위치에 머물다가 서서히 새 위치로 이동합니다.
        }
    }

    // ===== 두 위치의 평면(x, z) 거리를 구하는 도우미 =====
    private float FlatDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.x - b.x, a.z - b.z).magnitude; // 높이는 무시하고 피타고라스 공식을 적용합니다.
    }

    // ===== 입장 알림 처리: 새로 들어온 사람의 캐릭터를 만듭니다 =====
    private void HandleEnter(PlayerEnter enter)
    {
        if (enter.PlayerId == MyPlayerId) return; // 나 자신의 입장 알림이라면 무시합니다. (내 위치는 스냅샷으로 받습니다)
        GameObject existing;                      // 이미 화면에 있는 캐릭터인지 확인합니다.
        if (otherPlayers.TryGetValue(enter.PlayerId, out existing) && existing != null) return; // 있으면 중복 생성하지 않습니다.
        Vector3 pos = enter.Position == null ? Vector3.zero : new Vector3(enter.Position.X, enter.Position.Y, enter.Position.Z); // 입장 위치입니다.
        SpawnOtherPlayer(enter.PlayerId, pos);    // 캐릭터를 새로 만듭니다.
    }

    // ===== 상대 캐릭터 생성 =====
    private GameObject SpawnOtherPlayer(long playerId, Vector3 pos)
    {
        GameObject obj; // 만들어질 캐릭터입니다.
        if (otherPlayerPrefab != null) // 프리팹이 연결되어 있다면
        {
            obj = Instantiate(otherPlayerPrefab, pos, Quaternion.identity); // 원본을 복제해서 만듭니다.
        }
        else                           // 없다면
        {
            obj = CreatePrimitiveVisual(PrimitiveType.Cube, new Color(1f, 0.2f, 0.2f, 1f), Vector3.one); // 빨간 큐브를 만듭니다.
            obj.transform.position = pos;                                                                  // 위치에 놓습니다.
        }
        obj.name = "OtherPlayer_" + playerId;   // 하이어라키에서 알아보기 쉽게 이름을 붙입니다.
        otherPlayers[playerId] = obj;           // 상대 캐릭터 목록에 등록합니다.
        targetPositions[playerId] = pos;        // 목표 위치도 현재 위치로 시작합니다.

        // [17단계] 상대 머리 위 체력바(빨강)를 만듭니다. (첫 스냅샷 정보가 오면 표시됩니다)
        WorldHealthBar bar = CreateWorldBar(obj.transform, playerBarHeight, playerBarWidth, enemyBarColor);
        bar.SetName("플레이어 " + playerId);     // 이름을 정합니다.
        otherBars[playerId] = bar;              // 보관함에 등록합니다.

        Debug.Log("[상대 입장] 플레이어 " + playerId + " 캐릭터를 생성했습니다. 위치 = " + pos);
        OnOtherPlayerEntered?.Invoke(playerId); // 알립니다.
        return obj;                             // 만들어진 캐릭터를 돌려줍니다.
    }

    // ===== 상대 캐릭터 삭제 =====
    private void RemoveOtherPlayer(long playerId)
    {
        GameObject obj;                                    // 지울 캐릭터입니다.
        if (otherPlayers.TryGetValue(playerId, out obj))   // 목록에 있다면
        {
            if (obj != null) Destroy(obj);                 // 화면에서 완전히 삭제합니다.
            otherPlayers.Remove(playerId);                 // 목록에서도 지웁니다.
            targetPositions.Remove(playerId);              // 목표 위치 기록도 지웁니다.
            WorldHealthBar bar;                            // [17단계] 이 상대의 체력바입니다.
            if (otherBars.TryGetValue(playerId, out bar))  // 있다면
            {
                DestroyBar(bar);                           // 체력바를 삭제하고
                otherBars.Remove(playerId);                // 목록에서도 지웁니다.
            }
            Debug.Log("[상대 퇴장] 플레이어 " + playerId + " 캐릭터를 삭제했습니다.");
            OnOtherPlayerLeft?.Invoke(playerId);           // 알립니다.
        }
    }

    // ===== 바이너리 데이터를 웹소켓으로 보내는 도우미 =====
    private async void SendBytes(byte[] data)
    {
        WebSocket socket = websocket; // 보내는 순간의 통로를 챙겨 둡니다. (보내는 도중 통로가 바뀌는 것에 대비)
        if (socket == null || socket.State != WebSocketState.Open) // 통로가 없거나 열려 있지 않다면
        {
            return;                                                // 보낼 수 없습니다.
        }
        try
        {
            await socket.Send(data); // 포장한 데이터를 서버에 보냅니다. (바이너리 형태)
        }
        catch (Exception e)          // 전송 중 오류가 났다면
        {
            Debug.LogWarning("[전송 실패] " + e.Message); // 끊김이 확인되면 OnClose 가 재접속을 시작합니다.
        }
    }

    // ===== 게임이 완전히 종료될 때 실행됩니다 =====
    private void OnApplicationQuit()
    {
        if (Instance != this) return; // 중복으로 만들어졌다가 삭제될 오브젝트라면 아무것도 하지 않습니다.
        isQuitting = true;            // 종료 중이라고 표시해서 재접속이 시작되지 않게 합니다.
        if (websocket != null)
        {
            CloseQuietly(websocket);  // 에디터 종료 시 백그라운드 수신 루프를 즉시 중단합니다.
            websocket = null;
        }
    }

    // ===== OnDestroy: 이 오브젝트가 사라질 때 실행됩니다 =====
    private async void OnDestroy()
    {
        if (Instance != this) return;                // 중복으로 만들어졌다가 삭제되는 오브젝트라면 아무것도 하지 않습니다.
        SceneManager.sceneLoaded -= OnSceneLoaded;   // 씬 로드 신호 신청을 취소합니다.
        isQuitting = true;                           // 종료 중이라고 표시합니다.
        if (websocket != null)
        {
            try { await websocket.Close(); } // 서버와의 연결을 정상 종료 코드로 닫습니다. (서버는 유예 없이 즉시 퇴장 처리합니다)
            catch (Exception) { }            // 종료 중이므로 오류는 무시합니다.
        }
    }
}