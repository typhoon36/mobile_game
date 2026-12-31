// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using TMPro;                        // TextMeshPro (TextMeshProUGUI, TMP_InputField) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.UI;               // Button 도구입니다.

// TitleScene 의 Canvas 를 담당하는 스크립트입니다. Canvas 아래 항상 켜져 있는 오브젝트(예: TitleUI_Root)에 붙이세요.
public class TitleUIManager : MonoBehaviour
{
    // ===== 화면 요소 (Inspector 에서 연결합니다) =====
    [Header("화면 요소 (모두 TextMeshPro 기반)")]
    [SerializeField] private TextMeshProUGUI titleText;               // 게임 타이틀 글자입니다.
    [SerializeField] private TextMeshProUGUI subtitleText;            // [26단계] 타이틀 하단 서브 문구입니다. (비워 두어도 됩니다)
    [SerializeField] private RectTransform titleLogoRoot;             // [26단계] 미세 호흡 연출을 적용할 로고 루트입니다. (비워 두면 titleText 사용)
    [SerializeField] private TMP_InputField nicknameInput;            // 닉네임 입력칸입니다.
    [SerializeField] private Button connectButton;                    // [접속하기] 버튼입니다.
    [SerializeField] private TextMeshProUGUI connectButtonLabel;      // 버튼 안의 글자입니다. (비워 두어도 됩니다)
    [SerializeField] private TextMeshProUGUI statusText;              // 접속 상태와 오류 안내 글자입니다.

    [Header("사운드 설정 (선택)")]
    [SerializeField] private Button settingsButton;                   // 우상단 [설정] 버튼입니다. (없어도 됩니다)
    [SerializeField] private SettingsPopupUI settingsPopup;           // 공용 사운드 설정 팝업입니다. (없어도 됩니다)

    // ===== 설정 =====
    [Header("설정")]
    [SerializeField] private string gameTitle = "ARENA STARS";        // [26단계] 타이틀에 보여 줄 브랜드 이름입니다.
    [SerializeField] private string gameSubtitle = "GALACTIC 6P ACTION BATTLE ROYALE"; // 서브타이틀 문구입니다.
    [SerializeField] private float logoPulseAmplitude = 0.022f;       // 타이틀 로고 미세 호흡 확대 폭입니다.
    [SerializeField] private float logoPulseSpeed = 1.65f;            // 타이틀 로고 미세 호흡 속도입니다.
    [SerializeField] private int minNicknameLength = 2;               // 닉네임 최소 글자 수입니다.
    [SerializeField] private int maxNicknameLength = 12;              // 닉네임 최대 글자 수입니다. (NetworkManager 와 같게 12)
    [SerializeField] private Color normalColor = new Color(0.85f, 0.92f, 1f, 1f); // 일반 안내 글자 색입니다.
    [SerializeField] private Color errorColor = new Color(1f, 0.4f, 0.4f, 1f);    // 오류 안내 글자 색입니다.
    [SerializeField] private Color okColor = new Color(0.5f, 1f, 0.6f, 1f);       // 성공 안내 글자 색입니다.

    // ===== 내부 변수 =====
    private string inputError = "";                            // 닉네임 검사에서 나온 오류 문구입니다. (비어 있으면 오류 없음)
    private Vector3 logoBaseScale = Vector3.one;               // 타이틀 로고의 기준 스케일입니다.
    private bool playedLoginSuccessSfx = false;                // 로그인 성공 효과음을 이미 재생했는지 기억합니다.
    private bool playedLoginFailSfx = false;                   // 로그인 최종 실패 효과음을 이미 재생했는지 기억합니다.

