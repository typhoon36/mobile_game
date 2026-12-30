// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using TMPro;                        // TextMeshPro (TextMeshProUGUI) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.UI;               // Button 도구입니다.

// LobbyScene 의 Canvas 를 담당하는 스크립트입니다. Canvas 아래 항상 켜져 있는 오브젝트(예: LobbyUI_Root)에 붙이세요.
public class LobbyUIManager : MonoBehaviour
{
    // ===== 화면 요소 (Inspector 에서 연결합니다) =====
    [Header("프로필 / 시작")]
    [SerializeField] private TextMeshProUGUI profileText;             // 닉네임과 플레이어 번호를 보여 주는 글자입니다.
    [SerializeField] private TextMeshProUGUI statusText;              // 로비 안내 및 오류 글자입니다.
    [SerializeField] private Button startButton;               // [매칭 시작] 버튼입니다.

    [Header("경제 / 커스터마이징 표시 (24단계, 선택 연결)")]
    [SerializeField] private TextMeshProUGUI coinsText;               // 보유 기본 재화(Coins) 표시 글자입니다. (비워 두어도 됩니다)
    [SerializeField] private TextMeshProUGUI gemsText;                // 보유 프리미엄 재화(Gems) 표시 글자입니다. (비워 두어도 됩니다)
    [SerializeField] private TextMeshProUGUI trophiesText;            // 보유 트로피 점수(Trophies) 표시 글자입니다. (비워 두어도 됩니다)
    [SerializeField] private TextMeshProUGUI equippedText;            // 장착 캐릭터/스킨 표시 글자입니다. (비워 두어도 됩니다)

    [Header("매칭 중 오버레이 (평소에는 꺼 두세요)")]
    [SerializeField] private GameObject matchingOverlay;       // 매칭 중에 화면을 덮는 패널입니다.
    [SerializeField] private TextMeshProUGUI overlayStatusText;       // "서버에 연결 중..." 같은 진행 안내 글자입니다.
    [SerializeField] private TextMeshProUGUI playerCountText;         // 대기 인원 글자입니다. (N / 6)
    [SerializeField] private TextMeshProUGUI elapsedText;             // 매칭 경과 시간 글자입니다. (00:00)
    [SerializeField] private Button cancelButton;              // [매칭 취소] 버튼입니다.

    [Header("사운드 설정 / 3D 배경 연동 (선택)")]
    [SerializeField] private Button settingsButton;            // 우상단 [설정] 버튼입니다. (없어도 됩니다)
    [SerializeField] private SettingsPopupUI settingsPopup;    // 공용 사운드 설정 팝업입니다. (없어도 됩니다)
    [SerializeField] private BackdropCameraController backdropCamera; // 매칭 대기 중 포커스 연출을 연동할 3D 배경 카메라입니다. (없어도 됩니다)

    [Header("색상")]
    [SerializeField] private Color normalColor = new Color(0.85f, 0.92f, 1f, 1f); // 일반 안내 색입니다.
    [SerializeField] private Color errorColor = new Color(1f, 0.4f, 0.4f, 1f);    // 오류 안내 색입니다.

    // ===== 내부 변수 =====
    private bool wasMatchmaking = false;                       // 직전 프레임에 매칭 중이었는지 기억합니다.
    private float matchmakingStartTime = 0f;                   // 매칭을 시작한 시각입니다. (경과 시간 계산용, 일시정지 영향을 안 받게 unscaled 시간을 씁니다)
    private NetworkManager subscribedNm;                       // OnProfileUpdated 를 구독 중인 NetworkManager 참조입니다.
    private bool profileDisplayed = false;                     // 로비 진입 후 경제 프로필을 1회 이상 화면에 반영했는지 나타냅니다.

