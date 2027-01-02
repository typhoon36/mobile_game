// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using GameProtocol;       // PurchaseItemRes, EquipItemRes 패킷 양식입니다.
using System;             // Serializable, StringComparison 도구입니다.
using System.Text;        // StringBuilder 로 문자열 할당을 최소화합니다.
using TMPro;              // TextMeshProUGUI 도구입니다.
using UnityEngine;        // 유니티의 기본 도구입니다.
using UnityEngine.UI;     // Button, Image, Outline 도구입니다.

// [29단계] 로비 좌측 [상점] 버튼을 눌렀을 때 열리는 좌·우 분할형 상점 UI 입니다.
// - 상단 [캐릭터] / [스킨] 2탭 + 고정 6칸 상품 카드 그리드를 재사용합니다. (Zero-GC)
// - 상품 선택 시 기존 LobbyHeroShowcaseController 의 3D 모델·피부 보호 스킨 텍스처 캐시를 재사용해 중앙 단상에서 360도 미리보기합니다.
// - 2단계 인라인 구매 확인([구매하기] -> [구매 확정]/[취소]) 및 구매 직후 원클릭 [바로 장착하기]를 지원합니다.
// - 가독성 규칙: 모든 텍스트는 Bold 해제(FontStyles.Normal), 밝은 슬롯·버튼 위 텍스트는 짙은 회색(#1E293B), 어두운 패널 위 텍스트는 진한 외곽선(#0B1222)을 적용합니다.
public class LobbyShopUI : MonoBehaviour
{
    [Serializable]
    public sealed class ShopCardView
    {
        public GameObject root;
        public Button button;
        public Image cardBg;
        public Image accentBar;
        public Image iconOrSwatch;
        public Image selectedFrame;
        public TextMeshProUGUI nameText;
        public TextMeshProUGUI priceText;
        public GameObject ownedBadge;
    }

    // ===== Inspector 연결 슬롯 =====
    [Header("연동 컨트롤러")]
    [SerializeField] private LobbyHeroShowcaseController showcaseController; // 중앙 3D 단상 쇼케이스 (캐시 재사용)
    [SerializeField] private LobbyUIManager lobbyUIManager;                  // 토스트 안내용 로비 UI 매니저

    [Header("좌측 상점 진열장 (탭 · 보유 재화 · 6칸 카드 그리드)")]
    [SerializeField] private Button characterTabButton;
    [SerializeField] private Image characterTabBg;
    [SerializeField] private TextMeshProUGUI characterTabLabel;
    [SerializeField] private Button skinTabButton;
    [SerializeField] private Image skinTabBg;
    [SerializeField] private TextMeshProUGUI skinTabLabel;
    [SerializeField] private TextMeshProUGUI balanceSummaryText;
    [SerializeField] private ShopCardView[] productCards;

    [Header("우측 상품 상세 · 구매 확인 · 바로 장착 패널")]
    [SerializeField] private TextMeshProUGUI detailNameText;
    [SerializeField] private TextMeshProUGUI detailCategoryText;
    [SerializeField] private TextMeshProUGUI detailDescText;
    [SerializeField] private TextMeshProUGUI detailPriceText;
    [SerializeField] private TextMeshProUGUI actionStatusText;
    [SerializeField] private Button primaryActionButton;
    [SerializeField] private TextMeshProUGUI primaryActionLabel;
    [SerializeField] private GameObject confirmBarRoot;
    [SerializeField] private TextMeshProUGUI confirmPromptText;
    [SerializeField] private Button confirmBuyButton;
    [SerializeField] private Button cancelBuyButton;
    [SerializeField] private Button closeButton;

    [Header("슬롯 및 텍스트 색상 (가독성 대비 강화)")]
    [SerializeField] private Color activeTabColor = new Color(0.38f, 0.88f, 1.00f, 1f);
    [SerializeField] private Color inactiveTabColor = new Color(0.13f, 0.19f, 0.32f, 0.94f);
    [SerializeField] private Color cardUnownedBg = new Color(0.11f, 0.16f, 0.27f, 0.94f);
    [SerializeField] private Color cardOwnedBg = new Color(0.08f, 0.14f, 0.22f, 0.88f);
    [SerializeField] private Color cardSelectedFrameColor = new Color(0.38f, 0.88f, 1.00f, 1f);
    [SerializeField] private Color brightSlotDarkTextColor = new Color32(30, 41, 59, 255); // #1E293B

