// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // Action 이벤트 도구입니다.
using TMPro;                        // TextMeshProUGUI 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems;     // 슬라이더 조작 종료(IPointerUpHandler, IEndDragHandler) 감지 도구입니다.
using UnityEngine.UI;               // Button, Slider, Toggle, Image 도구입니다.

// 로비와 인게임(및 타이틀)에서 공용으로 사용하는 사운드 설정 팝업 UI 컨트롤러입니다.
// 인게임 멀티플레이어 서버 동기화를 방해하지 않도록 Time.timeScale 을 멈추지 않는 논스톱 오버레이로 동작합니다.
public class SettingsPopupUI : MonoBehaviour
{
    // ===== 슬라이더에서 손을 떼는 순간을 감지하는 내부 경량 도우미입니다 =====
    private sealed class SliderReleaseWatcher : MonoBehaviour, IPointerUpHandler, IEndDragHandler
    {
        public Action OnReleased;                                           // 조작이 끝났을 때 호출할 콜백입니다.

        public void OnPointerUp(PointerEventData eventData)
        {
            OnReleased?.Invoke();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            OnReleased?.Invoke();
        }
    }

    // ===== 헤더 / 닫기 =====
    [Header("헤더 및 닫기")]
    [SerializeField] private TextMeshProUGUI titleText;                     // 팝업 제목 글자입니다.
    [SerializeField] private Button closeButton;                            // 우상단 [X] 닫기 버튼입니다.
    [SerializeField] private Button continueButton;                         // 하단 [닫기 / 계속하기] 버튼입니다. (없어도 됩니다)
    [SerializeField] private Button dimBackgroundButton;                    // 바깥 어두운 영역 클릭 시 닫기 버튼입니다. (없어도 됩니다)

    // ===== BGM 설정 요소 =====
    [Header("BGM 볼륨")]
    [SerializeField] private Slider bgmSlider;                              // BGM 볼륨 조절 슬라이더(0~1)입니다.
    [SerializeField] private TextMeshProUGUI bgmPercentText;                // BGM 볼륨 퍼센트 글자입니다. (예: 50%)
    [SerializeField] private Image bgmIconImage;                            // BGM 상태 아이콘입니다. (없어도 됩니다)
    [SerializeField] private Sprite bgmOnSprite;                            // BGM 켜짐 아이콘입니다.
    [SerializeField] private Sprite bgmOffSprite;                           // BGM 음소거/0% 아이콘입니다.

    // ===== SFX 설정 요소 =====
    [Header("SFX 볼륨")]
    [SerializeField] private Slider sfxSlider;                              // SFX 볼륨 조절 슬라이더(0~1)입니다.
    [SerializeField] private TextMeshProUGUI sfxPercentText;                // SFX 볼륨 퍼센트 글자입니다. (예: 80%)
    [SerializeField] private Image sfxIconImage;                            // SFX 상태 아이콘입니다. (없어도 됩니다)
    [SerializeField] private Sprite sfxOnSprite;                            // SFX 켜짐 아이콘입니다.
    [SerializeField] private Sprite sfxOffSprite;                           // SFX 음소거/0% 아이콘입니다.

    // ===== 전체 음소거 토글 =====
    [Header("전체 음소거 (AudioManager.Muted 연동)")]
    [SerializeField] private Toggle muteToggle;                             // 전체 음소거 체크 토글입니다.
    [SerializeField] private TextMeshProUGUI muteStateText;                 // "켜짐" / "음소거" 상태 표시 글자입니다. (없어도 됩니다)
    [SerializeField] private CanvasGroup slidersCanvasGroup;                // 음소거 시 슬라이더 영역을 시각적으로 흐리게 처리할 그룹입니다. (없어도 됩니다)

