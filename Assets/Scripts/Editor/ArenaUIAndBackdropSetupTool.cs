#if UNITY_EDITOR
// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using TMPro;                                // TextMeshProUGUI, TMP_FontAsset, TMP_InputField 도구입니다.
using UnityEditor;                          // MenuItem, AssetDatabase, PrefabUtility, SerializedObject 도구입니다.
using UnityEditor.SceneManagement;          // EditorSceneManager 로 씬을 안전하게 열고 저장합니다.
using UnityEngine;                          // 유니티의 기본 도구입니다.
using UnityEngine.Rendering;                // AmbientMode, FogMode 설정 도구입니다.
using UnityEngine.SceneManagement;          // Scene 구조체 도구입니다.
using UnityEngine.UI;                       // Canvas, CanvasScaler, Image, Button, Slider, Toggle 도구입니다.

// 타이틀·로비 3D SF 디오라마, Space Exploration GUI 스킨, 씬 전환 페이드,
// 그리고 로비·인게임 공용 사운드 설정 팝업(SettingsPopup.prefab)을 원클릭으로 자동 구축하는 에디터 도구입니다.
public static class ArenaUIAndBackdropSetupTool
{
    // ===== 프로젝트 내 주요 씬 / 프리팹 / 에셋 경로 상수 =====
    private const string TitleScenePath = "Assets/Scenes/TitleScene.unity";
    private const string LobbyScenePath = "Assets/Scenes/LobbyScene.unity";
    private const string GameScenePath = "Assets/Scenes/Game_BattleRoyale.unity";

    private const string UiPrefabFolder = "Assets/_Projects/Prefabs/UI";
    private const string SettingsPopupPrefabPath = "Assets/_Projects/Prefabs/UI/SettingsPopup.prefab";

    private const string FontPath = "Assets/_Projects/Fonts/CookieRun Bold SDF.asset";

    // 3D 프리팹 및 영웅 모델/무기/애니메이션 경로 (26단계 브롤스타즈 스타일 영웅 군집)
    private const string PlayerPrefabPath = "Assets/_Projects/Prefabs/Characters/Player.prefab";
    private const string BossPrefabPath = "Assets/_Projects/Prefabs/Enemies/Boss_ArenaWarden.prefab";
    private const string DronePrefabPath = "Assets/_Projects/Prefabs/Enemies/Drone.prefab";
    private const string CapsulePrefabPath = "Assets/_Projects/Prefabs/Items/ItemCapsule.prefab";
    private const string GemPrefabPath = "Assets/_Projects/Prefabs/Items/ExpGem.prefab";

    private const string AdventurersRoot = "Assets/_Projects/Art/3D/Characters/Player/KayKit_Adventurers_2.0_FREE";
    private const string HeroKnightPath = AdventurersRoot + "/Characters/fbx/Knight.fbx";
    private const string HeroMagePath = AdventurersRoot + "/Characters/fbx/Mage.fbx";
    private const string HeroRangerPath = AdventurersRoot + "/Characters/fbx/Ranger.fbx";
    private const string HeroRogueHoodedPath = AdventurersRoot + "/Characters/fbx/Rogue_Hooded.fbx";

    // SF 총기 무장 통일 (Player.prefab 의 SM_Blaster_2_A_SW 와 동일한 Blasters_RG 시리즈)
    private const string BlastersRoot = "Assets/_Projects/Art/3D/Weapons/Blasters_RG/Unity FBX";
    private const string Blaster1Path = BlastersRoot + "/SM_Blaster_1_A_SW.fbx";
    private const string Blaster3Path = BlastersRoot + "/SM_Blaster_3_A_SW.fbx";
    private const string Blaster4Path = BlastersRoot + "/SM_Blaster_4_A_SW.fbx";
    private const string Blaster5Path = BlastersRoot + "/SM_Blaster_5_A_SW.fbx";
    private const string PlayerAnimControllerPath = "Assets/_Projects/Art/3D/Animation/AC_Player.controller";

    // KayKit 오른손 본(hand.r) Idle 자세 기준 총기 정면(+Z) 수평 그립 변환값 (5인 전원 동일 기준, AlignHeroBlasterInIdlePose 가 위상별 미세 보정)
    private static readonly Vector3 BlasterGripLocalPos = new Vector3(0f, 0.093f, 0.104f);
    private static readonly Quaternion BlasterGripLocalRot = Quaternion.Euler(358f, 96f, 164f);

    // 오디오 에셋 경로 (26단계 AudioManager 자동 바인딩)
    private const string AudioRoot = "Assets/_Projects/Art/Audio";
    private const string BgmTitleLobbyPath = AudioRoot + "/BGM/action/Action_B.wav";
    private const string BgmBattlePath = AudioRoot + "/BGM/action/Action_A.wav";
    private const string BgmBossPath = AudioRoot + "/BGM/battle/Battle.wav";
    private const string SfxShootPath = AudioRoot + "/SFX/laserSmall_001.ogg";
    private const string SfxHitPath = AudioRoot + "/SFX/impactMetal_001.ogg";
    private const string SfxExplosionPath = AudioRoot + "/SFX/explosionCrunch_000.ogg";
    private const string SfxPickupPath = AudioRoot + "/SFX/confirmation_001.ogg";
    private const string SfxLevelUpPath = AudioRoot + "/SFX/maximize_006.ogg";
    private const string SfxCardSelectPath = AudioRoot + "/SFX/select_002.ogg";
    private const string SfxDeathPath = AudioRoot + "/SFX/lowFrequency_explosion_001.ogg";
    private const string SfxVictoryPath = AudioRoot + "/SFX/confirmation_004.ogg";
    private const string SfxButtonClickPath = AudioRoot + "/SFX/click_002.ogg";
    private const string SfxBossShootPath = AudioRoot + "/SFX/laserLarge_000.ogg";
    private const string SfxBossChargeWarnPath = AudioRoot + "/SFX/forceField_000.ogg";
    private const string SfxBossChargeImpactPath = AudioRoot + "/SFX/lowFrequency_explosion_000.ogg";
    private const string SfxBossChargeImpactFallbackPath = AudioRoot + "/SFX/lowFrequency_explosion_001.ogg";
    private const string SfxLoginSuccessPath = AudioRoot + "/SFX/confirmation_004.ogg";
    private const string SfxUiErrorPath = AudioRoot + "/SFX/error_004.ogg";
    private const string SfxUiErrorFallbackPath = AudioRoot + "/SFX/error_006.ogg";

    // 사각 안전 구역 에너지 장막 셰이더 및 기본 머티리얼 경로
    private const string SafeZoneWallShaderPath = "Assets/_Projects/Art/VFX/Shaders/SafeZoneWall.shader";
    private const string SafeZoneWallMatPath = "Assets/_Projects/Art/VFX/Materials/SafeZoneWall_Default.mat";

    // 우주 스카이박스 및 별빛 파티클 에셋 경로
    private const string SkyFolder = "Assets/_Projects/Art/Sky";
    private const string SpaceSkyMatPath = SkyFolder + "/SpaceSkyBox.mat";
    private const string StarGlowTexPath = SkyFolder + "/StarGlowDot.png";
    private const string StarfieldMatPath = SkyFolder + "/StarfieldParticle.mat";

    // RG Poly Sci Fi Arena 3 경로
    private const string ArenaRoot = "Assets/_Projects/Art/3D/Environment/Sci Fi Arena 3";
    private const string FallbackSkyMatPath = ArenaRoot + "/Materials/Sky.mat";
    private const string TileFloorPath = ArenaRoot + "/Prefabs/Tiles/TileP_17.prefab";
    private const string StartTileAPath = ArenaRoot + "/Prefabs/Tiles/StartTileP_1_A.prefab";
    private const string Wall21APath = ArenaRoot + "/Prefabs/Other/WallPP_2_1_A.prefab";
    private const string Pillar1APath = ArenaRoot + "/Prefabs/Other/FillarP_1_A.prefab";
    private const string Pillar1BPath = ArenaRoot + "/Prefabs/Other/FillarP_1_B.prefab";
    private const string BarrierRoundPath = ArenaRoot + "/Prefabs/Bariers/BarierP_Round_1_A.prefab";
    private const string ForceFieldPath = ArenaRoot + "/Prefabs/Other/Force Field.prefab";
    private const string Neon1Path = ArenaRoot + "/Prefabs/Neons/Neon_1.prefab";
    private const string Neon2Path = ArenaRoot + "/Prefabs/Neons/Neon_2.prefab";
    private const string Neon3Path = ArenaRoot + "/Prefabs/Neons/Neon_3.prefab";
    private const string NeonCircle1Path = ArenaRoot + "/Prefabs/Neons/Neon_Circle_1.prefab";
    private const string NeonCircle2Path = ArenaRoot + "/Prefabs/Neons/Neon_Circle_2.prefab";
    private const string GrateSmokePath = ArenaRoot + "/VFX and Particles/Grate Smoke.prefab";
    private const string SparksPath = ArenaRoot + "/VFX and Particles/Sparks.prefab";

    // Space Exploration GUI Kit 스프라이트 경로
    private const string GuiRoot = "Assets/_Projects/Art/2D/UI/Space_Exploration_GUI_Kit";
    private const string SpriteSettingContainer = GuiRoot + "/Containers/Extra Large/setting-container-extra-large.png";
    private const string SpriteLoginContainer = GuiRoot + "/Containers/Extra Large/login-remove-ads-container-extra-large.png";
    private const string SpritePauseContainer = GuiRoot + "/Containers/Extra Large/pause-container-extra-large.png";
    private const string SpriteProfileContainer = GuiRoot + "/Containers/Extra Large/homepage-icon-container-extra-large.png";

    private const string SpriteInputSelected = GuiRoot + "/Settings_&_Menu_Components/Extra Large/username-password-container-selected-extra-large.png";
    private const string SpriteSoundBarBg = GuiRoot + "/Settings_&_Menu_Components/Extra Large/sound-bar-container-extra-large.png";
    private const string SpriteSoundBarFill = GuiRoot + "/Settings_&_Menu_Components/Extra Large/sound-bar-full-extra-large.png";
    private const string SpriteSliderHandle = GuiRoot + "/Settings_&_Menu_Components/Extra Large/vertical-scroll-bar-handle-extra-large.png";
    private const string SpriteCheckEmpty = GuiRoot + "/Settings_&_Menu_Components/Extra Large/check-box-empty-extra-large.png";
    private const string SpriteCheckTicked = GuiRoot + "/Settings_&_Menu_Components/Extra Large/check-box-ticked-extra-large.png";
    private const string SpriteDivider = GuiRoot + "/Settings_&_Menu_Components/Extra Large/settings-divider-extra-large.png";

    private const string SpriteIconSettings = GuiRoot + "/Picto_Icons/White/settings-128.png";
    private const string SpriteIconMusicOn = GuiRoot + "/Picto_Icons/White/music-128.png";
    private const string SpriteIconMusicOff = GuiRoot + "/Picto_Icons/White/music-off-128.png";
    private const string SpriteIconSfxOn = GuiRoot + "/Picto_Icons/White/sound-128.png";
    private const string SpriteIconSfxOff = GuiRoot + "/Picto_Icons/White/sound-off-128.png";
    private const string SpriteIconClose = GuiRoot + "/Picto_Icons/White/cross-128.png";
    private const string SpriteIconPerson = GuiRoot + "/Picto_Icons/White/person-128.png";
    private const string SpriteIconRocket = GuiRoot + "/Picto_Icons/White/rocket-128.png";
    private const string SpriteSparkle = GuiRoot + "/Other_Images/Extra_Large/sparkle-extra-large.png";
    private const string SpriteShootingStarBlue = GuiRoot + "/Other_Images/Extra_Large/shooting-star-blue-extra-large.png";

    // 버튼 4-State 스프라이트 경로
    private const string BtnSrc = GuiRoot + "/Button_Images/Source_Image_Sprites/extra large";
    private const string BtnHi = GuiRoot + "/Button_Images/Highlighted_Sprite/extra large";
    private const string BtnPr = GuiRoot + "/Button_Images/Pressed_Sprites/Extra_Large";
    private const string BtnDis = GuiRoot + "/Button_Images/Disabled_Sprites/Extra_Large";