    // ===== Awake: 처음 한 번 준비합니다 =====
    private void Awake()
    {
        if (titleText != null) titleText.text = gameTitle;     // 타이틀 글자를 정합니다.
        if (subtitleText != null) subtitleText.text = gameSubtitle; // 서브타이틀 글자를 정합니다.
        if (titleLogoRoot == null && titleText != null) titleLogoRoot = titleText.rectTransform;
        if (titleLogoRoot != null) logoBaseScale = titleLogoRoot.localScale;
        if (nicknameInput != null)                             // 입력칸이 있다면
        {
            nicknameInput.characterLimit = maxNicknameLength;  // 최대 글자 수를 제한합니다.
            nicknameInput.onValueChanged.AddListener(OnNicknameChanged); // 글자를 고치면 오류 문구를 지웁니다.
            nicknameInput.onSubmit.AddListener(OnNicknameSubmit);        // 입력칸에서 Enter 를 누르면 접속합니다.
        }
        if (connectButton != null)                             // 버튼이 있다면
        {
            connectButton.onClick.AddListener(OnConnectClicked); // 클릭하면 접속을 시작합니다.
        }
        if (settingsButton != null)                            // 설정 버튼이 있다면
        {
            settingsButton.onClick.AddListener(OnSettingsClicked); // 클릭하면 사운드 설정 팝업을 엽니다.
        }
        if (settingsPopup != null)
        {
            settingsPopup.SetShowLeaveMatchButton(false);      // 타이틀에서는 [로비로 나가기] 버튼을 숨깁니다.
            settingsPopup.Close();                             // 시작 시 팝업을 닫아 둡니다.
        }
    }

    // ===== Start: 저장된 닉네임을 입력칸에 채웁니다 =====
    private void Start()
    {
        NetworkManager nm = NetworkManager.Instance;           // 네트워크 담당자입니다.
        if (nm != null && nicknameInput != null && !string.IsNullOrEmpty(nm.Nickname)) // 저장된 닉네임이 있다면
        {
            nicknameInput.text = nm.Nickname;                  // 입력칸에 미리 넣어 둡니다.
        }
    }

    // ===== Update: 매 프레임 로고 연출·상태 문구·사운드 피드백을 갱신합니다 =====
    private void Update()
    {
        // 타이틀 로고 미세 호흡 연출 (GC 0)
        if (titleLogoRoot != null && logoPulseAmplitude > 0f)
        {
            float scale = 1f + Mathf.Sin(Time.unscaledTime * logoPulseSpeed) * logoPulseAmplitude;
            titleLogoRoot.localScale = logoBaseScale * scale;
        }

        // PC 테스트 편의: ESC 키로 사운드 설정 팝업을 여닫습니다.
        if (settingsPopup != null && IsEscapePressedThisFrame())
        {
            settingsPopup.Toggle();
        }

        NetworkManager nm = NetworkManager.Instance;           // 네트워크 담당자입니다.

        // 네트워크 담당자가 없다면 (TitleScene 에 NetworkManager 를 두지 않은 경우)
        if (nm == null)
        {
            SetStatus("NetworkManager 가 없습니다. TitleScene 에 배치해 주세요.", errorColor); // 안내합니다.
            SetInteractable(false, false);                     // 버튼과 입력칸을 모두 막습니다.
            return;
        }

        // 로그인 시도 중이라면
        if (nm.IsTitleLogging)
        {
            playedLoginFailSfx = false;
            SetStatus("서버에 접속 중... (" + nm.LoginAttempt + " / " + nm.MaxLoginAttempts + ")", normalColor); // 몇 번째 시도인지 보여 줍니다.
            SetInteractable(false, false);                     // 중복 클릭을 막습니다.
            SetButtonLabel("접속 중...");                       // 버튼 글자를 바꿉니다.
            return;
        }

        // 로그인에 성공했다면 (곧 로비 씬으로 넘어갑니다)
        if (nm.IsLoggedIn)
        {
            if (!playedLoginSuccessSfx)
            {
                playedLoginSuccessSfx = true;
                AudioManager.Sfx(SfxType.LoginSuccess);        // [26단계] 로그인 성공 확인음을 1회 재생합니다.
            }
            SetStatus("접속 성공! 로비로 이동합니다.", okColor);  // 성공 안내입니다.
            SetInteractable(false, false);                     // 더 누를 필요가 없습니다.
            SetButtonLabel("이동 중...");                       // 버튼 글자를 바꿉니다.
            return;
        }

        // 여기부터는 "아직 접속 전" 또는 "접속 실패" 상태입니다.
        SetInteractable(true, true);                           // 버튼과 입력칸을 켭니다.
        SetButtonLabel(nm.LoginFailedFinal ? "다시 접속" : "게임 시작"); // 실패했다면 재시도 글자로 바꿉니다.

        if (!string.IsNullOrEmpty(inputError))                 // 닉네임 오류가 있다면
        {
            SetStatus(inputError, errorColor);                 // 그것을 먼저 보여 줍니다.
        }
        else if (nm.LoginFailedFinal)                          // 로그인을 모두 실패했다면
        {
            if (!playedLoginFailSfx)
            {
                playedLoginFailSfx = true;
                AudioManager.Sfx(SfxType.UiError);             // [26단계] 접속 최종 실패 경고음을 1회 재생합니다.
            }
            SetStatus("서버에 접속하지 못했습니다. 서버 상태와 주소를 확인한 뒤 다시 시도하세요.", errorColor); // 실패 안내입니다.
        }
        else                                                   // 평소 상태라면
        {
            SetStatus("닉네임을 입력하고 [게임 시작]을 눌러 주세요.", normalColor); // 기본 안내입니다.
        }
    }