    // ===== 인게임 전용 영역 (매치 나가기) =====
    [Header("인게임 전용 (로비 복귀)")]
    [SerializeField] private bool showLeaveMatchButton = false;             // 인게임 씬에서만 켜서 [로비로 나가기] 버튼을 표시합니다.
    [SerializeField] private Button leaveMatchButton;                       // [로비로 나가기] 버튼입니다.
    [SerializeField] private TextMeshProUGUI leaveMatchLabel;               // [로비로 나가기] 버튼 안 글자입니다.
    [SerializeField] private float leaveConfirmTimeout = 3.0f;              // 2차 확인 대기 시간(초)입니다.

    // ===== 시각 색상 설정 =====
    [Header("시각 설정")]
    [SerializeField] private string defaultTitle = "사운드 설정";            // 기본 팝업 제목입니다.
    [SerializeField] private float mutedSlidersAlpha = 0.45f;               // 전체 음소거일 때 슬라이더 영역 투명도입니다.
    [SerializeField] private Color activeTextColor = new Color(0.85f, 0.95f, 1f, 1f); // 일반 상태 글자 색입니다.
    [SerializeField] private Color mutedTextColor = new Color(1f, 0.45f, 0.45f, 1f);  // 음소거 상태 글자 색입니다.

    // ===== 외부 알림 이벤트 =====
    public event Action<bool> OnOpenStateChanged;                           // 팝업이 열리거나 닫힐 때(true/false) 알립니다.

    // ===== 공개 프로퍼티 =====
    public bool IsOpen { get { return gameObject.activeSelf; } }            // 현재 팝업이 열려 있는지 여부입니다.

    // ===== 내부 상태 변수 =====
    private bool leaveConfirmArmed = false;                                 // 인게임 나가기 2차 확인 대기 상태인지 나타냅니다.
    private float leaveConfirmExpireTime = 0f;                              // 2차 확인이 자동으로 풀리는 시각입니다.
    private float lastSfxPreviewTime = -10f;                                // SFX 미리듣기 중복 재생 방지 시각입니다.
    private bool dirtyNeedsSave = false;                                    // 슬라이더 드래그로 아직 디스크에 미저장된 변경이 있는지 나타냅니다.

    // ===== Awake: 슬라이더·토글·버튼 이벤트를 연결합니다 =====
    private void Awake()
    {
        if (titleText != null && string.IsNullOrEmpty(titleText.text))
        {
            titleText.text = defaultTitle;
        }

        if (bgmSlider != null)
        {
            bgmSlider.minValue = 0f;
            bgmSlider.maxValue = 1f;
            bgmSlider.wholeNumbers = false;
            bgmSlider.onValueChanged.AddListener(OnBgmSliderChanged);
            AttachReleaseWatcher(bgmSlider.gameObject, OnBgmSliderReleased);
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.wholeNumbers = false;
            sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
            AttachReleaseWatcher(sfxSlider.gameObject, OnSfxSliderReleased);
        }

        if (muteToggle != null)
        {
            muteToggle.onValueChanged.AddListener(OnMuteToggleChanged);
        }

        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (continueButton != null) continueButton.onClick.AddListener(Close);
        if (dimBackgroundButton != null) dimBackgroundButton.onClick.AddListener(Close);

        if (leaveMatchButton != null)
        {
            leaveMatchButton.onClick.AddListener(OnLeaveMatchClicked);
        }
    }

    // ===== OnEnable: 팝업이 열릴 때 AudioManager 의 최신 값을 화면에 동기화합니다 =====
    private void OnEnable()
    {
        ResetLeaveConfirm();
        RefreshLeaveButtonVisibility();
        SyncFromAudioManager();
        OnOpenStateChanged?.Invoke(true);
    }

    // ===== OnDisable: 팝업이 닫힐 때 미저장 볼륨이 있으면 PlayerPrefs 에 확정 저장합니다 =====
    private void OnDisable()
    {
        FlushPendingSave();
        ResetLeaveConfirm();
        OnOpenStateChanged?.Invoke(false);
    }

    // ===== Update: 인게임 나가기 2차 확인 자동 해제를 처리합니다 =====
    private void Update()
    {
        if (leaveConfirmArmed && Time.unscaledTime >= leaveConfirmExpireTime)
        {
            ResetLeaveConfirm();
        }
    }