    // ===== 통합 원클릭 메뉴 =====
    [MenuItem("Tools/Arena Rogue/Apply UI & 3D Backdrop Setup", false, 10)]
    public static void ApplyAllSetup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;                                                     // 사용자가 저장을 취소하면 중단합니다.
        }

        string previousScenePath = SceneManager.GetActiveScene().path;

        // 0. 우주 스카이박스(SpaceSkyBox.mat) 및 별빛 파티클 머티리얼 세팅
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();

        // 1. 공용 사운드 설정 팝업 프리팹 생성/갱신
        GameObject settingsPrefab = BuildSettingsPopupPrefabInternal();

        // 2. TitleScene / LobbyScene / Game_BattleRoyale 순차 구축 및 저장
        SetupTitleSceneInternal(settingsPrefab);
        SetupLobbySceneInternal(settingsPrefab);
        SetupGameSceneInternal(settingsPrefab);

        // 작업 완료 후 원래 열려 있던 씬(또는 TitleScene)으로 복귀합니다.
        string reopenPath = !string.IsNullOrEmpty(previousScenePath) ? previousScenePath : TitleScenePath;
        if (System.IO.File.Exists(reopenPath))
        {
            EditorSceneManager.OpenScene(reopenPath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog(
            "Arena Rogue 셋업 완료",
            "모든 셋업이 정상적으로 완료되었습니다!\n\n" +
            "1. SpaceSkyBox.mat (우주 Procedural Skybox) 및 StarfieldParticle.mat 세팅 완료\n" +
            "2. SettingsPopup.prefab 생성 완료\n" +
            "3. TitleScene: 우주 배경, StarfieldVFX, 로그인 패널 가독성 보완(#0A1128 / A235) 적용\n" +
            "4. LobbyScene: 우주 배경, StarfieldVFX, UI 스킨(Match=0.5), 설정 팝업 적용\n" +
            "5. Game_BattleRoyale: 우상단 설정 버튼 및 논스톱 설정 팝업 적용\n\n" +
            "이제 TitleScene 을 열고 Play 버튼으로 테스트해 보세요!",
            "확인"
        );
    }

    // ===== 개별 실행 메뉴 (특정 씬이나 프리팹만 다시 적용하고 싶을 때 사용) =====
    [MenuItem("Tools/Arena Rogue/1. Build SettingsPopup Prefab", false, 30)]
    public static void MenuBuildSettingsPrefab()
    {
        BuildSettingsPopupPrefabInternal();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] SettingsPopup.prefab 생성/갱신 완료: " + SettingsPopupPrefabPath);
    }

    [MenuItem("Tools/Arena Rogue/2. Setup TitleScene", false, 31)]
    public static void MenuSetupTitleScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupTitleSceneInternal(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("[ArenaSetup] TitleScene (ARENA STARS 미니멀 군집 디오라마 & 오디오) 셋업 완료.");
    }

    // 배치 모드(Unity -batchmode -executeMethod)에서 다이얼로그 없이 TitleScene + LobbyScene 을 일괄 구축·저장합니다.
    public static void BatchSetupTitleAndLobby()
    {
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupTitleSceneInternal(prefab);
        SetupLobbySceneInternal(prefab);
        EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] BatchSetupTitleAndLobby 완료 (TitleScene & LobbyScene 저장됨).");
    }

    [MenuItem("Tools/Arena Rogue/3. Setup LobbyScene", false, 32)]
    public static void MenuSetupLobbyScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupLobbySceneInternal(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("[ArenaSetup] LobbyScene 셋업 완료.");
    }

    [MenuItem("Tools/Arena Rogue/4. Setup Game_BattleRoyale", false, 33)]
    public static void MenuSetupGameScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupGameSceneInternal(prefab);
        Debug.Log("[ArenaSetup] Game_BattleRoyale 셋업 완료.");
    }

    [MenuItem("Tools/Arena Rogue/5. Apply Space Atmosphere (Title & Lobby Only)", false, 34)]
    public static void MenuApplySpaceAtmosphereOnly()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previousScenePath = SceneManager.GetActiveScene().path;

        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupTitleSceneInternal(prefab);
        SetupLobbySceneInternal(prefab);

        string reopenPath = !string.IsNullOrEmpty(previousScenePath) ? previousScenePath : TitleScenePath;
        if (System.IO.File.Exists(reopenPath))
        {
            EditorSceneManager.OpenScene(reopenPath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog(
            "우주 SF 분위기 업그레이드 완료",
            "SpaceSkyBox.mat, StarfieldVFX(별빛/성운 먼지), 환경광(0.45), TitleLoginCard 가독성 보완이\n" +
            "TitleScene 과 LobbyScene 에 모두 적용 및 저장되었습니다!",
            "확인"
        );
    }

    // [26단계] 현재 열린 씬에 배치된 모든 영웅의 SF 총기(SM_Blaster_*) 각도를 정면(+Z) 수평으로 즉시 교정·저장합니다.
    [MenuItem("Tools/Arena Rogue/6. Align Hero Blasters Forward", false, 35)]
    public static void MenuAlignHeroBlastersForward()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        int count = AlignAllHeroBlastersInActiveScene();
        if (count > 0)
        {
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
        }
        Debug.Log("[ArenaSetup] 현재 씬(" + activeScene.name + ") 영웅 총기 정면 수평 정렬 완료: " + count + "기");
    }

    // 배치 모드에서 기존 TitleScene / LobbyScene 의 영웅 총기 각도 교정 + AudioManager/SafeZoneWall 보강 후 직접 저장합니다.
    public static void BatchAlignBlastersAndWireAssets()
    {
        // 1) TitleScene 열기 → 오디오/안전구역 머티리얼 보강 → 영웅 5기 총기 정면 수평 교정 → 저장
        Scene titleScene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        WireAudioManagerInScene(true);
        WireNetworkAndArenaVisualAssets();
        int titleCount = AlignAllHeroBlastersInActiveScene();
        EditorSceneManager.MarkSceneDirty(titleScene);
        EditorSceneManager.SaveScene(titleScene);

        // 2) LobbyScene 열기 → 로비 영웅 총기 정면 수평 교정 → 저장
        Scene lobbyScene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
        int lobbyCount = AlignAllHeroBlastersInActiveScene();
        EditorSceneManager.MarkSceneDirty(lobbyScene);
        EditorSceneManager.SaveScene(lobbyScene);

        // 3) 작업 완료 후 TitleScene 다시 열어두기
        EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] BatchAlignBlastersAndWireAssets 완료 (Title=" + titleCount + "기, Lobby=" + lobbyCount + "기 저장됨).");
    }

    // =========================================================================
    // 1. 공용 SettingsPopup.prefab 구축
    // =========================================================================
    private static GameObject EnsureSettingsPrefabLoaded()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPopupPrefabPath);
        if (prefab == null) prefab = BuildSettingsPopupPrefabInternal();
        return prefab;
    }

    private static GameObject BuildSettingsPopupPrefabInternal()
    {
        EnsureFolderExists("Assets/_Projects/Prefabs", "UI");
        TMP_FontAsset font = LoadFont();

        // 루트 오브젝트 (Canvas 전체를 덮는 오버레이)
        GameObject root = new GameObject("SettingsPopup", typeof(RectTransform), typeof(SettingsPopupUI));
        RectTransform rootRt = root.GetComponent<RectTransform>();
        StretchFull(rootRt);

        // 바깥 어두운 영역 (뒤쪽 터치 차단 + 클릭 시 닫기)
        GameObject dimObj = CreateUIObject("DimBackground", root.transform);
        StretchFull(dimObj.GetComponent<RectTransform>());
        Image dimImg = dimObj.AddComponent<Image>();
        dimImg.color = new Color(0.02f, 0.04f, 0.09f, 0.72f);
        dimImg.raycastTarget = true;
        Button dimBtn = dimObj.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;

        // 중앙 메인 컨테이너 패널 (Space Exploration GUI Kit)
        GameObject winObj = CreateUIObject("WindowPanel", root.transform);
        RectTransform winRt = winObj.GetComponent<RectTransform>();
        SetCenterRect(winRt, new Vector2(0f, 0f), new Vector2(840f, 650f));
        Image winImg = winObj.AddComponent<Image>();
        ApplySprite(winImg, LoadSprite(SpriteSettingContainer), 2.5f, new Color(0.95f, 0.97f, 1f, 0.98f));

        // 상단 제목 글자
        TextMeshProUGUI titleTmp = CreateTMP("HeaderTitle", winObj.transform, font, "사운드 설정", 44f, FontStyles.Bold, new Color(0.72f, 0.95f, 1f, 1f), TextAlignmentOptions.Center);
        SetTopStretchRect(titleTmp.rectTransform, 90f, 90f, -34f, 68f);

        // 우상단 [X] 닫기 버튼
        Button closeBtn = CreateIconSquareButton("CloseButton", winObj.transform, "pink", LoadSprite(SpriteIconClose), new Vector2(72f, 72f));
        RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 1f);
        closeRt.anchorMax = new Vector2(1f, 1f);
        closeRt.pivot = new Vector2(1f, 1f);
        closeRt.anchoredPosition = new Vector2(-36f, -34f);

        // 상단 구분선
        CreateDivider("TopDivider", winObj.transform, -112f, 690f);

        // 슬라이더 묶음 그룹 (음소거 시 반투명 시각 처리용 CanvasGroup)
        GameObject slidersGroupObj = CreateUIObject("SlidersGroup", winObj.transform);
        RectTransform sgRt = slidersGroupObj.GetComponent<RectTransform>();
        sgRt.anchorMin = new Vector2(0.5f, 1f);
        sgRt.anchorMax = new Vector2(0.5f, 1f);
        sgRt.pivot = new Vector2(0.5f, 1f);
        sgRt.anchoredPosition = new Vector2(0f, -140f);
        sgRt.sizeDelta = new Vector2(720f, 200f);
        CanvasGroup slidersGroup = slidersGroupObj.AddComponent<CanvasGroup>();

        // BGM 볼륨 행
        Slider bgmSlider;
        TextMeshProUGUI bgmPctText;
        Image bgmIconImg;
        BuildVolumeRow(
            "BgmRow", slidersGroupObj.transform, -44f, font,
            "배경음 (BGM)", LoadSprite(SpriteIconMusicOn),
            new Color(0.32f, 0.86f, 1f, 1f),
            out bgmIconImg, out bgmSlider, out bgmPctText
        );

        // SFX 볼륨 행
        Slider sfxSlider;
        TextMeshProUGUI sfxPctText;
        Image sfxIconImg;
        BuildVolumeRow(
            "SfxRow", slidersGroupObj.transform, -138f, font,
            "효과음 (SFX)", LoadSprite(SpriteIconSfxOn),
            new Color(0.42f, 0.95f, 0.72f, 1f),
            out sfxIconImg, out sfxSlider, out sfxPctText
        );

        // 전체 음소거 토글 행
        GameObject muteRow = CreateUIObject("MuteRow", winObj.transform);
        RectTransform muteRowRt = muteRow.GetComponent<RectTransform>();
        muteRowRt.anchorMin = new Vector2(0.5f, 1f);
        muteRowRt.anchorMax = new Vector2(0.5f, 1f);
        muteRowRt.pivot = new Vector2(0.5f, 1f);
        muteRowRt.anchoredPosition = new Vector2(0f, -360f);
        muteRowRt.sizeDelta = new Vector2(690f, 76f);

        TextMeshProUGUI muteLabel = CreateTMP("MuteLabel", muteRow.transform, font, "전체 음소거", 30f, FontStyles.Bold, new Color(0.92f, 0.96f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
        RectTransform muteLabelRt = muteLabel.rectTransform;
        muteLabelRt.anchorMin = new Vector2(0f, 0.5f);
        muteLabelRt.anchorMax = new Vector2(0f, 0.5f);
        muteLabelRt.pivot = new Vector2(0f, 0.5f);
        muteLabelRt.anchoredPosition = new Vector2(64f, 0f);
        muteLabelRt.sizeDelta = new Vector2(220f, 54f);

        // 체크박스형 토글 (Space Exploration GUI Kit)
        GameObject toggleObj = CreateUIObject("MuteToggle", muteRow.transform);
        RectTransform toggleRt = toggleObj.GetComponent<RectTransform>();
        toggleRt.anchorMin = new Vector2(0f, 0.5f);
        toggleRt.anchorMax = new Vector2(0f, 0.5f);
        toggleRt.pivot = new Vector2(0f, 0.5f);
        toggleRt.anchoredPosition = new Vector2(304f, 0f);
        toggleRt.sizeDelta = new Vector2(64f, 64f);

        Image toggleBg = toggleObj.AddComponent<Image>();
        ApplySprite(toggleBg, LoadSprite(SpriteCheckEmpty), 1f, Color.white);
        toggleBg.preserveAspect = true;

        GameObject checkObj = CreateUIObject("Checkmark", toggleObj.transform);
        StretchFull(checkObj.GetComponent<RectTransform>());
        Image checkImg = checkObj.AddComponent<Image>();
        ApplySprite(checkImg, LoadSprite(SpriteCheckTicked), 1f, Color.white);
        checkImg.preserveAspect = true;
        checkImg.raycastTarget = false;

        Toggle muteToggle = toggleObj.AddComponent<Toggle>();
        muteToggle.targetGraphic = toggleBg;
        muteToggle.graphic = checkImg;
        muteToggle.isOn = false;

        TextMeshProUGUI muteStateTmp = CreateTMP("MuteStateText", muteRow.transform, font, "소리 켜짐", 28f, FontStyles.Bold, new Color(0.85f, 0.95f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
        RectTransform muteStateRt = muteStateTmp.rectTransform;
        muteStateRt.anchorMin = new Vector2(0f, 0.5f);
        muteStateRt.anchorMax = new Vector2(0f, 0.5f);
        muteStateRt.pivot = new Vector2(0f, 0.5f);
        muteStateRt.anchoredPosition = new Vector2(390f, 0f);
        muteStateRt.sizeDelta = new Vector2(240f, 54f);

        // 하단 구분선
        CreateDivider("BottomDivider", winObj.transform, -456f, 690f);

        // 하단 버튼 영역 (HorizontalLayoutGroup)
        GameObject btnBar = CreateUIObject("ButtonBar", winObj.transform);
        RectTransform btnBarRt = btnBar.GetComponent<RectTransform>();
        btnBarRt.anchorMin = new Vector2(0.5f, 0f);
        btnBarRt.anchorMax = new Vector2(0.5f, 0f);
        btnBarRt.pivot = new Vector2(0.5f, 0f);
        btnBarRt.anchoredPosition = new Vector2(0f, 58f);
        btnBarRt.sizeDelta = new Vector2(700f, 96f);

        HorizontalLayoutGroup hlg = btnBar.AddComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 32f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        TextMeshProUGUI continueLabel;
        Button continueBtn = CreateTextButton("ContinueButton", btnBar.transform, font, "닫기", "medium", "blue", new Vector2(270f, 84f), 30f, out continueLabel);

        TextMeshProUGUI leaveLabel;
        Button leaveBtn = CreateTextButton("LeaveMatchButton", btnBar.transform, font, "로비로 나가기", "medium", "pink", new Vector2(310f, 84f), 28f, out leaveLabel);

        // SettingsPopupUI 컴포넌트 필드 바인딩
        SettingsPopupUI ctrl = root.GetComponent<SettingsPopupUI>();
        SerializedObject so = new SerializedObject(ctrl);
        SetObjRef(so, "titleText", titleTmp);
        SetObjRef(so, "closeButton", closeBtn);
        SetObjRef(so, "continueButton", continueBtn);
        SetObjRef(so, "dimBackgroundButton", dimBtn);

        SetObjRef(so, "bgmSlider", bgmSlider);
        SetObjRef(so, "bgmPercentText", bgmPctText);
        SetObjRef(so, "bgmIconImage", bgmIconImg);
        SetObjRef(so, "bgmOnSprite", LoadSprite(SpriteIconMusicOn));
        SetObjRef(so, "bgmOffSprite", LoadSprite(SpriteIconMusicOff));

        SetObjRef(so, "sfxSlider", sfxSlider);
        SetObjRef(so, "sfxPercentText", sfxPctText);
        SetObjRef(so, "sfxIconImage", sfxIconImg);
        SetObjRef(so, "sfxOnSprite", LoadSprite(SpriteIconSfxOn));
        SetObjRef(so, "sfxOffSprite", LoadSprite(SpriteIconSfxOff));

        SetObjRef(so, "muteToggle", muteToggle);
        SetObjRef(so, "muteStateText", muteStateTmp);
        SetObjRef(so, "slidersCanvasGroup", slidersGroup);

        so.FindProperty("showLeaveMatchButton").boolValue = false;
        SetObjRef(so, "leaveMatchButton", leaveBtn);
        SetObjRef(so, "leaveMatchLabel", leaveLabel);
        so.ApplyModifiedPropertiesWithoutUndo();

        // 프리팹 저장 및 임시 오브젝트 정리
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, SettingsPopupPrefabPath);
        Object.DestroyImmediate(root);
        return savedPrefab;
    }

    // BGM/SFX 슬라이더 한 행을 구축합니다.
    private static void BuildVolumeRow(
        string rowName, Transform parent, float posY, TMP_FontAsset font,
        string labelText, Sprite iconSprite, Color fillColor,
        out Image iconImg, out Slider slider, out TextMeshProUGUI pctText)
    {
        GameObject row = CreateUIObject(rowName, parent);
        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 1f);
        rowRt.anchorMax = new Vector2(0.5f, 1f);
        rowRt.pivot = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = new Vector2(0f, posY);
        rowRt.sizeDelta = new Vector2(690f, 72f);

        // 아이콘
        GameObject iconObj = CreateUIObject("Icon", row.transform);
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0f, 0.5f);
        iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(4f, 0f);
        iconRt.sizeDelta = new Vector2(46f, 46f);
        iconImg = iconObj.AddComponent<Image>();
        ApplySprite(iconImg, iconSprite, 1f, Color.white);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // 라벨
        TextMeshProUGUI lbl = CreateTMP("Label", row.transform, font, labelText, 27f, FontStyles.Bold, new Color(0.92f, 0.96f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
        RectTransform lblRt = lbl.rectTransform;
        lblRt.anchorMin = new Vector2(0f, 0.5f);
        lblRt.anchorMax = new Vector2(0f, 0.5f);
        lblRt.pivot = new Vector2(0f, 0.5f);
        lblRt.anchoredPosition = new Vector2(64f, 0f);
        lblRt.sizeDelta = new Vector2(215f, 52f);

        // 슬라이더
        GameObject sliderObj = CreateUIObject("Slider", row.transform);
        RectTransform sliderRt = sliderObj.GetComponent<RectTransform>();
        sliderRt.anchorMin = new Vector2(0f, 0.5f);
        sliderRt.anchorMax = new Vector2(0f, 0.5f);
        sliderRt.pivot = new Vector2(0f, 0.5f);
        sliderRt.anchoredPosition = new Vector2(288f, 0f);
        sliderRt.sizeDelta = new Vector2(305f, 38f);

        // 슬라이더 배경
        GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
        StretchFull(bgObj.GetComponent<RectTransform>());
        Image bgImg = bgObj.AddComponent<Image>();
        ApplySprite(bgImg, LoadSprite(SpriteSoundBarBg), 2.5f, Color.white);

        // 채움 영역
        GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
        RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
        fillAreaRt.anchorMin = Vector2.zero;
        fillAreaRt.anchorMax = Vector2.one;
        fillAreaRt.offsetMin = new Vector2(8f, 6f);
        fillAreaRt.offsetMax = new Vector2(-8f, -6f);

        GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
        RectTransform fillRt = fillObj.GetComponent<RectTransform>();
        StretchFull(fillRt);
        Image fillImg = fillObj.AddComponent<Image>();
        ApplySprite(fillImg, LoadSprite(SpriteSoundBarFill), 2.5f, fillColor);

        // 핸들 영역
        GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
        RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
        handleAreaRt.anchorMin = Vector2.zero;
        handleAreaRt.anchorMax = Vector2.one;
        handleAreaRt.offsetMin = new Vector2(14f, 0f);
        handleAreaRt.offsetMax = new Vector2(-14f, 0f);

        GameObject handleObj = CreateUIObject("Handle", handleArea.transform);
        RectTransform handleRt = handleObj.GetComponent<RectTransform>();
        handleRt.sizeDelta = new Vector2(32f, 48f);
        Image handleImg = handleObj.AddComponent<Image>();
        ApplySprite(handleImg, LoadSprite(SpriteSliderHandle), 1f, Color.white);
        handleImg.preserveAspect = true;

        slider = sliderObj.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0.5f;
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handleImg;

        // 퍼센트 수치 글자
        pctText = CreateTMP("PercentText", row.transform, font, "50%", 27f, FontStyles.Bold, new Color(0.75f, 0.94f, 1f, 1f), TextAlignmentOptions.MidlineRight);
        RectTransform pctRt = pctText.rectTransform;
        pctRt.anchorMin = new Vector2(1f, 0.5f);
        pctRt.anchorMax = new Vector2(1f, 0.5f);
        pctRt.pivot = new Vector2(1f, 0.5f);
        pctRt.anchoredPosition = new Vector2(-4f, 0f);
        pctRt.sizeDelta = new Vector2(88f, 52f);
    }

    // =========================================================================
    // 2. TitleScene 셋업 (26단계: 브롤스타즈 스타일 미니멀 영웅 군집 스테이지 + ARENA STARS 로고 + 오디오)
    // =========================================================================
    private static void SetupTitleSceneInternal(GameObject settingsPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        TMP_FontAsset font = LoadFont();

        // 2-1. SceneTransitionManager 배치 (DontDestroyOnLoad 싱글톤)
        SceneTransitionManager transitionMgr = Object.FindAnyObjectByType<SceneTransitionManager>();
        if (transitionMgr == null)
        {
            GameObject go = new GameObject("SceneTransitionManager");
            transitionMgr = go.AddComponent<SceneTransitionManager>();
        }
        SerializedObject trSo = new SerializedObject(transitionMgr);
        SetObjRef(trSo, "labelFont", font);
        trSo.ApplyModifiedPropertiesWithoutUndo();

        // 2-2. AudioManager 타이틀/보스/UI SFX 자동 바인딩 + NetworkManager 안전 구역 머티리얼/셰이더 연결
        WireAudioManagerInScene(true);
        WireNetworkAndArenaVisualAssets();

        // 2-3. 우주 SF 스카이박스 / 스튜디오 키라이트 / 은은한 원경 안개 설정
        ConfigureSciFiRenderSettings(0.0065f);
        ConfigureDirectionalLight(new Vector3(34f, -24f, 0f), new Color(0.95f, 0.97f, 1f, 1f), 1.05f);

        // 2-4. 3D 원형 SF 무대 발판 + 은은한 아레나 바닥/후방 실루엣 + 5인 총기 영웅 군집 구축
        // (거대 보스 · 드론 2기 · VORTEX/텍스트 네온 사인은 제외해 영웅 5인이 주인공으로 돋보이게 구성)
        DestroyExistingRoot("TitleDiorama_Root");
        GameObject dioramaRoot = new GameObject("TitleDiorama_Root");
        Transform rootTf = dioramaRoot.transform;

        // 우주 별빛 및 성운 먼지 파티클 배치
        CreateStarfieldVFX(rootTf, 42f);

        // 은은한 SF 아레나 바닥 타일 (Y=0) + 일체형 3D 입체 원형 SF 무대 발판 (상단 Y=0.14)
        BuildArenaFloorPatch(rootTf, new Vector3(0f, 0f, 1.5f), 5, 3, 4f);
        Vector3 titleStageCenter = new Vector3(0f, 0f, 0.30f);
        const float titleStageTopY = 0.14f;
        BuildCircularSciFiStage("HeroStagePedestal", rootTf, titleStageCenter, 8.6f, 4.6f, titleStageTopY);

        // 깔끔한 후방 무대 실루엣 (아레나 벽 · 좌우 기둥 · 곡면 배리어 · 후방 에너지 아치, 텍스트 네온 제외)
        PlacePrefab(Wall21APath, "BackWall_Center", rootTf, new Vector3(0f, 0f, 8.8f), new Vector3(0f, 180f, 0f), Vector3.one * 1.25f);
        PlacePrefab(Wall21APath, "BackWall_Left", rootTf, new Vector3(-7.4f, 0f, 7.6f), new Vector3(0f, 155f, 0f), Vector3.one * 1.15f);
        PlacePrefab(Wall21APath, "BackWall_Right", rootTf, new Vector3(7.4f, 0f, 7.6f), new Vector3(0f, -155f, 0f), Vector3.one * 1.15f);
        PlacePrefab(Pillar1APath, "Pillar_Left", rootTf, new Vector3(-5.2f, 0f, 4.8f), Vector3.zero, Vector3.one);
        PlacePrefab(Pillar1BPath, "Pillar_Right", rootTf, new Vector3(5.2f, 0f, 4.8f), Vector3.zero, Vector3.one);
        PlacePrefab(BarrierRoundPath, "Barrier_FrontLeft", rootTf, new Vector3(-5.2f, 0f, -0.8f), new Vector3(0f, 32f, 0f), Vector3.one);
        PlacePrefab(BarrierRoundPath, "Barrier_FrontRight", rootTf, new Vector3(5.2f, 0f, -0.8f), new Vector3(0f, -32f, 0f), Vector3.one);
        PlacePrefab(ForceFieldPath, "StageArch_EnergyGate", rootTf, new Vector3(0f, 0.02f, 7.2f), Vector3.zero, new Vector3(1.55f, 1.05f, 1.0f));

        // 5인 영웅 V자 대형 배치 (전원 원형 무대 상단 Y=0.14 중앙 안착 + 전원 SF 총기 무장 + Idle 포즈 사전 샘플링)
        // 1) 중앙 메인 주인공 (Player.prefab — SM_Blaster_2_A_SW 장착)
        GameObject leadHero = PlacePrefab(PlayerPrefabPath, "Hero_01_LeadStar", rootTf, new Vector3(0f, titleStageTopY, -0.35f), new Vector3(0f, 176f, 0f), Vector3.one * 1.15f);
        ConfigureHeroDioramaActor(leadHero, false, 0.00f, 1.00f, 1.8f, 4.0f, 5.0f, 8.5f);

        // 2) 좌전열 기사 (SF 블래스터 1 장착)
        GameObject knight = PlacePrefab(HeroKnightPath, "Hero_02_Knight", rootTf, new Vector3(-1.45f, titleStageTopY, 0.20f), new Vector3(0f, 158f, 0f), Vector3.one * 1.04f);
        AttachBlasterToRightHand(knight, Blaster1Path);
        ConfigureHeroDioramaActor(knight, true, 0.22f, 0.96f, 2.8f, 5.8f, 6.0f, 9.8f);

        // 3) 우전열 마법사 (SF 블래스터 3 장착)
        GameObject mage = PlacePrefab(HeroMagePath, "Hero_03_Mage", rootTf, new Vector3(1.45f, titleStageTopY, 0.20f), new Vector3(0f, -158f, 0f), Vector3.one * 1.04f);
        AttachBlasterToRightHand(mage, Blaster3Path);
        ConfigureHeroDioramaActor(mage, true, 0.45f, 1.04f, 3.4f, 6.6f, 6.2f, 10.2f);

        // 4) 좌후열 레인저 (SF 블래스터 4 장착)
        GameObject ranger = PlacePrefab(HeroRangerPath, "Hero_04_Ranger", rootTf, new Vector3(-2.70f, titleStageTopY, 0.80f), new Vector3(0f, 148f, 0f), Vector3.one * 0.98f);
        AttachBlasterToRightHand(ranger, Blaster4Path);
        ConfigureHeroDioramaActor(ranger, true, 0.68f, 0.94f, 4.2f, 7.4f, 6.8f, 11.0f);

        // 5) 우후열 로그 (SF 블래스터 5 장착)
        GameObject rogue = PlacePrefab(HeroRogueHoodedPath, "Hero_05_Rogue", rootTf, new Vector3(2.70f, titleStageTopY, 0.80f), new Vector3(0f, -148f, 0f), Vector3.one * 0.98f);
        AttachBlasterToRightHand(rogue, Blaster5Path);
        ConfigureHeroDioramaActor(rogue, true, 0.85f, 1.07f, 2.2f, 5.2f, 5.5f, 9.2f);

        // 무대 스튜디오 조명 + 후방 건축 글로우 (전면 필 + 좌 시안 림 + 우 골드 림 + 후방 바이올렛)
        CreatePointLight("StudioLight_FrontFill", rootTf, new Vector3(0f, 3.2f, -4.6f), new Color(0.78f, 0.91f, 1f, 1f), 4.8f, 16f);
        CreatePointLight("StudioLight_RimCyan", rootTf, new Vector3(-5.0f, 3.6f, 4.2f), new Color(0.24f, 0.86f, 1f, 1f), 8.0f, 18f);
        CreatePointLight("StudioLight_RimGold", rootTf, new Vector3(5.0f, 3.6f, 4.2f), new Color(1f, 0.58f, 0.24f, 1f), 8.0f, 18f);
        CreatePointLight("StudioLight_BackViolet", rootTf, new Vector3(0f, 4.8f, 6.2f), new Color(0.54f, 0.36f, 1f, 1f), 6.0f, 20f);

        // 2-5. 와이드 스튜디오 카메라 프레이밍 (상단 로고·하단 로그인 도크와 겹치지 않게 중앙 황금 비율 배치)
        Camera mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.fieldOfView = 42f;
            mainCam.farClipPlane = 120f;
            mainCam.transform.position = new Vector3(0f, 2.55f, -8.55f);
            mainCam.transform.LookAt(new Vector3(0f, 1.25f, 0.35f));

            BackdropCameraController camCtrl = mainCam.GetComponent<BackdropCameraController>();
            if (camCtrl == null) camCtrl = mainCam.gameObject.AddComponent<BackdropCameraController>();
            camCtrl.ConfigurePanAndSway(new Vector3(0f, 2.55f, -8.55f), new Vector3(0f, 1.25f, 0.35f), 0.42f, 0.06f, 0.10f);
            EditorUtility.SetDirty(camCtrl);
        }

        // 2-6. 대담한 'ARENA STARS' 2D 타이틀 로고 + 하단 슬림 로그인 도크 리뉴얼
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        TitleUIManager titleMgr = Object.FindAnyObjectByType<TitleUIManager>();
        if (canvas != null)
        {
            EnsureStandardCanvasScaler(canvas);
            Transform uiRoot = titleMgr != null ? titleMgr.transform : canvas.transform;

            // 재실행 시 기존 TitleText 가 함께 파괴되지 않도록 먼저 uiRoot 로 대피시킵니다.
            TextMeshProUGUI titleText = FindChildComponent<TextMeshProUGUI>(uiRoot, "TitleText");
            if (titleText != null) titleText.transform.SetParent(uiRoot, false);

            Transform oldLogoRoot = uiRoot.Find("TitleLogoRoot");
            if (oldLogoRoot != null) Object.DestroyImmediate(oldLogoRoot.gameObject);

            // 상단 로고 헤더 컨테이너 (미세 호흡 연출 대상)
            GameObject logoRootObj = CreateUIObject("TitleLogoRoot", uiRoot);
            RectTransform logoRootRt = logoRootObj.GetComponent<RectTransform>();
            logoRootRt.anchorMin = new Vector2(0.5f, 1f);
            logoRootRt.anchorMax = new Vector2(0.5f, 1f);
            logoRootRt.pivot = new Vector2(0.5f, 1f);
            logoRootRt.anchoredPosition = new Vector2(0f, -34f);
            logoRootRt.sizeDelta = new Vector2(1180f, 180f);

            // 좌우 별빛 / 유성 장식 (2D UI 와 3D 영웅의 브롤스타즈식 경쾌한 조화)
            CreateLogoAccent("LogoSparkleLeft", logoRootObj.transform, LoadSprite(SpriteSparkle), new Vector2(-430f, -54f), new Vector2(64f, 64f), 16f, new Color(1f, 0.90f, 0.35f, 0.95f));
            CreateLogoAccent("LogoSparkleRight", logoRootObj.transform, LoadSprite(SpriteSparkle), new Vector2(430f, -44f), new Vector2(54f, 54f), -18f, new Color(0.45f, 0.94f, 1f, 0.95f));
            CreateLogoAccent("LogoStarTrail", logoRootObj.transform, LoadSprite(SpriteShootingStarBlue), new Vector2(0f, -158f), new Vector2(540f, 22f), 0f, new Color(0.45f, 0.90f, 1f, 0.55f));

            // 대담한 'ARENA STARS' 메인 타이틀 텍스트 (골드↔화이트 그라데이션 + 굵은 외곽선 + 그림자)
            if (titleText == null)
            {
                titleText = CreateTMP("TitleText", logoRootObj.transform, font, "ARENA STARS", 104f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            }
            else
            {
                titleText.transform.SetParent(logoRootObj.transform, false);
                if (font != null) titleText.font = font;
                titleText.text = "ARENA STARS";
                titleText.fontSize = 104f;
                titleText.fontStyle = FontStyles.Bold;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.raycastTarget = false;
            }
            titleText.color = Color.white;
            titleText.characterSpacing = 6f;
            titleText.enableVertexGradient = true;
            titleText.colorGradient = new VertexGradient(
                new Color32(255, 250, 210, 255), // 상단 좌: 밝은 스타 화이트-골드
                new Color32(255, 245, 185, 255), // 상단 우
                new Color32(255, 190, 45, 255),  // 하단 좌: 생동감 있는 골드 앰버
                new Color32(255, 152, 35, 255)   // 하단 우
            );
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -6f);
            titleRt.sizeDelta = new Vector2(1140f, 126f);

            Outline titleOutline = titleText.GetComponent<Outline>();
            if (titleOutline == null) titleOutline = titleText.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = new Color32(7, 16, 44, 255);
            titleOutline.effectDistance = new Vector2(4f, -4f);

            Shadow titleShadow = titleText.GetComponent<Shadow>();
            if (titleShadow == null) titleShadow = titleText.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color32(2, 6, 20, 210);
            titleShadow.effectDistance = new Vector2(0f, -8f);

            // 서브타이틀 배지 텍스트
            TextMeshProUGUI subtitleTmp = CreateTMP("SubtitleText", logoRootObj.transform, font, "GALACTIC 6P ACTION BATTLE ROYALE", 24f, FontStyles.Bold, new Color(0.62f, 0.93f, 1f, 0.96f), TextAlignmentOptions.Center);
            subtitleTmp.characterSpacing = 8f;
            RectTransform subRt = subtitleTmp.rectTransform;
            subRt.anchorMin = new Vector2(0.5f, 1f);
            subRt.anchorMax = new Vector2(0.5f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -128f);
            subRt.sizeDelta = new Vector2(960f, 38f);

            // 하단 슬림 가로형 로그인 도크 (높이 186px 만 사용해 중앙 5인 영웅 군집을 절대 가리지 않음)
            Transform existingCard = uiRoot.Find("TitleLoginCard");
            if (existingCard != null) Object.DestroyImmediate(existingCard.gameObject);
            GameObject cardObj = CreateUIObject("TitleLoginCard", uiRoot);
            cardObj.transform.SetAsFirstSibling();
            RectTransform cardRt = cardObj.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0f);
            cardRt.anchorMax = new Vector2(0.5f, 0f);
            cardRt.pivot = new Vector2(0.5f, 0f);
            cardRt.anchoredPosition = new Vector2(0f, 34f);
            cardRt.sizeDelta = new Vector2(940f, 186f);
            Image cardImg = cardObj.AddComponent<Image>();
            ApplySprite(cardImg, LoadSprite(SpriteLoginContainer), 2.5f, new Color32(8, 16, 38, 224));
            cardImg.raycastTarget = false;

            // 좌측: 닉네임 입력칸
            TMP_InputField nickInput = FindChildComponent<TMP_InputField>(uiRoot, "NicknameInput");
            if (nickInput != null)
            {
                RectTransform rt = nickInput.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(-175f, 114f);
                rt.sizeDelta = new Vector2(510f, 76f);
                Image inputImg = nickInput.GetComponent<Image>();
                if (inputImg != null)
                {
                    ApplySprite(inputImg, LoadSprite(SpriteInputSelected), 2.5f, Color.white);
                }
            }

            // 우측: 선명한 골드 [게임 시작] 버튼 (4-State 스프라이트)
            Button connectBtn = FindChildComponent<Button>(uiRoot, "ConnectButton");
            if (connectBtn != null)
            {
                RectTransform rt = connectBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(268f, 110f);
                rt.sizeDelta = new Vector2(320f, 84f);
                ApplyButtonSprites(connectBtn, "large", "yellow-sparkle");

                TextMeshProUGUI btnLbl = FindChildComponent<TextMeshProUGUI>(connectBtn.transform, "ConnectButtonLabel");
                if (btnLbl != null)
                {
                    btnLbl.text = "게임 시작";
                    btnLbl.fontSize = 32f;
                    btnLbl.fontStyle = FontStyles.Bold;
                }
            }

            // 도크 하단 한 줄 상태 안내 문구
            TextMeshProUGUI statusText = FindChildComponent<TextMeshProUGUI>(uiRoot, "StatusText");
            if (statusText != null)
            {
                RectTransform rt = statusText.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 52f);
                rt.sizeDelta = new Vector2(860f, 40f);
                statusText.fontSize = 22f;
                statusText.alignment = TextAlignmentOptions.Center;
            }

            // 우상단 설정 버튼 + SettingsPopup 배치 및 연결
            Button settingsBtn = CreateOrReplaceTopRightSettingsButton(uiRoot, new Vector2(-44f, -38f), new Vector2(82f, 82f));
            SettingsPopupUI settingsPopup = InstantiateOrReplaceSettingsPopup(uiRoot, settingsPrefab, false);

            if (titleMgr != null)
            {
                SerializedObject so = new SerializedObject(titleMgr);
                SetObjRef(so, "titleText", titleText);
                SetObjRef(so, "subtitleText", subtitleTmp);
                SetObjRef(so, "titleLogoRoot", logoRootRt);
                so.FindProperty("gameTitle").stringValue = "ARENA STARS";
                so.FindProperty("gameSubtitle").stringValue = "GALACTIC 6P ACTION BATTLE ROYALE";
                SetObjRef(so, "settingsButton", settingsBtn);
                SetObjRef(so, "settingsPopup", settingsPopup);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(titleMgr);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // =========================================================================
    // 3. LobbyScene 셋업 (브롤스타즈 스타일 미니멀 단일 영웅 스테이지 + UI 스킨 + 설정 팝업)
    // =========================================================================
    private static void SetupLobbySceneInternal(GameObject settingsPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);

        // 3-1. 우주 스카이박스 / 스튜디오 키라이트 / 은은한 격납고 깊이감 안개
        ConfigureSciFiRenderSettings(0.0075f);
        ConfigureDirectionalLight(new Vector3(36f, -24f, 0f), new Color(0.90f, 0.95f, 1f, 1f), 1.0f);

        // 3-2. 입체 원형 SF 무대 + 은은한 격납고 바닥/후방 아치 실루엣 (보스·드론·VORTEX 네온 제외)
        DestroyExistingRoot("LobbyDiorama_Root");
        GameObject dioramaRoot = new GameObject("LobbyDiorama_Root");
        Transform rootTf = dioramaRoot.transform;

        // 우주 별빛 파티클 배치
        CreateStarfieldVFX(rootTf, 40f);

        // SF 아레나 격납고 바닥 타일 (Y=0) + 일체형 3D 입체 원형 영웅 발판 (직경 3.2m, 상단 Y=0.14)
        BuildArenaFloorPatch(rootTf, new Vector3(0f, 0f, 2.0f), 5, 4, 4f);
        Vector3 lobbyStageCenter = new Vector3(-1.45f, 0f, 0f);
        const float lobbyStageTopY = 0.14f;
        BuildCircularSciFiStage("HeroPedestal", rootTf, lobbyStageCenter, 3.2f, 3.2f, lobbyStageTopY);

        // 깔끔한 후방 격납고 실루엣 (벽 · 기둥 · 곡면 배리어 · 에너지 게이트, Neon_Circle_2 VORTEX 및 텍스트 사인 제외)
        PlacePrefab(Wall21APath, "HangarWall_Center", rootTf, new Vector3(-0.5f, 0f, 8.8f), new Vector3(0f, 180f, 0f), Vector3.one * 1.25f);
        PlacePrefab(Pillar1APath, "HangarPillar_Left", rootTf, new Vector3(-4.8f, 0f, 4.2f), Vector3.zero, Vector3.one);
        PlacePrefab(Pillar1BPath, "HangarPillar_Right", rootTf, new Vector3(5.2f, 0f, 4.8f), Vector3.zero, Vector3.one);
        PlacePrefab(BarrierRoundPath, "HangarBarrier_Right", rootTf, new Vector3(3.6f, 0f, 2.8f), new Vector3(0f, -35f, 0f), Vector3.one * 0.95f);
        PlacePrefab(ForceFieldPath, "HangarForceField", rootTf, new Vector3(-1.45f, 0.02f, 5.4f), Vector3.zero, Vector3.one * 0.95f);

        // 중앙 메인 히어로 캐릭터 1기 (원형 무대 정중앙 Y=0.14 안착 + Idle 포즈 사전 샘플링)
        GameObject hero = PlacePrefab(PlayerPrefabPath, "Lobby_PlayerHero", rootTf, new Vector3(lobbyStageCenter.x, lobbyStageTopY, lobbyStageCenter.z), new Vector3(0f, 164f, 0f), Vector3.one * 1.15f);
        ConfigureHeroDioramaActor(hero, false, 0.0f, 1.0f, 2.5f, 5.5f, 6.5f, 10.5f);

        // 히어로 스포트라이트 + 후방 격납고 림 글로우
        CreatePointLight("StudioLight_LobbyFront", rootTf, new Vector3(-1.5f, 3.3f, -3.0f), new Color(0.72f, 0.92f, 1f, 1f), 6.2f, 14f);
        CreatePointLight("StudioLight_LobbyRimCyan", rootTf, new Vector3(-3.8f, 3.0f, 2.6f), new Color(0.28f, 0.86f, 1f, 1f), 7.5f, 14f);
        CreatePointLight("StudioLight_LobbyRimGold", rootTf, new Vector3(1.8f, 3.4f, 3.4f), new Color(1f, 0.62f, 0.28f, 1f), 6.0f, 16f);
        CreatePointLight("StudioLight_HangarBack", rootTf, new Vector3(-0.8f, 4.4f, 6.6f), new Color(0.48f, 0.36f, 1f, 1f), 6.5f, 18f);

        // 3-3. 메인 카메라에 BackdropCameraController 설정
        BackdropCameraController camCtrl = null;
        Camera mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.fieldOfView = 44f;
            mainCam.farClipPlane = 120f;
            mainCam.transform.position = new Vector3(0.35f, 2.20f, -5.2f);
            mainCam.transform.LookAt(new Vector3(-0.55f, 1.25f, 0.25f));

            camCtrl = mainCam.GetComponent<BackdropCameraController>();
            if (camCtrl == null) camCtrl = mainCam.gameObject.AddComponent<BackdropCameraController>();
            camCtrl.ConfigurePanAndSway(new Vector3(0.35f, 2.20f, -5.2f), new Vector3(-0.55f, 1.25f, 0.25f), 0.45f, 0.08f, 0.12f);
            EditorUtility.SetDirty(camCtrl);
        }

        // 3-4. LobbyScene UI 스킨 고도화 + Match=0.5 보정 + 설정 버튼/팝업 배치
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        LobbyUIManager lobbyMgr = Object.FindAnyObjectByType<LobbyUIManager>();
        if (canvas != null)
        {
            EnsureStandardCanvasScaler(canvas);                         // 기존 Match=0 -> 프로젝트 표준 0.5 로 통일!
            Transform uiRoot = lobbyMgr != null ? lobbyMgr.transform : canvas.transform;

            // 좌상단 프로필 배지 배경
            Transform existingProfileBg = uiRoot.Find("ProfileBadgeBg");
            if (existingProfileBg != null) Object.DestroyImmediate(existingProfileBg.gameObject);
            GameObject profileBg = CreateUIObject("ProfileBadgeBg", uiRoot);
            profileBg.transform.SetAsFirstSibling();
            RectTransform pbRt = profileBg.GetComponent<RectTransform>();
            pbRt.anchorMin = new Vector2(0f, 1f);
            pbRt.anchorMax = new Vector2(0f, 1f);
            pbRt.pivot = new Vector2(0f, 1f);
            pbRt.anchoredPosition = new Vector2(44f, -38f);
            pbRt.sizeDelta = new Vector2(520f, 88f);
            Image pbImg = profileBg.AddComponent<Image>();
            ApplySprite(pbImg, LoadSprite(SpriteProfileContainer), 2.5f, new Color(0.85f, 0.92f, 1f, 0.92f));
            pbImg.raycastTarget = false;

            GameObject personIcon = CreateUIObject("ProfileIcon", profileBg.transform);
            RectTransform piRt = personIcon.GetComponent<RectTransform>();
            piRt.anchorMin = new Vector2(0f, 0.5f);
            piRt.anchorMax = new Vector2(0f, 0.5f);
            piRt.pivot = new Vector2(0f, 0.5f);
            piRt.anchoredPosition = new Vector2(26f, 0f);
            piRt.sizeDelta = new Vector2(42f, 42f);
            Image piImg = personIcon.AddComponent<Image>();
            ApplySprite(piImg, LoadSprite(SpriteIconPerson), 1f, new Color(0.5f, 0.92f, 1f, 1f));
            piImg.preserveAspect = true;
            piImg.raycastTarget = false;

            // 프로필 텍스트를 배지 안쪽에 정렬
            TextMeshProUGUI profileText = FindChildComponent<TextMeshProUGUI>(uiRoot, "ProfileText");
            if (profileText != null)
            {
                RectTransform rt = profileText.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(126f, -52f);
                rt.sizeDelta = new Vector2(415f, 60f);
                profileText.alignment = TextAlignmentOptions.MidlineLeft;
                profileText.fontSize = 28f;
                profileText.color = new Color(0.92f, 0.97f, 1f, 1f);
            }

            // [매칭 시작] 버튼을 우하단 배치로 이동해 좌측 3D 히어로가 시원하게 보이도록 구성
            Button startBtn = FindChildComponent<Button>(uiRoot, "StartButton");
            if (startBtn != null)
            {
                RectTransform rt = startBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-72f, 84f);
                rt.sizeDelta = new Vector2(480f, 124f);
                ApplyButtonSprites(startBtn, "large", "yellow-sparkle");

                // 버튼 좌측 로켓 아이콘 추가 (중복 방지)
                Transform oldRocket = startBtn.transform.Find("StartRocketIcon");
                if (oldRocket != null) Object.DestroyImmediate(oldRocket.gameObject);
                GameObject rocketObj = CreateUIObject("StartRocketIcon", startBtn.transform);
                RectTransform rRt = rocketObj.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(0f, 0.5f);
                rRt.anchorMax = new Vector2(0f, 0.5f);
                rRt.pivot = new Vector2(0f, 0.5f);
                rRt.anchoredPosition = new Vector2(42f, 2f);
                rRt.sizeDelta = new Vector2(46f, 46f);
                Image rImg = rocketObj.AddComponent<Image>();
                ApplySprite(rImg, LoadSprite(SpriteIconRocket), 1f, Color.white);
                rImg.preserveAspect = true;
                rImg.raycastTarget = false;
            }

            // 상태 안내 문구를 시작 버튼 바로 위에 정렬
            TextMeshProUGUI statusText = FindChildComponent<TextMeshProUGUI>(uiRoot, "StatusText");
            if (statusText != null)
            {
                RectTransform rt = statusText.rectTransform;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-72f, 224f);
                rt.sizeDelta = new Vector2(680f, 54f);
                statusText.alignment = TextAlignmentOptions.MidlineRight;
                statusText.fontSize = 26f;
            }

            // 매칭 오버레이의 [매칭 취소] 버튼 4-State 스프라이트 완성
            Transform overlayTf = uiRoot.Find("MatchingOverlay");
            if (overlayTf != null)
            {
                Image overlayImg = overlayTf.GetComponent<Image>();
                if (overlayImg != null && overlayImg.sprite == null)
                {
                    ApplySprite(overlayImg, LoadSprite(SpritePauseContainer), 2.5f, new Color(0.92f, 0.95f, 1f, 0.96f));
                }
                Button cancelBtn = FindChildComponent<Button>(overlayTf, "CancelButton");
                if (cancelBtn != null)
                {
                    ApplyButtonSprites(cancelBtn, "medium", "pink");
                }
            }

            // 우상단 설정 버튼 + SettingsPopup 배치 및 LobbyUIManager 연결
            Button settingsBtn = CreateOrReplaceTopRightSettingsButton(uiRoot, new Vector2(-48f, -40f), new Vector2(86f, 86f));
            SettingsPopupUI settingsPopup = InstantiateOrReplaceSettingsPopup(uiRoot, settingsPrefab, false);

            if (lobbyMgr != null)
            {
                SerializedObject so = new SerializedObject(lobbyMgr);
                SetObjRef(so, "settingsButton", settingsBtn);
                SetObjRef(so, "settingsPopup", settingsPopup);
                SetObjRef(so, "backdropCamera", camCtrl);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(lobbyMgr);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // =========================================================================
    // 4. Game_BattleRoyale 셋업 (우상단 설정 버튼 + 논스톱 설정 팝업)
    // =========================================================================
    private static void SetupGameSceneInternal(GameObject settingsPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // 인게임 씬에 AudioManager / NetworkManager / ArenaManager 가 직접 배치된 경우에도 사운드·안전 구역 머티리얼을 동기화합니다.
        WireAudioManagerInScene(false);
        WireNetworkAndArenaVisualAssets();

        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        BattleHUDManager hudMgr = Object.FindAnyObjectByType<BattleHUDManager>();
        if (canvas != null)
        {
            EnsureStandardCanvasScaler(canvas);
            Transform uiRoot = hudMgr != null ? hudMgr.transform : canvas.transform;

            // 우상단 안전 영역에 컴팩트 설정 버튼 배치 (상단 중앙 타이머·하단 조이스틱과 간섭 없음)
            Button settingsBtn = CreateOrReplaceTopRightSettingsButton(uiRoot, new Vector2(-36f, -30f), new Vector2(80f, 80f));

            // 논스톱 설정 팝업 배치 (인게임에서는 [로비로 나가기] 버튼 활성화)
            SettingsPopupUI settingsPopup = InstantiateOrReplaceSettingsPopup(uiRoot, settingsPrefab, true);

            // MatchEndPanel 이 있다면 결과창이 설정 팝업보다 위에 오도록 순서 정리
            Transform matchEndTf = uiRoot.Find("MatchEndPanel");
            if (matchEndTf != null)
            {
                matchEndTf.SetAsLastSibling();
            }

            if (hudMgr != null)
            {
                SerializedObject so = new SerializedObject(hudMgr);
                SetObjRef(so, "settingsButton", settingsBtn);
                SetObjRef(so, "settingsPopup", settingsPopup);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hudMgr);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // =========================================================================
    // 우주 스카이박스(SpaceSkyBox.mat) 및 별빛 파티클(StarfieldVFX) 구축 도우미
    // =========================================================================
    private static Material ConfigureSpaceSkyboxMaterial()
    {
        EnsureFolderExists("Assets/_Projects/Art", "Sky");
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SpaceSkyMatPath);
        Shader procShader = Shader.Find("Skybox/Procedural");

        if (skyMat == null)
        {
            skyMat = new Material(procShader != null ? procShader : Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(skyMat, SpaceSkyMatPath);
        }
        else if (procShader != null && skyMat.shader != procShader)
        {
            skyMat.shader = procShader;
        }

        // Procedural Skybox 세부 파라미터를 깊은 우주 남색 톤으로 세팅합니다.
        skyMat.SetFloat("_SunDisk", 0f);                                // Sun = None
        skyMat.DisableKeyword("_SUNDISK_SIMPLE");
        skyMat.DisableKeyword("_SUNDISK_HIGH_QUALITY");
        skyMat.EnableKeyword("_SUNDISK_NONE");
        skyMat.SetFloat("_AtmosphereThickness", 0.15f);                 // Atmosphere Thickness = 0.15
        skyMat.SetColor("_SkyTint", new Color32(8, 12, 36, 255));       // Sky Tint = #080C24
        skyMat.SetColor("_GroundColor", new Color32(4, 6, 18, 255));    // Ground = #040612
        skyMat.SetFloat("_Exposure", 0.5f);                             // Exposure = 0.5

        EditorUtility.SetDirty(skyMat);
        return skyMat;
    }

    // 둥글고 부드럽게 빛나는 별빛 텍스처(StarGlowDot.png)와 URP 가산 혼합 파티클 머티리얼(StarfieldParticle.mat)을 준비합니다.
    private static Material EnsureStarfieldMaterial()
    {
        EnsureFolderExists("Assets/_Projects/Art", "Sky");

        // 1. 부드러운 원형 글로우 텍스처(64x64 PNG)가 없으면 생성합니다.
        Texture2D starTex = AssetDatabase.LoadAssetAtPath<Texture2D>(StarGlowTexPath);
        if (starTex == null)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    // 중심부는 선명하고 바깥쪽은 부드럽게 사라지는 별빛 프로파일입니다.
                    float alpha = Mathf.Pow(1f - dist, 2.3f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            System.IO.File.WriteAllBytes(StarGlowTexPath, png);
            AssetDatabase.ImportAsset(StarGlowTexPath, ImportAssetOptions.ForceSynchronousImport);

            TextureImporter importer = AssetImporter.GetAtPath(StarGlowTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            starTex = AssetDatabase.LoadAssetAtPath<Texture2D>(StarGlowTexPath);
        }

        // 2. URP Particles/Unlit 가산(Additive) 머티리얼을 생성 또는 갱신합니다.
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(StarfieldMatPath);
        Shader urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Shader fallbackShader = Shader.Find("Sprites/Default");
        Shader targetShader = urpParticleShader != null ? urpParticleShader : fallbackShader;

        if (mat == null)
        {
            mat = new Material(targetShader);
            AssetDatabase.CreateAsset(mat, StarfieldMatPath);
        }
        else if (targetShader != null && mat.shader != targetShader)
        {
            mat.shader = targetShader;
        }

        if (urpParticleShader != null && mat.shader == urpParticleShader)
        {
            // URP Particles/Unlit: Transparent(1) + Additive(2) + 안개 무시(_ReceiveFog = 0)
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_ColorMode", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_ReceiveFog", 0f);
            mat.SetColor("_BaseColor", Color.white);
            if (starTex != null) mat.SetTexture("_BaseMap", starTex);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            mat.color = Color.white;
            if (starTex != null) mat.mainTexture = starTex;
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // 디오라마 주변 구형(반경 35~45m) 공간에 흰색·시안(#7FDBFF)·연보라(#B388FF) 별빛과 성운 먼지를 생성합니다.
    private static void CreateStarfieldVFX(Transform parent, float sphereRadius)
    {
        Material starMat = EnsureStarfieldMaterial();
        float clampedRadius = Mathf.Clamp(sphereRadius, 35f, 45f);

        // 1. 주 별빛 레이어 (StarfieldVFX)
        GameObject starGo = new GameObject("StarfieldVFX");
        starGo.transform.SetParent(parent, false);
        starGo.transform.localPosition = new Vector3(0f, 4f, 4f);

        ParticleSystem ps = starGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 16f;
        main.loop = true;
        main.prewarm = true;                                            // 시작 순간부터 별빛이 우주 공간에 가득 차 있도록 Prewarm 활성화!
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.20f); // 우주 공간에서 아주 느리게 유영합니다.
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.46f);
        main.maxParticles = 480;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        // 흰색 · 시안(#7FDBFF) · 연보라(#B388FF) 계열의 무작위 별빛 팔레트
        Gradient startPalette = new Gradient();
        startPalette.mode = GradientMode.Fixed;
        startPalette.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0.34f),                           // 흰색 (#FFFFFF)
                new GradientColorKey(new Color32(127, 219, 255, 255), 0.68f),       // 시안 (#7FDBFF)
                new GradientColorKey(new Color32(179, 136, 255, 255), 1.00f)        // 연보라 (#B388FF)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.95f, 1f)
            }
        );
        ParticleSystem.MinMaxGradient startColor = new ParticleSystem.MinMaxGradient(startPalette);
        startColor.mode = ParticleSystemGradientMode.RandomColor;
        main.startColor = startColor;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 28f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = clampedRadius;                                   // 반경 35~45m 우주 구형 공간
        shape.radiusThickness = 0.62f;                                  // 카메라 바로 앞을 가리지 않도록 바깥 껍질 영역 위주로 분포

        // 부드러운 등장·반짝임(Twinkle)·소멸 곡선
        ParticleSystem.ColorOverLifetimeModule colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient twinkleAlpha = new Gradient();
        twinkleAlpha.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.0f, 0.00f),
                new GradientAlphaKey(1.0f, 0.14f),
                new GradientAlphaKey(0.42f, 0.36f),
                new GradientAlphaKey(1.0f, 0.56f),
                new GradientAlphaKey(0.48f, 0.78f),
                new GradientAlphaKey(0.92f, 0.88f),
                new GradientAlphaKey(0.0f, 1.00f)
            }
        );
        colOverLife.color = new ParticleSystem.MinMaxGradient(twinkleAlpha);

        ParticleSystem.SizeOverLifetimeModule sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0.0f, 0.55f),
            new Keyframe(0.25f, 1.0f),
            new Keyframe(0.55f, 0.78f),
            new Keyframe(0.80f, 1.05f),
            new Keyframe(1.0f, 0.45f)
        );
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // 아주 미세한 무중력 유영 노이즈
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.14f;
        noise.frequency = 0.15f;
        noise.scrollSpeed = 0.04f;

        ParticleSystemRenderer renderer = starGo.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = starMat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // 2. 은은한 성운 먼지 보조 레이어 (StarfieldVFX 자식)
        GameObject nebulaGo = new GameObject("NebulaDustVFX");
        nebulaGo.transform.SetParent(starGo.transform, false);

        ParticleSystem nebPs = nebulaGo.AddComponent<ParticleSystem>();
        nebPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule nebMain = nebPs.main;
        nebMain.duration = 20f;
        nebMain.loop = true;
        nebMain.prewarm = true;
        nebMain.playOnAwake = true;
        nebMain.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
        nebMain.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
        nebMain.startSize = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
        nebMain.maxParticles = 45;
        nebMain.simulationSpace = ParticleSystemSimulationSpace.Local;

        Gradient nebulaPalette = new Gradient();
        nebulaPalette.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color32(127, 219, 255, 255), 0.0f),        // 시안 (#7FDBFF)
                new GradientColorKey(new Color32(179, 136, 255, 255), 1.0f)         // 연보라 (#B388FF)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.08f, 0f),
                new GradientAlphaKey(0.08f, 1f)
            }
        );
        ParticleSystem.MinMaxGradient nebColor = new ParticleSystem.MinMaxGradient(nebulaPalette);
        nebColor.mode = ParticleSystemGradientMode.RandomColor;
        nebMain.startColor = nebColor;

        ParticleSystem.EmissionModule nebEm = nebPs.emission;
        nebEm.enabled = true;
        nebEm.rateOverTime = 2.2f;

        ParticleSystem.ShapeModule nebShape = nebPs.shape;
        nebShape.enabled = true;
        nebShape.shapeType = ParticleSystemShapeType.Sphere;
        nebShape.radius = clampedRadius + 3f;
        nebShape.radiusThickness = 0.45f;

        ParticleSystem.ColorOverLifetimeModule nebCol = nebPs.colorOverLifetime;
        nebCol.enabled = true;
        Gradient nebFade = new Gradient();
        nebFade.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) }
        );
        nebCol.color = new ParticleSystem.MinMaxGradient(nebFade);

        ParticleSystemRenderer nebRenderer = nebulaGo.GetComponent<ParticleSystemRenderer>();
        nebRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        nebRenderer.sharedMaterial = starMat;
        nebRenderer.shadowCastingMode = ShadowCastingMode.Off;
        nebRenderer.receiveShadows = false;
    }

    // =========================================================================
    // 공통 3D 디오라마 / 라이팅 / UI 생성 도우미
    // =========================================================================
    private static void ConfigureSciFiRenderSettings(float fogDensity)
    {
        // 방금 세팅한 우주 SpaceSkyBox.mat 을 최우선으로 연결하고, 없을 때만 기존 Sky.mat 폴백을 씁니다.
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SpaceSkyMatPath);
        if (skyMat == null) skyMat = AssetDatabase.LoadAssetAtPath<Material>(FallbackSkyMatPath);
        if (skyMat != null)
        {
            RenderSettings.skybox = skyMat;
        }

        // AmbientMode.Skybox 에서 ambientIntensity = 0.45 를 적용해 네온 발판과 캐릭터 라이트가 또렷하게 돋보이게 합니다.
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 0.45f;
        RenderSettings.reflectionIntensity = 0.50f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color32(4, 6, 18, 255);           // #040612 우주 바닥 톤과 통일
        RenderSettings.fogDensity = fogDensity;
        DynamicGI.UpdateEnvironment();                                  // 바뀐 스카이박스 환경광을 즉시 갱신합니다.
    }

    private static void ConfigureDirectionalLight(Vector3 eulerAngles, Color color, float intensity)
    {
        Light[] lights = Object.FindObjectsByType<Light>();
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type == LightType.Directional)
            {
                lights[i].transform.eulerAngles = eulerAngles;
                lights[i].color = color;
                lights[i].intensity = intensity;
                EditorUtility.SetDirty(lights[i]);
                return;
            }
        }
    }

    // [26단계] AudioManager 에 타이틀·보스·UI/전투 BGM 및 SFX 클립을 자동 연결합니다.
    private static void WireAudioManagerInScene(bool createIfMissing)
    {
        AudioManager audioMgr = Object.FindAnyObjectByType<AudioManager>();
        if (audioMgr == null)
        {
            if (!createIfMissing) return;
            GameObject go = new GameObject("AudioManager");
            audioMgr = go.AddComponent<AudioManager>();
        }

        SerializedObject so = new SerializedObject(audioMgr);
        SetAudioClipIfNull(so, "titleBgm", BgmTitleLobbyPath);
        SetAudioClipIfNull(so, "lobbyBgm", BgmTitleLobbyPath);
        SetAudioClipIfNull(so, "battleBgm", BgmBattlePath);
        SetAudioClipIfNull(so, "bossBgm", BgmBossPath);

        SetAudioClipIfNull(so, "sfxShoot", SfxShootPath);
        SetAudioClipIfNull(so, "sfxHit", SfxHitPath);
        SetAudioClipIfNull(so, "sfxExplosion", SfxExplosionPath);
        SetAudioClipIfNull(so, "sfxPickup", SfxPickupPath);
        SetAudioClipIfNull(so, "sfxLevelUp", SfxLevelUpPath);
        SetAudioClipIfNull(so, "sfxCardSelect", SfxCardSelectPath);
        SetAudioClipIfNull(so, "sfxDeath", SfxDeathPath);
        SetAudioClipIfNull(so, "sfxVictory", SfxVictoryPath);
        SetAudioClipIfNull(so, "sfxButtonClick", SfxButtonClickPath);

        // 보스 패턴 SFX 3종 및 UI 오류음은 지정된 클립(없을 경우 폴백 클립)으로 정확히 보강·교체합니다.
        SetAudioClipWithFallback(so, "sfxBossShoot", SfxBossShootPath, null, true);
        SetAudioClipWithFallback(so, "sfxBossChargeWarn", SfxBossChargeWarnPath, null, true);
        SetAudioClipWithFallback(so, "sfxBossChargeImpact", SfxBossChargeImpactPath, SfxBossChargeImpactFallbackPath, true);
        SetAudioClipIfNull(so, "sfxLoginSuccess", SfxLoginSuccessPath);
        SetAudioClipWithFallback(so, "sfxUiError", SfxUiErrorPath, SfxUiErrorFallbackPath, true);

        SerializedProperty titleNameProp = so.FindProperty("titleSceneName");
        if (titleNameProp != null && string.IsNullOrEmpty(titleNameProp.stringValue))
        {
            titleNameProp.stringValue = "TitleScene";
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(audioMgr);
    }

    private static void SetAudioClipIfNull(SerializedObject so, string propName, string clipAssetPath)
    {
        SetAudioClipWithFallback(so, propName, clipAssetPath, null, false);
    }

    private static void SetAudioClipWithFallback(SerializedObject so, string propName, string primaryPath, string fallbackPath, bool overwriteExisting)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null) return;
        if (!overwriteExisting && prop.objectReferenceValue != null) return;

        AudioClip clip = !string.IsNullOrEmpty(primaryPath) ? AssetDatabase.LoadAssetAtPath<AudioClip>(primaryPath) : null;
        if (clip == null && !string.IsNullOrEmpty(fallbackPath))
        {
            clip = AssetDatabase.LoadAssetAtPath<AudioClip>(fallbackPath);
        }
        if (clip != null) prop.objectReferenceValue = clip;
    }

    // [26단계] SafeZoneWall.shader 기반 기본 에너지 장막 머티리얼(SafeZoneWall_Default.mat)을 보장합니다.
    private static Material EnsureSafeZoneWallMaterial()
    {
        Shader wallShader = AssetDatabase.LoadAssetAtPath<Shader>(SafeZoneWallShaderPath);
        if (wallShader == null) wallShader = Shader.Find("ArenaRogue/URP/SafeZoneWall");
        if (wallShader == null) return null;

        EnsureFolderExists("Assets/_Projects/Art/VFX", "Materials");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SafeZoneWallMatPath);
        if (mat == null)
        {
            mat = new Material(wallShader);
            mat.SetColor("_BaseColor", new Color(1.0f, 0.14f, 0.24f, 0.34f));
            mat.SetColor("_EdgeColor", new Color(1.0f, 0.42f, 0.25f, 0.95f));
            mat.SetFloat("_Intensity", 1.35f);
            AssetDatabase.CreateAsset(mat, SafeZoneWallMatPath);
        }
        else if (mat.shader != wallShader)
        {
            mat.shader = wallShader;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // [26단계] 현재 씬의 NetworkManager / ArenaManager 에 SafeZoneWall 셰이더와 기본 머티리얼을 자동 연결합니다.
    private static void WireNetworkAndArenaVisualAssets()
    {
        Shader wallShader = AssetDatabase.LoadAssetAtPath<Shader>(SafeZoneWallShaderPath);
        Material wallMat = EnsureSafeZoneWallMaterial();

        NetworkManager netMgr = Object.FindAnyObjectByType<NetworkManager>();
        if (netMgr != null)
        {
            SerializedObject so = new SerializedObject(netMgr);
            SetObjRefIfNull(so, "zoneWallShader", wallShader);
            SetObjRefIfNull(so, "zoneWallMaterial", wallMat);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(netMgr);
        }

        ArenaManager arenaMgr = Object.FindAnyObjectByType<ArenaManager>();
        if (arenaMgr != null)
        {
            SerializedObject so = new SerializedObject(arenaMgr);
            SetObjRefIfNull(so, "zoneWallShaderOverride", wallShader);
            SetObjRefIfNull(so, "zoneWallMaterialOverride", wallMat);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(arenaMgr);
        }
    }

    private static void SetObjRefIfNull(SerializedObject so, string propName, Object value)
    {
        if (value == null) return;
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null && prop.objectReferenceValue == null)
        {
            prop.objectReferenceValue = value;
        }
    }

    // [26단계] 영웅 캐릭터의 Animator 연결 및 위상·포즈 분산 DioramaActorPresenter 를 일괄 세팅합니다.
    private static void ConfigureHeroDioramaActor(
        GameObject hero, bool assignPlayerAnimator,
        float startPhase, float animSpeed,
        float firstEmoteMin, float firstEmoteMax,
        float emoteMin, float emoteMax)
    {
        if (hero == null) return;
        if (assignPlayerAnimator)
        {
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerAnimControllerPath);
            if (controller != null)
            {
                Animator anim = hero.GetComponentInChildren<Animator>();
                if (anim == null) anim = hero.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
            }
        }

        DioramaActorPresenter presenter = hero.GetComponent<DioramaActorPresenter>();
        if (presenter == null) presenter = hero.AddComponent<DioramaActorPresenter>();

        SerializedObject so = new SerializedObject(presenter);
        so.FindProperty("enableTurntable").boolValue = false;
        so.FindProperty("enableHoverBob").boolValue = false;
        so.FindProperty("disableRootMotion").boolValue = true;
        so.FindProperty("playPeriodicEmote").boolValue = true;
        so.FindProperty("emoteTriggerParam").stringValue = "Attack";
        so.FindProperty("animStartNormalizedTime").floatValue = startPhase;
        so.FindProperty("animSpeedScale").floatValue = animSpeed;
        so.FindProperty("firstEmoteDelayMin").floatValue = firstEmoteMin;
        so.FindProperty("firstEmoteDelayMax").floatValue = firstEmoteMax;
        so.FindProperty("emoteIntervalMin").floatValue = emoteMin;
        so.FindProperty("emoteIntervalMax").floatValue = emoteMax;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 에디터 정지 화면(씬 저장 시점)에서도 T-포즈가 아닌 자연스러운 Idle 전투 대기 자세를 유지하도록 샘플링합니다.
        SampleHeroIdlePoseInEditor(hero, startPhase);

        // Idle 포즈가 반영된 오른손 본 기준으로 총구가 캐릭터 정면(+Z) 수평을 정확히 겨누도록 총기 각도를 교정합니다.
        AlignHeroBlasterInIdlePose(hero);
    }

    // [26단계] 에디터 정지 화면에서도 T-포즈가 아닌 자연스러운 Idle 전투 대기 포즈로 서 있도록 Animator 를 즉시 샘플링합니다.
    private static void SampleHeroIdlePoseInEditor(GameObject hero, float normalizedPhase)
    {
        if (hero == null) return;
        Animator anim = hero.GetComponentInChildren<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null) return;

        float clampedPhase = Mathf.Repeat(normalizedPhase, 1f);
        AnimatorCullingMode prevCulling = anim.cullingMode;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // 1) Animator 의 Idle 상태를 지정 위상으로 즉시 평가합니다.
        anim.Rebind();
        anim.Play("Idle", 0, clampedPhase);
        anim.Update(0f);

        // 2) 에디터 씬 저장 시 본(Bone) 포즈가 누락되지 않도록 Idle AnimationClip 을 직접 샘플링합니다.
        AnimationClip idleClip = FindIdleClip(anim.runtimeAnimatorController);
        if (idleClip != null)
        {
            idleClip.SampleAnimation(anim.gameObject, clampedPhase * idleClip.length);
        }

        anim.cullingMode = prevCulling;

        // 3) PrefabInstance 내부 본 트랜스폼의 샘플링된 포즈가 씬 저장 시 유지되도록 변경점을 명시적으로 기록합니다.
        Transform[] bones = anim.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < bones.Length; i++)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(bones[i]);
        }
        EditorUtility.SetDirty(anim.gameObject);
    }

    private static AnimationClip FindIdleClip(RuntimeAnimatorController controller)
    {
        if (controller == null) return null;
        AnimationClip[] clips = controller.animationClips;
        if (clips == null || clips.Length == 0) return null;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null && clips[i].name.IndexOf("Idle", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return clips[i];
            }
        }
        return clips[0];
    }

    // [26단계] 영웅 오른손 본(hand.r, 폴백 handslot.r)에 SF 총기를 장착합니다. (포즈 샘플링 직후 정면 수평 각도로 자동 정렬됩니다)
    private static void AttachBlasterToRightHand(GameObject hero, string blasterAssetPath)
    {
        if (hero == null) return;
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

        GameObject weapon = PlacePrefab(blasterAssetPath, "Weapon_SFBlaster", targetBone, BlasterGripLocalPos, Vector3.zero, Vector3.one);
        if (weapon != null)
        {
            weapon.transform.localPosition = BlasterGripLocalPos;
            weapon.transform.localRotation = BlasterGripLocalRot;
            weapon.transform.localScale = Vector3.one;
            Collider[] cols = weapon.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Object.DestroyImmediate(cols[i]);
        }
    }

    // [26단계] 현재 열린 씬에 배치된 모든 영웅의 총기(Weapon_SFBlaster / SM_Blaster_*) 각도를 캐릭터 정면(+Z) 수평으로 교정합니다.
    private static int AlignAllHeroBlastersInActiveScene()
    {
        DioramaActorPresenter[] actors = Object.FindObjectsByType<DioramaActorPresenter>(FindObjectsInactive.Include);
        int alignedCount = 0;
        for (int i = 0; i < actors.Length; i++)
        {
            if (actors[i] == null) continue;
            if (AlignHeroBlasterInIdlePose(actors[i].gameObject))
            {
                alignedCount++;
            }
        }
        return alignedCount;
    }

    // [26단계] 영웅의 현재 손 본(hand.r/handslot.r) 월드 회전을 기준으로,
    // 총기 메쉬의 실제 총구 축이 캐릭터 정면(+Z) 수평, 상단 축이 수직(+Y)을 정확히 향하도록 localRotation·localPosition 을 계산·적용합니다.
    private static bool AlignHeroBlasterInIdlePose(GameObject hero)
    {
        if (hero == null) return false;
        Transform weaponTf = FindHeroBlasterTransform(hero);
        if (weaponTf == null || weaponTf.parent == null) return false;

        Transform handBone = weaponTf.parent;

        // 1) Blasters_RG 메쉬 로컬 좌표계에서 실제 총구 축(muzzle)과 상단 축(up)을 측정합니다.
        Vector3 localMuzzleAxis;
        Vector3 localUpAxis;
        Bounds localBounds;
        DetectBlasterLocalAxes(weaponTf.gameObject, out localMuzzleAxis, out localUpAxis, out localBounds);

        // 2) 캐릭터가 바라보는 수평 정면(+Z)과 월드 상단(+Y)을 목표 월드 회전으로 계산합니다.
        Vector3 heroFlatForward = hero.transform.forward;
        heroFlatForward.y = 0f;
        if (heroFlatForward.sqrMagnitude < 0.0001f) heroFlatForward = Vector3.forward;
        heroFlatForward.Normalize();

        Quaternion targetWorldRot = Quaternion.LookRotation(heroFlatForward, Vector3.up);
        Quaternion meshBasisToUnityForward = Quaternion.Inverse(Quaternion.LookRotation(localMuzzleAxis, localUpAxis));
        Quaternion desiredWeaponWorldRot = targetWorldRot * meshBasisToUnityForward;

        // 3) 오른손 본의 로컬 공간 회전으로 변환해 적용합니다.
        Quaternion localRot = Quaternion.Inverse(handBone.rotation) * desiredWeaponWorldRot;
        weaponTf.localRotation = localRot;

        // 4) 총기 손잡이 피벗이 오른손 손바닥 중심(hand.r 기준)에 자연스럽게 쥐어지도록 로컬 위치를 정렬합니다.
        weaponTf.localPosition = BlasterGripLocalPos;
        weaponTf.localScale = Vector3.one;

        // 5) PrefabInstance 오버라이드가 씬 저장 시 확실히 반영되도록 수정 기록을 남깁니다.
        PrefabUtility.RecordPrefabInstancePropertyModifications(weaponTf);
        EditorUtility.SetDirty(weaponTf);

        // 검증용 실제 월드 총구/상단 방향 내적 로그 출력
        Vector3 worldMuzzle = weaponTf.TransformDirection(localMuzzleAxis).normalized;
        Vector3 worldUp = weaponTf.TransformDirection(localUpAxis).normalized;
        float dotForward = Vector3.Dot(worldMuzzle, heroFlatForward);
        float dotUp = Vector3.Dot(worldUp, Vector3.up);
        Debug.Log(
            "[ArenaSetup] 총기 정면 정렬 (" + hero.name + " / " + weaponTf.name + "): " +
            "parent=" + handBone.name +
            ", localEuler=" + weaponTf.localEulerAngles.ToString("F2") +
            ", localPos=" + weaponTf.localPosition.ToString("F3") +
            ", meshBoundsSize=" + localBounds.size.ToString("F3") +
            ", meshBoundsMin=" + localBounds.min.ToString("F3") +
            ", meshBoundsMax=" + localBounds.max.ToString("F3") +
            ", localMuzzle=" + localMuzzleAxis +
            ", dotFwd=" + dotForward.ToString("F4") +
            ", dotUp=" + dotUp.ToString("F4")
        );
        return true;
    }

    private static Transform FindHeroBlasterTransform(GameObject hero)
    {
        Transform[] children = hero.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            string n = children[i].name;
            if (n == "Weapon_SFBlaster" || (n.StartsWith("SM_Blaster_") && !n.Contains("Trigger") && !n.Contains("Mag") && !n.Contains("Scope")))
            {
                return children[i];
            }
        }
        return null;
    }

    private static void DetectBlasterLocalAxes(GameObject weaponRoot, out Vector3 localMuzzle, out Vector3 localUp, out Bounds combinedLocalBounds)
    {
        combinedLocalBounds = new Bounds(Vector3.zero, Vector3.zero);
        bool hasBounds = false;

        MeshFilter[] filters = weaponRoot.GetComponentsInChildren<MeshFilter>(true);
        Matrix4x4 rootWorldToLocal = weaponRoot.transform.worldToLocalMatrix;
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i] == null || filters[i].sharedMesh == null) continue;
            Mesh mesh = filters[i].sharedMesh;
            Bounds mb = mesh.bounds;
            Matrix4x4 toRoot = rootWorldToLocal * filters[i].transform.localToWorldMatrix;

            // 메시 로컬 바운딩의 8개 꼭짓점을 무기 루트 로컬 공간으로 변환해 누적합니다.
            Vector3 min = mb.min;
            Vector3 max = mb.max;
            for (int cx = 0; cx < 2; cx++)
            {
                for (int cy = 0; cy < 2; cy++)
                {
                    for (int cz = 0; cz < 2; cz++)
                    {
                        Vector3 corner = new Vector3(cx == 0 ? min.x : max.x, cy == 0 ? min.y : max.y, cz == 0 ? min.z : max.z);
                        Vector3 p = toRoot.MultiplyPoint3x4(corner);
                        if (!hasBounds) { combinedLocalBounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                        else combinedLocalBounds.Encapsulate(p);
                    }
                }
            }
        }

        // Blasters_RG 시리즈는 X=좌우 두께(최소), Y=상하 높이(중간, +Y가 상단), Z=전후 총열 길이(최대, +Z가 총구) 구조입니다.
        Vector3 size = combinedLocalBounds.size;
        if (!hasBounds || size.sqrMagnitude < 0.0001f)
        {
            localMuzzle = Vector3.forward;
            localUp = Vector3.up;
            return;
        }

        // 가장 긴 축을 총열 축으로 결정하고, 피벗(손잡이)에서 더 길게 뻗어 나간 쪽(+/-)을 총구 방향으로 확정합니다.
        if (size.z >= size.x && size.z >= size.y)
        {
            float zSign = Mathf.Abs(combinedLocalBounds.max.z) >= Mathf.Abs(combinedLocalBounds.min.z) ? 1f : -1f;
            localMuzzle = new Vector3(0f, 0f, zSign);
            localUp = Vector3.up;
        }
        else if (size.x >= size.y && size.x >= size.z)
        {
            float xSign = Mathf.Abs(combinedLocalBounds.max.x) >= Mathf.Abs(combinedLocalBounds.min.x) ? 1f : -1f;
            localMuzzle = new Vector3(xSign, 0f, 0f);
            localUp = Vector3.up;
        }
        else
        {
            float ySign = Mathf.Abs(combinedLocalBounds.max.y) >= Mathf.Abs(combinedLocalBounds.min.y) ? 1f : -1f;
            localMuzzle = new Vector3(0f, ySign, 0f);
            localUp = Vector3.forward;
        }
    }

    // [26단계] 사각형 타일과 얇은 링의 이질감을 없앤 일체형 3D 입체 원형 SF 무대 발판을 생성합니다.
    // (어두운 메탈릭 하단 베이스 + 일체형 발광 시안 림 + 상단 메탈 데크 + 중앙 액센트 플레이트)
    private const string StageBaseDarkMatPath = SkyFolder + "/StageBaseDark.mat";
    private const string StageGlowTrimMatPath = SkyFolder + "/StageGlowTrim.mat";
    private const string StageDeckTopMatPath = SkyFolder + "/StageDeckTop.mat";
    private const string StageInnerPlateMatPath = SkyFolder + "/StageInnerPlate.mat";

    private static GameObject BuildCircularSciFiStage(string stageName, Transform parent, Vector3 center, float width, float depth, float topY)
    {
        GameObject stageRoot = new GameObject(stageName);
        stageRoot.transform.SetParent(parent, false);
        stageRoot.transform.localPosition = center;

        Material baseMat = EnsureStageLitMaterial(StageBaseDarkMatPath, new Color32(20, 30, 52, 255), 0.68f, 0.58f, Color.black, false);
        Material glowMat = EnsureStageLitMaterial(StageGlowTrimMatPath, new Color32(72, 224, 255, 255), 0.15f, 0.85f, new Color(0.18f, 0.82f, 1.0f) * 2.2f, true);
        Material deckMat = EnsureStageLitMaterial(StageDeckTopMatPath, new Color32(34, 48, 76, 255), 0.58f, 0.68f, Color.black, false);
        Material innerMat = EnsureStageLitMaterial(StageInnerPlateMatPath, new Color32(44, 62, 96, 255), 0.62f, 0.72f, Color.black, false);

        // 1단: 외곽 어두운 메탈릭 경사 베이스 (바닥 Y=0 에서 topY-0.02 까지)
        CreateStageCylinderTier("BaseRim", stageRoot.transform, width, depth, topY - 0.02f, topY - 0.02f, baseMat);
        // 2단: 일체형 발광 시안 네온 테두리 (단상 측·상단 경계에서 은은하게 발광)
        CreateStageCylinderTier("GlowRim", stageRoot.transform, width * 0.945f, depth * 0.945f, 0.06f, topY - 0.005f, glowMat);
        // 3단: 캐릭터가 딛고 서는 상단 원형 SF 데크 (윗면 정확히 Y = topY)
        CreateStageCylinderTier("TopDeck", stageRoot.transform, width * 0.90f, depth * 0.90f, 0.055f, topY, deckMat);
        // 4단: 중앙 메탈 액센트 디스크 (미세한 단차로 입체감 보강)
        CreateStageCylinderTier("InnerDeck", stageRoot.transform, width * 0.56f, depth * 0.56f, 0.012f, topY + 0.003f, innerMat);

        return stageRoot;
    }

    private static void CreateStageCylinderTier(string partName, Transform parent, float diameterX, float diameterZ, float height, float topSurfaceY, Material mat)
    {
        GameObject cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = partName;
        cyl.transform.SetParent(parent, false);
        float safeHeight = Mathf.Max(0.01f, height);
        // Unity 기본 Cylinder 는 직경 1, 높이 2 이므로 localScale.y = safeHeight * 0.5f 입니다.
        cyl.transform.localScale = new Vector3(diameterX, safeHeight * 0.5f, diameterZ);
        cyl.transform.localPosition = new Vector3(0f, topSurfaceY - safeHeight * 0.5f, 0f);

        Collider col = cyl.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);

        MeshRenderer mr = cyl.GetComponent<MeshRenderer>();
        if (mr != null && mat != null)
        {
            mr.sharedMaterial = mat;
        }
    }

    private static Material EnsureStageLitMaterial(string assetPath, Color baseColor, float metallic, float smoothness, Color emissionColor, bool enableEmission)
    {
        EnsureFolderExists("Assets/_Projects/Art", "Sky");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader targetShader = urpLit != null ? urpLit : Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(targetShader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (targetShader != null && mat.shader != targetShader)
        {
            mat.shader = targetShader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        else mat.color = baseColor;

        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (enableEmission)
        {
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void CreateLogoAccent(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size, float rotZ, Color tint)
    {
        if (sprite == null) return;
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localEulerAngles = new Vector3(0f, 0f, rotZ);
        Image img = obj.AddComponent<Image>();
        ApplySprite(img, sprite, 1f, tint);
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    private static void CreatePointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
    }

    private static void BuildArenaFloorPatch(Transform parent, Vector3 center, int countX, int countZ, float fallbackSpacing)
    {
        GameObject floorRoot = new GameObject("FloorTiles");
        floorRoot.transform.SetParent(parent, false);

        // 첫 타일을 임시 배치해 실제 메시 크기(bounds)와 상단 높이를 자동 측정합니다. (FBX 피벗 오차 방지)
        float spacingX = fallbackSpacing;
        float spacingZ = fallbackSpacing;
        float yOffsetToZero = 0f;

        GameObject probe = PlacePrefab(TileFloorPath, "_TileProbe", floorRoot.transform, Vector3.zero, Vector3.zero, Vector3.one);
        if (probe != null)
        {
            Renderer r = probe.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                if (r.bounds.size.x > 0.5f) spacingX = r.bounds.size.x;
                if (r.bounds.size.z > 0.5f) spacingZ = r.bounds.size.z;
                // 타일 윗면이 정확히 Y=0 에 맞춰지도록 보정합니다.
                yOffsetToZero = -r.bounds.max.y;
            }
            Object.DestroyImmediate(probe);
        }

        float halfX = (countX - 1) * 0.5f;
        float halfZ = (countZ - 1) * 0.5f;
        for (int x = 0; x < countX; x++)
        {
            for (int z = 0; z < countZ; z++)
            {
                Vector3 pos = new Vector3(
                    center.x + (x - halfX) * spacingX,
                    center.y + yOffsetToZero,
                    center.z + (z - halfZ) * spacingZ
                );
                PlacePrefab(TileFloorPath, "Tile_" + x + "_" + z, floorRoot.transform, pos, Vector3.zero, Vector3.one);
            }
        }
    }

    private static void SnapTopToY(GameObject target, float targetTopY)
    {
        if (target == null) return;
        Renderer r = target.GetComponentInChildren<Renderer>();
        if (r == null) return;
        float dy = targetTopY - r.bounds.max.y;
        Vector3 p = target.transform.localPosition;
        target.transform.localPosition = new Vector3(p.x, p.y + dy, p.z);
    }

    private static GameObject PlacePrefab(string assetPath, string instanceName, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null)
        {
            Debug.LogWarning("[ArenaSetup] 프리팹을 찾을 수 없어 건너뜁니다: " + assetPath);
            return null;
        }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (inst == null) return null;
        inst.name = instanceName;
        inst.transform.localPosition = localPos;
        inst.transform.localEulerAngles = localEuler;
        inst.transform.localScale = localScale;
        return inst;
    }

    private static void AddDioramaPresenter(
        GameObject target, bool turntable, float turnSpeed,
        bool hover, float hoverAmp, float hoverSpeed, float hoverPhase,
        bool emote, float emoteMin, float emoteMax)
    {
        if (target == null) return;
        DioramaActorPresenter presenter = target.GetComponent<DioramaActorPresenter>();
        if (presenter == null) presenter = target.AddComponent<DioramaActorPresenter>();

        SerializedObject so = new SerializedObject(presenter);
        so.FindProperty("enableTurntable").boolValue = turntable;
        so.FindProperty("turntableSpeed").floatValue = turnSpeed;
        so.FindProperty("enableHoverBob").boolValue = hover;
        so.FindProperty("hoverAmplitude").floatValue = hoverAmp;
        so.FindProperty("hoverSpeed").floatValue = hoverSpeed;
        so.FindProperty("hoverPhaseOffset").floatValue = hoverPhase;
        so.FindProperty("playPeriodicEmote").boolValue = emote;
        so.FindProperty("emoteIntervalMin").floatValue = emoteMin;
        so.FindProperty("emoteIntervalMax").floatValue = emoteMax;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button CreateOrReplaceTopRightSettingsButton(Transform parent, Vector2 anchoredPos, Vector2 size)
    {
        Transform existing = parent.Find("SettingsButton");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        Button btn = CreateIconSquareButton("SettingsButton", parent, "purple", LoadSprite(SpriteIconSettings), size);
        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = anchoredPos;
        return btn;
    }

    private static SettingsPopupUI InstantiateOrReplaceSettingsPopup(Transform parent, GameObject settingsPrefab, bool showLeaveMatch)
    {
        Transform existing = parent.Find("SettingsPopup");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);
        if (settingsPrefab == null) return null;

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, parent);
        inst.name = "SettingsPopup";
        inst.transform.SetAsLastSibling();
        StretchFull(inst.GetComponent<RectTransform>());

        SettingsPopupUI ctrl = inst.GetComponent<SettingsPopupUI>();
        if (ctrl != null)
        {
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("showLeaveMatchButton").boolValue = showLeaveMatch;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        inst.SetActive(false);                                          // 기본은 닫힌 상태로 시작합니다.
        return ctrl;
    }

    private static Button CreateIconSquareButton(string name, Transform parent, string colorKey, Sprite iconSprite, Vector2 size)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        Image bgImg = btnObj.AddComponent<Image>();
        bgImg.color = Color.white;
        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = bgImg;
        ApplyButtonSprites(btn, "square", colorKey);

        GameObject iconObj = CreateUIObject("Icon", btnObj.transform);
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0.18f, 0.18f);
        iconRt.anchorMax = new Vector2(0.82f, 0.82f);
        iconRt.offsetMin = Vector2.zero;
        iconRt.offsetMax = Vector2.zero;
        Image iconImg = iconObj.AddComponent<Image>();
        ApplySprite(iconImg, iconSprite, 1f, Color.white);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        return btn;
    }

    private static Button CreateTextButton(
        string name, Transform parent, TMP_FontAsset font, string label,
        string sizeKey, string colorKey, Vector2 size, float fontSize, out TextMeshProUGUI labelTmp)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.sizeDelta = size;

        Image bgImg = btnObj.AddComponent<Image>();
        bgImg.color = Color.white;
        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = bgImg;
        ApplyButtonSprites(btn, sizeKey, colorKey);

        labelTmp = CreateTMP("Label", btnObj.transform, font, label, fontSize, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        StretchFull(labelTmp.rectTransform);
        return btn;
    }

    // Space Exploration GUI Kit 의 Normal / Highlighted / Pressed / Disabled 4종 스프라이트를 일괄 적용합니다.
    private static void ApplyButtonSprites(Button btn, string sizeKey, string colorKey)
    {
        if (btn == null) return;
        Image img = btn.GetComponent<Image>();
        Sprite normal = LoadSprite(BtnSrc + "/" + sizeKey + "-" + colorKey + "-extra-large.png");
        Sprite hi = LoadSprite(BtnHi + "/" + sizeKey + "-" + colorKey + "-highlight-extra-large.png");
        Sprite pressed = LoadSprite(BtnPr + "/" + sizeKey + "-" + colorKey + "-pressed-extra-large.png");
        Sprite disabled = LoadSprite(BtnDis + "/" + sizeKey + "-disabled-extra-large.png");

        if (img != null && normal != null)
        {
            ApplySprite(img, normal, 4f, Color.white);
        }

        if (hi != null || pressed != null || disabled != null)
        {
            btn.transition = Selectable.Transition.SpriteSwap;
            SpriteState state = btn.spriteState;
            state.highlightedSprite = hi;
            state.pressedSprite = pressed;
            state.selectedSprite = hi;
            state.disabledSprite = disabled;
            btn.spriteState = state;
        }
    }

    private static void CreateDivider(string name, Transform parent, float posY, float width)
    {
        GameObject div = CreateUIObject(name, parent);
        RectTransform rt = div.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, posY);
        rt.sizeDelta = new Vector2(width, 6f);
        Image img = div.AddComponent<Image>();
        ApplySprite(img, LoadSprite(SpriteDivider), 1f, new Color(0.6f, 0.85f, 1f, 0.65f));
        img.raycastTarget = false;
    }

    private static void EnsureStandardCanvasScaler(Canvas canvas)
    {
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) return;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        EditorUtility.SetDirty(scaler);
    }

    private static void ApplySprite(Image img, Sprite sprite, float ppuMultiplier, Color tint)
    {
        if (img == null) return;
        img.sprite = sprite;
        img.color = tint;
        if (sprite != null && sprite.border != Vector4.zero)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
        }
        else
        {
            img.type = Image.Type.Simple;
        }
    }

    private static TextMeshProUGUI CreateTMP(
        string name, Transform parent, TMP_FontAsset font, string text,
        float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
    {
        GameObject go = CreateUIObject(name, parent);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetCenterRect(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void SetTopStretchRect(RectTransform rt, float left, float right, float topY, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(left, topY - height);
        rt.offsetMax = new Vector2(-right, topY);
    }

    private static T FindChildComponent<T>(Transform root, string objectName) where T : Component
    {
        if (root == null) return null;
        T[] list = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].gameObject.name == objectName) return list[i];
        }
        return null;
    }

    private static void DestroyExistingRoot(string rootName)
    {
        GameObject existing = GameObject.Find(rootName);
        if (existing != null) Object.DestroyImmediate(existing);
    }

    private static void EnsureFolderExists(string parentPath, string folderName)
    {
        string full = parentPath + "/" + folderName;
        if (!AssetDatabase.IsValidFolder(full))
        {
            AssetDatabase.CreateFolder(parentPath, folderName);
        }
    }

    private static Sprite LoadSprite(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static TMP_FontAsset LoadFont()
    {
        TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        return f != null ? f : TMP_Settings.defaultFontAsset;
    }

    private static void SetObjRef(SerializedObject so, string propName, Object value)
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop != null) prop.objectReferenceValue = value;
    }
}
#endif