    // ===== 내부 상태 =====
    private bool showingSkinsTab = false;
    private int selectedIndex = 0;
    private bool isBusy = false;
    private bool waitingConfirm = false;
    private NetworkManager subscribedNm;
    private readonly StringBuilder sb = new StringBuilder(160);

    // Outline 캐시 (Awake 시 1회 조회 → 런타임 GetComponent 0회)
    private Outline charTabOutline;
    private Outline skinTabOutline;
    private Outline[] cardNameOutlines;
    private Outline[] cardPriceOutlines;

    public bool IsOpen { get { return gameObject.activeSelf; } }

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (characterTabButton != null) characterTabButton.onClick.AddListener(() => SwitchTab(false, 0));
        if (skinTabButton != null) skinTabButton.onClick.AddListener(() => SwitchTab(true, 0));
        if (primaryActionButton != null) primaryActionButton.onClick.AddListener(OnPrimaryActionClicked);
        if (confirmBuyButton != null) confirmBuyButton.onClick.AddListener(OnConfirmBuyClicked);
        if (cancelBuyButton != null) cancelBuyButton.onClick.AddListener(CancelConfirm);

        if (characterTabLabel != null) charTabOutline = characterTabLabel.GetComponent<Outline>();
        if (skinTabLabel != null) skinTabOutline = skinTabLabel.GetComponent<Outline>();