    // ===== 공개 제어 메서드 =====
    public void Open()
    {
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }
        else
        {
            SyncFromAudioManager();
        }
    }

    public void Close()
    {
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    // 인게임 씬 등에서 [로비로 나가기] 버튼 노출 여부를 런타임에 바꿀 수 있습니다.
    public void SetShowLeaveMatchButton(bool show)
    {
        showLeaveMatchButton = show;
        RefreshLeaveButtonVisibility();
    }

    // ===== AudioManager 상태를 UI 에 반영합니다 (불필요한 이벤트 재호출 방지) =====
    public void SyncFromAudioManager()
    {
        AudioManager am = AudioManager.Instance;
        float bgm = am != null ? am.BgmVolume : PlayerPrefs.GetFloat("audio_bgm_vol", 0.5f);
        float sfx = am != null ? am.SfxVolume : PlayerPrefs.GetFloat("audio_sfx_vol", 0.8f);
        bool muted = am != null ? am.Muted : (PlayerPrefs.GetInt("audio_muted", 0) == 1);

        if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(bgm);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);
        if (muteToggle != null) muteToggle.SetIsOnWithoutNotify(muted);

        UpdateVisualState(bgm, sfx, muted);
    }

    // ===== 슬라이더 / 토글 콜백 =====
    private void OnBgmSliderChanged(float value)
    {
        AudioManager am = AudioManager.Instance;
        if (am != null)
        {
            // 드래그 중에는 매 프레임 디스크 I/O 를 피하고 실시간 볼륨만 즉시 반영합니다.
            am.SetBgmVolume(value, false);
            dirtyNeedsSave = true;
        }
        else
        {
            PlayerPrefs.SetFloat("audio_bgm_vol", Mathf.Clamp01(value));
            dirtyNeedsSave = true;
        }

        float sfx = am != null ? am.SfxVolume : (sfxSlider != null ? sfxSlider.value : 0.8f);
        bool muted = am != null ? am.Muted : (muteToggle != null && muteToggle.isOn);
        UpdateVisualState(value, sfx, muted);
    }

    private void OnSfxSliderChanged(float value)
    {
        AudioManager am = AudioManager.Instance;
        if (am != null)
        {
            am.SetSfxVolume(value, false);
            dirtyNeedsSave = true;
        }
        else
        {
            PlayerPrefs.SetFloat("audio_sfx_vol", Mathf.Clamp01(value));
            dirtyNeedsSave = true;
        }

        float bgm = am != null ? am.BgmVolume : (bgmSlider != null ? bgmSlider.value : 0.5f);
        bool muted = am != null ? am.Muted : (muteToggle != null && muteToggle.isOn);
        UpdateVisualState(bgm, value, muted);
    }

    private void OnBgmSliderReleased()
    {
        FlushPendingSave();
    }

    private void OnSfxSliderReleased()
    {
        FlushPendingSave();

        // 사용자가 SFX 볼륨을 조정하고 손을 뗄 때 현재 크기를 확인할 수 있도록 짧은 클릭음을 1회 재생합니다.
        AudioManager am = AudioManager.Instance;
        if (am != null && !am.Muted && am.SfxVolume > 0.01f && Time.unscaledTime - lastSfxPreviewTime >= 0.12f)
        {
            lastSfxPreviewTime = Time.unscaledTime;
            AudioManager.Sfx(SfxType.ButtonClick, 1f);
        }
    }

    private void OnMuteToggleChanged(bool isMuted)
    {
        AudioManager am = AudioManager.Instance;
        if (am != null)
        {
            am.SetMuted(isMuted);
        }
        else
        {
            PlayerPrefs.SetInt("audio_muted", isMuted ? 1 : 0);
            PlayerPrefs.Save();
        }

        // 음소거를 해제했을 때 피드백 효과음을 1회 재생합니다.
        if (!isMuted && am != null && am.SfxVolume > 0.01f)
        {
            AudioManager.Sfx(SfxType.ButtonClick, 1f);
        }

        float bgm = am != null ? am.BgmVolume : (bgmSlider != null ? bgmSlider.value : 0.5f);
        float sfx = am != null ? am.SfxVolume : (sfxSlider != null ? sfxSlider.value : 0.8f);
        UpdateVisualState(bgm, sfx, isMuted);
    }

    // ===== 인게임 [로비로 나가기] 2단계 안전 클릭 =====
    private void OnLeaveMatchClicked()
    {
        if (!leaveConfirmArmed)
        {
            leaveConfirmArmed = true;
            leaveConfirmExpireTime = Time.unscaledTime + Mathf.Max(1.5f, leaveConfirmTimeout);
            if (leaveMatchLabel != null) leaveMatchLabel.text = "정말 나가시겠습니까?";
            return;
        }

        // 2차 확인 완료: 설정을 저장하고 팝업을 닫은 뒤 로비로 복귀합니다.
        FlushPendingSave();
        Close();
        NetworkManager nm = NetworkManager.Instance;
        if (nm != null) nm.ReturnToLobby();
    }

    private void ResetLeaveConfirm()
    {
        leaveConfirmArmed = false;
        if (leaveMatchLabel != null) leaveMatchLabel.text = "로비로 나가기";
    }

    private void RefreshLeaveButtonVisibility()
    {
        if (leaveMatchButton != null)
        {
            leaveMatchButton.gameObject.SetActive(showLeaveMatchButton);
        }
    }

    // ===== 퍼센트 글자, 아이콘, 음소거 시각 상태를 일괄 갱신합니다 =====
    private void UpdateVisualState(float bgm, float sfx, bool muted)
    {
        int bgmPct = Mathf.RoundToInt(Mathf.Clamp01(bgm) * 100f);
        int sfxPct = Mathf.RoundToInt(Mathf.Clamp01(sfx) * 100f);

        if (bgmPercentText != null) bgmPercentText.text = bgmPct + "%";
        if (sfxPercentText != null) sfxPercentText.text = sfxPct + "%";

        if (bgmIconImage != null)
        {
            bool bgmSilent = muted || bgmPct <= 0;
            Sprite sp = bgmSilent ? bgmOffSprite : bgmOnSprite;
            if (sp != null) bgmIconImage.sprite = sp;
            bgmIconImage.color = bgmSilent ? mutedTextColor : Color.white;
        }

        if (sfxIconImage != null)
        {
            bool sfxSilent = muted || sfxPct <= 0;
            Sprite sp = sfxSilent ? sfxOffSprite : sfxOnSprite;
            if (sp != null) sfxIconImage.sprite = sp;
            sfxIconImage.color = sfxSilent ? mutedTextColor : Color.white;
        }

        if (muteStateText != null)
        {
            muteStateText.text = muted ? "음소거됨" : "소리 켜짐";
            muteStateText.color = muted ? mutedTextColor : activeTextColor;
        }

        if (slidersCanvasGroup != null)
        {
            slidersCanvasGroup.alpha = muted ? mutedSlidersAlpha : 1f;
        }
    }

    // ===== 미저장 변경 사항을 PlayerPrefs 에 확정 저장합니다 =====
    private void FlushPendingSave()
    {
        if (!dirtyNeedsSave) return;
        dirtyNeedsSave = false;
        if (AudioManager.Instance != null) AudioManager.Instance.SaveSettings();
        else PlayerPrefs.Save();
    }

    // ===== 슬라이더 오브젝트에 손 뗌 감지기를 안전하게 부착합니다 =====
    private static void AttachReleaseWatcher(GameObject target, Action onReleased)
    {
        if (target == null) return;
        SliderReleaseWatcher watcher = target.GetComponent<SliderReleaseWatcher>();
        if (watcher == null) watcher = target.AddComponent<SliderReleaseWatcher>();
        watcher.OnReleased = onReleased;
    }
}