    // ===== 입력칸 글자가 바뀌면 오류 문구를 지웁니다 =====
    private void OnNicknameChanged(string value)
    {
        inputError = "";                                       // 오류 문구를 비웁니다.
    }

    // ===== 입력칸에서 Enter 를 눌렀을 때 =====
    private void OnNicknameSubmit(string value)
    {
        SubmitLogin(true);                                     // Enter 키 제출 시에도 클릭 효과음이 나도록 처리합니다.
    }

    // ===== [게임 시작] 버튼을 눌렀을 때 =====
    private void OnConnectClicked()
    {
        SubmitLogin(false);
    }

    private void SubmitLogin(bool triggeredByKeyboard)
    {
        NetworkManager nm = NetworkManager.Instance;           // 네트워크 담당자입니다.
        if (nm == null || nm.IsTitleLogging) return;           // 없거나 이미 접속 중이면 무시합니다.

        string nick = nicknameInput != null ? nicknameInput.text.Trim() : ""; // 입력한 닉네임의 앞뒤 공백을 지웁니다.
        if (nick.Length < minNicknameLength)                   // 너무 짧다면
        {
            inputError = "닉네임은 " + minNicknameLength + "자 이상 입력해 주세요."; // 오류를 남깁니다.
            AudioManager.Sfx(SfxType.UiError);                 // [26단계] 입력 오류 효과음을 재생합니다.
            return;
        }
        if (nick.Length > maxNicknameLength)                   // 너무 길다면 (보통 characterLimit 때문에 없습니다)
        {
            inputError = "닉네임은 " + maxNicknameLength + "자 이하로 입력해 주세요."; // 오류를 남깁니다.
            AudioManager.Sfx(SfxType.UiError);                 // [26단계] 입력 오류 효과음을 재생합니다.
            return;
        }

        if (triggeredByKeyboard)
        {
            AudioManager.Sfx(SfxType.ButtonClick);             // Enter 키 입력 시 버튼 클릭음을 직접 재생합니다.
        }
        inputError = "";                                       // 통과했으니 오류를 지웁니다.
        playedLoginSuccessSfx = false;
        playedLoginFailSfx = false;
        nm.BeginTitleLogin(nick);                              // 닉네임을 저장하고 로그인을 시작합니다. (성공하면 LobbyScene 으로 자동 전환)
    }

    // ===== [설정] 버튼을 눌렀을 때 =====
    private void OnSettingsClicked()
    {
        if (settingsPopup != null) settingsPopup.Toggle();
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

    // ===== 공통 도우미들 =====
    // 안내 글자와 색을 정합니다.
    private void SetStatus(string message, Color color)
    {
        if (statusText == null) return;                        // 글자 칸이 없으면 끝냅니다.
        statusText.text = message;                             // 내용을 넣습니다.
        statusText.color = color;                              // 색을 넣습니다.
    }

    // 버튼과 입력칸을 켜거나 끕니다.
    private void SetInteractable(bool buttonOn, bool inputOn)
    {
        if (connectButton != null) connectButton.interactable = buttonOn; // 버튼 상태입니다.
        if (nicknameInput != null) nicknameInput.interactable = inputOn;  // 입력칸 상태입니다.
    }

    // 버튼 안 글자를 바꿉니다.
    private void SetButtonLabel(string label)
    {
        if (connectButtonLabel != null) connectButtonLabel.text = label; // 글자 칸이 있을 때만 바꿉니다.
    }
}