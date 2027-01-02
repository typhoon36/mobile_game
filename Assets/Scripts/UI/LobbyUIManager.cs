// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // Action 이벤트 도구입니다.
using GameProtocol;                 // [30단계] GameMode 열거형 도구입니다.
using TMPro;                        // TextMeshPro (TextMeshProUGUI) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.UI;               // Button 도구입니다.

// LobbyScene 의 Canvas 를 담당하는 스크립트입니다. Canvas 아래 SafeArea 컨테이너(LobbyUI_Root)에 붙입니다.
// [27단계] 브롤스타즈 스타일 4분할 HUD(상단 프로필·재화 바, 좌측 캐릭터/상점 도크, 중앙 3D 드래그 회전, 우하단 모드/매칭 도크)와
// 최근 10경기 전적·트로피 TOP 10 리더보드 팝업을 제어합니다. (Update 루프 Zero-GC)
public class LobbyUIManager : MonoBehaviour
{
    // ===== 28·29단계 팝업 연동용 공개 이벤트 =====
    public event Action OnCharacterMenuRequested; // [캐릭터] 버튼 클릭 시 28단계 커스터마이징 팝업이 구독합니다.
    public event Action OnShopMenuRequested;      // [상점] 버튼 클릭 시 29단계 상점 팝업이 구독합니다.

    // ===== 화면 요소 (Inspector 에서 연결합니다) =====
    [Header("프로필 / 시작")]
    [SerializeField] private TextMeshProUGUI profileText;             // 좌상단 프로필 닉네임 표시 글자입니다.
    [SerializeField] private TextMeshProUGUI statusText;              // 로비 안내 및 오류 글자입니다.
    [SerializeField] private Button startButton;                      // 우하단 대형 골드 [매칭 시작] 버튼입니다.

    [Header("경제 / 커스터마이징 표시 (24·27단계)")]
    [SerializeField] private TextMeshProUGUI coinsText;               // 우상단 보유 기본 재화(Coins) 표시입니다.
    [SerializeField] private TextMeshProUGUI gemsText;                // 우상단 보유 프리미엄 재화(Gems) 표시입니다.
    [SerializeField] private TextMeshProUGUI trophiesText;            // 좌상단 프로필 배지 내 트로피 점수 표시입니다.
    [SerializeField] private TextMeshProUGUI equippedText;            // 장착 캐릭터/스킨 표시 글자입니다. (선택)

    [Header("27단계 브롤스타즈 스타일 도크 / 팝업")]
    [SerializeField] private Button profileBadgeButton;               // 좌상단 프로필 배지 클릭 버튼입니다. (전적/리더보드 팝업 오픈)
    [SerializeField] private Button leaderboardButton;                // 랭킹 바로가기 버튼입니다. (선택, 리더보드 탭으로 오픈)
    [SerializeField] private LobbyProfilePopupUI profilePopup;        // 최근 10경기 전적 & 트로피 TOP 10 2탭 팝업입니다.
    [SerializeField] private LobbyCharacterSelectUI characterSelectUI;// [28단계] 캐릭터 & 스킨 선택 창입니다.
    [SerializeField] private LobbyShopUI shopUI;                      // [29단계] 상점 UI 입니다.
    [SerializeField] private LobbyModeSelectUI modeSelectUI;          // [30단계] 게임 모드 3종 선택 팝업입니다.
    [SerializeField] private Button characterButton;                  // 좌측 사이드 도크 [캐릭터] 버튼입니다. (28단계 연결용)
    [SerializeField] private Button shopButton;                       // 좌측 사이드 도크 [상점] 버튼입니다. (29단계 연결용)
    [SerializeField] private Button modeSelectButton;                 // 우하단 [모드 선택] 배너 카드 버튼입니다.
    [SerializeField] private TextMeshProUGUI modeTitleText;           // 모드 배너 제목입니다. (예: 솔로 배틀로얄)
    [SerializeField] private TextMeshProUGUI modeSubtitleText;        // 모드 배너 부제목입니다. (예: 6인 개인전 · 3분 생존)
    [SerializeField] private GameObject toastRoot;                    // 하단 중앙 안내 토스트 루트입니다. (선택)
    [SerializeField] private TextMeshProUGUI toastText;               // 토스트 안내 문구입니다. (선택)

