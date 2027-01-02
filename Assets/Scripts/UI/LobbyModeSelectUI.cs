// ===== 30단계: 게임 모드 3종 선택 팝업 UI (배틀로얄 · 봇 연습전 · 스피드 듀얼) =====
using System;
using GameProtocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 로비 우측 하단 [모드 선택] 배너 클릭 시 열리는 3종 게임 모드 선택 팝업입니다.
// 가독성 원칙: 모든 텍스트는 Bold 해제(FontStyles.Normal), 밝은 선택 카드/버튼은 짙은 회색(#1E293B),
// 어두운 카드/패널 위 밝은 텍스트는 진한 외곽선(Outline #0B1222)을 적용합니다.
public class LobbyModeSelectUI : MonoBehaviour
{
    [Serializable]
    public sealed class ModeCardSlot
    {
        public GameObject root;
        public Button button;
        public Image backgroundImage;
        public GameObject selectedFrame;
        public Image accentBar;
        public Image iconImage;
        public TextMeshProUGUI titleText;
        public Image playersBadgeBg;
        public TextMeshProUGUI playersBadgeText;
        public TextMeshProUGUI ruleText;
        public TextMeshProUGUI rewardText;
        public GameObject selectedTagObj;
        public TextMeshProUGUI selectedTagText;
    }

    [Header("루트 및 버튼")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Button backdropCloseButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private Button confirmButton;
    [SerializeField] private TextMeshProUGUI confirmButtonLabel;
    [SerializeField] private TextMeshProUGUI detailSummaryText;

    [Header("모드 카드 3종 슬롯 (배틀로얄 / 봇 연습전 / 스피드 듀얼)")]
    [SerializeField] private ModeCardSlot[] modeCards = new ModeCardSlot[3];

    [Header("연동 매니저")]
    [SerializeField] private LobbyUIManager lobbyUIManager;

    public bool IsOpen { get { return panelRoot != null && panelRoot.activeSelf; } }

    private GameMode pendingMode = GameMode.BattleRoyale;

    // 가독성 검증된 대비 팔레트 (Non-Bold)
    private static readonly Color DarkCardBg = new Color(0.09f, 0.14f, 0.24f, 0.96f);
    private static readonly Color BrightSelectedCardBg = new Color(0.84f, 0.95f, 1.00f, 0.98f);
    private static readonly Color DarkBadgeBg = new Color(0.14f, 0.22f, 0.36f, 0.96f);
    private static readonly Color DeepSlateText = new Color(0.118f, 0.161f, 0.231f, 1f); // #1E293B
    private static readonly Color MutedSlateText = new Color(0.20f, 0.27f, 0.36f, 1f);
    private static readonly Color BrightTitleText = new Color(0.96f, 0.98f, 1.00f, 1f);
    private static readonly Color BrightBodyText = new Color(0.82f, 0.89f, 0.98f, 1f);
    private static readonly Color BrightRewardText = new Color(1.00f, 0.88f, 0.44f, 1f);
    private static readonly Color SelectedRewardText = new Color(0.55f, 0.30f, 0.02f, 1f);

    private void Awake()
    {
        if (backdropCloseButton != null) backdropCloseButton.onClick.AddListener(Close);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirmClicked);

        if (modeCards != null)
        {
            for (int i = 0; i < modeCards.Length; i++)
            {
                int idx = i;
                if (modeCards[i] != null && modeCards[i].button != null)
                {
                    modeCards[i].button.onClick.AddListener(() => OnCardClicked(idx));
                }
            }
        }

        if (lobbyUIManager == null)
        {
            lobbyUIManager = FindAnyObjectByType<LobbyUIManager>();
        }

        if (panelRoot != null) panelRoot.SetActive(false);
    }

    public void Open()
    {
        if (panelRoot == null) return;
        NetworkManager nm = NetworkManager.Instance;
        pendingMode = nm != null ? nm.SelectedGameMode : GameMode.BattleRoyale;
        panelRoot.SetActive(true);
        RefreshCards();
        AudioManager.Sfx(SfxType.ButtonClick);
    }

    public void Close()
    {
        if (panelRoot != null && panelRoot.activeSelf)
        {
            panelRoot.SetActive(false);
        }
    }

