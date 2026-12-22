// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;                 // protocol.proto 가 만들어 준 패킷 양식입니다. (csharp_namespace)
using Google.Protobuf;              // 패킷 포장/개봉 도구입니다. (Google.Protobuf.dll)
using NativeWebSocket;              // 실시간 통신(WebSocket) 라이브러리입니다.
using System;                       // 기본 도구(예외 처리, Action 등)입니다.
using System.Collections;           // 코루틴(기다렸다가 이어서 실행하는 기능)에 필요합니다.
using System.Collections.Generic;   // Dictionary(사전), List(목록), HashSet(집합) 도구입니다.
using System.IO;
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems;     // 마우스가 UI 위에 있는지 확인하는 도구입니다.
using UnityEngine.Networking;       // 유니티의 HTTP 통신(UnityWebRequest) 도구입니다.
using UnityEngine.SceneManagement;  // 씬(장면) 전환 도구입니다.
using UnityEngine.Serialization;    // [18단계] 이름을 바꾼 Inspector 칸이 옛 연결을 이어받게 하는 도구입니다.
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

    // ===== 이동 설정 =====
    [Header("이동 (서버 값과 같아야 합니다)")]
    [SerializeField] private float moveSpeed = 5f;         // 기본 이동 속도(m/초)입니다. 서버 serverMoveSpeed(5.0) 와 반드시 같아야 합니다.
    [SerializeField] private float mapLimitX = 50f;        // 가로(X) 맵 경계입니다. 서버 mapLimitX(50) 와 같아야 합니다.
    [SerializeField] private float mapLimitZ = 25f;        // 세로(Z) 맵 경계입니다. 서버 mapLimitZ(32) 와 같아야 합니다.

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

    // ===== 조준선 설정 =====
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
    [SerializeField] private float spectateFollowSpeed = 8f;                    // 관전 중 카메라가 대상을 따라가는 부드러움입니다. (클수록 빠름)

    // ===== [18단계] 3D 프리팹 슬롯 =====
    [Header("플레이어 프리팹 (비워 두면 기본 큐브)")]
    [FormerlySerializedAs("myCharacterPrefab")]
    [SerializeField] private GameObject localPlayerPrefab;   // 내 캐릭터 프리팹입니다. 비우면 playerPrefab, 그것도 비우면 파란 큐브입니다.
    [FormerlySerializedAs("otherPlayerPrefab")]
    [SerializeField] private GameObject remotePlayerPrefab;  // 적 플레이어 프리팹입니다. 비우면 playerPrefab, 그것도 비우면 빨간 큐브입니다.
    [SerializeField] private GameObject playerPrefab;        // 내/적 공용 프리팹입니다. (위 두 칸이 비었을 때만 씁니다)
    [SerializeField] private bool tintSharedPlayerPrefab = true; // 공용 프리팹을 쓸 때 내 캐릭터는 파랑, 적은 빨강으로 색을 입힙니다.
    [SerializeField] private Color localTintColor = new Color(0.4f, 0.6f, 1f, 1f);  // 공용 프리팹일 때 내 캐릭터 색입니다.
    [SerializeField] private Color remoteTintColor = new Color(1f, 0.4f, 0.4f, 1f); // 공용 프리팹일 때 적 캐릭터 색입니다.

    [Header("PvE 프리팹 (비워 두면 기본 도형)")]
    [FormerlySerializedAs("mobBoxPrefab")]
    [SerializeField] private GameObject itemCapsulePrefab;   // 에너지 캡슐(종류 1) 프리팹입니다. 비우면 하늘색 큐브입니다.
    [FormerlySerializedAs("mobDronePrefab")]
    [SerializeField] private GameObject monsterPrefab;       // 경비 드론(종류 2) 프리팹입니다. 비우면 주황 구입니다.
    [FormerlySerializedAs("mobBossPrefab")]
    [SerializeField] private GameObject bossPrefab;          // 아레나 워든 보스(종류 3) 프리팹입니다. 비우면 보라색 원기둥입니다.

    [Header("투사체 / 드롭 프리팹 (비워 두면 기본 도형)")]
    [FormerlySerializedAs("projectilePrefab")]
    [SerializeField] private GameObject playerProjectilePrefab; // 내 투사체 프리팹입니다. 비우면 노란 구입니다.
    [SerializeField] private GameObject enemyProjectilePrefab;  // 다른 플레이어의 투사체 프리팹입니다. 비우면 playerProjectilePrefab, 그것도 비우면 자홍 구입니다.
    [FormerlySerializedAs("gemPrefab")]
    [SerializeField] private GameObject expGemPrefab;           // 경험치 보석 프리팹입니다. 비우면 노란 작은 구입니다.
    [SerializeField] private bool scalePrefabToServerRadius = false; // 켜면 프리팹도 서버 반경에 맞춰 크기를 바꿉니다. (기본은 프리팹 원래 크기 유지)

    [Header("움직임 보간")]
    [SerializeField] private float otherPlayerLerpSpeed = 15f; // 상대 캐릭터가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float mobLerpSpeed = 15f;         // 몬스터가 목표 위치를 따라가는 속도입니다.
    [SerializeField] private float projectileLerpSpeed = 30f;  // 투사체가 목표 위치를 따라가는 속도입니다. (빠르게 날아가므로 큽니다)
    [SerializeField] private float rotateLerpSpeed = 12f;      // [18단계] 캐릭터/몬스터가 방향을 돌리는 부드러움입니다. (클수록 빠름)
    [SerializeField] private float modelYawOffset = 0f;        // [18단계] 모델의 앞쪽이 +Z 가 아닐 때 보정하는 각도(도)입니다. (예: 앞이 +X 인 모델이면 -90)

    // ===== [18단계] 월드 체력바 설정 =====
    [Header("월드 체력바 (프리팹을 비워 두면 코드가 기본 체력바를 만듭니다)")]
    [SerializeField] private GameObject healthBarPrefab;     // WorldHealthBar 가 붙은 프리팹입니다. (선택)
    [SerializeField] private float playerHealthBarOffset = 1.8f;   // [18단계] 플레이어 머리 위 체력바 높이(m)입니다.
    [SerializeField] private float monsterHealthBarOffset = 1.6f;  // [18단계] 캡슐/드론 체력바 높이(m)입니다.
    [SerializeField] private float bossHealthBarOffset = 3.2f;     // [18단계] 보스 체력바 높이(m)입니다.
    [SerializeField] private float playerBarWidth = 3f;      // 플레이어 체력바의 월드 가로 길이(m)입니다.
    [SerializeField] private float mobBarWidth = 2.4f;       // 캡슐/드론 체력바의 월드 가로 길이(m)입니다.
    [SerializeField] private float bossBarWidth = 5f;        // 보스 체력바의 월드 가로 길이(m)입니다.
    [SerializeField] private Color myBarColor = new Color(0.25f, 0.9f, 0.3f, 1f);    // 내 체력바 색(초록)입니다.
    [SerializeField] private Color enemyBarColor = new Color(0.95f, 0.2f, 0.2f, 1f); // 적 플레이어 체력바 색(빨강)입니다.
    [SerializeField] private Color mobBarColor = new Color(1f, 0.6f, 0.1f, 1f);      // 캡슐/드론 체력바 색(주황)입니다.
    [SerializeField] private Color bossBarColor = new Color(0.65f, 0.25f, 0.95f, 1f); // 보스 체력바 색(보라)입니다.

    // ===== [18단계] 플로팅 텍스트 설정 =====
    [Header("플로팅 텍스트 (데미지/회복/경험치)")]
    [SerializeField] private bool enableFloatingText = true;       // 끄면 숫자가 뜨지 않습니다.
    [SerializeField] private GameObject floatingTextPrefab;        // FloatingText3D 가 붙은 프리팹입니다. (비우면 코드가 만듭니다)
    [SerializeField] private float floatingTextSize = 14f;         // 글자 크기입니다. (카메라가 높으면 키우세요)
    [SerializeField] private float floatingTextHeight = 2.2f;      // 플레이어 위치에서 글자가 시작하는 높이(m)입니다.
    [SerializeField] private Color damageColor = new Color(1f, 0.95f, 0.4f, 1f);   // 적/몬스터가 맞았을 때 색(노랑)입니다.
    [SerializeField] private Color myDamageColor = new Color(1f, 0.25f, 0.25f, 1f); // 내가 맞았을 때 색(빨강)입니다.
    [SerializeField] private Color healColor = new Color(0.3f, 1f, 0.4f, 1f);       // 회복 색(초록)입니다.
    [SerializeField] private Color expColor = new Color(0.3f, 0.95f, 1f, 1f);       // 경험치 색(시안)입니다.

    // ===== [18단계] 아레나 바닥/자기장 비주얼 설정 =====
    [Header("아레나 비주얼 (외부 3D 맵을 쓰면 가이드 바닥은 끄세요)")]
    [SerializeField] private bool createGuideFloor = true;         // 80m x 80m 격자 바닥을 코드로 만듭니다. (3D 맵 에셋을 쓰면 끄세요)
    [SerializeField] private Color guideFloorColor = new Color(0.12f, 0.14f, 0.18f, 1f); // 가이드 바닥 색입니다.
    [SerializeField] private Color guideLineColor = new Color(0.25f, 0.32f, 0.42f, 1f);  // 가이드 격자 선 색입니다. (5m 간격)
    [SerializeField] private bool showZoneWalls = true;            // 안전 구역 경계에 반투명 빨간 벽을 세웁니다.
    [SerializeField] private float zoneWallHeight = 8f;            // 경계 벽 높이(m)입니다.
    [SerializeField] private Color zoneWallColor = new Color(1f, 0.15f, 0.15f, 0.22f); // 경계 벽 색입니다.
    [SerializeField] private bool showOutsideTint = true;          // 안전 구역 바깥 바닥을 붉게 덮습니다.
    [SerializeField] private Color outsideTintColor = new Color(1f, 0.1f, 0.1f, 0.22f); // 바깥 바닥 덮개 색입니다.

    // ===== 안티치트 테스트 설정 =====
    [Header("안티치트 테스트용 (출시 빌드에서는 반드시 끄세요)")]
    [SerializeField] private bool enableCheatTestKeys = true; // 켜면 Left Shift 를 누른 채 이동할 때 입력값을 부풀려 보냅니다.
    [SerializeField] private float speedHackMultiplier = 3f;  // 부풀리는 배율입니다. (서버가 정규화하므로 속도는 그대로여야 정상입니다)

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

    // ===== 관전 관련 공개 프로퍼티와 메서드 (BattleHUDManager 가 사용합니다) =====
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
        public bool scaleToServer;  // [18단계] 서버 반경에 맞춰 크기를 바꿀지 나타냅니다. (기본 도형은 true, 프리팹은 설정에 따름)
        public bool blinkApplied;   // [18단계] 깜빡임 색을 입힌 상태인지 나타냅니다. (경고가 끝나면 원래 색으로 되돌리기 위함)
        public WorldHealthBar bar;  // 이 몬스터 머리 위의 체력바입니다.
    }

    // ===== 투사체 화면 정보 한 칸의 양식 =====
    private sealed class ProjView
    {
        public GameObject go;       // 화면에 있는 투사체 오브젝트입니다.
        public Vector3 target;      // 서버가 알려 준 최신 위치입니다.
        public bool scaleToServer;  // [18단계] 서버 반경에 맞춰 크기를 바꿀지 나타냅니다.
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
    private volatile bool wantConnection = false;          // "지금은 서버에 연결되어 있어야 하는 상태"인지 나타냅니다.
    private volatile bool pendingLoadGameScene = false;    // 매치가 시작되어 인게임 씬으로 넘어가야 한다는 표시입니다.
    private bool matchStarting = false;                    // 로비에서 "매칭 시작"을 눌러 연결을 시도하는 중인지 나타냅니다.
    private bool isReturningToLobby = false;               // 로비 복귀 작업이 진행 중인지 나타냅니다. (버튼 연타 방지)
    private bool isTitleLogging = false;                   // 타이틀 씬에서 로그인 시도 중인지 나타냅니다.
    private bool loginFailedFinal = false;                 // 타이틀 씬에서 로그인을 모두 실패했는지 나타냅니다.
    private int loginAttempt = 0;                          // 로그인 재시도 중 현재 몇 번째 시도인지입니다.
    private bool arenaReady = false;                       // 아레나 오브젝트(내 캐릭터, 경계선)가 만들어져 있는지 나타냅니다.
    private volatile bool matchCancelRequested = false;    // 유저가 매칭 취소를 눌렀는지 나타냅니다.
    private bool isWaitingInLobby = false;                 // 서버 방에 들어가 로비 씬에서 매치 시작을 기다리는 중인지 나타냅니다.
    private int lobbyPlayerCount = 0;                      // 대기 중인 방의 인원입니다.
    private string lastMatchError = "";                    // 마지막 매칭 실패 이유입니다.
    private readonly List<byte[]> pendingMessages = new List<byte[]>(); // 아레나가 준비되기 전에 도착한 서버 패킷을 임시로 쌓아 두는 곳입니다.
    private const int maxPendingMessages = 256;            // 임시 보관함의 최대 크기입니다.

    private bool hasSpawn = false;                // 서버가 정한 내 시작 위치를 받았는지 나타냅니다.
    private bool needSnapToServer = true;         // 다음 스냅샷에서 내 위치를 서버 값으로 맞춰야 하는지 나타냅니다.
    private Vector3 predictedPos = Vector3.zero;     // 내 캐릭터의 "논리적" 위치입니다.
    private Vector3 prevPredictedPos = Vector3.zero; // 바로 직전 틱이 끝났을 때의 논리 위치입니다.
    private Vector3 visualOffset = Vector3.zero;     // 재조정으로 생긴 화면상의 어긋남입니다.
    private readonly List<InputRecord> history = new List<InputRecord>(); // 서버로 보낸 입력들의 기록(큐)입니다.
    private const int maxHistory = 512;           // 기록의 최대 개수입니다.
    private uint nextSeq = 1;                     // 다음에 보낼 입력 순서 번호입니다.
    private Vector2 lastSentDir = Vector2.zero;   // 마지막으로 보낸 입력 방향입니다.
    private float tickAccumulator = 0f;           // 흐른 시간을 모아 두는 누적기입니다.
    private Vector2 facingDir = new Vector2(0f, 1f); // 내가 마지막으로 바라본 방향입니다. (오토에임 기본 방향, 내 캐릭터 회전 방향)

    // ----- 내 상태와 매치 정보 -----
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

    // ----- [18단계] 이전 스냅샷의 체력/경험치 기록 (플로팅 텍스트용 변화 감지) -----
    private bool hasPrevMy = false;                                       // 내 이전 값을 한 번이라도 기록했는지 나타냅니다.
    private readonly Dictionary<long, float> otherHp = new Dictionary<long, float>(); // 상대 플레이어별 이전 체력입니다.
    private readonly Dictionary<long, float> mobHp = new Dictionary<long, float>();   // 몬스터별 이전 체력입니다.

    // ----- 스냅샷 시간 정보 -----
    private uint lastServerTick = 0;              // 마지막으로 받은 스냅샷의 서버 틱입니다.
    private float lastSnapshotTime = 0f;          // 그 스냅샷을 받은 유니티 시각(초)입니다.

    // ----- 공격 입력 -----
    private float nextAttackSendTime = 0f;        // 다음에 공격 패킷을 보낼 수 있는 유니티 시각입니다.

    // ----- 관전과 카메라 -----
    private long spectateTargetId = 0;            // 지금 관전 중인 플레이어 번호입니다. (0 이면 없음)
    private readonly List<long> spectateCache = new List<long>(); // 관전 가능한 상대 번호를 잠깐 담아 두는 목록입니다.
    private Vector3 cameraFocus = Vector3.zero;   // 카메라가 바라보는 지점입니다.
    private bool cameraFocusInit = false;         // cameraFocus 가 한 번이라도 정해졌는지 나타냅니다.

    // ----- 화면 오브젝트 보관함들 -----
    private readonly Dictionary<long, GameObject> otherPlayers = new Dictionary<long, GameObject>(); // 상대 캐릭터
    private readonly Dictionary<long, Vector3> targetPositions = new Dictionary<long, Vector3>();     // 상대 캐릭터의 목표 위치
    private readonly Dictionary<long, WorldHealthBar> otherBars = new Dictionary<long, WorldHealthBar>(); // 상대 캐릭터의 체력바
    private readonly Dictionary<long, MobView> mobViews = new Dictionary<long, MobView>();            // 몬스터
    private readonly Dictionary<long, ProjView> projViews = new Dictionary<long, ProjView>();         // 투사체
    private readonly Dictionary<long, GameObject> gemViews = new Dictionary<long, GameObject>();      // 경험치 보석
    private readonly Dictionary<long, int> orbLevels = new Dictionary<long, int>();                   // 플레이어별 C09 수호 구체 레벨
    private readonly Dictionary<long, List<GameObject>> orbViews = new Dictionary<long, List<GameObject>>(); // 플레이어별 수호 구체
    private readonly List<GameObject> meteorViews = new List<GameObject>();                           // 유성 장판 오브젝트 풀입니다.
    private WorldHealthBar myBar;                 // 내 캐릭터 머리 위 체력바입니다.
    private LineRenderer aimLine;                 // 조준선입니다.

    // ----- 자기장 선과 [18단계] 아레나 비주얼 -----
    private LineRenderer safeBoundLine;           // 줄어드는 안전 구역 사각 선입니다.
    private LineRenderer mapBorderLine;           // 맵 경계 사각 선입니다. (고정)
    private float targetSafeBoundX = 50f;         // 서버가 알려 준 가로 안전 구역 반변 길이입니다.
    private float targetSafeBoundZ = 25f;         // 서버가 알려 준 세로 안전 구역 반변 길이입니다.
    private float displayedSafeBoundX = 50f;      // 화면에 그리는 가로 안전 구역 반변 길이입니다.
    private float displayedSafeBoundZ = 25f;      // 화면에 그리는 세로 안전 구역 반변 길이입니다.
    private GameObject arenaVisualsRoot;          // [18단계] 바닥, 경계 벽, 바깥 덮개를 묶은 부모 오브젝트입니다.
    private readonly GameObject[] zoneWalls = new GameObject[4];   // [18단계] 안전 구역 경계 벽 4개입니다. (북, 남, 동, 서)
    private readonly GameObject[] outsideTints = new GameObject[4]; // [18단계] 안전 구역 바깥 바닥 덮개 4개입니다. (북, 남, 동, 서)

    private const float meteorDelayTicks = 30f;   // 유성 장판이 예고되는 총 틱 수입니다. (서버 meteorDelay)
    private const float orbStep = 0.15f;          // C09 구체 회전 각도 (서버 orbStep)
    private const float orbOrbit = 2.0f;          // C09 구체 공전 반경 (서버 orbOrbit)

    // ===== Awake =====
    private void Awake()
    {
        if (Instance != null && Instance != this) // 이미 다른 네트워크 담당자가 있다면
        {
            Destroy(gameObject); // 중복이니 이 오브젝트를 없앱니다.
            return;
        }
        Instance = this;                // 내가 유일한 담당자로 등록됩니다.
        DontDestroyOnLoad(gameObject);  // 씬이 바뀌어도 사라지지 않게 합니다.
        SceneManager.sceneLoaded += OnSceneLoaded; // 씬이 로드될 때마다 OnSceneLoaded 가 불리도록 신청합니다.
        Nickname = PlayerPrefs.GetString(NicknamePrefsKey, ""); // 기기에 저장된 닉네임을 불러옵니다.

#if UNITY_EDITOR
        if (allowSelfSignedInEditor) // 에디터에서 자체 서명 인증서 허용이 켜져 있다면
        {
            System.Net.ServicePointManager.ServerCertificateValidationCallback =
                (sender, certificate, chain, sslPolicyErrors) => true; // 인증서 검사를 통과시킵니다. (에디터 전용)
            Debug.LogWarning("[보안] 에디터 전용: 자체 서명 인증서를 허용 중입니다. 출시 빌드에는 적용되지 않습니다.");
        }
#endif
    }

    // ===== Start =====
    private void Start()
    {
        string sceneName = SceneManager.GetActiveScene().name; // 지금 열려 있는 씬의 이름입니다.
        if (sceneName == gameSceneName) // 인게임 씬에서 바로 시작했다면 (에디터 테스트)
        {
            EnterArena();                              // 아레나 오브젝트를 만듭니다.
            StartCoroutine(DirectGameStartRoutine());  // 로그인과 웹소켓 연결을 연속으로 실행합니다.
        }
        else if (sceneName == titleSceneName) // 타이틀 씬이라면
        {
            if (autoLoginOnTitle) StartCoroutine(TitleLoginRoutine()); // 자동 로그인이 켜져 있을 때만 로그인합니다.
        }
        else // 그 밖의 씬이라면
        {
            StartCoroutine(LoginOnlyRoutine()); // 로그인만 하고 대기합니다.
        }
    }

    // ===== 씬이 로드될 때마다 호출 =====
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == gameSceneName) // 인게임 씬이 로드되었다면
        {
            isWaitingInLobby = false; // 로비 대기 상태는 끝났습니다.
            EnterArena();             // 아레나 오브젝트를 만들고 보관해 둔 패킷을 처리합니다.
        }
        else // 다른 씬이라면
        {
            LeaveArena(); // 아레나 참조를 모두 비웁니다.
        }
    }

    // ===== [18단계] 플레이어 화면 오브젝트를 만드는 도우미 =====
    // isLocal 이 true 면 내 캐릭터, false 면 적 플레이어입니다. 프리팹이 없으면 기본 큐브를 만듭니다.
    private GameObject CreatePlayerVisual(bool isLocal)
    {
        GameObject specific = isLocal ? localPlayerPrefab : remotePlayerPrefab; // 전용 프리팹입니다.
        if (specific != null) return Instantiate(specific);                     // 전용 프리팹이 있으면 그대로 만듭니다.
        if (playerPrefab != null)                                               // 공용 프리팹이 있다면
        {
            GameObject shared = Instantiate(playerPrefab);                      // 복제합니다.
            if (tintSharedPlayerPrefab) TintRenderers(shared, isLocal ? localTintColor : remoteTintColor); // 내/적 색을 구분합니다.
            return shared;
        }
        return CreatePrimitiveVisual(PrimitiveType.Cube, isLocal ? new Color(0.2f, 0.4f, 1f, 1f) : new Color(1f, 0.2f, 0.2f, 1f), Vector3.one); // 둘 다 없으면 기본 큐브입니다.
    }

    // ===== [18단계] 오브젝트 아래 모든 Renderer 에 색을 입히는 도우미 =====
    private void TintRenderers(GameObject go, Color color)
    {
        Renderer[] rends = go.GetComponentsInChildren<Renderer>(); // 모든 그리기 도구를 찾습니다.
        for (int i = 0; i < rends.Length; i++)                     // 하나씩
        {
            SetRendColor(rends[i], color);                         // 색을 입힙니다.
        }
    }

    // ===== [18단계] 렌더러 색을 읽고 쓰는 도우미 (URP 의 _BaseColor 와 기본 _Color 를 모두 지원합니다) =====
    private static void SetRendColor(Renderer r, Color c)
    {
        if (r == null) return;                                      // 없으면 끝냅니다.
        Material m = r.material;                                    // 이 렌더러만의 머티리얼 사본입니다.
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); // URP 방식 색입니다.
        else if (m.HasProperty("_Color")) m.SetColor("_Color", c);    // 기본 방식 색입니다.
    }

    private static Color GetRendColor(Renderer r)
    {
        if (r == null) return Color.white;                          // 없으면 흰색입니다.
        Material m = r.sharedMaterial;                              // 공유 머티리얼입니다. (사본을 만들지 않습니다)
        if (m == null) return Color.white;                          // 머티리얼이 없으면 흰색입니다.
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor"); // URP 방식 색입니다.
        if (m.HasProperty("_Color")) return m.GetColor("_Color");         // 기본 방식 색입니다.
        return Color.white;                                         // 색 속성이 없으면 흰색입니다.
    }

    // ===== 아레나에 들어갈 때 =====
    private void EnterArena()
    {
        if (arenaReady) return; // 이미 만들어져 있다면 중복으로 만들지 않습니다.

        if (myCharacter == null) // 내 캐릭터가 없다면
        {
            GameObject me = CreatePlayerVisual(true); // [18단계] 프리팹(또는 기본 큐브)으로 내 캐릭터를 만듭니다.
            me.name = "MyCharacter";                  // 이름을 붙입니다.
            myCharacter = me.transform;               // 내 캐릭터로 등록합니다.
        }
        CreateArenaVisuals(); // [18단계] 바닥, 경계 벽, 바깥 덮개를 만듭니다.
        mapBorderLine = CreateSquareLine("MapBorderLine", new Color(0.6f, 0.6f, 0.6f, 1f), 0.2f); // 맵 경계선(회색)입니다.
        safeBoundLine = CreateSquareLine("SafeBoundLine", new Color(1f, 0.15f, 0.15f, 1f), 0.4f); // 안전 구역 선(빨강)입니다.
        targetSafeBoundX = mapLimitX;                                         // 안전 구역 가로 목표를 맵 전체로 시작합니다.
        targetSafeBoundZ = mapLimitZ;                                         // 안전 구역 세로 목표를 맵 전체로 시작합니다.
        displayedSafeBoundX = mapLimitX;                                      // 화면에 그리는 가로 안전 구역도 맵 전체로 시작합니다.
        displayedSafeBoundZ = mapLimitZ;                                      // 화면에 그리는 세로 안전 구역도 맵 전체로 시작합니다.
        SetRectLine(mapBorderLine, mapLimitX, mapLimitZ);                     // 맵 경계선 위치를 정합니다.
        SetRectLine(safeBoundLine, displayedSafeBoundX, displayedSafeBoundZ); // 안전 구역 선의 시작 위치를 정합니다.
        UpdateZoneVisuals(displayedSafeBoundX, displayedSafeBoundZ);          // [18단계] 경계 벽과 바깥 덮개도 맞춥니다.


        aimLine = CreateAimLine();                                                       // 조준선을 만듭니다.
        myBar = CreateWorldBar(myCharacter, playerHealthBarOffset, playerBarWidth, myBarColor); // [18단계] 내 체력바입니다. (플레이어 높이 오프셋)
        cameraFocusInit = false;                                                         // 카메라 시선을 새로 잡게 합니다.
        arenaReady = true;                          // 아레나 준비 완료 표시를 켭니다.

        if (pendingMessages.Count > 0) // 아레나 준비 전에 보관해 둔 패킷이 있다면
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
        pendingMessages.Clear(); // 임시 보관해 둔 패킷도 버립니다.

        foreach (KeyValuePair<long, GameObject> pair in otherPlayers) { if (pair.Value != null) Destroy(pair.Value); } // 상대 캐릭터를 지웁니다.
        otherPlayers.Clear();     // 보관함을 비웁니다.
        targetPositions.Clear();  // 목표 위치 기록도 비웁니다.
        foreach (KeyValuePair<long, WorldHealthBar> pair in otherBars) DestroyBar(pair.Value); // 상대 체력바를 지웁니다.
        otherBars.Clear();        // 보관함을 비웁니다.
        foreach (KeyValuePair<long, MobView> pair in mobViews) // 몬스터를 지웁니다.
        {
            if (pair.Value.go != null) Destroy(pair.Value.go);
            DestroyBar(pair.Value.bar);
        }
        mobViews.Clear();         // 보관함을 비웁니다.
        foreach (KeyValuePair<long, ProjView> pair in projViews) { if (pair.Value.go != null) Destroy(pair.Value.go); } // 투사체를 지웁니다.
        projViews.Clear();        // 보관함을 비웁니다.
        ClearGemViews();          // 보석을 모두 지웁니다.
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews) // 수호 구체를 지웁니다.
        {
            foreach (GameObject orb in pair.Value) { if (orb != null) Destroy(orb); }
        }
        orbViews.Clear();         // 보관함을 비웁니다.
        orbLevels.Clear();        // 카드 레벨 기록도 비웁니다.
        foreach (GameObject z in meteorViews) { if (z != null) Destroy(z); } // 유성 장판을 지웁니다.
        meteorViews.Clear();      // 풀을 비웁니다.

        otherHp.Clear();          // [18단계] 상대 체력 기록을 비웁니다.
        mobHp.Clear();            // [18단계] 몬스터 체력 기록을 비웁니다.
        hasPrevMy = false;        // [18단계] 내 이전 값 기록도 비웁니다.

        DestroyBar(myBar);                                         // 내 체력바를 삭제합니다.
        myBar = null;                                              // 참조를 비웁니다.
        if (aimLine != null) Destroy(aimLine.gameObject);          // 조준선을 삭제합니다.
        aimLine = null;                                            // 참조를 비웁니다.
        spectateTargetId = 0;                                      // 관전 대상을 비웁니다.
        cameraFocusInit = false;                                   // 카메라 시선 기록을 비웁니다.

        if (myCharacter != null) Destroy(myCharacter.gameObject);  // 내 캐릭터를 삭제합니다.
        myCharacter = null;                                        // 참조를 비웁니다.
        if (mapBorderLine != null) Destroy(mapBorderLine.gameObject); // 맵 경계선을 삭제합니다.
        mapBorderLine = null;                                      // 참조를 비웁니다.
        if (safeBoundLine != null) Destroy(safeBoundLine.gameObject); // 안전 구역 선을 삭제합니다.
        safeBoundLine = null;                                      // 참조를 비웁니다.
        DestroyArenaVisuals();                                     // [18단계] 바닥, 경계 벽, 덮개를 지웁니다.
    }

    // ===== Update =====
    private void Update()
    {
        float dt = Time.deltaTime; // 이번 프레임에 흐른 시간(초)입니다.

        if (connectionJustOpened) // 연결이 막 열렸다면
        {
            connectionJustOpened = false; // 한 번만 처리합니다.
            ResetPredictionState();       // 예측 상태를 처음으로 되돌립니다.
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        if (websocket != null) websocket.DispatchMessageQueue(); // 서버에서 받은 메시지를 처리합니다.
#endif

        if (pendingLoadGameScene) // 매치가 시작되어 인게임 씬으로 넘어가야 한다면
        {
            pendingLoadGameScene = false; // 한 번만 처리합니다.
            if (!matchCancelRequested && SceneManager.GetActiveScene().name != gameSceneName) // 취소하지 않았고 인게임 씬이 아니라면
            {
                isWaitingInLobby = false;              // 로비 대기를 끝냅니다.
                SceneManager.LoadScene(gameSceneName); // 인게임 씬으로 전환합니다.
            }
        }

        if (reconnectRequested && !isReconnecting && !isQuitting) // 재접속 요청이 들어왔다면
        {
            reconnectRequested = false;                          // 표시를 끕니다.
            if (ShouldAutoReconnect()) StartCoroutine(ReconnectRoutine()); // 재접속해도 되는 상태라면 시작합니다.
        }

        if (IsConnected && hasSpawn && arenaReady) // 연결되어 있고 시작 위치를 받았고 아레나가 준비되었다면
        {
            tickAccumulator += dt; // 흐른 시간을 누적합니다.
            int ticksDone = 0;     // 이번 프레임에 처리한 틱 수입니다.
            while (tickAccumulator >= fixedTickInterval && ticksDone < maxCatchUpTicks) // 1틱 이상 쌓였다면 반복합니다.
            {
                RunFixedTick();                       // 정확히 1틱만큼 입력 처리와 예측 이동을 합니다.
                tickAccumulator -= fixedTickInterval; // 1틱 분량을 덜어 냅니다.
                ticksDone++;                          // 처리한 틱 수를 올립니다.
            }
            if (tickAccumulator >= fixedTickInterval) tickAccumulator = 0f; // 밀린 시간은 버립니다.
            HandleAttackInput(); // 공격 입력을 처리합니다.
            if (enableLegacyCardKeys) HandleCardKeys(); // 옛 방식 카드 키 처리입니다. (기본 꺼짐)
        }

        if (arenaReady) // 아레나가 준비되어 있다면
        {
            SyncMyTransform(dt);     // 내 캐릭터의 화면 위치와 방향을 갱신합니다.
            SmoothMoveOthers(dt);    // 상대, 몬스터, 투사체를 부드럽게 움직이고 방향을 돌립니다.
            UpdateMobBlink();        // 자폭 경고/광폭화 중인 몬스터를 붉게 깜빡이게 합니다.
            UpdateOrbs();            // C09 수호 구체를 공전시킵니다.
            UpdateSafeBoundLine(dt); // 안전 구역 선과 경계 벽을 부드럽게 줄입니다.
            UpdateMyBar();           // 내 체력바를 갱신합니다.
            UpdateAimIndicator();    // 조준선을 갱신합니다.
            HandleSpectateKeys();    // 관전 대상 전환 키(Q/E)를 처리합니다.
        }
    }

    // ===== LateUpdate: 카메라 =====
    private void LateUpdate()
    {
        if (!arenaReady || !followCamera || Camera.main == null) return; // 할 일이 없습니다.
        Camera cam = Camera.main;               // 메인 카메라입니다.
        Transform focusTarget = myCharacter;    // 기본은 내 캐릭터를 따라갑니다.
        bool spectating = IsSpectating;         // 지금 관전 중인지 확인합니다.
        if (spectating) // 죽어서 관전 중이라면
        {
            UpdateSpectateTarget(); // 대상이 아직 살아 있는지 확인합니다.
            GameObject targetGo;    // 관전 대상의 오브젝트입니다.
            if (spectateTargetId != 0 && otherPlayers.TryGetValue(spectateTargetId, out targetGo) && targetGo != null)
            {
                focusTarget = targetGo.transform; // 관전 대상을 따라갑니다.
            }
        }
        if (focusTarget == null) return; // 따라갈 대상이 없다면 끝냅니다.
        Vector3 desired = focusTarget.position; // 카메라가 바라보고 싶은 지점입니다.
        if (!cameraFocusInit || !spectating) // 처음이거나 관전 중이 아니라면
        {
            cameraFocus = desired;  // 바로 그 지점을 바라봅니다.
            cameraFocusInit = true; // 초기화 완료 표시를 켭니다.
        }
        else // 관전 중이라면
        {
            cameraFocus = Vector3.Lerp(cameraFocus, desired, 1f - Mathf.Exp(-spectateFollowSpeed * Time.deltaTime)); // 부드럽게 따라갑니다.
        }
        cam.transform.position = cameraFocus + cameraOffset; // 바라보는 지점 위쪽 뒤에 놓습니다.
        cam.transform.LookAt(cameraFocus);                   // 그 지점을 바라봅니다.
    }

    // ===== 관전 대상 관련 도우미들 =====
    private void FillSpectateCache()
    {
        spectateCache.Clear(); // 이전 목록을 비웁니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers) // 모든 상대를 살펴봅니다.
        {
            if (pair.Value != null && pair.Value.activeSelf) spectateCache.Add(pair.Key); // 켜져 있는(살아 있는) 상대만 후보입니다.
        }
        spectateCache.Sort(); // 번호 순서로 정렬합니다.
    }

    private void UpdateSpectateTarget()
    {
        FillSpectateCache(); // 후보 목록을 채웁니다.
        if (spectateCache.Count == 0) { spectateTargetId = 0; return; } // 아무도 없다면 대상을 비웁니다.
        if (spectateCache.Contains(spectateTargetId)) return;           // 지금 대상이 살아 있다면 그대로 둡니다.
        long next = spectateCache[0]; // 기본은 가장 작은 번호입니다.
        for (int i = 0; i < spectateCache.Count; i++) // 이전 대상보다 큰 번호 중 가장 가까운 사람을 찾습니다.
        {
            if (spectateCache[i] > spectateTargetId) { next = spectateCache[i]; break; }
        }
        spectateTargetId = next; // 새 대상으로 정합니다.
    }

    private void StepSpectate(int direction)
    {
        FillSpectateCache(); // 후보 목록을 채웁니다.
        int count = spectateCache.Count; // 후보 수입니다.
        if (count == 0) return;          // 후보가 없으면 끝냅니다.
        int idx = spectateCache.IndexOf(spectateTargetId); // 지금 대상의 위치입니다.
        if (idx < 0) idx = 0;                              // 목록에 없다면 처음부터 시작합니다.
        else idx = (idx + direction + count) % count;      // 한 칸 이동합니다.
        spectateTargetId = spectateCache[idx];             // 새 대상으로 정합니다.
    }

    private void HandleSpectateKeys()
    {
        if (!IsSpectating) return; // 관전 중이 아니면 무시합니다.
        if (Input.GetKeyDown(KeyCode.Q)) SpectatePrev();      // Q 는 이전입니다.
        else if (Input.GetKeyDown(KeyCode.E)) SpectateNext(); // E 는 다음입니다.
    }

    // ===== 월드 체력바 도우미들 =====
    private WorldHealthBar CreateWorldBar(Transform target, float height, float widthMeters, Color color)
    {
        WorldHealthBar bar; // 만들 체력바입니다.
        if (healthBarPrefab != null) // 프리팹이 연결되어 있다면
        {
            GameObject g = Instantiate(healthBarPrefab);         // 프리팹을 복제합니다.
            bar = g.GetComponent<WorldHealthBar>();              // 체력바 스크립트를 찾습니다.
            if (bar == null) bar = g.AddComponent<WorldHealthBar>(); // 없다면 붙입니다.
        }
        else bar = WorldHealthBar.CreateDefault();               // 없다면 코드로 기본 체력바를 만듭니다.
        bar.Bind(target, height, widthMeters); // 대상을 따라다니게 하고 크기를 맞춥니다. (height 가 종류별 Y 오프셋입니다)
        bar.SetColor(color);                   // 색을 정합니다.
        return bar;                            // 완성된 체력바를 돌려줍니다.
    }

    private void DestroyBar(WorldHealthBar bar)
    {
        if (bar != null) Destroy(bar.gameObject); // 체력바 오브젝트를 삭제합니다.
    }

    private static string MobName(int kind)
    {
        if (kind == 1) return "에너지 캡슐"; // 1 = 캡슐입니다.
        if (kind == 2) return "경비 드론";   // 2 = 드론입니다.
        return "아레나 워든";                // 그 밖에는 보스입니다.
    }

    private void UpdateMyBar()
    {
        if (myBar == null) return; // 체력바가 없으면 끝냅니다.
        myBar.SetName(string.IsNullOrEmpty(Nickname) ? "나" : Nickname); // 내 닉네임입니다.
        myBar.SetInfo(myLevel, myHp, myMaxHp, hasSpawn && !myIsDead);    // 죽었거나 아직 위치를 못 받았다면 숨깁니다.
    }

    // ===== [18단계] 플로팅 텍스트 도우미 =====
    private void SpawnFloating(Vector3 pos, string text, Color color)
    {
        if (!enableFloatingText || !arenaReady) return; // 꺼져 있거나 아레나가 없으면 띄우지 않습니다.
        FloatingText3D.Spawn(floatingTextPrefab, pos, text, color, floatingTextSize); // 글자를 띄웁니다. (프리팹이 없으면 코드가 만듭니다)
    }

    // 내 체력/경험치가 달라졌는지 이전 값과 비교해 글자를 띄웁니다. (myHp 등을 덮어쓰기 "전에" 호출해야 합니다)
    private void TrackMyChanges(PlayerState p)
    {
        if (hasPrevMy && myCharacter != null) // 이전 기록이 있고 내 캐릭터가 있다면
        {
            Vector3 head = myCharacter.position + Vector3.up * floatingTextHeight; // 글자가 시작할 머리 위 위치입니다.
            if (!myIsDead) // 이전에 살아 있었다면 (부활로 체력이 가득 차는 순간은 제외됩니다)
            {
                if (p.Hp < myHp - 0.01f) // 체력이 줄었다면
                {
                    SpawnFloating(head, "-" + Mathf.CeilToInt(myHp - p.Hp), myDamageColor); // 내가 맞았으니 빨강입니다.
                }
                else if (p.Hp > myHp + 0.01f && !p.IsDead && myHp > 0f) // 체력이 늘었다면
                {
                    SpawnFloating(head, "+" + Mathf.CeilToInt(p.Hp - myHp), healColor); // 초록 회복 글자입니다.
                }
            }
            int gain = 0; // 이번에 얻은 경험치입니다.
            if (p.Level == myLevel && p.Exp > myExp) gain = p.Exp - myExp; // 같은 레벨에서 늘었다면 차이입니다.
            else if (p.Level == myLevel + 1) gain = (myNextExp - myExp) + p.Exp; // 한 레벨 올랐다면 남은 양 + 새 경험치입니다.
            if (gain > 0) SpawnFloating(head + Vector3.up * 0.8f, "+" + gain + " EXP", expColor); // 시안색으로 조금 더 위에 띄웁니다.
        }
        hasPrevMy = true; // 이제 이전 기록이 생겼습니다.
    }

    // ===== 조준선 도우미들 =====
    private LineRenderer CreateAimLine()
    {
        GameObject go = new GameObject("AimIndicator");    // 빈 오브젝트를 만듭니다.
        LineRenderer lr = go.AddComponent<LineRenderer>(); // 선 그리기 도구를 붙입니다.
        lr.positionCount = 2;                              // 점 2개로 이루어진 직선입니다.
        lr.useWorldSpace = true;                           // 월드 좌표를 씁니다.
        lr.widthMultiplier = 0.15f;                        // 선 굵기입니다.
        lr.material = MakeMaterial(aimIndicatorColor);     // 선 색입니다.
        lr.startColor = aimIndicatorColor;                 // 시작 색입니다.
        lr.endColor = aimIndicatorColor;                   // 끝 색입니다.
        lr.enabled = false;                                // 처음에는 숨깁니다.
        return lr;                                         // 만든 선을 돌려줍니다.
    }

    private void UpdateAimIndicator()
    {
        if (aimLine == null) return; // 조준선이 없으면 끝냅니다.
        VirtualJoystick aim = VirtualJoystick.AimStick; // 공격 스틱입니다.
        bool show = aim != null && aim.IsPressed && aim.IsDragging && !myIsDead && !matchEnded && myCharacter != null; // 드래그 중일 때만 보입니다.
        if (aimLine.enabled != show) aimLine.enabled = show; // 바뀔 때만 켜고 끕니다.
        if (!show) return;                                   // 숨길 때는 여기까지입니다.
        Vector2 d = aim.AimDirection;             // 조준 방향입니다.
        Vector3 start = myCharacter.position;     // 내 위치에서 시작합니다.
        start.y = 0.15f;                          // 바닥 위로 살짝 띄웁니다.
        Vector3 end = start + new Vector3(d.x, 0f, d.y) * aimIndicatorLength; // 조준 방향으로 뻗은 끝점입니다.
        aimLine.SetPosition(0, start); // 시작점을 정합니다.
        aimLine.SetPosition(1, end);   // 끝점을 정합니다.
    }

    private bool ShouldAutoReconnect()
    {
        return wantConnection && !isIntentionalDisconnect && !matchEnded && !matchStarting && !isReconnecting && !isQuitting; // 재접속해도 되는 상태인지 판단합니다.
    }

    // ===== 공개 메서드: 타이틀 로그인 =====
    public void BeginTitleLogin(string nickname)
    {
        SetNickname(nickname);                        // 닉네임을 기기에 저장합니다.
        if (isTitleLogging) return;                   // 이미 로그인 시도 중이라면 중복으로 시작하지 않습니다.
        if (IsLoggedIn) { SceneManager.LoadScene(lobbySceneName); return; } // 이미 로그인되어 있다면 바로 로비로 갑니다.
        StartCoroutine(TitleLoginRoutine());          // 로그인 과정을 시작합니다.
    }

    // ===== 공개 메서드: 매칭 시작 =====
    public void StartBattleRoyaleMatch()
    {
        if (!IsLoggedIn) { Debug.LogWarning("[매치 시작] 아직 로그인되지 않았습니다."); return; } // 로그인 전에는 시작할 수 없습니다.
        if (matchStarting || IsConnected || isReconnecting || isWaitingInLobby) return;          // 이미 진행 중이면 무시합니다.
        isIntentionalDisconnect = false; // 일부러 나간 상태를 해제합니다.
        matchCancelRequested = false;    // 이전 취소 표시를 지웁니다.
        pendingLoadGameScene = false;    // 남아 있던 씬 전환 요청을 지웁니다.
        lobbyPlayerCount = 0;            // 대기 인원을 비웁니다.
        lastMatchError = "";             // 이전 실패 메시지를 지웁니다.
        wantConnection = true;           // 이제부터 서버에 연결되어 있어야 하는 상태입니다.
        matchStarting = true;            // 연결 시도 중이라고 표시합니다.
        StartCoroutine(StartMatchRoutine()); // 연결 과정을 시작합니다.
    }

    // ===== 공개 메서드: 매칭 취소 =====
    public void CancelMatchmaking()
    {
        if (!IsMatchmaking) return;           // 매칭 중이 아니라면 할 일이 없습니다.
        matchCancelRequested = true;          // 취소 표시를 켭니다.
        isIntentionalDisconnect = true;       // 자동 재접속을 막습니다.
        wantConnection = false;               // 연결되어 있어야 하는 상태를 해제합니다.
        reconnectRequested = false;           // 대기 중인 재접속 요청도 취소합니다.
        pendingLoadGameScene = false;         // 예정된 씬 전환도 취소합니다.
        isWaitingInLobby = false;             // 로비 대기 상태를 끝냅니다.
        lobbyPlayerCount = 0;                 // 대기 인원을 비웁니다.
        WebSocket oldSocket = websocket;      // 닫을 웹소켓을 챙겨 둡니다.
        websocket = null;                     // 참조를 먼저 비웁니다.
        if (oldSocket != null) CloseQuietly(oldSocket); // 조용히 닫습니다.
        Debug.Log("[매칭 취소] 매칭을 취소하고 연결을 닫았습니다.");
    }

    private IEnumerator StartMatchRoutine()
    {
        bool ready = true; // 연결을 시도할 준비가 되었는지 나타냅니다.
        if (string.IsNullOrEmpty(sessionToken)) // 토큰이 없다면 먼저 로그인합니다.
        {
            bool loginOk = false;
            yield return LoginOnce(result => loginOk = result);
            ready = loginOk;
        }
        bool connected = false; // 연결 성공 여부입니다.
        if (ready && !matchCancelRequested) // 준비되었고 취소되지 않았다면
        {
            yield return TryConnectOnce(result => connected = result); // 웹소켓 연결을 1번 시도합니다.
            if (!connected && authFailed && !matchCancelRequested) // 토큰이 거절되었다면 새 토큰으로 한 번 더 시도합니다.
            {
                sessionToken = "";
                bool reLoginOk = false;
                yield return LoginOnce(result => reLoginOk = result);
                if (reLoginOk && !matchCancelRequested)
                {
                    yield return TryConnectOnce(result => connected = result);
                }
            }
        }
        matchStarting = false; // 연결 시도가 끝났습니다.
        if (matchCancelRequested) { wantConnection = false; isWaitingInLobby = false; yield break; } // 그 사이 취소했다면 끝냅니다.
        if (!connected) // 끝내 연결하지 못했다면
        {
            wantConnection = false;
            lastMatchError = "서버에 연결하지 못했습니다. 잠시 후 다시 시도해 주세요.";
            Debug.LogWarning("[매치 시작] 서버에 연결하지 못했습니다. 로비에서 다시 시도해 주세요.");
            yield break;
        }
        isWaitingInLobby = SceneManager.GetActiveScene().name != gameSceneName; // 연결 성공: 로비 씬에서 매치 시작을 기다립니다.
    }

    // ===== 공개 메서드: 로비로 돌아가기 =====
    public async void ReturnToLobby()
    {
        if (isReturningToLobby) return;   // 이미 돌아가는 중이라면 중복 실행하지 않습니다.
        isReturningToLobby = true;        // 돌아가는 중이라고 표시합니다.
        isIntentionalDisconnect = true;   // 자동 재접속을 막습니다.
        wantConnection = false;           // 연결되어 있어야 하는 상태를 해제합니다.
        reconnectRequested = false;       // 대기 중인 재접속 요청도 취소합니다.
        isWaitingInLobby = false;         // 로비 대기 상태도 해제합니다.
        pendingLoadGameScene = false;     // 예정된 씬 전환도 취소합니다.

        WebSocket oldSocket = websocket;  // 닫을 웹소켓을 챙겨 둡니다.
        websocket = null;                 // 참조를 먼저 비웁니다.

        LeaveArena();                     // 아레나 오브젝트와 보관함을 정리합니다.
        ResetPredictionState();           // 예측 상태와 HUD 값을 처음으로 되돌립니다.
        matchEnded = false;               // 매치 종료 표시도 지웁니다.

        if (oldSocket != null)
        {
            try { await oldSocket.Close(); } // 정상 종료 코드로 연결을 닫습니다.
            catch (Exception) { }
        }
        if (!isQuitting) SceneManager.LoadScene(lobbySceneName); // 로비 씬으로 전환합니다.
        isReturningToLobby = false;       // 돌아가는 작업이 끝났습니다.
    }

    private IEnumerator TitleLoginRoutine()
    {
        isTitleLogging = true;       // 로그인 시도 중이라고 표시합니다.
        loginFailedFinal = false;    // 실패 표시를 지웁니다.
        bool ok = false;
        yield return LoginWithRetry(result => ok = result); // 로그인을 (여러 번 재시도하며) 실행합니다.
        isTitleLogging = false;      // 시도가 끝났습니다.
        if (ok && !isQuitting) SceneManager.LoadScene(lobbySceneName); // 성공했다면 로비 씬으로 전환합니다.
        else if (!ok) { loginFailedFinal = true; OnConnectionFailed?.Invoke(); } // 끝내 실패했다면 알립니다.
    }

    private IEnumerator LoginOnlyRoutine()
    {
        bool ok = false;
        yield return LoginWithRetry(result => ok = result); // 로그인을 실행합니다.
        if (!ok) OnConnectionFailed?.Invoke();              // 끝내 실패했다면 알립니다.
    }

    private IEnumerator DirectGameStartRoutine()
    {
        if (IsLoggedIn) yield break;     // 이미 로그인된 상태라면 아무것도 하지 않습니다.
        isIntentionalDisconnect = false; // 일부러 나간 상태가 아닙니다.
        wantConnection = true;           // 연결되어 있어야 하는 상태입니다.
        bool loginOk = false;
        yield return LoginOnce(result => loginOk = result); // 로그인을 실행합니다.
        if (loginOk) ConnectWebSocket();                    // 성공했다면 곧바로 실시간 연결을 시작합니다.
        else
        {
            Debug.LogWarning("[로그인 실패] 자동 재시도를 시작합니다.");
            StartCoroutine(ReconnectRoutine()); // 서버가 켜질 때까지 다시 시도합니다.
        }
    }

    private IEnumerator LoginWithRetry(Action<bool> onDone)
    {
        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++) // 최대 시도 횟수만큼 반복합니다.
        {
            loginAttempt = attempt; // 몇 번째 시도인지 UI 가 읽을 수 있게 기록합니다.
            if (isQuitting) { onDone(false); yield break; } // 게임이 끝나는 중이라면 실패로 끝냅니다.
            bool ok = false;
            yield return LoginOnce(result => ok = result);  // 로그인을 1번 시도합니다.
            if (ok) { onDone(true); yield break; }          // 성공했다면 끝냅니다.
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay); // 점점 길어지는 대기 시간입니다.
            Debug.Log("[로그인 재시도] " + attempt + "/" + maxReconnectAttempts + "번째 실패, " + delay + "초 후 다시 시도합니다.");
            yield return new WaitForSecondsRealtime(delay);
        }
        onDone(false); // 모든 시도에 실패했습니다.
    }

    // ===== 예측 상태 초기화 =====
    private void ResetPredictionState()
    {
        needSnapToServer = true;        // 첫 스냅샷의 위치로 내 위치를 맞춰야 합니다.
        hasSpawn = false;               // 시작 위치를 받기 전까지 입력을 보내지 않습니다.
        history.Clear();                // 보냈던 입력 기록을 모두 지웁니다.
        nextSeq = 1;                    // 입력 순서 번호를 1부터 다시 시작합니다.
        lastSentDir = Vector2.zero;     // 마지막 방향을 "정지"로 되돌립니다.
        facingDir = new Vector2(0f, 1f); // 바라보는 방향도 기본값으로 되돌립니다.
        tickAccumulator = 0f;           // 틱 누적기를 비웁니다.
        visualOffset = Vector3.zero;    // 화면상의 어긋남을 없앱니다.
        currentMult = 1f;               // 이동 배율을 기본값으로 되돌립니다.
        myIsDead = false;               // 사망 표시를 지웁니다.
        matchEnded = false;             // 매치 종료 표시를 지웁니다.
        lastMatchEnd = null;            // 지난 매치 결과도 지웁니다.
        pendingChoices = null;          // 카드 선택 대기를 지웁니다.
        spectateTargetId = 0;           // 관전 대상을 비웁니다.
        myHp = 0f; myMaxHp = 0f;        // HUD 체력 값을 비웁니다.
        myLevel = 0; myExp = 0; myNextExp = 0; // HUD 성장 값을 비웁니다.
        myCardsText = "";               // HUD 카드 글자를 비웁니다.
        Array.Clear(myCardLevels, 0, myCardLevels.Length); // 카드 레벨 10칸을 모두 0 으로 비웁니다.
        phase = 0; matchTime = 0f;      // HUD 페이즈와 시간을 비웁니다.
        hasPrevMy = false;              // [18단계] 재접속 직후 값 변화가 데미지로 오인되지 않게 기록을 비웁니다.
        otherHp.Clear();                // [18단계] 상대 체력 기록도 비웁니다.
        mobHp.Clear();                  // [18단계] 몬스터 체력 기록도 비웁니다.
        ClearGemViews();                // 보석을 지웁니다.
    }

    // ===== 고정 틱 =====
    private void RunFixedTick()
    {
        prevPredictedPos = predictedPos; // 화면 보간을 위해 이동 전 논리 위치를 저장합니다.
        Vector2 sendInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")); // 키보드 입력입니다.
        VirtualJoystick moveStick = VirtualJoystick.MoveStick; // 이동 스틱입니다.
        if (moveStick != null) sendInput += moveStick.Direction; // 스틱 입력을 더합니다.
        if (sendInput.sqrMagnitude > 1f) sendInput = sendInput.normalized; // 길이를 1 로 줄입니다.
        if (enableCheatTestKeys && Input.GetKey(KeyCode.LeftShift)) sendInput *= speedHackMultiplier; // 안티치트 테스트용입니다.

        Vector2 dir = sendInput; // 예측에 쓰는 정규화 방향입니다.
        if (dir.sqrMagnitude > 1f) dir = dir.normalized; // 서버와 똑같이 길이를 1 로 맞춥니다.

        bool hasInput = dir.sqrMagnitude > 0.0001f;                    // 방향 입력이 있는지 확인합니다.
        bool serverThinksMoving = lastSentDir.sqrMagnitude > 0.0001f;  // 서버가 아직 "움직이는 중"으로 아는지 확인합니다.
        if (hasInput) facingDir = dir.normalized; // 바라보는 방향을 기억합니다.
        if (!hasInput && !serverThinksMoving) return; // 보낼 것이 없습니다.
        SendInputTick(hasInput ? sendInput : Vector2.zero, hasInput ? dir : Vector2.zero); // 입력을 1개 보냅니다.
    }

    private float CurrentStepMult()
    {
        if (myIsDead || matchEnded) return 0f; // 죽었거나 매치가 끝났다면 이동하지 않습니다.
        return currentMult;                     // 서버가 알려 준 배율을 씁니다.
    }

    private void SendInputTick(Vector2 rawInput, Vector2 dir)
    {
        if (nextSeq == 0) nextSeq = 1; // 번호가 한 바퀴 돌아 0 이 되면 1 로 건너뜁니다.
        uint seq = nextSeq++;          // 이번 입력의 순서 번호를 정합니다.
        float mult = CurrentStepMult();                       // 이번 틱의 이동 배율입니다.
        predictedPos = StepPosition(predictedPos, dir, mult); // 서버 응답을 기다리지 않고 1틱 분량만 이동합니다.
        InputRecord rec = new InputRecord { seq = seq, dir = dir, mult = mult, endPos = predictedPos }; // 입력 기록입니다.
        history.Add(rec);                                     // 기록 큐의 맨 뒤에 추가합니다.
        if (history.Count > maxHistory) history.RemoveAt(0);  // 너무 많이 쌓였다면 가장 오래된 기록을 버립니다.
        lastSentDir = dir;                                    // 마지막으로 보낸 방향을 기억합니다.
        ClientMessage msg = new ClientMessage
        {
            Input = new PlayerInput { InputX = rawInput.x, InputZ = rawInput.y, SequenceId = seq } // 좌표는 보내지 않고 입력만 담습니다.
        };
        SendBytes(msg.ToByteArray()); // 직렬화해서 웹소켓으로 보냅니다.
    }

    private Vector3 StepPosition(Vector3 pos, Vector2 dir, float mult)
    {
        float step = moveSpeed * fixedTickInterval * mult;              // 한 틱에 움직이는 거리입니다.
        pos.x = Mathf.Clamp(pos.x + dir.x * step, -mapLimitX, mapLimitX); // 좌우 이동 후 맵 경계 안으로 가둡니다.
        pos.z = Mathf.Clamp(pos.z + dir.y * step, -mapLimitZ, mapLimitZ); // 앞뒤 이동 후 맵 경계 안으로 가둡니다.
        return pos;                                                     // 계산된 위치를 돌려줍니다.
    }

    // ===== 공격 입력 =====
    private void HandleAttackInput()
    {
        VirtualJoystick aimStick = VirtualJoystick.AimStick; // 현재 켜져 있는 공격 스틱입니다.
        if (myIsDead || matchEnded) // 죽었거나 매치가 끝났다면 공격하지 않습니다.
        {
            if (aimStick != null) aimStick.ClearTap();
            return;
        }
        bool mouseHeld = Input.GetMouseButton(0) && Input.touchCount == 0; // 터치 중에는 마우스 공격을 무시합니다.
        if (mouseHeld && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) mouseHeld = false; // UI 위 클릭은 공격이 아닙니다.
        bool spaceHeld = Input.GetKey(KeyCode.Space); // 스페이스바를 누르고 있는지 확인합니다.
        bool stickManual = aimStick != null && aimStick.IsPressed && aimStick.IsDragging;  // 공격 스틱 드래그 중인지 확인합니다.
        bool stickAuto = aimStick != null && aimStick.IsPressed && !aimStick.IsDragging;   // 공격 스틱을 드래그 없이 누르고 있는지 확인합니다.
        bool stickTap = aimStick != null && aimStick.HasPendingTap;                        // 짧은 탭이 남아 있는지 확인합니다.
        if (!mouseHeld && !spaceHeld && !stickManual && !stickAuto && !stickTap) return;   // 아무 공격 입력도 없다면 끝냅니다.
        if (Time.time < nextAttackSendTime) return; // 아직 보낼 시간이 아니라면 기다립니다.

        Vector2 aim;  // 보낼 조준 방향입니다.
        bool autoAim; // 오토에임으로 보낼지 나타냅니다.
        if (stickManual) { aim = aimStick.AimDirection; autoAim = false; }       // 스틱 드래그: 수동 조준입니다.
        else if (mouseHeld) { aim = GetAimDirection(); autoAim = false; }        // 마우스 클릭: 수동 조준입니다.
        else { aim = spaceHeld ? GetAimDirection() : Vector2.zero; autoAim = true; } // 그 밖에는 오토에임입니다.
        if (aim.sqrMagnitude < 0.0001f) // 방향을 알 수 없다면
        {
            if (!autoAim) return; // 수동 조준인데 방향이 없으면 보내지 않습니다.
            aim = facingDir;      // 오토에임이면 마지막으로 바라본 방향을 참고용으로 보냅니다.
        }
        else facingDir = aim.normalized; // 조준한 방향을 바라보는 방향으로 기억합니다. (내 캐릭터가 그쪽을 향합니다)
        nextAttackSendTime = Time.time + attackSendInterval; // 다음 전송 가능 시각을 정합니다.
        if (aimStick != null) aimStick.ClearTap();           // 처리한 탭 표시를 지웁니다.
        ClientMessage msg = new ClientMessage { Attack = new PlayerAttack { DirX = aim.x, DirZ = aim.y, IsAutoAim = autoAim } };
        SendBytes(msg.ToByteArray()); // 직렬화해서 보냅니다.
    }

    private Vector2 GetAimDirection()
    {
        Camera cam = Camera.main; // 메인 카메라가 필요합니다.
        if (cam == null) return Vector2.zero;
        Ray ray = cam.ScreenPointToRay(Input.mousePosition); // 마우스 위치에서 쏘는 광선입니다.
        Plane ground = new Plane(Vector3.up, new Vector3(0f, predictedPos.y, 0f)); // 내 캐릭터 높이의 수평 바닥면입니다.
        float enter;
        if (!ground.Raycast(ray, out enter)) return Vector2.zero; // 바닥에 닿지 않으면 방향을 알 수 없습니다.
        Vector3 hit = ray.GetPoint(enter); // 바닥에 닿은 지점입니다.
        Vector2 d = new Vector2(hit.x - predictedPos.x, hit.z - predictedPos.z); // 내 위치에서 그 지점까지의 방향입니다.
        if (d.sqrMagnitude < 0.0001f) return Vector2.zero;
        return d.normalized; // 길이 1 로 정리해서 돌려줍니다.
    }

    private void HandleCardKeys()
    {
        if (pendingChoices == null) return; // 고를 카드가 없다면 할 일이 없습니다.
        int index = -1;
        if (Input.GetKeyDown(KeyCode.Alpha1)) index = 0;
        else if (Input.GetKeyDown(KeyCode.Alpha2)) index = 1;
        else if (Input.GetKeyDown(KeyCode.Alpha3)) index = 2;
        if (index >= 0 && index < pendingChoices.Count) SendSelectCard(index); // 유효한 선택이면 서버로 보냅니다.
    }

    public void SendSelectCard(int index)
    {
        if (pendingChoices == null || index < 0 || index >= pendingChoices.Count) return; // 고를 수 없는 상태면 보내지 않습니다.
        ClientMessage msg = new ClientMessage { SelectCard = new SelectCard { CardIndex = index } }; // 카드 순번을 포장합니다.
        SendBytes(msg.ToByteArray());                                  // 서버로 보냅니다.
        Debug.Log("[카드 선택] " + index + "번 카드를 선택했습니다.");
        pendingChoices = null;                                         // 선택 대기를 지웁니다.
    }

    // ===== [18단계] 내 캐릭터의 화면 위치와 방향 갱신 =====
    private void SyncMyTransform(float dt)
    {
        if (!hasSpawn) return; // 서버가 정해 준 시작 위치를 아직 받지 못했다면 건드리지 않습니다.
        visualOffset *= Mathf.Exp(-offsetDecay * dt); // 화면상의 어긋남을 0 으로 줄입니다.
        if (visualOffset.sqrMagnitude < 0.000001f) visualOffset = Vector3.zero;
        float alpha = Mathf.Clamp01(tickAccumulator / fixedTickInterval); // 현재 틱이 얼마나 진행됐는지(0~1)입니다.
        Vector3 smoothPos = Vector3.Lerp(prevPredictedPos, predictedPos, alpha); // 직전 틱과 현재 틱 사이를 이어 줍니다.
        if (myCharacter != null)
        {
            myCharacter.position = smoothPos + visualOffset; // 화면 위치 = 보간된 논리 위치 + 줄어드는 어긋남입니다.
            if (!myIsDead) RotateToward(myCharacter, new Vector3(facingDir.x, 0f, facingDir.y), dt); // [18단계] 이동/조준 방향으로 부드럽게 돌립니다.
        }
    }

    // ===== [18단계] Y축 기준 부드러운 회전 도우미 =====
    private void RotateToward(Transform t, Vector3 flatDir, float dt)
    {
        flatDir.y = 0f; // 높이는 무시합니다.
        if (flatDir.sqrMagnitude < 0.0001f) return; // 방향이 없으면 돌리지 않습니다.
        Quaternion want = Quaternion.LookRotation(flatDir.normalized, Vector3.up) * Quaternion.Euler(0f, modelYawOffset, 0f); // 목표 방향 + 모델 앞 방향 보정입니다.
        t.rotation = Quaternion.Slerp(t.rotation, want, 1f - Mathf.Exp(-rotateLerpSpeed * dt)); // Slerp 로 부드럽게 돌립니다.
    }

    // ===== [18단계] 상대, 몬스터, 투사체를 부드럽게 움직이고 방향을 돌립니다 =====
    private void SmoothMoveOthers(float dt)
    {
        float tPlayer = 1f - Mathf.Exp(-otherPlayerLerpSpeed * dt); // 상대 캐릭터용 보간 비율입니다.
        foreach (KeyValuePair<long, GameObject> pair in otherPlayers)
        {
            if (pair.Value == null) continue; // 이미 파괴되었다면 건너뜁니다.
            Vector3 target;
            if (targetPositions.TryGetValue(pair.Key, out target))
            {
                Vector3 cur = pair.Value.transform.position; // 지금 위치입니다.
                Vector3 toTarget = target - cur;             // 목표까지의 방향입니다.
                if (toTarget.x * toTarget.x + toTarget.z * toTarget.z > 0.01f) RotateToward(pair.Value.transform, toTarget, dt); // 0.1m 이상 움직일 때만 이동 방향을 봅니다.
                pair.Value.transform.position = Vector3.Lerp(cur, target, tPlayer); // 조금 이동합니다.
            }
        }
        float tMob = 1f - Mathf.Exp(-mobLerpSpeed * dt); // 몬스터용 보간 비율입니다.
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.go == null || !v.go.activeSelf) continue; // 없거나 숨겨져 있다면 건너뜁니다.
            Vector3 cur = v.go.transform.position;
            Vector3 toTarget = v.target - cur;
            if (v.kind != 1 && toTarget.x * toTarget.x + toTarget.z * toTarget.z > 0.01f) RotateToward(v.go.transform, toTarget, dt); // 캡슐은 제자리라 돌리지 않습니다.
            v.go.transform.position = Vector3.Lerp(cur, v.target, tMob); // 목표로 이동합니다.
        }
        float tProj = 1f - Mathf.Exp(-projectileLerpSpeed * dt); // 투사체용 보간 비율입니다.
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

    // ===== [18단계] 자폭 경고/광폭화 몬스터 깜빡임 (프리팹 색을 망가뜨리지 않게 경고 중일 때만 바꿉니다) =====
    private void UpdateMobBlink()
    {
        float blink = Mathf.PingPong(Time.time * 6f, 1f); // 0~1 을 왕복하는 값입니다.
        foreach (KeyValuePair<long, MobView> pair in mobViews)
        {
            MobView v = pair.Value;
            if (v.rend == null) continue; // 그리기 도구가 없다면 건너뜁니다.
            if (v.fusing) // 경고 중이라면
            {
                SetRendColor(v.rend, Color.Lerp(v.baseColor, Color.red, blink)); // 붉게 깜빡입니다.
                v.blinkApplied = true; // 색을 바꿨다고 기억합니다.
            }
            else if (v.blinkApplied) // 경고가 끝났고 색이 바뀐 상태라면
            {
                SetRendColor(v.rend, v.baseColor); // 원래 색으로 되돌립니다.
                v.blinkApplied = false;
            }
        }
    }

    // ===== C09 수호 구체 공전 =====
    private void UpdateOrbs()
    {
        float sinceSnap = Mathf.Min(Time.time - lastSnapshotTime, fixedTickInterval * 2f); // 스냅샷 이후 흐른 시간입니다. (최대 2틱)
        float tickF = lastServerTick + sinceSnap / fixedTickInterval; // 소수점이 있는 현재 틱입니다.

        List<long> removeIds = new List<long>(); // 구체를 지울 플레이어 목록입니다.
        foreach (KeyValuePair<long, List<GameObject>> pair in orbViews)
        {
            int lv;
            if (!orbLevels.TryGetValue(pair.Key, out lv) || lv <= 0) removeIds.Add(pair.Key); // 레벨이 없거나 0 이면 지웁니다.
        }
        foreach (long id in removeIds)
        {
            foreach (GameObject orb in orbViews[id]) { if (orb != null) Destroy(orb); }
            orbViews.Remove(id);
        }
        foreach (KeyValuePair<long, int> pair in orbLevels)
        {
            if (pair.Value <= 0) continue; // 카드가 없으면 건너뜁니다.
            Vector3 center;
            bool visible = true;
            if (pair.Key == MyPlayerId) // 나라면
            {
                center = myCharacter != null ? myCharacter.position : predictedPos;
                visible = !myIsDead;
            }
            else // 상대라면
            {
                GameObject go;
                if (!otherPlayers.TryGetValue(pair.Key, out go) || go == null) continue;
                center = go.transform.position;
                visible = go.activeSelf;
            }
            int n = pair.Value + 1; // 구체 개수입니다. (레벨 1 = 2개, 2 = 3개, 3 = 4개)
            List<GameObject> list;
            if (!orbViews.TryGetValue(pair.Key, out list)) { list = new List<GameObject>(); orbViews[pair.Key] = list; }
            while (list.Count < n) list.Add(CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(0.3f, 1f, 1f, 1f), Vector3.one * 0.8f)); // 모자라면 만듭니다.
            while (list.Count > n)
            {
                GameObject extra = list[list.Count - 1];
                if (extra != null) Destroy(extra);
                list.RemoveAt(list.Count - 1);
            }
            for (int i = 0; i < n; i++)
            {
                if (list[i] == null) continue;
                list[i].SetActive(visible);
                float a = tickF * orbStep + 2f * Mathf.PI * i / n; // 서버와 같은 각도 공식입니다.
                list[i].transform.position = new Vector3(center.x + orbOrbit * Mathf.Cos(a), center.y, center.z + orbOrbit * Mathf.Sin(a));
            }
        }
    }

    // ===== 안전 구역 선과 [18단계] 경계 벽/덮개 갱신 =====
    private void UpdateSafeBoundLine(float dt)
    {
        float k = 1f - Mathf.Exp(-10f * dt);
        displayedSafeBoundX = Mathf.Lerp(displayedSafeBoundX, targetSafeBoundX, k); // 가로 목표 값 쪽으로 부드럽게 따라갑니다.
        displayedSafeBoundZ = Mathf.Lerp(displayedSafeBoundZ, targetSafeBoundZ, k); // 세로 목표 값 쪽으로 부드럽게 따라갑니다.
        SetRectLine(safeBoundLine, displayedSafeBoundX, displayedSafeBoundZ);     // 선의 네 꼭짓점을 새 크기로 맞춥니다.
        UpdateZoneVisuals(displayedSafeBoundX, displayedSafeBoundZ);              // 경계 벽과 바깥 덮개도 같은 크기로 맞춥니다.
    }

    private LineRenderer CreateSquareLine(string objName, Color color, float width)
    {
        GameObject go = new GameObject(objName);           // 빈 오브젝트를 만듭니다.
        LineRenderer lr = go.AddComponent<LineRenderer>(); // 선 그리기 도구를 붙입니다.
        lr.loop = true;                                    // 끝점과 시작점을 이어 사각형을 만듭니다.
        lr.positionCount = 4;                              // 꼭짓점은 4개입니다.
        lr.useWorldSpace = true;                           // 월드 좌표를 씁니다.
        lr.widthMultiplier = width;                        // 선 굵기입니다.
        lr.material = MakeMaterial(color);                 // 선 색입니다.
        lr.startColor = color;                             // 시작 색입니다.
        lr.endColor = color;                               // 끝 색입니다.
        return lr;                                         // 만든 선을 돌려줍니다.
    }

    private void SetRectLine(LineRenderer lr, float halfX, float halfZ)
    {
        if (lr == null) return; // 선이 없다면 끝냅니다.
        float y = 0.08f;        // 바닥에 묻히지 않게 살짝 띄웁니다.
        lr.SetPosition(0, new Vector3(-halfX, y, -halfZ)); // 왼쪽 아래입니다.
        lr.SetPosition(1, new Vector3(-halfX, y, halfZ));  // 왼쪽 위입니다.
        lr.SetPosition(2, new Vector3(halfX, y, halfZ));   // 오른쪽 위입니다.
        lr.SetPosition(3, new Vector3(halfX, y, -halfZ));  // 오른쪽 아래입니다.
    }

    // ===== [18단계] 아레나 비주얼(바닥, 경계 벽, 바깥 덮개) 만들기 =====
    private void CreateArenaVisuals()
    {
        DestroyArenaVisuals(); // 혹시 남은 것이 있으면 지웁니다.
        arenaVisualsRoot = new GameObject("ArenaVisuals"); // 모두를 묶을 부모입니다.

        if (createGuideFloor) // 가이드 바닥을 만들도록 설정되어 있다면 (3D 맵 에셋을 쓰면 끄세요)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Quad); // 평평한 사각형입니다.
            floor.name = "GuideFloor";
            Collider fc = floor.GetComponent<Collider>();
            if (fc != null) Destroy(fc); // 충돌은 필요 없습니다.
            floor.transform.SetParent(arenaVisualsRoot.transform, false);
            floor.transform.position = new Vector3(0f, -0.02f, 0f);        // 바닥 살짝 아래입니다.
            floor.transform.rotation = Quaternion.Euler(90f, 0f, 0f);      // 눕힙니다.
            floor.transform.localScale = new Vector3(mapLimitX * 2f, mapLimitZ * 2f, 1f); // 가로 x 세로 크기입니다.
            Material mat = MakeMaterial(Color.white);                      // 텍스처를 씌울 머티리얼입니다.
            mat.mainTexture = MakeGridTexture();                           // 격자 텍스처를 입힙니다.
            mat.mainTextureScale = new Vector2(mapLimitX * 2f / 5f, mapLimitZ * 2f / 5f); // 5m 간격으로 반복합니다.
            floor.GetComponent<Renderer>().material = mat;
        }

        for (int i = 0; i < 4; i++) // 경계 벽 4개와 바깥 덮개 4개를 만듭니다.
        {
            if (showZoneWalls) zoneWalls[i] = MakeBox("ZoneWall_" + i, zoneWallColor);     // 반투명 빨간 벽입니다.
            if (showOutsideTint) outsideTints[i] = MakeBox("OutsideTint_" + i, outsideTintColor); // 바깥 바닥 덮개입니다.
        }
    }

    // 5m 간격 격자 텍스처를 만듭니다. (한 칸 64x64 픽셀, 테두리가 선입니다)
    private Texture2D MakeGridTexture()
    {
        int size = 64;                                       // 한 칸의 픽셀 크기입니다.
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false); // 밉맵 없는 텍스처입니다.
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool line = x < 2 || y < 2;                  // 왼쪽/아래 2픽셀이 선입니다.
                tex.SetPixel(x, y, line ? guideLineColor : guideFloorColor); // 선 또는 바닥 색입니다.
            }
        }
        tex.wrapMode = TextureWrapMode.Repeat;               // 반복해서 깔립니다.
        tex.Apply();                                         // 적용합니다.
        return tex;
    }

    // 색이 있는 상자 하나를 만들어 부모 아래에 둡니다.
    private GameObject MakeBox(string objName, Color color)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = objName;
        Collider c = box.GetComponent<Collider>();
        if (c != null) Destroy(c); // 충돌은 필요 없습니다.
        box.transform.SetParent(arenaVisualsRoot.transform, false);
        box.GetComponent<Renderer>().material = MakeMaterial(color); // 투명도가 되는 단색입니다.
        return box;
    }

    // 가로(halfX)·세로(halfZ) 안전 구역 길이에 맞춰 벽 4개와 바깥 덮개 4개의 위치/크기를 맞춥니다.
    private void UpdateZoneVisuals(float halfX, float halfZ)
    {
        float h = zoneWallHeight;                   // 벽 높이입니다.
        float th = 0.15f;                           // 벽 두께입니다.
        float outerX = Mathf.Max(0f, mapLimitX - halfX); // 가로 안전 구역 밖 띠의 두께입니다.
        float outerZ = Mathf.Max(0f, mapLimitZ - halfZ); // 세로 안전 구역 밖 띠의 두께입니다.
        // 벽: 0=북(+z), 1=남(-z), 2=동(+x), 3=서(-x)
        SetBox(zoneWalls[0], new Vector3(0f, h * 0.5f, halfZ), new Vector3(halfX * 2f, h, th));
        SetBox(zoneWalls[1], new Vector3(0f, h * 0.5f, -halfZ), new Vector3(halfX * 2f, h, th));
        SetBox(zoneWalls[2], new Vector3(halfX, h * 0.5f, 0f), new Vector3(th, h, halfZ * 2f));
        SetBox(zoneWalls[3], new Vector3(-halfX, h * 0.5f, 0f), new Vector3(th, h, halfZ * 2f));
        // 바깥 덮개: 북/남은 맵 전체 가로 폭, 동/서는 안전 구역 세로 높이만큼입니다.
        float midX = halfX + outerX * 0.5f;
        float midZ = halfZ + outerZ * 0.5f;
        float flat = 0.04f;
        SetBox(outsideTints[0], new Vector3(0f, flat, midZ), new Vector3(mapLimitX * 2f, flat, outerZ));
        SetBox(outsideTints[1], new Vector3(0f, flat, -midZ), new Vector3(mapLimitX * 2f, flat, outerZ));
        SetBox(outsideTints[2], new Vector3(midX, flat, 0f), new Vector3(outerX, flat, halfZ * 2f));
        SetBox(outsideTints[3], new Vector3(-midX, flat, 0f), new Vector3(outerX, flat, halfZ * 2f));
    }

    private void SetBox(GameObject box, Vector3 pos, Vector3 scale)
    {
        if (box == null) return; // 만들지 않았다면 끝냅니다.
        bool visible = scale.x > 0.01f && scale.y > 0.001f && scale.z > 0.01f; // 크기가 0 이면 숨깁니다.
        if (box.activeSelf != visible) box.SetActive(visible);
        if (!visible) return;
        box.transform.position = pos;   // 위치를 정합니다.
        box.transform.localScale = scale; // 크기를 정합니다.
    }

    private void DestroyArenaVisuals()
    {
        if (arenaVisualsRoot != null) Destroy(arenaVisualsRoot); // 부모를 지우면 자식도 함께 지워집니다.
        arenaVisualsRoot = null;
        for (int i = 0; i < 4; i++) { zoneWalls[i] = null; outsideTints[i] = null; } // 참조를 비웁니다.
    }

    private Material MakeMaterial(Color color)
    {
        Shader sh = Shader.Find("Sprites/Default"); // 어떤 렌더 파이프라인에서도 투명도가 되는 단순 셰이더입니다.
        Material mat = sh != null ? new Material(sh) : new Material(Shader.Find("Standard")); // 없으면 표준 셰이더로 대체합니다.
        mat.color = color; // 색을 정합니다.
        return mat;
    }

    private GameObject CreatePrimitiveVisual(PrimitiveType type, Color color, Vector3 scale)
    {
        GameObject go = GameObject.CreatePrimitive(type); // 기본 도형을 만듭니다.
        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col); // 판정은 서버가 하므로 충돌을 없앱니다.
        go.transform.localScale = scale;
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null) rend.material = MakeMaterial(color);
        return go;
    }

    // ===== 로그인 1회 시도 (HTTP) =====
    private IEnumerator LoginOnce(Action<bool> onDone)
    {
        if (string.IsNullOrEmpty(deviceId)) // 기기 ID 가 아직 정해지지 않았다면
        {
            deviceId = SystemInfo.deviceUniqueIdentifier; // 이 기기의 고유 ID 입니다.
#if UNITY_EDITOR
            deviceId = deviceId + "_" + UnityEngine.Random.Range(1000, 10000); // 에디터 멀티 테스트용 무작위 번호입니다.
            Debug.Log("[에디터 테스트] 가상 기기 ID = " + deviceId);
#endif
        }
        LoginRequest loginReq = new LoginRequest { DeviceId = deviceId }; // 로그인 요청 양식입니다.
        byte[] bodyBytes = loginReq.ToByteArray();                        // 바이너리로 포장합니다.
        Debug.Log($"[유니티 전송] URL='{httpBaseUrl}/login', 바이트={bodyBytes.Length}, ID='{loginReq.DeviceId}'");

        using (UnityWebRequest request = new UnityWebRequest(httpBaseUrl + "/login", UnityWebRequest.kHttpVerbPOST))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyBytes);          // 보낼 데이터를 실어 줍니다.
            request.downloadHandler = new DownloadHandlerBuffer();            // 응답을 받아 둘 그릇입니다.
            request.SetRequestHeader("Content-Type", "application/x-protobuf"); // 프로토콜 버퍼 데이터라고 표시합니다.
            request.timeout = 5;                                              // 5초 안에 답하지 않으면 실패입니다.