    [Header("매칭 중 오버레이 (평소에는 꺼 두세요)")]
    [SerializeField] private GameObject matchingOverlay;              // 매칭 중에 화면을 덮는 패널입니다.
    [SerializeField] private TextMeshProUGUI overlayModeText;         // [30단계] 선택한 게임 모드명 표시 글자입니다.
    [SerializeField] private TextMeshProUGUI overlayStatusText;       // "서버에 연결 중..." 같은 진행 안내 글자입니다.
    [SerializeField] private TextMeshProUGUI playerCountText;         // 대기 인원 글자입니다. (N / 6 또는 N / 2)
    [SerializeField] private TextMeshProUGUI elapsedText;             // 매칭 경과 시간 글자입니다. (00:00)
    [SerializeField] private Button cancelButton;                     // [매칭 취소] 버튼입니다.

    [Header("사운드 설정 / 3D 배경 연동 (선택)")]
    [SerializeField] private Button settingsButton;                   // 우상단 [설정] 버튼입니다.
    [SerializeField] private SettingsPopupUI settingsPopup;           // 공용 사운드 설정 팝업입니다.
    [SerializeField] private BackdropCameraController backdropCamera; // 매칭 대기 중 포커스 연출을 연동할 3D 배경 카메라입니다.
    [SerializeField] private LobbyCharacterRotator characterRotator;  // 중앙 3D 단상 캐릭터 드래그 회전 컨트롤러입니다.

    [Header("색상")]
    [SerializeField] private Color normalColor = new Color(0.85f, 0.92f, 1f, 1f); // 일반 안내 색입니다.
    [SerializeField] private Color errorColor = new Color(1f, 0.4f, 0.4f, 1f);    // 오류 안내 색입니다.

    // ===== 내부 상태 변수 (Zero-GC 캐시) =====
    private bool wasMatchmaking = false;
    private float matchmakingStartTime = 0f;
    private NetworkManager subscribedNm;
    private bool profileDisplayed = false;

    private bool hasProfileHeaderCache = false;
    private bool cachedLoggedIn = false;
    private long cachedPlayerId = -1;
    private string cachedNickname;

    private int cachedStatusMode = -1; // 0: no NM, 1: logging in, 2: error, 3: ready
    private string cachedStatusError;

    private int cachedOverlayMode = -1; // 0: starting, 1: full, 2: >=2, 3: waiting
    private int cachedLobbyCount = int.MinValue;
    private int cachedLobbyMaxPlayers = -1;
    private int cachedOverlayGameMode = -1;
    private int cachedElapsedSec = -1;

    private float toastHideTime = -1f;
    private bool lastRotatorBlocked = false;

    // ===== Awake: 버튼과 팝업 초기 상태를 연결합니다 =====
    private void Awake()
    {
        if (startButton != null) startButton.onClick.AddListener(OnStartClicked);
        if (cancelButton != null) cancelButton.onClick.AddListener(OnCancelClicked);
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
        if (profileBadgeButton != null) profileBadgeButton.onClick.AddListener(OnProfileBadgeClicked);
        if (leaderboardButton != null) leaderboardButton.onClick.AddListener(OnLeaderboardClicked);
        if (characterButton != null) characterButton.onClick.AddListener(OnCharacterClicked);
        if (shopButton != null) shopButton.onClick.AddListener(OnShopClicked);
        if (modeSelectButton != null) modeSelectButton.onClick.AddListener(OnModeSelectClicked);

        if (matchingOverlay != null) matchingOverlay.SetActive(false);
        if (toastRoot != null) toastRoot.SetActive(false);

        if (profilePopup != null)
        {
            profilePopup.Close();
        }
        if (characterSelectUI != null)
        {
            characterSelectUI.Close();
        }
        if (shopUI != null)
        {
            shopUI.Close();
        }
        if (modeSelectUI != null)
        {
            modeSelectUI.Close();
        }
        if (settingsPopup != null)
        {
            settingsPopup.SetShowLeaveMatchButton(false);
            settingsPopup.Close();
        }
        if (backdropCamera == null)
        {
            backdropCamera = FindAnyObjectByType<BackdropCameraController>();
        }
        if (characterRotator == null)
        {
            characterRotator = FindAnyObjectByType<LobbyCharacterRotator>();
        }
    }

