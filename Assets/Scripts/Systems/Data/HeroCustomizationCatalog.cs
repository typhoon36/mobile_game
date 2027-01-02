// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;      // StringComparison 도구입니다.
using UnityEngine; // Color 도구입니다.

// [29단계] 상점 상품의 결제 재화 종류입니다. (서버 shopCatalog 와 100% 일치)
public enum ShopCurrency
{
    Free = 0,
    Coins = 1,
    Gems = 2
}

// [28·29단계] 서버 화이트리스트·가격표(main.go)와 100% 동기화된 캐릭터 6종 · 스킨 5종 정적 카탈로그입니다.
// 28단계(캐릭터/스킨 선택 및 3D 미리보기)와 29단계(상점 구매)에서 공용으로 사용하며 조회 시 GC 할당이 0 B 입니다.
public static class HeroCustomizationCatalog
{
    // 기본 무료 지급(스타터) 캐릭터·스킨 ID 상수입니다.
    public const string DefaultCharacterId = "char_default";
    public const string StarterCharacterId2 = "char_knight";
    public const string DefaultSkinId = "skin_default";
    public const string StarterSkinId2 = "skin_cyber_cyan";

    // 캐릭터 1종 메타데이터입니다.
    public sealed class CharacterDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string RoleTitle;
        public readonly string Description;
        public readonly int BaseHp;
        public readonly float MoveSpeed;
        public readonly string WeaponName;
        public readonly Color AccentColor;
        public readonly ShopCurrency Currency;
        public readonly long Price;
        public readonly string UnlockHint;

