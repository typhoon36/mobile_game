// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;                 // protocol.proto 가 만들어 준 패킷 양식입니다.
using Google.Protobuf;              // 패킷 포장/개봉 도구입니다.
using NativeWebSocket;              // 실시간 통신(WebSocket) 라이브러리입니다.
using System;                       // 기본 도구(예외 처리, Action 등)입니다.
using System.Collections;           // 코루틴에 필요합니다.
using System.Collections.Generic;   // Dictionary, List, HashSet 도구입니다.
using System.Threading;
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems;     // 마우스가 UI 위에 있는지 확인하는 도구입니다.
using UnityEngine.Networking;       // 유니티의 HTTP 통신 도구입니다.
using UnityEngine.SceneManagement;  // 씬 전환 도구입니다.
using UnityEngine.Serialization;    // 이름을 바꾼 Inspector 칸이 옛 연결을 이어받게 하는 도구입니다.
// [이름 충돌 해결] Vector3 라고만 쓰면 유니티 것을 뜻하도록 정해 둡니다.
using Vector3 = UnityEngine.Vector3;

#if UNITY_EDITOR
// [개발 전용] 로컬 자체 서명 인증서를 믿어 주는 도우미입니다. 에디터에서만 존재합니다.
public class DevAcceptAllCertificates : CertificateHandler
{
    protected override bool ValidateCertificate(byte[] certificateData) { return true; } // 개발 중에는 무조건 통과시킵니다.
}
#endif

