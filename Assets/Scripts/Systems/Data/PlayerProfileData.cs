// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                     // StringComparer 도구입니다.
using System.Collections.Generic; // List, HashSet, IReadOnlyList 도구입니다.
using GameProtocol;               // Protobuf 자동 생성 UserProfile 양식입니다.

// [24단계] 로그인 시 서버 PostgreSQL 로부터 동기화되는 유저 경제·재화·트로피·장착 프로필 데이터 모델입니다.
// 내부 컬렉션을 재사용해 재로그인/갱신 시 불필요한 GC 할당을 최소화하고, O(1) 해금 여부 조회를 제공합니다.
public sealed class PlayerProfileData
{
    // 서버(main.go)와 동일한 기본 캐릭터·스킨 ID 상수입니다.
    public const string DefaultCharacterId = "char_default";
    public const string DefaultSkinId = "skin_default";

    // ===== 읽기 전용 공개 프로퍼티 =====
    public long Coins { get; private set; }               // 기본 재화 (기본값 0)
    public long Gems { get; private set; }                // 프리미엄 재화 (기본값 0)
    public long Trophies { get; private set; }            // 트로피 점수 (기본값 0)
    public string EquippedCharacter { get; private set; } // 현재 장착 중인 캐릭터 ID
    public string EquippedSkin { get; private set; }      // 현재 장착 중인 스킨 ID
    public bool IsSynced { get; private set; }            // 서버로부터 프로필을 1회 이상 동기화했는지 여부입니다.
    public int UnlockedCount { get { return unlockedList.Count; } }
    public IReadOnlyList<string> UnlockedItems { get { return unlockedList; } }

    // ===== 내부 재사용 컬렉션 (생성 시 1회 할당) =====
    private readonly List<string> unlockedList = new List<string>(8);
    private readonly HashSet<string> unlockedSet = new HashSet<string>(StringComparer.Ordinal);

    public PlayerProfileData()
    {
        ResetToDefaults();
    }

    // 지정한 캐릭터/스킨 ID 를 보유(해금) 중인지 O(1)로 확인합니다. (GC 0)
    public bool HasUnlocked(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return false;
        return unlockedSet.Contains(itemId);
    }

    // 로그인 전 또는 로그아웃 시 안전한 기본 상태로 초기화합니다.
    public void ResetToDefaults()
    {
        Coins = 0;
        Gems = 0;
        Trophies = 0;
        EquippedCharacter = DefaultCharacterId;
        EquippedSkin = DefaultSkinId;
        IsSynced = false;

        unlockedList.Clear();
        unlockedSet.Clear();
        AddUnlockedInternal(DefaultCharacterId);
        AddUnlockedInternal(HeroCustomizationCatalog.StarterCharacterId2);
        AddUnlockedInternal(DefaultSkinId);
        AddUnlockedInternal(HeroCustomizationCatalog.StarterSkinId2);
    }

    // 서버 LoginResponse.Profile(Protobuf UserProfile) 을 안전하게 반영합니다.
    // 구버전 서버 등으로 proto 가 null 이어도 기본값으로 안전하게 폴백합니다.
    public void ApplyFromProto(UserProfile proto)
    {
        if (proto == null)
        {
            ResetToDefaults();
            return;
        }

        Coins = proto.Coins < 0 ? 0 : proto.Coins;
        Gems = proto.Gems < 0 ? 0 : proto.Gems;
        Trophies = proto.Trophies < 0 ? 0 : proto.Trophies;

        unlockedList.Clear();
        unlockedSet.Clear();
        if (proto.UnlockedItems != null)
        {
            for (int i = 0; i < proto.UnlockedItems.Count; i++)
            {
                AddUnlockedInternal(proto.UnlockedItems[i]);
            }
        }
        // 기본 지급 캐릭터(2종)·스킨(2종)은 어떤 상황에서도 해금 목록에 보장합니다.
        AddUnlockedInternal(DefaultCharacterId);
        AddUnlockedInternal(HeroCustomizationCatalog.StarterCharacterId2);
        AddUnlockedInternal(DefaultSkinId);
        AddUnlockedInternal(HeroCustomizationCatalog.StarterSkinId2);

        string eqChar = string.IsNullOrWhiteSpace(proto.EquippedCharacter) ? DefaultCharacterId : proto.EquippedCharacter.Trim();
        string eqSkin = string.IsNullOrWhiteSpace(proto.EquippedSkin) ? DefaultSkinId : proto.EquippedSkin.Trim();
        EquippedCharacter = eqChar;
        EquippedSkin = eqSkin;
        IsSynced = true;
    }

    private void AddUnlockedInternal(string rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId)) return;
        string id = rawId.Trim();
        if (unlockedSet.Add(id))
        {
            unlockedList.Add(id);
        }
    }
}
