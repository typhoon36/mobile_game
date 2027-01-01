// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System;                       // Serializable, StringComparison 도구입니다.
using System.Collections.Generic;   // Dictionary, List 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.

// [28단계] 로비 중앙 원형 SF 단상 위 3D 캐릭터와 스킨을 실시간 교체·미리보기하는 쇼케이스 컨트롤러입니다.
// 1) 6종 캐릭터 모델을 최초 1회만 생성해 캐싱 재사용합니다. (반복 전환 시 Instantiate/Destroy ZERO)
// 2) 얼굴·수염·머리카락(Head 파츠)과 텍스처 내 피부색(살구색) 영역을 보호하고,
//    의상·갑옷·모자·망토 영역만 염색한 텍스처를 (원본텍스처 × 스킨ID) 기준으로 1회 캐싱해 MaterialPropertyBlock 으로 적용합니다.
public class LobbyHeroShowcaseController : MonoBehaviour
{
    [Serializable]
    public sealed class CharacterModelSlot
    {
        public string characterId = HeroCustomizationCatalog.DefaultCharacterId; // 캐릭터 ID (예: char_default)
        public GameObject modelPrefab;                                           // 캐릭터 프리팹 또는 FBX 모델
        public GameObject blasterPrefab;                                         // 오른손(hand.r) 장착용 SF 총기 (비워 두면 기본 내장 총기 사용)
        public float modelScale = 1.18f;                                         // 로비 단상 표시 스케일
    }

    // ===== Inspector 연결 슬롯 =====
    [Header("단상 앵커 & 회전 연동")]
    [SerializeField] private Transform showcasePivot;                       // 360도 회전 기준이 되는 단상 중앙 앵커입니다.
    [SerializeField] private GameObject initialDefaultHero;                 // 씬에 미리 배치된 기본 영웅(Lobby_PlayerHero)입니다.
    [SerializeField] private LobbyCharacterRotator characterRotator;        // 드래그 360도 회전 컨트롤러입니다.
    [SerializeField] private RuntimeAnimatorController playerAnimController; // 공통 AC_Player 애니메이터 컨트롤러입니다.

    [Header("캐릭터 6종 3D 모델 슬롯")]
    [SerializeField] private CharacterModelSlot[] characterSlots;

    // ===== 캐싱된 파츠 렌더러 및 모델 런타임 정보 =====
    private struct OutfitRendererEntry
    {
        public Renderer renderer;
        public Texture sourceTexture;
        public bool isHeadgearOrArmorOnly; // 모자·투구·망토·바이저 등 피부가 없는 순수 장비 파츠인지 여부
    }

    private sealed class CachedModel
    {
        public GameObject root;
        public Animator animator;
        public OutfitRendererEntry[] outfitRenderers; // 스킨이 적용되는 의상·갑옷·모자·팔/다리 렌더러 목록 (얼굴·수염 Head 및 총기 제외)
        public Renderer[] protectedRenderers;         // 얼굴·수염 등 항상 원본을 유지하는 Head 렌더러 목록
    }

    private readonly struct SkinTextureKey : IEquatable<SkinTextureKey>
    {
        public readonly EntityId SourceTextureId;
        public readonly string SkinId;

        public SkinTextureKey(EntityId sourceTextureId, string skinId)
        {
            SourceTextureId = sourceTextureId;
            SkinId = skinId;
        }

        public bool Equals(SkinTextureKey other)
        {
            return SourceTextureId == other.SourceTextureId
                && string.Equals(SkinId, other.SkinId, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is SkinTextureKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (SourceTextureId.GetHashCode() * 397) ^ (SkinId != null ? SkinId.GetHashCode() : 0);
            }
        }
    }

    // 오른손 본(hand.r) Idle 기준 정면 수평 SF 블래스터 그립 변환값입니다.
    private static readonly Vector3 BlasterGripLocalPos = new Vector3(0f, 0.093f, 0.104f);
    private static readonly Quaternion BlasterGripLocalRot = Quaternion.Euler(358f, 96f, 164f);

    // URP Lit / Standard 공용 셰이더 프로퍼티 ID (정적 캐싱 → GC 0)
    private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropColor = Shader.PropertyToID("_Color");

    // 캐싱 스킨 텍스처 해상도 (KayKit 팔레트 아틀라스는 8x4 블록이므로 128x128 로 손실 없이 가볍게 생성됩니다)
    private const int CachedAtlasResolution = 128;