// 네트워크 담당자 스크립트입니다.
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

    [Header("보안(개발용) - 출시 빌드에는 적용되지 않습니다")]
    [SerializeField] private bool allowSelfSignedInEditor = true; // 에디터에서만 자체 서명 인증서를 신뢰합니다.

    [Header("이동 (서버 값과 같아야 합니다)")]
    [SerializeField] private float moveSpeed = 5f;   // 기본 이동 속도(m/초)입니다. 서버 serverMoveSpeed 와 같아야 합니다.
    [SerializeField] private float mapLimitX = 50f;  // 가로(X) 맵 경계입니다. 서버 mapLimitX(50) 와 같아야 합니다. (100m)
    [SerializeField] private float mapLimitZ = 25f;  // 세로(Z) 맵 경계입니다. 서버 mapLimitZ(25) 와 같아야 합니다. (50m)

    [Header("고정 틱 (서버 fixedDeltaTime 0.05초와 같아야 합니다)")]
    [SerializeField] private float fixedTickInterval = 0.05f; // 한 틱의 길이(초)입니다.
    [SerializeField] private int maxCatchUpTicks = 5;         // 한 프레임에 따라잡을 수 있는 최대 틱 수입니다.

    [Header("서버 재조정 설정")]
    [SerializeField] private float reconcileTolerance = 0.05f; // 같은 번호 기준 오차가 이 값(m) 이하면 일치로 봅니다.
    [SerializeField] private float hardSnapDistance = 3f;      // 오차가 이 값(m)을 넘으면 즉시 서버 위치로 이동합니다.
    [SerializeField] private float offsetDecay = 12f;          // 재조정으로 생긴 화면 어긋남이 줄어드는 속도입니다.

    [Header("공격 입력")]
    [SerializeField] private float attackSendInterval = 0.1f; // 공격 버튼을 누르고 있을 때 패킷을 보내는 간격(초)입니다.

    [Header("조준선 (공격 스틱을 드래그할 때 표시)")]
    [SerializeField] private float aimIndicatorLength = 8f;   // 조준선의 길이(m)입니다.
    [SerializeField] private Color aimIndicatorColor = new Color(1f, 1f, 0.3f, 0.85f); // 조준선 색입니다.

    [Header("레벨업 카드 선택 (서버 choiceTimeout 200틱 = 10초와 같아야 합니다)")]
    [SerializeField] private float levelUpChoiceSeconds = 10f;  // 서버가 자동 선택하기까지의 제한시간(초)입니다.
    [SerializeField] private bool enableLegacyCardKeys = false; // 켜면 NetworkManager 가 1,2,3 키를 직접 처리합니다.

    [Header("카메라")]
    [SerializeField] private bool followCamera = true;                          // 켜면 Camera.main 이 내 캐릭터를 따라다닙니다.
    [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 35f, -18f); // 내 캐릭터 기준 카메라 위치입니다.
    [SerializeField] private float spectateFollowSpeed = 8f;                    // 관전 중 카메라가 대상을 따라가는 부드러움입니다.

    [Header("플레이어 프리팹 (비워 두면 기본 큐브)")]
    [FormerlySerializedAs("myCharacterPrefab")]
    [SerializeField] private GameObject localPlayerPrefab;   // 내 캐릭터 프리팹입니다.
    [FormerlySerializedAs("otherPlayerPrefab")]
    [SerializeField] private GameObject remotePlayerPrefab;  // 적 플레이어 프리팹입니다.
    [SerializeField] private GameObject playerPrefab;        // 내/적 공용 프리팹입니다. (위 두 칸이 비었을 때만 씁니다)
    [SerializeField] private bool tintSharedPlayerPrefab = true; // 공용 프리팹일 때 내 캐릭터는 파랑, 적은 빨강으로 색을 입힙니다.
    [SerializeField] private Color localTintColor = new Color(0.4f, 0.6f, 1f, 1f);  // 공용 프리팹일 때 내 캐릭터 색입니다.
    [SerializeField] private Color remoteTintColor = new Color(1f, 0.4f, 0.4f, 1f); // 공용 프리팹일 때 적 캐릭터 색입니다.

    [Header("PvE 프리팹 (비워 두면 기본 도형)")]
    [FormerlySerializedAs("mobBoxPrefab")]
    [SerializeField] private GameObject itemCapsulePrefab;   // 에너지 캡슐(종류 1) 프리팹입니다.
    [FormerlySerializedAs("mobDronePrefab")]
    [SerializeField] private GameObject monsterPrefab;       // 경비 드론(종류 2) 프리팹입니다.
    [FormerlySerializedAs("mobBossPrefab")]
    [SerializeField] private GameObject bossPrefab;          // 아레나 워든 보스(종류 3) 프리팹입니다.

    [Header("투사체 / 드롭 프리팹 (비워 두면 기본 도형)")]
    [FormerlySerializedAs("projectilePrefab")]
    [SerializeField] private GameObject playerProjectilePrefab; // 내 투사체 프리팹입니다.
    [SerializeField] private GameObject enemyProjectilePrefab;  // 다른 플레이어의 투사체 프리팹입니다. (비우면 내 투사체 프리팹을 씁니다)
    [SerializeField] private GameObject bossProjectilePrefab;   // 보스 전용 투사체 프리팹입니다. (비우면 붉은/자주색 대형 에너지탄 폴백)
    [FormerlySerializedAs("gemPrefab")]
    [SerializeField] private GameObject expGemPrefab;           // 경험치 보석 프리팹입니다.
    [SerializeField] private bool scalePrefabToServerRadius = false; // 켜면 프리팹도 서버 반경에 맞춰 크기를 바꿉니다.

    [Header("움직임 보간 / 회전")]
    [SerializeField] private float otherPlayerLerpSpeed = 15f; // 상대 캐릭터가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float mobLerpSpeed = 15f;         // 몬스터가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float bossChargeLerpSpeed = 35f;  // 보스가 돌진 중(BossState == 2)일 때 목표 위치를 따라가는 빠른 보간 속도입니다.
    [SerializeField] private float projectileLerpSpeed = 30f;  // 투사체가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float rotateLerpSpeed = 12f;      // 캐릭터/몬스터/투사체가 방향을 돌리는 부드러움입니다.
    [SerializeField] private float modelYawOffset = 0f;        // 모델의 앞쪽이 +Z 가 아닐 때 보정하는 각도(도)입니다.

    [Header("월드 체력바 (프리팹을 비워 두면 코드가 기본 체력바를 만듭니다)")]
    [SerializeField] private GameObject healthBarPrefab;     // WorldHealthBar 가 붙은 프리팹입니다.
    [SerializeField] private float playerHealthBarOffset = 1.8f;  // 플레이어 체력바 높이(m)입니다.
    [SerializeField] private float monsterHealthBarOffset = 1.6f; // 캡슐/드론 체력바 높이(m)입니다.
    [SerializeField] private float bossHealthBarOffset = 3.2f;    // 보스 체력바 높이(m)입니다.
    [SerializeField] private float playerBarWidth = 3f;      // 플레이어 체력바 가로 길이(m)입니다.
    [SerializeField] private float mobBarWidth = 2.4f;       // 캡슐/드론 체력바 가로 길이(m)입니다.
    [SerializeField] private float bossBarWidth = 5f;        // 보스 체력바 가로 길이(m)입니다.
    [SerializeField] private Color myBarColor = new Color(0.25f, 0.9f, 0.3f, 1f);     // 내 체력바 색입니다.
    [SerializeField] private Color enemyBarColor = new Color(0.95f, 0.2f, 0.2f, 1f);  // 적 체력바 색입니다.
    [SerializeField] private Color mobBarColor = new Color(1f, 0.6f, 0.1f, 1f);       // 캡슐/드론 체력바 색입니다.
    [SerializeField] private Color bossBarColor = new Color(0.65f, 0.25f, 0.95f, 1f); // 보스 체력바 색입니다.

    [Header("플로팅 텍스트 (데미지/회복/경험치)")]
    [SerializeField] private bool enableFloatingText = true;      // 끄면 숫자가 뜨지 않습니다.
    [SerializeField] private GameObject floatingTextPrefab;       // FloatingText3D 가 붙은 프리팹입니다. (비우면 코드가 만듭니다)
    [SerializeField] private float floatingTextSize = 8f;         // 글자 크기입니다.
    [SerializeField] private float floatingTextHeight = 2.2f;     // 플레이어 위치에서 글자가 시작하는 높이(m)입니다.
    [SerializeField] private Color damageColor = new Color(1f, 0.95f, 0.4f, 1f);    // 적/몬스터가 맞았을 때 색입니다.
    [SerializeField] private Color myDamageColor = new Color(1f, 0.25f, 0.25f, 1f); // 내가 맞았을 때 색입니다.
    [SerializeField] private Color healColor = new Color(0.3f, 1f, 0.4f, 1f);       // 회복 색입니다.
    [SerializeField] private Color expColor = new Color(0.3f, 0.95f, 1f, 1f);       // 경험치 색입니다.

    [Header("아레나 비주얼 (외부 3D 맵을 쓰면 가이드 바닥은 끄세요)")]
    [SerializeField] private bool createGuideFloor = true;   // 80m x 80m 격자 바닥을 코드로 만듭니다.
    [SerializeField] private Color guideFloorColor = new Color(0.12f, 0.14f, 0.18f, 1f); // 가이드 바닥 색입니다.
    [SerializeField] private Color guideLineColor = new Color(0.25f, 0.32f, 0.42f, 1f);  // 가이드 격자 선 색입니다.
    [SerializeField] private bool showZoneWalls = true;      // 안전 구역 경계에 반투명 빨간 벽을 세웁니다.
    [SerializeField] private float zoneWallHeight = 8f;      // 경계 벽 높이(m)입니다.
    [SerializeField] private Color zoneWallColor = new Color(1f, 0.15f, 0.15f, 0.22f);   // 경계 벽 색입니다.
    [SerializeField] private bool showOutsideTint = true;    // 안전 구역 바깥 바닥을 붉게 덮습니다.
    [SerializeField] private Color outsideTintColor = new Color(1f, 0.1f, 0.1f, 0.22f); // 바깥 바닥 덮개 색입니다.

    [Header("안티치트 테스트용 (출시 빌드에서는 반드시 끄세요)")]
    [SerializeField] private bool enableCheatTestKeys = true; // 켜면 Left Shift 를 누른 채 이동할 때 입력값을 부풀려 보냅니다.
    [SerializeField] private float speedHackMultiplier = 3f;  // 부풀리는 배율입니다.

    [Header("자동 재접속(Auto-Reconnect) 설정")]
    [SerializeField] private int maxReconnectAttempts = 8;  // 재접속 최대 시도 횟수입니다.
    [SerializeField] private float baseReconnectDelay = 1f; // 첫 재접속 시도 전 대기 시간(초)입니다.
    [SerializeField] private float maxReconnectDelay = 15f; // 대기 시간의 상한(초)입니다.
    [SerializeField] private float connectTimeout = 5f;     // 연결 1회 시도에서 기다리는 최대 시간(초)입니다.
    [SerializeField] private int reLoginEvery = 3;          // 몇 번 시도할 때마다 HTTP 로 재로그인할지 정합니다.

    // ===== 내 정보 =====
    public long MyPlayerId { get; private set; } = 0;     // 서버가 붙여 준 내 플레이어 번호입니다.
    public bool IsLoggedIn { get; private set; } = false; // 로그인이 성공했는지 나타냅니다.
    public bool IsConnected { get { return websocket != null && websocket.State == WebSocketState.Open; } } // 웹소켓이 열려 있는지 나타냅니다.
    public Vector3 MyWorldPosition { get { return myCharacter != null ? myCharacter.position : predictedPos; } } // 거리 계산용 내 월드 위치입니다.
    public string Nickname { get; private set; } = "";    // 내가 정한 닉네임입니다. (내 기기에만 저장됩니다)
    private const string NicknamePrefsKey = "player_nickname"; // PlayerPrefs 저장 이름표입니다.
    private const int MaxNicknameLength = 12;             // 닉네임 최대 글자 수입니다.

    public void SetNickname(string value) // 닉네임을 정하고 기기에 저장합니다.
    {
        string v = string.IsNullOrEmpty(value) ? "" : value.Trim();               // 앞뒤 공백을 지웁니다.
        if (v.Length > MaxNicknameLength) v = v.Substring(0, MaxNicknameLength);  // 너무 길면 자릅니다.
        Nickname = v;                                                             // 메모리에 기억합니다.
        PlayerPrefs.SetString(NicknamePrefsKey, v);                               // 기기에 저장합니다.
        PlayerPrefs.Save();                                                       // 바로 디스크에 씁니다.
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
    public bool IsMyDead { get { return myIsDead; } }
    public bool IsMatchEnded { get { return matchEnded; } }
    public int[] MyCardLevels { get { return myCardLevels; } }
    public IList<string> PendingChoices { get { return pendingChoices; } }
    public MatchEnd LastMatchEnd { get { return lastMatchEnd; } }
    public float LevelUpChoiceStartTime { get { return levelUpChoiceStartTime; } }
    public float LevelUpChoiceDuration { get { return levelUpChoiceSeconds; } }
    public float LevelUpChoiceRemainingRatio // 남은 선택 시간 비율입니다. (1 = 방금 시작, 0 = 시간 끝)
    {
        get
        {
            if (pendingChoices == null || levelUpChoiceSeconds <= 0f) return 0f;  // 선택지가 없으면 0 입니다.
            float elapsed = Time.time - levelUpChoiceStartTime;                   // 선택지를 받은 뒤 흐른 시간입니다.
            return Mathf.Clamp01(1f - elapsed / levelUpChoiceSeconds);            // 1 에서 0 으로 줄어드는 비율입니다.
        }
    }

    // ===== 관전 관련 공개 프로퍼티와 메서드 =====
    public bool IsSpectating { get { return arenaReady && myIsDead && !matchEnded; } } // 지금 관전 중인지 나타냅니다.
    public long SpectateTargetId { get { return spectateTargetId; } }                  // 지금 관전 중인 플레이어 번호입니다.
    public int SpectateCandidateCount { get { FillSpectateCache(); return spectateCache.Count; } } // 관전할 수 있는 상대 수입니다.
    public void SpectateNext() { StepSpectate(1); }   // 다음 플레이어로 관전 대상을 바꿉니다.
    public void SpectatePrev() { StepSpectate(-1); }  // 이전 플레이어로 관전 대상을 바꿉니다.

    // ===== 외부에 알려 주는 신호(이벤트) =====
    public event Action<long, Vector3> OnOtherPlayerMoved;   // 다른 플레이어의 위치를 받았을 때입니다.
    public event Action<long> OnOtherPlayerEntered;          // 다른 플레이어 캐릭터가 만들어졌을 때입니다.
    public event Action<long> OnOtherPlayerLeft;             // 다른 플레이어 캐릭터가 삭제되었을 때입니다.
    public event Action<Vector3> OnPositionCorrected;        // (구버전 호환) 서버가 내 위치를 강제로 보정했을 때입니다.
    public event Action OnReconnecting;                      // 재접속을 시작할 때입니다.
    public event Action OnConnected;                         // 연결(또는 재접속)에 성공했을 때입니다.
    public event Action OnConnectionFailed;                  // 재접속(또는 로그인)을 모두 실패했을 때입니다.
    public event Action<IList<string>> OnLevelUpChoices;     // 레벨업 카드 선택지를 받았을 때입니다.
    public event Action<MatchEnd> OnMatchEnded;              // 매치 종료 패킷을 받았을 때입니다.

    // ===== 입력 기록(큐) 한 칸의 양식 =====
    private sealed class InputRecord
    {
        public uint seq;        // 이 입력의 순서 번호입니다.
        public Vector2 dir;     // 이 입력의 방향입니다.
        public float mult;      // 이 입력을 적용할 때 쓴 이동 속도 배율입니다.
        public Vector3 endPos;  // 이 입력 1틱을 적용한 직후의 예측 위치입니다.
    }

    // ===== [19.1] 보스 돌진 전조 경고선(바닥 띠) 화면 정보 =====
    private sealed class ChargeWarningView
    {
        public GameObject root;          // 경고 띠 전체를 묶는 부모 오브젝트입니다.
        public Transform bgTransform;    // 반투명 붉은 배경 띠입니다.
        public Transform fillTransform;  // 남은 시간에 맞춰 차오르는 진행도 게이지 띠입니다.
        public LineRenderer borderLine;  // 경고 구역을 뚜렷하게 감싸는 테두리 선입니다.
        public Material bgMat;           // 배경 띠 전용 머티리얼입니다. (종료 시 직접 해제)
        public Material fillMat;         // 진행도 띠 전용 머티리얼입니다.
        public Material borderMat;       // 테두리 선 전용 머티리얼입니다.

        public void Dispose()
        {
            if (root != null) Destroy(root);           // 오브젝트를 파괴합니다.
            if (bgMat != null) Destroy(bgMat);         // 머티리얼 누수를 막기 위해 함께 해제합니다.
            if (fillMat != null) Destroy(fillMat);
            if (borderMat != null) Destroy(borderMat);
            root = null; bgTransform = null; fillTransform = null; borderLine = null;
            bgMat = null; fillMat = null; borderMat = null;
        }
    }

    // ===== [19.1] 유성 장판 폭발 추적용 정보 =====
    private struct MeteorTrack
    {
        public Vector3 pos;      // 유성 폭발 중심 좌표입니다.
        public float radius;     // 서버가 알려 준 실제 폭발 반지름(m)입니다. (보스 2.5m, C10 3.0m)
        public uint explodeTick; // 폭발 예정 서버 틱입니다.
    }

    // ===== 몬스터 화면 정보 한 칸의 양식 =====
    private sealed class MobView
    {
        public GameObject go;       // 화면에 있는 몬스터 오브젝트입니다.
        public Renderer rend;       // 색을 바꾸기 위한 그리기 도구입니다.
        public Color baseColor;     // 평상시 색입니다.
        public Vector3 target;      // 서버가 알려 준 최신 위치입니다.
        public bool fusing;         // 자폭 경고/광폭화 중인지 나타냅니다.
        public int kind;            // 종류입니다. (1=캡슐, 2=드론, 3=보스)
        public float radius;        // [19.1] 서버가 알려 준 몸 반지름(m)입니다. (돌진 경고선 폭 등에 씁니다)
        public bool scaleToServer;  // 서버 반경에 맞춰 크기를 바꿀지 나타냅니다.
        public bool blinkApplied;   // 깜빡임 색을 입힌 상태인지 나타냅니다.
        public bool dead;           // [18.5] 지금 사망 상태로 표시 중인지 나타냅니다.
        public float deadDestroyTime; // [18.5] 스냅샷에서 사라진 뒤 실제 파괴할 시각입니다.
        public int bossState;       // [19.1] 보스 행동 상태입니다. (0=일반, 1=돌진 전조, 2=돌진 중)
        public Vector3 chargeTargetPos;  // [19.1] 보스 돌진 도착 예정 좌표입니다.
        public uint stateEndTick;        // [19.1] 보스 현재 상태 종료 서버 틱입니다.
        public float chargeTotalTicks;   // [19.1] 돌진 전조 시작 시 계산한 총 전조 틱 수입니다.
        public ChargeWarningView chargeWarning; // [19.1] 보스 돌진 전조 바닥 경고 띠입니다.
        public PlayerVisualController visual; // [18.5] 이 몬스터의 비주얼 컨트롤러입니다.
        public WorldHealthBar bar;  // 이 몬스터 머리 위의 체력바입니다.
    }

    // ===== 투사체 화면 정보 한 칸의 양식 =====
    private sealed class ProjView
    {
        public GameObject go;       // 화면에 있는 투사체 오브젝트입니다.
        public Vector3 target;      // 서버가 알려 준 최신 위치입니다.
        public bool scaleToServer;  // 서버 반경에 맞춰 크기를 바꿀지 나타냅니다.
    }

    // ===== 내부에서 쓰는 변수 =====
    private Transform myCharacter;                // 내 캐릭터의 Transform 입니다.
    private PlayerVisualController myVisual;      // [18.5] 내 캐릭터의 비주얼 컨트롤러입니다.
    private string deviceId = "";                 // 이 기기를 서버에 알려 주는 ID입니다.
    private string sessionToken = "";             // 서버가 발급한 세션 토큰입니다.
    private WebSocket websocket;                  // 서버와 연결된 웹소켓 통로입니다.
    private bool isReconnecting = false;          // 재접속 작업이 진행 중인지 나타냅니다.
    private volatile bool reconnectRequested = false;   // "재접속이 필요하다"는 요청 표시입니다.
    private volatile bool socketClosedFlag = false;     // 이번에 시도한 웹소켓이 닫혔는지 나타냅니다.
    private volatile bool authFailed = false;           // 서버가 토큰을 거절(401)했는지 나타냅니다.
    private volatile bool connectionJustOpened = false; // 연결이 막 열려서 예측 상태를 초기화해야 한다는 표시입니다.
    private bool isQuitting = false;              // 게임을 끝내는 중인지 나타냅니다.

    private volatile bool isIntentionalDisconnect = false; // 유저가 일부러 로비로 나간 것인지 나타냅니다.
    private volatile bool wantConnection = false;          // 지금은 서버에 연결되어 있어야 하는 상태인지 나타냅니다.
    private volatile bool pendingLoadGameScene = false;    // 매치가 시작되어 인게임 씬으로 넘어가야 한다는 표시입니다.
    private bool matchStarting = false;                    // 매칭 시작을 눌러 연결을 시도하는 중인지 나타냅니다.
    private bool isReturningToLobby = false;               // 로비 복귀 작업이 진행 중인지 나타냅니다.
    private bool isTitleLogging = false;                   // 타이틀에서 로그인 시도 중인지 나타냅니다.
    private bool loginFailedFinal = false;                 // 타이틀 로그인이 모두 실패했는지 나타냅니다.
    private int loginAttempt = 0;                          // 현재 몇 번째 로그인 시도인지입니다.
    private bool arenaReady = false;                       // 아레나 오브젝트가 만들어져 있는지 나타냅니다.
    private volatile bool matchCancelRequested = false;    // 유저가 매칭 취소를 눌렀는지 나타냅니다.
    private bool isWaitingInLobby = false;                 // 서버 방에서 매치 시작을 기다리는 중인지 나타냅니다.
    private int lobbyPlayerCount = 0;                      // 대기 중인 방의 인원입니다.
    private string lastMatchError = "";                    // 마지막 매칭 실패 이유입니다.
    private readonly List<byte[]> pendingMessages = new List<byte[]>(); // 아레나 준비 전에 도착한 패킷 보관함입니다.
    private const int maxPendingMessages = 256;            // 보관함의 최대 크기입니다.

    private bool hasSpawn = false;                // 서버가 정한 내 시작 위치를 받았는지 나타냅니다.
    private bool needSnapToServer = true;         // 다음 스냅샷에서 내 위치를 서버 값으로 맞춰야 하는지 나타냅니다.
    private Vector3 predictedPos = Vector3.zero;     // 내 캐릭터의 논리적 위치입니다.
    private Vector3 prevPredictedPos = Vector3.zero; // 직전 틱이 끝났을 때의 논리 위치입니다.
    private Vector3 visualOffset = Vector3.zero;     // 재조정으로 생긴 화면상의 어긋남입니다.
    private readonly List<InputRecord> history = new List<InputRecord>(); // 서버로 보낸 입력 기록입니다.
    private const int maxHistory = 512;           // 기록의 최대 개수입니다.
    private uint nextSeq = 1;                     // 다음에 보낼 입력 순서 번호입니다.
    private Vector2 lastSentDir = Vector2.zero;   // 마지막으로 보낸 입력 방향입니다.
    private float tickAccumulator = 0f;           // 흐른 시간을 모아 두는 누적기입니다.
    private Vector2 facingDir = new Vector2(0f, 1f); // 내가 마지막으로 바라본 방향입니다. (오토에임 기본 방향)

    private float currentMult = 1f;               // 서버가 알려 준 내 이동 속도 배율입니다.
    private bool myIsDead = false;                // 내가 죽어 있는지 나타냅니다.
    private bool matchEnded = false;              // 매치가 끝났는지 나타냅니다.
    private float myHp, myMaxHp;                  // 내 체력과 최대 체력입니다.
    private int myLevel, myExp, myNextExp;        // 내 레벨, 경험치, 다음 레벨 필요 경험치입니다.
    private string myCardsText = "";              // 내가 가진 카드 목록 글자입니다.
    private int[] myCardLevels = new int[10];     // 내 카드 C01~C10 의 현재 레벨입니다.
    private int phase;                            // 현재 페이즈입니다.
    private float matchTime;                      // 매치 경과 시간(초)입니다.
    private List<string> pendingChoices = null;   // 아직 고르지 않은 레벨업 카드 후보 목록입니다.
    private float levelUpChoiceStartTime = 0f;    // 카드 선택지를 받은 유니티 시각(초)입니다.
    private MatchEnd lastMatchEnd = null;         // 마지막으로 받은 매치 종료 정보입니다.

    private bool hasPrevMy = false;                                                    // 내 이전 값을 기록했는지 나타냅니다.
    private int prevMyLevel = 0;                                                       // [19] 이전 레벨입니다.
    private bool prevMyDead = false;                                                   // [19] 이전 사망 상태입니다.
    private readonly Dictionary<long, float> otherHp = new Dictionary<long, float>();  // 상대 플레이어별 이전 체력입니다.
    private readonly Dictionary<long, float> mobHp = new Dictionary<long, float>();    // 몬스터별 이전 체력입니다.
    private readonly List<MeteorTrack> activeMeteors = new List<MeteorTrack>(); // [19.1] 유성 폭발 위치/반경/틱 추적 목록입니다.

    private uint lastServerTick = 0;              // 마지막으로 받은 스냅샷의 서버 틱입니다.
    private float lastSnapshotTime = 0f;          // 그 스냅샷을 받은 유니티 시각(초)입니다.
    private float nextAttackSendTime = 0f;        // 다음에 공격 패킷을 보낼 수 있는 유니티 시각입니다.

    private long spectateTargetId = 0;            // 지금 관전 중인 플레이어 번호입니다.
    private readonly List<long> spectateCache = new List<long>(); // 관전 가능한 상대 번호를 잠깐 담아 두는 목록입니다.
    private Vector3 cameraFocus = Vector3.zero;   // 카메라가 바라보는 지점입니다.
    private bool cameraFocusInit = false;         // cameraFocus 가 한 번이라도 정해졌는지 나타냅니다.

    private readonly Dictionary<long, GameObject> otherPlayers = new Dictionary<long, GameObject>();   // 상대 캐릭터
    private readonly Dictionary<long, PlayerVisualController> otherVisuals = new Dictionary<long, PlayerVisualController>(); // [18.5] 상대 캐릭터의 비주얼 컨트롤러
    private readonly HashSet<long> otherDead = new HashSet<long>();                                    // [18.5] 지금 죽어 있는 상대 번호입니다. (관전/구체 판단용)
    private readonly Dictionary<long, Vector3> targetPositions = new Dictionary<long, Vector3>();       // 상대 캐릭터의 목표 위치
    private readonly Dictionary<long, WorldHealthBar> otherBars = new Dictionary<long, WorldHealthBar>(); // 상대 캐릭터의 체력바
    private readonly Dictionary<long, MobView> mobViews = new Dictionary<long, MobView>();              // 몬스터
    private readonly Dictionary<long, ProjView> projViews = new Dictionary<long, ProjView>();           // 투사체
    private readonly Dictionary<long, GameObject> gemViews = new Dictionary<long, GameObject>();        // 경험치 보석
    private readonly Dictionary<long, int> orbLevels = new Dictionary<long, int>();                     // 플레이어별 C09 수호 구체 레벨
    private readonly Dictionary<long, List<GameObject>> orbViews = new Dictionary<long, List<GameObject>>(); // 플레이어별 수호 구체
    private readonly List<GameObject> meteorViews = new List<GameObject>();                             // 유성 장판 오브젝트 풀입니다.
    private WorldHealthBar myBar;                 // 내 캐릭터 머리 위 체력바입니다.
    private LineRenderer aimLine;                 // 조준선입니다.

    private LineRenderer safeBoundLine;           // 줄어드는 안전 구역 사각 선입니다.
    private LineRenderer mapBorderLine;           // 맵 경계 사각 선입니다.
    private float targetSafeBoundX = 50f;         // 서버가 알려 준 가로 안전 구역 반변 길이입니다.
    private float targetSafeBoundZ = 25f;         // 서버가 알려 준 세로 안전 구역 반변 길이입니다.
    private float displayedSafeBoundX = 50f;      // 화면에 그리는 가로 안전 구역 반변 길이입니다.
    private float displayedSafeBoundZ = 25f;      // 화면에 그리는 세로 안전 구역 반변 길이입니다.
    private GameObject arenaVisualsRoot;          // 바닥, 경계 벽, 바깥 덮개를 묶은 부모입니다.
    private readonly GameObject[] zoneWalls = new GameObject[4];    // 안전 구역 경계 벽 4개입니다.
    private readonly GameObject[] outsideTints = new GameObject[4]; // 안전 구역 바깥 덮개 4개입니다.

    private const float meteorDelayTicks = 30f;        // 유성 장판이 예고되는 총 틱 수입니다.
    private const float orbStep = 0.15f;               // C09 구체 회전 각도입니다.
    private const float orbOrbit = 2.0f;               // C09 구체 공전 반경입니다.
    private const long BossOwnerIdThreshold = 1L << 40; // [19.1] 보스 투사체 소유자 ID 판별 기준값입니다.

    // ===== Awake =====
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; } // 이미 담당자가 있다면 중복이니 없앱니다.
        Instance = this;                            // 내가 유일한 담당자입니다.
        DontDestroyOnLoad(gameObject);              // 씬이 바뀌어도 사라지지 않게 합니다.
        SceneManager.sceneLoaded += OnSceneLoaded;  // 씬이 로드될 때마다 알림을 받습니다.
        Nickname = PlayerPrefs.GetString(NicknamePrefsKey, ""); // 저장된 닉네임을 불러옵니다.