        if (productCards != null)
        {
            cardNameOutlines = new Outline[productCards.Length];
            cardPriceOutlines = new Outline[productCards.Length];
            for (int i = 0; i < productCards.Length; i++)
            {
                int idx = i;
                if (productCards[i] != null)
                {
                    if (productCards[i].button != null)
                        productCards[i].button.onClick.AddListener(() => SelectCard(idx));
                    if (productCards[i].nameText != null)
                        cardNameOutlines[i] = productCards[i].nameText.GetComponent<Outline>();
                    if (productCards[i].priceText != null)
                        cardPriceOutlines[i] = productCards[i].priceText.GetComponent<Outline>();
                }
            }
        }

        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);
    }

    private void OnEnable() { EnsureSubscribed(); }
    private void OnDisable() { Unsubscribe(); }
    private void OnDestroy() { Unsubscribe(); }

    private void EnsureSubscribed()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || subscribedNm == nm) return;
        Unsubscribe();
        subscribedNm = nm;
        subscribedNm.OnProfileUpdated += HandleProfileUpdated;
    }

    private void Unsubscribe()
    {
        if (subscribedNm != null)
        {
            subscribedNm.OnProfileUpdated -= HandleProfileUpdated;
            subscribedNm = null;
        }
    }

    private void HandleProfileUpdated(PlayerProfileData profile)
    {
        if (gameObject.activeInHierarchy)
        {
            RefreshAllViews();
        }
    }

    // 상점 UI 를 엽니다. preselectItemId 를 넘기면 해당 탭·상품으로 바로 포커스합니다.
    public void Open(bool openSkinsTab = false, string preselectItemId = null)
    {
        if (showcaseController == null) showcaseController = FindAnyObjectByType<LobbyHeroShowcaseController>();
        if (lobbyUIManager == null) lobbyUIManager = FindAnyObjectByType<LobbyUIManager>();

        isBusy = false;
        waitingConfirm = false;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);

        if (!string.IsNullOrEmpty(preselectItemId))
        {
            if (HeroCustomizationCatalog.IsSkinId(preselectItemId))
            {
                showingSkinsTab = true;
                selectedIndex = HeroCustomizationCatalog.GetSkinIndex(preselectItemId);
            }
            else if (HeroCustomizationCatalog.IsCharacterId(preselectItemId))
            {
                showingSkinsTab = false;
                selectedIndex = HeroCustomizationCatalog.GetCharacterIndex(preselectItemId);
            }
            else
            {
                showingSkinsTab = openSkinsTab;
                selectedIndex = FindFirstUnownedIndex(showingSkinsTab);
            }
        }
        else
        {
            showingSkinsTab = openSkinsTab;
            selectedIndex = FindFirstUnownedIndex(showingSkinsTab);
        }

        gameObject.SetActive(true);
        EnsureSubscribed();

        if (showcaseController != null) showcaseController.SetPreviewMode(true);
        UpdateShowcasePreview();
        SetStatus("상품을 선택해 중앙 3D 단상에서 미리보고 코인·보석으로 해금하세요.");
        RefreshAllViews();
    }

    // 상점을 닫고 미장착 미리보기 상태였던 3D 단상을 실제 장착 외형으로 원복합니다.
    public void Close()
    {
        isBusy = false;
        waitingConfirm = false;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);
        gameObject.SetActive(false);

        if (showcaseController != null)
        {
            showcaseController.SetPreviewMode(false);
            showcaseController.SyncWithEquippedProfile();
        }
    }

    private void SwitchTab(bool skinsTab, int defaultIndex)
    {
        if (isBusy) return;
        showingSkinsTab = skinsTab;
        selectedIndex = defaultIndex >= 0 ? defaultIndex : FindFirstUnownedIndex(skinsTab);
        waitingConfirm = false;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);
        UpdateShowcasePreview();
        RefreshAllViews();
    }

    private void SelectCard(int index)
    {
        if (isBusy) return;
        int maxCount = showingSkinsTab ? HeroCustomizationCatalog.Skins.Length : HeroCustomizationCatalog.Characters.Length;
        if (index < 0 || index >= maxCount) return;

        selectedIndex = index;
        waitingConfirm = false;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);
        UpdateShowcasePreview();
        RefreshAllViews();
    }

    private void UpdateShowcasePreview()
    {
        if (showcaseController == null) return;
        NetworkManager nm = NetworkManager.Instance;
        string eqChar = (nm != null && nm.PlayerProfile != null) ? nm.PlayerProfile.EquippedCharacter : HeroCustomizationCatalog.DefaultCharacterId;
        string eqSkin = (nm != null && nm.PlayerProfile != null) ? nm.PlayerProfile.EquippedSkin : HeroCustomizationCatalog.DefaultSkinId;

        if (!showingSkinsTab)
        {
            int idx = Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Characters.Length - 1);
            showcaseController.ShowHero(HeroCustomizationCatalog.Characters[idx].Id, eqSkin);
        }
        else
        {
            int idx = Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Skins.Length - 1);
            showcaseController.ShowHero(eqChar, HeroCustomizationCatalog.Skins[idx].Id);
        }
    }

    private void OnPrimaryActionClicked()
    {
        if (isBusy) return;

        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || !nm.IsLoggedIn)
        {
            SetStatus("서버 로그인 후 상점을 이용할 수 있습니다.");
            AudioManager.Sfx(SfxType.UiError);
            return;
        }

        PlayerProfileData profile = nm.PlayerProfile;
        string itemId = GetSelectedItemId();
        string displayName = GetSelectedDisplayName();
        ShopCurrency currency = GetSelectedCurrency();
        long price = GetSelectedPrice();
        bool owned = profile != null && profile.HasUnlocked(itemId);

        // 이미 보유 중인 경우 → 원클릭 [바로 장착하기]
        if (owned)
        {
            if (IsSelectedEquipped(profile))
            {
                SetStatus("이미 장착 중인 아이템입니다.");
                return;
            }
            RequestImmediateEquip(nm, itemId, displayName);
            return;
        }

        // 미보유 유료 상품 → 잔액 부족 사전 안내
        long myBalance = currency == ShopCurrency.Gems
            ? (profile != null ? profile.Gems : 0)
            : (profile != null ? profile.Coins : 0);

        if (myBalance < price)
        {
            sb.Clear();
            sb.Append(currency == ShopCurrency.Gems ? "보석이 부족합니다. (필요: " : "코인이 부족합니다. (필요: ")
              .Append(price.ToString("N0"))
              .Append(", 보유: ").Append(myBalance.ToString("N0")).Append(')');
            SetStatus(sb.ToString());
            AudioManager.Sfx(SfxType.UiError);
            return;
        }

        // 실수 구매 방지를 위해 인라인 구매 확인 바를 표시합니다.
        waitingConfirm = true;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(true);
        if (confirmPromptText != null)
        {
            sb.Clear();
            sb.Append(displayName).Append(" (").Append(HeroCustomizationCatalog.FormatPriceLabel(currency, price)).Append(") 구매할까요?");
            confirmPromptText.text = sb.ToString();
        }
        RefreshAllViews();
    }

    private void CancelConfirm()
    {
        if (isBusy) return;
        waitingConfirm = false;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);
        RefreshAllViews();
    }

    private void OnConfirmBuyClicked()
    {
        if (isBusy) return;
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null || !nm.IsLoggedIn)
        {
            CancelConfirm();
            return;
        }

        string itemId = GetSelectedItemId();
        isBusy = true;
        waitingConfirm = false;
        if (confirmBarRoot != null) confirmBarRoot.SetActive(false);
        if (primaryActionButton != null) primaryActionButton.interactable = false;
        if (primaryActionLabel != null) primaryActionLabel.text = "구매 처리 중...";
        SetStatus("서버 트랜잭션으로 안전하게 구매를 처리하는 중...");

        nm.PurchaseLobbyItem(itemId, OnPurchaseResponse);
    }

    private void OnPurchaseResponse(PurchaseItemRes res, string errorMsg)
    {
        isBusy = false;
        if (!gameObject.activeInHierarchy) return;

        if (res == null || !res.Success)
        {
            string msg = !string.IsNullOrEmpty(errorMsg) ? errorMsg : "구매에 실패했습니다.";
            SetStatus(msg);
            AudioManager.Sfx(SfxType.UiError);
            RefreshAllViews();
            return;
        }

        string okMsg = !string.IsNullOrEmpty(res.Message) ? res.Message : "구매가 완료되었습니다!";
        SetStatus(okMsg + " [바로 장착하기]로 즉시 적용할 수 있습니다.");
        AudioManager.Sfx(SfxType.LoginSuccess);
        if (lobbyUIManager != null) lobbyUIManager.ShowToast(okMsg);
        RefreshAllViews();
    }

    private void RequestImmediateEquip(NetworkManager nm, string itemId, string displayName)
    {
        isBusy = true;
        if (primaryActionButton != null) primaryActionButton.interactable = false;
        if (primaryActionLabel != null) primaryActionLabel.text = "장착 중...";
        SetStatus(displayName + " 장착 정보를 서버에 저장하는 중...");

        string charId = showingSkinsTab ? "" : itemId;
        string skinId = showingSkinsTab ? itemId : "";
        nm.EquipLobbyItem(charId, skinId, (res, err) =>
        {
            isBusy = false;
            if (!gameObject.activeInHierarchy) return;
            if (res == null || !res.Success)
            {
                SetStatus(!string.IsNullOrEmpty(err) ? err : "장착에 실패했습니다.");
                AudioManager.Sfx(SfxType.UiError);
                RefreshAllViews();
                return;
            }
            string msg = displayName + " 장착 완료!";
            SetStatus(msg);
            AudioManager.Sfx(SfxType.CardSelect);
            if (lobbyUIManager != null) lobbyUIManager.ShowToast(msg);
            UpdateShowcasePreview();
            RefreshAllViews();
        });
    }

    private void RefreshAllViews()
    {
        NetworkManager nm = NetworkManager.Instance;
        PlayerProfileData profile = nm != null ? nm.PlayerProfile : null;
        long myCoins = profile != null ? profile.Coins : 0;
        long myGems = profile != null ? profile.Gems : 0;

        // 1) 탭 활성 색상 및 #1E293B 고대비 텍스트 갱신
        if (characterTabBg != null) characterTabBg.color = !showingSkinsTab ? activeTabColor : inactiveTabColor;
        if (skinTabBg != null) skinTabBg.color = showingSkinsTab ? activeTabColor : inactiveTabColor;
        if (characterTabLabel != null) characterTabLabel.color = !showingSkinsTab ? brightSlotDarkTextColor : new Color(0.90f, 0.94f, 1f, 1f);
        if (skinTabLabel != null) skinTabLabel.color = showingSkinsTab ? brightSlotDarkTextColor : new Color(0.90f, 0.94f, 1f, 1f);
        if (charTabOutline != null) charTabOutline.enabled = showingSkinsTab;
        if (skinTabOutline != null) skinTabOutline.enabled = !showingSkinsTab;

        // 2) 보유 재화 요약 갱신
        if (balanceSummaryText != null)
        {
            sb.Clear();
            sb.Append("보유 코인: ").Append(myCoins.ToString("N0"))
              .Append("   ·   보유 보석: ").Append(myGems.ToString("N0"));
            balanceSummaryText.text = sb.ToString();
        }

        // 3) 좌측 상품 카드 6칸 갱신
        int itemCount = showingSkinsTab ? HeroCustomizationCatalog.Skins.Length : HeroCustomizationCatalog.Characters.Length;
        if (productCards != null)
        {
            for (int i = 0; i < productCards.Length; i++)
            {
                ShopCardView card = productCards[i];
                if (card == null) continue;

                if (i >= itemCount)
                {
                    if (card.root != null) card.root.SetActive(false);
                    continue;
                }
                if (card.root != null) card.root.SetActive(true);

                string itemId;
                string itemName;
                Color accentColor;
                ShopCurrency currency;
                long price;

                if (!showingSkinsTab)
                {
                    HeroCustomizationCatalog.CharacterDef c = HeroCustomizationCatalog.Characters[i];
                    itemId = c.Id;
                    itemName = c.DisplayName;
                    accentColor = c.AccentColor;
                    currency = c.Currency;
                    price = c.Price;
                }
                else
                {
                    HeroCustomizationCatalog.SkinDef s = HeroCustomizationCatalog.Skins[i];
                    itemId = s.Id;
                    itemName = s.DisplayName;
                    accentColor = s.SwatchColor;
                    currency = s.Currency;
                    price = s.Price;
                }

                bool owned = profile != null && profile.HasUnlocked(itemId);
                bool isSelected = i == selectedIndex;

                if (card.cardBg != null) card.cardBg.color = owned ? cardOwnedBg : cardUnownedBg;
                if (card.accentBar != null) card.accentBar.color = accentColor;
                if (card.iconOrSwatch != null) card.iconOrSwatch.color = accentColor;
                if (card.ownedBadge != null) card.ownedBadge.SetActive(owned);

                if (card.selectedFrame != null)
                {
                    card.selectedFrame.gameObject.SetActive(isSelected);
                    card.selectedFrame.color = cardSelectedFrameColor;
                }

                if (card.nameText != null)
                {
                    card.nameText.text = itemName;
                    card.nameText.color = isSelected ? brightSlotDarkTextColor : new Color(0.95f, 0.97f, 1f, 1f);
                }
                if (cardNameOutlines != null && i < cardNameOutlines.Length && cardNameOutlines[i] != null)
                {
                    cardNameOutlines[i].enabled = !isSelected;
                }

                if (card.priceText != null)
                {
                    if (owned)
                    {
                        card.priceText.text = "보유 완료";
                        card.priceText.color = isSelected ? brightSlotDarkTextColor : new Color(0.56f, 0.94f, 0.78f, 1f);
                    }
                    else
                    {
                        card.priceText.text = HeroCustomizationCatalog.FormatPriceLabel(currency, price);
                        if (isSelected)
                        {
                            card.priceText.color = brightSlotDarkTextColor;
                        }
                        else if (currency == ShopCurrency.Gems)
                        {
                            card.priceText.color = new Color(0.48f, 0.98f, 0.90f, 1f);
                        }
                        else
                        {
                            card.priceText.color = new Color(1.00f, 0.88f, 0.44f, 1f);
                        }
                    }
                }
                if (cardPriceOutlines != null && i < cardPriceOutlines.Length && cardPriceOutlines[i] != null)
                {
                    cardPriceOutlines[i].enabled = !isSelected;
                }
            }
        }

        // 4) 우측 상세 패널 및 주 버튼 상태 갱신
        string selId = GetSelectedItemId();
        string selName = GetSelectedDisplayName();
        ShopCurrency selCur = GetSelectedCurrency();
        long selPrice = GetSelectedPrice();
        bool selOwned = profile != null && profile.HasUnlocked(selId);
        bool selEquipped = IsSelectedEquipped(profile);

        if (detailNameText != null) detailNameText.text = selName;
        if (!showingSkinsTab)
        {
            HeroCustomizationCatalog.CharacterDef c = HeroCustomizationCatalog.Characters[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Characters.Length - 1)];
            if (detailCategoryText != null) detailCategoryText.text = "영웅 캐릭터  |  " + c.RoleTitle;
            if (detailDescText != null) detailDescText.text = c.Description + "\n전용 무장: " + c.WeaponName;
        }
        else
        {
            if (detailCategoryText != null) detailCategoryText.text = "전용 스킨  |  모든 영웅 공용 적용";
            if (detailDescText != null) detailDescText.text = "피부·수염은 원본을 유지하고 갑옷·의상·모자만 스타일리시하게 염색되는 아레나 스킨입니다.";
        }

        if (detailPriceText != null)
        {
            if (selOwned)
            {
                detailPriceText.text = selEquipped ? "보유 완료 · 현재 장착 중" : "보유 완료 · 즉시 장착 가능";
            }
            else
            {
                long bal = selCur == ShopCurrency.Gems ? myGems : myCoins;
                sb.Clear();
                sb.Append("가격: ").Append(HeroCustomizationCatalog.FormatPriceLabel(selCur, selPrice))
                  .Append("   (보유: ").Append(bal.ToString("N0")).Append(')');
                detailPriceText.text = sb.ToString();
            }
        }

        if (primaryActionButton != null)
        {
            primaryActionButton.interactable = !isBusy && !waitingConfirm && !(selOwned && selEquipped);
        }
        if (primaryActionLabel != null && !isBusy)
        {
            if (selOwned)
            {
                primaryActionLabel.text = selEquipped ? "장착 중" : "바로 장착하기";
            }
            else
            {
                primaryActionLabel.text = HeroCustomizationCatalog.FormatPriceLabel(selCur, selPrice) + " 구매";
            }
        }
    }

    private int FindFirstUnownedIndex(bool skinsTab)
    {
        NetworkManager nm = NetworkManager.Instance;
        PlayerProfileData profile = nm != null ? nm.PlayerProfile : null;
        if (profile == null) return 0;

        if (!skinsTab)
        {
            for (int i = 0; i < HeroCustomizationCatalog.Characters.Length; i++)
            {
                if (!profile.HasUnlocked(HeroCustomizationCatalog.Characters[i].Id)) return i;
            }
        }
        else
        {
            for (int i = 0; i < HeroCustomizationCatalog.Skins.Length; i++)
            {
                if (!profile.HasUnlocked(HeroCustomizationCatalog.Skins[i].Id)) return i;
            }
        }
        return 0;
    }

    private string GetSelectedItemId()
    {
        if (!showingSkinsTab)
            return HeroCustomizationCatalog.Characters[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Characters.Length - 1)].Id;
        return HeroCustomizationCatalog.Skins[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Skins.Length - 1)].Id;
    }

    private string GetSelectedDisplayName()
    {
        if (!showingSkinsTab)
            return HeroCustomizationCatalog.Characters[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Characters.Length - 1)].DisplayName;
        return HeroCustomizationCatalog.Skins[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Skins.Length - 1)].DisplayName;
    }

    private ShopCurrency GetSelectedCurrency()
    {
        if (!showingSkinsTab)
            return HeroCustomizationCatalog.Characters[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Characters.Length - 1)].Currency;
        return HeroCustomizationCatalog.Skins[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Skins.Length - 1)].Currency;
    }

    private long GetSelectedPrice()
    {
        if (!showingSkinsTab)
            return HeroCustomizationCatalog.Characters[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Characters.Length - 1)].Price;
        return HeroCustomizationCatalog.Skins[Mathf.Clamp(selectedIndex, 0, HeroCustomizationCatalog.Skins.Length - 1)].Price;
    }

    private bool IsSelectedEquipped(PlayerProfileData profile)
    {
        if (profile == null) return false;
        string id = GetSelectedItemId();
        return !showingSkinsTab
            ? string.Equals(profile.EquippedCharacter, id, StringComparison.Ordinal)
            : string.Equals(profile.EquippedSkin, id, StringComparison.Ordinal);
    }

    private void SetStatus(string msg)
    {
        if (actionStatusText != null) actionStatusText.text = msg;
    }
}