    private void OnCardClicked(int index)
    {
        if (index < 0 || index >= GameModeCatalog.AllModes.Length) return;
        GameMode clicked = GameModeCatalog.AllModes[index].Mode;
        bool alreadySelected = pendingMode == clicked;
        pendingMode = clicked;
        RefreshCards();
        AudioManager.Sfx(SfxType.ButtonClick);

        // 이미 강조된 카드를 한 번 더 탭하면 즉시 확정 후 닫아 모바일 조작 횟수를 줄입니다.
        if (alreadySelected)
        {
            ApplyAndClose();
        }
    }

    private void OnConfirmClicked()
    {
        ApplyAndClose();
    }

    private void ApplyAndClose()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm != null)
        {
            nm.SetSelectedGameMode(pendingMode);
        }

        GameModeDef def = GameModeCatalog.Find(pendingMode);
        if (lobbyUIManager != null)
        {
            lobbyUIManager.RefreshSelectedModeBanner();
            lobbyUIManager.ShowToast("게임 모드 변경: " + def.BannerTitle + " (" + def.RewardBadge + ")", 2.4f);
        }

        AudioManager.Sfx(SfxType.CardSelect);
        Close();
    }

    private void RefreshCards()
    {
        GameModeDef[] modes = GameModeCatalog.AllModes;
        for (int i = 0; i < modeCards.Length; i++)
        {
            ModeCardSlot slot = modeCards[i];
            if (slot == null || slot.root == null) continue;
            if (i >= modes.Length)
            {
                slot.root.SetActive(false);
                continue;
            }

            slot.root.SetActive(true);
            GameModeDef def = modes[i];
            bool selected = def.Mode == pendingMode;

            if (slot.backgroundImage != null)
            {
                slot.backgroundImage.color = selected ? BrightSelectedCardBg : DarkCardBg;
            }
            if (slot.selectedFrame != null)
            {
                slot.selectedFrame.SetActive(selected);
            }
            if (slot.accentBar != null)
            {
                slot.accentBar.color = def.AccentColor;
            }
            if (slot.iconImage != null)
            {
                slot.iconImage.color = selected ? DeepSlateText : def.AccentColor;
            }

            // 밝은 선택 카드 위 텍스트는 짙은 회색(#1E293B) + 외곽선 OFF, 어두운 카드 위는 밝은 텍스트 + 진한 외곽선 ON
            ApplyCardTextStyle(slot.titleText, def.DisplayName, selected ? DeepSlateText : BrightTitleText, !selected);
            ApplyCardTextStyle(slot.ruleText, def.RuleSummary, selected ? MutedSlateText : BrightBodyText, !selected);
            ApplyCardTextStyle(slot.rewardText, def.RewardBadge, selected ? SelectedRewardText : BrightRewardText, !selected);

            if (slot.playersBadgeBg != null)
            {
                slot.playersBadgeBg.color = selected ? def.AccentColor : DarkBadgeBg;
            }
            ApplyCardTextStyle(slot.playersBadgeText, def.PlayersBadge, selected ? DeepSlateText : BrightTitleText, !selected);

            if (slot.selectedTagObj != null)
            {
                slot.selectedTagObj.SetActive(selected);
            }
            if (slot.selectedTagText != null)
            {
                slot.selectedTagText.fontStyle = FontStyles.Normal;
                slot.selectedTagText.color = DeepSlateText;
                SetOutlineEnabled(slot.selectedTagText, false);
            }
        }

        GameModeDef activeDef = GameModeCatalog.Find(pendingMode);
        if (detailSummaryText != null)
        {
            detailSummaryText.fontStyle = FontStyles.Normal;
            detailSummaryText.text = activeDef.BannerTitle + "  ·  " + activeDef.ShortSubtitle + "  ·  " + activeDef.RewardBadge;
        }
        if (confirmButtonLabel != null)
        {
            confirmButtonLabel.fontStyle = FontStyles.Normal;
            confirmButtonLabel.text = activeDef.DisplayName + " 선택 완료";
            confirmButtonLabel.color = DeepSlateText;
            SetOutlineEnabled(confirmButtonLabel, false);
        }
    }

    private static void ApplyCardTextStyle(TextMeshProUGUI tmp, string text, Color color, bool enableOutline)
    {
        if (tmp == null) return;
        tmp.fontStyle = FontStyles.Normal;
        tmp.text = text;
        tmp.color = color;
        SetOutlineEnabled(tmp, enableOutline);
    }

    private static void SetOutlineEnabled(TextMeshProUGUI tmp, bool enabled)
    {
        if (tmp == null) return;
        Outline outline = tmp.GetComponent<Outline>();
        if (outline != null) outline.enabled = enabled;
    }
}