#if UNITY_EDITOR
        if (allowSelfSignedInEditor) // 에디터에서 자체 서명 인증서 허용이 켜져 있다면
        {
            System.Net.ServicePointManager.ServerCertificateValidationCallback = (s, c, ch, e) => true; // 인증서 검사를 통과시킵니다.
            Debug.LogWarning("[보안] 에디터 전용: 자체 서명 인증서를 허용 중입니다. 출시 빌드에는 적용되지 않습니다.");
        }
#endif
    }

    // ===== Start =====
    private void Start()
    {
        string sceneName = SceneManager.GetActiveScene().name; // 지금 열려 있는 씬의 이름입니다.
        if (sceneName == gameSceneName) { EnterArena(); StartCoroutine(DirectGameStartRoutine()); } // 인게임 씬에서 바로 시작했다면 (에디터 테스트)
        else if (sceneName == titleSceneName) { if (autoLoginOnTitle) StartCoroutine(TitleLoginRoutine()); } // 타이틀이면 자동 로그인 설정 시에만 로그인합니다.
        else StartCoroutine(LoginOnlyRoutine()); // 그 밖의 씬이면 로그인만 합니다.
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == gameSceneName) { isWaitingInLobby = false; EnterArena(); } // 인게임 씬이 로드되었다면 아레나를 만듭니다.
        else LeaveArena();                                                            // 다른 씬이면 아레나 참조를 비웁니다.
    }

    // ===== [18.5] 비주얼 컨트롤러를 붙이고 초기화하는 도우미 =====
    private PlayerVisualController AttachVisual(GameObject go, bool isPlayer, bool isLocal, bool isBoss, float radius)
    {
        PlayerVisualController pv = go.GetComponent<PlayerVisualController>(); // 프리팹에 이미 있는지 찾습니다.
        if (pv == null) pv = go.AddComponent<PlayerVisualController>();        // 없으면 자동으로 붙입니다.
        pv.Init(isPlayer, isLocal, isBoss, radius);                            // 종류를 알려 주고 초기화합니다.
        pv.SetTuning(rotateLerpSpeed, modelYawOffset);                         // 회전 속도와 앞 방향 보정을 맞춥니다.
        return pv;                                                             // 붙인 컨트롤러를 돌려줍니다.
    }

    // ===== 플레이어 화면 오브젝트를 만드는 도우미 =====
    private GameObject CreatePlayerVisual(bool isLocal)
    {
        GameObject specific = isLocal ? localPlayerPrefab : remotePlayerPrefab; // 전용 프리팹입니다.
        if (specific != null) return Instantiate(specific);                     // 전용 프리팹이 있으면 그대로 만듭니다.
        if (playerPrefab != null) // 공용 프리팹이 있다면
        {
            GameObject shared = Instantiate(playerPrefab);                      // 복제합니다.
            if (tintSharedPlayerPrefab) TintRenderers(shared, isLocal ? localTintColor : remoteTintColor); // 내/적 색을 구분합니다.
            return shared;
        }
        return CreatePrimitiveVisual(PrimitiveType.Cube, isLocal ? new Color(0.2f, 0.4f, 1f, 1f) : new Color(1f, 0.2f, 0.2f, 1f), Vector3.one); // 둘 다 없으면 기본 큐브입니다.
    }

    private void TintRenderers(GameObject go, Color color)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(); // 모든 그리기 도구를 찾아
        for (int i = 0; i < rends.Length; i++) SetRendColor(rends[i], color); // 색을 입힙니다.
    }

    private static void SetRendColor(Renderer r, Color c) // URP 의 _BaseColor 와 기본 _Color 를 모두 지원합니다.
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

    // ===== 아레나에 들어갈 때 =====
    private void EnterArena()
    {
        if (arenaReady) return; // 이미 만들어져 있다면 중복으로 만들지 않습니다.
        if (myCharacter == null)
        {
            GameObject me = CreatePlayerVisual(true);  // 프리팹(또는 기본 큐브)으로 내 캐릭터를 만듭니다.
            me.name = "MyCharacter";                   // 이름을 붙입니다.
            myCharacter = me.transform;                // 내 캐릭터로 등록합니다.
            myVisual = AttachVisual(me, true, true, false, 0f); // [18.5] 비주얼 컨트롤러를 붙입니다. (내 캐릭터 = 파란 링)
        }
        CreateArenaVisuals(); // 바닥, 경계 벽, 바깥 덮개를 만듭니다.
        mapBorderLine = CreateSquareLine("MapBorderLine", new Color(0.6f, 0.6f, 0.6f, 1f), 0.2f); // 맵 경계선(회색)입니다.
        safeBoundLine = CreateSquareLine("SafeBoundLine", new Color(1f, 0.15f, 0.15f, 1f), 0.4f); // 안전 구역 선(빨강)입니다.
        targetSafeBoundX = mapLimitX;                               // 가로 안전 구역을 맵 전체로 시작합니다.
        targetSafeBoundZ = mapLimitZ;                               // 세로 안전 구역을 맵 전체로 시작합니다.
        displayedSafeBoundX = mapLimitX;
        displayedSafeBoundZ = mapLimitZ;
        SetRectLine(mapBorderLine, mapLimitX, mapLimitZ);           // 맵 경계선 위치를 정합니다.
        SetRectLine(safeBoundLine, displayedSafeBoundX, displayedSafeBoundZ); // 안전 구역 선의 시작 위치를 정합니다.
        UpdateZoneVisuals(displayedSafeBoundX, displayedSafeBoundZ);          // 경계 벽과 바깥 덮개도 맞춥니다.
        aimLine = CreateAimLine();                                  // 조준선을 만듭니다.
        myBar = CreateWorldBar(myCharacter, playerHealthBarOffset, playerBarWidth, myBarColor); // 내 체력바입니다.
        cameraFocusInit = false;                                    // 카메라 시선을 새로 잡게 합니다.
        arenaReady = true;                                          // 아레나 준비 완료입니다.
        if (pendingMessages.Count > 0) // 준비 전에 보관해 둔 패킷이 있다면
        {
            List<byte[]> copy = new List<byte[]>(pendingMessages); // 복사합니다.
            pendingMessages.Clear();                               // 보관함을 비웁니다.
            foreach (byte[] bytes in copy) HandleServerMessage(bytes); // 순서대로 처리합니다.
        }
    }

    // ===== 아레나를 벗어날 때 =====
    private void LeaveArena()
    {
        arenaReady = false;      // 아레나가 준비되지 않은 상태로 되돌립니다.
        pendingMessages.Clear(); // 보관해 둔 패킷도 버립니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers) { if (pair.Value != null) Destroy(pair.Value); } // 상대 캐릭터를 지웁니다.
        otherPlayers.Clear(); otherVisuals.Clear(); otherDead.Clear(); targetPositions.Clear(); // [18.5] 관련 보관함도 비웁니다.
        foreach (KeyValuePair<long, WorldHealthBar> pair in otherBars) DestroyBar(pair.Value); // 상대 체력바를 지웁니다.
        otherBars.Clear();
        foreach (KeyValuePair<long, MobView> pair in mobViews) { if (pair.Value.chargeWarning != null) pair.Value.chargeWarning.Dispose(); if (pair.Value.go != null) Destroy(pair.Value.go); DestroyBar(pair.Value.bar); } // 몬스터와 돌진 경고선을 지웁니다.
        mobViews.Clear();
        foreach (KeyValuePair<long, ProjView> pair in projViews) { if (pair.Value.go != null) Destroy(pair.Value.go); } // 투사체를 지웁니다.
        projViews.Clear();
        ClearGemViews(); // 보석을 모두 지웁니다.
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews) { foreach (GameObject orb in pair.Value) { if (orb != null) Destroy(orb); } } // 수호 구체를 지웁니다.
        orbViews.Clear(); orbLevels.Clear();
        foreach (GameObject z in meteorViews) { if (z != null) Destroy(z); } // 유성 장판을 지웁니다.
        meteorViews.Clear(); activeMeteors.Clear(); // [19.1] 유성 추적 목록도 비웁니다.
        otherHp.Clear(); mobHp.Clear(); hasPrevMy = false; // 체력 기록을 비웁니다.
        DestroyBar(myBar); myBar = null;                   // 내 체력바를 삭제합니다.
        if (aimLine != null) Destroy(aimLine.gameObject);  // 조준선을 삭제합니다.
        aimLine = null; spectateTargetId = 0; cameraFocusInit = false;
        if (myCharacter != null) Destroy(myCharacter.gameObject); // 내 캐릭터를 삭제합니다. (링은 컨트롤러가 함께 지웁니다)
        myCharacter = null; myVisual = null;               // 참조를 비웁니다.
        if (mapBorderLine != null) Destroy(mapBorderLine.gameObject);
        mapBorderLine = null;
        if (safeBoundLine != null) Destroy(safeBoundLine.gameObject);
        safeBoundLine = null;
        DestroyArenaVisuals(); // 바닥, 경계 벽, 덮개를 지웁니다.
    }

    // ===== Update =====
    private void Update()
    {
        float dt = Time.deltaTime; // 이번 프레임에 흐른 시간(초)입니다.
        if (connectionJustOpened) { connectionJustOpened = false; ResetPredictionState(); } // 연결이 막 열렸다면 예측 상태를 초기화합니다.
#if !UNITY_WEBGL || UNITY_EDITOR
        if (websocket != null) websocket.DispatchMessageQueue(); // 서버에서 받은 메시지를 처리합니다.
#endif
        if (pendingLoadGameScene) // 매치가 시작되어 인게임 씬으로 넘어가야 한다면
        {
            pendingLoadGameScene = false;
            if (!matchCancelRequested && SceneManager.GetActiveScene().name != gameSceneName)
            {
                isWaitingInLobby = false;
                LoadSceneWithFade(gameSceneName);
            }
        }
        if (reconnectRequested && !isReconnecting && !isQuitting) // 재접속 요청이 들어왔다면
        {
            reconnectRequested = false;
            if (ShouldAutoReconnect()) StartCoroutine(ReconnectRoutine());
        }
        if (IsConnected && hasSpawn && arenaReady) // 연결되어 있고 시작 위치를 받았고 아레나가 준비되었다면
        {
            tickAccumulator += dt;
            int ticksDone = 0;
            while (tickAccumulator >= fixedTickInterval && ticksDone < maxCatchUpTicks) // 1틱 이상 쌓였다면 반복합니다.
            {
                RunFixedTick();                       // 정확히 1틱만큼 입력 처리와 예측 이동을 합니다.
                tickAccumulator -= fixedTickInterval;
                ticksDone++;
            }
            if (tickAccumulator >= fixedTickInterval) tickAccumulator = 0f; // 밀린 시간은 버립니다.
            HandleAttackInput();                       // 공격 입력을 처리합니다.
            if (enableLegacyCardKeys) HandleCardKeys();
        }
        if (arenaReady) // 아레나가 준비되어 있다면 화면 갱신 작업을 합니다.
        {
            SyncMyTransform(dt);     // 내 캐릭터의 화면 위치를 갱신합니다. (회전은 컨트롤러가 합니다)
            SmoothMoveOthers(dt);    // 상대, 몬스터, 투사체를 부드럽게 움직입니다.
            UpdateMobBlink();        // 자폭 경고/광폭화 중인 몬스터를 붉게 깜빡이게 합니다.
            UpdateBossChargeWarnings(); // [19.1] 보스 돌진 전조 경고 바닥 띠를 매 프레임 부드럽게 갱신합니다.
            UpdateOrbs();            // C09 수호 구체를 공전시킵니다.
            UpdateSafeBoundLine(dt); // 안전 구역 선과 경계 벽을 줄입니다.
            UpdateMyBar();           // 내 체력바를 갱신합니다.
            UpdateAimIndicator();    // 조준선을 갱신합니다.
            HandleSpectateKeys();    // 관전 대상 전환 키(Q/E)를 처리합니다.
        }
    }

    // ===== LateUpdate: 카메라 =====
    private void LateUpdate()
    {
        if (!arenaReady || !followCamera || Camera.main == null) return; // 할 일이 없습니다.
        Camera cam = Camera.main;
        Transform focusTarget = myCharacter; // 기본은 내 캐릭터를 따라갑니다.
        bool spectating = IsSpectating;
        if (spectating) // 죽어서 관전 중이라면
        {
            UpdateSpectateTarget(); // 대상이 아직 살아 있는지 확인합니다.
            GameObject targetGo;
            if (spectateTargetId != 0 && otherPlayers.TryGetValue(spectateTargetId, out targetGo) && targetGo != null) focusTarget = targetGo.transform; // 관전 대상을 따라갑니다.
        }
        if (focusTarget == null) return;
        Vector3 desired = focusTarget.position; // 카메라가 바라보고 싶은 지점입니다.
        if (!cameraFocusInit || !spectating) { cameraFocus = desired; cameraFocusInit = true; } // 내 캐릭터는 즉시 따라갑니다.
        else cameraFocus = Vector3.Lerp(cameraFocus, desired, 1f - Mathf.Exp(-spectateFollowSpeed * Time.deltaTime)); // 관전 중에는 부드럽게 따라갑니다.
        cam.transform.position = cameraFocus + cameraOffset + (BattleVFXManager.Instance != null ? BattleVFXManager.Instance.ShakeOffset : Vector3.zero); // 흔들림 오프셋 추가
        cam.transform.LookAt(cameraFocus);                   // 그 지점을 바라봅니다.
    }

    // ===== 관전 대상 관련 도우미들 =====
    private void FillSpectateCache() // [18.5] 이제 "켜져 있는지"가 아니라 "죽지 않았는지"로 후보를 정합니다.
    {
        spectateCache.Clear();
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            if (pair.Value != null && !otherDead.Contains(pair.Key)) spectateCache.Add(pair.Key); // 살아 있는 상대만 후보입니다.
        }
        spectateCache.Sort(); // 번호 순서로 정렬합니다.
    }

    private void UpdateSpectateTarget()
    {
        FillSpectateCache();
        if (spectateCache.Count == 0) { spectateTargetId = 0; return; } // 아무도 없다면 대상을 비웁니다.
        if (spectateCache.Contains(spectateTargetId)) return;           // 지금 대상이 살아 있다면 그대로 둡니다.
        long next = spectateCache[0]; // 기본은 가장 작은 번호입니다.
        for (int i = 0; i < spectateCache.Count; i++) { if (spectateCache[i] > spectateTargetId) { next = spectateCache[i]; break; } } // 이전 대상보다 큰 번호 중 가장 가까운 사람입니다.
        spectateTargetId = next;
    }

    private void StepSpectate(int direction)
    {
        FillSpectateCache();
        int count = spectateCache.Count;
        if (count == 0) return;
        int idx = spectateCache.IndexOf(spectateTargetId);
        if (idx < 0) idx = 0; else idx = (idx + direction + count) % count; // 한 칸 이동합니다.
        spectateTargetId = spectateCache[idx];
    }

    private void HandleSpectateKeys()
    {
        if (!IsSpectating) return;
        if (Input.GetKeyDown(KeyCode.Q)) SpectatePrev();
        else if (Input.GetKeyDown(KeyCode.E)) SpectateNext();
    }

    // ===== 월드 체력바 도우미들 =====
    private WorldHealthBar CreateWorldBar(Transform target, float height, float widthMeters, Color color)
    {
        WorldHealthBar bar;
        if (healthBarPrefab != null) // 프리팹이 연결되어 있다면
        {
            GameObject g = Instantiate(healthBarPrefab);
            bar = g.GetComponent<WorldHealthBar>();
            if (bar == null) bar = g.AddComponent<WorldHealthBar>();
        }
        else bar = WorldHealthBar.CreateDefault(); // 없다면 코드로 기본 체력바를 만듭니다.
        bar.Bind(target, height, widthMeters);     // 대상을 따라다니게 하고 크기를 맞춥니다.
        bar.SetColor(color);                       // 색을 정합니다.
        return bar;
    }

    private void DestroyBar(WorldHealthBar bar) { if (bar != null) Destroy(bar.gameObject); } // 체력바를 안전하게 삭제합니다.

    private static string MobName(int kind)
    {
        if (kind == 1) return "에너지 캡슐";
        if (kind == 2) return "경비 드론";
        return "아레나 워든";
    }

    private void UpdateMyBar()
    {
        if (myBar == null) return;
        myBar.SetName(string.IsNullOrEmpty(Nickname) ? "나" : Nickname);
        myBar.SetInfo(myLevel, myHp, myMaxHp, hasSpawn && !myIsDead); // 죽었거나 아직 위치를 못 받았다면 숨깁니다.
    }

    // ===== 플로팅 텍스트 도우미 =====
    private void SpawnFloating(Vector3 pos, string text, Color color)
    {
        if (!enableFloatingText || !arenaReady) return;
        FloatingText3D.Spawn(floatingTextPrefab, pos, text, color, floatingTextSize);
    }

    // 내 체력/경험치가 달라졌는지 이전 값과 비교해 글자를 띄웁니다. (myHp 등을 덮어쓰기 전에 호출해야 합니다)
    private void TrackMyChanges(PlayerState p)
    {
        if (hasPrevMy && myCharacter != null)
        {
            Vector3 head = myCharacter.position + Vector3.up * floatingTextHeight;
            if (!myIsDead) // 이전에 살아 있었다면 (부활로 체력이 가득 차는 순간은 제외됩니다)
            {
                if (p.Hp < myHp - 0.01f)
                {
                    SpawnFloating(head, "-" + Mathf.CeilToInt(myHp - p.Hp), myDamageColor); // 내가 맞았으니 빨강입니다.
                    BattleVFXManager.Flash(myCharacter.gameObject, myDamageColor); // [19] 내 캐릭터 피격 플래시
                    BattleVFXManager.ShakeSelf(); // 내 피격 약한 카메라 흔들림
                    AudioManager.Sfx(SfxType.Hit, 0.8f); // 피격 효과음
                }
                else if (p.Hp > myHp + 0.01f && !p.IsDead && myHp > 0f) SpawnFloating(head, "+" + Mathf.CeilToInt(p.Hp - myHp), healColor); // 초록 회복 글자입니다.
            }
            int gain = 0;
            if (p.Level == myLevel && p.Exp > myExp) gain = p.Exp - myExp;                 // 같은 레벨에서 늘었다면 차이입니다.
            else if (p.Level == myLevel + 1) gain = (myNextExp - myExp) + p.Exp;           // 한 레벨 올랐다면 남은 양 + 새 경험치입니다.
            if (gain > 0) SpawnFloating(head + Vector3.up * 0.8f, "+" + gain + " EXP", expColor); // 시안색으로 조금 더 위에 띄웁니다.
            if (p.Level > prevMyLevel && prevMyLevel > 0) // 레벨이 올랐다면
            {
                BattleVFXManager.LevelUp(myCharacter.position); // 발밑 빛 기둥 파티클
                AudioManager.Sfx(SfxType.LevelUp); //레벨 업 효과음
            }
            if (!prevMyDead && p.IsDead) AudioManager.Sfx(SfxType.Death); //    내 사망 효과음
        }
        hasPrevMy = true;
        prevMyLevel = p.Level; prevMyDead = p.IsDead;
    }

    // ===== 조준선 도우미들 =====
    private LineRenderer CreateAimLine()
    {
        GameObject go = new GameObject("AimIndicator");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2; lr.useWorldSpace = true; lr.widthMultiplier = 0.15f; // 점 2개짜리 직선입니다.
        lr.material = MakeMaterial(aimIndicatorColor);
        lr.startColor = aimIndicatorColor; lr.endColor = aimIndicatorColor;
        lr.enabled = false; // 처음에는 숨깁니다.
        return lr;
    }

    private void UpdateAimIndicator()
    {
        if (aimLine == null) return;
        VirtualJoystick aim = VirtualJoystick.AimStick; // 공격 스틱입니다.
        bool show = aim != null && aim.IsPressed && aim.IsDragging && !myIsDead && !matchEnded && myCharacter != null; // 드래그 중일 때만 보입니다.
        if (aimLine.enabled != show) aimLine.enabled = show;
        if (!show) return;
        Vector2 d = aim.AimDirection;
        Vector3 start = myCharacter.position; start.y = 0.15f; // 바닥 위로 살짝 띄웁니다.
        aimLine.SetPosition(0, start);
        aimLine.SetPosition(1, start + new Vector3(d.x, 0f, d.y) * aimIndicatorLength);
    }

    private bool ShouldAutoReconnect()
    {
        return wantConnection && !isIntentionalDisconnect && !matchEnded && !matchStarting && !isReconnecting && !isQuitting;
    }

    // ===== 공개 메서드: 타이틀 로그인 / 매칭 시작 / 매칭 취소 =====
    public void BeginTitleLogin(string nickname)
    {
        SetNickname(nickname);                        // 닉네임을 기기에 저장합니다.
        if (isTitleLogging) return;                   // 이미 로그인 시도 중이면 중복 시작하지 않습니다.
        if (IsLoggedIn) { LoadSceneWithFade(lobbySceneName); return; } // 이미 로그인되어 있다면 바로 로비로 갑니다.
        StartCoroutine(TitleLoginRoutine());
    }

    public void StartBattleRoyaleMatch()
    {
        if (!IsLoggedIn) { Debug.LogWarning("[매치 시작] 아직 로그인되지 않았습니다."); return; }
        if (matchStarting || IsConnected || isReconnecting || isWaitingInLobby) return; // 이미 진행 중이면 무시합니다.
        isIntentionalDisconnect = false; matchCancelRequested = false; pendingLoadGameScene = false; // 이전 표시들을 지웁니다.
        lobbyPlayerCount = 0; lastMatchError = "";
        wantConnection = true; matchStarting = true; // 연결 시도를 시작합니다.
        StartCoroutine(StartMatchRoutine());
    }

    public void CancelMatchmaking()
    {
        if (!IsMatchmaking) return;
        matchCancelRequested = true; isIntentionalDisconnect = true; wantConnection = false; // 취소 표시를 켭니다.
        reconnectRequested = false; pendingLoadGameScene = false; isWaitingInLobby = false; lobbyPlayerCount = 0;
        WebSocket oldSocket = websocket; websocket = null; // 참조를 먼저 비웁니다.
        if (oldSocket != null) CloseQuietly(oldSocket);    // 조용히 닫습니다.
        Debug.Log("[매칭 취소] 매칭을 취소하고 연결을 닫았습니다.");
    }

    private IEnumerator StartMatchRoutine()
    {
        bool ready = true;
        if (string.IsNullOrEmpty(sessionToken)) // 토큰이 없다면 먼저 로그인합니다.
        {
            bool loginOk = false;
            yield return LoginOnce(result => loginOk = result);
            ready = loginOk;
        }
        bool connected = false;
        if (ready && !matchCancelRequested)
        {
            yield return TryConnectOnce(result => connected = result); // 웹소켓 연결을 1번 시도합니다.
            if (!connected && authFailed && !matchCancelRequested) // 토큰이 거절되었다면 새 토큰으로 한 번 더 시도합니다.
            {
                sessionToken = "";
                bool reLoginOk = false;
                yield return LoginOnce(result => reLoginOk = result);
                if (reLoginOk && !matchCancelRequested) yield return TryConnectOnce(result => connected = result);
            }
        }
        matchStarting = false;
        if (matchCancelRequested) { wantConnection = false; isWaitingInLobby = false; yield break; } // 그 사이 취소했다면 끝냅니다.
        if (!connected)
        {
            wantConnection = false;
            lastMatchError = "서버에 연결하지 못했습니다. 잠시 후 다시 시도해 주세요.";
            Debug.LogWarning("[매치 시작] 서버에 연결하지 못했습니다. 로비에서 다시 시도해 주세요.");
            yield break;
        }
        isWaitingInLobby = SceneManager.GetActiveScene().name != gameSceneName; // 연결 성공: 로비 씬에서 매치 시작을 기다립니다.
    }

    public async void ReturnToLobby()
    {
        if (isReturningToLobby) return;
        isReturningToLobby = true; isIntentionalDisconnect = true; wantConnection = false; // 자동 재접속을 막습니다.
        reconnectRequested = false; isWaitingInLobby = false; pendingLoadGameScene = false;
        WebSocket oldSocket = websocket; websocket = null;
        LeaveArena();           // 아레나 오브젝트와 보관함을 정리합니다.
        ResetPredictionState(); // 예측 상태와 HUD 값을 처음으로 되돌립니다.
        matchEnded = false;
        if (oldSocket != null) { try { await oldSocket.Close(); } catch (Exception) { } } // 정상 종료 코드로 연결을 닫습니다.
        if (!isQuitting) LoadSceneWithFade(lobbySceneName); // 로비 씬으로 부드럽게 페이드 전환합니다.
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

    // SceneTransitionManager 를 통해 부드러운 페이드 인/아웃으로 씬을 전환합니다. (비상 시 기본 LoadScene 폴백)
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
        if (IsLoggedIn) yield break; // 이미 로그인된 상태라면 아무것도 하지 않습니다.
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
            loginAttempt = attempt; // 몇 번째 시도인지 UI 가 읽을 수 있게 기록합니다.
            if (isQuitting) { onDone(false); yield break; }
            bool ok = false;
            yield return LoginOnce(result => ok = result);
            if (ok) { onDone(true); yield break; }
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay); // 점점 길어지는 대기 시간입니다.
            Debug.Log("[로그인 재시도] " + attempt + "/" + maxReconnectAttempts + "번째 실패, " + delay + "초 후 다시 시도합니다.");
            yield return new WaitForSecondsRealtime(delay);
        }
        onDone(false);
    }

    // ===== 예측 상태 초기화 =====
    private void ResetPredictionState()
    {
        needSnapToServer = true; hasSpawn = false;  // 첫 스냅샷의 위치로 내 위치를 맞춥니다.
        history.Clear(); nextSeq = 1; lastSentDir = Vector2.zero;
        facingDir = new Vector2(0f, 1f); tickAccumulator = 0f; visualOffset = Vector3.zero;
        currentMult = 1f; myIsDead = false; matchEnded = false; lastMatchEnd = null; pendingChoices = null;
        spectateTargetId = 0;
        myHp = 0f; myMaxHp = 0f; myLevel = 0; myExp = 0; myNextExp = 0; myCardsText = "";
        Array.Clear(myCardLevels, 0, myCardLevels.Length);
        phase = 0; matchTime = 0f;
        hasPrevMy = false; otherHp.Clear(); mobHp.Clear(); // 재접속 직후 값 변화가 데미지로 오인되지 않게 합니다.
        prevMyLevel = 0; prevMyDead = false; activeMeteors.Clear();
        BattleVFXManager.ResetShake();
        if (myVisual != null) myVisual.SetDead(false);     // 내 캐릭터 사망 연출도 되돌립니다.
        ClearGemViews();
    }

    // ===== 고정 틱 =====
    private void RunFixedTick()
    {
        prevPredictedPos = predictedPos; // 화면 보간을 위해 이동 전 논리 위치를 저장합니다.
        Vector2 sendInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")); // 키보드 입력입니다.
        VirtualJoystick moveStick = VirtualJoystick.MoveStick;
        if (moveStick != null) sendInput += moveStick.Direction; // 이동 스틱 입력을 더합니다.
        if (sendInput.sqrMagnitude > 1f) sendInput = sendInput.normalized; // 길이를 1 로 줄입니다.
        if (enableCheatTestKeys && Input.GetKey(KeyCode.LeftShift)) sendInput *= speedHackMultiplier; // 안티치트 테스트용입니다.
        Vector2 dir = sendInput; // 예측에 쓰는 정규화 방향입니다.
        if (dir.sqrMagnitude > 1f) dir = dir.normalized; // 서버와 똑같이 길이를 1 로 맞춥니다.
        bool hasInput = dir.sqrMagnitude > 0.0001f;
        bool serverThinksMoving = lastSentDir.sqrMagnitude > 0.0001f;
        if (hasInput) facingDir = dir.normalized; // 바라보는 방향을 기억합니다. (오토에임이 적을 못 찾았을 때 쓰입니다)
        if (!hasInput && !serverThinksMoving) return; // 보낼 것이 없습니다.
        SendInputTick(hasInput ? sendInput : Vector2.zero, hasInput ? dir : Vector2.zero);
    }

    private float CurrentStepMult() { return (myIsDead || matchEnded) ? 0f : currentMult; } // 죽었거나 매치가 끝났다면 이동하지 않습니다.

    private void SendInputTick(Vector2 rawInput, Vector2 dir)
    {
        if (nextSeq == 0) nextSeq = 1; // 번호가 한 바퀴 돌아 0 이 되면 1 로 건너뜁니다.
        uint seq = nextSeq++;
        float mult = CurrentStepMult();
        predictedPos = StepPosition(predictedPos, dir, mult); // 서버 응답을 기다리지 않고 1틱 분량만 이동합니다.
        history.Add(new InputRecord { seq = seq, dir = dir, mult = mult, endPos = predictedPos }); // 입력 기록을 남깁니다.
        if (history.Count > maxHistory) history.RemoveAt(0);
        lastSentDir = dir;
        ClientMessage msg = new ClientMessage { Input = new PlayerInput { InputX = rawInput.x, InputZ = rawInput.y, SequenceId = seq } };
        SendBytes(msg.ToByteArray()); // 좌표는 보내지 않고 입력만 보냅니다.
    }

    private Vector3 StepPosition(Vector3 pos, Vector2 dir, float mult)
    {
        float step = moveSpeed * fixedTickInterval * mult;                // 한 틱에 움직이는 거리입니다.
        pos.x = Mathf.Clamp(pos.x + dir.x * step, -mapLimitX, mapLimitX); // 좌우 이동 후 가로 맵 경계 안으로 가둡니다.
        pos.z = Mathf.Clamp(pos.z + dir.y * step, -mapLimitZ, mapLimitZ); // 앞뒤 이동 후 세로 맵 경계 안으로 가둡니다.
        return pos;
    }

    // ===== 공격 입력 =====
    private void HandleAttackInput()
    {
        VirtualJoystick aimStick = VirtualJoystick.AimStick;
        if (myIsDead || matchEnded) { if (aimStick != null) aimStick.ClearTap(); return; } // 죽었거나 매치가 끝났다면 공격하지 않습니다.
        bool mouseHeld = Input.GetMouseButton(0) && Input.touchCount == 0; // 터치 중에는 마우스 공격을 무시합니다.
        if (mouseHeld && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) mouseHeld = false; // UI 위 클릭은 공격이 아닙니다.
        bool spaceHeld = Input.GetKey(KeyCode.Space);
        bool stickManual = aimStick != null && aimStick.IsPressed && aimStick.IsDragging;
        bool stickAuto = aimStick != null && aimStick.IsPressed && !aimStick.IsDragging;
        bool stickTap = aimStick != null && aimStick.HasPendingTap;
        if (!mouseHeld && !spaceHeld && !stickManual && !stickAuto && !stickTap) return; // 아무 공격 입력도 없다면 끝냅니다.
        if (Time.time < nextAttackSendTime) return; // 아직 보낼 시간이 아니라면 기다립니다.

        Vector2 aim; bool autoAim; // 보낼 조준 방향과 오토에임 여부입니다.
        if (stickManual) { aim = aimStick.AimDirection; autoAim = false; }
        else if (mouseHeld) { aim = GetAimDirection(); autoAim = false; }
        else { aim = spaceHeld ? GetAimDirection() : Vector2.zero; autoAim = true; }
        if (aim.sqrMagnitude < 0.0001f)
        {
            if (!autoAim) return;   // 수동 조준인데 방향이 없으면 보내지 않습니다.
            aim = facingDir;        // 오토에임이면 마지막으로 바라본 방향을 참고용으로 보냅니다.
        }
        else facingDir = aim.normalized; // 조준한 방향을 바라보는 방향으로 기억합니다.
        nextAttackSendTime = Time.time + attackSendInterval;
        if (aimStick != null) aimStick.ClearTap();

        if (myVisual != null) // [18.5] 쏘는 방향으로 즉시 몸을 돌리고 공격 모션을 재생합니다.
        {
            myVisual.SetLookDirection(new Vector3(aim.x, 0f, aim.y)); // 조준 방향을 알립니다.
            myVisual.TriggerAttack();                                 // 공격 모션을 재생합니다. (너무 잦으면 컨트롤러가 걸러 줍니다)
        }
        ClientMessage msg = new ClientMessage { Attack = new PlayerAttack { DirX = aim.x, DirZ = aim.y, IsAutoAim = autoAim } };
        SendBytes(msg.ToByteArray());
    }

    private Vector2 GetAimDirection()
    {
        Camera cam = Camera.main;
        if (cam == null) return Vector2.zero;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition); // 마우스 위치에서 쏘는 광선입니다.
        Plane ground = new Plane(Vector3.up, new Vector3(0f, predictedPos.y, 0f)); // 내 캐릭터 높이의 수평 바닥면입니다.
        float enter;
        if (!ground.Raycast(ray, out enter)) return Vector2.zero;
        Vector3 hit = ray.GetPoint(enter);
        Vector2 d = new Vector2(hit.x - predictedPos.x, hit.z - predictedPos.z);
        return d.sqrMagnitude < 0.0001f ? Vector2.zero : d.normalized;
    }

    private void HandleCardKeys()
    {
        if (pendingChoices == null) return;
        int index = -1;
        if (Input.GetKeyDown(KeyCode.Alpha1)) index = 0;
        else if (Input.GetKeyDown(KeyCode.Alpha2)) index = 1;
        else if (Input.GetKeyDown(KeyCode.Alpha3)) index = 2;
        if (index >= 0 && index < pendingChoices.Count) SendSelectCard(index);
    }

    public void SendSelectCard(int index)
    {
        if (pendingChoices == null || index < 0 || index >= pendingChoices.Count) return;
        ClientMessage msg = new ClientMessage { SelectCard = new SelectCard { CardIndex = index } };
        SendBytes(msg.ToByteArray());
        AudioManager.Sfx(SfxType.CardSelect); // 카드 선택 효과음을 재생합니다.
        Debug.Log("[카드 선택] " + index + "번 카드를 선택했습니다.");
        pendingChoices = null; // 선택 대기를 지웁니다.
    }

    // ===== 내 캐릭터의 화면 위치 갱신 ([18.5] 회전은 PlayerVisualController 가 합니다) =====
    private void SyncMyTransform(float dt)
    {
        if (!hasSpawn) return; // 서버가 정해 준 시작 위치를 아직 받지 못했다면 건드리지 않습니다.
        visualOffset *= Mathf.Exp(-offsetDecay * dt); // 화면상의 어긋남을 0 으로 줄입니다.
        if (visualOffset.sqrMagnitude < 0.000001f) visualOffset = Vector3.zero;
        float alpha = Mathf.Clamp01(tickAccumulator / fixedTickInterval); // 현재 틱이 얼마나 진행됐는지(0~1)입니다.
        Vector3 smoothPos = Vector3.Lerp(prevPredictedPos, predictedPos, alpha); // 직전 틱과 현재 틱 사이를 이어 줍니다.
        if (myCharacter != null) myCharacter.position = smoothPos + visualOffset; // 화면 위치 = 보간된 논리 위치 + 줄어드는 어긋남입니다.
    }

    // ===== Y축 기준 부드러운 회전 도우미 (이제 투사체에만 씁니다) =====
    private void RotateToward(Transform t, Vector3 flatDir, float dt)
    {
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude < 0.0001f) return;
        Quaternion want = Quaternion.LookRotation(flatDir.normalized, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f);
        t.rotation = Quaternion.Slerp(t.rotation, want, 1f - Mathf.Exp(-rotateLerpSpeed * dt));
    }

    // ===== 상대, 몬스터, 투사체를 부드럽게 움직입니다 ([18.5] 캐릭터/몬스터 회전은 컨트롤러가 합니다) =====
    private void SmoothMoveOthers(float dt)
    {
        float tPlayer = 1f - Mathf.Exp(-otherPlayerLerpSpeed * dt);
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            if (pair.Value == null) continue;
            Vector3 target;
            if (targetPositions.TryGetValue(pair.Key, out target))
                pair.Value.transform.position = Vector3.Lerp(pair.Value.transform.position, target, tPlayer); // 목표로 조금 이동합니다.
        }
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.go == null || !v.go.activeSelf || v.dead) continue;
            float speed = (v.kind == 3 && v.bossState == 2) ? bossChargeLerpSpeed : mobLerpSpeed; // [19.1] 보스 돌진 중에는 빠르게 보간합니다.
            float tMob = 1f - Mathf.Exp(-speed * dt);
            v.go.transform.position = Vector3.Lerp(v.go.transform.position, v.target, tMob);
        }
        float tProj = 1f - Mathf.Exp(-projectileLerpSpeed * dt);
        foreach (KeyValuePair<long, ProjView> pair in projViews)
        {
            ProjView v = pair.Value;
            if (v.go == null) continue;
            Vector3 cur = v.go.transform.position;
            Vector3 toTarget = v.target - cur;
            if (toTarget.x * toTarget.x + toTarget.z * toTarget.z > 0.0004f) RotateToward(v.go.transform, toTarget, dt * 3f); // 투사체는 날아가는 방향을 빠르게 봅니다.
            v.go.transform.position = Vector3.Lerp(cur, v.target, tProj);
        }
    }

    // ===== 자폭 경고/광폭화 몬스터 깜빡임 =====
    private void UpdateMobBlink()
    {
        float blink = Mathf.PingPong(Time.time * 6f, 1f); // 0~1 을 왕복하는 값입니다.
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.rend == null || v.dead) continue; // 그리기 도구가 없거나 죽었다면 건너뜁니다.
            if (v.fusing) { SetRendColor(v.rend, Color.Lerp(v.baseColor, Color.red, blink)); v.blinkApplied = true; } // 경고 중이면 붉게 깜빡입니다.
            else if (v.blinkApplied) { SetRendColor(v.rend, v.baseColor); v.blinkApplied = false; } // 경고가 끝났다면 원래 색으로 되돌립니다.
        }
    }

    // ===== C09 수호 구체 공전 =====
    private void UpdateOrbs()
    {
        float sinceSnap = Mathf.Min(Time.time - lastSnapshotTime, fixedTickInterval * 2f);
        float tickF = lastServerTick + sinceSnap / fixedTickInterval; // 소수점이 있는 현재 틱입니다.
        List<long> removeIds = new List<long>();
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews)
        {
            int lv;
            if (!orbLevels.TryGetValue(pair.Key, out lv) || lv <= 0) removeIds.Add(pair.Key); // 레벨이 없으면 지웁니다.
        }
        foreach (long id in removeIds)
        {
            foreach (GameObject orb in orbViews[id]) { if (orb != null) Destroy(orb); }
            orbViews.Remove(id);
        }
        foreach (KeyValuePair<long, int> pair in orbLevels)
        {
            if (pair.Value <= 0) continue;
            Vector3 center; bool visible = true;
            if (pair.Key == MyPlayerId) { center = myCharacter != null ? myCharacter.position : predictedPos; visible = !myIsDead; } // 나라면 죽었을 때 숨깁니다.
            else
            {
                GameObject go;
                if (!otherPlayers.TryGetValue(pair.Key, out go) || go == null) continue;
                center = go.transform.position;
                visible = !otherDead.Contains(pair.Key); // [18.5] 죽은 상대의 구체는 숨깁니다.
            }
            int n = pair.Value + 1; // 구체 개수입니다. (레벨 1 = 2개, 2 = 3개, 3 = 4개)
            List<GameObject> list;
            if (!orbViews.TryGetValue(pair.Key, out list)) { list = new List<GameObject>(); orbViews[pair.Key] = list; }
            while (list.Count < n) list.Add(CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(0.3f, 1f, 1f, 1f), Vector3.one * 0.8f));
            while (list.Count > n) { GameObject extra = list[list.Count - 1]; if (extra != null) Destroy(extra); list.RemoveAt(list.Count - 1); }
            for (int i = 0; i < n; i++)
            {
                if (list[i] == null) continue;
                list[i].SetActive(visible);
                float a = tickF * orbStep + 2f * Mathf.PI * i / n; // 서버와 같은 각도 공식입니다.
                list[i].transform.position = new Vector3(center.x + orbOrbit * Mathf.Cos(a), center.y, center.z + orbOrbit * Mathf.Sin(a));
            }
        }
    }

    // ===== 안전 구역 선과 경계 벽/덮개 =====
    private void UpdateSafeBoundLine(float dt)
    {
        float k = 1f - Mathf.Exp(-10f * dt);
        displayedSafeBoundX = Mathf.Lerp(displayedSafeBoundX, targetSafeBoundX, k); // 가로 목표 값 쪽으로 부드럽게 따라갑니다.
        displayedSafeBoundZ = Mathf.Lerp(displayedSafeBoundZ, targetSafeBoundZ, k); // 세로 목표 값 쪽으로 부드럽게 따라갑니다.
        SetRectLine(safeBoundLine, displayedSafeBoundX, displayedSafeBoundZ);
        UpdateZoneVisuals(displayedSafeBoundX, displayedSafeBoundZ);
    }

    private LineRenderer CreateSquareLine(string objName, Color color, float width)
    {
        GameObject go = new GameObject(objName);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.loop = true; lr.positionCount = 4; lr.useWorldSpace = true; lr.widthMultiplier = width; // 꼭짓점 4개짜리 사각형입니다.
        lr.material = MakeMaterial(color);
        lr.startColor = color; lr.endColor = color;
        return lr;
    }

    private void SetRectLine(LineRenderer lr, float halfX, float halfZ)
    {
        if (lr == null) return;
        float y = 0.08f; // 바닥에 묻히지 않게 살짝 띄웁니다.
        lr.SetPosition(0, new Vector3(-halfX, y, -halfZ));
        lr.SetPosition(1, new Vector3(-halfX, y, halfZ));
        lr.SetPosition(2, new Vector3(halfX, y, halfZ));
        lr.SetPosition(3, new Vector3(halfX, y, -halfZ));
    }

    // ===== 아레나 비주얼(바닥, 경계 벽, 바깥 덮개) =====
    private void CreateArenaVisuals()
    {
        DestroyArenaVisuals();
        arenaVisualsRoot = new GameObject("ArenaVisuals"); // 모두를 묶을 부모입니다.
        if (createGuideFloor) // 가이드 바닥을 만들도록 설정되어 있다면 (3D 맵 에셋을 쓰면 끄세요)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "GuideFloor";
            Collider fc = floor.GetComponent<Collider>(); if (fc != null) Destroy(fc);
            floor.transform.SetParent(arenaVisualsRoot.transform, false);
            floor.transform.position = new Vector3(0f, -0.02f, 0f);
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 눕힙니다.
            floor.transform.localScale = new Vector3(mapLimitX * 2f, mapLimitZ * 2f, 1f); // 100m x 50m 입니다.
            Material mat = MakeMaterial(Color.white);
            mat.mainTexture = MakeGridTexture();
            mat.mainTextureScale = new Vector2(mapLimitX * 2f / 5f, mapLimitZ * 2f / 5f); // 5m 간격으로 반복합니다.
            floor.GetComponent<Renderer>().material = mat;
        }
        for (int i = 0; i < 4; i++)
        {
            if (showZoneWalls) zoneWalls[i] = MakeBox("ZoneWall_" + i, zoneWallColor);
            if (showOutsideTint) outsideTints[i] = MakeBox("OutsideTint_" + i, outsideTintColor);
        }
    }

    private Texture2D MakeGridTexture()
    {
        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, (x < 2 || y < 2) ? guideLineColor : guideFloorColor); // 테두리 2픽셀이 선입니다.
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
        box.GetComponent<Renderer>().material = MakeMaterial(color);
        return box;
    }

    private void UpdateZoneVisuals(float halfX, float halfZ)
    {
        float h = zoneWallHeight, th = 0.15f;                     // 벽 높이, 벽 두께입니다.
        float outerX = Mathf.Max(0f, mapLimitX - halfX);          // 가로 안전 구역 밖 띠의 두께입니다.
        float outerZ = Mathf.Max(0f, mapLimitZ - halfZ);          // 세로 안전 구역 밖 띠의 두께입니다.
        SetBox(zoneWalls[0], new Vector3(0f, h * 0.5f, halfZ), new Vector3(halfX * 2f, h, th));   // 북(+z)
        SetBox(zoneWalls[1], new Vector3(0f, h * 0.5f, -halfZ), new Vector3(halfX * 2f, h, th));  // 남(-z)
        SetBox(zoneWalls[2], new Vector3(halfX, h * 0.5f, 0f), new Vector3(th, h, halfZ * 2f));   // 동(+x)
        SetBox(zoneWalls[3], new Vector3(-halfX, h * 0.5f, 0f), new Vector3(th, h, halfZ * 2f));  // 서(-x)
        float midX = halfX + outerX * 0.5f, midZ = halfZ + outerZ * 0.5f, flat = 0.04f;            // 띠의 중심 거리와 덮개 두께입니다.
        SetBox(outsideTints[0], new Vector3(0f, flat, midZ), new Vector3(mapLimitX * 2f, flat, outerZ));
        SetBox(outsideTints[1], new Vector3(0f, flat, -midZ), new Vector3(mapLimitX * 2f, flat, outerZ));
        SetBox(outsideTints[2], new Vector3(midX, flat, 0f), new Vector3(outerX, flat, halfZ * 2f));
        SetBox(outsideTints[3], new Vector3(-midX, flat, 0f), new Vector3(outerX, flat, halfZ * 2f));
    }

    private void SetBox(GameObject box, Vector3 pos, Vector3 scale)
    {
        if (box == null) return;
        bool visible = scale.x > 0.01f && scale.y > 0.001f && scale.z > 0.01f; // 크기가 0 이면 숨깁니다.
        if (box.activeSelf != visible) box.SetActive(visible);
        if (!visible) return;
        box.transform.position = pos;
        box.transform.localScale = scale;
    }

    private void DestroyArenaVisuals()
    {
        if (arenaVisualsRoot != null) Destroy(arenaVisualsRoot); // 부모를 지우면 자식도 함께 지워집니다.
        arenaVisualsRoot = null;
        for (int i = 0; i < 4; i++) { zoneWalls[i] = null; outsideTints[i] = null; }
    }

    private Material MakeMaterial(Color color)
    {
        Shader sh = Shader.Find("Sprites/Default"); // 어떤 렌더 파이프라인에서도 투명도가 되는 단순 셰이더입니다.
        Material mat = sh != null ? new Material(sh) : new Material(Shader.Find("Standard"));
        mat.color = color;
        return mat;
    }

    private GameObject CreatePrimitiveVisual(PrimitiveType type, Color color, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Collider col = go.GetComponent<Collider>(); if (col != null) Destroy(col); // 판정은 서버가 하므로 충돌을 없앱니다.
        go.transform.localScale = scale;
        Renderer rend = go.GetComponent<Renderer>(); if (rend != null) rend.material = MakeMaterial(color);
        return go;
    }

    // ===== 로그인 1회 시도 (HTTP) =====
    private IEnumerator LoginOnce(Action<bool> onDone)
    {
        if (string.IsNullOrEmpty(deviceId))
        {
            deviceId = SystemInfo.deviceUniqueIdentifier; // 이 기기의 고유 ID 입니다.
#if UNITY_EDITOR
            deviceId = deviceId + "_" + UnityEngine.Random.Range(1000, 10000); // 에디터 멀티 테스트용 무작위 번호입니다.
            Debug.Log("[에디터 테스트] 가상 기기 ID = " + deviceId);
#endif
        }
        LoginRequest loginReq = new LoginRequest { DeviceId = deviceId };
        byte[] bodyBytes = loginReq.ToByteArray();
        Debug.Log($"[유니티 전송] URL='{httpBaseUrl}/login', 바이트={bodyBytes.Length}, ID='{loginReq.DeviceId}'");
        using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/login", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyBytes);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/x-protobuf");
            request.timeout = 5; // 5초 안에 답하지 않으면 실패입니다.