#if UNITY_EDITOR
            if (allowSelfSignedInEditor)
            {
                request.certificateHandler = new DevAcceptAllCertificates(); // 자체 서명 인증서를 통과시킵니다.
                request.disposeCertificateHandlerOnDispose = true;
            }
#endif
            yield return request.SendWebRequest(); // 요청을 보내고 응답을 기다립니다.

            if (request.responseCode == 401) // 서버가 401 을 돌려줬다면
            {
                sessionToken = "";
                authFailed = true;
                Debug.LogWarning("[보안] 로그인 요청이 401(인증 실패)로 거절되었습니다.");
                onDone(false);
                yield break;
            }
            if (request.result != UnityWebRequest.Result.Success) // 통신 자체가 실패했다면
            {
                Debug.LogWarning("[로그인 실패] 서버 통신 오류: " + request.error);
                onDone(false);
                yield break;
            }
            byte[] responseBytes = request.downloadHandler.data; // 서버가 돌려준 데이터입니다.
            LoginResponse loginRes;
            try { loginRes = LoginResponse.Parser.ParseFrom(responseBytes); } // 응답 양식으로 개봉합니다.
            catch (Exception e)
            {
                Debug.LogError("[로그인 실패] 응답 해석 오류: " + e.Message);
                onDone(false);
                yield break;
            }
            if (!loginRes.Success || string.IsNullOrEmpty(loginRes.SessionToken)) // 서버가 실패라고 답했다면
            {
                Debug.LogError("[로그인 거절] " + loginRes.Message);
                onDone(false);
                yield break;
            }
            MyPlayerId = loginRes.PlayerId;       // 플레이어 번호를 저장합니다.
            sessionToken = loginRes.SessionToken; // 새 토큰을 기억합니다.
            authFailed = false;                   // 인증 실패 표시를 끕니다.
            IsLoggedIn = true;                    // 로그인 완료 표시를 켭니다.
            Debug.Log("[로그인 성공] 내 플레이어 번호 = " + MyPlayerId + " / 새 토큰 수령 완료");
        }
        onDone(true); // 성공을 알립니다.
    }

    // ===== 웹소켓 연결 1회 시도 =====
    private async void ConnectWebSocket()
    {
        WebSocket oldSocket = websocket; // 이전 연결이 남아 있다면 챙겨 둡니다.
        websocket = null;                // 이전 연결 참조를 비웁니다.
        if (oldSocket != null) CloseQuietly(oldSocket); // 조용히 닫습니다.
        socketClosedFlag = false; // 이번 시도의 "닫힘" 표시를 초기화합니다.
        authFailed = false;       // 이번 시도의 "인증 실패" 표시도 초기화합니다.

        WebSocket socket; // 이번에 만들 웹소켓 통로입니다.
#if UNITY_WEBGL && !UNITY_EDITOR
        string urlWithToken = wsUrl + "?token=" + UnityWebRequest.EscapeURL(sessionToken); // WebGL 은 헤더를 못 붙여서 주소로 보냅니다.
        socket = new WebSocket(urlWithToken);
#else
        Dictionary<string, string> headers = new Dictionary<string, string>();
        headers["Authorization"] = "Bearer " + sessionToken; // 토큰을 HTTP 헤더에 숨겨서 보냅니다.
        socket = new WebSocket(wsUrl, headers);
#endif
        websocket = socket; // 새 통로를 현재 사용 중인 통로로 등록합니다.

        socket.OnOpen += () =>
        {
            if (socket != websocket) { CloseQuietly(socket); return; } // 교체된 옛 통로가 뒤늦게 열렸다면 바로 닫습니다.
            Debug.Log("[WebSocket] 서버 인증 통과 및 실시간 연결 성공!");
            connectionJustOpened = true; // 예측 상태 초기화를 요청합니다.
            OnConnected?.Invoke();       // 연결 성공을 알립니다.
        };
        socket.OnError += (errorMsg) =>
        {
            Debug.LogWarning("[WebSocket] 오류: " + errorMsg);
            if (errorMsg != null && (errorMsg.Contains("401") || errorMsg.IndexOf("Unauthorized", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                if (socket == websocket) { authFailed = true; Debug.LogWarning("[보안] 서버가 토큰을 거절했습니다(401). 새 토큰을 받아 다시 연결합니다."); }
            }
        };
        socket.OnClose += (closeCode) =>
        {
            if (socket != websocket) return; // 교체되었거나 일부러 닫은 옛 통로의 알림은 무시합니다.
            socketClosedFlag = true;
            Debug.Log("[WebSocket] 연결 종료 (코드: " + closeCode + ")");
            if (ShouldAutoReconnect()) reconnectRequested = true; // 재접속이 필요하다고 표시합니다.
        };
        socket.OnMessage += (bytes) => { HandleServerMessage(bytes); }; // 도착한 데이터를 처리합니다.

        try { await socket.Connect(); }
        catch (Exception e)
        {
            Debug.LogWarning("[WebSocket] 연결 시도 실패: " + e.Message);
            if (socket == websocket)
            {
                socketClosedFlag = true;
                if (ShouldAutoReconnect()) reconnectRequested = true;
            }
        }
    }

    private async void CloseQuietly(WebSocket socket)
    {
        try { await socket.Close(); } // 연결을 닫습니다.
        catch (Exception) { }         // 이미 닫혀 있는 등의 오류는 무시합니다.
    }

    private IEnumerator TryConnectOnce(Action<bool> onDone)
    {
        ConnectWebSocket(); // 현재 저장된 토큰으로 연결을 시도합니다.
        float waited = 0f;  // 기다린 시간입니다.
        while (waited < connectTimeout && !IsConnected && !socketClosedFlag && !matchCancelRequested)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        onDone(IsConnected); // 연결이 열렸는지 알립니다.
    }

    // ===== 자동 재접속 루틴 =====
    private IEnumerator ReconnectRoutine()
    {
        isReconnecting = true;       // 재접속 진행 표시를 켭니다.
        OnReconnecting?.Invoke();    // 재접속 시작을 알립니다.
        Debug.Log("[재접속] 연결이 끊겨 자동 재접속을 시작합니다.");

        for (int attempt = 1; attempt <= maxReconnectAttempts; attempt++)
        {
            float delay = Mathf.Min(baseReconnectDelay * Mathf.Pow(2f, attempt - 1), maxReconnectDelay); // 점점 늘어나는 대기 시간입니다.
            Debug.Log("[재접속] " + attempt + "/" + maxReconnectAttempts + "번째 시도 (" + delay + "초 후)");
            yield return new WaitForSecondsRealtime(delay);

            if (isQuitting || isIntentionalDisconnect || !wantConnection) { isReconnecting = false; yield break; } // 그만둬야 하는 상태라면 끝냅니다.

            bool needLogin = !IsLoggedIn || string.IsNullOrEmpty(sessionToken) || authFailed
                             || (attempt > 1 && attempt % reLoginEvery == 0); // 새로 로그인이 필요한지 판단합니다.
            if (needLogin)
            {
                sessionToken = "";
                bool loginOk = false;
                yield return LoginOnce(result => loginOk = result);
                if (!loginOk) continue; // 실패했다면 다음 시도로 넘어갑니다.
            }
            bool connected = false;
            yield return TryConnectOnce(result => connected = result); // 연결을 1번 시도합니다.
            if (!connected && authFailed) // 토큰이 거절되었다면
            {
                sessionToken = "";
                Debug.LogWarning("[재접속] 토큰이 거절되어 즉시 재로그인 후 다시 연결합니다.");
                bool reLoginOk = false;
                yield return LoginOnce(result => reLoginOk = result);
                if (reLoginOk) yield return TryConnectOnce(result => connected = result);
            }
            if (connected)
            {
                Debug.Log("[재접속] 성공! 다시 실시간 연결되었습니다.");
                isReconnecting = false;
                yield break;
            }
            Debug.LogWarning("[재접속] " + attempt + "번째 시도 실패");
        }

        isReconnecting = false; // 모든 시도에 실패했다면 포기합니다.
        if (isWaitingInLobby) // 로비에서 대기 중이었다면 이유를 남깁니다.
        {
            isWaitingInLobby = false;
            wantConnection = false;
            lastMatchError = "서버와의 연결이 끊어졌습니다. 다시 시도해 주세요.";
        }
        Debug.LogError("[재접속] 모든 시도에 실패했습니다. 네트워크 상태를 확인해 주세요.");
        OnConnectionFailed?.Invoke(); // 포기 사실을 알립니다.
    }

    public void RetryNow()
    {
        if (isReconnecting || IsConnected) return; // 이미 재접속 중이거나 연결되어 있다면 할 일이 없습니다.
        isIntentionalDisconnect = false;    // 일부러 나간 상태를 해제합니다.
        wantConnection = true;              // 연결되어 있어야 하는 상태로 되돌립니다.
        StartCoroutine(ReconnectRoutine()); // 재접속 루틴을 새로 시작합니다.
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused && IsLoggedIn && !IsConnected && ShouldAutoReconnect()) reconnectRequested = true; // 앱으로 돌아왔는데 끊겨 있다면 재접속을 요청합니다.
    }

    // ===== 서버 패킷 처리 =====
    private void HandleServerMessage(byte[] bytes)
    {
        if (!Application.isPlaying) return; // 플레이 모드가 종료된 뒤 도착한 패킷은 무시합니다.

        if (!arenaReady) // 아레나가 아직 준비되지 않았다면
        {
            if (isWaitingInLobby) // 로비에서 매치 시작을 기다리는 중이라면 스냅샷은 인원 확인에만 씁니다.
            {
                try
                {
                    ServerMessage peek = ServerMessage.Parser.ParseFrom(bytes);
                    if (peek.PayloadCase == ServerMessage.PayloadOneofCase.Snapshot)
                    {
                        lobbyPlayerCount = peek.Snapshot.Players.Count; // 대기 인원을 기록합니다.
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
        try { msg = ServerMessage.Parser.ParseFrom(bytes); } // 바이너리를 서버 포장지로 개봉합니다.
        catch (Exception e)
        {
            Debug.LogWarning("[WebSocket] 서버 패킷 해석 실패: " + e.Message);
            return;
        }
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
        if (correction.Position == null) return; // 좌표가 비어 있으면 무시합니다.
        Vector3 correctedPos = new Vector3(correction.Position.X, correction.Position.Y, correction.Position.Z);
        predictedPos = correctedPos;      // 내 논리 위치를 즉시 바꿉니다.
        prevPredictedPos = correctedPos;  // 직전 틱 위치도 같게 맞춥니다.
        visualOffset = Vector3.zero;      // 화면상의 어긋남을 없앱니다.
        history.Clear();                  // 이전 입력 기록은 지웁니다.
        Debug.LogWarning("[안티치트] 서버에 의해 위치가 보정되었습니다 -> " + correctedPos);
        OnPositionCorrected?.Invoke(correctedPos);
    }

    // ===== [18단계] 경험치 보석 생성 (expGemPrefab) =====
    private void HandleSpawnGem(SpawnGem g)
    {
        if (g.Position == null) return;            // 위치가 없으면 무시합니다.
        if (gemViews.ContainsKey(g.GemId)) return; // 이미 있는 보석이면 중복 생성하지 않습니다.
        Vector3 pos = new Vector3(g.Position.X, 0.3f, g.Position.Z); // 바닥에서 살짝 띄운 위치입니다.
        GameObject go;
        if (expGemPrefab != null) go = Instantiate(expGemPrefab, pos, Quaternion.identity); // 프리팹이 있으면 복제합니다.
        else
        {
            go = CreatePrimitiveVisual(PrimitiveType.Sphere, new Color(1f, 0.9f, 0.1f, 1f), Vector3.one * 0.5f); // 없으면 노란 작은 구입니다.
            go.transform.position = pos;
        }
        go.name = "Gem_" + g.GemId;
        gemViews[g.GemId] = go;
    }

    private void HandleCollectGem(CollectGem c)
    {
        GameObject go;
        if (gemViews.TryGetValue(c.GemId, out go))
        {
            if (go != null) Destroy(go);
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
        pendingChoices = new List<string>(c.CardIds); // 카드 후보 목록을 기억합니다.
        levelUpChoiceStartTime = Time.time;           // 선택지를 받은 시각을 기록합니다.
        Debug.Log("[레벨업] 카드 선택지: " + string.Join(", ", pendingChoices) + "  (10초 안에 안 고르면 0번 자동 선택)");
        OnLevelUpChoices?.Invoke(pendingChoices);     // UI 가 구독할 수 있게 알립니다.
    }

    private void HandleMatchEnd(MatchEnd end)
    {
        matchEnded = true;      // 매치가 끝났다고 표시합니다.
        lastMatchEnd = end;     // 결과를 보관합니다.
        pendingChoices = null;  // 고르지 않은 카드 선택지를 비웁니다.
        Debug.Log("[매치 종료] 우승자 = " + end.WinnerId);
        foreach (RankEntry r in end.Rankings)
        {
            Debug.Log("  " + r.Rank + "위  플레이어 " + r.PlayerId + "  생존 " + r.SurviveTime.ToString("F1") + "초  킬 " + r.Kills);
        }
        OnMatchEnded?.Invoke(end); // 결과 화면이 구독할 수 있게 알립니다.
    }

    // ===== [18단계] 방 스냅샷 처리 =====
    private void HandleSnapshot(RoomSnapshot snapshot)
    {
        lastServerTick = snapshot.ServerTick;   // 서버 틱을 기억합니다.
        lastSnapshotTime = Time.time;           // 받은 시각을 기억합니다.
        phase = snapshot.Phase;                 // 페이즈를 기억합니다.
        matchTime = snapshot.MatchTime;         // 매치 시간을 기억합니다.
        targetSafeBoundX = snapshot.SafeBoundX > 0f ? snapshot.SafeBoundX : snapshot.SafeBound; // 가로 안전 구역 목표 크기를 기억합니다.
        targetSafeBoundZ = snapshot.SafeBoundZ > 0f ? snapshot.SafeBoundZ : snapshot.SafeBound; // 세로 안전 구역 목표 크기를 기억합니다.

        HashSet<long> idsInSnapshot = new HashSet<long>(); // 이번 스냅샷에 있는 상대 플레이어 번호들입니다.
        HashSet<long> allIds = new HashSet<long>();        // 이번 스냅샷의 모든 플레이어 번호입니다.

        foreach (PlayerState p in snapshot.Players)
        {
            if (p.Position == null) continue;
            allIds.Add(p.PlayerId);
            Vector3 pos = new Vector3(p.Position.X, p.Position.Y, p.Position.Z);

            int orbLv = (p.CardLevels != null && p.CardLevels.Count > 8) ? p.CardLevels[8] : 0; // C09 수호 구체 레벨입니다.
            orbLevels[p.PlayerId] = orbLv;

            if (p.PlayerId == MyPlayerId) // 나 자신이라면
            {
                TrackMyChanges(p); // [18단계] 값을 덮어쓰기 전에 이전 값과 비교해 데미지/회복/경험치 글자를 띄웁니다.
                myIsDead = p.IsDead;
                currentMult = p.MoveSpeedMult > 0f ? p.MoveSpeedMult : 1f;
                myHp = p.Hp; myMaxHp = p.MaxHp;
                myLevel = p.Level; myExp = p.Exp; myNextExp = p.NextExp;
                myCardsText = string.Join(",", p.ActiveCards);
                for (int ci = 0; ci < myCardLevels.Length; ci++)
                {
                    myCardLevels[ci] = (p.CardLevels != null && ci < p.CardLevels.Count) ? p.CardLevels[ci] : 0;
                }
                ReconcileWithServer(pos, p.LastProcessedSeq); // 서버가 확정한 내 위치로 재조정합니다.
                continue;
            }

            idsInSnapshot.Add(p.PlayerId);
            GameObject existing;
            bool found = otherPlayers.TryGetValue(p.PlayerId, out existing) && existing != null;
            if (!found) existing = SpawnOtherPlayer(p.PlayerId, pos); // 화면에 없다면 새로 만듭니다.
            else targetPositions[p.PlayerId] = pos;                   // 있으면 목표 위치만 갱신합니다.

            float prevHp; // [18단계] 이 상대의 이전 체력입니다.
            if (found && otherHp.TryGetValue(p.PlayerId, out prevHp) && prevHp > 0f)
            {
                Vector3 head = pos + Vector3.up * floatingTextHeight;
                if (p.Hp < prevHp - 0.01f) SpawnFloating(head, "-" + Mathf.CeilToInt(prevHp - p.Hp), damageColor); // 맞았다면 노랑 숫자입니다.
                else if (p.Hp > prevHp + 0.01f && !p.IsDead) SpawnFloating(head, "+" + Mathf.CeilToInt(p.Hp - prevHp), healColor); // 회복이면 초록 숫자입니다.
            }
            otherHp[p.PlayerId] = p.Hp; // 이번 체력을 기록합니다.

            existing.SetActive(!p.IsDead); // 죽은 상대는 숨깁니다.
            WorldHealthBar otherBar;
            if (otherBars.TryGetValue(p.PlayerId, out otherBar) && otherBar != null)
            {
                otherBar.SetInfo(p.Level, p.Hp, p.MaxHp, !p.IsDead); // 레벨, 체력을 갱신하고 죽었다면 숨깁니다.
            }
            OnOtherPlayerMoved?.Invoke(p.PlayerId, pos);
        }

        List<long> toRemove = new List<long>(); // 스냅샷 명단에 없는데 화면에 남은 상대를 모읍니다.
        foreach (long id in otherPlayers.Keys) { if (!idsInSnapshot.Contains(id)) toRemove.Add(id); }
        foreach (long id in toRemove) RemoveOtherPlayer(id);
        List<long> orbRemove = new List<long>();
        foreach (long id in orbLevels.Keys) { if (!allIds.Contains(id)) orbRemove.Add(id); }
        foreach (long id in orbRemove) orbLevels.Remove(id);

        SyncProjectiles(snapshot.Projectiles);               // 투사체를 화면에 맞춥니다.
        SyncMobs(snapshot.Mobs);                             // 몬스터를 화면에 맞춥니다.
        SyncMeteors(snapshot.Meteors, snapshot.ServerTick);  // 유성 장판을 화면에 맞춥니다.
    }

    // ===== [18단계] 투사체 (내 것은 playerProjectilePrefab, 남의 것은 enemyProjectilePrefab) =====
    private void SyncProjectiles(IList<ProjectileState> list)
    {
        HashSet<long> seen = new HashSet<long>();
        foreach (ProjectileState ps in list)
        {
            if (ps.Position == null) continue;
            seen.Add(ps.ProjectileId);
            Vector3 pos = new Vector3(ps.Position.X, 0.5f, ps.Position.Z); // 바닥에서 살짝 띄운 위치입니다.
            ProjView v;
            if (!projViews.TryGetValue(ps.ProjectileId, out v) || v.go == null) // 화면에 없다면
            {
                bool mine = ps.OwnerId == MyPlayerId; // 내 투사체인지 확인합니다.
                GameObject prefab = mine ? playerProjectilePrefab : (enemyProjectilePrefab != null ? enemyProjectilePrefab : playerProjectilePrefab); // 남의 것은 전용 프리팹, 없으면 공용입니다.
                GameObject go;
                bool scaleToServer;
                if (prefab != null)
                {
                    go = Instantiate(prefab, pos, Quaternion.identity); // 프리팹을 복제합니다.
                    scaleToServer = scalePrefabToServerRadius;          // 설정에 따라 크기를 맞춥니다.
                }
                else
                {
                    Color c = mine ? new Color(1f, 0.9f, 0.2f, 1f) : new Color(1f, 0.2f, 0.8f, 1f); // 내 것은 노랑, 남의 것은 자홍입니다.
                    go = CreatePrimitiveVisual(PrimitiveType.Sphere, c, Vector3.one);
                    go.transform.position = pos;
                    scaleToServer = true;                               // 기본 도형은 서버 반경에 맞춥니다.
                }
                go.name = "Projectile_" + ps.ProjectileId;
                v = new ProjView { go = go, target = pos, scaleToServer = scaleToServer };
                projViews[ps.ProjectileId] = v;
            }
            v.target = pos; // 목표 위치를 갱신합니다.
            if (v.scaleToServer) v.go.transform.localScale = Vector3.one * (ps.Radius * 2f); // 서버 반경에 맞춰 크기를 정합니다.
        }
        List<long> gone = new List<long>();
        foreach (long id in projViews.Keys) { if (!seen.Contains(id)) gone.Add(id); }
        foreach (long id in gone)
        {
            if (projViews[id].go != null) Destroy(projViews[id].go);
            projViews.Remove(id);
        }
    }

    // ===== [18단계] 몬스터 (종류별 프리팹, 종류별 체력바 높이, 데미지 글자) =====
    private void SyncMobs(IList<MobState> list)
    {
        HashSet<long> seen = new HashSet<long>();
        foreach (MobState ms in list)
        {
            if (ms.Position == null) continue;
            seen.Add(ms.MobId);
            float diameter = ms.Radius * 2f;
            float y = ms.Kind == 3 ? 1f : ms.Radius; // 바닥에 닿도록 높이를 정합니다.
            Vector3 pos = new Vector3(ms.Position.X, y, ms.Position.Z);

            MobView v;
            if (!mobViews.TryGetValue(ms.MobId, out v) || v.go == null) // 화면에 없다면
            {
                v = CreateMobView(ms.Kind, pos); // 종류에 맞게 새로 만듭니다.
                float barHeight = ms.Kind == 3 ? bossHealthBarOffset : monsterHealthBarOffset; // [18단계] 종류별 체력바 높이입니다.
                float barWidth = ms.Kind == 3 ? bossBarWidth : mobBarWidth;
                Color barColor = ms.Kind == 3 ? bossBarColor : mobBarColor;
                v.bar = CreateWorldBar(v.go.transform, barHeight, barWidth, barColor);
                v.bar.SetName(MobName(ms.Kind));
                mobViews[ms.MobId] = v;
            }

            float prevHp; // [18단계] 이 몬스터의 이전 체력입니다.
            if (mobHp.TryGetValue(ms.MobId, out prevHp) && prevHp > 0f)
            {
                Vector3 head = pos + Vector3.up * (ms.Kind == 3 ? 3f : ms.Radius + 1f); // 몬스터 머리 위입니다.
                if (ms.Hp < prevHp - 0.01f) SpawnFloating(head, "-" + Mathf.CeilToInt(prevHp - ms.Hp), damageColor); // 맞았다면 노랑 숫자입니다.
                else if (ms.Hp > prevHp + 0.01f && ms.IsAlive) SpawnFloating(head, "+" + Mathf.CeilToInt(ms.Hp - prevHp), healColor); // 회복이면 초록 숫자입니다.
            }
            mobHp[ms.MobId] = ms.Hp; // 이번 체력을 기록합니다.

            v.target = pos;          // 목표 위치를 갱신합니다.
            v.fusing = ms.IsFusing;  // 경고/광폭화 상태를 갱신합니다.
            if (v.scaleToServer) // 기본 도형일 때만 서버 반경에 맞춰 크기를 정합니다.
            {
                v.go.transform.localScale = ms.Kind == 3 ? new Vector3(diameter, 1f, diameter) : Vector3.one * diameter;
            }
            if (v.bar != null) v.bar.SetInfo(0, ms.Hp, ms.MaxHp, ms.IsAlive); // 체력을 갱신하고 죽었다면 체력바를 숨깁니다.

            if (ms.IsAlive && !v.go.activeSelf) { v.go.SetActive(true); v.go.transform.position = pos; } // 되살아났다면 제자리에서 나타납니다.
            else if (!ms.IsAlive && v.go.activeSelf) v.go.SetActive(false);                            // 죽었다면 숨깁니다.
        }
        List<long> gone = new List<long>();
        foreach (long id in mobViews.Keys) { if (!seen.Contains(id)) gone.Add(id); }
        foreach (long id in gone)
        {
            if (mobViews[id].go != null) Destroy(mobViews[id].go);
            DestroyBar(mobViews[id].bar);
            mobViews.Remove(id);
            mobHp.Remove(id);
        }
    }

    // ===== [18단계] 몬스터 종류에 맞는 화면 오브젝트 (프리팹 또는 기본 도형) =====
    private MobView CreateMobView(int kind, Vector3 pos)
    {
        GameObject prefab; // 종류별 프리팹입니다.
        if (kind == 1) prefab = itemCapsulePrefab;      // 1 = 에너지 캡슐
        else if (kind == 2) prefab = monsterPrefab;     // 2 = 경비 드론
        else prefab = bossPrefab;                       // 3 = 아레나 워든

        GameObject go;
        Color baseColor;
        bool scaleToServer;
        if (prefab != null) // 프리팹이 연결되어 있다면
        {
            go = Instantiate(prefab, pos, Quaternion.identity);
            scaleToServer = scalePrefabToServerRadius; // 설정에 따라 크기를 맞춥니다.
            baseColor = Color.white;                   // 아래에서 렌더러의 원래 색으로 덮어씁니다.
        }
        else // 프리팹이 없다면 기본 도형입니다.
        {
            scaleToServer = true;
            if (kind == 1) { baseColor = new Color(0.2f, 0.9f, 1f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Cube, baseColor, Vector3.one); }
            else if (kind == 2) { baseColor = new Color(1f, 0.6f, 0.1f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Sphere, baseColor, Vector3.one); }
            else { baseColor = new Color(0.6f, 0.2f, 0.9f, 1f); go = CreatePrimitiveVisual(PrimitiveType.Cylinder, baseColor, Vector3.one); }
        }
        go.transform.position = pos;
        go.name = "Mob_kind" + kind;
        Renderer rend = go.GetComponentInChildren<Renderer>(); // 색을 바꿀 그리기 도구입니다. (프리팹이면 자식에 있을 수 있습니다)
        if (prefab != null && rend != null) baseColor = GetRendColor(rend); // 프리팹은 원래 색을 깜빡임 기준으로 삼습니다.
        return new MobView { go = go, rend = rend, baseColor = baseColor, target = pos, fusing = false, kind = kind, scaleToServer = scaleToServer };
    }

    // ===== 유성 장판 =====
    private void SyncMeteors(IList<MeteorZone> list, uint serverTick)
    {
        while (meteorViews.Count < list.Count) // 장판 오브젝트가 모자라면
        {
            GameObject z = CreatePrimitiveVisual(PrimitiveType.Cylinder, new Color(1f, 0.3f, 0f, 0.3f), Vector3.one); // 얇은 원판을 만듭니다.
            z.name = "MeteorZone";
            meteorViews.Add(z);
        }
        for (int i = 0; i < meteorViews.Count; i++)
        {
            GameObject z = meteorViews[i];
            if (z == null) continue;
            if (i >= list.Count) { z.SetActive(false); continue; } // 이번에 쓰지 않는 오브젝트라면 숨깁니다.
            MeteorZone mz = list[i];
            if (mz.Position == null) { z.SetActive(false); continue; }
            z.SetActive(true);
            z.transform.position = new Vector3(mz.Position.X, 0.06f, mz.Position.Z); // 바닥 위에 놓습니다.
            z.transform.localScale = new Vector3(mz.Radius * 2f, 0.01f, mz.Radius * 2f); // 원 크기를 정합니다.
            long remain = (long)mz.ExplodeTick - (long)serverTick;       // 남은 틱입니다.
            float t = Mathf.Clamp01(1f - remain / meteorDelayTicks);     // 0(막 예약됨) ~ 1(곧 폭발) 진행도입니다.
            Renderer rend = z.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.material.color = new Color(1f, Mathf.Lerp(0.6f, 0.1f, t), 0f, Mathf.Lerp(0.15f, 0.85f, t)); // 진행될수록 진하고 붉어집니다.
            }
        }
    }

    // ===== 서버 재조정 =====
    private void ReconcileWithServer(Vector3 serverPos, uint lastProcessedSeq)
    {
        if (needSnapToServer) // 접속/재접속 직후 첫 스냅샷이라면
        {
            predictedPos = serverPos;
            prevPredictedPos = serverPos;
            visualOffset = Vector3.zero;
            history.Clear();
            tickAccumulator = 0f;
            needSnapToServer = false;
            hasSpawn = true; // 입력을 보내도 된다고 표시합니다.
            Debug.Log("[서버 위치 동기화] 서버가 정해 준 내 위치 = " + serverPos);
            return;
        }
        Vector3 serverFlat = new Vector3(serverPos.x, predictedPos.y, serverPos.z); // 높이는 내 예측값을 그대로 둡니다.

        if (lastProcessedSeq == 0) // 서버가 아직 내 입력을 하나도 처리하지 않은 상태
        {
            if (history.Count == 0 && FlatDistance(serverFlat, predictedPos) > reconcileTolerance)
            {
                ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos)); // 서버 위치를 받아들입니다.
            }
            return;
        }

        int idx = -1; // 같은 번호의 내 기록 위치입니다.
        for (int i = 0; i < history.Count; i++) { if (history[i].seq == lastProcessedSeq) { idx = i; break; } }

        if (idx < 0) // 같은 번호의 기록이 없다면
        {
            if (history.Count > 0 && (int)(lastProcessedSeq - history[0].seq) < 0) return; // 이미 정리된 옛 스냅샷이면 무시합니다.
            if (FlatDistance(serverFlat, predictedPos) > hardSnapDistance) // 오차가 아주 클 때만 즉시 이동합니다.
            {
                ApplyReconciledPosition(serverFlat, FlatDistance(serverFlat, predictedPos));
                history.Clear();
            }
            return;
        }
        if (idx > 0) history.RemoveRange(0, idx); // 서버가 이미 처리한 옛 기록은 지웁니다.

        InputRecord acked = history[0]; // 서버가 마지막으로 처리한 입력의 내 기록입니다.
        float error = FlatDistance(serverFlat, acked.endPos); // 점 대 점 비교입니다.
        if (error <= reconcileTolerance) return; // 오차가 허용 범위 안이라면 예측이 맞은 것입니다.

        acked.endPos = serverFlat;      // 기준 기록의 위치를 서버 확정 위치로 고칩니다.
        Vector3 replayPos = serverFlat; // 서버 위치에서 출발합니다.
        for (int i = 1; i < history.Count; i++) // 서버가 아직 처리하지 못한 입력들을 다시 적용합니다.
        {
            replayPos = StepPosition(replayPos, history[i].dir, history[i].mult);
            history[i].endPos = replayPos;
        }
        ApplyReconciledPosition(replayPos, error); // 재조정 결과를 적용합니다.
        Debug.LogWarning("[재조정] 같은 번호(" + lastProcessedSeq + ") 위치 오차 " + error.ToString("F3") + "m -> 서버 기준으로 다시 맞춥니다.");
    }

    private void ApplyReconciledPosition(Vector3 newPos, float error)
    {
        Vector3 oldPos = predictedPos;
        predictedPos = new Vector3(newPos.x, oldPos.y, newPos.z); // 논리 위치를 새 위치로 바꿉니다.
        Vector3 delta = predictedPos - oldPos;                    // 위치가 얼마나 바뀌었는지입니다.
        if (error > hardSnapDistance) // 오차가 아주 크다면 즉시 이동합니다.
        {
            visualOffset = Vector3.zero;
            prevPredictedPos = predictedPos;
        }
        else // 그 밖에는 화면이 서서히 새 위치로 이동합니다.
        {
            prevPredictedPos += delta;
            visualOffset -= delta;
        }
    }

    private float FlatDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.x - b.x, a.z - b.z).magnitude; // 높이는 무시하고 평면 거리를 구합니다.
    }

    private void HandleEnter(PlayerEnter enter)
    {
        if (enter.PlayerId == MyPlayerId) return; // 나 자신의 입장 알림이라면 무시합니다.
        GameObject existing;
        if (otherPlayers.TryGetValue(enter.PlayerId, out existing) && existing != null) return; // 이미 있으면 중복 생성하지 않습니다.
        Vector3 pos = enter.Position == null ? Vector3.zero : new Vector3(enter.Position.X, enter.Position.Y, enter.Position.Z);
        SpawnOtherPlayer(enter.PlayerId, pos);
    }

    // ===== [18단계] 상대 캐릭터 생성 (remotePlayerPrefab 또는 공용 프리팹) =====
    private GameObject SpawnOtherPlayer(long playerId, Vector3 pos)
    {
        GameObject obj = CreatePlayerVisual(false); // 적 프리팹(또는 공용/기본 빨간 큐브)입니다.
        obj.transform.position = pos;               // 위치에 놓습니다.
        obj.name = "OtherPlayer_" + playerId;
        otherPlayers[playerId] = obj;
        targetPositions[playerId] = pos;

        WorldHealthBar bar = CreateWorldBar(obj.transform, playerHealthBarOffset, playerBarWidth, enemyBarColor); // [18단계] 플레이어 높이 오프셋의 체력바입니다.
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
            if (obj != null) Destroy(obj);
            otherPlayers.Remove(playerId);
            targetPositions.Remove(playerId);
            otherHp.Remove(playerId); // [18단계] 체력 기록도 지웁니다.
            WorldHealthBar bar;
            if (otherBars.TryGetValue(playerId, out bar)) { DestroyBar(bar); otherBars.Remove(playerId); }
            Debug.Log("[상대 퇴장] 플레이어 " + playerId + " 캐릭터를 삭제했습니다.");
            OnOtherPlayerLeft?.Invoke(playerId);
        }
    }

    private async void SendBytes(byte[] data)
    {
        WebSocket socket = websocket; // 보내는 순간의 통로를 챙겨 둡니다.
        if (socket == null || socket.State != WebSocketState.Open) return; // 보낼 수 없습니다.
        try { await socket.Send(data); } // 포장한 데이터를 서버에 보냅니다.
        catch (Exception e) { Debug.LogWarning("[전송 실패] " + e.Message); }
    }

    private void OnApplicationQuit()
    {
        if (Instance != this) return; // 중복 오브젝트라면 아무것도 하지 않습니다.
        isQuitting = true;            // 종료 중이라고 표시합니다.
        if (websocket != null) { CloseQuietly(websocket); websocket = null; }
    }

    private async void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded; // 씬 로드 신호 신청을 취소합니다.
        isQuitting = true;
        if (websocket != null)
        {
            try { await websocket.Close(); }
            catch (Exception) { }
        }
    }
}