    private readonly Dictionary<string, CachedModel> cachedModels = new Dictionary<string, CachedModel>(8, StringComparer.Ordinal);
    private readonly Dictionary<SkinTextureKey, Texture2D> cachedSkinTextures = new Dictionary<SkinTextureKey, Texture2D>(32);
    private MaterialPropertyBlock skinPropBlock;
    private NetworkManager subscribedNm;

    private string activeCharacterId = HeroCustomizationCatalog.DefaultCharacterId;
    private string activeSkinId = HeroCustomizationCatalog.DefaultSkinId;
    private bool isPreviewLocked = false;

    public string ActiveCharacterId { get { return activeCharacterId; } }
    public string ActiveSkinId { get { return activeSkinId; } }

    private void Awake()
    {
        skinPropBlock = new MaterialPropertyBlock();

        if (showcasePivot == null) showcasePivot = transform;
        if (characterRotator == null) characterRotator = GetComponent<LobbyCharacterRotator>();
        if (characterRotator == null) characterRotator = FindAnyObjectByType<LobbyCharacterRotator>();

        // 씬에 미리 배치된 기본 영웅(Lobby_PlayerHero)이 있다면 showcasePivot 하위로 편입해 중복 생성을 막습니다.
        if (initialDefaultHero != null)
        {
            if (initialDefaultHero.transform.parent != showcasePivot)
            {
                showcasePivot.position = initialDefaultHero.transform.position;
                showcasePivot.rotation = initialDefaultHero.transform.rotation;
                initialDefaultHero.transform.SetParent(showcasePivot, true);
                initialDefaultHero.transform.localPosition = Vector3.zero;
                initialDefaultHero.transform.localRotation = Quaternion.identity;
            }
            cachedModels[HeroCustomizationCatalog.DefaultCharacterId] = BuildCachedEntry(initialDefaultHero, HeroCustomizationCatalog.DefaultCharacterId);
        }

        // 드래그 회전 대상을 showcasePivot 으로 통일하면 모델을 교체해도 현재 회전 각도가 그대로 유지됩니다.
        if (characterRotator != null)
        {
            characterRotator.SetTargetTransform(showcasePivot);
        }
    }

    private void OnEnable()
    {
        EnsureSubscribed();
    }

