// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // 기본 도구입니다.
using System.Collections.Generic;   // List(목록) 도구입니다.
using GameProtocol;                 // MatchEnd, RankEntry 같은 패킷 양식입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.UI;               // uGUI(Image, Slider, Button) 도구입니다.
using TMPro;                        // TextMeshProUGUI, TMP_Text 도구입니다.

// 인게임 화면(Canvas)의 HUD, 레벨업 카드 팝업, 매치 결과 팝업, 관전 UI 를 담당하는 스크립트입니다.
// Game_BattleRoyale 씬의 Canvas 아래 "항상 켜져 있는" 오브젝트(예: HUD_Root)에 붙이세요.
public class BattleHUDManager : MonoBehaviour
{
    // ===== 레벨업 카드 한 장(버튼)의 화면 요소 묶음입니다 =====
    [Serializable]
    public class CardChoiceUI
    {
        public Button button;                 // 카드 전체를 누르는 버튼입니다.
        public Image frame;                   // 카드 배경 프레임 이미지입니다. (없어도 됩니다)
        public Image icon;                    // 카드 아이콘 이미지입니다.
        public TextMeshProUGUI nameText;      // 카드 이름 글자입니다.
        public TextMeshProUGUI descText;      // 효과 설명 글자입니다.
        public TextMeshProUGUI levelText;     // 레벨 변화 글자입니다. (Lv.0 → Lv.1)
        public TextMeshProUGUI keyText;       // 단축키 안내 글자입니다. (1, 2, 3) (없어도 됩니다)
    }

    // ===== 에셋 슬롯 =====
    [Header("카드 아이콘 (크기 10: C01~C10 순서, 비워 두어도 됩니다)")]
    [SerializeField] private Sprite[] cardIcons = new Sprite[10]; // C01~C10 아이콘입니다. 비어 있으면 단색 사각형으로 대신합니다.
    [SerializeField] private Sprite slotFrameSprite;              // 보유 카드 슬롯 프레임 스프라이트입니다. (없어도 됩니다)
    [SerializeField] private TMP_FontAsset uiFont;                // 코드로 만드는 글자에 쓸 TMP 폰트입니다.

    // ===== 상시 HUD 요소 =====
    [Header("체력")]
    [SerializeField] private Slider hpSlider;     // 체력 게이지 슬라이더입니다. (Slider 방식)
    [SerializeField] private Image hpFillImage;   // 체력 게이지 Image 입니다. (fillAmount 방식, 둘 중 하나만 써도 됩니다)
    [SerializeField] private TextMeshProUGUI hpText; // 체력 수치 글자입니다. (100 / 100)

    [Header("경험치와 레벨")]
    [SerializeField] private Slider expSlider;    // 경험치 게이지 슬라이더입니다.
    [SerializeField] private Image expFillImage;  // 경험치 게이지 Image 입니다. (fillAmount 방식)
    [SerializeField] private TextMeshProUGUI levelText; // 레벨 글자입니다. (LV.1)

    [Header("상단 중앙")]
    [SerializeField] private TextMeshProUGUI phaseText; // 현재 페이즈 글자입니다.
    [SerializeField] private TextMeshProUGUI timeText;  // 남은 매치 시간 글자입니다. (03:30)
    [SerializeField] private float matchDurationSeconds = 210f; // 매치 전체 길이(초)입니다. 서버 matchDurationTicks 4200 × 0.05 = 210초와 같아야 합니다.

    [Header("보유 카드 슬롯")]
    [SerializeField] private RectTransform cardSlotContainer; // 슬롯들이 들어갈 부모입니다. (HorizontalLayoutGroup 을 붙여 두세요)
    [SerializeField] private float cardSlotSize = 72f;        // 슬롯 한 칸의 크기(픽셀)입니다.

    [Header("사망 안내와 관전")]
    [SerializeField] private GameObject deathBanner;          // 사망 안내 배너 오브젝트입니다. (관전 버튼들을 자식으로 두세요)
    [SerializeField] private TextMeshProUGUI deathBannerText;  // 사망 안내 글자입니다. (비워 두어도 됩니다)
    [SerializeField] private TMP_Text spectateTargetText;     // "관전 중: 플레이어 3" 글자입니다. (없어도 됩니다)
    [SerializeField] private Button spectatePrevButton;       // [이전 플레이어] 버튼입니다. (없어도 됩니다)
    [SerializeField] private Button spectateNextButton;       // [다음 플레이어] 버튼입니다. (없어도 됩니다)

    [Header("가상 조이스틱]")]
    [SerializeField] private GameObject joystickRoot;         // 두 조이스틱을 묶은 부모입니다. 매치가 끝나면 꺼서 결과 팝업을 가리지 않게 합니다. (없어도 됩니다)

    // ===== 레벨업 팝업 요소 =====
    [Header("레벨업 팝업 (LevelUpPanel)")]
    [SerializeField] private GameObject levelUpPanel;         // 팝업 전체 오브젝트입니다. (평소에는 꺼 둡니다)
    [SerializeField] private Slider levelUpTimerSlider;       // 남은 선택 시간 게이지입니다.
    [SerializeField] private Image levelUpTimerFill;          // 남은 시간 Image 게이지입니다. (fillAmount 방식, 없어도 됩니다)
    [SerializeField] private CardChoiceUI[] choiceCards = new CardChoiceUI[3]; // 카드 3장의 화면 요소입니다.

    // ===== 매치 종료 팝업 요소 =====
    [Header("매치 종료 팝업 (MatchEndPanel)")]
    [SerializeField] private GameObject matchEndPanel;        // 결과 팝업 전체 오브젝트입니다. (평소에는 꺼 둡니다)
    [SerializeField] private TextMeshProUGUI matchEndTitleText; // VICTORY! / 매치 종료 글자입니다.
    [SerializeField] private TextMeshProUGUI matchRewardSummaryText; // [25단계] 획득 코인·트로피 요약 글자입니다. (비워 두면 순위표 하단에 자동 생성)
    [SerializeField] private RectTransform rankListContainer; // 순위표 줄들이 들어갈 부모입니다. (VerticalLayoutGroup 을 붙여 두세요)
    [SerializeField] private Button returnToLobbyButton;      // [로비로 돌아가기] 버튼입니다.