#if UNITY_EDITOR
            if (allowSelfSignedInEditor) { request.certificateHandler = new DevAcceptAllCertificates(); request.disposeCertificateHandlerOnDispose = true; }
#endif
            yield return request.SendWebRequest();
            if (request.responseCode == 401) // 서버가 401 을 돌려줬다면
            {
                sessionToken = ""; authFailed = true;
                Debug.LogWarning("[보안] 로그인 요청이 401(인증 실패)로 거절되었습니다.");
                onDone(false); yield break;
            }
            if (request.result != UnityWebRequest.Result.Success) // 통신 자체가 실패했다면
            {
                Debug.LogWarning("[로그인 실패] 서버 통신 오류: " + request.error);
                onDone(false); yield break;
            }
            LoginResponse loginRes;
            try { loginRes = LoginResponse.Parser.ParseFrom(request.downloadHandler.data); } // 응답 양식으로 개봉합니다.
            catch (Exception e) { Debug.LogError("[로그인 실패] 응답 해석 오류: " + e.Message); onDone(false); yield break; }
            if (!loginRes.Success || string.IsNullOrEmpty(loginRes.SessionToken)) // 서버가 실패라고 답했다면
            {
                Debug.LogError("[로그인 거절] " + loginRes.Message);
                onDone(false); yield break;
            }
            MyPlayerId = loginRes.PlayerId; sessionToken = loginRes.SessionToken; // 번호와 새 토큰을 저장합니다.
            authFailed = false; IsLoggedIn = true;
            Debug.Log("[로그인 성공] 내 플레이어 번호 = " + MyPlayerId + " / 새 토큰 수령 완료");
        }
        onDone(true);
    }

    // ===== 웹소켓 연결 1회 시도 =====
    private async void ConnectWebSocket()
    {
        WebSocket oldSocket = websocket; websocket = null; // 이전 연결 참조를 비웁니다.
        if (oldSocket != null) CloseQuietly(oldSocket);
        socketClosedFlag = false; authFailed = false;
        WebSocket socket;
#if UNITY_WEBGL && !UNITY_EDITOR
        socket = new WebSocket(wsUrl + "?token=" + UnityWebRequest.EscapeURL(sessionToken)); // WebGL 은 헤더를 못 붙여서 주소로 보냅니다.
#else
        Dictionary<string, string> headers = new Dictionary<string, string>();
        headers["Authorization"] = "Bearer " + sessionToken; // 토큰을 HTTP 헤더에 숨겨서 보냅니다.
        socket = new WebSocket(wsUrl, headers);
#endif
        websocket = socket;
        socket.OnOpen += () =>
        {
            if (socket != websocket) { CloseQuietly(socket); return; } // 교체된 옛 통로가 뒤늦게 열렸다면 바로 닫습니다.
            Debug.Log("[WebSocket] 서버 인증 통과 및 실시간 연결 성공!");
            connectionJustOpened = true;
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
            if (socket != websocket) return; // 교체되었거나 일부러 닫은 옛 통로의 알림은 무시합니다.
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

    private async void CloseQuietly(WebSocket socket) { try { await socket.Close(); } catch (Exception) { } } // 이미 닫혀 있는 등의 오류는 무시합니다.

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
            if (isQuitting || isIntentionalDisconnect || !wantConnection) { isReconnecting = false; yield break; } // 그만둬야 하는 상태라면 끝냅니다.
            bool needLogin = !IsLoggedIn || string.IsNullOrEmpty(sessionToken) || authFailed || (attempt > 1 && attempt % reLoginEvery == 0);
            if (needLogin)
            {
                sessionToken = "";
                bool loginOk = false;
                yield return LoginOnce(result => loginOk = result);
                if (!loginOk) continue; // 실패했다면 다음 시도로 넘어갑니다.
            }
            bool connected = false;
            yield return TryConnectOnce(result => connected = result);
            if (!connected && authFailed) // 토큰이 거절되었다면 즉시 재로그인 후 다시 연결합니다.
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
        isReconnecting = false; // 모든 시도에 실패했다면 포기합니다.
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
        if (!paused && IsLoggedIn && !IsConnected && ShouldAutoReconnect()) reconnectRequested = true; // 앱으로 돌아왔는데 끊겨 있다면 재접속을 요청합니다.
    }

    // ===== 서버 패킷 처리 =====
    private void HandleServerMessage(byte[] bytes)
    {
        if (!Application.isPlaying) return;
        if (!arenaReady) // 아레나가 아직 준비되지 않았다면
        {
            if (isWaitingInLobby) // 로비에서 매치 시작을 기다리는 중이라면 스냅샷은 인원 확인에만 씁니다.
            {
                try
                {
                    ServerMessage peek = ServerMessage.Parser.ParseFrom(bytes);
                    if (peek.PayloadCase == ServerMessage.PayloadOneofCase.Snapshot)
                    {
                        lobbyPlayerCount = peek.Snapshot.Players.Count;
                        if (peek.Snapshot.Phase >= 1) pendingLoadGameScene = true; // 매치가 시작되었다면 인게임 씬으로 넘어갑니다.
                        return;
                    }
                }
                catch (Exception) { }
            }
            if (pendingMessages.Count < maxPendingMessages) pendingMessages.Add(bytes); // 나중에 처리하도록 보관합니다.
            return;
        }
        ServerMessage msg;
        try { msg = ServerMessage.Parser.ParseFrom(bytes); }
        catch (Exception e) { Debug.LogWarning("[WebSocket] 서버 패킷 해석 실패: " + e.Message); return; }
        switch (msg.PayloadCase) // 종류에 따라 처리를 나눕니다.
        {
            case ServerMessage.PayloadOneofCase.Snapshot: HandleSnapshot(msg.Snapshot); break;
            case ServerMessage.PayloadOneofCase.Enter: HandleEnter(msg.Enter); break;
            case ServerMessage.PayloadOneofCase.Leave: RemoveOtherPlayer(msg.Leave.PlayerId); break;
            case ServerMessage.PayloadOneofCase.Correction: HandleCorrection(msg.Correction); break;
            case ServerMessage.PayloadOneofCase.SpawnGem: HandleSpawnGem(msg.SpawnGem); break;
            case ServerMessage.PayloadOneofCase.CollectGem: HandleCollectGem(msg.CollectGem); break;
            case ServerMessage.PayloadOneofCase.LevelUpChoices: HandleLevelUpChoices(msg.LevelUpChoices); break;
            case ServerMessage.PayloadOneofCase.MatchEnd: HandleMatchEnd(msg.MatchEnd); break;
            default: break;
        }
    }

    private void HandleCorrection(PositionCorrection correction)
    {
        if (correction.Position == null) return;
        Vector3 correctedPos = new Vector3(correction.Position.X, correction.Position.Y, correction.Position.Z);
        predictedPos = correctedPos; prevPredictedPos = correctedPos; visualOffset = Vector3.zero; history.Clear();
        Debug.LogWarning("[안티치트] 서버에 의해 위치가 보정되었습니다 -> " + correctedPos);
        OnPositionCorrected?.Invoke(correctedPos);
    }

    private void HandleSpawnGem(SpawnGem g)
    {
        if (g.Position == null || gemViews.ContainsKey(g.GemId)) return; // 위치가 없거나 이미 있는 보석이면 무시합니다.
        Vector3 pos = new Vector3(g.Position.X, 0.3f, g.Position.Z); // 바닥에서 살짝 띄운 위치입니다.
        GameObject go;
        if (expGemPrefab != null) go = Instantiate(expGemPrefab, pos, Quaternion.identity);
        else { go = CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(1f, 0.9f, 0.1f, 1f), Vector3.one * 0.5f); go.transform.position = pos; }
        go.name = "Gem_" + g.GemId;
        gemViews[g.GemId] = go;
    }

    private void HandleCollectGem(CollectGem c)
    {
        GameObject go;
        if (gemViews.TryGetValue(c.GemId, out go))
        {
            if (go != null)
            {
                BattleVFXManager.GemCollect(go.transform.position);
                AudioManager.SfxAt(SfxType.Pickup, go.transform.position);
                Destroy(go);
            }
            gemViews.Remove(c.GemId);
        }
        if (c.CollectorId == MyPlayerId) Debug.Log("[보석] 내가 보석 " + c.GemId + " 을(를) 주웠습니다.");
    }

    private void ClearGemViews()
    {
        foreach (KeyValuePair<long, GameObject> pair in gemViews) { if (pair.Value != null) Destroy(pair.Value); }
        gemViews.Clear();
    }

    private void HandleLevelUpChoices(LevelUpChoices c)
    {
        if (c.TargetPlayerId != MyPlayerId) return; // 내 것이 아니면 무시합니다.
        pendingChoices = new List<string>(c.CardIds);
        levelUpChoiceStartTime = Time.time;
        Debug.Log("[레벨업] 카드 선택지: " + string.Join(", ", pendingChoices) + "  (10초 안에 안 고르면 0번 자동 선택)");
        OnLevelUpChoices?.Invoke(pendingChoices);
    }

    private void HandleMatchEnd(MatchEnd end)
    {
        matchEnded = true; lastMatchEnd = end; pendingChoices = null;
        AudioManager.MatchEnded(end.WinnerId == MyPlayerId); // BGM 페이드아웃 및 승리 시 승리음 재생
        Debug.Log("[매치 종료] 우승자 = " + end.WinnerId);
        foreach (RankEntry r in end.Rankings) Debug.Log("  " + r.Rank + "위  플레이어 " + r.PlayerId + "  생존 " + r.SurviveTime.ToString("F1") + "초  킬 " + r.Kills);
        OnMatchEnded?.Invoke(end);
    }

    // ===== 방 스냅샷 처리 =====
    private void HandleSnapshot(RoomSnapshot snapshot)
    {
        lastServerTick = snapshot.ServerTick; lastSnapshotTime = Time.time; // 서버 틱과 받은 시각을 기억합니다.
        phase = snapshot.Phase; matchTime = snapshot.MatchTime;
        AudioManager.Phase(phase);  // 페이즈 변화에 맞춰 전투/보스 BGM 자동 전환
        targetSafeBoundX = snapshot.SafeBoundX > 0f ? snapshot.SafeBoundX : snapshot.SafeBound; // 가로 안전 구역 목표 크기입니다.
        targetSafeBoundZ = snapshot.SafeBoundZ > 0f ? snapshot.SafeBoundZ : snapshot.SafeBound; // 세로 안전 구역 목표 크기입니다.
        HashSet<long> idsInSnapshot = new HashSet<long>(); // 이번 스냅샷에 있는 상대 플레이어 번호들입니다.
        HashSet<long> allIds = new HashSet<long>();        // 이번 스냅샷의 모든 플레이어 번호입니다.

        foreach (PlayerState p in snapshot.Players)
        {
            if (p.Position == null) continue;
            allIds.Add(p.PlayerId);
            Vector3 pos = new Vector3(p.Position.X, p.Position.Y, p.Position.Z);
            orbLevels[p.PlayerId] = (p.CardLevels != null && p.CardLevels.Count > 8) ? p.CardLevels[8] : 0; // C09 수호 구체 레벨입니다.

            if (p.PlayerId == MyPlayerId) // 나 자신이라면
            {
                TrackMyChanges(p); // 값을 덮어쓰기 전에 이전 값과 비교해 글자를 띄웁니다.
                myIsDead = p.IsDead;
                if (myVisual != null) myVisual.SetDead(myIsDead); // [18.5] 사망 모션과 링을 동기화합니다.
                currentMult = p.MoveSpeedMult > 0f ? p.MoveSpeedMult : 1f;
                myHp = p.Hp; myMaxHp = p.MaxHp; myLevel = p.Level; myExp = p.Exp; myNextExp = p.NextExp;
                myCardsText = string.Join(",", p.ActiveCards);
                for (int ci = 0; ci < myCardLevels.Length; ci++) myCardLevels[ci] = (p.CardLevels != null && ci < p.CardLevels.Count) ? p.CardLevels[ci] : 0;
                ReconcileWithServer(pos, p.LastProcessedSeq); // 서버가 확정한 내 위치로 재조정합니다.
                continue;
            }

            idsInSnapshot.Add(p.PlayerId);
            GameObject existing;
            bool found = otherPlayers.TryGetValue(p.PlayerId, out existing) && existing != null;
            if (!found) existing = SpawnOtherPlayer(p.PlayerId, pos); // 화면에 없다면 새로 만듭니다.
            else targetPositions[p.PlayerId] = pos;                   // 있으면 목표 위치만 갱신합니다.

            float prevHp;
            if (found && otherHp.TryGetValue(p.PlayerId, out prevHp) && prevHp > 0f)
            {
                Vector3 head = pos + Vector3.up * floatingTextHeight;
                if (p.Hp < prevHp - 0.01f)
                {
                    SpawnFloating(head, "-" + Mathf.CeilToInt(prevHp - p.Hp), damageColor);
                    BattleVFXManager.Flash(existing, Color.white);  // 상대 플레이어 하얀 피격 플래시
                    AudioManager.SfxAt(SfxType.Hit, pos); // 적중 효과음
                }
                else if (p.Hp > prevHp + 0.01f && !p.IsDead) SpawnFloating(head, "+" + Mathf.CeilToInt(p.Hp - prevHp), healColor);
            }
            otherHp[p.PlayerId] = p.Hp;

            if (p.IsDead) otherDead.Add(p.PlayerId); else otherDead.Remove(p.PlayerId); // [18.5] 죽음 목록을 갱신합니다. (더 이상 SetActive 로 숨기지 않습니다)
            PlayerVisualController ov;
            if (otherVisuals.TryGetValue(p.PlayerId, out ov) && ov != null) ov.SetDead(p.IsDead); // [18.5] 사망 모션/링/숨김은 컨트롤러가 맡습니다.

            WorldHealthBar otherBar;
            if (otherBars.TryGetValue(p.PlayerId, out otherBar) && otherBar != null) otherBar.SetInfo(p.Level, p.Hp, p.MaxHp, !p.IsDead);
            OnOtherPlayerMoved?.Invoke(p.PlayerId, pos);
        }

        List<long> toRemove = new List<long>();
        foreach (long id in otherPlayers.Keys) { if (!idsInSnapshot.Contains(id)) toRemove.Add(id); }
        foreach (long id in toRemove) RemoveOtherPlayer(id);
        List<long> orbRemove = new List<long>();
        foreach (long id in orbLevels.Keys) { if (!allIds.Contains(id)) orbRemove.Add(id); }
        foreach (long id in orbRemove) orbLevels.Remove(id);

        SyncMobs(snapshot.Mobs, snapshot.ServerTick); // [19.1] 보스 투사체 판별/시선 연동을 위해 몬스터를 먼저 동기화합니다.
        SyncProjectiles(snapshot.Projectiles);
        SyncMeteors(snapshot.Meteors, snapshot.ServerTick);
    }

    // ===== [19.1] 보스 투사체 소유자 판별 도우미 =====
    private bool IsBossProjectileOwner(long ownerId, out MobView bossView)
    {
        MobView mv;
        if (mobViews.TryGetValue(ownerId, out mv) && mv != null && mv.kind == 3)
        {
            bossView = mv; // 스폰된 보스 MobId 와 직접 일치합니다.
            return true;
        }
        if (ownerId >= BossOwnerIdThreshold)
        {
            bossView = null;
            foreach (MobView candidate in mobViews.Values)
            {
                if (candidate != null && candidate.kind == 3 && !candidate.dead && candidate.go != null)
                {
                    bossView = candidate; // 보스 ID 대역일 때 살아 있는 보스 비주얼을 연결합니다.
                    break;
                }
            }
            return true;
        }
        bossView = null;
        return false;
    }

    // ===== [19.1] 보스 전용 투사체 프리팹 미연결 시 쓰는 붉은/자주색 2중 에너지탄 폴백 =====
    private GameObject CreateBossProjectileFallback(Vector3 pos)
    {
        GameObject root = CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(1f, 0.15f, 0.45f, 1f), Vector3.one); // 중심 코어 구체입니다.
        root.transform.position = pos;
        GameObject aura = CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(0.85f, 0.05f, 0.6f, 0.42f), Vector3.one * 1.45f); // 반투명 외곽 오라입니다.
        aura.name = "Aura";
        aura.transform.SetParent(root.transform, false);
        aura.transform.localPosition = Vector3.zero;
        return root;
    }

    // ===== 투사체 ([18.5]/[19.1] 상대·보스 투사체가 처음 나타나면 방향 회전과 공격 모션을 연동합니다) =====
    private void SyncProjectiles(IList<ProjectileState> list)
    {
        HashSet<long> seen = new HashSet<long>();
        bool bossAimedThisTick = false; // 한 틱에 여러 발을 퍼부을 때 보스 회전이 흔들리지 않도록 1회만 회전시킵니다.
        foreach (ProjectileState ps in list)
        {
            if (ps.Position == null) continue;
            seen.Add(ps.ProjectileId);
            Vector3 pos = new Vector3(ps.Position.X, 0.5f, ps.Position.Z);
            ProjView v;
            if (!projViews.TryGetValue(ps.ProjectileId, out v) || v.go == null) // 화면에 없다면
            {
                MobView bossView;
                bool isBossProj = IsBossProjectileOwner(ps.OwnerId, out bossView); // [19.1] 보스 투사체 여부를 확인합니다.
                bool mine = !isBossProj && ps.OwnerId == MyPlayerId;
                GameObject go; bool scaleToServer;

                if (isBossProj)
                {
                    if (bossProjectilePrefab != null)
                    {
                        go = Instantiate(bossProjectilePrefab, pos, Quaternion.identity);
                        scaleToServer = scalePrefabToServerRadius;
                    }
                    else
                    {
                        go = CreateBossProjectileFallback(pos); // 프리팹이 비어 있어도 붉은/자주색 대형 에너지탄으로 즉시 표시됩니다.
                        scaleToServer = true;
                    }
                    go.name = "BossProjectile_" + ps.ProjectileId;
                    BattleVFXManager.BossMuzzle(pos);             // 보스 전용 발사 불꽃입니다.
                    AudioManager.SfxAt(SfxType.BossShoot, pos);   // 보스 전용 발사 효과음입니다.

                    if (bossView != null && bossView.go != null && !bossView.dead && bossView.visual != null)
                    {
                        if (!bossAimedThisTick && bossView.bossState == 0) // 돌진 전조/돌진 중에는 돌진 방향 시선을 유지합니다.
                        {
                            Vector3 shotDir = pos - bossView.go.transform.position;
                            shotDir.y = 0f;
                            if (shotDir.sqrMagnitude > 0.0001f)
                            {
                                bossView.visual.SetLookDirection(shotDir); // 발사 방향을 부드럽게 바라봅니다.
                                bossAimedThisTick = true;
                            }
                        }
                        bossView.visual.TriggerAttack(); // 보스 공격 모션을 재생합니다. (쿨타임은 컨트롤러가 제어합니다)
                    }
                }
                else
                {
                    GameObject prefab = mine ? playerProjectilePrefab : (enemyProjectilePrefab != null ? enemyProjectilePrefab : playerProjectilePrefab);
                    if (prefab != null) { go = Instantiate(prefab, pos, Quaternion.identity); scaleToServer = scalePrefabToServerRadius; }
                    else
                    {
                        Color c = mine ? new Color(1f, 0.9f, 0.2f, 1f) : new Color(1f, 0.2f, 0.8f, 1f);
                        go = CreatePrimitiveVisual(PrimitiveType.Sphere, c, Vector3.one);
                        go.transform.position = pos;
                        scaleToServer = true;
                    }
                    go.name = "Projectile_" + ps.ProjectileId;
                    BattleVFXManager.Muzzle(pos); // 투사체 발사 불꽃
                    AudioManager.SfxAt(SfxType.Shoot, pos); // 발사 효과음

                    PlayerVisualController shooter; // 쏜 상대의 비주얼입니다.
                    if (!mine && otherVisuals.TryGetValue(ps.OwnerId, out shooter) && shooter != null)
                    {
                        shooter.SetLookDirection(pos - shooter.transform.position); // 투사체가 나간 방향을 바라봅니다.
                        shooter.TriggerAttack();                                    // 공격 모션을 재생합니다.
                    }
                }

                v = new ProjView { go = go, target = pos, scaleToServer = scaleToServer };
                projViews[ps.ProjectileId] = v;
            }
            v.target = pos;
            if (v.scaleToServer) v.go.transform.localScale = Vector3.one * (Mathf.Max(ps.Radius, 0.1f) * 2f); // 서버 반경 지름으로 크기를 맞춥니다.
        }
        List<long> gone = new List<long>();
        foreach (long id in projViews.Keys) { if (!seen.Contains(id)) gone.Add(id); }
        foreach (long id in gone)
        {
            if (projViews[id].go != null)
            {
                BattleVFXManager.Impact(projViews[id].go.transform.position); // 투사체 적중/소멸 스파크
                Destroy(projViews[id].go);
            }
            projViews.Remove(id);
        }
    }

    // ===== 몬스터 ([18.5]/[19.1] 죽음/부활 및 보스 돌진 상태 전환 연출) =====
    private void SyncMobs(IList<MobState> list, uint serverTick)
    {
        HashSet<long> seen = new HashSet<long>(); // 이번 스냅샷에 살아 있는 몬스터 번호들입니다.
        foreach (MobState ms in list)
        {
            if (ms.Position == null) continue; // 위치가 없으면 건너뜁니다.
            seen.Add(ms.MobId);                // 이번 스냅샷에서 보았다고 표시합니다.
            float diameter = ms.Radius * 2f;   // 서버 반경 기준 지름입니다.
            bool hasPrefab = (ms.Kind == 1 && itemCapsulePrefab != null) || (ms.Kind == 2 && monsterPrefab != null) || (ms.Kind == 3 && bossPrefab != null); // 프리팹이 연결되어 있는지 확인합니다.
            float y = hasPrefab ? 0f : (ms.Kind == 3 ? 1f : ms.Radius); // 프리팹은 발바닥(Y=0)에 딱 붙이고, 기본 도형은 반지름만큼 띄웁니다.
            Vector3 pos = new Vector3(ms.Position.X, y, ms.Position.Z); // 화면상 목표 위치입니다.

            MobView v;
            if (!mobViews.TryGetValue(ms.MobId, out v) || v.go == null) // 화면에 없다면
            {
                v = CreateMobView(ms.Kind, pos, ms.Radius); // 새 몬스터 오브젝트와 비주얼 컨트롤러를 만듭니다.
                float barHeight = ms.Kind == 3 ? bossHealthBarOffset : monsterHealthBarOffset; // 체력바 높이입니다.
                float barWidth = ms.Kind == 3 ? bossBarWidth : mobBarWidth;                     // 체력바 가로 길이입니다.
                Color barColor = ms.Kind == 3 ? bossBarColor : mobBarColor;                     // 체력바 색입니다.
                v.bar = CreateWorldBar(v.go.transform, barHeight, barWidth, barColor);          // 체력바를 붙입니다.
                v.bar.SetName(MobName(ms.Kind));                                                // 몬스터 이름을 적습니다.
                mobViews[ms.MobId] = v;                                                         // 관리 목록에 등록합니다.
            }
            v.radius = ms.Radius; // [19.1] 돌진 경고선 폭 계산에 쓸 최신 서버 반지름입니다.

            float prevHp;
            if (mobHp.TryGetValue(ms.MobId, out prevHp) && prevHp > 0f) // 이전 체력이 기록되어 있다면
            {
                Vector3 head = pos + Vector3.up * (ms.Kind == 3 ? 3f : ms.Radius + 1f); // 머리 위 글자 시작 위치입니다.
                if (ms.Hp < prevHp - 0.01f)
                {
                    SpawnFloating(head, "-" + Mathf.CeilToInt(prevHp - ms.Hp), damageColor); // 체력이 줄었으면 피해 숫자를 띄웁니다.
                    BattleVFXManager.Flash(v.go, Color.white); // 몬스터 하얀 피격 플래시
                    AudioManager.SfxAt(SfxType.Hit, pos); // 적중 효과음
                }
                else if (ms.Hp > prevHp + 0.01f && ms.IsAlive) SpawnFloating(head, "+" + Mathf.CeilToInt(ms.Hp - prevHp), healColor); // 체력이 늘었으면 회복 숫자를 띄웁니다.
            }
            mobHp[ms.MobId] = ms.Hp; // 이번 체력을 기록해 둡니다.

            if (!v.fusing && ms.IsFusing)
            {
                if (v.visual != null) v.visual.TriggerAttack(); // 광폭화/자폭 경고가 막 시작되었다면 공격 모션을 1회 재생합니다.
                if (ms.Kind == 3) BattleVFXManager.Enrage(pos, ms.Radius); // [19] 보스 광폭화 붉은 오라 파동
            }

            if (ms.Kind == 3) // [19.1] 아레나 워든 보스 돌진 상태 기계(0=일반, 1=돌진 전조, 2=돌진 중) 동기화입니다.
            {
                int prevBossState = v.bossState;
                v.bossState = ms.IsAlive ? ms.BossState : 0;
                v.stateEndTick = ms.StateEndTick;

                if (ms.IsAlive)
                {
                    if (ms.BossState == 1) // 돌진 전조 중: 도착 지점을 바라보고 경고음을 1회 재생합니다.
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
                            v.chargeTotalTicks = remain > 0 ? (float)remain : 20f; // 전조 진행도 기준 틱 수를 기록합니다.
                            AudioManager.SfxAt(SfxType.BossChargeWarn, pos);       // 돌진 전조 경고음을 1회 재생합니다.
                        }
                    }
                    else if (ms.BossState == 2) // 돌진 중: 도착 방향을 계속 유지하고 시작 시 공격 모션을 재생합니다.
                    {
                        if (ms.TargetPosition != null)
                        {
                            v.chargeTargetPos = new Vector3(ms.TargetPosition.X, 0f, ms.TargetPosition.Z);
                            Vector3 chargeDir = v.chargeTargetPos - pos; chargeDir.y = 0f;
                            if (v.visual != null && chargeDir.sqrMagnitude > 0.0001f) v.visual.SetLookDirection(chargeDir);
                        }
                        if (prevBossState != 2 && v.visual != null) v.visual.TriggerAttack();
                    }
                    else if (prevBossState == 2 && ms.BossState == 0) // 돌진 종료(2 -> 0): 충격파/셰이크/사운드를 연출합니다.
                    {
                        BattleVFXManager.BossChargeImpact(pos, ms.Radius);
                        BattleVFXManager.ShakeNear(pos);
                        AudioManager.SfxAt(SfxType.BossChargeImpact, pos);
                        if (v.visual != null) v.visual.TriggerAttack();
                    }
                }
            }

            if (ms.Kind == 3 && ms.IsAlive && ms.BossState == 0 && v.visual != null) // [18.5]/[19.1] 일반 상태에서만 근접 강타(사거리 2.2m) 시선을 돌립니다. (돌진 전조/돌진 시선 잠금)
            {
                Vector3 nearestDir = Vector3.zero; // 가장 가까운 플레이어를 향하는 방향입니다.
                float bestSq = 3.2f * 3.2f;        // 서버 사거리(2.2m)에 보간 오차 여유분을 더한 감지 반경의 제곱입니다.
                if (!myIsDead && myCharacter != null) // 내 캐릭터가 살아 있다면 거리를 확인합니다.
                {
                    Vector3 d = myCharacter.position - pos; d.y = 0f; // 높이는 무시한 평면 차이입니다.
                    if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; nearestDir = d; } // 가장 가까우면 갱신합니다.
                }
                foreach (KeyValuePair<long, GameObject> op in otherPlayers) // 다른 살아 있는 플레이어들도 확인합니다.
                {
                    if (op.Value == null || otherDead.Contains(op.Key)) continue; // 없거나 죽은 플레이어는 건너뜁니다.
                    Vector3 d = op.Value.transform.position - pos; d.y = 0f;      // 높이는 무시한 평면 차이입니다.
                    if (d.sqrMagnitude <= bestSq) { bestSq = d.sqrMagnitude; nearestDir = d; } // 더 가까우면 갱신합니다.
                }
                if (nearestDir.sqrMagnitude > 0.0001f) // 공격 사거리 안에 플레이어가 있다면
                {
                    v.visual.SetLookDirection(nearestDir); // 가까운 플레이어 쪽으로 몸을 돌립니다.
                    v.visual.TriggerAttack();              // 공격 모션을 재생합니다. (쿨타임은 컨트롤러가 조절합니다)
                }
            }

            v.target = pos; v.fusing = ms.IsFusing; // 목표 위치와 경고/광폭화 상태를 갱신합니다.
            if (v.scaleToServer) v.go.transform.localScale = ms.Kind == 3 ? new Vector3(diameter, 1f, diameter) : Vector3.one * diameter; // 기본 도형이면 서버 반경에 맞춰 크기를 바꿉니다.
            if (v.bar != null) v.bar.SetInfo(0, ms.Hp, ms.MaxHp, ms.IsAlive); // 체력바 수치와 표시 여부를 갱신합니다.

            if (ms.IsAlive && v.dead) // [18.5] 되살아났다면 제자리에서 바로 나타납니다.
            {
                v.dead = false;                                         // 사망 표시를 끕니다.
                v.deadDestroyTime = 0f;                                 // 파괴 대기 시각을 초기화합니다.
                v.go.transform.position = pos;                          // 보간 없이 제자리에 놓습니다.
                if (v.visual != null) v.visual.SetDead(false);          // 모델과 링을 다시 보이게 합니다.
            }
            else if (!ms.IsAlive && !v.dead) // [18.5] 죽었다면 사망 상태로 바꿉니다. (사망 모션 후 모델이 숨겨집니다)
            {
                v.dead = true;                                          // 사망 표시를 켭니다.
                v.deadDestroyTime = Time.time + 1.5f;                   // 1.5초 동안 사망 모션을 보여 준 뒤 파괴하도록 예약합니다.
                if (v.chargeWarning != null && v.chargeWarning.root != null) v.chargeWarning.root.SetActive(false); // 돌진 경고선도 즉시 숨깁니다.
                if (v.visual != null) v.visual.SetDead(true);           // 비주얼 컨트롤러에 사망 애니메이션 재생을 알립니다.
                if (ms.Kind == 1 || ms.Kind == 2)
                {
                    BattleVFXManager.Explosion(pos, ms.Radius * 2.5f);  // 범위 폭발 파티클
                    BattleVFXManager.ShakeNear(pos); // 반경 8m 이내 강한 카메라 흔들림
                    AudioManager.SfxAt(SfxType.Explosion, pos); // 폭발 효과음
                }
            }
        }
        List<long> gone = new List<long>(); // 이번 스냅샷에서 사라진 몬스터 번호 목록입니다.
        foreach (long id in mobViews.Keys) { if (!seen.Contains(id)) gone.Add(id); } // 스냅샷에 없는 몬스터를 모읍니다.
        foreach (long id in gone)
        {
            MobView v = mobViews[id]; // 사라진 몬스터의 화면 정보입니다.
            if (!v.dead)              // 아직 사망 연출을 시작하지 않았다면
            {
                v.dead = true;                                    // 사망 상태로 표시합니다.
                v.deadDestroyTime = Time.time + 1.5f;             // [18.5] 사망 애니메이션을 1.5초 동안 보여준 뒤 파괴합니다.
                if (v.bar != null) v.bar.SetInfo(0, 0f, 1f, false); // 체력바는 즉시 숨깁니다.
                if (v.chargeWarning != null && v.chargeWarning.root != null) v.chargeWarning.root.SetActive(false); // 경고선도 즉시 숨깁니다.
                if (v.visual != null) v.visual.SetDead(true);     // 사망 애니메이션을 시작합니다.
            }
            if (Time.time >= v.deadDestroyTime) // 사망 연출 유예 시간(1.5초)이 지났다면
            {
                if (v.chargeWarning != null) { v.chargeWarning.Dispose(); v.chargeWarning = null; } // 돌진 경고선과 머티리얼을 정리합니다.
                if (v.go != null) Destroy(v.go); // 게임오브젝트를 파괴합니다.
                DestroyBar(v.bar);               // 체력바도 함께 지웁니다.
                mobViews.Remove(id); mobHp.Remove(id); // 관리 목록과 체력 기록에서 제거합니다.
            }
        }
    }

    // ===== [19.1] 보스 돌진 전조 경고 바닥 띠 생성 및 매 프레임 갱신 =====
    private ChargeWarningView CreateChargeWarning()
    {
        ChargeWarningView w = new ChargeWarningView();
        w.root = new GameObject("BossChargeWarning");

        GameObject bgObj = GameObject.CreatePrimitive(PrimitiveType.Quad); // 바닥에 깔리는 반투명 붉은 경로 띠입니다.
        bgObj.name = "WarningBg";
        Collider bgCol = bgObj.GetComponent<Collider>(); if (bgCol != null) Destroy(bgCol);
        bgObj.transform.SetParent(w.root.transform, false);
        bgObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // Quad 를 XZ 바닥으로 눕힙니다.
        w.bgMat = MakeMaterial(new Color(1f, 0.1f, 0.1f, 0.2f));
        bgObj.GetComponent<Renderer>().material = w.bgMat;
        w.bgTransform = bgObj.transform;

        GameObject fillObj = GameObject.CreatePrimitive(PrimitiveType.Quad); // 남은 시간에 맞춰 앞으로 차오르는 게이지 띠입니다.
        fillObj.name = "WarningFill";
        Collider fillCol = fillObj.GetComponent<Collider>(); if (fillCol != null) Destroy(fillCol);
        fillObj.transform.SetParent(w.root.transform, false);
        fillObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        w.fillMat = MakeMaterial(new Color(1f, 0.2f, 0.05f, 0.55f));
        fillObj.GetComponent<Renderer>().material = w.fillMat;
        w.fillTransform = fillObj.transform;

        GameObject borderObj = new GameObject("WarningBorder"); // 경로 경계를 선명하게 표시하는 테두리 선입니다.
        borderObj.transform.SetParent(w.root.transform, false);
        LineRenderer lr = borderObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 4; lr.widthMultiplier = 0.14f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        w.borderMat = MakeMaterial(new Color(1f, 0.15f, 0.15f, 0.85f));
        lr.material = w.borderMat;
        w.borderLine = lr;

        w.root.SetActive(false);
        return w;
    }

    private void UpdateBossChargeWarnings()
    {
        float sinceSnap = Mathf.Min(Time.time - lastSnapshotTime, fixedTickInterval * 2f);
        float currentTickF = lastServerTick + sinceSnap / fixedTickInterval; // 스냅샷 사이를 부드럽게 이은 현재 틱입니다.

        foreach (MobView v in mobViews.Values)
        {
            bool show = v.kind == 3 && !v.dead && v.bossState == 1 && v.go != null;
            if (!show)
            {
                if (v.chargeWarning != null && v.chargeWarning.root != null && v.chargeWarning.root.activeSelf)
                    v.chargeWarning.root.SetActive(false); // 돌진 전조가 아니면 경고선을 숨깁니다.
                continue;
            }

            Vector3 start = new Vector3(v.go.transform.position.x, 0f, v.go.transform.position.z);
            Vector3 end = new Vector3(v.chargeTargetPos.x, 0f, v.chargeTargetPos.z);
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.05f) // 거리가 거의 없으면 표시하지 않습니다.
            {
                if (v.chargeWarning != null && v.chargeWarning.root != null && v.chargeWarning.root.activeSelf)
                    v.chargeWarning.root.SetActive(false);
                continue;
            }

            if (v.chargeWarning == null) v.chargeWarning = CreateChargeWarning();
            ChargeWarningView w = v.chargeWarning;
            if (!w.root.activeSelf) w.root.SetActive(true);

            w.root.transform.position = new Vector3(start.x, 0.07f, start.z); // 바닥보다 살짝 위에 띄워 Z-fighting 을 막습니다.
            w.root.transform.rotation = Quaternion.LookRotation(delta / dist, Vector3.up);

            float remain = Mathf.Max(0f, (float)v.stateEndTick - currentTickF);
            float progress = Mathf.Clamp01(1f - remain / Mathf.Max(1f, v.chargeTotalTicks)); // 0(시작) ~ 1(돌진 직전)입니다.
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 24f, progress)); // 돌진이 다가올수록 펄스가 빨라집니다.

            float width = Mathf.Max(v.radius * 2f, 2f); // 보스 실제 지름 너비의 경고 띠입니다.
            float halfW = width * 0.5f;

            w.bgTransform.localPosition = new Vector3(0f, 0f, dist * 0.5f);
            w.bgTransform.localScale = new Vector3(width, dist, 1f);

            float fillLen = Mathf.Max(0.05f, dist * progress); // 보스 발밑에서 목표 지점까지 차오르는 길이입니다.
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

    // ===== 몬스터 종류에 맞는 화면 오브젝트 (프리팹 또는 기본 도형) =====
    private MobView CreateMobView(int kind, Vector3 pos, float serverRadius)
    {
        GameObject prefab = kind == 1 ? itemCapsulePrefab : (kind == 2 ? monsterPrefab : bossPrefab); // 종류별 프리팹입니다.
        GameObject go; Color baseColor; bool scaleToServer;
        if (prefab != null) { go = Instantiate(prefab, pos, Quaternion.identity); scaleToServer = scalePrefabToServerRadius; baseColor = Color.white; }
        else
        {
            scaleToServer = true;
            if (kind == 1) { baseColor = new Color(0.2f, 0.9f, 1f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Cube, baseColor, Vector3.one); }
            else if (kind == 2) { baseColor = new Color(1f, 0.6f, 0.1f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Sphere, baseColor, Vector3.one); }
            else { baseColor = new Color(0.6f, 0.2f, 0.9f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Cylinder, baseColor, Vector3.one); }
        }
        go.transform.position = pos;
        go.name = "Mob_kind" + kind;
        Renderer rend = go.GetComponentInChildren<Renderer>();
        if (prefab != null && rend != null) baseColor = GetRendColor(rend); // 프리팹은 원래 색을 깜빡임 기준으로 삼습니다.
        PlayerVisualController pv = AttachVisual(go, false, false, kind == 3, kind == 3 ? serverRadius : 0f); // [18.5] 보스만 링이 생깁니다.
        return new MobView { go = go, rend = rend, baseColor = baseColor, target = pos, fusing = false, kind = kind, radius = serverRadius, scaleToServer = scaleToServer, visual = pv };
    }

    // ===== [19.1] 유성 장판 (위치·반지름·폭발 틱 매칭으로 실제 Radius 크기를 정확히 반영합니다) =====
    private void SyncMeteors(IList<MeteorZone> list, uint serverTick)
    {
        // 직전 스냅샷의 유성 중 이번 스냅샷에서 사라진 유성(= 방금 폭발한 유성)을 찾아 실제 반지름으로 연출합니다.
        foreach (MeteorTrack prev in activeMeteors)
        {
            bool stillActive = false;
            foreach (MeteorZone mz in list)
            {
                if (mz.Position == null) continue;
                if (mz.ExplodeTick != prev.explodeTick) continue;
                if (Mathf.Abs(mz.Radius - prev.radius) >= 0.05f) continue;
                float dx = mz.Position.X - prev.pos.x;
                float dz = mz.Position.Z - prev.pos.z;
                if (dx * dx + dz * dz < 0.15f * 0.15f) { stillActive = true; break; }
            }
            if (!stillActive)
            {
                float r = prev.radius > 0.01f ? prev.radius : 3f; // 보스 유성 2.5m, C10 유성 3.0m 등 서버 실제 반경을 씁니다.
                BattleVFXManager.Meteor(prev.pos, r);             // 화염 유성 폭발 파티클
                BattleVFXManager.ShakeNear(prev.pos);             // 가까운 거리 카메라 흔들림
                AudioManager.SfxAt(SfxType.Explosion, prev.pos);  // 폭발 효과음
            }
        }

        while (meteorViews.Count < list.Count)
        {
            GameObject z = CreatePrimitiveVisual(PrimitiveType.Cylinder, new Color(1f, 0.3f, 0f, 0.3f), Vector3.one);
            z.name = "MeteorZone";
            meteorViews.Add(z);
        }

        activeMeteors.Clear(); // 이번 스냅샷 기준으로 추적 목록을 새로 채웁니다.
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
            activeMeteors.Add(new MeteorTrack { pos = mPos, radius = mz.Radius, explodeTick = mz.ExplodeTick }); // 다음 스냅샷 폭발 감지용입니다.
            long remain = (long)mz.ExplodeTick - (long)serverTick;     // 남은 틱입니다.
            float t = Mathf.Clamp01(1f - remain / meteorDelayTicks);   // 0(막 예약됨) ~ 1(곧 폭발) 진행도입니다.
            Renderer rend = z.GetComponent<Renderer>();
            if (rend != null) rend.material.color = new Color(1f, Mathf.Lerp(0.6f, 0.1f, t), 0f, Mathf.Lerp(0.15f, 0.85f, t));
        }
    }

    // ===== 서버 재조정 =====
    private void ReconcileWithServer(Vector3 serverPos, uint lastProcessedSeq)
    {
        if (needSnapToServer) // 접속/재접속 직후 첫 스냅샷이라면 서버 위치를 그대로 내 위치로 삼습니다.
        {
            predictedPos = serverPos; prevPredictedPos = serverPos; visualOffset = Vector3.zero;
            history.Clear(); tickAccumulator = 0f; needSnapToServer = false; hasSpawn = true;
            Debug.Log("[서버 위치 동기화] 서버가 정해 준 내 위치 = " + serverPos);
            return;
        }
        Vector3 serverFlat = new Vector3(serverPos.x, predictedPos.y, serverPos.z); // 높이는 내 예측값을 그대로 둡니다.
        if (lastProcessedSeq == 0) // 서버가 아직 내 입력을 하나도 처리하지 않은 상태
        {
            if (history.Count == 0 && FlatDistance(serverFlat, predictedPos) > reconcileTolerance)
                ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos));
            return;
        }
        int idx = -1;
        for (int i = 0; i < history.Count; i++) { if (history[i].seq == lastProcessedSeq) { idx = i; break; } }
        if (idx < 0) // 같은 번호의 기록이 없다면
        {
            if (history.Count > 0 && (int)(lastProcessedSeq - history[0].seq) < 0) return; // 이미 정리된 옛 스냅샷이면 무시합니다.
            if (FlatDistance(serverFlat, predictedPos) > hardSnapDistance) { ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos)); history.Clear(); }
            return;
        }
        if (idx > 0) history.RemoveRange(0, idx); // 서버가 이미 처리한 옛 기록은 지웁니다.
        InputRecord acked = history[0];
        float error = FlatDistance(serverFlat, acked.endPos); // 점 대 점 비교입니다.
        if (error <= reconcileTolerance) return;              // 오차가 허용 범위 안이라면 예측이 맞은 것입니다.
        acked.endPos = serverFlat;
        Vector3 replayPos = serverFlat;
        for (int i = 1; i < history.Count; i++) { replayPos = StepPosition(replayPos, history[i].dir, history[i].mult); history[i].endPos = replayPos; } // 아직 처리되지 않은 입력을 다시 적용합니다.
        ApplyReconciledPosition(replayPos, error);
        Debug.LogWarning("[재조정] 같은 번호(" + lastProcessedSeq + ") 위치 오차 " + error.ToString("F3") + "m -> 서버 기준으로 다시 맞춥니다.");
    }

    private void ApplyReconciledPosition(Vector3 newPos, float error)
    {
        Vector3 oldPos = predictedPos;
        predictedPos = new Vector3(newPos.x, oldPos.y, newPos.z);
        Vector3 delta = predictedPos - oldPos;
        if (error > hardSnapDistance) { visualOffset = Vector3.zero; prevPredictedPos = predictedPos; } // 오차가 아주 크면 즉시 이동합니다.
        else { prevPredictedPos += delta; visualOffset -= delta; }                                       // 아니면 화면이 서서히 새 위치로 이동합니다.
    }

    private float FlatDistance(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; } // 높이는 무시하고 평면 거리를 구합니다.

    private void HandleEnter(PlayerEnter enter)
    {
        if (enter.PlayerId == MyPlayerId) return; // 나 자신의 입장 알림이라면 무시합니다.
        GameObject existing;
        if (otherPlayers.TryGetValue(enter.PlayerId, out existing) && existing != null) return; // 이미 있으면 중복 생성하지 않습니다.
        Vector3 pos = enter.Position == null ? Vector3.zero : new Vector3(enter.Position.X, enter.Position.Y, enter.Position.Z);
        SpawnOtherPlayer(enter.PlayerId, pos);
    }

    // ===== 상대 캐릭터 생성 ([18.5] 비주얼 컨트롤러 부착: 적 = 빨간 링) =====
    private GameObject SpawnOtherPlayer(long playerId, Vector3 pos)
    {
        GameObject obj = CreatePlayerVisual(false);
        obj.transform.position = pos;
        obj.name = "OtherPlayer_" + playerId;
        otherPlayers[playerId] = obj;
        targetPositions[playerId] = pos;
        otherVisuals[playerId] = AttachVisual(obj, true, false, false, 0f); // [18.5] 비주얼 컨트롤러를 붙이고 보관합니다.
        WorldHealthBar bar = CreateWorldBar(obj.transform, playerHealthBarOffset, playerBarWidth, enemyBarColor);
        bar.SetName("플레이어 " + playerId);
        otherBars[playerId] = bar;
        Debug.Log("[상대 입장] 플레이어 " + playerId + " 캐릭터를 생성했습니다. 위치 = " + pos);
        OnOtherPlayerEntered?.Invoke(playerId);
        return obj;
    }

    private void RemoveOtherPlayer(long playerId)
    {
        GameObject obj;
        if (otherPlayers.TryGetValue(playerId, out obj))
        {
            if (obj != null) Destroy(obj); // 링은 컨트롤러가 함께 지웁니다.
            otherPlayers.Remove(playerId); otherVisuals.Remove(playerId); otherDead.Remove(playerId); // [18.5]
            targetPositions.Remove(playerId); otherHp.Remove(playerId);
            WorldHealthBar bar;
            if (otherBars.TryGetValue(playerId, out bar)) { DestroyBar(bar); otherBars.Remove(playerId); }
            Debug.Log("[상대 퇴장] 플레이어 " + playerId + " 캐릭터를 삭제했습니다.");
            OnOtherPlayerLeft?.Invoke(playerId);
        }
    }

    private async void SendBytes(byte[] data)
    {
        WebSocket socket = websocket; // 보내는 순간의 통로를 챙겨 둡니다.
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
        if (websocket != null) { try { await websocket.Close(); } catch (Exception) { } }
    }
}