        public CharacterDef(
            string id, string displayName, string roleTitle, string description,
            int baseHp, float moveSpeed, string weaponName, Color accentColor,
            ShopCurrency currency, long price, string unlockHint)
        {
            Id = id;
            DisplayName = displayName;
            RoleTitle = roleTitle;
            Description = description;
            BaseHp = baseHp;
            MoveSpeed = moveSpeed;
            WeaponName = weaponName;
            AccentColor = accentColor;
            Currency = currency;
            Price = price;
            UnlockHint = unlockHint;
        }
    }

    // 스킨 1종 메타데이터입니다. (피부 보호 캐싱 텍스처 + MaterialPropertyBlock 적용)
    public sealed class SkinDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly bool UseOriginalMaterial;
        public readonly Color BaseTint;
        public readonly Color EmissionColor;
        public readonly Color SwatchColor;
        public readonly ShopCurrency Currency;
        public readonly long Price;
        public readonly string UnlockHint;

        public SkinDef(
            string id, string displayName, bool useOriginalMaterial,
            Color baseTint, Color emissionColor, Color swatchColor,
            ShopCurrency currency, long price, string unlockHint)
        {
            Id = id;
            DisplayName = displayName;
            UseOriginalMaterial = useOriginalMaterial;
            BaseTint = baseTint;
            EmissionColor = emissionColor;
            SwatchColor = swatchColor;
            Currency = currency;
            Price = price;
            UnlockHint = unlockHint;
        }
    }

    // ===== 캐릭터 6종 목록 (KayKit Adventurers 6종 모델 대응 · 서버 shopCatalog 가격 100% 일치) =====
    public static readonly CharacterDef[] Characters = new CharacterDef[]
    {
        new CharacterDef(
            "char_default",
            "스타 바바리안",
            "밸런스 돌격형",
            "안정적인 기동력과 범용 블래스터로 어떤 페이즈에서도 활약하는 아레나 대표 영웅입니다.",
            100, 5.0f, "SF 블래스터 Mk.II",
            new Color(0.24f, 0.78f, 1.00f, 1f),
            ShopCurrency.Free, 0, "기본 해금"
        ),
        new CharacterDef(
            "char_knight",
            "뱅가드 나이트",
            "중갑 전선형",
            "견고한 우주 장갑과 안정적인 사격 자세로 중앙 보스전을 주도하는 전위 수호자입니다.",
            100, 5.0f, "SF 블래스터 Mk.I",
            new Color(0.45f, 0.86f, 0.64f, 1f),
            ShopCurrency.Free, 0, "기본 해금"
        ),
        new CharacterDef(
            "char_mage",
            "아스트랄 메이지",
            "에너지 화력형",
            "고출력 플라즈마 블래스터와 스킬 카드 시너지를 극대화하는 원거리 화력가입니다.",
            100, 5.0f, "SF 블래스터 Mk.III",
            new Color(0.76f, 0.56f, 1.00f, 1f),
            ShopCurrency.Coins, 300, "300 코인"
        ),
        new CharacterDef(
            "char_ranger",
            "노바 레인저",
            "정밀 기동형",
            "민첩한 정찰 감각과 장거리 조준으로 자기장 외곽을 장악하는 스카우트 영웅입니다.",
            100, 5.0f, "SF 블래스터 Mk.IV",
            new Color(0.98f, 0.78f, 0.30f, 1f),
            ShopCurrency.Coins, 450, "450 코인"
        ),
        new CharacterDef(
            "char_rogue",
            "쉐도우 로그",
            "고속 기습형",
            "날렵한 움직임으로 상대의 빈틈을 파고드는 근중거리 속공 스페셜리스트입니다.",
            100, 5.0f, "SF 블래스터 Mk.V",
            new Color(1.00f, 0.50f, 0.58f, 1f),
            ShopCurrency.Coins, 600, "600 코인"
        ),
        new CharacterDef(
            "char_rogue_hooded",
            "팬텀 후드",
            "은신 암살형",
            "후드 속에 정체를 감춘 채 서든데스 최후의 순간에 결정타를 날리는 정예 요원입니다.",
            100, 5.0f, "스텔스 블래스터 V",
            new Color(0.56f, 0.72f, 1.00f, 1f),
            ShopCurrency.Gems, 50, "50 보석"
        ),
    };

    // ===== 스킨 5종 목록 (서버 shopCatalog 가격 100% 일치) =====
    public static readonly SkinDef[] Skins = new SkinDef[]
    {
        new SkinDef(
            "skin_default",
            "오리지널",
            true,
            Color.white,
            Color.black,
            new Color(0.76f, 0.82f, 0.90f, 1f),
            ShopCurrency.Free, 0, "기본 해금"
        ),
        new SkinDef(
            "skin_cyber_cyan",
            "사이버 시안",
            false,
            new Color(0.58f, 0.94f, 1.00f, 1f),
            new Color(0.06f, 0.24f, 0.32f, 1f),
            new Color(0.28f, 0.86f, 1.00f, 1f),
            ShopCurrency.Free, 0, "기본 해금"
        ),
        new SkinDef(
            "skin_solar_gold",
            "솔라 골드",
            false,
            new Color(1.00f, 0.86f, 0.46f, 1f),
            new Color(0.26f, 0.16f, 0.02f, 1f),
            new Color(1.00f, 0.80f, 0.24f, 1f),
            ShopCurrency.Coins, 200, "200 코인"
        ),
        new SkinDef(
            "skin_crimson_nova",
            "크림슨 노바",
            false,
            new Color(1.00f, 0.56f, 0.62f, 1f),
            new Color(0.28f, 0.05f, 0.09f, 1f),
            new Color(0.96f, 0.34f, 0.42f, 1f),
            ShopCurrency.Coins, 350, "350 코인"
        ),
        new SkinDef(
            "skin_void_violet",
            "보이드 바이올렛",
            false,
            new Color(0.80f, 0.64f, 1.00f, 1f),
            new Color(0.16f, 0.08f, 0.30f, 1f),
            new Color(0.68f, 0.44f, 0.98f, 1f),
            ShopCurrency.Gems, 30, "30 보석"
        ),
    };

    public static CharacterDef FindCharacter(string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            for (int i = 0; i < Characters.Length; i++)
            {
                if (string.Equals(Characters[i].Id, id, StringComparison.Ordinal))
                {
                    return Characters[i];
                }
            }
        }
        return Characters[0];
    }

    public static SkinDef FindSkin(string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            for (int i = 0; i < Skins.Length; i++)
            {
                if (string.Equals(Skins[i].Id, id, StringComparison.Ordinal))
                {
                    return Skins[i];
                }
            }
        }
        return Skins[0];
    }

    public static int GetCharacterIndex(string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            for (int i = 0; i < Characters.Length; i++)
            {
                if (string.Equals(Characters[i].Id, id, StringComparison.Ordinal)) return i;
            }
        }
        return 0;
    }

    public static int GetSkinIndex(string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            for (int i = 0; i < Skins.Length; i++)
            {
                if (string.Equals(Skins[i].Id, id, StringComparison.Ordinal)) return i;
            }
        }
        return 0;
    }

    public static bool IsCharacterId(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < Characters.Length; i++)
        {
            if (string.Equals(Characters[i].Id, id, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static bool IsSkinId(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        for (int i = 0; i < Skins.Length; i++)
        {
            if (string.Equals(Skins[i].Id, id, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    public static string FormatPriceLabel(ShopCurrency currency, long price)
    {
        if (currency == ShopCurrency.Free || price <= 0) return "기본 지급";
        if (currency == ShopCurrency.Gems) return price.ToString("N0") + " 보석";
        return price.ToString("N0") + " 코인";
    }
}