    private void Start()
    {
        EnsureSubscribed();
        SyncWithEquippedProfile();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();

        // 캐싱 생성했던 스킨 텍스처 메모리를 씬 언로드 시 누수 없이 모두 해제합니다.
        foreach (KeyValuePair<SkinTextureKey, Texture2D> kv in cachedSkinTextures)
        {
            if (kv.Value != null) Destroy(kv.Value);
        }
        cachedSkinTextures.Clear();
    }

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
        if (isPreviewLocked || profile == null) return;
        ShowHero(profile.EquippedCharacter, profile.EquippedSkin);
    }

    // 캐릭터 선택 창에서 미리보기 중일 때는 외부 프로필 갱신으로 미리보기가 덮어쓰이지 않도록 잠급니다.
    public void SetPreviewMode(bool previewing)
    {
        isPreviewLocked = previewing;
    }

    // 현재 서버에 장착된 캐릭터와 스킨으로 단상을 즉시 동기화합니다.
    public void SyncWithEquippedProfile()
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm != null && nm.PlayerProfile != null)
        {
            ShowHero(nm.PlayerProfile.EquippedCharacter, nm.PlayerProfile.EquippedSkin);
        }
        else
        {
            ShowHero(HeroCustomizationCatalog.DefaultCharacterId, HeroCustomizationCatalog.DefaultSkinId);
        }
    }

    // 지정한 캐릭터 ID 와 스킨 ID 를 로비 단상에 즉시 표시합니다. (모델·스킨 텍스처 캐싱 재사용 + MaterialPropertyBlock)
    public void ShowHero(string characterId, string skinId)
    {
        string targetChar = HeroCustomizationCatalog.FindCharacter(characterId).Id;
        string targetSkin = HeroCustomizationCatalog.FindSkin(skinId).Id;

        CachedModel targetModel = GetOrCreateModel(targetChar);
        if (targetModel == null)
        {
            targetChar = HeroCustomizationCatalog.DefaultCharacterId;
            targetModel = GetOrCreateModel(targetChar);
            if (targetModel == null) return;
        }

        // 모든 캐싱된 모델 중 선택된 모델 1기만 활성화합니다. (활성/비활성 전환 → Instantiate/Destroy 없음)
        foreach (KeyValuePair<string, CachedModel> kv in cachedModels)
        {
            if (kv.Value == null || kv.Value.root == null) continue;
            bool shouldShow = string.Equals(kv.Key, targetChar, StringComparison.Ordinal);
            if (kv.Value.root.activeSelf != shouldShow)
            {
                kv.Value.root.SetActive(shouldShow);
            }
        }

        // 전환된 모델이 즉시 자연스러운 Idle 자세를 재생하도록 보장합니다.
        if (targetModel.animator != null && targetModel.animator.runtimeAnimatorController != null)
        {
            targetModel.animator.Play("Idle", 0, 0f);
        }

        ApplySkinToModel(targetModel, targetSkin);
        activeCharacterId = targetChar;
        activeSkinId = targetSkin;
    }

    private CachedModel GetOrCreateModel(string characterId)
    {
        CachedModel existing;
        if (cachedModels.TryGetValue(characterId, out existing) && existing != null && existing.root != null)
        {
            return existing;
        }

        CharacterModelSlot slot = FindSlot(characterId);
        if (slot == null || slot.modelPrefab == null)
        {
            return null;
        }

        GameObject inst = Instantiate(slot.modelPrefab, showcasePivot);
        inst.name = "ShowcaseHero_" + characterId;
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        float s = slot.modelScale > 0.1f ? slot.modelScale : 1.18f;
        inst.transform.localScale = Vector3.one * s;

        PlayerVisualController pvc = inst.GetComponent<PlayerVisualController>();
        if (pvc != null) pvc.enabled = false;
        Rigidbody rb = inst.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }

        // 오른손 본(hand.r)에 총기가 없고 슬롯에 블래스터 프리팹이 지정돼 있다면 장착합니다.
        if (slot.blasterPrefab != null && !HasBlasterChild(inst))
        {
            AttachBlasterRuntime(inst, slot.blasterPrefab);
        }

        // 공통 AC_Player 애니메이터 컨트롤러와 DioramaActorPresenter 를 연결합니다.
        Animator anim = inst.GetComponentInChildren<Animator>();
        if (anim == null) anim = inst.AddComponent<Animator>();
        if (anim.runtimeAnimatorController == null && playerAnimController != null)
        {
            anim.runtimeAnimatorController = playerAnimController;
        }
        anim.applyRootMotion = false;

        DioramaActorPresenter presenter = inst.GetComponent<DioramaActorPresenter>();
        if (presenter == null) presenter = inst.AddComponent<DioramaActorPresenter>();

        CachedModel entry = BuildCachedEntry(inst, characterId);
        cachedModels[characterId] = entry;
        return entry;
    }

    private CachedModel BuildCachedEntry(GameObject root, string characterId)
    {
        Renderer[] allRends = root.GetComponentsInChildren<Renderer>(true);
        List<OutfitRendererEntry> outfitList = new List<OutfitRendererEntry>(allRends.Length);
        List<Renderer> protectedList = new List<Renderer>(2);

        // 팬텀 후드(char_rogue_hooded)의 머리는 후드가 일체형이므로 피부색 보호 텍스처로 후드만 염색하고,
        // 바바리안·나이트·메이지·레인저·로그의 Head 파츠(얼굴·수염·머리카락)는 원본 그대로 100% 보호합니다.
        bool isHoodedHeadChar = string.Equals(characterId, "char_rogue_hooded", StringComparison.Ordinal);

        for (int i = 0; i < allRends.Length; i++)
        {
            Renderer r = allRends[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            if (IsWeaponRenderer(r.transform, root.transform)) continue;

            string partName = r.gameObject.name;
            bool isHeadPart = IsFaceOrBeardHeadPart(partName);
            if (isHeadPart && !isHoodedHeadChar)
            {
                protectedList.Add(r);
                continue;
            }

            Texture srcTex = ExtractMainTexture(r);
            outfitList.Add(new OutfitRendererEntry
            {
                renderer = r,
                sourceTexture = srcTex,
                isHeadgearOrArmorOnly = IsPureGearPart(partName)
            });
        }

        return new CachedModel
        {
            root = root,
            animator = root.GetComponentInChildren<Animator>(),
            outfitRenderers = outfitList.ToArray(),
            protectedRenderers = protectedList.ToArray()
        };
    }

    private void ApplySkinToModel(CachedModel model, string skinId)
    {
        if (model == null) return;

        // 얼굴·수염·머리카락 전용 Head 파츠는 항상 PropertyBlock 을 비워 원본 색상을 100% 유지합니다.
        if (model.protectedRenderers != null)
        {
            for (int i = 0; i < model.protectedRenderers.Length; i++)
            {
                if (model.protectedRenderers[i] != null)
                {
                    model.protectedRenderers[i].SetPropertyBlock(null);
                }
            }
        }

        if (model.outfitRenderers == null) return;
        HeroCustomizationCatalog.SkinDef skin = HeroCustomizationCatalog.FindSkin(skinId);

        if (skin.UseOriginalMaterial)
        {
            for (int i = 0; i < model.outfitRenderers.Length; i++)
            {
                if (model.outfitRenderers[i].renderer != null)
                {
                    model.outfitRenderers[i].renderer.SetPropertyBlock(null);
                }
            }
            return;
        }

        for (int i = 0; i < model.outfitRenderers.Length; i++)
        {
            OutfitRendererEntry item = model.outfitRenderers[i];
            if (item.renderer == null) continue;

            skinPropBlock.Clear();
            if (item.sourceTexture != null)
            {
                // 피부색(살구색)·눈·수염 픽셀은 원본 유지, 의상·갑옷 영역만 스킨 색조로 염색한 캐싱 텍스처를 적용합니다.
                Texture2D skinTex = GetOrCreateOutfitSkinTexture(item.sourceTexture, skin);
                if (skinTex != null)
                {
                    skinPropBlock.SetTexture(PropBaseMap, skinTex);
                    skinPropBlock.SetTexture(PropMainTex, skinTex);
                    skinPropBlock.SetColor(PropBaseColor, Color.white);
                    skinPropBlock.SetColor(PropColor, Color.white);
                    item.renderer.SetPropertyBlock(skinPropBlock);
                    continue;
                }
            }

            // 텍스처가 없는 순수 장비/모자 폴백: 틴트 색상만 안전 적용
            if (item.isHeadgearOrArmorOnly)
            {
                skinPropBlock.SetColor(PropBaseColor, skin.BaseTint);
                skinPropBlock.SetColor(PropColor, skin.BaseTint);
                item.renderer.SetPropertyBlock(skinPropBlock);
            }
            else
            {
                item.renderer.SetPropertyBlock(null);
            }
        }
    }

    // [28단계] 원본 텍스처(isReadable=false 포함)를 GPU Blit 으로 1회 복사해 피부색·눈·머리카락 영역을 보호하고
    // 의상·갑옷 영역만 스킨 색조로 염색한 Texture2D 를 캐싱·재사용합니다.
    private Texture2D GetOrCreateOutfitSkinTexture(Texture sourceTex, HeroCustomizationCatalog.SkinDef skin)
    {
        if (sourceTex == null || skin == null) return null;

        SkinTextureKey key = new SkinTextureKey(sourceTex.GetEntityId(), skin.Id);
        Texture2D cached;
        if (cachedSkinTextures.TryGetValue(key, out cached) && cached != null)
        {
            return cached;
        }

        int w = CachedAtlasResolution;
        int h = CachedAtlasResolution;

        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture prevActive = RenderTexture.active;
        Graphics.Blit(sourceTex, rt);
        RenderTexture.active = rt;

        Texture2D skinTex = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
        skinTex.name = sourceTex.name + "_" + skin.Id;
        skinTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);

        RenderTexture.active = prevActive;
        RenderTexture.ReleaseTemporary(rt);

        Color[] pixels = skinTex.GetPixels();
        for (int y = 0; y < h; y++)
        {
            // Unity GetPixels() 는 y=0 이 하단(v=0), y=h-1 이 상단(v=1)입니다.
            float v = (y + 0.5f) / h;
            int rowOffset = y * w;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                Color orig = pixels[rowOffset + x];

                // 1) 피부·눈·수염/머리카락 영역은 원본 픽셀 그대로 보호합니다.
                if (IsProtectedSkinOrHairPixel(u, v, orig))
                {
                    continue;
                }

                // 2) 의상·갑옷·모자·망토 픽셀은 원본 명암(luminance)을 살리며 스킨 색조로 자연스럽게 염색합니다.
                float lum = 0.299f * orig.r + 0.587f * orig.g + 0.114f * orig.b;
                float darkFade = Mathf.Clamp01(lum / 0.14f); // 매우 어두운 윤곽·음영은 원본 깊이를 유지합니다.
                float shade = Mathf.Clamp01(lum * 1.10f);

                Color dyed = new Color(
                    Mathf.Clamp01(skin.BaseTint.r * shade + skin.EmissionColor.r * 0.40f),
                    Mathf.Clamp01(skin.BaseTint.g * shade + skin.EmissionColor.g * 0.40f),
                    Mathf.Clamp01(skin.BaseTint.b * shade + skin.EmissionColor.b * 0.40f),
                    orig.a
                );

                pixels[rowOffset + x] = Color.Lerp(orig, dyed, 0.86f * darkFade);
            }
        }

        skinTex.SetPixels(pixels);
        skinTex.filterMode = sourceTex.filterMode;
        skinTex.wrapMode = sourceTex.wrapMode;
        skinTex.Apply(true, true); // GPU 업로드 후 CPU 메모리 즉시 해제

        cachedSkinTextures[key] = skinTex;
        return skinTex;
    }

    // KayKit Adventurers 8×4 팔레트 아틀라스 구조 + 살구색 피부 HSV 대역을 함께 검사해
    // 피부(얼굴·가슴·팔·손), 눈, 머리카락/수염 픽셀을 확실히 보호합니다.
    private static bool IsProtectedSkinOrHairPixel(float u, float v, Color c)
    {
        // 1) KayKit 5종 공용 상단 행(v > 0.745): Col 0 = 살구색 피부, Col 1 = 머리카락/수염, Col 2 = 눈/블랙
        if (v >= 0.745f && u <= 0.378f)
        {
            return true;
        }

        // 2) 아틀라스 다른 셀에 있는 살구색·피치 피부 톤(예: Mage/Rogue 우하단 피부 셀)도 HSV 범위로 보호합니다.
        float hue, sat, val;
        Color.RGBToHSV(c, out hue, out sat, out val);
        bool isWarmPeachSkin = (hue >= 0.015f && hue <= 0.125f)
            && (sat >= 0.14f && sat <= 0.66f)
            && (val >= 0.64f)
            && (c.r > c.g && c.g > c.b);
        if (isWarmPeachSkin)
        {
            return true;
        }

        return false;
    }

    private static bool IsFaceOrBeardHeadPart(string objName)
    {
        if (string.IsNullOrEmpty(objName)) return false;
        // 모자/투구/바이저/후드 파츠는 장비로 분류해 스킨 색상을 적용합니다.
        if (objName.IndexOf("Hat", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Visor", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Hood", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }
        return objName.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Beard", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool IsPureGearPart(string objName)
    {
        if (string.IsNullOrEmpty(objName)) return false;
        return objName.IndexOf("Hat", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Visor", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Cape", StringComparison.OrdinalIgnoreCase) >= 0
            || objName.IndexOf("Hood", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static Texture ExtractMainTexture(Renderer r)
    {
        if (r == null) return null;
        Material mat = r.sharedMaterial;
        if (mat == null) return null;
        if (mat.HasProperty(PropBaseMap))
        {
            Texture t = mat.GetTexture(PropBaseMap);
            if (t != null) return t;
        }
        if (mat.HasProperty(PropMainTex))
        {
            Texture t = mat.GetTexture(PropMainTex);
            if (t != null) return t;
        }
        return mat.mainTexture;
    }

    private CharacterModelSlot FindSlot(string characterId)
    {
        if (characterSlots == null) return null;
        for (int i = 0; i < characterSlots.Length; i++)
        {
            if (characterSlots[i] != null && string.Equals(characterSlots[i].characterId, characterId, StringComparison.Ordinal))
            {
                return characterSlots[i];
            }
        }
        return null;
    }

    private static bool HasBlasterChild(GameObject hero)
    {
        Transform[] children = hero.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            string n = children[i].name;
            if (n == "Weapon_SFBlaster" || n.StartsWith("SM_Blaster_", StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static void AttachBlasterRuntime(GameObject hero, GameObject blasterPrefab)
    {
        Transform[] bones = hero.GetComponentsInChildren<Transform>(true);
        Transform rightHand = null;
        Transform fallbackSlot = null;
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i].name == "hand.r") { rightHand = bones[i]; break; }
            if (bones[i].name == "handslot.r") fallbackSlot = bones[i];
        }
        Transform targetBone = rightHand != null ? rightHand : fallbackSlot;
        if (targetBone == null) return;

        GameObject weapon = Instantiate(blasterPrefab, targetBone);
        weapon.name = "Weapon_SFBlaster";
        weapon.transform.localPosition = BlasterGripLocalPos;
        weapon.transform.localRotation = BlasterGripLocalRot;
        weapon.transform.localScale = Vector3.one;
        Collider[] cols = weapon.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
    }

    private static bool IsWeaponRenderer(Transform tf, Transform rootStop)
    {
        Transform cur = tf;
        while (cur != null && cur != rootStop)
        {
            string n = cur.name;
            if (n == "Weapon_SFBlaster" || n.StartsWith("SM_Blaster_", StringComparison.Ordinal))
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }
}
