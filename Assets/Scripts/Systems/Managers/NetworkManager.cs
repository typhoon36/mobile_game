// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // 기본 도구(예외 처리, Action 등)입니다.
using System.Collections;           // 코루틴(기다렸다가 이어서 실행하는 기능)에 필요합니다.
using System.Collections.Generic;   // Dictionary(사전), List(목록), HashSet(집합) 도구입니다.
using Google.Protobuf;              // 패킷 포장/개봉 도구입니다. (Google.Protobuf.dll)
using GameProtocol;                 // protocol.proto 가 만들어 준 패킷 양식입니다. (csharp_namespace)
using NativeWebSocket;              // 실시간 통신(WebSocket) 라이브러리입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.Networking;       // 유니티의 HTTP 통신(UnityWebRequest) 도구입니다.

// [이름 충돌 해결] Vector3 라고만 쓰면 유니티 것을 뜻하도록 정해 둡니다. (패킷용은 GameProtocol.Vector3 로 구분해서 씁니다)
using Vector3 = UnityEngine.Vector3;

#if UNITY_EDITOR
// [보안/개발 전용] 로컬 자체 서명 인증서를 "그냥 믿어 주는" 도우미입니다. 유니티 에디터에서만 존재하며, 빌드(출시)본에는 포함되지 않습니다.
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
    // 다른 스크립트에서 NetworkManager.Instance 로 이 담당자를 부를 수 있습니다.
    public static NetworkManager Instance { get; private set; }

    // ===== 서버 주소 설정 (유니티 Inspector 창에서 바꿀 수 있습니다) =====
    // [보안] 주소 입력 가이드:
    //  - Caddy 없이 Go 서버에 직접(암호화 없이) 테스트: http://localhost:8080  /  ws://localhost:8080/ws
    //  - 내 PC의 Caddy 로 로컬 HTTPS 테스트:           https://localhost       /  wss://localhost/ws   (포트 번호를 붙이지 않습니다)
    //  - 클라우드(진짜 도메인):                         https://game.내도메인.com  /  wss://game.내도메인.com/ws
    //  - 주의1) https 는 반드시 wss 와, http 는 반드시 ws 와 짝을 맞추세요. 섞으면 연결되지 않습니다.
    //  - 주의2) 로컬 Caddy 인증서는 "자체 서명"이라 유니티가 거부할 수 있습니다. 아래 'Allow Self Signed In Editor' 를 켜면 에디터에서만 통과시킵니다.
    //  - 주의3) 출시 빌드(안드로이드/iOS)에서는 자체 서명 인증서가 통하지 않습니다. 실제 도메인 + 정식 인증서(Caddy 자동 발급)를 쓰세요.
    //  - 주의4) 도메인으로 바꾸면 http 평문 허용 설정이 필요 없어져서 모바일 보안 정책(안드로이드 cleartext, iOS ATS) 문제도 함께 해결됩니다.
    [Header("서버 주소")]
    // 로그인용 HTTP(S) 주소입니다.
    [SerializeField] private string httpBaseUrl = "http://localhost:8080";
    // 실시간 WebSocket(S) 기본 주소입니다. (토큰은 URL이 아니라 헤더에 실어 보냅니다)
    [SerializeField] private string wsUrl = "ws://localhost:8080/ws";

    // ===== [보안] 개발용 인증서 설정 =====
    [Header("보안(개발용) - 출시 빌드에는 적용되지 않습니다")]
    // 체크하면 유니티 에디터에서만 자체 서명 인증서(로컬 Caddy)를 신뢰합니다.
    [SerializeField] private bool allowSelfSignedInEditor = true;

    // ===== 내 캐릭터 설정 =====
    [Header("내 캐릭터 (반드시 연결하세요. 접속하면 서버가 정한 스폰 위치로 이동합니다)")]
    // 내 캐릭터의 Transform 입니다. 씬의 캐릭터(Cube 등)를 끌어다 놓으세요. (CharacterController 가 붙어 있으면 위치 대입이 무시될 수 있습니다)
    [SerializeField] private Transform myCharacter;
    // 내 캐릭터의 이동 속도(칸/초)입니다. 서버 main.go 의 serverMoveSpeed(5.0) 와 "반드시 같아야" 합니다.
    [SerializeField] private float moveSpeed = 5f;
    // 키를 누르고 있는 동안 입력을 서버로 다시 보내는 간격(초)입니다. 0.1 이면 1초에 10번입니다. (서버는 0.5초 동안 입력이 없으면 정지로 간주합니다)
    [SerializeField] private float sendInterval = 0.1f;
    // 맵 경계입니다. 서버 main.go 의 mapLimit(100) 과 같아야 합니다.
    [SerializeField] private float mapLimit = 100f;

    // ===== 서버 재조정(Reconciliation) 설정 =====
    [Header("서버 재조정 설정")]
    // 서버 위치가 내 예측 경로에서 이만큼(칸) 넘게 벗어나면 "예측이 틀렸다"고 보고 재조정합니다. 너무 작으면 떨리고, 너무 크면 보정이 늦습니다.
    [SerializeField] private float reconcileTolerance = 0.5f;
    // 오차가 이만큼(칸) 넘게 크면 부드럽게 맞추지 않고 즉시 서버 위치로 이동합니다.
    [SerializeField] private float hardSnapDistance = 3f;
    // 재조정으로 생긴 화면상의 어긋남이 줄어드는 속도입니다. 클수록 빨리 사라집니다.
    [SerializeField] private float offsetDecay = 12f;
    // 서버는 틱 단위로 움직이므로 생기는 시간 오차(초)를 허용해 주는 여유분입니다. 서버 tickInterval(0.05초)의 2배 정도가 적당합니다.
    [SerializeField] private float tickSlack = 0.1f;

    // ===== 안티치트 테스트 설정 =====
    [Header("안티치트 테스트용 (출시 빌드에서는 반드시 끄세요)")]
    // 체크하면 Left Shift 를 누른 채 이동할 때 입력값을 크게 부풀려 보냅니다. (서버가 정규화하므로 속도가 변하지 않아야 정상입니다)
    [SerializeField] private bool enableCheatTestKeys = true;
    // Left Shift 를 누를 때 입력값에 곱해지는 배율입니다. (스피드핵 흉내)
    [SerializeField] private float speedHackMultiplier = 3f;

    // ===== 상대 캐릭터 설정 =====
    [Header("상대 캐릭터")]
    // 다른 플레이어가 들어오면 복제해서 만들 프리팹(캐릭터 원본)입니다. 비워 두면 빨간 큐브가 대신 만들어집니다.
    [SerializeField] private GameObject otherPlayerPrefab;
    // 상대 캐릭터가 목표 위치로 부드럽게 따라가는 속도입니다. 클수록 빨리 따라갑니다.
    [SerializeField] private float otherPlayerLerpSpeed = 15f;

    // ===== 자동 재접속 설정 =====
    [Header("자동 재접속(Auto-Reconnect) 설정")]
    // 재접속을 최대 몇 번까지 시도할지 정합니다.
    [SerializeField] private int maxReconnectAttempts = 8;
    // 첫 재접속 시도 전에 기다리는 시간(초)입니다. 실패할 때마다 2배로 늘어납니다.
    [SerializeField] private float baseReconnectDelay = 1f;
    // 대기 시간이 아무리 늘어나도 넘지 않는 상한(초)입니다.
    [SerializeField] private float maxReconnectDelay = 15f;
    // 연결을 한 번 시도했을 때 성공을 기다려 주는 최대 시간(초)입니다.
    [SerializeField] private float connectTimeout = 5f;
    // 인증 오류가 없어도, 몇 번 시도할 때마다 HTTP로 다시 로그인(새 토큰 발급)할지 정합니다.
    [SerializeField] private int reLoginEvery = 3;

    // ===== 내 정보 =====
    // 서버가 나에게 붙여 준 플레이어 번호입니다. 로그인 전에는 0 입니다.
    public long MyPlayerId { get; private set; } = 0;
    // 로그인이 성공했는지 기억하는 표시입니다.
    public bool IsLoggedIn { get; private set; } = false;
    // 지금 웹소켓이 정상적으로 열려 있는지 알려 주는 표시입니다. (읽기 전용)
    public bool IsConnected
    {
        // 웹소켓이 만들어져 있고 상태가 "열림"이면 true 를 돌려줍니다.
        get { return websocket != null && websocket.State == WebSocketState.Open; }
    }

    // ===== 외부에 알려 주는 신호(이벤트) =====
    // 다른 플레이어의 위치 정보를 받았을 때 알려 주는 신호입니다. (플레이어 번호, 위치)
    public event Action<long, Vector3> OnOtherPlayerMoved;
    // 다른 플레이어의 캐릭터가 새로 만들어졌을 때 알려 주는 신호입니다. (플레이어 번호)
    public event Action<long> OnOtherPlayerEntered;
    // 다른 플레이어가 완전히 나가서 캐릭터가 삭제되었을 때 알려 주는 신호입니다. (플레이어 번호)
    public event Action<long> OnOtherPlayerLeft;
    // 서버가 내 위치를 강제로 보정했을 때 알려 주는 신호입니다. (구버전 호환용, 현재 서버는 보내지 않습니다)
    public event Action<Vector3> OnPositionCorrected;
    // 연결이 끊겨서 재접속을 시작할 때 알려 주는 신호입니다. ("재접속 중..." 표시에 쓰세요)
    public event Action OnReconnecting;
    // 연결(또는 재접속)에 성공했을 때 알려 주는 신호입니다. ("재접속 중..." 표시를 끄는 데 쓰세요)
    public event Action OnConnected;
    // 재접속을 모두 실패해서 포기했을 때 알려 주는 신호입니다. ("연결 실패 팝업"에 쓰세요)
    public event Action OnConnectionFailed;

    // ===== 입력 기록(큐) 한 칸의 양식 =====
    // "내가 이 번호의 입력을 이 방향으로 이만큼 유지했다"는 기록 1개입니다.
    private sealed class InputRecord
    {
        public uint seq;          // 이 입력의 순서 번호입니다. (서버로 보낸 sequence_id 와 같습니다)
        public Vector2 dir;       // 이 입력의 방향입니다. (x = 좌우, y = 앞뒤, 정규화된 값)
        public Vector3 startPos;  // 이 입력을 보낸 순간 내 "예측 위치"입니다. (이 구간의 출발점)
        public float duration;    // 이 방향을 유지한 시간(초)입니다. 다음 입력을 보내기 전까지 계속 늘어납니다.
    }

    // ===== 내부에서 쓰는 변수 =====
    // 이 기기를 서버에 알려 주는 ID입니다. 재로그인 때도 같은 ID를 써야 같은 플레이어로 인식되어 한 번 만든 뒤 보관합니다.
    private string deviceId = "";
    // 서버가 발급해 준 입장 팔찌(세션 토큰)를 메모리에 기억해 두는 변수입니다. (디스크에 저장하지 않습니다)
    private string sessionToken = "";
    // 서버와 연결된 웹소켓 통로입니다.
    private WebSocket websocket;
    // 지금 재접속 작업이 진행 중인지 나타내는 표시입니다. (중복 시작 방지)
    private bool isReconnecting = false;
    // "재접속이 필요하다"는 요청 표시입니다. 다른 스레드에서도 켜질 수 있어 volatile 로 안전하게 둡니다.
    private volatile bool reconnectRequested = false;
    // 이번에 시도한 웹소켓이 닫혔는지 나타내는 표시입니다. (재접속 성공/실패 판단용)
    private volatile bool socketClosedFlag = false;
    // [보안] 서버가 "토큰이 없거나 틀리거나 만료됐다(401)"고 거절했는지 나타내는 표시입니다.
    private volatile bool authFailed = false;
    // "연결이 막 열렸으니 예측 상태를 초기화해야 한다"는 표시입니다. (실제 초기화는 메인 스레드인 Update 에서 합니다)
    private volatile bool connectionJustOpened = false;
    // 게임을 끝내는 중인지 나타내는 표시입니다. 이때는 재접속을 하면 안 됩니다.
    private bool isQuitting = false;

    // [서버 권위] 서버가 정해 준 내 시작 위치를 첫 스냅샷으로 받아서 적용했는지 나타냅니다. false 인 동안에는 입력을 보내지 않습니다.
    private bool hasSpawn = false;
    // [서버 권위] "다음 스냅샷에서 내 위치를 서버 값으로 맞춰야 한다"는 표시입니다. (접속/재접속 직후에 켜집니다)
    private bool needSnapToServer = true;
    // [예측] 내 캐릭터의 "논리적" 위치입니다. 입력을 즉시 반영해서 계산하며, 서버 재조정이 이 값을 고칩니다.
    private Vector3 predictedPos = Vector3.zero;
    // [예측] 재조정 때 생긴 화면상의 어긋남입니다. 화면 위치 = 논리 위치 + 이 값이며, 시간이 지나면 0 으로 줄어듭니다. (순간이동처럼 보이는 것을 막음)
    private Vector3 visualOffset = Vector3.zero;
    // [예측] 서버로 보낸 입력들의 기록(큐)입니다. 서버가 처리했다고 확인해 준 옛 기록은 지웁니다.
    private readonly List<InputRecord> history = new List<InputRecord>();
    // [예측] 기록이 무한정 쌓이지 않도록 정한 최대 개수입니다.
    private const int maxHistory = 512;
    // 다음에 보낼 입력 순서 번호입니다. 1부터 시작합니다. (0 은 서버가 무시합니다)
    private uint nextSeq = 1;
    // 마지막으로 서버에 보낸 입력 방향입니다. (방향이 바뀌었는지, 멈췄는지 판단하는 용도)
    private Vector2 lastSentDir = Vector2.zero;
    // 다음 입력을 정기적으로 다시 보낼 시각입니다. (키를 누르고 있는 동안 0.1초마다)
    private float nextSendTime = 0f;

    // 화면에 만들어 둔 상대 캐릭터 목록입니다. (플레이어 번호 -> 캐릭터 오브젝트)
    private readonly Dictionary<long, GameObject> otherPlayers = new Dictionary<long, GameObject>();
    // 상대 캐릭터가 향해 가야 할 목표 위치 목록입니다. (플레이어 번호 -> 서버가 알려 준 최신 위치)
    private readonly Dictionary<long, Vector3> targetPositions = new Dictionary<long, Vector3>();

    // ===== Awake: 오브젝트가 만들어지는 가장 첫 순간에 한 번 실행됩니다 =====
    private void Awake()
    {
        // 이미 다른 네트워크 담당자가 있다면
        if (Instance != null && Instance != this)
        {
            // 중복이니 이 오브젝트를 없앱니다.
            Destroy(gameObject);
            // 여기서 함수를 끝냅니다.
            return;
        }

        // 내가 유일한 담당자로 등록됩니다.
        Instance = this;
        // 씬(장면)이 바뀌어도 이 오브젝트가 사라지지 않게 합니다.
        DontDestroyOnLoad(gameObject);

#if UNITY_EDITOR
        // [보안/개발 전용] 에디터에서 자체 서명 인증서 허용이 켜져 있다면
        if (allowSelfSignedInEditor)
        {
            // 웹소켓(wss) 연결 때 서버 인증서 검사를 통과시킵니다. (에디터 실행 중에만 적용됩니다)
            System.Net.ServicePointManager.ServerCertificateValidationCallback =
                (sender, certificate, chain, sslPolicyErrors) => true;
            // 경고를 남깁니다.
            Debug.LogWarning("[보안] 에디터 전용: 자체 서명 인증서를 허용 중입니다. 출시 빌드에는 적용되지 않습니다.");
        }
#endif
    }

    // ===== Start: 게임이 시작될 때 한 번 실행됩니다 =====
    private void Start()
    {
        // 게임이 시작되면 자동으로 "로그인 -> 웹소켓 연결" 과정을 시작합니다.
        StartCoroutine(InitialConnectRoutine());
    }

    // ===== Update: 매 프레임(화면이 갱신될 때마다) 실행됩니다 =====
    private void Update()
    {
        // 이번 프레임에 흐른 시간(초)입니다.
        float dt = Time.deltaTime;

        // 연결이 막 열렸다면 (서버가 첫 스냅샷을 보내기 전에 먼저 처리해야 하므로 메시지 처리보다 앞에 둡니다)
        if (connectionJustOpened)
        {
            // 표시를 끕니다. (한 번만 처리하기 위해)
            connectionJustOpened = false;
            // 예측 상태를 처음 상태로 되돌립니다.
            ResetPredictionState();
        }

        // 웹소켓은 아래 줄을 매 프레임 호출해야 받은 메시지를 처리합니다.
        // (WebGL이 아닌 환경에서만 필요하므로 조건부로 넣었습니다.)
#if !UNITY_WEBGL || UNITY_EDITOR
        // 웹소켓이 만들어져 있다면
        if (websocket != null)
        {
            // 서버에서 받은 메시지를 처리하도록 일을 시킵니다. (스냅샷 재조정도 여기서 일어납니다)
            websocket.DispatchMessageQueue();
        }
#endif

        // 상대 캐릭터들을 목표 위치로 부드럽게 움직입니다.
        SmoothMoveOtherPlayers();

        // 연결이 끊겨서 재접속 요청이 들어왔고, 아직 재접속 중이 아니며, 게임을 끝내는 중도 아니라면
        if (reconnectRequested && !isReconnecting && !isQuitting)
        {
            // 재접속 요청 표시를 끕니다. (한 번만 처리하기 위해)
            reconnectRequested = false;
            // 백그라운드에서 재접속을 시작합니다.
            StartCoroutine(ReconnectRoutine());
        }

        // 연결되어 있고 서버가 정해 준 시작 위치를 이미 받았다면
        if (IsConnected && hasSpawn)
        {
            // 키 입력을 읽어 서버로 보내고, 내 캐릭터를 예측 이동시킵니다.
            HandleLocalInput(dt);
        }

        // 내 캐릭터의 화면 위치를 갱신합니다. (논리 위치 + 줄어드는 어긋남)
        SyncMyTransform(dt);
    }

    // ===== [예측] 예측 상태를 처음으로 되돌리는 함수 =====
    // 접속/재접속 직후에 호출합니다. 서버는 새 연결의 입력 번호를 0부터 다시 세기 때문에 클라이언트도 맞춰야 합니다.
    private void ResetPredictionState()
    {
        // 서버가 보낼 첫 스냅샷의 위치로 내 위치를 맞춰야 한다고 표시합니다.
        needSnapToServer = true;
        // 아직 시작 위치를 받지 못한 상태로 되돌립니다. (그동안 입력을 보내지 않습니다)
        hasSpawn = false;
        // 보냈던 입력 기록을 모두 지웁니다.
        history.Clear();
        // 입력 순서 번호를 1부터 다시 시작합니다.
        nextSeq = 1;
        // 마지막으로 보낸 방향을 "정지"로 되돌립니다.
        lastSentDir = Vector2.zero;
        // 정기 전송 시각도 초기화합니다.
        nextSendTime = 0f;
        // 화면상의 어긋남도 없앱니다.
        visualOffset = Vector3.zero;
    }

    // ===== [예측] 키 입력을 읽어서 서버로 보내고, 내 캐릭터를 즉시 움직이는 함수 =====
    private void HandleLocalInput(float dt)
    {
        // 키보드 입력을 읽습니다. 좌우(A/D, 좌/우 방향키)와 앞뒤(W/S, 위/아래 방향키)가 각각 -1, 0, 1 입니다.
        Vector2 sendInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        // [안티치트 테스트] 치트 키가 켜져 있고 Left Shift 를 누르고 있다면
        if (enableCheatTestKeys && Input.GetKey(KeyCode.LeftShift))
        {
            // 입력값을 3배로 부풀려 보냅니다. (서버가 길이를 1로 줄이므로 속도는 그대로여야 정상입니다)
            sendInput *= speedHackMultiplier;
        }

        // 서버가 적용하는 것과 똑같이, 입력 길이가 1을 넘으면 길이를 1로 줄입니다. (내 예측이 서버 계산과 일치하게 하는 핵심)
        Vector2 dir = sendInput;
        // 길이가 1을 넘는다면
        if (dir.sqrMagnitude > 1f)
        {
            // 방향은 유지하고 길이를 정확히 1로 맞춥니다.
            dir = dir.normalized;
        }

        // 지금 방향 키가 눌려 있는지 확인합니다.
        bool hasInput = dir.sqrMagnitude > 0.0001f;

        // 방향 키가 눌려 있다면
        if (hasInput)
        {
            // 마지막으로 보낸 방향과 달라졌는지 확인합니다.
            bool changed = (dir - lastSentDir).sqrMagnitude > 0.0001f;
            // 방향이 바뀌었거나, 정기 전송 시각(0.1초 간격)이 되었다면
            if (changed || Time.time >= nextSendTime)
            {
                // 입력을 서버로 보내고 기록에 남깁니다.
                SendInput(sendInput, dir);
            }
        }
        // 키를 뗐는데 서버는 아직 "움직이는 중"으로 알고 있다면
        else if (lastSentDir.sqrMagnitude > 0.0001f)
        {
            // 정지 입력 (0, 0) 을 딱 한 번 보냅니다.
            SendInput(Vector2.zero, Vector2.zero);
        }

        // 기록이 하나라도 있다면 (가장 최근 입력이 지금 유지 중인 방향입니다)
        if (history.Count > 0)
        {
            // 가장 최근 기록을 가져옵니다.
            InputRecord current = history[history.Count - 1];
            // [클라이언트 예측] 서버 응답을 기다리지 않고, 내 논리 위치를 즉시 이동시킵니다.
            predictedPos = StepPosition(predictedPos, current.dir, dt);
            // 이 방향을 유지한 시간을 늘립니다. (재조정 때 다시 계산하는 데 쓰입니다)
            current.duration += dt;
        }
    }

    // ===== [예측] 위치를 입력 방향으로 일정 시간만큼 이동시킨 결과를 계산하는 함수 =====
    // 서버의 "새 위치 = 현재 위치 + 입력 방향 × 속도 × 시간" 공식과 똑같이 계산하고, 맵 경계 밖으로 나가지 못하게 합니다.
    private Vector3 StepPosition(Vector3 pos, Vector2 dir, float time)
    {
        // 좌우(x) 위치를 이동시키고 맵 경계 안으로 가둡니다.
        pos.x = Mathf.Clamp(pos.x + dir.x * moveSpeed * time, -mapLimit, mapLimit);
        // 앞뒤(z) 위치를 이동시키고 맵 경계 안으로 가둡니다. (높이 y 는 건드리지 않습니다)
        pos.z = Mathf.Clamp(pos.z + dir.y * moveSpeed * time, -mapLimit, mapLimit);
        // 계산된 위치를 돌려줍니다.
        return pos;
    }

    // ===== [예측] 내 캐릭터의 화면 위치를 갱신하는 함수 =====
    private void SyncMyTransform(float dt)
    {
        // 서버가 정해 준 시작 위치를 아직 받지 못했다면 건드리지 않습니다.
        if (!hasSpawn)
        {
            return;
        }

        // 화면상의 어긋남을 시간이 지날수록 0 으로 줄입니다. (재조정이 순간이동처럼 보이지 않게 함)
        visualOffset *= Mathf.Exp(-offsetDecay * dt);
        // 어긋남이 눈에 안 보일 만큼 작아졌다면
        if (visualOffset.sqrMagnitude < 0.000001f)
        {
            // 완전히 0 으로 만듭니다.
            visualOffset = Vector3.zero;
        }

        // 내 캐릭터가 연결되어 있다면
        if (myCharacter != null)
        {
            // 화면 위치 = 논리 위치 + 줄어드는 어긋남 입니다.
            myCharacter.position = predictedPos + visualOffset;
        }
    }

    // ===== 상대 캐릭터를 목표 위치로 부드럽게 움직이는 함수 =====
    private void SmoothMoveOtherPlayers()
    {
        // 이번 프레임에 쓸 보간 비율을 계산합니다. (프레임 속도가 달라도 같은 느낌이 나도록 지수 방식을 씁니다)
        float t = 1f - Mathf.Exp(-otherPlayerLerpSpeed * Time.deltaTime);

        // 화면에 있는 모든 상대 캐릭터를 하나씩 살펴봅니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            // 캐릭터가 이미 파괴되었다면 (씬이 바뀐 경우 등)
            if (pair.Value == null)
            {
                // 건너뜁니다.
                continue;
            }

            // 이 캐릭터의 목표 위치를 찾습니다.
            Vector3 target;
            // 목표 위치가 있다면
            if (targetPositions.TryGetValue(pair.Key, out target))
            {
                // 현재 위치에서 목표 위치 쪽으로 조금 이동합니다.
                pair.Value.transform.position = Vector3.Lerp(pair.Value.transform.position, target, t);
            }
        }
    }

    // ===== 처음 시작할 때의 연결 과정: 로그인 -> 웹소켓 연결 =====
    private IEnumerator InitialConnectRoutine()
    {
        // 로그인 성공 여부를 담을 변수입니다.
        bool loginOk = false;

        // 로그인 과정을 실행하고, 끝나면 결과를 loginOk 에 담습니다.
        yield return LoginOnce(result => loginOk = result);

        // 로그인에 성공했다면
        if (loginOk)
        {
            // 곧바로 실시간 연결(WebSocket)을 시작합니다.
            ConnectWebSocket();
        }
        // 로그인에 실패했다면 (서버가 꺼져 있는 경우 등)
        else
        {
            // 게임을 포기하지 않고 재접속 루틴으로 서버가 켜질 때까지 다시 시도합니다.
            Debug.LogWarning("[로그인 실패] 자동 재시도를 시작합니다.");
            // 재접속 루틴을 시작합니다.
            StartCoroutine(ReconnectRoutine());
        }
    }

    // ===== 로그인 1회 시도 (HTTP) =====
    // onDone: 로그인이 끝났을 때 "성공했나요(true/false)"를 알려 줄 연락 수단입니다.
    private IEnumerator LoginOnce(Action<bool> onDone)
    {
        // 기기 ID가 아직 정해지지 않았다면 (처음 한 번만 만듭니다)
        if (string.IsNullOrEmpty(deviceId))
        {
            // 이 기기의 고유 ID를 가져옵니다.
            deviceId = SystemInfo.deviceUniqueIdentifier;

#if UNITY_EDITOR
            // [멀티 테스트용] 유니티 에디터에서 실행할 때만, 기기 ID 뒤에 무작위 4자리 숫자를 붙입니다.
            deviceId = deviceId + "_" + UnityEngine.Random.Range(1000, 10000);
            // 에디터에서 사용하는 가짜 기기 ID를 Console 창에 남깁니다.
            Debug.Log("[에디터 테스트] 가상 기기 ID = " + deviceId);
#endif
        }

        // 로그인 요청 양식을 만들고 기기 ID를 채웁니다.
        LoginRequest loginReq = new LoginRequest
        {
            DeviceId = deviceId // proto의 device_id 가 C#에서는 DeviceId 가 됩니다.
        };

        // 양식을 전송 가능한 바이너리 데이터로 "포장"(직렬화)합니다.
        byte[] bodyBytes = loginReq.ToByteArray();

        // 서버의 /login 주소로 보낼 HTTP(S) 요청을 만듭니다. (POST 방식)
        using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/login", UnityWebRequest.kHttpVerbPOST))
        {
            // 보낼 데이터(포장한 바이너리)를 요청에 실어 줍니다.
            request.uploadHandler = new UploadHandlerRaw(bodyBytes);
            // 서버가 돌려줄 응답을 받아 둘 그릇을 준비합니다.
            request.downloadHandler = new DownloadHandlerBuffer();
            // "이 데이터는 프로토콜 버퍼입니다"라고 표시합니다. (서버와 같은 표기)
            request.SetRequestHeader("Content-Type", "application/x-protobuf");
            // 서버가 5초 안에 답하지 않으면 실패로 처리합니다. (무한 대기 방지)
            request.timeout = 5;

#if UNITY_EDITOR
            // [보안/개발 전용] 에디터에서 자체 서명 인증서 허용이 켜져 있다면
            if (allowSelfSignedInEditor)
            {
                // 로컬 Caddy 의 자체 서명 인증서를 통과시키는 도우미를 붙입니다.
                request.certificateHandler = new DevAcceptAllCertificates();
                // 요청이 끝나면 도우미도 함께 정리되게 합니다.
                request.disposeCertificateHandlerOnDispose = true;
            }
#endif

            // 요청을 보내고 응답이 올 때까지 기다립니다.
            yield return request.SendWebRequest();

            // [보안] 서버가 401(인증 실패)을 돌려줬다면
            if (request.responseCode == 401)
            {
                // 낡은 토큰을 버립니다.
                sessionToken = "";
                // 인증 실패 표시를 켭니다.
                authFailed = true;
                // 경고를 남깁니다.
                Debug.LogWarning("[보안] 로그인 요청이 401(인증 실패)로 거절되었습니다.");
                // 호출한 쪽에 "실패했어요"라고 알립니다.
                onDone(false);
                // 여기서 코루틴을 끝냅니다.
                yield break;
            }

            // 통신 자체가 실패했다면 (서버가 꺼져 있거나 주소가 틀리거나 인터넷이 끊기거나 인증서 문제인 경우 등)
            if (request.result != UnityWebRequest.Result.Success)
            {
                // 오류 내용을 유니티 Console 창에 남깁니다. (https 인증서 문제라면 여기에 SSL/인증서 관련 문구가 나옵니다)
                Debug.LogWarning("[로그인 실패] 서버 통신 오류: " + request.error);
                // 호출한 쪽에 "실패했어요"라고 알립니다.
                onDone(false);
                // 여기서 코루틴을 끝냅니다.
                yield break;
            }

            // 서버가 돌려준 바이너리 데이터를 꺼냅니다.
            byte[] responseBytes = request.downloadHandler.data;

            // 응답 데이터를 담을 변수를 준비합니다.
            LoginResponse loginRes;
            // 바이너리 데이터를 로그인 응답 양식으로 "개봉"(역직렬화)합니다.
            try
            {
                // 개봉을 시도합니다.
                loginRes = LoginResponse.Parser.ParseFrom(responseBytes);
            }
            // 양식에 맞지 않는 데이터라서 개봉이 실패했다면
            catch (Exception e)
            {
                // 오류 내용을 Console 창에 남깁니다.
                Debug.LogError("[로그인 실패] 응답 해석 오류: " + e.Message);
                // 호출한 쪽에 "실패했어요"라고 알립니다.
                onDone(false);
                // 여기서 코루틴을 끝냅니다.
                yield break;
            }

            // 서버가 "실패"라고 답했거나 토큰을 비워서 보냈다면
            if (!loginRes.Success || string.IsNullOrEmpty(loginRes.SessionToken))
            {
                // 서버가 알려 준 실패 이유를 Console 창에 남깁니다.
                Debug.LogError("[로그인 거절] " + loginRes.Message);
                // 호출한 쪽에 "실패했어요"라고 알립니다.
                onDone(false);
                // 여기서 코루틴을 끝냅니다.
                yield break;
            }

            // 서버가 준 플레이어 번호를 내 번호로 저장합니다.
            MyPlayerId = loginRes.PlayerId;
            // 서버가 준 새 입장 팔찌(세션 토큰)를 메모리에 기억해 둡니다. (이전의 낡은 토큰은 이 순간 덮어써집니다)
            sessionToken = loginRes.SessionToken;
            // [보안] 새 토큰을 받았으니 인증 실패 표시를 끕니다.
            authFailed = false;
            // 로그인 완료 표시를 켭니다.
            IsLoggedIn = true;
            // 성공 기록을 Console 창에 남깁니다. (토큰 전체는 보안상 출력하지 않습니다)
            Debug.Log("[로그인 성공] 내 플레이어 번호 = " + MyPlayerId + " / 새 토큰 수령 완료");
        }

        // 호출한 쪽에 "성공했어요"라고 알립니다.
        onDone(true);
    }

    // ===== 실시간 연결 1회 시도 (WebSocket) =====
    // async: 연결을 기다리는 동안 게임이 멈추지 않게 해 주는 방식의 함수입니다.
    private async void ConnectWebSocket()
    {
        // 이전 연결이 남아 있다면 따로 챙겨 둡니다.
        WebSocket oldSocket = websocket;
        // 이전 연결 참조를 비웁니다. (이전 연결의 OnClose 가 재접속을 일으키지 않게 하기 위함)
        websocket = null;
        // 이전 연결이 있었다면
        if (oldSocket != null)
        {
            // 조용히 닫아서 정리합니다.
            CloseQuietly(oldSocket);
        }

        // 이번 시도의 "닫힘" 표시를 초기화합니다.
        socketClosedFlag = false;
        // [보안] 이번 시도의 "인증 실패" 표시도 초기화합니다. (이번 시도 결과만 보기 위함)
        authFailed = false;

        // 이번에 만들 웹소켓 통로입니다.
        WebSocket socket;

#if UNITY_WEBGL && !UNITY_EDITOR
        // [WebGL 빌드 전용] 브라우저는 웹소켓에 헤더를 붙일 수 없어서, 서버의 보조 방식(?token=)으로 보냅니다.
        // (서버의 allowQueryToken 이 true 일 때만 동작합니다)
        string urlWithToken = wsUrl + "?token=" + UnityWebRequest.EscapeURL(sessionToken);
        // 토큰이 붙은 주소로 웹소켓을 만듭니다.
        socket = new WebSocket(urlWithToken);
#else
        // [보안] 토큰을 주소가 아니라 HTTP 헤더(Authorization: Bearer 토큰)에 숨겨서 보냅니다. (주소/로그에 토큰이 남지 않습니다)
        Dictionary<string, string> headers = new Dictionary<string, string>();
        // "Authorization" 칸에 "Bearer " + 토큰 을 적습니다.
        headers["Authorization"] = "Bearer " + sessionToken;
        // 헤더를 실은 상태로 웹소켓 통로를 만듭니다. (한 번 닫힌 통로는 재사용할 수 없어서 매번 새로 만듭니다)
        socket = new WebSocket(wsUrl, headers);
#endif

        // 새 통로를 현재 사용 중인 통로로 등록합니다.
        websocket = socket;

        // 연결이 성공적으로 열렸을 때 실행할 내용입니다.
        socket.OnOpen += () =>
        {
            // 연결 성공을 Console 창에 남깁니다.
            Debug.Log("[WebSocket] 서버 인증 통과 및 실시간 연결 성공!");
            // "예측 상태를 초기화하고 서버가 알려 줄 시작 위치를 기다려야 한다"고 표시합니다. (실제 처리는 Update 에서 합니다)
            connectionJustOpened = true;
            // 연결 성공을 다른 스크립트에 알립니다.
            OnConnected?.Invoke();
        };

        // 오류가 났을 때 실행할 내용입니다. (토큰이 틀리거나 만료되어 서버가 차단한 경우도 여기로 옵니다)
        socket.OnError += (errorMsg) =>
        {
            // 오류 내용을 Console 창에 남깁니다.
            Debug.LogWarning("[WebSocket] 오류: " + errorMsg);

            // [보안] 오류 문구에 401 또는 Unauthorized 가 들어 있다면 (서버가 인증 실패로 거절한 경우)
            if (errorMsg != null && (errorMsg.Contains("401") || errorMsg.IndexOf("Unauthorized", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                // 이번 통로가 현재 통로라면
                if (socket == websocket)
                {
                    // 인증 실패 표시를 켭니다. (재접속 루틴이 보고 즉시 재로그인합니다)
                    authFailed = true;
                    // 경고를 남깁니다.
                    Debug.LogWarning("[보안] 서버가 토큰을 거절했습니다(401). 새 토큰을 받아 다시 연결합니다.");
                }
            }
        };

        // 연결이 닫혔을 때 실행할 내용입니다. (지하철 터널 등으로 끊긴 경우도 여기로 옵니다)
        socket.OnClose += (closeCode) =>
        {
            // 이미 새 통로로 교체된 "옛 통로"의 종료 알림이라면 무시합니다.
            if (socket != websocket)
            {
                // 여기서 끝냅니다.
                return;
            }

            // 이번 통로가 닫혔다고 표시합니다. (재접속 루틴이 실패를 알아채는 용도)
            socketClosedFlag = true;
            // 연결 종료를 Console 창에 남깁니다.
            Debug.Log("[WebSocket] 연결 종료 (코드: " + closeCode + ")");

            // 재접속 중이 아니고 게임을 끝내는 중도 아니라면
            if (!isReconnecting && !isQuitting)
            {
                // "재접속이 필요하다"고 표시만 켭니다. (실제 시작은 메인 스레드인 Update 에서 합니다)
                reconnectRequested = true;
            }
        };

        // 서버에서 메시지가 도착했을 때 실행할 내용입니다.
        socket.OnMessage += (bytes) =>
        {
            // 도착한 데이터를 처리하는 함수로 넘깁니다.
            HandleServerMessage(bytes);
        };

        // 연결을 시도합니다. 연결이 유지되는 동안은 여기서 계속 기다리고, 연결이 끝나면 아래로 내려갑니다.
        try
        {
            // 서버에 연결을 시도합니다.
            await socket.Connect();
        }
        // 연결 시도 중 예외가 터졌다면
        catch (Exception e)
        {
            // 오류를 Console 창에 남깁니다.
            Debug.LogWarning("[WebSocket] 연결 시도 실패: " + e.Message);
            // 이번 통로가 현재 통로라면
            if (socket == websocket)
            {
                // 실패했다고 표시합니다.
                socketClosedFlag = true;
                // 재접속 중이 아니고 게임을 끝내는 중도 아니라면
                if (!isReconnecting && !isQuitting)
                {
                    // 재접속이 필요하다고 표시합니다.
                    reconnectRequested = true;
                }
            }
        }
    }

    // ===== 옛 웹소켓을 조용히 닫는 도우미 =====
    private async void CloseQuietly(WebSocket socket)
    {
        // 닫는 도중 오류가 나도 게임에 영향이 없도록 감쌉니다.
        try
        {
            // 연결을 닫습니다.
            await socket.Close();
        }
        // 이미 닫혀 있는 등의 오류는
        catch (Exception)
        {
            // 무시합니다.
        }
    }

    // ===== [보안] 웹소켓 연결을 1번 시도하고, 열릴 때까지(또는 실패/시간초과까지) 기다리는 도우미 =====
    // onDone: 연결에 성공했는지(true/false)를 알려 줄 연락 수단입니다.
    private IEnumerator TryConnectOnce(Action<bool> onDone)
    {
        // 현재 저장된 토큰으로 웹소켓 연결을 시도합니다.
        ConnectWebSocket();

        // 이번 시도에서 기다린 시간을 기록할 변수입니다.
        float waited = 0f;
        // 연결이 열리거나, 닫혀 버리거나, 제한 시간이 지날 때까지 매 프레임 확인하며 기다립니다.
        while (waited < connectTimeout && !IsConnected && !socketClosedFlag)
        {
            // 지난 프레임만큼 기다린 시간을 더합니다.
            waited += Time.unscaledDeltaTime;
            // 다음 프레임까지 쉽니다.
            yield return null;
        }

        // 연결이 열렸는지 결과를 알려 줍니다.
        onDone(IsConnected);
    }

    // ===== 자동 재접속 루틴 (끊김 대응의 핵심) =====
    // 연결이 끊겼을 때 유저를 게임에서 내보내지 않고, 백그라운드에서 다시 붙을 때까지 시도합니다.
    // [보안] 서버가 토큰을 거절(401)하면 낡은 토큰을 버리고 "즉시" 재로그인해서 새 토큰으로 바로 다시 연결합니다.
    private IEnumerator ReconnectRoutine()
    {
        // "재접속 진행 중" 표시를 켭니다. (중복 시작 방지)
        isReconnecting = true;
        // 재접속 시작을 다른 스크립트에 알립니다. ("재접속 중..." 화면 표시용)
        OnReconnecting?.Invoke();
        // 재접속 시작을 Console 창에 남깁니다.
        Debug.Log("[재접속] 연결이 끊겨 자동 재접속을 시작합니다.");

        // 최대 시도 횟수만큼 반복합니다.
        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++)
        {
            // 대기 시간을 계산합니다. 1배, 2배, 4배, 8배... 로 늘어나되 상한을 넘지 않습니다.
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay);
            // 몇 번째 시도인지 Console 창에 남깁니다.
            Debug.Log("[재접속] " + attempt + "/" + maxReconnectAttempts + "번째 시도 (" + delay + "초 후)");

            // 정해진 시간만큼 기다립니다. (게임 일시정지 상태에서도 흐르는 현실 시간 기준)
            yield return new WaitForSecondsRealtime(delay);

            // 기다리는 사이 게임이 종료되었다면
            if (isQuitting)
            {
                // 재접속 표시를 끄고
                isReconnecting = false;
                // 루틴을 끝냅니다.
                yield break;
            }

            // 로그인이 필요한지 판단합니다. 아래 중 하나라도 해당하면 먼저 새로 로그인합니다.
            //  1) 아직 로그인한 적이 없음 / 2) 토큰이 비어 있음 / 3) 직전에 서버가 토큰을 거절함(401) / 4) 정해진 횟수마다 한 번
            bool needLogin = !IsLoggedIn
                             || string.IsNullOrEmpty(sessionToken)
                             || authFailed
                             || (attempt > 1 && attempt % reLoginEvery == 0);
            // 로그인이 필요하다면
            if (needLogin)
            {
                // [보안] 낡은 토큰을 먼저 버립니다. (실패해도 낡은 토큰으로 다시 시도하지 않게 하기 위함)
                sessionToken = "";
                // 로그인 성공 여부를 담을 변수입니다.
                bool loginOk = false;
                // 로그인을 시도하고 결과를 기다립니다.
                yield return LoginOnce(result => loginOk = result);
                // 로그인에 실패했다면 (아직 서버/인터넷이 복구되지 않은 상태)
                if (!loginOk)
                {
                    // 이번 시도는 건너뛰고 다음 시도로 넘어갑니다.
                    continue;
                }
            }

            // 새(또는 유효한) 토큰으로 웹소켓 연결을 시도하고 결과를 기다립니다.
            bool connected = false;
            // 연결을 1번 시도합니다.
            yield return TryConnectOnce(result => connected = result);

            // 연결에 실패했는데, 이유가 "서버가 토큰을 거절(401)"이었다면
            if (!connected && authFailed)
            {
                // 대기 시간 없이 곧바로 새 토큰을 받아 오기 위해, 낡은 토큰을 버립니다.
                sessionToken = "";
                // 경고를 남깁니다.
                Debug.LogWarning("[재접속] 토큰이 거절되어 즉시 재로그인 후 다시 연결합니다.");
                // 로그인 성공 여부를 담을 변수입니다.
                bool reLoginOk = false;
                // 즉시 재로그인합니다.
                yield return LoginOnce(result => reLoginOk = result);
                // 재로그인에 성공했다면
                if (reLoginOk)
                {
                    // 새 토큰으로 곧바로 한 번 더 연결을 시도합니다.
                    yield return TryConnectOnce(result => connected = result);
                }
            }

            // 연결에 성공했다면
            if (connected)
            {
                // 성공 기록을 Console 창에 남깁니다.
                Debug.Log("[재접속] 성공! 다시 실시간 연결되었습니다.");
                // 재접속 진행 표시를 끕니다.
                isReconnecting = false;
                // 루틴을 끝냅니다.
                yield break;
            }

            // 연결이 아직 열리지 못했다면 다음 시도로 넘어갑니다.
            Debug.LogWarning("[재접속] " + attempt + "번째 시도 실패");
        }

        // 모든 시도에 실패했다면 포기합니다.
        isReconnecting = false;
        // 포기 사실을 Console 창에 남깁니다.
        Debug.LogError("[재접속] 모든 시도에 실패했습니다. 네트워크 상태를 확인해 주세요.");
        // 포기 사실을 다른 스크립트에 알립니다. ("연결 실패 팝업"을 띄우는 데 쓰세요)
        OnConnectionFailed?.Invoke();
    }

    // ===== 포기한 뒤 유저가 "다시 시도" 버튼을 눌렀을 때 호출하는 함수 =====
    public void RetryNow()
    {
        // 이미 재접속 중이거나 연결되어 있다면 할 일이 없습니다.
        if (isReconnecting || IsConnected)
        {
            // 여기서 끝냅니다.
            return;
        }

        // 재접속 루틴을 새로 시작합니다.
        StartCoroutine(ReconnectRoutine());
    }

    // ===== 모바일 앱이 백그라운드로 갔다가 돌아왔을 때 실행됩니다 =====
    // paused 가 true 면 앱을 내린 것이고, false 면 다시 앱으로 돌아온 것입니다.
    private void OnApplicationPause(bool paused)
    {
        // 앱으로 돌아왔고, 로그인한 적이 있으며, 연결이 끊겨 있고, 재접속 중도 아니라면
        if (!paused && IsLoggedIn && !IsConnected && !isReconnecting && !isQuitting)
        {
            // 재접속이 필요하다고 표시합니다. (실제 시작은 Update 에서 합니다. 오래 내려놨다면 토큰이 만료됐을 수 있고, 그 경우 자동으로 재로그인합니다)
            reconnectRequested = true;
        }
    }

    // ===== 서버에서 받은 패킷 처리 (ServerMessage 포장지를 열어서 종류별로 나눕니다) =====
    private void HandleServerMessage(byte[] bytes)
    {
        // 개봉한 결과를 담을 변수를 준비합니다.
        ServerMessage msg;
        // 바이너리 데이터를 서버 패킷 포장지로 "개봉"합니다.
        try
        {
            // 개봉을 시도합니다.
            msg = ServerMessage.Parser.ParseFrom(bytes);
        }
        // 양식에 맞지 않는 데이터라서 실패했다면
        catch (Exception e)
        {
            // 오류를 Console 창에 남기고
            Debug.LogWarning("[WebSocket] 서버 패킷 해석 실패: " + e.Message);
            // 이 메시지는 무시합니다.
            return;
        }

        // 포장지 안에 어떤 종류가 들어 있는지에 따라 처리를 나눕니다.
        switch (msg.PayloadCase)
        {
            // 방 전체 위치 목록(스냅샷)이 들어 있다면
            case ServerMessage.PayloadOneofCase.Snapshot:
                // 스냅샷 처리 함수로 넘깁니다.
                HandleSnapshot(msg.Snapshot);
                // 이 종류의 처리를 마칩니다.
                break;

            // 새 플레이어 입장 알림이 들어 있다면
            case ServerMessage.PayloadOneofCase.Enter:
                // 입장 알림 처리 함수로 넘깁니다.
                HandleEnter(msg.Enter);
                // 이 종류의 처리를 마칩니다.
                break;

            // 플레이어 퇴장 알림이 들어 있다면
            case ServerMessage.PayloadOneofCase.Leave:
                // 퇴장한 플레이어의 캐릭터를 삭제합니다.
                RemoveOtherPlayer(msg.Leave.PlayerId);
                // 이 종류의 처리를 마칩니다.
                break;

            // 서버의 위치 강제 보정 명령이 들어 있다면 (구버전 호환용)
            case ServerMessage.PayloadOneofCase.Correction:
                // 위치 보정 처리 함수로 넘깁니다.
                HandleCorrection(msg.Correction);
                // 이 종류의 처리를 마칩니다.
                break;

            // 아무것도 들어 있지 않거나 모르는 종류라면
            default:
                // 무시합니다.
                break;
        }
    }

    // ===== 위치 보정 처리 (구버전 호환용): 서버가 지정한 좌표로 내 캐릭터를 즉시 이동시킵니다 =====
    private void HandleCorrection(PositionCorrection correction)
    {
        // 서버가 좌표를 비워서 보냈다면
        if (correction.Position == null)
        {
            // 이동시킬 곳을 알 수 없으니 무시합니다.
            return;
        }

        // 패킷 좌표를 유니티가 쓰는 Vector3 로 바꿉니다.
        Vector3 correctedPos = new Vector3(correction.Position.X, correction.Position.Y, correction.Position.Z);

        // 내 논리 위치를 서버가 정해 준 좌표로 즉시 바꿉니다.
        predictedPos = correctedPos;
        // 화면상의 어긋남을 없앱니다.
        visualOffset = Vector3.zero;
        // 이전 입력 기록은 더 이상 의미가 없으므로 지웁니다.
        history.Clear();

        // 경고 로그를 Console 창에 남깁니다.
        Debug.LogWarning("[안티치트] 서버에 의해 위치가 보정되었습니다 -> " + correctedPos);
        // 이 신호를 기다리는 다른 스크립트에게 "위치가 보정되었어요"라고 알려 줍니다.
        OnPositionCorrected?.Invoke(correctedPos);
    }

    // ===== 방 스냅샷 처리: 내 위치는 재조정하고, 상대 위치는 화면에 반영합니다 =====
    private void HandleSnapshot(RoomSnapshot snapshot)
    {
        // 이번 스냅샷에 들어 있는 상대 플레이어 번호들을 적어 둘 집합입니다.
        HashSet<long> idsInSnapshot = new HashSet<long>();

        // 스냅샷에 담긴 플레이어를 한 명씩 살펴봅니다.
        foreach (PlayerState p in snapshot.Players)
        {
            // 위치 정보가 비어 있다면
            if (p.Position == null)
            {
                // 건너뜁니다.
                continue;
            }

            // 패킷 좌표를 유니티가 쓰는 Vector3 로 바꿉니다.
            Vector3 pos = new Vector3(p.Position.X, p.Position.Y, p.Position.Z);

            // 나 자신이라면
            if (p.PlayerId == MyPlayerId)
            {
                // 서버가 확정한 내 위치와 마지막 처리 입력 번호로 재조정합니다.
                ReconcileWithServer(pos, p.LastProcessedSeq);
                // 내 캐릭터는 상대 캐릭터 처리를 하지 않으므로 다음 사람으로 넘어갑니다.
                continue;
            }

            // 이 상대 플레이어를 "명단에 있음"으로 적어 둡니다.
            idsInSnapshot.Add(p.PlayerId);

            // 이 상대의 캐릭터가 화면에 이미 있는지 찾아봅니다.
            GameObject existing;
            bool found = otherPlayers.TryGetValue(p.PlayerId, out existing) && existing != null;

            // 화면에 없다면
            if (!found)
            {
                // 새로 만듭니다. (만들 때 바로 그 위치에 놓습니다)
                SpawnOtherPlayer(p.PlayerId, pos);
            }
            // 이미 있다면
            else
            {
                // 목표 위치만 갱신합니다. (실제 이동은 Update 에서 부드럽게 따라갑니다)
                targetPositions[p.PlayerId] = pos;
            }

            // 이 신호를 기다리는 다른 스크립트에게 "상대가 움직였어요"라고 알려 줍니다.
            OnOtherPlayerMoved?.Invoke(p.PlayerId, pos);
        }

        // 스냅샷 명단에 없는데 화면에는 남아 있는 캐릭터를 찾아 삭제할 목록입니다.
        List<long> toRemove = new List<long>();
        // 화면에 있는 모든 상대 캐릭터를 살펴봅니다.
        foreach (long id in otherPlayers.Keys)
        {
            // 이번 스냅샷 명단에 없다면
            if (!idsInSnapshot.Contains(id))
            {
                // 삭제 목록에 넣습니다.
                toRemove.Add(id);
            }
        }

        // 삭제 목록의 캐릭터들을 하나씩 지웁니다. (반복 중에 사전을 직접 고치면 오류가 나서 따로 모아 둔 뒤 지웁니다)
        foreach (long id in toRemove)
        {
            // 캐릭터를 삭제합니다.
            RemoveOtherPlayer(id);
        }
    }

    // ===== [서버 재조정] 서버가 확정한 내 위치와 내 예측을 대조해서, 틀렸을 때만 고치는 함수 =====
    // serverPos: 서버가 계산한 내 위치 / lastProcessedSeq: 서버가 마지막으로 반영한 내 입력 번호
    private void ReconcileWithServer(Vector3 serverPos, uint lastProcessedSeq)
    {
        // [시작 위치 맞추기] 접속/재접속 직후 첫 스냅샷이라면 서버 위치를 그대로 내 위치로 삼습니다.
        if (needSnapToServer)
        {
            // 내 논리 위치를 서버가 정해 준 위치로 정합니다.
            predictedPos = serverPos;
            // 화면상의 어긋남을 없앱니다.
            visualOffset = Vector3.zero;
            // 이전 입력 기록을 지웁니다.
            history.Clear();
            // 이제 서버 위치를 받았으니 맞출 필요가 없다고 표시합니다.
            needSnapToServer = false;
            // 서버가 정해 준 시작 위치를 받았으므로 입력을 보내도 된다고 표시합니다.
            hasSpawn = true;
            // 결과를 Console 창에 남깁니다.
            Debug.Log("[서버 위치 동기화] 서버가 정해 준 내 위치 = " + serverPos);
            // 여기서 끝냅니다.
            return;
        }

        // 서버 위치에서 높이를 뺀 평면(x, z) 위치를 따로 준비합니다. (높이는 내 예측값을 그대로 둡니다)
        Vector3 serverFlat = new Vector3(serverPos.x, predictedPos.y, serverPos.z);

        // ---------- 경우 A: 서버가 내 입력을 하나 이상 처리한 상태 (번호가 0보다 큼) ----------
        if (lastProcessedSeq > 0)
        {
            // 기록에서 서버가 "마지막으로 처리했다"고 알려 준 번호의 위치를 찾습니다.
            int idx = -1;
            // 기록을 처음부터 훑어봅니다.
            for (int i = 0; i < history.Count; i++)
            {
                // 번호가 같은 기록을 찾았다면
                if (history[i].seq == lastProcessedSeq)
                {
                    // 위치를 적어 두고
                    idx = i;
                    // 찾기를 끝냅니다.
                    break;
                }
            }

            // 기록에 그 번호가 없다면 (재접속 등으로 기록이 지워진 경우)
            if (idx < 0)
            {
                // 비교할 근거가 없으므로, 오차가 아주 클 때만 서버 위치로 즉시 이동합니다.
                if (FlatDistance(serverFlat, predictedPos) > hardSnapDistance)
                {
                    // 논리 위치를 서버 위치로 바꿉니다.
                    predictedPos = serverFlat;
                    // 화면상의 어긋남을 없앱니다.
                    visualOffset = Vector3.zero;
                    // 의미 없어진 기록을 지웁니다.
                    history.Clear();
                }
                // 여기서 끝냅니다.
                return;
            }

            // 서버가 이미 처리한 옛 기록(이 번호보다 앞선 것)은 더 필요 없으니 지웁니다. (큐 정리)
            if (idx > 0)
            {
                // 0번부터 idx 개를 지웁니다.
                history.RemoveRange(0, idx);
            }

            // 이제 0번 기록이 "서버가 마지막으로 처리한 입력"입니다.
            InputRecord rec = history[0];
            // 이 입력 구간에서 내가 움직인 방향(3D)입니다.
            Vector3 dir3 = new Vector3(rec.dir.x, 0f, rec.dir.y);
            // 서버 위치가 이 구간 경로 위의 "몇 초 지점"인지 구할 변수입니다.
            float along = 0f;

            // 이 구간에서 움직이고 있었다면
            if (dir3.sqrMagnitude > 0.0001f)
            {
                // 출발점에서 서버 위치까지의 거리를 경로 방향으로 투영해서, 경로 위의 시간 지점으로 환산합니다.
                along = Vector3.Dot(serverFlat - rec.startPos, dir3) / (moveSpeed * dir3.sqrMagnitude);
                // 경로 범위(0 ~ 유지 시간 + 서버 틱 여유분) 안으로 가둡니다.
                along = Mathf.Clamp(along, 0f, rec.duration + tickSlack);
            }

            // 경로 위에서 서버 위치와 가장 가까운 점입니다. (서버가 정상이라면 서버 위치가 여기에 있어야 합니다)
            Vector3 closest = StepWithoutClamp(rec.startPos, dir3, along);
            // 서버 위치와 그 점 사이의 거리 = 예측 오차입니다.
            float error = FlatDistance(serverFlat, closest);

            // 오차가 허용 범위 안이라면 예측이 맞은 것이므로 아무것도 하지 않습니다. (떨림 방지의 핵심)
            if (error <= reconcileTolerance)
            {
                // 여기서 끝냅니다.
                return;
            }

            // ----- 예측이 틀렸으므로 재조정(Reconciliation)과 재적용(Replay)을 합니다 -----
            // 서버 위치에서 이 구간에 "아직 반영되지 않은 남은 시간"만큼 더 이동시킵니다. (실제 경과 시간 범위 안에서)
            float usedTime = Mathf.Min(along, rec.duration);
            // 남은 시간을 계산합니다.
            float remain = Mathf.Max(0f, rec.duration - usedTime);
            // 서버 위치에서 시작해 남은 시간만큼 이동한 위치입니다.
            Vector3 replayPos = StepPosition(serverFlat, rec.dir, remain);
            // 이 구간의 출발점을 "서버 위치에서 거꾸로 계산한 값"으로 고쳐 둡니다. (다음 스냅샷 대조에 쓰입니다)
            rec.startPos = StepWithoutClamp(serverFlat, dir3, -usedTime);

            // 서버가 아직 처리하지 못한 이후 입력들을 순서대로 다시 적용합니다. (Replay)
            for (int i = 1; i < history.Count; i++)
            {
                // 이 입력 구간의 출발점을 다시 계산된 위치로 바꿉니다.
                history[i].startPos = replayPos;
                // 이 입력을 유지한 시간만큼 다시 이동시킵니다.
                replayPos = StepPosition(replayPos, history[i].dir, history[i].duration);
            }

            // 재조정 결과를 내 논리 위치에 적용합니다.
            ApplyReconciledPosition(replayPos, error);
            // 재조정이 일어났음을 Console 창에 남깁니다. (자주 보이면 서버/클라이언트 속도 설정이 다른 것입니다)
            Debug.LogWarning("[재조정] 예측 오차 " + error.ToString("F2") + "칸 -> 서버 기준으로 다시 맞춥니다.");
            // 여기서 끝냅니다.
            return;
        }

        // ---------- 경우 B: 서버가 아직 내 입력을 하나도 처리하지 않은 상태 (번호가 0) ----------
        // 보낸 입력이 있다면 서버는 아직 제자리(첫 입력의 출발점)에 있어야 합니다.
        if (history.Count > 0)
        {
            // 서버 위치와 첫 입력의 출발점 사이의 오차를 구합니다.
            float errorB = FlatDistance(serverFlat, history[0].startPos);
            // 오차가 허용 범위를 넘었다면
            if (errorB > reconcileTolerance)
            {
                // 서버 위치에서 시작해 보낸 입력을 모두 다시 적용합니다.
                Vector3 replayPos = serverFlat;
                // 기록을 순서대로 훑습니다.
                for (int i = 0; i < history.Count; i++)
                {
                    // 이 입력 구간의 출발점을 다시 계산된 위치로 바꿉니다.
                    history[i].startPos = replayPos;
                    // 이 입력을 유지한 시간만큼 이동시킵니다.
                    replayPos = StepPosition(replayPos, history[i].dir, history[i].duration);
                }
                // 재조정 결과를 내 논리 위치에 적용합니다.
                ApplyReconciledPosition(replayPos, errorB);
            }
        }
        // 보낸 입력이 없다면 내 위치는 서버 위치와 같아야 합니다.
        else if (FlatDistance(serverFlat, predictedPos) > reconcileTolerance)
        {
            // 서버 위치를 그대로 받아들입니다.
            ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos));
        }
    }

    // ===== [서버 재조정] 재조정된 위치를 내 논리 위치에 적용하는 함수 =====
    // newPos: 새로 계산된 위치 / error: 서버와의 오차(칸)
    private void ApplyReconciledPosition(Vector3 newPos, float error)
    {
        // 바뀌기 전의 논리 위치를 기억해 둡니다.
        Vector3 oldPos = predictedPos;
        // 논리 위치를 새 위치로 바꿉니다. (높이는 그대로 둡니다)
        predictedPos = new Vector3(newPos.x, oldPos.y, newPos.z);

        // 오차가 아주 크다면
        if (error > hardSnapDistance)
        {
            // 부드럽게 맞추지 않고 즉시 이동합니다.
            visualOffset = Vector3.zero;
        }
        // 오차가 크지 않다면
        else
        {
            // 화면은 예전 위치에 머물러 있다가 서서히 새 위치로 이동하도록, 차이만큼을 어긋남으로 남깁니다.
            visualOffset += oldPos - predictedPos;
        }
    }

    // ===== 두 위치의 평면(x, z) 거리를 구하는 도우미 =====
    private float FlatDistance(Vector3 a, Vector3 b)
    {
        // x 차이와 z 차이로 피타고라스 공식을 적용합니다. (높이는 무시합니다)
        return new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }

    // ===== 맵 경계를 적용하지 않고 직선으로 이동시킨 위치를 구하는 도우미 =====
    // 서버 위치가 경로 위에 있는지 "수학적으로" 비교할 때 씁니다. (time 이 음수면 뒤로 거슬러 갑니다)
    private Vector3 StepWithoutClamp(Vector3 pos, Vector3 dir3, float time)
    {
        // 위치 + 방향 × 속도 × 시간 을 그대로 계산해서 돌려줍니다.
        return pos + dir3 * (moveSpeed * time);
    }

    // ===== 입장 알림 처리: 새로 들어온 사람의 캐릭터를 만듭니다 =====
    private void HandleEnter(PlayerEnter enter)
    {
        // 나 자신의 입장 알림이라면
        if (enter.PlayerId == MyPlayerId)
        {
            // 무시합니다. (내 위치는 스냅샷으로 받습니다)
            return;
        }

        // 이미 화면에 있는 캐릭터인지 확인합니다.
        GameObject existing;
        // 이미 있다면
        if (otherPlayers.TryGetValue(enter.PlayerId, out existing) && existing != null)
        {
            // 중복 생성하지 않습니다.
            return;
        }

        // 입장 위치를 정합니다. (위치 정보가 없으면 원점)
        Vector3 pos = enter.Position == null
            ? Vector3.zero
            : new Vector3(enter.Position.X, enter.Position.Y, enter.Position.Z);

        // 캐릭터를 새로 만듭니다.
        SpawnOtherPlayer(enter.PlayerId, pos);
    }

    // ===== 상대 캐릭터 생성 =====
    private GameObject SpawnOtherPlayer(long playerId, Vector3 pos)
    {
        // 만들어질 캐릭터를 담을 변수입니다.
        GameObject obj;

        // 프리팹(캐릭터 원본)이 Inspector 에 연결되어 있다면
        if (otherPlayerPrefab != null)
        {
            // 원본을 복제해서 해당 위치에 만듭니다. (Instantiate = 복제 생성)
            obj = Instantiate(otherPlayerPrefab, pos, Quaternion.identity);
        }
        // 프리팹이 없다면
        else
        {
            // 테스트용으로 기본 큐브를 만듭니다.
            obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            // 해당 위치에 놓습니다.
            obj.transform.position = pos;
            // 큐브에 붙어 있는 그리기 도구를 가져옵니다.
            Renderer rend = obj.GetComponent<Renderer>();
            // 그리기 도구가 있다면
            if (rend != null)
            {
                // 상대방이라는 것을 알 수 있게 빨간색으로 칠합니다.
                rend.material.color = Color.red;
            }
        }

        // 하이어라키 창에서 알아보기 쉽게 이름을 붙입니다.
        obj.name = "OtherPlayer_" + playerId;
        // 상대 캐릭터 목록에 등록합니다.
        otherPlayers[playerId] = obj;
        // 목표 위치도 현재 위치로 시작합니다.
        targetPositions[playerId] = pos;
        // 생성 기록을 Console 창에 남깁니다.
        Debug.Log("[상대 입장] 플레이어 " + playerId + " 캐릭터를 생성했습니다. 위치 = " + pos);
        // 다른 스크립트에게 "새 캐릭터가 생겼어요"라고 알립니다.
        OnOtherPlayerEntered?.Invoke(playerId);
        // 만들어진 캐릭터를 돌려줍니다.
        return obj;
    }

    // ===== 상대 캐릭터 삭제 =====
    private void RemoveOtherPlayer(long playerId)
    {
        // 목록에서 이 캐릭터를 찾습니다.
        GameObject obj;
        // 목록에 있다면
        if (otherPlayers.TryGetValue(playerId, out obj))
        {
            // 오브젝트가 아직 살아 있다면
            if (obj != null)
            {
                // 화면에서 완전히 삭제합니다.
                Destroy(obj);
            }

            // 목록에서도 지웁니다.
            otherPlayers.Remove(playerId);
            // 목표 위치 기록도 지웁니다.
            targetPositions.Remove(playerId);
            // 삭제 기록을 Console 창에 남깁니다.
            Debug.Log("[상대 퇴장] 플레이어 " + playerId + " 캐릭터를 삭제했습니다.");
            // 다른 스크립트에게 "캐릭터가 사라졌어요"라고 알립니다.
            OnOtherPlayerLeft?.Invoke(playerId);
        }
    }

    // ===== [입력 전송] 입력을 기록(큐)에 남기고 서버로 보내는 함수 =====
    // rawInput: 서버에 실제로 보낼 입력값 / dir: 정규화된 방향(내 예측에 쓰는 값)
    private void SendInput(Vector2 rawInput, Vector2 dir)
    {
        // 입력 순서 번호가 한 바퀴 돌아 0 이 되면 (서버는 0 을 무시합니다) 1 로 건너뜁니다.
        if (nextSeq == 0)
        {
            nextSeq = 1;
        }

        // 이번 입력의 순서 번호를 정하고, 다음 번호를 1 올립니다.
        uint seq = nextSeq++;

        // 입력 기록 1개를 만듭니다. (출발점은 지금 내 논리 위치입니다)
        InputRecord rec = new InputRecord
        {
            seq = seq,                 // 입력 순서 번호입니다.
            dir = dir,                 // 정규화된 방향입니다.
            startPos = predictedPos,   // 이 구간의 출발 위치입니다.
            duration = 0f              // 아직 유지한 시간이 없습니다. (매 프레임 늘어납니다)
        };
        // 기록(큐)의 맨 뒤에 추가합니다.
        history.Add(rec);
        // 기록이 너무 많이 쌓였다면
        if (history.Count > maxHistory)
        {
            // 가장 오래된 기록을 버립니다.
            history.RemoveAt(0);
        }

        // 마지막으로 보낸 방향을 기억합니다.
        lastSentDir = dir;
        // 다음 정기 전송 시각을 정합니다. (지금부터 sendInterval 초 뒤)
        nextSendTime = Time.time + sendInterval;

        // 서버에 보낼 입력 양식을 만들고 내용을 채웁니다. (좌표는 보내지 않습니다)
        PlayerInput input = new PlayerInput
        {
            InputX = rawInput.x,       // 좌우 입력입니다.
            InputZ = rawInput.y,       // 앞뒤 입력입니다.
            SequenceId = seq           // 입력 순서 번호입니다.
        };

        // 양식을 전송 가능한 바이너리 데이터로 "포장"(직렬화)합니다.
        byte[] data = input.ToByteArray();
        // 웹소켓으로 서버에 보냅니다.
        SendBytes(data);
    }

    // ===== 바이너리 데이터를 웹소켓으로 보내는 도우미 =====
    private async void SendBytes(byte[] data)
    {
        // 보내는 순간의 통로를 따로 챙겨 둡니다. (보내는 도중 통로가 바뀌는 것에 대비)
        WebSocket socket = websocket;
        // 통로가 없거나 열려 있지 않다면
        if (socket == null || socket.State != WebSocketState.Open)
        {
            // 보낼 수 없으니 끝냅니다.
            return;
        }

        // 전송 도중 연결이 끊겨도 게임이 멈추지 않도록 감쌉니다.
        try
        {
            // 포장한 데이터를 웹소켓으로 서버에 보냅니다. (바이너리 형태)
            await socket.Send(data);
        }
        // 전송 중 오류가 났다면
        catch (Exception e)
        {
            // 경고를 남깁니다. (끊김이 확인되면 OnClose 가 재접속을 시작합니다)
            Debug.LogWarning("[입력 전송 실패] " + e.Message);
        }
    }

    // ===== 게임이 완전히 종료될 때 실행됩니다 =====
    private void OnApplicationQuit()
    {
        // 종료 중이라고 표시해서 재접속이 시작되지 않게 합니다.
        isQuitting = true;
    }

    // ===== OnDestroy: 이 오브젝트가 사라질 때(게임 종료 등) 실행됩니다 =====
    private async void OnDestroy()
    {
        // 종료 중이라고 표시해서 재접속이 시작되지 않게 합니다.
        isQuitting = true;

        // 웹소켓이 만들어져 있다면
        if (websocket != null)
        {
            // 닫는 도중 오류가 나도 무시하도록 감쌉니다.
            try
            {
                // 서버와의 연결을 정상 종료 코드로 깔끔하게 닫습니다. (서버는 이 사람을 유예 없이 즉시 퇴장 처리합니다)
                await websocket.Close();
            }
            // 오류가 나더라도
            catch (Exception)
            {
                // 종료 중이므로 무시합니다.
            }
        }
    }
}