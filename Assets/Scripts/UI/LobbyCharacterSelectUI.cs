// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;       // EquipItemRes 패킷 양식입니다.
using System;             // Serializable, StringComparison 도구입니다.
using System.Text;        // StringBuilder 로 문자열 할당을 최소화합니다.
using TMPro;              // TextMeshProUGUI 도구입니다.
using UnityEngine;        // 유니티의 기본 도구입니다.
using UnityEngine.UI;     // Button, Image 도구입니다.

// [28단계] 로비 좌측 [캐릭터] 버튼을 눌렀을 때 열리는 좌·우 분할형 캐릭터 & 스킨 선택 창입니다.
// 중앙 3D 원형 SF 단상 영역을 비워 두어 선택 즉시 3D 모델과 스킨 외형을 360도 돌려보며 미리보기할 수 있습니다.
// 가독성 기준: 모든 텍스트는 Bold 해제(FontStyles.Normal), 밝은 배경 위 텍스트는 짙은 회색(#263244) 또는 진한 외곽선으로 선명하게 표시합니다.
public class LobbyCharacterSelectUI : MonoBehaviour
{
    [Serializable]
    public sealed class CharacterCardView
    {
        public Button button;
        public Image cardBg;
        public Image accentBar;
        public Image selectedFrame;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI stateText;
        public GameObject lockBadge;
    }

    [Serializable]
    public sealed class SkinSlotView
    {
        public Button button;
        public Image slotBg;
        public Image swatchColor;
        public Image selectedFrame;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI stateText;
        public GameObject lockBadge;
    }

    // ===== Inspector 연결 슬롯 =====
    [Header("연동 컨트롤러")]
    [SerializeField] private LobbyHeroShowcaseController showcaseController; // 중앙 3D 단상 쇼케이스 컨트롤러입니다.
    [SerializeField] private LobbyUIManager lobbyUIManager;                  // 토스트 안내 및 상점 바로가기용 로비 UI 매니저입니다.
    [SerializeField] private LobbyShopUI shopUI;                             // [29단계] 잠긴 항목 클릭 시 상점 바로가기 연동용입니다.

    [Header("좌측 캐릭터 카드 6종")]
    [SerializeField] private CharacterCardView[] characterCards;

    [Header("우측 상세 정보 · 스킨 5종 · 장착 버튼")]
    [SerializeField] private TextMeshProUGUI detailNameText;
    [SerializeField] private TextMeshProUGUI detailRoleText;
    [SerializeField] private TextMeshProUGUI detailDescText;
    [SerializeField] private TextMeshProUGUI detailStatsText;
    [SerializeField] private SkinSlotView[] skinSlots;
    [SerializeField] private TextMeshProUGUI actionStatusText;
    [SerializeField] private Button equipButton;
    [SerializeField] private TextMeshProUGUI equipButtonLabel;
    [SerializeField] private Button closeButton;

    [Header("카드 / 슬롯 색상 (가독성 대비 강화)")]
    [SerializeField] private Color cardUnlockedBg = new Color(0.11f, 0.16f, 0.27f, 0.94f);
    [SerializeField] private Color cardLockedBg = new Color(0.08f, 0.11f, 0.18f, 0.86f);
    [SerializeField] private Color cardSelectedFrameColor = new Color(0.38f, 0.88f, 1.00f, 1f);
    [SerializeField] private Color cardEquippedFrameColor = new Color(1.00f, 0.84f, 0.34f, 1f);
    [SerializeField] private Color brightSlotDarkTextColor = new Color32(30, 41, 59, 255); // #1E293B (밝은 선택/장착 슬롯 위 고대비 짙은 회색)

    // ===== 내부 상태 =====
    private string previewCharacterId = HeroCustomizationCatalog.DefaultCharacterId;
    private string previewSkinId = HeroCustomizationCatalog.DefaultSkinId;
    private bool isSavingEquip = false;
    private readonly StringBuilder sb = new StringBuilder(160);