    // ===== 인게임 사운드 설정 오버레이 (논스톱) =====
    [Header("사운드 설정 팝업 (논스톱 오버레이)")]
    [SerializeField] private Button settingsButton;           // 우상단 [설정] 버튼입니다. (없어도 됩니다)
    [SerializeField] private SettingsPopupUI settingsPopup;   // 공용 사운드 설정 팝업입니다. (없어도 됩니다)

    // ===== [22단계] 자기장 피격·저체력 경고 비네트 오버레이 =====
    [Header("피격 및 위험 경고 비네트 (비워 두면 자동 생성)")]
    [SerializeField] private WarningVignetteController warningVignette; // 화면 테두리 경고 비네트 컨트롤러입니다.

    // ===== 카드 정보표 (GDD v1.0 기준. 인덱스 0 = C01 ... 9 = C10) =====
    private static readonly string[] CardNames =
    {
        "멀티 샷", "급속 장전", "질풍 걸음", "거대화 탄환", "정전기 방출",
        "전투 광분", "관통 사격", "생명력 흡수", "수호 구체", "유성 낙하"
    };

    // 카드별, 레벨별(Lv.1~3) 효과 설명입니다.
    private static readonly string[][] CardDescs =
    {
        new[] { "투사체 +1개 (30도 부채꼴)", "투사체 +2개 (30도 부채꼴)", "투사체 +3개 (30도 부채꼴)" },                        // C01
        new[] { "공격 쿨타임 15% 감소", "공격 쿨타임 25% 감소", "공격 쿨타임 35% 감소" },                                      // C02
        new[] { "이동 속도 +12%", "이동 속도 +20%", "이동 속도 +28%" },                                                        // C03
        new[] { "투사체 크기 +25%, 피해 +15%", "투사체 크기 +40%, 피해 +25%", "투사체 크기 +60%, 피해 +35%" },                 // C04
        new[] { "3초마다 반경 3.5m 적에게 피해 15", "3초마다 반경 4.2m 적에게 피해 22", "3초마다 반경 5.0m 적에게 피해 30" },   // C05
        new[] { "처치 시 4초간 이속 +20%, 공속 +25%", "처치 시 4초간 이속 +30%, 공속 +35%", "처치 시 4초간 이속 +40%, 공속 +50%" }, // C06
        new[] { "투사체가 적 2명까지 관통", "투사체가 적 3명까지 관통", "투사체가 적을 무제한 관통" },                           // C07
        new[] { "처치 시 최대 체력 15% 회복", "처치 시 최대 체력 22% 회복", "처치 시 최대 체력 30% 회복" },                    // C08
        new[] { "수호 구체 2개 (접촉 피해 10)", "수호 구체 3개 (접촉 피해 15)", "수호 구체 4개 (접촉 피해 20)" },              // C09
        new[] { "5초마다 적 위치에 유성 (피해 40)", "5초마다 적 위치에 유성 (피해 55)", "5초마다 적 위치에 유성 (피해 70)" }    // C10
    };

    // ===== 내부 변수 =====
    private NetworkManager nm;                                   // 네트워크 담당자 참조입니다.
    private bool subscribed = false;                             // 이벤트를 이미 구독했는지 나타냅니다.
    private bool initialStateSynced = false;                     // 구독 직후 현재 상태를 한 번 반영했는지 나타냅니다.
    private TMP_FontAsset runtimeFont;                            // 코드로 만드는 글자에 쓸 폰트입니다.
    private readonly List<GameObject> cardSlotRoots = new List<GameObject>(); // 보유 카드 슬롯 10개의 루트 오브젝트입니다.
    private readonly List<TextMeshProUGUI> cardSlotLevelTexts = new List<TextMeshProUGUI>(); // 보유 카드 슬롯 10개의 레벨 글자입니다.
    private readonly int[] shownSlotLevels = new int[10];        // 슬롯에 마지막으로 표시한 레벨입니다. (바뀔 때만 갱신)
    private int shownChoiceCount = 0;                            // 지금 팝업에 보이는 카드 수입니다.
    private readonly List<GameObject> rankRows = new List<GameObject>(); // 코드로 만든 순위표 줄들입니다.
    private TextMeshProUGUI fallbackRewardSummaryText;           // [25단계] matchRewardSummaryText 미연결 시 자동 생성되는 보상 요약 글자입니다.
    private long shownSpectateId = -1;                           // [17단계] 관전 글자에 마지막으로 표시한 대상 번호입니다. (바뀔 때만 글자를 만듭니다)

    // ===== Awake: 처음 한 번 준비 작업을 합니다 =====
    private void Awake()
    {
        runtimeFont = ResolveFont();                  // 글자에 쓸 폰트를 정합니다.
        SetupSlider(hpSlider);                        // 체력 슬라이더를 0~1 범위로 맞춥니다.
        SetupSlider(expSlider);                       // 경험치 슬라이더를 0~1 범위로 맞춥니다.
        SetupSlider(levelUpTimerSlider);              // 남은 시간 슬라이더를 0~1 범위로 맞춥니다.
        BuildCardSlots();                             // 보유 카드 슬롯 10개를 만듭니다.
        for (int i = 0; i < choiceCards.Length; i++)  // 레벨업 카드 3장의 버튼에
        {
            int captured = i;                         // 반복 변수를 복사해 둡니다. (버튼마다 번호가 달라야 합니다)
            if (choiceCards[i] != null && choiceCards[i].button != null)
            {
                choiceCards[i].button.onClick.AddListener(() => OnPickCard(captured)); // 클릭하면 그 번호를 고르게 합니다.
            }
        }
        if (returnToLobbyButton != null)              // 로비 복귀 버튼이 있다면
        {
            returnToLobbyButton.onClick.AddListener(OnReturnToLobbyClicked); // 클릭하면 로비로 돌아가게 합니다.
        }
        if (spectatePrevButton != null) spectatePrevButton.onClick.AddListener(OnSpectatePrevClicked); // [17단계] 이전 관전 버튼을 연결합니다.
        if (spectateNextButton != null) spectateNextButton.onClick.AddListener(OnSpectateNextClicked); // [17단계] 다음 관전 버튼을 연결합니다.
        if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);             // 인게임 설정 버튼을 연결합니다.
        if (settingsPopup != null)
        {
            settingsPopup.SetShowLeaveMatchButton(true);      // 인게임에서는 [로비로 나가기] 버튼을 함께 보여 줍니다.
            settingsPopup.Close();                            // 시작 시 팝업을 닫아 둡니다.
        }
        if (levelUpPanel != null) levelUpPanel.SetActive(false);   // 레벨업 팝업은 처음에 숨깁니다.
        if (matchEndPanel != null) matchEndPanel.SetActive(false); // 결과 팝업도 처음에 숨깁니다.
        if (deathBanner != null) deathBanner.SetActive(false);     // 사망 배너도 처음에 숨깁니다.