    // ===== Awake: 처음 한 번 준비합니다 =====
    private void Awake()
    {
        if (startButton != null) startButton.onClick.AddListener(OnStartClicked);   // 시작 버튼을 연결합니다.
        if (cancelButton != null) cancelButton.onClick.AddListener(OnCancelClicked); // 취소 버튼을 연결합니다.
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked); // 설정 버튼을 연결합니다.
        if (matchingOverlay != null) matchingOverlay.SetActive(false);              // 오버레이는 처음에 숨깁니다.
        if (settingsPopup != null)
        {
            settingsPopup.SetShowLeaveMatchButton(false);                           // 로비에서는 [로비로 나가기] 버튼을 숨깁니다.
            settingsPopup.Close();                                                  // 시작 시 설정 팝업을 닫아 둡니다.
        }
        if (backdropCamera == null)
        {
            backdropCamera = FindAnyObjectByType<BackdropCameraController>();     // 비어 있으면 씬에서 배경 카메라를 자동 탐색합니다.
        }
    }

    private void OnEnable() { EnsureProfileSubscribed(); }
    private void OnDisable() { UnsubscribeProfile(); }
    private void OnDestroy() { UnsubscribeProfile(); }

    private void EnsureProfileSubscribed()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null) return;
        if (subscribedNm != nm)
        {
            UnsubscribeProfile();
            subscribedNm = nm;
            subscribedNm.OnProfileUpdated += HandleProfileUpdated;
            profileDisplayed = false;
        }
        if (!profileDisplayed && nm.IsLoggedIn)
        {
            ApplyProfileUI(nm.PlayerProfile);
            profileDisplayed = true;
        }
    }

    private void UnsubscribeProfile()
    {
        if (subscribedNm != null)
        {
            subscribedNm.OnProfileUpdated -= HandleProfileUpdated;
            subscribedNm = null;
        }
    }

    private void HandleProfileUpdated(PlayerProfileData profile)
    {
        ApplyProfileUI(profile);
        profileDisplayed = true;
    }

    // [24단계] 로그인/갱신 시에만 재화·트로피·장착 텍스트를 갱신합니다. (매 프레임 문자열 GC 0)
    private void ApplyProfileUI(PlayerProfileData profile)
    {
        if (profile == null) return;
        if (coinsText != null) coinsText.text = profile.Coins.ToString("N0");
        if (gemsText != null) gemsText.text = profile.Gems.ToString("N0");
        if (trophiesText != null) trophiesText.text = profile.Trophies.ToString("N0");
        if (equippedText != null) equippedText.text = profile.EquippedCharacter + " / " + profile.EquippedSkin;
    }

    // ===== Update: 매 프레임 화면을 갱신합니다 =====
    private void Update()
    {
        // PC 테스트 편의: ESC 키로 사운드 설정 팝업을 여닫습니다.
        if (settingsPopup != null && IsEscapePressedThisFrame())
        {
            settingsPopup.Toggle();
        }

        NetworkManager nm = NetworkManager.Instance;          // 네트워크 담당자입니다.
        EnsureProfileSubscribed();

        // 네트워크 담당자가 없다면 (로비 씬을 단독으로 열었는데 NetworkManager 가 없는 경우)
        if (nm == null)
        {
            SetText(profileText, "NetworkManager 없음");        // 안내합니다.
            SetText(statusText, "TitleScene 에서 시작하거나 이 씬에 NetworkManager 를 배치하세요.", errorColor);
            if (startButton != null) startButton.interactable = false; // 시작할 수 없습니다.
            if (matchingOverlay != null) matchingOverlay.SetActive(false); // 오버레이를 닫습니다.
            return;
        }

        // 프로필: 닉네임이 있으면 닉네임, 없으면 "플레이어 번호"를 보여 줍니다.
        string nick = string.IsNullOrEmpty(nm.Nickname) ? "플레이어" : nm.Nickname; // 표시할 이름입니다.
        SetText(profileText, nm.IsLoggedIn ? nick + "  (ID " + nm.MyPlayerId + ")" : nick + "  (로그인 중...)");

        bool mm = nm.IsMatchmaking;                            // 지금 매칭 중인지 나타냅니다.

        // 매칭 상태가 바뀌었을 때 한 번만 처리합니다.
        if (mm != wasMatchmaking)
        {
            wasMatchmaking = mm;                               // 현재 상태를 기억합니다.
            if (mm) matchmakingStartTime = Time.unscaledTime;  // 매칭이 시작되었다면 시작 시각을 기록합니다.
            if (matchingOverlay != null) matchingOverlay.SetActive(mm); // 매칭 중일 때만 오버레이를 보여 줍니다.
            if (backdropCamera != null) backdropCamera.SetFocusBoost(mm); // 매칭 중에는 3D 배경 카메라 포커스 연출을 켭니다.
        }

        // 시작 버튼: 로그인되었고 매칭 중이 아닐 때만 누를 수 있습니다.
        if (startButton != null) startButton.interactable = nm.IsLoggedIn && !mm;

        // 로비 안내 글자
        if (!nm.IsLoggedIn)                                    // 아직 로그인 전이라면
        {
            SetText(statusText, "서버 로그인 중...", normalColor); // 안내합니다.
        }
        else if (!string.IsNullOrEmpty(nm.LastMatchError) && !mm) // 직전 매칭이 실패했다면
        {
            SetText(statusText, nm.LastMatchError, errorColor);  // 이유를 보여 줍니다.
        }
        else                                                   // 평소 상태라면
        {
            SetText(statusText, "[매칭 시작]을 눌러 배틀로얄에 입장하세요.", normalColor); // 기본 안내입니다.
        }

        // 매칭 오버레이 내용
        if (mm)
        {
            if (nm.IsMatchStarting)                            // 서버에 연결하는 중이라면
            {
                SetText(overlayStatusText, "서버에 연결 중...");   // 안내합니다.
                SetText(playerCountText, "- / " + NetworkManager.MaxRoomPlayers); // 아직 인원을 모릅니다.
            }
            else                                               // 방에 들어가 대기 중이라면
            {
                int n = nm.LobbyPlayerCount;                   // 현재 방 인원입니다.
                SetText(playerCountText, (n > 0 ? n.ToString() : "-") + " / " + NetworkManager.MaxRoomPlayers); // N / 6 형식입니다.
                if (n >= NetworkManager.MaxRoomPlayers)        // 방이 가득 찼다면
                {
                    SetText(overlayStatusText, "인원이 모두 모였습니다. 곧 시작합니다!"); // 곧 시작 안내입니다.
                }
                else if (n >= 2)                               // 2명 이상 모였다면
                {
                    SetText(overlayStatusText, "곧 시작합니다. (2명 이상 모이면 약 10초 뒤 시작)"); // 서버 규칙에 맞춘 안내입니다.
                }
                else                                           // 혼자 있다면
                {
                    SetText(overlayStatusText, "다른 플레이어를 기다리는 중... (2명 이상 필요)"); // 대기 안내입니다.
                }
            }
            int sec = Mathf.FloorToInt(Time.unscaledTime - matchmakingStartTime); // 매칭 경과 시간(정수 초)입니다.
            SetText(elapsedText, (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00")); // mm:ss 형식입니다.
        }
    }

    // ===== [매칭 시작] 버튼 =====
    private void OnStartClicked()
    {
        NetworkManager nm = NetworkManager.Instance;           // 네트워크 담당자입니다.
        if (nm != null) nm.StartBattleRoyaleMatch();           // 매칭을 시작합니다. (연결되고 매치가 시작되면 Game_BattleRoyale 로 자동 전환)
    }

    // ===== [매칭 취소] 버튼 =====
    private void OnCancelClicked()
    {
        NetworkManager nm = NetworkManager.Instance;           // 네트워크 담당자입니다.
        if (nm != null) nm.CancelMatchmaking();                // 매칭을 취소하고 서버 연결을 닫습니다.
    }

    // ===== [설정] 버튼 =====
    private void OnSettingsClicked()
    {
        if (settingsPopup != null) settingsPopup.Toggle();     // 사운드 설정 팝업을 열거나 닫습니다.
    }

    // Unity Input System 과 레거시 입력 설정 모두에서 안전하게 ESC 키를 감지합니다.
    private static bool IsEscapePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }

    // ===== 글자를 넣는 도우미들 =====
    // 글자만 바꿉니다.
    private static void SetText(TextMeshProUGUI t, string message)
    {
        if (t != null) t.text = message;                       // 글자 칸이 있을 때만 바꿉니다.
    }

    // 글자와 색을 함께 바꿉니다.
    private static void SetText(TextMeshProUGUI t, string message, Color color)
    {
        if (t == null) return;                                 // 글자 칸이 없으면 끝냅니다.
        t.text = message;                                      // 내용을 넣습니다.
        t.color = color;                                       // 색을 넣습니다.
    }
}