    // 밝은 선택/장착 슬롯에서는 어두운 외곽선을 끄고 #1E293B 짙은 글자로 또렷하게 표시하기 위한 캐시입니다. (GC 0)
    private Outline[] charNameOutlines;
    private Outline[] charStateOutlines;
    private Outline[] skinNameOutlines;
    private Outline[] skinStateOutlines;

    public bool IsOpen { get { return gameObject.activeSelf; } }

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (equipButton != null) equipButton.onClick.AddListener(OnEquipClicked);

        if (characterCards != null)
        {
            charNameOutlines = new Outline[characterCards.Length];
            charStateOutlines = new Outline[characterCards.Length];
            for (int i = 0; i < characterCards.Length; i++)
            {
                int index = i;
                if (characterCards[i] != null)
                {
                    if (characterCards[i].button != null)
                        characterCards[i].button.onClick.AddListener(() => SelectCharacterByIndex(index));
                    if (characterCards[i].nameText != null)
                        charNameOutlines[i] = characterCards[i].nameText.GetComponent<Outline>();
                    if (characterCards[i].stateText != null)
                        charStateOutlines[i] = characterCards[i].stateText.GetComponent<Outline>();
                }
            }
        }

        if (skinSlots != null)
        {
            skinNameOutlines = new Outline[skinSlots.Length];
            skinStateOutlines = new Outline[skinSlots.Length];
            for (int i = 0; i < skinSlots.Length; i++)
            {
                int index = i;
                if (skinSlots[i] != null)
                {
                    if (skinSlots[i].button != null)
                        skinSlots[i].button.onClick.AddListener(() => SelectSkinByIndex(index));
                    if (skinSlots[i].nameText != null)
                        skinNameOutlines[i] = skinSlots[i].nameText.GetComponent<Outline>();
                    if (skinSlots[i].stateText != null)
                        skinStateOutlines[i] = skinSlots[i].stateText.GetComponent<Outline>();
                }
            }
        }
    }

    // 캐릭터 & 스킨 선택 창을 열고 현재 장착 상태를 기준으로 UI 와 3D 단상을 동기화합니다.
    public void Open()
    {
        if (showcaseController == null) showcaseController = FindAnyObjectByType<LobbyHeroShowcaseController>();
        if (lobbyUIManager == null) lobbyUIManager = FindAnyObjectByType<LobbyUIManager>();

        NetworkManager nm = NetworkManager.Instance;
        if (nm != null && nm.PlayerProfile != null)
        {
            previewCharacterId = HeroCustomizationCatalog.FindCharacter(nm.PlayerProfile.EquippedCharacter).Id;
            previewSkinId = HeroCustomizationCatalog.FindSkin(nm.PlayerProfile.EquippedSkin).Id;
        }
        else
        {
            previewCharacterId = HeroCustomizationCatalog.DefaultCharacterId;
            previewSkinId = HeroCustomizationCatalog.DefaultSkinId;
        }

        isSavingEquip = false;
        gameObject.SetActive(true);
        if (showcaseController != null)
        {
            showcaseController.SetPreviewMode(true);
            showcaseController.ShowHero(previewCharacterId, previewSkinId);
        }

        SetActionStatus("중앙 영웅을 드래그해 360도 돌려보며 외형을 비교해 보세요.");
        RefreshAllViews();
    }

    // 선택 창을 닫고, 미장착 미리보기 상태였다면 실제 서버 장착 외형으로 단상을 원복합니다.
    public void Close()
    {
        isSavingEquip = false;
        gameObject.SetActive(false);
        if (showcaseController != null)
        {
            showcaseController.SetPreviewMode(false);
            showcaseController.SyncWithEquippedProfile();
        }
    }

    private void SelectCharacterByIndex(int index)
    {
        if (index < 0 || index >= HeroCustomizationCatalog.Characters.Length) return;
        previewCharacterId = HeroCustomizationCatalog.Characters[index].Id;
        if (showcaseController != null) showcaseController.ShowHero(previewCharacterId, previewSkinId);
        RefreshAllViews();
    }

    private void SelectSkinByIndex(int index)
    {
        if (index < 0 || index >= HeroCustomizationCatalog.Skins.Length) return;
        previewSkinId = HeroCustomizationCatalog.Skins[index].Id;
        if (showcaseController != null) showcaseController.ShowHero(previewCharacterId, previewSkinId);
        RefreshAllViews();
    }

    private void OnEquipClicked()
    {
        if (isSavingEquip) return;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || !nm.IsLoggedIn)
        {
            SetActionStatus("서버 로그인 후 장착 변경이 가능합니다.");
            AudioManager.Sfx(SfxType.UiError);
            return;
        }

        PlayerProfileData profile = nm.PlayerProfile;
        bool charUnlocked = IsItemUnlocked(profile, previewCharacterId);
        bool skinUnlocked = IsItemUnlocked(profile, previewSkinId);
        if (!charUnlocked || !skinUnlocked)
        {
            // [29단계] 잠긴 캐릭터/스킨 상태에서 버튼을 누르면 해당 상품이 선택된 상태로 상점을 즉시 엽니다.
            string lockedTargetId = !charUnlocked ? previewCharacterId : previewSkinId;
            if (lobbyUIManager != null)
            {
                lobbyUIManager.OpenShopForItem(lockedTargetId);
                return;
            }
            if (shopUI != null)
            {
                Close();
                shopUI.Open(HeroCustomizationCatalog.IsSkinId(lockedTargetId), lockedTargetId);
                return;
            }
            SetActionStatus("잠긴 캐릭터 또는 스킨은 상점에서 먼저 해금해야 합니다.");
            AudioManager.Sfx(SfxType.UiError);
            return;
        }

        if (IsAlreadyEquipped(profile, previewCharacterId, previewSkinId))
        {
            SetActionStatus("이미 장착 중인 캐릭터와 스킨입니다.");
            return;
        }

        isSavingEquip = true;
        if (equipButton != null) equipButton.interactable = false;
        if (equipButtonLabel != null) equipButtonLabel.text = "저장 중...";
        SetActionStatus("서버 DB 에 장착 정보를 저장하는 중...");

        nm.EquipLobbyItem(previewCharacterId, previewSkinId, OnEquipResponse);
    }

    private void OnEquipResponse(EquipItemRes res, string errorMsg)
    {
        isSavingEquip = false;
        if (!gameObject.activeInHierarchy) return;

        if (res == null || !res.Success)
        {
            string msg = !string.IsNullOrEmpty(errorMsg) ? errorMsg : "장착 변경에 실패했습니다.";
            SetActionStatus(msg);
            AudioManager.Sfx(SfxType.UiError);
            RefreshAllViews();
            return;
        }

        HeroCustomizationCatalog.CharacterDef cDef = HeroCustomizationCatalog.FindCharacter(previewCharacterId);
        HeroCustomizationCatalog.SkinDef sDef = HeroCustomizationCatalog.FindSkin(previewSkinId);
        sb.Clear();
        sb.Append(cDef.DisplayName).Append(" · ").Append(sDef.DisplayName).Append(" 장착 완료!");
        string doneMsg = sb.ToString();

        SetActionStatus(doneMsg);
        AudioManager.Sfx(SfxType.CardSelect);
        if (lobbyUIManager != null) lobbyUIManager.ShowToast(doneMsg);
        RefreshAllViews();
    }

    private void RefreshAllViews()
    {
        NetworkManager nm = NetworkManager.Instance;
        PlayerProfileData profile = nm != null ? nm.PlayerProfile : null;
        string equippedChar = profile != null ? profile.EquippedCharacter : HeroCustomizationCatalog.DefaultCharacterId;
        string equippedSkin = profile != null ? profile.EquippedSkin : HeroCustomizationCatalog.DefaultSkinId;

        // 1) 좌측 캐릭터 카드 6종 갱신
        if (characterCards != null)
        {
            for (int i = 0; i < characterCards.Length && i < HeroCustomizationCatalog.Characters.Length; i++)
            {
                CharacterCardView card = characterCards[i];
                if (card == null) continue;
                HeroCustomizationCatalog.CharacterDef def = HeroCustomizationCatalog.Characters[i];

                bool unlocked = IsItemUnlocked(profile, def.Id);
                bool isEquipped = string.Equals(equippedChar, def.Id, StringComparison.Ordinal);
                bool isSelected = string.Equals(previewCharacterId, def.Id, StringComparison.Ordinal);
                bool isBrightHighlight = isSelected || isEquipped;

                if (card.cardBg != null) card.cardBg.color = unlocked ? cardUnlockedBg : cardLockedBg;
                if (card.accentBar != null) card.accentBar.color = unlocked ? def.AccentColor : new Color(0.36f, 0.42f, 0.52f, 0.7f);
                if (card.lockBadge != null) card.lockBadge.SetActive(!unlocked);

                if (card.selectedFrame != null)
                {
                    card.selectedFrame.gameObject.SetActive(isBrightHighlight);
                    card.selectedFrame.color = isSelected ? cardSelectedFrameColor : cardEquippedFrameColor;
                }

                if (card.nameText != null)
                {
                    card.nameText.text = def.DisplayName;
                    card.nameText.color = isBrightHighlight
                        ? brightSlotDarkTextColor
                        : (unlocked ? new Color(0.95f, 0.97f, 1.00f, 1f) : new Color(0.68f, 0.74f, 0.82f, 1f));
                }
                if (charNameOutlines != null && i < charNameOutlines.Length && charNameOutlines[i] != null)
                {
                    charNameOutlines[i].enabled = !isBrightHighlight;
                }

                if (card.stateText != null)
                {
                    if (isEquipped) card.stateText.text = "장착 중";
                    else if (unlocked) card.stateText.text = "보유 중";
                    else card.stateText.text = "잠금";

                    if (isBrightHighlight)
                    {
                        card.stateText.color = brightSlotDarkTextColor;
                    }
                    else if (unlocked)
                    {
                        card.stateText.color = new Color(0.56f, 0.92f, 1.00f, 1f);
                    }
                    else
                    {
                        card.stateText.color = new Color(0.70f, 0.75f, 0.82f, 0.9f);
                    }
                }
                if (charStateOutlines != null && i < charStateOutlines.Length && charStateOutlines[i] != null)
                {
                    charStateOutlines[i].enabled = !isBrightHighlight;
                }
            }
        }

        // 2) 우측 선택 캐릭터 상세 정보 갱신
        HeroCustomizationCatalog.CharacterDef selChar = HeroCustomizationCatalog.FindCharacter(previewCharacterId);
        HeroCustomizationCatalog.SkinDef selSkin = HeroCustomizationCatalog.FindSkin(previewSkinId);
        if (detailNameText != null) detailNameText.text = selChar.DisplayName;
        if (detailRoleText != null)
        {
            sb.Clear();
            sb.Append(selChar.RoleTitle).Append("  |  스킨: ").Append(selSkin.DisplayName);
            detailRoleText.text = sb.ToString();
        }
        if (detailDescText != null) detailDescText.text = selChar.Description;
        if (detailStatsText != null)
        {
            sb.Clear();
            sb.Append("체력 ").Append(selChar.BaseHp)
              .Append("   ·   이동 속도 ").Append(selChar.MoveSpeed.ToString("0.0"))
              .Append("m/s\n전용 무장: ").Append(selChar.WeaponName);
            detailStatsText.text = sb.ToString();
        }

        // 3) 우측 스킨 슬롯 5종 갱신
        if (skinSlots != null)
        {
            for (int i = 0; i < skinSlots.Length && i < HeroCustomizationCatalog.Skins.Length; i++)
            {
                SkinSlotView slot = skinSlots[i];
                if (slot == null) continue;
                HeroCustomizationCatalog.SkinDef sDef = HeroCustomizationCatalog.Skins[i];

                bool unlocked = IsItemUnlocked(profile, sDef.Id);
                bool isEquipped = string.Equals(equippedSkin, sDef.Id, StringComparison.Ordinal);
                bool isSelected = string.Equals(previewSkinId, sDef.Id, StringComparison.Ordinal);
                bool isBrightHighlight = isSelected || isEquipped;

                if (slot.slotBg != null) slot.slotBg.color = unlocked ? cardUnlockedBg : cardLockedBg;
                if (slot.swatchColor != null) slot.swatchColor.color = sDef.SwatchColor;
                if (slot.lockBadge != null) slot.lockBadge.SetActive(!unlocked);
                if (slot.selectedFrame != null)
                {
                    slot.selectedFrame.gameObject.SetActive(isBrightHighlight);
                    slot.selectedFrame.color = isSelected ? cardSelectedFrameColor : cardEquippedFrameColor;
                }
                if (slot.nameText != null)
                {
                    slot.nameText.text = sDef.DisplayName;
                    // 밝은 하늘색(선택) · 골드(장착) 슬롯 위 텍스트는 짙은 회색(#1E293B)으로 선명하게 표시합니다.
                    slot.nameText.color = isBrightHighlight
                        ? brightSlotDarkTextColor
                        : (unlocked ? new Color(0.95f, 0.97f, 1.00f, 1f) : new Color(0.68f, 0.74f, 0.82f, 1f));
                }
                if (skinNameOutlines != null && i < skinNameOutlines.Length && skinNameOutlines[i] != null)
                {
                    skinNameOutlines[i].enabled = !isBrightHighlight;
                }
                if (slot.stateText != null)
                {
                    if (isEquipped) slot.stateText.text = "장착";
                    else if (unlocked) slot.stateText.text = "보유";
                    else slot.stateText.text = "잠금";

                    if (isBrightHighlight)
                    {
                        slot.stateText.color = brightSlotDarkTextColor;
                    }
                    else if (unlocked)
                    {
                        slot.stateText.color = new Color(0.56f, 0.92f, 1f, 1f);
                    }
                    else
                    {
                        slot.stateText.color = new Color(0.70f, 0.75f, 0.82f, 0.9f);
                    }
                }
                if (skinStateOutlines != null && i < skinStateOutlines.Length && skinStateOutlines[i] != null)
                {
                    skinStateOutlines[i].enabled = !isBrightHighlight;
                }
            }
        }

        // 4) 하단 [장착하기] / [상점에서 해금] 버튼 상태 갱신
        bool selCharUnlocked = IsItemUnlocked(profile, previewCharacterId);
        bool selSkinUnlocked = IsItemUnlocked(profile, previewSkinId);
        bool bothUnlocked = selCharUnlocked && selSkinUnlocked;
        bool alreadyEquipped = IsAlreadyEquipped(profile, previewCharacterId, previewSkinId);
        bool canJumpToShop = !bothUnlocked && (lobbyUIManager != null || shopUI != null);

        if (equipButton != null)
        {
            equipButton.interactable = !isSavingEquip && (canJumpToShop || (bothUnlocked && !alreadyEquipped));
        }
        if (equipButtonLabel != null && !isSavingEquip)
        {
            if (!bothUnlocked) equipButtonLabel.text = canJumpToShop ? "상점에서 해금하기" : "상점에서 해금";
            else if (alreadyEquipped) equipButtonLabel.text = "장착 중";
            else equipButtonLabel.text = "장착하기";
        }
    }

    private static bool IsItemUnlocked(PlayerProfileData profile, string itemId)
    {
        if (profile != null) return profile.HasUnlocked(itemId);
        return string.Equals(itemId, HeroCustomizationCatalog.DefaultCharacterId, StringComparison.Ordinal)
            || string.Equals(itemId, HeroCustomizationCatalog.StarterCharacterId2, StringComparison.Ordinal)
            || string.Equals(itemId, HeroCustomizationCatalog.DefaultSkinId, StringComparison.Ordinal)
            || string.Equals(itemId, HeroCustomizationCatalog.StarterSkinId2, StringComparison.Ordinal);
    }

    private static bool IsAlreadyEquipped(PlayerProfileData profile, string charId, string skinId)
    {
        if (profile == null) return false;
        return string.Equals(profile.EquippedCharacter, charId, StringComparison.Ordinal)
            && string.Equals(profile.EquippedSkin, skinId, StringComparison.Ordinal);
    }

    private void SetActionStatus(string msg)
    {
        if (actionStatusText != null) actionStatusText.text = msg;
    }
}