    private void OnEnable()
    {
        EnsureProfileSubscribed();
        RefreshSelectedModeBanner();
    }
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
            subscribedNm.OnGameModeChanged += HandleGameModeChanged;
            profileDisplayed = false;
            RefreshSelectedModeBanner();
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
            subscribedNm.OnGameModeChanged -= HandleGameModeChanged;
            subscribedNm = null;
        }
    }

    private void HandleGameModeChanged(GameMode mode)
    {
        RefreshSelectedModeBanner();
    }

    // [30단계] 우측 하단 [모드 선택] 배너의 제목과 부제목을 현재 선택된 게임 모드에 맞게 갱신합니다.
    public void RefreshSelectedModeBanner()
    {
        NetworkManager nm = NetworkManager.Instance;
        GameMode activeMode = nm != null ? nm.SelectedGameMode : GameMode.BattleRoyale;
        GameModeDef def = GameModeCatalog.Find(activeMode);
        SetText(modeTitleText, def.BannerTitle);
        SetText(modeSubtitleText, def.ShortSubtitle);
    }

    private void HandleProfileUpdated(PlayerProfileData profile)
    {
        ApplyProfileUI(profile);
        profileDisplayed = true;
    }

    // [24·27단계] 로그인/갱신 이벤트 시에만 재화·트로피·장착 텍스트를 갱신합니다. (매 프레임 문자열 GC 0)
    private void ApplyProfileUI(PlayerProfileData profile)
    {
        if (profile == null) return;
        if (coinsText != null) coinsText.text = profile.Coins.ToString("N0");
        if (gemsText != null) gemsText.text = profile.Gems.ToString("N0");
        if (trophiesText != null) trophiesText.text = profile.Trophies.ToString("N0");
        if (equippedText != null) equippedText.text = profile.EquippedCharacter + " / " + profile.EquippedSkin;
    }

    // ===== Update: 상태가 변할 때만 UI 문자열을 갱신해 매 프레임 Zero-GC 를 유지합니다 =====
    private void Update()
    {
        // 토스트 자동 숨김
        if (toastHideTime > 0f && Time.unscaledTime >= toastHideTime)
        {
            toastHideTime = -1f;
            if (toastRoot != null) toastRoot.SetActive(false);
        }

        // PC 테스트 편의: ESC 키로 열린 팝업 우선 닫기 → 사운드 설정 토글
        if (IsEscapePressedThisFrame())
        {
            if (modeSelectUI != null && modeSelectUI.IsOpen)
            {
                modeSelectUI.Close();
            }
            else if (shopUI != null && shopUI.IsOpen)
            {
                shopUI.Close();
            }
            else if (characterSelectUI != null && characterSelectUI.IsOpen)
            {
                characterSelectUI.Close();
            }
            else if (profilePopup != null && profilePopup.IsOpen)
            {
                profilePopup.Close();
            }
            else if (settingsPopup != null)
            {
                settingsPopup.Toggle();
            }
        }

        NetworkManager nm = NetworkManager.Instance;
        EnsureProfileSubscribed();

        // 팝업이나 매칭 오버레이가 열려 있으면 중앙 3D 캐릭터 드래그 회전을 잠시 차단합니다.
        bool blockRotator = (modeSelectUI != null && modeSelectUI.IsOpen)
            || (profilePopup != null && profilePopup.IsOpen)
            || (settingsPopup != null && settingsPopup.gameObject.activeSelf)
            || (nm != null && nm.IsMatchmaking);
        if (characterRotator != null && blockRotator != lastRotatorBlocked)
        {
            lastRotatorBlocked = blockRotator;
            characterRotator.SetInputBlocked(blockRotator);
        }

        if (nm == null)
        {
            if (cachedStatusMode != 0)
            {
                cachedStatusMode = 0;
                SetText(profileText, "NetworkManager 없음");
                SetText(statusText, "TitleScene 에서 시작하거나 이 씬에 NetworkManager 를 배치하세요.", errorColor);
                if (startButton != null) startButton.interactable = false;
                if (matchingOverlay != null) matchingOverlay.SetActive(false);
            }
            return;
        }

        // 프로필 헤더 닉네임 갱신 (변경 시에만 문자열 생성 → 평소 GC 0)
        string nick = string.IsNullOrEmpty(nm.Nickname) ? "플레이어" : nm.Nickname;
        if (!hasProfileHeaderCache || cachedLoggedIn != nm.IsLoggedIn || cachedPlayerId != nm.MyPlayerId || !string.Equals(cachedNickname, nick, StringComparison.Ordinal))
        {
            hasProfileHeaderCache = true;
            cachedLoggedIn = nm.IsLoggedIn;
            cachedPlayerId = nm.MyPlayerId;
            cachedNickname = nick;
            SetText(profileText, nm.IsLoggedIn ? nick : nick + " (접속 중...)");
        }

        bool mm = nm.IsMatchmaking;

        // 매칭 상태 전환 시 1회 처리
        if (mm != wasMatchmaking)
        {
            wasMatchmaking = mm;
            if (mm)
            {
                matchmakingStartTime = Time.unscaledTime;
                cachedOverlayMode = -1;
                cachedLobbyCount = int.MinValue;
                cachedLobbyMaxPlayers = -1;
                cachedOverlayGameMode = -1;
                cachedElapsedSec = -1;
                if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
                if (profilePopup != null && profilePopup.IsOpen) profilePopup.Close();
                if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
                if (shopUI != null && shopUI.IsOpen) shopUI.Close();
            }
            if (matchingOverlay != null) matchingOverlay.SetActive(mm);
            if (backdropCamera != null) backdropCamera.SetFocusBoost(mm);
        }

        if (startButton != null) startButton.interactable = nm.IsLoggedIn && !mm;

        // 로비 상태 안내 문구 갱신 (상태/오류 문구 변경 시에만)
        if (!nm.IsLoggedIn)
        {
            if (cachedStatusMode != 1)
            {
                cachedStatusMode = 1;
                cachedStatusError = null;
                SetText(statusText, "서버 로그인 중...", normalColor);
            }
        }
        else if (!string.IsNullOrEmpty(nm.LastMatchError) && !mm)
        {
            if (cachedStatusMode != 2 || !string.Equals(cachedStatusError, nm.LastMatchError, StringComparison.Ordinal))
            {
                cachedStatusMode = 2;
                cachedStatusError = nm.LastMatchError;
                SetText(statusText, nm.LastMatchError, errorColor);
            }
        }
        else
        {
            if (cachedStatusMode != 3)
            {
                cachedStatusMode = 3;
                cachedStatusError = null;
                SetText(statusText, "캐릭터를 드래그해 둘러보거나 [매칭 시작]을 눌러 출격하세요!", normalColor);
            }
        }

        // 매칭 오버레이 갱신 (모드·인원·정원·경과 초가 실제로 바뀔 때만 갱신 → 평소 GC 0)
        if (mm)
        {
            GameMode activeMode = nm.SelectedGameMode;
            GameModeDef modeDef = GameModeCatalog.Find(activeMode);
            int maxP = nm.LobbyMaxPlayers;

            if ((int)activeMode != cachedOverlayGameMode)
            {
                cachedOverlayGameMode = (int)activeMode;
                if (overlayModeText != null)
                {
                    overlayModeText.fontStyle = FontStyles.Normal;
                    overlayModeText.text = modeDef.BannerTitle;
                }
            }

            if (nm.IsMatchStarting)
            {
                if (cachedOverlayMode != 0 || maxP != cachedLobbyMaxPlayers)
                {
                    cachedOverlayMode = 0;
                    cachedLobbyCount = -1;
                    cachedLobbyMaxPlayers = maxP;
                    SetText(overlayStatusText, activeMode == GameMode.BotPractice ? "AI 봇 연습방 생성 중..." : "매칭 서버에 연결 중...");
                    if (playerCountText != null) playerCountText.SetText("- / {0}", maxP);
                }
            }
            else
            {
                int n = nm.LobbyPlayerCount;
                if (n != cachedLobbyCount || maxP != cachedLobbyMaxPlayers)
                {
                    cachedLobbyCount = n;
                    cachedLobbyMaxPlayers = maxP;
                    if (playerCountText != null)
                    {
                        if (n > 0) playerCountText.SetText("{0} / {1}", n, maxP);
                        else playerCountText.SetText("- / {0}", maxP);
                    }
                }

                int stateCode = n >= maxP ? 1 : (n >= 2 ? 2 : 3);
                if (stateCode != cachedOverlayMode)
                {
                    cachedOverlayMode = stateCode;
                    if (stateCode == 1) SetText(overlayStatusText, "인원이 모두 모였습니다. 곧 출격합니다!");
                    else if (stateCode == 2) SetText(overlayStatusText, activeMode == GameMode.SpeedDuel ? "상대 매칭 완료! 곧 결투를 시작합니다." : "곧 시작합니다. (추가 인원 대기 중)");
                    else SetText(overlayStatusText, modeDef.WaitingHint);
                }
            }

            int sec = Mathf.FloorToInt(Time.unscaledTime - matchmakingStartTime);
            if (sec < 0) sec = 0;
            if (sec != cachedElapsedSec)
            {
                cachedElapsedSec = sec;
                if (elapsedText != null)
                {
                    elapsedText.SetText("{0:00}:{1:00}", sec / 60, sec % 60);
                }
            }
        }
    }

    // ===== 버튼 클릭 핸들러 =====
    private void OnStartClicked()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm != null) nm.StartBattleRoyaleMatch();
    }

    private void OnCancelClicked()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm != null) nm.CancelMatchmaking();
    }

    private void OnSettingsClicked()
    {
        if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
        if (profilePopup != null && profilePopup.IsOpen) profilePopup.Close();
        if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
        if (shopUI != null && shopUI.IsOpen) shopUI.Close();
        if (settingsPopup != null) settingsPopup.Toggle();
    }

    private void OnProfileBadgeClicked()
    {
        if (profilePopup == null)
        {
            ShowToast("전적·리더보드 팝업이 연결되지 않았습니다.");
            return;
        }
        if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
        if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
        if (shopUI != null && shopUI.IsOpen) shopUI.Close();
        if (settingsPopup != null) settingsPopup.Close();
        profilePopup.Open(false);
    }

    private void OnLeaderboardClicked()
    {
        if (profilePopup == null) return;
        if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
        if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
        if (shopUI != null && shopUI.IsOpen) shopUI.Close();
        if (settingsPopup != null) settingsPopup.Close();
        profilePopup.Open(true);
    }

    private void OnCharacterClicked()
    {
        if (OnCharacterMenuRequested != null)
        {
            OnCharacterMenuRequested.Invoke();
            return;
        }
        if (characterSelectUI != null)
        {
            if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
            if (profilePopup != null && profilePopup.IsOpen) profilePopup.Close();
            if (shopUI != null && shopUI.IsOpen) shopUI.Close();
            if (settingsPopup != null) settingsPopup.Close();
            if (characterSelectUI.IsOpen) characterSelectUI.Close();
            else characterSelectUI.Open();
            return;
        }
        ShowToast("캐릭터 커스터마이징 창이 연결되지 않았습니다.");
    }

    private void OnShopClicked()
    {
        if (OnShopMenuRequested != null)
        {
            OnShopMenuRequested.Invoke();
            return;
        }
        if (shopUI != null)
        {
            if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
            if (profilePopup != null && profilePopup.IsOpen) profilePopup.Close();
            if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
            if (settingsPopup != null) settingsPopup.Close();
            if (shopUI.IsOpen) shopUI.Close();
            else shopUI.Open(false, null);
            return;
        }
        ShowToast("아레나 상점이 연결되지 않았습니다.");
    }

    // [29단계] 캐릭터 선택 창 등 외부에서 특정 잠금 아이템을 선택 상태로 상점을 바로 엽니다.
    public void OpenShopForItem(string itemId)
    {
        if (shopUI == null) return;
        if (modeSelectUI != null && modeSelectUI.IsOpen) modeSelectUI.Close();
        if (profilePopup != null && profilePopup.IsOpen) profilePopup.Close();
        if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
        if (settingsPopup != null) settingsPopup.Close();
        shopUI.Open(HeroCustomizationCatalog.IsSkinId(itemId), itemId);
    }

    private void OnModeSelectClicked()
    {
        if (modeSelectUI != null)
        {
            if (profilePopup != null && profilePopup.IsOpen) profilePopup.Close();
            if (characterSelectUI != null && characterSelectUI.IsOpen) characterSelectUI.Close();
            if (shopUI != null && shopUI.IsOpen) shopUI.Close();
            if (settingsPopup != null) settingsPopup.Close();
            if (modeSelectUI.IsOpen) modeSelectUI.Close();
            else modeSelectUI.Open();
            return;
        }
        NetworkManager nm = NetworkManager.Instance;
        GameModeDef def = GameModeCatalog.Find(nm != null ? nm.SelectedGameMode : GameMode.BattleRoyale);
        ShowToast("현재 모드: " + def.BannerTitle + " (" + def.ShortSubtitle + ")");
    }

    // 하단 중앙 안내 토스트를 일정 시간 표시합니다.
    public void ShowToast(string message, float duration = 2.4f)
    {
        if (toastRoot == null || toastText == null)
        {
            SetText(statusText, message, normalColor);
            return;
        }
        toastText.text = message;
        toastRoot.SetActive(true);
        toastHideTime = Time.unscaledTime + duration;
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

    private static void SetText(TextMeshProUGUI t, string message)
    {
        if (t != null) t.text = message;
    }

    private static void SetText(TextMeshProUGUI t, string message, Color color)
    {
        if (t == null) return;
        t.text = message;
        t.color = color;
    }
}