        // [22단계] 경고 비네트 컨트롤러가 Inspector 에 미연결이면 자동 탐색 또는 부착하여 즉시 동작하게 합니다.
        if (warningVignette == null) warningVignette = GetComponentInChildren<WarningVignetteController>(true);
        if (warningVignette == null) warningVignette = gameObject.AddComponent<WarningVignetteController>();
        warningVignette.EnsureInitialized();
    }

    // ===== OnEnable / OnDisable / OnDestroy: 이벤트 구독과 해제 =====
    private void OnEnable() { EnsureSubscribed(); }    // 켜질 때 구독을 시도합니다.
    private void OnDisable() { Unsubscribe(); }        // 꺼질 때 구독을 해제합니다.
    private void OnDestroy() { Unsubscribe(); }        // 사라질 때도 구독을 해제합니다.

    // 네트워크 담당자가 준비되었다면 이벤트를 구독합니다. (담당자가 나중에 만들어져도 Update 에서 다시 시도합니다)
    private void EnsureSubscribed()
    {
        if (subscribed) return;                         // 이미 구독했다면 끝냅니다.
        nm = NetworkManager.Instance;                   // 네트워크 담당자를 찾습니다.
        if (nm == null) return;                         // 아직 없다면 나중에 다시 시도합니다.
        nm.OnLevelUpChoices += HandleLevelUpChoices;    // 레벨업 카드 선택지 이벤트를 구독합니다.
        nm.OnMatchEnded += HandleMatchEnded;            // 매치 종료 이벤트를 구독합니다.
        nm.OnMatchRewardSettled += HandleMatchRewardSettled; // [25단계] DB 보상 정산 완료 이벤트를 구독합니다.
        nm.OnMyDamaged += HandleMyDamaged;              // [22단계] 피격 이벤트를 구독해 경고 비네트 플래시에 연동합니다.
        subscribed = true;                              // 구독 완료 표시를 켭니다.
    }

    // 이벤트 구독을 해제합니다.
    private void Unsubscribe()
    {
        if (!subscribed || nm == null) { subscribed = false; return; } // 구독한 적이 없다면 끝냅니다.
        nm.OnLevelUpChoices -= HandleLevelUpChoices;    // 카드 선택지 구독을 해제합니다.
        nm.OnMatchEnded -= HandleMatchEnded;            // 매치 종료 구독을 해제합니다.
        nm.OnMatchRewardSettled -= HandleMatchRewardSettled; // [25단계] 보상 정산 이벤트 구독을 해제합니다.
        nm.OnMyDamaged -= HandleMyDamaged;              // [22단계] 피격 이벤트 구독을 해제합니다.
        subscribed = false;                             // 구독 표시를 끕니다.
    }

    // [25단계] DB 보상 정산 완료 시 결과 팝업의 보상 요약과 누적 보유량을 확정 수치로 즉시 갱신합니다.
    private void HandleMatchRewardSettled(MatchRewardResult reward)
    {
        ApplyMatchRewardText(reward, null);
    }

    // [22단계] 내 캐릭터 피격 시(자기장 피해·전투 피해) 경고 비네트에 순간 충격 플래시를 전달합니다.
    private void HandleMyDamaged(float damage, bool isOutsideZone)
    {
        if (warningVignette != null) warningVignette.NotifyDamaged(damage, isOutsideZone);
    }

    // ===== Update: 매 프레임 HUD 를 갱신합니다 =====
    private void Update()
    {
        // PC 테스트 편의: ESC 키로 논스톱 사운드 설정 팝업을 여닫습니다. (매치 종료 결과창이 열려 있으면 제외)
        if (settingsPopup != null && IsEscapePressedThisFrame())
        {
            if (nm == null || !nm.IsMatchEnded)
            {
                settingsPopup.Toggle();
            }
        }

        EnsureSubscribed();                  // 아직 구독 전이라면 다시 시도합니다.
        if (nm == null) return;              // 네트워크 담당자가 없으면 아무것도 못 합니다.

        if (!initialStateSynced)             // 구독 직후 한 번만
        {
            initialStateSynced = true;       // 다시 하지 않게 표시합니다.
            if (nm.IsMatchEnded && nm.LastMatchEnd != null)      // 이미 매치가 끝난 상태로 켜졌다면
            {
                ShowMatchEnd(nm.LastMatchEnd);                   // 결과 팝업을 바로 보여 줍니다.
            }
            else if (!nm.IsMyDead && nm.PendingChoices != null && nm.PendingChoices.Count > 0) // 살아 있고 고를 카드가 있다면
            {
                ShowLevelUp(nm.PendingChoices);                  // 카드 팝업을 바로 보여 줍니다.
            }
        }

        UpdateStatus();                      // 체력, 경험치, 페이즈, 시간, 사망 배너를 갱신합니다.
        UpdateCardSlots();                   // 보유 카드 슬롯을 갱신합니다.
        UpdateLevelUp();                     // 레벨업 팝업의 게이지와 단축키를 처리합니다.
        if (warningVignette != null)         // [22단계] 자기장 밖·저체력(20% 이하) 경고 비네트를 매 프레임 갱신합니다. (GC 0)
        {
            warningVignette.UpdateWarningState(Time.deltaTime, nm.MyHp, nm.MyMaxHp, nm.IsMyDead, nm.IsMatchEnded, nm.IsOutsideSafeZone);
        }
    }

    // ===== 상시 HUD 갱신 =====
    private void UpdateStatus()
    {
        float maxHp = nm.MyMaxHp;                                          // 최대 체력입니다.
        float hpRatio = maxHp > 0f ? Mathf.Clamp01(nm.MyHp / maxHp) : 0f;  // 체력 비율입니다. (최대 체력이 0 이면 0)
        SetGauge(hpSlider, hpFillImage, hpRatio);                          // 체력 게이지를 채웁니다.
        if (hpText != null) hpText.text = Mathf.CeilToInt(nm.MyHp) + " / " + Mathf.CeilToInt(maxHp); // 100 / 100 형식입니다.

        float expRatio = nm.MyNextExp > 0 ? Mathf.Clamp01((float)nm.MyExp / nm.MyNextExp) : 0f; // 경험치 비율입니다.
        SetGauge(expSlider, expFillImage, expRatio);                       // 경험치 게이지를 채웁니다.
        if (levelText != null) levelText.text = "LV." + Mathf.Max(1, nm.MyLevel); // LV.1 형식입니다. (0 이면 1 로 보여 줍니다)

        if (phaseText != null) phaseText.text = PhaseName(nm.CurrentPhase); // 페이즈 이름입니다.
        if (timeText != null)                                              // 시간 글자가 있다면
        {
            float duration = nm.CurrentMatchDurationSeconds > 0f ? nm.CurrentMatchDurationSeconds : matchDurationSeconds;
            float remain = Mathf.Max(0f, duration - nm.CurrentMatchTime);  // 모드별 남은 시간(초)입니다.
            int total = Mathf.CeilToInt(remain);                           // 올림해서 정수 초로 만듭니다.
            timeText.text = (total / 60).ToString("00") + ":" + (total % 60).ToString("00"); // 03:30 / 01:30 형식입니다.
        }

        if (deathBanner != null)                                           // 사망 배너가 있다면
        {
            bool showDeath = nm.IsMyDead && !nm.IsMatchEnded;              // 죽었고 매치가 안 끝났을 때만 보여 줍니다.
            if (deathBanner.activeSelf != showDeath) deathBanner.SetActive(showDeath); // 바뀔 때만 켜고 끕니다.
            if (showDeath)                                                 // 보여 줄 때
            {
                if (deathBannerText != null)                               // 안내 글자가 있다면
                {
                    deathBannerText.text = "사망했습니다 (관전 모드 / 매치 종료 대기)";
                }
                UpdateSpectateUI();                                        // [17단계] 관전 대상 글자와 버튼 상태를 갱신합니다.
            }
        }

        if (joystickRoot != null)                                          // [17단계] 조이스틱 부모가 연결되어 있다면
        {
            bool settingsOpen = settingsPopup != null && settingsPopup.IsOpen; // 사운드 설정 팝업이 열려 있는지 확인합니다.
            bool showStick = !nm.IsMatchEnded && !settingsOpen;            // 매치가 끝났거나 설정 팝업이 열려 있으면 조이스틱 간섭을 막습니다.
            if (joystickRoot.activeSelf != showStick) joystickRoot.SetActive(showStick); // 바뀔 때만 켜고 끕니다.
        }
    }

    // [17단계] 관전 대상 글자와 [이전]/[다음] 버튼 상태를 갱신합니다.
    private void UpdateSpectateUI()
    {
        long targetId = nm.SpectateTargetId;                               // 지금 관전 중인 플레이어 번호입니다.
        if (spectateTargetText != null && targetId != shownSpectateId)     // 글자가 있고 대상이 바뀌었을 때만
        {
            shownSpectateId = targetId;                                    // 표시한 번호를 기억합니다.
            spectateTargetText.text = targetId != 0 ? "관전 중: " + GameModeCatalog.FormatPlayerLabel(targetId) : "관전할 대상이 없습니다"; // 글자를 만듭니다.
        }
        bool canSwitch = nm.SpectateCandidateCount > 1;                    // 관전할 사람이 2명 이상이어야 전환이 의미 있습니다.
        if (spectatePrevButton != null && spectatePrevButton.interactable != canSwitch) spectatePrevButton.interactable = canSwitch; // 이전 버튼 상태입니다.
        if (spectateNextButton != null && spectateNextButton.interactable != canSwitch) spectateNextButton.interactable = canSwitch; // 다음 버튼 상태입니다.
    }

    // [17단계] [이전 플레이어] 버튼을 눌렀을 때 호출됩니다.
    private void OnSpectatePrevClicked()
    {
        if (nm != null) nm.SpectatePrev();                                 // 관전 대상을 이전 사람으로 바꿉니다.
    }

    // [17단계] [다음 플레이어] 버튼을 눌렀을 때 호출됩니다.
    private void OnSpectateNextClicked()
    {
        if (nm != null) nm.SpectateNext();                                 // 관전 대상을 다음 사람으로 바꿉니다.
    }

    // 페이즈 번호를 화면에 보여 줄 이름으로 바꿉니다.
    private static string PhaseName(int phase)
    {
        switch (phase)                                  // 번호에 따라
        {
            case 1: return "PHASE 1 파밍기";            // 1 = 파밍기
            case 2: return "PHASE 2 압박기";            // 2 = 압박기
            case 3: return "PHASE 3 서든데스";          // 3 = 서든데스
            default: return "대기 중";                  // 0 = 대기
        }
    }

    // 게이지(Slider 와 Image 둘 다 지원)에 비율을 넣습니다.
    private static void SetGauge(Slider slider, Image fillImage, float ratio)
    {
        if (slider != null) slider.value = ratio;       // 슬라이더 방식이면 값을 넣습니다.
        if (fillImage != null) fillImage.fillAmount = ratio; // Image fillAmount 방식이면 채움 비율을 넣습니다.
    }

    // 슬라이더를 0~1 범위로 맞추고, 사용자가 건드리지 못하게 합니다.
    private static void SetupSlider(Slider slider)
    {
        if (slider == null) return;                     // 없으면 끝냅니다.
        slider.minValue = 0f;                           // 최솟값 0 입니다.
        slider.maxValue = 1f;                           // 최댓값 1 입니다.
        slider.wholeNumbers = false;                    // 소수 값도 허용합니다.
        slider.interactable = false;                    // 마우스로 움직이지 못하게 합니다. (표시 전용)
    }

    // ===== 보유 카드 슬롯 =====
    // 슬롯 10개를 코드로 만듭니다. (C01~C10 각각 1칸, 보유하지 않은 카드는 숨깁니다)
    private void BuildCardSlots()
    {
        if (cardSlotContainer == null) return;          // 부모가 없으면 만들지 않습니다.
        for (int i = 0; i < 10; i++)                    // 카드 10종마다
        {
            GameObject root = new GameObject("CardSlot_C" + (i + 1).ToString("00"), typeof(RectTransform), typeof(Image), typeof(LayoutElement)); // 슬롯 루트(프레임)입니다.
            root.transform.SetParent(cardSlotContainer, false);              // 부모 아래에 넣습니다.
            Image frame = root.GetComponent<Image>();                        // 프레임 이미지입니다.
            frame.sprite = slotFrameSprite;                                  // 프레임 스프라이트입니다. (비어 있어도 됩니다)
            frame.type = slotFrameSprite != null ? Image.Type.Sliced : Image.Type.Simple; // 스프라이트가 있으면 늘려 그립니다.
            frame.color = slotFrameSprite != null ? Color.white : new Color(0f, 0f, 0f, 0.55f); // 없으면 반투명 검정 배경입니다.
            frame.raycastTarget = false;                                     // 마우스 클릭을 막지 않게 합니다.
            LayoutElement le = root.GetComponent<LayoutElement>();           // 레이아웃 크기 정보입니다.
            le.preferredWidth = cardSlotSize;                                // 칸 너비입니다.
            le.preferredHeight = cardSlotSize;                               // 칸 높이입니다.

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image)); // 아이콘 오브젝트입니다.
            iconGo.transform.SetParent(root.transform, false);               // 슬롯 아래에 넣습니다.
            Stretch(iconGo.GetComponent<RectTransform>(), 8f);               // 프레임 안쪽에 8픽셀 여백을 두고 채웁니다.
            Image icon = iconGo.GetComponent<Image>();                       // 아이콘 이미지입니다.
            ApplyCardIcon(icon, i);                                          // 아이콘(없으면 단색)을 넣습니다.
            icon.raycastTarget = false;                                      // 마우스 클릭을 막지 않게 합니다.

            TextMeshProUGUI badge = CreateText(root.transform, "LevelBadge", 20, TextAlignmentOptions.BottomRight, new Color(1f, 0.9f, 0.3f, 1f)); // 레벨 뱃지 글자입니다.
            Stretch(badge.rectTransform, 4f);                                // 슬롯 전체를 채우되 오른쪽 아래 정렬입니다.
            badge.fontStyle = FontStyles.Bold;                               // 굵게 합니다.
            badge.gameObject.AddComponent<Outline>();                        // 읽기 쉽게 외곽선을 넣습니다.

            root.SetActive(false);                                           // 처음에는 보유하지 않았으니 숨깁니다.
            cardSlotRoots.Add(root);                                         // 목록에 보관합니다.
            cardSlotLevelTexts.Add(badge);                                   // 레벨 글자도 보관합니다.
            shownSlotLevels[i] = 0;                                          // 표시 레벨을 0 으로 시작합니다.
        }
    }

    // 보유 카드 슬롯을 서버가 알려 준 레벨에 맞춰 갱신합니다.
    private void UpdateCardSlots()
    {
        int[] levels = nm.MyCardLevels;                 // 내 카드 레벨 10칸입니다.
        if (levels == null) return;                     // 없으면 끝냅니다.
        for (int i = 0; i < cardSlotRoots.Count && i < levels.Length; i++) // 슬롯마다
        {
            int lv = levels[i];                         // 이 카드의 레벨입니다.
            if (lv == shownSlotLevels[i]) continue;     // 바뀌지 않았다면 건너뜁니다.
            shownSlotLevels[i] = lv;                    // 표시 레벨을 갱신합니다.
            cardSlotRoots[i].SetActive(lv > 0);         // 보유했을 때만 보입니다.
            cardSlotLevelTexts[i].text = lv > 0 ? "Lv." + lv : ""; // Lv.1~3 뱃지입니다.
        }
    }

    // ===== 레벨업 팝업 =====
    // 서버에서 카드 선택지가 도착했을 때 호출됩니다.
    private void HandleLevelUpChoices(IList<string> ids)
    {
        if (nm != null && (nm.IsMatchEnded || nm.IsMyDead)) return; // 매치가 끝났거나 사망 상태라면 팝업을 띄우지 않습니다.
        ShowLevelUp(ids);                               // 팝업을 보여 줍니다.
    }

    // 카드 3장 팝업을 채우고 보여 줍니다.
    private void ShowLevelUp(IList<string> ids)
    {
        if (levelUpPanel == null || ids == null) return; // 필요한 요소가 없으면 끝냅니다.
        shownChoiceCount = Mathf.Min(ids.Count, choiceCards.Length); // 보여 줄 카드 수입니다. (최대 3장)
        for (int i = 0; i < choiceCards.Length; i++)     // 카드 칸마다
        {
            CardChoiceUI ui = choiceCards[i];            // 이 칸의 화면 요소입니다.
            if (ui == null) continue;                    // 없으면 건너뜁니다.
            GameObject root = ui.button != null ? ui.button.gameObject : null; // 칸의 루트(버튼 오브젝트)입니다.
            if (i >= shownChoiceCount)                   // 이번에 쓰지 않는 칸이라면
            {
                if (root != null) root.SetActive(false); // 숨깁니다.
                continue;
            }
            if (root != null) root.SetActive(true);      // 쓰는 칸이면 보이게 합니다.

            int cardIdx = ParseCardIndex(ids[i]);        // "C07" → 6 으로 바꿉니다. (잘못된 값이면 -1)
            int curLv = (cardIdx >= 0 && cardIdx < nm.MyCardLevels.Length) ? nm.MyCardLevels[cardIdx] : 0; // 지금 레벨입니다.
            int nextLv = Mathf.Min(3, curLv + 1);        // 선택하면 올라갈 레벨입니다.
            if (ui.nameText != null) ui.nameText.text = cardIdx >= 0 ? CardNames[cardIdx] : ids[i]; // 카드 이름입니다.
            if (ui.descText != null) ui.descText.text = cardIdx >= 0 ? CardDescs[cardIdx][nextLv - 1] : ""; // 다음 레벨 효과 설명입니다.
            if (ui.levelText != null) ui.levelText.text = "Lv." + curLv + " → Lv." + nextLv; // 레벨 변화입니다.
            if (ui.keyText != null) ui.keyText.text = (i + 1).ToString(); // 단축키 번호입니다.
            if (ui.icon != null) ApplyCardIcon(ui.icon, cardIdx);          // 아이콘(없으면 단색)을 넣습니다.
        }
        levelUpPanel.SetActive(true);                    // 팝업을 보여 줍니다. (Time.timeScale 은 건드리지 않습니다)
    }

    // 팝업이 열려 있는 동안 남은 시간 게이지와 단축키를 처리합니다.
    private void UpdateLevelUp()
    {
        if (levelUpPanel == null || !levelUpPanel.activeSelf) return; // 팝업이 안 열려 있으면 끝냅니다.

        float ratio = nm.LevelUpChoiceRemainingRatio;    // 남은 시간 비율입니다. (1 → 0)
        SetGauge(levelUpTimerSlider, levelUpTimerFill, ratio); // 게이지를 채웁니다.

        // 사망, 매치 종료, 선택지 소멸(서버 자동 선택 등), 시간 초과 시 팝업을 즉시 닫아 UI 겹침을 막습니다.
        if (nm.IsMyDead || nm.IsMatchEnded || nm.PendingChoices == null || ratio <= 0f)
        {
            HideLevelUp();                               // 팝업을 닫습니다.
            return;
        }

        // 설정 팝업이 열려 있는 동안에는 1/2/3 단축키로 카드가 잘못 선택되지 않도록 막습니다.
        if (settingsPopup != null && settingsPopup.IsOpen) return;

        if (IsCardKeyPressed(0)) OnPickCard(0);      // 1번 키는 첫 번째 카드입니다.
        else if (IsCardKeyPressed(1)) OnPickCard(1); // 2번 키는 두 번째 카드입니다.
        else if (IsCardKeyPressed(2)) OnPickCard(2); // 3번 키는 세 번째 카드입니다.
    }

    // 카드 버튼 클릭 또는 단축키로 카드를 고를 때 호출됩니다.
    private void OnPickCard(int index)
    {
        if (nm == null || nm.IsMyDead || nm.IsMatchEnded) { HideLevelUp(); return; } // 사망/종료 상태면 즉시 닫습니다.
        if (index < 0 || index >= shownChoiceCount) return; // 보이지 않는 칸이면 무시합니다.
        nm.SendSelectCard(index);                        // 서버에 선택을 보냅니다.
        HideLevelUp();                                   // 팝업을 즉시 닫습니다. (다음 레벨업이 쌓여 있으면 서버가 새로 보내 줍니다)
    }

    // 레벨업 팝업을 닫습니다.
    private void HideLevelUp()
    {
        if (levelUpPanel != null) levelUpPanel.SetActive(false); // 팝업을 숨깁니다.
        shownChoiceCount = 0;                            // 보이는 카드 수를 0 으로 되돌립니다.
    }

    // ===== 매치 종료 팝업 =====
    // 서버에서 매치 종료가 도착했을 때 호출됩니다.
    private void HandleMatchEnded(MatchEnd end)
    {
        HideLevelUp();                                   // 열려 있던 카드 팝업은 닫습니다.
        if (settingsPopup != null) settingsPopup.Close(); // 열려 있던 설정 팝업도 닫아 결과창을 가리지 않게 합니다.
        ShowMatchEnd(end);                               // 결과 팝업을 보여 줍니다.
    }

    // 결과 팝업을 채우고 보여 줍니다.
    private void ShowMatchEnd(MatchEnd end)
    {
        if (matchEndPanel == null || end == null) return; // 필요한 요소가 없으면 끝냅니다.
        bool victory = nm != null && end.WinnerId != 0 && end.WinnerId == nm.MyPlayerId; // 내가 우승자인지 확인합니다.
        if (matchEndTitleText != null) matchEndTitleText.text = victory ? "VICTORY!" : "매치 종료"; // 제목입니다.

        foreach (GameObject row in rankRows)             // 이전에 만든 순위표 줄을
        {
            if (row != null) Destroy(row);               // 모두 지웁니다.
        }
        rankRows.Clear();                                // 목록도 비웁니다.
        fallbackRewardSummaryText = null;

        RankEntry myRankEntry = null;
        if (rankListContainer != null)                   // 순위표 부모가 있다면
        {
            CreateRankRow("순위", "플레이어", "생존 시간", "킬", true, false); // 머리글 줄을 만듭니다.
            foreach (RankEntry r in end.Rankings)        // 서버가 준 순위 순서대로
            {
                bool mine = nm != null && r.PlayerId == nm.MyPlayerId;       // 내 줄인지 확인합니다.
                if (mine) myRankEntry = r;
                string who = GameModeCatalog.FormatPlayerLabel(r.PlayerId) + (mine ? " (나)" : ""); // 이름 칸 글자입니다. (음수 ID 는 BOT #N)
                int sec = Mathf.FloorToInt(r.SurviveTime);                  // 생존 시간(정수 초)입니다.
                string time = (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); // 생존 시간 mm:ss 입니다.
                CreateRankRow(r.Rank + "위", who, time, r.Kills.ToString(), false, mine); // 순위 줄을 만듭니다.
            }

            // Inspector 에 전용 보상 요약 글자가 비어 있으면 순위표 맨 아래 행에 가로 한 줄 요약 배너를 자동 생성합니다. (Fallback)
            if (matchRewardSummaryText == null)
            {
                GameObject summaryRow = new GameObject("RewardSummaryRow", typeof(RectTransform), typeof(LayoutElement));
                summaryRow.transform.SetParent(rankListContainer, false);
                summaryRow.transform.SetAsLastSibling();

                // VerticalLayoutGroup(childControlWidth=true, childForceExpandWidth=false, childControlHeight=false) 환경에서도
                // 가로 폭이 0으로 눌리지 않고 40px 높이로 깔끔하게 배치되도록 RectTransform 과 LayoutElement 를 모두 명시합니다.
                float rowWidth = Mathf.Max(720f, rankListContainer.rect.width);
                RectTransform rowRt = summaryRow.GetComponent<RectTransform>();
                rowRt.anchorMin = new Vector2(0.5f, 0.5f);
                rowRt.anchorMax = new Vector2(0.5f, 0.5f);
                rowRt.pivot = new Vector2(0.5f, 0.5f);
                rowRt.sizeDelta = new Vector2(rowWidth, 40f);

                LayoutElement rowLe = summaryRow.GetComponent<LayoutElement>();
                rowLe.minWidth = 640f;
                rowLe.preferredWidth = rowWidth;
                rowLe.flexibleWidth = 1f;
                rowLe.minHeight = 40f;
                rowLe.preferredHeight = 40f;

                fallbackRewardSummaryText = CreateText(summaryRow.transform, "RewardSummaryText", 22, TextAlignmentOptions.Center, new Color(1f, 0.92f, 0.45f, 1f));
                fallbackRewardSummaryText.fontStyle = FontStyles.Bold;
                fallbackRewardSummaryText.textWrappingMode = TextWrappingModes.NoWrap; // Unity 6 최신 API: 세로 1글자 줄바꿈 방지
                fallbackRewardSummaryText.overflowMode = TextOverflowModes.Overflow;   // 가로 한 줄로 선명하게 출력
                Stretch(fallbackRewardSummaryText.rectTransform, 0f);
                rankRows.Add(summaryRow);
            }
        }

        // 이미 DB 정산 결과(MatchRewardResult)가 도착해 있다면 확정 수치를, 아직이라면 MatchEnd 의 내 RankEntry 산정치를 먼저 표시합니다.
        MatchRewardResult settled = nm != null ? nm.LastMatchReward : null;
        if (settled != null && (string.IsNullOrEmpty(end.MatchId) || settled.MatchId == end.MatchId))
        {
            ApplyMatchRewardText(settled, myRankEntry);
        }
        else
        {
            ApplyMatchRewardText(null, myRankEntry);
        }

        if (returnToLobbyButton != null) returnToLobbyButton.interactable = true; // 버튼을 누를 수 있게 합니다.
        matchEndPanel.SetActive(true);                   // 결과 팝업을 보여 줍니다.
        if (rankListContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rankListContainer); // 첫 프레임부터 행 간격을 즉시 정렬합니다.
    }

    // [25단계] 매치 보상(코인·트로피 변동량 및 DB 누적 보유량)을 결과 팝업에 표시합니다.
    private void ApplyMatchRewardText(MatchRewardResult settled, RankEntry fallbackEntry)
    {
        TextMeshProUGUI target = matchRewardSummaryText != null ? matchRewardSummaryText : fallbackRewardSummaryText;
        if (target == null) return;

        if (settled != null)
        {
            string trophySign = settled.TrophiesDelta >= 0 ? "+" : "";
            long totalCoins = nm != null ? nm.PlayerProfile.Coins : (settled.Profile != null ? settled.Profile.Coins : 0);
            long totalTrophies = nm != null ? nm.PlayerProfile.Trophies : (settled.Profile != null ? settled.Profile.Trophies : 0);

            if (settled.AlreadySettled)
            {
                target.color = new Color(0.75f, 0.88f, 1f, 1f);
                target.text = "정산 완료 (보유 코인 " + totalCoins.ToString("N0") + "  |  트로피 " + totalTrophies.ToString("N0") + ")";
            }
            else
            {
                target.color = settled.TrophiesDelta >= 0 ? new Color(1f, 0.92f, 0.40f, 1f) : new Color(1f, 0.62f, 0.42f, 1f);
                target.text = "획득 코인 +" + settled.CoinsDelta.ToString("N0")
                    + "   |   트로피 " + trophySign + settled.TrophiesDelta
                    + "   (누적 코인 " + totalCoins.ToString("N0") + " · 트로피 " + totalTrophies.ToString("N0") + ")";
            }
            return;
        }

        if (fallbackEntry != null)
        {
            string trophySign = fallbackEntry.TrophiesDelta >= 0 ? "+" : "";
            target.color = new Color(1f, 0.92f, 0.45f, 1f);
            target.text = "보상 정산 중...  코인 +" + fallbackEntry.CoinsDelta.ToString("N0")
                + "   |   트로피 " + trophySign + fallbackEntry.TrophiesDelta;
        }
        else
        {
            target.text = "";
        }
    }

    // 순위표 한 줄(4칸)을 코드로 만듭니다.
    private void CreateRankRow(string c1, string c2, string c3, string c4, bool header, bool mine)
    {
        GameObject row = new GameObject(header ? "RankHeader" : "RankRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement)); // 줄 오브젝트입니다.
        row.transform.SetParent(rankListContainer, false);            // 순위표 부모 아래에 넣습니다.
        HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>(); // 가로 정렬 도구입니다.
        hlg.childControlWidth = true;                                 // 칸 너비를 LayoutElement 값으로 제어합니다.
        hlg.childControlHeight = true;                                // 칸 높이도 제어합니다.
        hlg.childForceExpandWidth = false;                            // 남는 폭으로 억지로 늘리지 않습니다.
        hlg.childForceExpandHeight = true;                            // 높이는 줄 높이에 맞춥니다.
        row.GetComponent<LayoutElement>().preferredHeight = 38f;      // 줄 높이입니다.
        Color color = header ? new Color(0.7f, 0.85f, 1f, 1f) : (mine ? new Color(1f, 0.9f, 0.3f, 1f) : Color.white); // 머리글은 하늘색, 내 줄은 노랑, 나머지는 흰색입니다.
        CreateRankCell(row.transform, c1, 90f, color);                // 순위 칸입니다.
        CreateRankCell(row.transform, c2, 260f, color);               // 플레이어 칸입니다.
        CreateRankCell(row.transform, c3, 140f, color);               // 생존 시간 칸입니다.
        CreateRankCell(row.transform, c4, 80f, color);                // 킬 칸입니다.
        rankRows.Add(row);                                            // 나중에 지울 수 있게 보관합니다.
    }

    // 순위표의 칸 하나(글자)를 만듭니다.
    private void CreateRankCell(Transform parent, string text, float width, Color color)
    {
        TextMeshProUGUI t = CreateText(parent, "Cell", 24, TextAlignmentOptions.Center, color); // 글자를 만듭니다.
        t.text = text;                                                // 내용을 넣습니다.
        LayoutElement le = t.gameObject.AddComponent<LayoutElement>(); // 칸 너비를 정하기 위한 도구를 붙입니다.
        le.preferredWidth = width;                                    // 칸 너비입니다.
    }

    // [로비로 돌아가기] 버튼을 눌렀을 때 호출됩니다.
    private void OnReturnToLobbyClicked()
    {
        if (returnToLobbyButton != null) returnToLobbyButton.interactable = false; // 연타를 막습니다.
        if (nm != null) nm.ReturnToLobby();               // 자동 재접속을 막고 연결을 닫은 뒤 로비 씬으로 이동합니다.
    }

    // 우상단 [설정] 버튼을 눌렀을 때 호출됩니다. (Time.timeScale 은 절대 멈추지 않습니다)
    private void OnSettingsClicked()
    {
        if (settingsPopup != null) settingsPopup.Toggle();
    }

    // Unity Input System 과 레거시 입력 설정 모두에서 안전하게 1/2/3 카드 선택 키를 감지합니다.
    private static bool IsCardKeyPressed(int slotIndex)
    {
#if ENABLE_INPUT_SYSTEM
        UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (slotIndex == 0 && kb.digit1Key.wasPressedThisFrame) return true;
            if (slotIndex == 1 && kb.digit2Key.wasPressedThisFrame) return true;
            if (slotIndex == 2 && kb.digit3Key.wasPressedThisFrame) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (slotIndex == 0 && Input.GetKeyDown(KeyCode.Alpha1)) return true;
        if (slotIndex == 1 && Input.GetKeyDown(KeyCode.Alpha2)) return true;
        if (slotIndex == 2 && Input.GetKeyDown(KeyCode.Alpha3)) return true;
#endif
        return false;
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

    // ===== 공통 도우미 =====
    // 카드 ID("C07")를 내부 번호(6)로 바꿉니다. 잘못된 값이면 -1 입니다.
    private static int ParseCardIndex(string id)
    {
        if (string.IsNullOrEmpty(id) || id.Length < 2) return -1;     // 너무 짧으면 잘못된 값입니다.
        int n;                                                        // 변환 결과입니다.
        if (!int.TryParse(id.Substring(1), out n)) return -1;         // "C" 뒤의 숫자를 읽습니다.
        if (n < 1 || n > 10) return -1;                               // 1~10 범위를 벗어나면 잘못된 값입니다.
        return n - 1;                                                 // 0~9 번호로 돌려줍니다.
    }

    // 카드 아이콘을 이미지에 넣습니다. 스프라이트가 없으면 카드마다 다른 단색으로 대신합니다.
    private void ApplyCardIcon(Image img, int cardIdx)
    {
        if (img == null) return;                                      // 이미지가 없으면 끝냅니다.
        Sprite sp = null;                                             // 쓸 스프라이트입니다.
        if (cardIcons != null && cardIdx >= 0 && cardIdx < cardIcons.Length) // 배열 범위 안이라면
        {
            sp = cardIcons[cardIdx];                                  // 등록된 아이콘을 꺼냅니다. (비어 있으면 null)
        }
        img.sprite = sp;                                              // 스프라이트를 넣습니다. (null 이면 단색 사각형)
        img.preserveAspect = true;                                    // 비율을 유지합니다.
        if (sp != null)                                               // 아이콘이 있다면
        {
            img.color = Color.white;                                  // 원래 색 그대로 보여 줍니다.
        }
        else                                                          // 아이콘이 없다면
        {
            float hue = cardIdx >= 0 ? (cardIdx / 10f) : 0f;          // 카드 번호로 색상을 정합니다.
            img.color = Color.HSVToRGB(hue, 0.55f, 0.9f);             // 카드마다 다른 단색입니다.
        }
    }

    // 코드로 만드는 글자에 쓸 폰트를 정합니다.
    private TMP_FontAsset ResolveFont()
    {
        return uiFont != null ? uiFont : TMP_Settings.defaultFontAsset; // 지정한 TMP 폰트가 없으면 기본 폰트를 씁니다.
    }

    // TextMeshProUGUI 오브젝트를 코드로 만듭니다.
    private TextMeshProUGUI CreateText(Transform parent, string objName, int size, TextAlignmentOptions alignment, Color color)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform), typeof(TextMeshProUGUI)); // 글자 오브젝트입니다.
        go.transform.SetParent(parent, false);                        // 부모 아래에 넣습니다.
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();       // 글자 컴포넌트입니다.
        t.font = runtimeFont;                                         // 폰트를 정합니다.
        t.fontSize = size;                                            // 글자 크기입니다.
        t.alignment = alignment;                                      // 정렬 위치입니다.
        t.color = color;                                              // 글자 색입니다.
        t.raycastTarget = false;                                      // 마우스 클릭을 막지 않게 합니다.
        return t;                                                     // 만든 글자를 돌려줍니다.
    }

    // RectTransform 을 부모 전체에 채우고 사방에 margin 만큼 여백을 둡니다.
    private static void Stretch(RectTransform rt, float margin)
    {
        rt.anchorMin = Vector2.zero;                                  // 왼쪽 아래 기준점입니다.
        rt.anchorMax = Vector2.one;                                   // 오른쪽 위 기준점입니다.
        rt.offsetMin = new Vector2(margin, margin);                   // 왼쪽 아래 여백입니다.
        rt.offsetMax = new Vector2(-margin, -margin);                 // 오른쪽 위 여백입니다.
    }
}