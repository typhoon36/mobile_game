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
    private const string HeroRoguePath = AdventurersRoot + "/Characters/fbx/Rogue.fbx";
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
    private const string SpriteShopContainer = GuiRoot + "/Containers/Extra Large/shop-container-extra-large.png";
    private const string SpriteItemInfoContainer = GuiRoot + "/Containers/Extra Large/item-info-container-extra-large.png";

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
    private const string SpriteIconTrophy = GuiRoot + "/Picto_Icons/White/trophy-128.png";
    private const string SpriteIconRanking = GuiRoot + "/Picto_Icons/White/ranking-128.png";
    private const string SpriteIconStar = GuiRoot + "/Picto_Icons/White/star-128.png";
    private const string SpriteIconDiamond = GuiRoot + "/Picto_Icons/White/diamond-128.png";
    private const string SpriteIconAstronaut = GuiRoot + "/Picto_Icons/White/astronaut-128.png";
    private const string SpriteIconShop = GuiRoot + "/Picto_Icons/White/shop-128.png";
    private const string SpriteIconBattle = GuiRoot + "/Picto_Icons/White/battle-128.png";
    private const string SpriteIconRefresh = GuiRoot + "/Picto_Icons/White/redo-128.png";
    private const string SpriteIconLock = GuiRoot + "/Picto_Icons/White/lock-128.png";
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

    // [27단계 보호] 사용자가 26단계에서 수동 조정한 TitleScene 의 영웅 위치·총기 각도·로고/로그인 UI 는 1px 도 건드리지 않고,
    // TitleUI_Root 에 SafeAreaFitter 컴포넌트만 조용히 부착해 저장합니다.
    private static void AttachSafeAreaToTitleSceneOnlyInternal()
    {
        Scene scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        TitleUIManager titleMgr = Object.FindAnyObjectByType<TitleUIManager>();
        if (titleMgr != null)
        {
            EnsureSafeAreaFitter(titleMgr.transform);
        }
        else
        {
            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas != null && canvas.transform.childCount > 0)
            {
                Transform uiRoot = canvas.transform.Find("TitleUI_Root");
                if (uiRoot != null) EnsureSafeAreaFitter(uiRoot);
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // 배치 모드에서 복원된 TitleScene.unity 에 SafeAreaFitter 만 추가하고 저장합니다.
    public static void BatchAttachSafeAreaToTitleSceneOnly()
    {
        AttachSafeAreaToTitleSceneOnlyInternal();
        AssetDatabase.SaveAssets();
        Debug.Log("[ArenaSetup] BatchAttachSafeAreaToTitleSceneOnly 완료 (기존 배치 100% 보존, SafeAreaFitter 만 부착).");
    }

    // [30단계 보호] TitleScene.unity 는 단 1줄도 건드리지 않고 LobbyScene.unity 만 게임 모드 선택 팝업(LobbyModeSelectUI) 및 개선된 매칭 오버레이로 갱신·저장합니다.
    public static void BatchSetupLobbyStep30()
    {
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupLobbySceneInternal(prefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] BatchSetupLobbyStep30 완료 (TitleScene 무변경 보호, LobbyScene 만 저장됨).");
    }

    // [29단계 보호] TitleScene.unity 는 단 1줄도 건드리지 않고 LobbyScene.unity 만 상점 UI(LobbyShopUI) 포함 전체 로비로 갱신·저장합니다.
    public static void BatchSetupLobbyStep29()
    {
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupLobbySceneInternal(prefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] BatchSetupLobbyStep29 완료 (TitleScene 무변경 보호, LobbyScene 만 저장됨).");
    }

    // [28단계 보호] TitleScene.unity 는 단 1줄도 건드리지 않고 LobbyScene.unity 만 캐릭터/스킨 선택 창 및 3D 쇼케이스로 갱신·저장합니다.
    public static void BatchSetupLobbyStep28()
    {
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        SetupLobbySceneInternal(prefab);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] BatchSetupLobbyStep28 완료 (TitleScene 무변경 보호, LobbyScene 만 저장됨).");
    }

    // 배치 모드(Unity -batchmode -executeMethod)에서 TitleScene 은 수동 배치를 보존한 채 SafeAreaFitter 만 부착하고,
    // LobbyScene + Game_BattleRoyale 을 일괄 구축·저장합니다.
    public static void BatchSetupAllScenesStep27()
    {
        ConfigureSpaceSkyboxMaterial();
        EnsureStarfieldMaterial();
        GameObject prefab = EnsureSettingsPrefabLoaded();
        AttachSafeAreaToTitleSceneOnlyInternal();
        SetupLobbySceneInternal(prefab);
        SetupGameSceneInternal(prefab);
        EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ArenaSetup] BatchSetupAllScenesStep27 완료 (TitleScene 수동 배치 보존 + SafeAreaFitter, LobbyScene, Game_BattleRoyale 저장됨).");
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
            EnsureSafeAreaFitter(uiRoot);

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
    // 3. LobbyScene 셋업 (27단계: 브롤스타즈 스타일 중앙 3D 드래그 쇼케이스 + 4분할 2D HUD + 전적/리더보드 팝업)
    // =========================================================================
    private static void SetupLobbySceneInternal(GameObject settingsPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
        TMP_FontAsset font = LoadFont();

        // 3-1. 우주 스카이박스 / 스튜디오 키라이트 / 은은한 격납고 깊이감 안개
        ConfigureSciFiRenderSettings(0.0072f);
        ConfigureDirectionalLight(new Vector3(36f, -24f, 0f), new Color(0.92f, 0.96f, 1f, 1f), 1.05f);

        // 3-2. 중앙 3D 입체 원형 SF 무대 + 대칭 격납고 배경 실루엣 (보스·드론·VORTEX 네온 제외)
        DestroyExistingRoot("LobbyDiorama_Root");
        GameObject dioramaRoot = new GameObject("LobbyDiorama_Root");
        Transform rootTf = dioramaRoot.transform;

        // 우주 별빛 파티클 배치
        CreateStarfieldVFX(rootTf, 40f);

        // SF 아레나 격납고 바닥 타일 (Y=0) + 화면 정중앙(X=0) 일체형 3D 원형 영웅 발판 (직경 3.4m, 상단 Y=0.14)
        BuildArenaFloorPatch(rootTf, new Vector3(0f, 0f, 2.0f), 5, 4, 4f);
        Vector3 lobbyStageCenter = new Vector3(0f, 0f, 0f);
        const float lobbyStageTopY = 0.14f;
        BuildCircularSciFiStage("HeroPedestal", rootTf, lobbyStageCenter, 3.4f, 3.4f, lobbyStageTopY);

        // 대칭 후방 격납고 실루엣 (벽 · 좌우 기둥 · 좌우 곡면 배리어 · 중앙 에너지 아치)
        PlacePrefab(Wall21APath, "HangarWall_Center", rootTf, new Vector3(0f, 0f, 9.0f), new Vector3(0f, 180f, 0f), Vector3.one * 1.28f);
        PlacePrefab(Pillar1APath, "HangarPillar_Left", rootTf, new Vector3(-5.0f, 0f, 4.4f), Vector3.zero, Vector3.one);
        PlacePrefab(Pillar1BPath, "HangarPillar_Right", rootTf, new Vector3(5.0f, 0f, 4.4f), Vector3.zero, Vector3.one);
        PlacePrefab(BarrierRoundPath, "HangarBarrier_Left", rootTf, new Vector3(-4.4f, 0f, 2.0f), new Vector3(0f, 32f, 0f), Vector3.one * 0.92f);
        PlacePrefab(BarrierRoundPath, "HangarBarrier_Right", rootTf, new Vector3(4.4f, 0f, 2.0f), new Vector3(0f, -32f, 0f), Vector3.one * 0.92f);
        PlacePrefab(ForceFieldPath, "HangarForceField", rootTf, new Vector3(0f, 0.02f, 5.6f), Vector3.zero, new Vector3(1.15f, 1.0f, 1.0f));

        // 정중앙 3D 쇼케이스 피벗(HeroShowcasePivot) + 기본 히어로 1기 + 6종 캐릭터/5종 스킨 실시간 교체 컨트롤러
        GameObject showcasePivotGo = new GameObject("HeroShowcasePivot");
        showcasePivotGo.transform.SetParent(rootTf, false);
        showcasePivotGo.transform.localPosition = new Vector3(lobbyStageCenter.x, lobbyStageTopY, lobbyStageCenter.z);
        showcasePivotGo.transform.localEulerAngles = new Vector3(0f, 172f, 0f);

        GameObject hero = PlacePrefab(PlayerPrefabPath, "Lobby_PlayerHero", showcasePivotGo.transform, Vector3.zero, Vector3.zero, Vector3.one * 1.18f);
        ConfigureHeroDioramaActor(hero, false, 0.0f, 1.0f, 2.5f, 5.5f, 6.5f, 10.5f);

        LobbyCharacterRotator heroRotator = showcasePivotGo.AddComponent<LobbyCharacterRotator>();
        SerializedObject rotSo = new SerializedObject(heroRotator);
        SetObjRef(rotSo, "targetTransform", showcasePivotGo.transform);
        rotSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(heroRotator);

        LobbyHeroShowcaseController showcaseCtrl = showcasePivotGo.AddComponent<LobbyHeroShowcaseController>();
        WireLobbyHeroShowcaseController(showcaseCtrl, showcasePivotGo.transform, hero, heroRotator);

        // 중앙 영웅 스튜디오 3점 조명 + 후방 아치 바이올렛 글로우
        CreatePointLight("StudioLight_LobbyFront", rootTf, new Vector3(0f, 3.3f, -3.4f), new Color(0.76f, 0.92f, 1f, 1f), 6.4f, 15f);
        CreatePointLight("StudioLight_LobbyRimCyan", rootTf, new Vector3(-3.6f, 3.2f, 2.8f), new Color(0.26f, 0.86f, 1f, 1f), 7.8f, 15f);
        CreatePointLight("StudioLight_LobbyRimGold", rootTf, new Vector3(3.6f, 3.2f, 2.8f), new Color(1f, 0.62f, 0.26f, 1f), 7.2f, 15f);
        CreatePointLight("StudioLight_HangarBack", rootTf, new Vector3(0f, 4.6f, 6.6f), new Color(0.48f, 0.36f, 1f, 1f), 6.8f, 18f);

        // 3-3. 메인 카메라 중앙 쇼케이스 프레이밍
        BackdropCameraController camCtrl = null;
        Camera mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.fieldOfView = 44f;
            mainCam.farClipPlane = 120f;
            mainCam.transform.position = new Vector3(0f, 2.15f, -5.25f);
            mainCam.transform.LookAt(new Vector3(0f, 1.18f, 0.15f));

            camCtrl = mainCam.GetComponent<BackdropCameraController>();
            if (camCtrl == null) camCtrl = mainCam.gameObject.AddComponent<BackdropCameraController>();
            camCtrl.ConfigurePanAndSway(new Vector3(0f, 2.15f, -5.25f), new Vector3(0f, 1.18f, 0.15f), 0.32f, 0.06f, 0.10f);
            EditorUtility.SetDirty(camCtrl);
        }

        // 3-4. 브롤스타즈 스타일 2D HUD 구축 + SafeAreaFitter + 전적/리더보드 팝업 연결
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        LobbyUIManager lobbyMgr = Object.FindAnyObjectByType<LobbyUIManager>();
        if (canvas != null)
        {
            EnsureStandardCanvasScaler(canvas);
            Transform uiRoot = lobbyMgr != null ? lobbyMgr.transform : canvas.transform;
            EnsureSafeAreaFitter(uiRoot);

            // 기존 ProfileText 를 안전하게 대피시킨 뒤 이전 임시 컨테이너를 정리합니다.
            TextMeshProUGUI profileText = FindChildComponent<TextMeshProUGUI>(uiRoot, "ProfileText");
            if (profileText != null) profileText.transform.SetParent(uiRoot, false);

            DestroyChildIfExists(uiRoot, "ProfileBadgeBg");
            DestroyChildIfExists(uiRoot, "ProfileBadgeButton");
            DestroyChildIfExists(uiRoot, "LeaderboardButton");
            DestroyChildIfExists(uiRoot, "TopCurrencyBar");
            DestroyChildIfExists(uiRoot, "LeftSideDock");
            DestroyChildIfExists(uiRoot, "ModeSelectBanner");
            DestroyChildIfExists(uiRoot, "LobbyToast");
            DestroyChildIfExists(uiRoot, "LobbyProfilePopup");
            DestroyChildIfExists(uiRoot, "LobbyCharacterSelectUI");
            DestroyChildIfExists(uiRoot, "LobbyShopUI");
            DestroyChildIfExists(uiRoot, "LobbyModeSelectUI");

            // ===== [상단 좌측] 클릭형 프로필 배지 (닉네임 + 트로피 + 전적/리더보드 팝업 오픈) =====
            GameObject badgeObj = CreateUIObject("ProfileBadgeButton", uiRoot);
            badgeObj.transform.SetAsFirstSibling();
            RectTransform badgeRt = badgeObj.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(36f, -28f);
            badgeRt.sizeDelta = new Vector2(468f, 102f);

            Image badgeImg = badgeObj.AddComponent<Image>();
            ApplySprite(badgeImg, LoadSprite(SpriteProfileContainer), 2.5f, new Color(0.86f, 0.93f, 1f, 0.94f));
            Button profileBadgeBtn = badgeObj.AddComponent<Button>();
            profileBadgeBtn.targetGraphic = badgeImg;

            // 좌측 아바타 엠블럼 배경 + 우주인 아이콘
            GameObject avatarBox = CreateUIObject("AvatarIconBg", badgeObj.transform);
            RectTransform avRt = avatarBox.GetComponent<RectTransform>();
            avRt.anchorMin = new Vector2(0f, 0.5f);
            avRt.anchorMax = new Vector2(0f, 0.5f);
            avRt.pivot = new Vector2(0f, 0.5f);
            avRt.anchoredPosition = new Vector2(18f, 0f);
            avRt.sizeDelta = new Vector2(68f, 68f);
            Image avBgImg = avatarBox.AddComponent<Image>();
            avBgImg.color = new Color(0.10f, 0.24f, 0.44f, 0.95f);
            avBgImg.raycastTarget = false;

            GameObject avatarIcon = CreateUIObject("AvatarIcon", avatarBox.transform);
            RectTransform avIconRt = avatarIcon.GetComponent<RectTransform>();
            avIconRt.anchorMin = new Vector2(0.14f, 0.14f);
            avIconRt.anchorMax = new Vector2(0.86f, 0.86f);
            avIconRt.offsetMin = Vector2.zero;
            avIconRt.offsetMax = Vector2.zero;
            Image avIconImg = avatarIcon.AddComponent<Image>();
            ApplySprite(avIconImg, LoadSprite(SpriteIconAstronaut), 1f, new Color(0.45f, 0.94f, 1f, 1f));
            avIconImg.preserveAspect = true;
            avIconImg.raycastTarget = false;

            // 닉네임 텍스트
            if (profileText == null)
            {
                profileText = CreateTMP("ProfileText", badgeObj.transform, font, "플레이어", 28f, FontStyles.Bold, new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
            }
            else
            {
                profileText.transform.SetParent(badgeObj.transform, false);
                if (font != null) profileText.font = font;
                profileText.fontSize = 28f;
                profileText.fontStyle = FontStyles.Bold;
                profileText.alignment = TextAlignmentOptions.MidlineLeft;
                profileText.color = new Color(0.96f, 0.98f, 1f, 1f);
                profileText.raycastTarget = false;
            }
            RectTransform pTxtRt = profileText.rectTransform;
            pTxtRt.anchorMin = new Vector2(0f, 1f);
            pTxtRt.anchorMax = new Vector2(1f, 1f);
            pTxtRt.pivot = new Vector2(0f, 1f);
            pTxtRt.offsetMin = new Vector2(102f, -54f);
            pTxtRt.offsetMax = new Vector2(-18f, -10f);

            // 배지 하단 트로피 아이콘 + 트로피 수치 + 전적/랭킹 힌트
            GameObject trophyIconObj = CreateUIObject("TrophyIcon", badgeObj.transform);
            RectTransform trIconRt = trophyIconObj.GetComponent<RectTransform>();
            trIconRt.anchorMin = new Vector2(0f, 0f);
            trIconRt.anchorMax = new Vector2(0f, 0f);
            trIconRt.pivot = new Vector2(0f, 0f);
            trIconRt.anchoredPosition = new Vector2(102f, 14f);
            trIconRt.sizeDelta = new Vector2(28f, 28f);
            Image trIconImg = trophyIconObj.AddComponent<Image>();
            ApplySprite(trIconImg, LoadSprite(SpriteIconTrophy), 1f, new Color(1f, 0.84f, 0.24f, 1f));
            trIconImg.preserveAspect = true;
            trIconImg.raycastTarget = false;

            TextMeshProUGUI trophiesTmp = CreateTMP("TrophiesText", badgeObj.transform, font, "0", 24f, FontStyles.Bold, new Color(1f, 0.86f, 0.32f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform trTxtRt = trophiesTmp.rectTransform;
            trTxtRt.anchorMin = new Vector2(0f, 0f);
            trTxtRt.anchorMax = new Vector2(0f, 0f);
            trTxtRt.pivot = new Vector2(0f, 0f);
            trTxtRt.anchoredPosition = new Vector2(138f, 10f);
            trTxtRt.sizeDelta = new Vector2(150f, 36f);

            TextMeshProUGUI profileHintTmp = CreateTMP("ProfileHintText", badgeObj.transform, font, "전적 · 랭킹 ▸", 18f, FontStyles.Bold, new Color(0.56f, 0.90f, 1f, 0.92f), TextAlignmentOptions.MidlineRight);
            RectTransform hintRt = profileHintTmp.rectTransform;
            hintRt.anchorMin = new Vector2(1f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(1f, 0f);
            hintRt.anchoredPosition = new Vector2(-20f, 12f);
            hintRt.sizeDelta = new Vector2(160f, 32f);

            // 좌상단 리더보드 바로가기 정사각 버튼
            Button leaderboardBtn = CreateIconSquareButton("LeaderboardButton", uiRoot, "blue", LoadSprite(SpriteIconRanking), new Vector2(88f, 88f));
            RectTransform lbRt = leaderboardBtn.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0f, 1f);
            lbRt.anchorMax = new Vector2(0f, 1f);
            lbRt.pivot = new Vector2(0f, 1f);
            lbRt.anchoredPosition = new Vector2(518f, -35f);

            // ===== [상단 우측] 코인 · 보석 재화 카운터 + 설정 버튼 =====
            GameObject currencyBar = CreateUIObject("TopCurrencyBar", uiRoot);
            RectTransform cbRt = currencyBar.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(1f, 1f);
            cbRt.anchorMax = new Vector2(1f, 1f);
            cbRt.pivot = new Vector2(1f, 1f);
            cbRt.anchoredPosition = new Vector2(-134f, -36f);
            cbRt.sizeDelta = new Vector2(464f, 76f);

            TextMeshProUGUI coinsTmp = CreateCurrencyPill(
                "CoinsPill", currencyBar.transform, font, new Vector2(-240f, 0f), new Vector2(224f, 74f),
                LoadSprite(SpriteIconStar), new Color(1f, 0.84f, 0.24f, 1f), new Color(1f, 0.90f, 0.50f, 1f));

            TextMeshProUGUI gemsTmp = CreateCurrencyPill(
                "GemsPill", currencyBar.transform, font, new Vector2(0f, 0f), new Vector2(224f, 74f),
                LoadSprite(SpriteIconDiamond), new Color(0.32f, 0.96f, 0.88f, 1f), new Color(0.55f, 1f, 0.94f, 1f));

            Button settingsBtn = CreateOrReplaceTopRightSettingsButton(uiRoot, new Vector2(-36f, -32f), new Vector2(84f, 84f));

            // ===== [좌측 사이드 도크] [캐릭터] / [상점] 대형 버튼 (28·29단계 팝업 연결 슬롯) =====
            GameObject leftDock = CreateUIObject("LeftSideDock", uiRoot);
            RectTransform ldRt = leftDock.GetComponent<RectTransform>();
            ldRt.anchorMin = new Vector2(0f, 0.5f);
            ldRt.anchorMax = new Vector2(0f, 0.5f);
            ldRt.pivot = new Vector2(0f, 0.5f);
            ldRt.anchoredPosition = new Vector2(36f, -12f);
            ldRt.sizeDelta = new Vector2(256f, 250f);

            Button characterBtn = CreateLobbySideDockButton(
                "CharacterButton", leftDock.transform, font, new Vector2(0f, 64f), new Vector2(252f, 110f),
                "blue-sparkle", LoadSprite(SpriteIconAstronaut), "캐릭터", "커스터마이징");

            Button shopBtn = CreateLobbySideDockButton(
                "ShopButton", leftDock.transform, font, new Vector2(0f, -64f), new Vector2(252f, 110f),
                "purple-sparkle", LoadSprite(SpriteIconShop), "상점", "스킨 · 아이템");

            // ===== [우측 하단 액션 도크] [모드 선택] 배너 카드 + 대형 골드 [매칭 시작] 버튼 =====
            GameObject modeObj = CreateUIObject("ModeSelectBanner", uiRoot);
            RectTransform modeRt = modeObj.GetComponent<RectTransform>();
            modeRt.anchorMin = new Vector2(1f, 0f);
            modeRt.anchorMax = new Vector2(1f, 0f);
            modeRt.pivot = new Vector2(1f, 0f);
            modeRt.anchoredPosition = new Vector2(-40f, 188f);
            modeRt.sizeDelta = new Vector2(472f, 114f);

            Image modeImg = modeObj.AddComponent<Image>();
            ApplySprite(modeImg, LoadSprite(SpriteItemInfoContainer), 2.5f, new Color(0.84f, 0.92f, 1f, 0.95f));
            Button modeBtn = modeObj.AddComponent<Button>();
            modeBtn.targetGraphic = modeImg;

            GameObject modeIconBg = CreateUIObject("ModeIconBg", modeObj.transform);
            RectTransform miBgRt = modeIconBg.GetComponent<RectTransform>();
            miBgRt.anchorMin = new Vector2(0f, 0.5f);
            miBgRt.anchorMax = new Vector2(0f, 0.5f);
            miBgRt.pivot = new Vector2(0f, 0.5f);
            miBgRt.anchoredPosition = new Vector2(20f, 0f);
            miBgRt.sizeDelta = new Vector2(72f, 72f);
            Image miBgImg = modeIconBg.AddComponent<Image>();
            miBgImg.color = new Color(0.08f, 0.22f, 0.42f, 0.94f);
            miBgImg.raycastTarget = false;

            GameObject modeIcon = CreateUIObject("ModeIcon", modeIconBg.transform);
            RectTransform miRt = modeIcon.GetComponent<RectTransform>();
            miRt.anchorMin = new Vector2(0.16f, 0.16f);
            miRt.anchorMax = new Vector2(0.84f, 0.84f);
            miRt.offsetMin = Vector2.zero;
            miRt.offsetMax = Vector2.zero;
            Image miImg = modeIcon.AddComponent<Image>();
            ApplySprite(miImg, LoadSprite(SpriteIconBattle), 1f, new Color(0.38f, 0.92f, 1f, 1f));
            miImg.preserveAspect = true;
            miImg.raycastTarget = false;

            Color bannerDarkOutline = new Color(0.043f, 0.071f, 0.133f, 0.96f); // #0B1222
            TextMeshProUGUI modeTagTmp = CreateReadableNormalTMP("ModeTag", modeObj.transform, font, "GAME MODE  ·  변경 ▸", 16f, new Color(0.50f, 0.90f, 1f, 0.98f), TextAlignmentOptions.MidlineLeft, bannerDarkOutline);
            RectTransform mtTagRt = modeTagTmp.rectTransform;
            mtTagRt.anchorMin = new Vector2(0f, 1f);
            mtTagRt.anchorMax = new Vector2(1f, 1f);
            mtTagRt.pivot = new Vector2(0f, 1f);
            mtTagRt.offsetMin = new Vector2(108f, -34f);
            mtTagRt.offsetMax = new Vector2(-18f, -12f);

            TextMeshProUGUI modeTitleTmp = CreateReadableNormalTMP("ModeTitleText", modeObj.transform, font, "솔로 배틀로얄", 28f, Color.white, TextAlignmentOptions.MidlineLeft, bannerDarkOutline);
            RectTransform mtTitleRt = modeTitleTmp.rectTransform;
            mtTitleRt.anchorMin = new Vector2(0f, 0.5f);
            mtTitleRt.anchorMax = new Vector2(1f, 0.5f);
            mtTitleRt.pivot = new Vector2(0f, 0.5f);
            mtTitleRt.offsetMin = new Vector2(108f, -14f);
            mtTitleRt.offsetMax = new Vector2(-18f, 24f);

            TextMeshProUGUI modeSubTmp = CreateReadableNormalTMP("ModeSubtitleText", modeObj.transform, font, "6인 경쟁전 · 3분 30초 · 아레나 워든", 18f, new Color(0.84f, 0.92f, 1f, 0.96f), TextAlignmentOptions.MidlineLeft, bannerDarkOutline);
            RectTransform mtSubRt = modeSubTmp.rectTransform;
            mtSubRt.anchorMin = new Vector2(0f, 0f);
            mtSubRt.anchorMax = new Vector2(1f, 0f);
            mtSubRt.pivot = new Vector2(0f, 0f);
            mtSubRt.offsetMin = new Vector2(108f, 12f);
            mtSubRt.offsetMax = new Vector2(-18f, 38f);

            // 대형 골드 [매칭 시작] 버튼 (브롤스타즈 PLAY 버튼 감성)
            Button startBtn = FindChildComponent<Button>(uiRoot, "StartButton");
            if (startBtn != null)
            {
                RectTransform rt = startBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-40f, 40f);
                rt.sizeDelta = new Vector2(472f, 134f);
                ApplyButtonSprites(startBtn, "large", "yellow-sparkle");

                TextMeshProUGUI startLabel = startBtn.GetComponentInChildren<TextMeshProUGUI>(true);
                if (startLabel != null)
                {
                    if (font != null) startLabel.font = font;
                    startLabel.text = "매칭 시작";
                    startLabel.fontSize = 38f;
                    startLabel.fontStyle = FontStyles.Bold;
                    startLabel.color = Color.white;
                    startLabel.alignment = TextAlignmentOptions.Center;
                }

                Transform oldRocket = startBtn.transform.Find("StartRocketIcon");
                if (oldRocket != null) Object.DestroyImmediate(oldRocket.gameObject);
                GameObject rocketObj = CreateUIObject("StartRocketIcon", startBtn.transform);
                RectTransform rRt = rocketObj.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(0f, 0.5f);
                rRt.anchorMax = new Vector2(0f, 0.5f);
                rRt.pivot = new Vector2(0f, 0.5f);
                rRt.anchoredPosition = new Vector2(42f, 2f);
                rRt.sizeDelta = new Vector2(50f, 50f);
                Image rImg = rocketObj.AddComponent<Image>();
                ApplySprite(rImg, LoadSprite(SpriteIconRocket), 1f, Color.white);
                rImg.preserveAspect = true;
                rImg.raycastTarget = false;
            }

            // 하단 중앙 상태 안내 문구 (좌·우 도크와 겹치지 않도록 중앙 하단 정렬)
            TextMeshProUGUI statusText = FindChildComponent<TextMeshProUGUI>(uiRoot, "StatusText");
            if (statusText != null)
            {
                RectTransform rt = statusText.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 26f);
                rt.sizeDelta = new Vector2(820f, 44f);
                if (font != null) statusText.font = font;
                statusText.alignment = TextAlignmentOptions.Center;
                statusText.fontSize = 22f;
            }

            // 하단 중앙 토스트 배너 (캐릭터·상점·모드 버튼 피드백용, 기본 비활성)
            GameObject toastObj = CreateUIObject("LobbyToast", uiRoot);
            RectTransform toastRt = toastObj.GetComponent<RectTransform>();
            toastRt.anchorMin = new Vector2(0.5f, 0f);
            toastRt.anchorMax = new Vector2(0.5f, 0f);
            toastRt.pivot = new Vector2(0.5f, 0f);
            toastRt.anchoredPosition = new Vector2(0f, 84f);
            toastRt.sizeDelta = new Vector2(680f, 58f);
            Image toastBg = toastObj.AddComponent<Image>();
            toastBg.color = new Color(0.05f, 0.11f, 0.24f, 0.92f);
            toastBg.raycastTarget = false;
            TextMeshProUGUI toastTmp = CreateTMP("ToastText", toastObj.transform, font, "", 22f, FontStyles.Bold, new Color(0.68f, 0.95f, 1f, 1f), TextAlignmentOptions.Center);
            StretchFull(toastTmp.rectTransform);
            toastObj.SetActive(false);

            // ===== [전적 & 리더보드 TOP 10 2탭 팝업] =====
            LobbyProfilePopupUI profilePopup = BuildLobbyProfilePopup(uiRoot, font);

            // ===== [28단계 캐릭터 & 스킨 선택 좌·우 분할 팝업] =====
            LobbyCharacterSelectUI characterSelectUI = BuildLobbyCharacterSelectUI(uiRoot, font, showcaseCtrl, lobbyMgr);

            // ===== [29단계 상점 좌·우 분할 팝업 (코인·보석 구매 + 3D 미리보기)] =====
            LobbyShopUI shopUI = BuildLobbyShopUI(uiRoot, font, showcaseCtrl, lobbyMgr);
            if (characterSelectUI != null && shopUI != null)
            {
                SerializedObject csSo = new SerializedObject(characterSelectUI);
                SetObjRef(csSo, "shopUI", shopUI);
                csSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // ===== [30단계 게임 모드 3종 선택 팝업 (배틀로얄 · 봇 연습전 · 스피드 듀얼)] =====
            LobbyModeSelectUI modeSelectUI = BuildLobbyModeSelectUI(uiRoot, font, lobbyMgr);

            // 매칭 오버레이의 [모드명] 추가 · 가독성 개선(Non-Bold + #0B1222 외곽선) · [매칭 취소] 버튼 완성 및 최상단 정렬
            TextMeshProUGUI overlayModeTmp = null;
            Transform overlayTf = uiRoot.Find("MatchingOverlay");
            if (overlayTf != null)
            {
                Image overlayImg = overlayTf.GetComponent<Image>();
                if (overlayImg != null && overlayImg.sprite == null)
                {
                    ApplySprite(overlayImg, LoadSprite(SpritePauseContainer), 2.5f, new Color(0.92f, 0.95f, 1f, 0.96f));
                }

                // 기존 오버레이 내 텍스트들을 모두 Non-Bold + 진한 외곽선(#0B1222)으로 통일해 가독성을 확보합니다.
                TextMeshProUGUI[] existingOverlayTexts = overlayTf.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < existingOverlayTexts.Length; i++)
                {
                    TextMeshProUGUI t = existingOverlayTexts[i];
                    if (t == null) continue;
                    if (font != null) t.font = font;
                    t.fontStyle = FontStyles.Normal;
                    Outline ol = t.GetComponent<Outline>();
                    if (ol == null) ol = t.gameObject.AddComponent<Outline>();
                    ol.effectColor = bannerDarkOutline;
                    ol.effectDistance = new Vector2(1.4f, -1.4f);
                    ol.enabled = true;
                }

                // 선택 모드명 배지(OverlayModeText) 생성 또는 갱신
                Transform oldModeTitle = overlayTf.Find("OverlayModeText");
                if (oldModeTitle != null) Object.DestroyImmediate(oldModeTitle.gameObject);
                overlayModeTmp = CreateReadableNormalTMP(
                    "OverlayModeText", overlayTf, font, "솔로 배틀로얄", 34f,
                    new Color(0.45f, 0.92f, 1.00f, 1f), TextAlignmentOptions.Center, bannerDarkOutline);
                RectTransform omRt = overlayModeTmp.rectTransform;
                omRt.anchorMin = new Vector2(0.5f, 0.5f);
                omRt.anchorMax = new Vector2(0.5f, 0.5f);
                omRt.pivot = new Vector2(0.5f, 0.5f);
                omRt.anchoredPosition = new Vector2(0f, 152f);
                omRt.sizeDelta = new Vector2(680f, 52f);

                Button cancelBtn = FindChildComponent<Button>(overlayTf, "CancelButton");
                if (cancelBtn != null)
                {
                    ApplyButtonSprites(cancelBtn, "medium", "pink");
                    TextMeshProUGUI cancelLbl = cancelBtn.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (cancelLbl != null)
                    {
                        cancelLbl.fontStyle = FontStyles.Normal;
                        cancelLbl.color = Color.white;
                    }
                }
                overlayTf.SetAsLastSibling();
            }

            // 공용 사운드 설정 팝업 (최상위 모달)
            SettingsPopupUI settingsPopup = InstantiateOrReplaceSettingsPopup(uiRoot, settingsPrefab, false);

            if (lobbyMgr != null)
            {
                SerializedObject so = new SerializedObject(lobbyMgr);
                SetObjRef(so, "profileText", profileText);
                SetObjRef(so, "coinsText", coinsTmp);
                SetObjRef(so, "gemsText", gemsTmp);
                SetObjRef(so, "trophiesText", trophiesTmp);
                SetObjRef(so, "profileBadgeButton", profileBadgeBtn);
                SetObjRef(so, "leaderboardButton", leaderboardBtn);
                SetObjRef(so, "profilePopup", profilePopup);
                SetObjRef(so, "characterSelectUI", characterSelectUI);
                SetObjRef(so, "shopUI", shopUI);
                SetObjRef(so, "modeSelectUI", modeSelectUI);
                SetObjRef(so, "overlayModeText", overlayModeTmp);
                SetObjRef(so, "characterButton", characterBtn);
                SetObjRef(so, "shopButton", shopBtn);
                SetObjRef(so, "modeSelectButton", modeBtn);
                SetObjRef(so, "modeTitleText", modeTitleTmp);
                SetObjRef(so, "modeSubtitleText", modeSubTmp);
                SetObjRef(so, "toastRoot", toastObj);
                SetObjRef(so, "toastText", toastTmp);
                SetObjRef(so, "settingsButton", settingsBtn);
                SetObjRef(so, "settingsPopup", settingsPopup);
                SetObjRef(so, "backdropCamera", camCtrl);
                SetObjRef(so, "characterRotator", heroRotator);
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
            EnsureSafeAreaFitter(uiRoot);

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

    // [27단계] 씬의 UI 루트 컨테이너(Canvas 자체가 아닌 풀스트레치 자식)에 모바일 노치 대응 SafeAreaFitter 를 일괄 부착합니다.
    private static void EnsureSafeAreaFitter(Transform uiRoot)
    {
        if (uiRoot == null || uiRoot.GetComponent<Canvas>() != null) return;
        SafeAreaFitter fitter = uiRoot.GetComponent<SafeAreaFitter>();
        if (fitter == null)
        {
            fitter = uiRoot.gameObject.AddComponent<SafeAreaFitter>();
        }
        EditorUtility.SetDirty(fitter);
    }

    private static void DestroyChildIfExists(Transform parent, string childName)
    {
        if (parent == null) return;
        Transform t = parent.Find(childName);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }

    // [27단계] 우상단 재화(코인/보석) 알약형 카운터를 생성합니다.
    private static TextMeshProUGUI CreateCurrencyPill(
        string name, Transform parent, TMP_FontAsset font, Vector2 anchoredPos, Vector2 size,
        Sprite iconSprite, Color iconTint, Color textColor)
    {
        GameObject pill = CreateUIObject(name, parent);
        RectTransform rt = pill.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image bg = pill.AddComponent<Image>();
        ApplySprite(bg, LoadSprite(SpriteProfileContainer), 2.5f, new Color(0.84f, 0.90f, 1f, 0.92f));
        bg.raycastTarget = false;

        GameObject iconObj = CreateUIObject("Icon", pill.transform);
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0f, 0.5f);
        iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(18f, 0f);
        iconRt.sizeDelta = new Vector2(38f, 38f);
        Image iconImg = iconObj.AddComponent<Image>();
        ApplySprite(iconImg, iconSprite, 1f, iconTint);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        TextMeshProUGUI valTmp = CreateTMP("ValueText", pill.transform, font, "0", 26f, FontStyles.Bold, textColor, TextAlignmentOptions.MidlineRight);
        RectTransform valRt = valTmp.rectTransform;
        valRt.anchorMin = new Vector2(0f, 0f);
        valRt.anchorMax = new Vector2(1f, 1f);
        valRt.offsetMin = new Vector2(64f, 4f);
        valRt.offsetMax = new Vector2(-20f, -4f);
        return valTmp;
    }

    // [27단계] 좌측 사이드 도크용 [캐릭터]/[상점] 대형 버튼을 생성합니다.
    private static Button CreateLobbySideDockButton(
        string name, Transform parent, TMP_FontAsset font, Vector2 anchoredPos, Vector2 size,
        string colorKey, Sprite iconSprite, string title, string subtitle)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image bg = btnObj.AddComponent<Image>();
        bg.color = Color.white;
        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = bg;
        ApplyButtonSprites(btn, "large", colorKey);

        GameObject iconObj = CreateUIObject("Icon", btnObj.transform);
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchorMin = new Vector2(0f, 0.5f);
        iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(24f, 2f);
        iconRt.sizeDelta = new Vector2(52f, 52f);
        Image iconImg = iconObj.AddComponent<Image>();
        ApplySprite(iconImg, iconSprite, 1f, Color.white);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        TextMeshProUGUI titleTmp = CreateTMP("Title", btnObj.transform, font, title, 28f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
        RectTransform tRt = titleTmp.rectTransform;
        tRt.anchorMin = new Vector2(0f, 0.5f);
        tRt.anchorMax = new Vector2(1f, 0.5f);
        tRt.pivot = new Vector2(0f, 0.5f);
        tRt.offsetMin = new Vector2(88f, -6f);
        tRt.offsetMax = new Vector2(-16f, 34f);

        TextMeshProUGUI subTmp = CreateTMP("Subtitle", btnObj.transform, font, subtitle, 16f, FontStyles.Bold, new Color(0.84f, 0.94f, 1f, 0.92f), TextAlignmentOptions.MidlineLeft);
        RectTransform sRt = subTmp.rectTransform;
        sRt.anchorMin = new Vector2(0f, 0.5f);
        sRt.anchorMax = new Vector2(1f, 0.5f);
        sRt.pivot = new Vector2(0f, 0.5f);
        sRt.offsetMin = new Vector2(88f, -34f);
        sRt.offsetMax = new Vector2(-16f, -6f);

        return btn;
    }

    // [27단계] 최근 10경기 전적 & 트로피 TOP 10 리더보드 2탭 팝업을 자동 조립합니다. (고정 10행 재사용 구조)
    private static LobbyProfilePopupUI BuildLobbyProfilePopup(Transform parent, TMP_FontAsset font)
    {
        GameObject root = CreateUIObject("LobbyProfilePopup", parent);
        StretchFull(root.GetComponent<RectTransform>());
        LobbyProfilePopupUI ctrl = root.AddComponent<LobbyProfilePopupUI>();

        // 바깥 어두운 오버레이 (클릭 시 닫힘)
        GameObject dimObj = CreateUIObject("DimBackground", root.transform);
        StretchFull(dimObj.GetComponent<RectTransform>());
        Image dimImg = dimObj.AddComponent<Image>();
        dimImg.color = new Color(0.02f, 0.04f, 0.10f, 0.78f);
        Button dimBtn = dimObj.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;

        // 중앙 메인 팝업 창 (1140 x 840)
        GameObject winObj = CreateUIObject("WindowPanel", root.transform);
        SetCenterRect(winObj.GetComponent<RectTransform>(), Vector2.zero, new Vector2(1140f, 840f));
        Image winImg = winObj.AddComponent<Image>();
        Sprite panelSprite = LoadSprite(SpriteShopContainer);
        if (panelSprite == null) panelSprite = LoadSprite(SpriteSettingContainer);
        ApplySprite(winImg, panelSprite, 2.5f, new Color(0.90f, 0.94f, 1f, 0.98f));

        // 상단 플레이어 이름 & 보유 재화 요약
        TextMeshProUGUI headerName = CreateTMP("HeaderPlayerName", winObj.transform, font, "플레이어", 36f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft);
        RectTransform hnRt = headerName.rectTransform;
        hnRt.anchorMin = new Vector2(0f, 1f);
        hnRt.anchorMax = new Vector2(1f, 1f);
        hnRt.pivot = new Vector2(0f, 1f);
        hnRt.offsetMin = new Vector2(54f, -84f);
        hnRt.offsetMax = new Vector2(-210f, -26f);

        TextMeshProUGUI headerStats = CreateTMP("HeaderStats", winObj.transform, font, "트로피 0   코인 0   보석 0", 22f, FontStyles.Bold, new Color(0.84f, 0.94f, 1f, 1f), TextAlignmentOptions.MidlineLeft);
        RectTransform hsRt = headerStats.rectTransform;
        hsRt.anchorMin = new Vector2(0f, 1f);
        hsRt.anchorMax = new Vector2(1f, 1f);
        hsRt.pivot = new Vector2(0f, 1f);
        hsRt.offsetMin = new Vector2(54f, -118f);
        hsRt.offsetMax = new Vector2(-210f, -82f);

        // 우상단 [새로고침] & [X] 닫기 버튼
        Button refreshBtn = CreateIconSquareButton("RefreshButton", winObj.transform, "blue", LoadSprite(SpriteIconRefresh), new Vector2(68f, 68f));
        RectTransform refRt = refreshBtn.GetComponent<RectTransform>();
        refRt.anchorMin = new Vector2(1f, 1f);
        refRt.anchorMax = new Vector2(1f, 1f);
        refRt.pivot = new Vector2(1f, 1f);
        refRt.anchoredPosition = new Vector2(-118f, -34f);

        Button closeBtn = CreateIconSquareButton("CloseButton", winObj.transform, "pink", LoadSprite(SpriteIconClose), new Vector2(68f, 68f));
        RectTransform clsRt = closeBtn.GetComponent<RectTransform>();
        clsRt.anchorMin = new Vector2(1f, 1f);
        clsRt.anchorMax = new Vector2(1f, 1f);
        clsRt.pivot = new Vector2(1f, 1f);
        clsRt.anchoredPosition = new Vector2(-38f, -34f);

        // 2개 탭 버튼 ([최근 10경기 전적] / [트로피 TOP 10])
        Image histTabBg;
        Button histTabBtn = CreatePopupTabButton("HistoryTabButton", winObj.transform, font, new Vector2(-255f, -158f), new Vector2(490f, 58f), "최근 10경기 전적", out histTabBg);
        Image lbTabBg;
        Button lbTabBtn = CreatePopupTabButton("LeaderboardTabButton", winObj.transform, font, new Vector2(255f, -158f), new Vector2(490f, 58f), "트로피 TOP 10 리더보드", out lbTabBg);

        // 상태/안내 문구 (로딩·빈 목록·오류)
        TextMeshProUGUI statusTmp = CreateTMP("StatusMessage", winObj.transform, font, "", 24f, FontStyles.Bold, new Color(0.76f, 0.90f, 1f, 1f), TextAlignmentOptions.Center);
        RectTransform stRt = statusTmp.rectTransform;
        stRt.anchorMin = new Vector2(0.5f, 0.5f);
        stRt.anchorMax = new Vector2(0.5f, 0.5f);
        stRt.pivot = new Vector2(0.5f, 0.5f);
        stRt.anchoredPosition = new Vector2(0f, -20f);
        stRt.sizeDelta = new Vector2(960f, 64f);

        // 전적 10행 패널 & 리더보드 10행 패널 생성
        TextMeshProUGUI[] histRows;
        Image[] histBgs;
        GameObject histPanel = CreatePopupRowsPanel("HistoryPanel", winObj.transform, font, 10, out histRows, out histBgs);

        TextMeshProUGUI[] lbRows;
        Image[] lbBgs;
        GameObject lbPanel = CreatePopupRowsPanel("LeaderboardPanel", winObj.transform, font, 10, out lbRows, out lbBgs);
        lbPanel.SetActive(false);

        // 하단 내 전체 순위 바
        GameObject footerBar = CreateUIObject("MyRankFooter", winObj.transform);
        RectTransform ftRt = footerBar.GetComponent<RectTransform>();
        ftRt.anchorMin = new Vector2(0f, 0f);
        ftRt.anchorMax = new Vector2(1f, 0f);
        ftRt.pivot = new Vector2(0.5f, 0f);
        ftRt.offsetMin = new Vector2(48f, 28f);
        ftRt.offsetMax = new Vector2(-48f, 82f);
        Image ftImg = footerBar.AddComponent<Image>();
        ftImg.color = new Color(0.06f, 0.14f, 0.28f, 0.94f);
        ftImg.raycastTarget = false;

        TextMeshProUGUI myRankTmp = CreateTMP("MyGlobalRankText", footerBar.transform, font, "내 전체 랭킹: 집계 대기 중", 24f, FontStyles.Bold, new Color(0.88f, 0.96f, 1f, 1f), TextAlignmentOptions.Center);
        StretchFull(myRankTmp.rectTransform);

        // LobbyProfilePopupUI 직렬화 슬롯 일괄 바인딩
        SerializedObject so = new SerializedObject(ctrl);
        SetObjRef(so, "dimBackgroundButton", dimBtn);
        SetObjRef(so, "closeButton", closeBtn);
        SetObjRef(so, "refreshButton", refreshBtn);
        SetObjRef(so, "headerPlayerNameText", headerName);
        SetObjRef(so, "headerStatsText", headerStats);
        SetObjRef(so, "statusMessageText", statusTmp);
        SetObjRef(so, "myGlobalRankText", myRankTmp);
        SetObjRef(so, "historyTabButton", histTabBtn);
        SetObjRef(so, "leaderboardTabButton", lbTabBtn);
        SetObjRef(so, "historyTabBg", histTabBg);
        SetObjRef(so, "leaderboardTabBg", lbTabBg);
        SetObjRef(so, "historyPanel", histPanel);
        SetObjRef(so, "leaderboardPanel", lbPanel);
        SetObjRefArray(so, "historyRows", histRows);
        SetObjRefArray(so, "historyRowBgs", histBgs);
        SetObjRefArray(so, "leaderboardRows", lbRows);
        SetObjRefArray(so, "leaderboardRowBgs", lbBgs);
        so.ApplyModifiedPropertiesWithoutUndo();

        root.SetActive(false);
        return ctrl;
    }

    private static Button CreatePopupTabButton(
        string name, Transform parent, TMP_FontAsset font, Vector2 anchoredPos, Vector2 size, string label, out Image bgImg)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        bgImg = obj.AddComponent<Image>();
        bgImg.color = new Color(0.24f, 0.78f, 1f, 1f);
        Button btn = obj.AddComponent<Button>();
        btn.targetGraphic = bgImg;

        TextMeshProUGUI lbl = CreateTMP("Label", obj.transform, font, label, 24f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
        StretchFull(lbl.rectTransform);
        return btn;
    }

    private static GameObject CreatePopupRowsPanel(
        string name, Transform parent, TMP_FontAsset font, int rowCount,
        out TextMeshProUGUI[] rows, out Image[] bgs)
    {
        GameObject panel = CreateUIObject(name, parent);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0f, 0f);
        prt.anchorMax = new Vector2(1f, 1f);
        prt.offsetMin = new Vector2(48f, 96f);
        prt.offsetMax = new Vector2(-48f, -202f);

        rows = new TextMeshProUGUI[rowCount];
        bgs = new Image[rowCount];

        const float rowHeight = 48f;
        const float rowGap = 6f;
        for (int i = 0; i < rowCount; i++)
        {
            GameObject rowObj = CreateUIObject("Row_" + i, panel.transform);
            RectTransform rrt = rowObj.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.anchoredPosition = new Vector2(0f, -i * (rowHeight + rowGap));
            rrt.sizeDelta = new Vector2(0f, rowHeight);

            Image bg = rowObj.AddComponent<Image>();
            bg.color = (i % 2 == 0) ? new Color(0.08f, 0.14f, 0.26f, 0.86f) : new Color(0.11f, 0.18f, 0.32f, 0.86f);
            bg.raycastTarget = false;

            TextMeshProUGUI txt = CreateTMP("RowText", rowObj.transform, font, "", 22f, FontStyles.Normal, Color.white, TextAlignmentOptions.MidlineLeft);
            RectTransform trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(24f, 0f);
            trt.offsetMax = new Vector2(-24f, 0f);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.overflowMode = TextOverflowModes.Ellipsis;

            rowObj.SetActive(false);
            bgs[i] = bg;
            rows[i] = txt;
        }
        return panel;
    }

    private static void SetObjRefArray<T>(SerializedObject so, string propName, T[] items) where T : Object
    {
        SerializedProperty prop = so.FindProperty(propName);
        if (prop == null || items == null) return;
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }

    // [28단계] 로비 3D 쇼케이스 컨트롤러에 KayKit 영웅 6종과 SF 블래스터 5종, 공통 Animator 를 일괄 바인딩합니다.
    private static void WireLobbyHeroShowcaseController(
        LobbyHeroShowcaseController ctrl, Transform pivot, GameObject initialDefaultHero, LobbyCharacterRotator rotator)
    {
        if (ctrl == null) return;
        SerializedObject so = new SerializedObject(ctrl);
        SetObjRef(so, "showcasePivot", pivot);
        SetObjRef(so, "initialDefaultHero", initialDefaultHero);
        SetObjRef(so, "characterRotator", rotator);
        SetObjRef(so, "playerAnimController", AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerAnimControllerPath));

        string[] charIds =
        {
            "char_default",
            "char_knight",
            "char_mage",
            "char_ranger",
            "char_rogue",
            "char_rogue_hooded"
        };
        string[] modelPaths =
        {
            PlayerPrefabPath,
            HeroKnightPath,
            HeroMagePath,
            HeroRangerPath,
            HeroRoguePath,
            HeroRogueHoodedPath
        };
        string[] blasterPaths =
        {
            null, // Player.prefab 은 SM_Blaster_2_A_SW 가 이미 내장되어 있습니다.
            Blaster1Path,
            Blaster3Path,
            Blaster4Path,
            Blaster5Path,
            Blaster5Path
        };

        SerializedProperty slotsProp = so.FindProperty("characterSlots");
        if (slotsProp != null)
        {
            slotsProp.arraySize = charIds.Length;
            for (int i = 0; i < charIds.Length; i++)
            {
                SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("characterId").stringValue = charIds[i];
                elem.FindPropertyRelative("modelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(modelPaths[i]);
                elem.FindPropertyRelative("blasterPrefab").objectReferenceValue = !string.IsNullOrEmpty(blasterPaths[i])
                    ? AssetDatabase.LoadAssetAtPath<GameObject>(blasterPaths[i])
                    : null;
                elem.FindPropertyRelative("modelScale").floatValue = 1.18f;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ctrl);
    }

    // [28단계] 중앙 3D 단상을 비워 두는 좌·우 분할형 캐릭터 & 스킨 선택 창을 자동 조립합니다.
    // 가독성 기준: 모든 텍스트는 Bold 해제(FontStyles.Normal), 밝은 버튼은 짙은 회색(#263244), 어두운 패널 위 밝은 텍스트는 진한 외곽선(Outline)을 적용합니다.
    private static LobbyCharacterSelectUI BuildLobbyCharacterSelectUI(
        Transform parent, TMP_FontAsset font, LobbyHeroShowcaseController showcaseCtrl, LobbyUIManager lobbyMgr)
    {
        GameObject root = CreateUIObject("LobbyCharacterSelectUI", parent);
        StretchFull(root.GetComponent<RectTransform>());
        LobbyCharacterSelectUI ctrl = root.AddComponent<LobbyCharacterSelectUI>();

        Sprite lockSprite = LoadSprite(SpriteIconLock);
        Color darkOutlineColor = new Color32(11, 18, 34, 245);
        Color deepCharcoal = new Color32(38, 50, 68, 255); // #263244 (밝은 배경/버튼 위 고대비 짙은 회색)

        // ===== 1) 좌측 캐릭터 로스터 패널 (6종 2x3 그리드, 중앙 3D 영역 침범 금지) =====
        GameObject leftPanel = CreateUIObject("LeftRosterPanel", root.transform);
        RectTransform lpRt = leftPanel.GetComponent<RectTransform>();
        lpRt.anchorMin = new Vector2(0f, 0.5f);
        lpRt.anchorMax = new Vector2(0f, 0.5f);
        lpRt.pivot = new Vector2(0f, 0.5f);
        lpRt.anchoredPosition = new Vector2(28f, -18f);
        lpRt.sizeDelta = new Vector2(456f, 754f);
        Image lpImg = leftPanel.AddComponent<Image>();
        lpImg.color = new Color(0.06f, 0.10f, 0.19f, 0.93f);

        TextMeshProUGUI rosterHeader = CreateReadableNormalTMP(
            "RosterHeader", leftPanel.transform, font, "캐릭터 선택", 30f,
            new Color(0.92f, 0.96f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform rhRt = rosterHeader.rectTransform;
        rhRt.anchorMin = new Vector2(0f, 1f);
        rhRt.anchorMax = new Vector2(1f, 1f);
        rhRt.pivot = new Vector2(0f, 1f);
        rhRt.offsetMin = new Vector2(26f, -66f);
        rhRt.offsetMax = new Vector2(-20f, -16f);

        TextMeshProUGUI rosterSub = CreateReadableNormalTMP(
            "RosterSub", leftPanel.transform, font, "영웅을 선택해 중앙 단상에서 360도 미리보기", 17f,
            new Color(0.68f, 0.84f, 0.96f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform rsRt = rosterSub.rectTransform;
        rsRt.anchorMin = new Vector2(0f, 1f);
        rsRt.anchorMax = new Vector2(1f, 1f);
        rsRt.pivot = new Vector2(0f, 1f);
        rsRt.offsetMin = new Vector2(26f, -94f);
        rsRt.offsetMax = new Vector2(-20f, -64f);

        // 캐릭터 6종 카드 (2열 × 3행)
        int charCount = HeroCustomizationCatalog.Characters.Length;
        SerializedObject so = new SerializedObject(ctrl);
        SerializedProperty cardsProp = so.FindProperty("characterCards");
        cardsProp.arraySize = charCount;

        const float cardW = 196f;
        const float cardH = 194f;
        const float gapX = 16f;
        const float gapY = 16f;
        const float gridStartX = 24f;
        const float gridStartY = -112f;

        for (int i = 0; i < charCount; i++)
        {
            int col = i % 2;
            int row = i / 2;
            HeroCustomizationCatalog.CharacterDef def = HeroCustomizationCatalog.Characters[i];

            GameObject cardObj = CreateUIObject("CharCard_" + i, leftPanel.transform);
            RectTransform cRt = cardObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 1f);
            cRt.anchoredPosition = new Vector2(gridStartX + col * (cardW + gapX), gridStartY - row * (cardH + gapY));
            cRt.sizeDelta = new Vector2(cardW, cardH);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.11f, 0.16f, 0.27f, 0.94f);
            Button cardBtn = cardObj.AddComponent<Button>();
            cardBtn.targetGraphic = cardBg;

            // 선택/장착 강조 외곽 테두리
            GameObject frameObj = CreateUIObject("SelectedFrame", cardObj.transform);
            StretchFull(frameObj.GetComponent<RectTransform>());
            Image frameImg = frameObj.AddComponent<Image>();
            frameImg.color = new Color(0.32f, 0.90f, 1f, 0.24f);
            frameImg.raycastTarget = false;
            Outline frameBorder = frameObj.AddComponent<Outline>();
            frameBorder.effectColor = new Color(0.32f, 0.90f, 1f, 1f);
            frameBorder.effectDistance = new Vector2(3f, -3f);
            frameObj.SetActive(false);

            // 상단 컬러 포인트 바
            GameObject accentObj = CreateUIObject("AccentBar", cardObj.transform);
            RectTransform accRt = accentObj.GetComponent<RectTransform>();
            accRt.anchorMin = new Vector2(0f, 1f);
            accRt.anchorMax = new Vector2(1f, 1f);
            accRt.pivot = new Vector2(0.5f, 1f);
            accRt.offsetMin = new Vector2(0f, -10f);
            accRt.offsetMax = Vector2.zero;
            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = def.AccentColor;
            accentImg.raycastTarget = false;

            // 중앙 우주인 아이콘
            GameObject iconObj = CreateUIObject("HeroIcon", cardObj.transform);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 0.5f);
            icRt.anchorMax = new Vector2(0.5f, 0.5f);
            icRt.pivot = new Vector2(0.5f, 0.5f);
            icRt.anchoredPosition = new Vector2(0f, 22f);
            icRt.sizeDelta = new Vector2(64f, 64f);
            Image icImg = iconObj.AddComponent<Image>();
            ApplySprite(icImg, LoadSprite(SpriteIconAstronaut), 1f, def.AccentColor);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // 우상단 잠금 자물쇠 배지
            GameObject lockObj = CreateUIObject("LockBadge", cardObj.transform);
            RectTransform lkRt = lockObj.GetComponent<RectTransform>();
            lkRt.anchorMin = new Vector2(1f, 1f);
            lkRt.anchorMax = new Vector2(1f, 1f);
            lkRt.pivot = new Vector2(1f, 1f);
            lkRt.anchoredPosition = new Vector2(-10f, -16f);
            lkRt.sizeDelta = new Vector2(28f, 28f);
            Image lkImg = lockObj.AddComponent<Image>();
            ApplySprite(lkImg, lockSprite, 1f, new Color(0.85f, 0.88f, 0.94f, 0.95f));
            lkImg.preserveAspect = true;
            lkImg.raycastTarget = false;

            // 캐릭터 이름 (Bold 해제 + 진한 외곽선)
            TextMeshProUGUI nameTmp = CreateReadableNormalTMP(
                "NameText", cardObj.transform, font, def.DisplayName, 21f,
                new Color(0.95f, 0.97f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            RectTransform nRt = nameTmp.rectTransform;
            nRt.anchorMin = new Vector2(0f, 0f);
            nRt.anchorMax = new Vector2(1f, 0f);
            nRt.pivot = new Vector2(0.5f, 0f);
            nRt.offsetMin = new Vector2(8f, 44f);
            nRt.offsetMax = new Vector2(-8f, 78f);

            // 보유/장착/잠금 상태 표시 (Bold 해제)
            TextMeshProUGUI stateTmp = CreateReadableNormalTMP(
                "StateText", cardObj.transform, font, "보유 중", 17f,
                new Color(0.56f, 0.92f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            RectTransform stRt = stateTmp.rectTransform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.offsetMin = new Vector2(8f, 14f);
            stRt.offsetMax = new Vector2(-8f, 42f);

            SerializedProperty elem = cardsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("button").objectReferenceValue = cardBtn;
            elem.FindPropertyRelative("cardBg").objectReferenceValue = cardBg;
            elem.FindPropertyRelative("accentBar").objectReferenceValue = accentImg;
            elem.FindPropertyRelative("selectedFrame").objectReferenceValue = frameImg;
            elem.FindPropertyRelative("nameText").objectReferenceValue = nameTmp;
            elem.FindPropertyRelative("stateText").objectReferenceValue = stateTmp;
            elem.FindPropertyRelative("lockBadge").objectReferenceValue = lockObj;
        }

        // ===== 2) 우측 상세 스탯 · 스킨 5종 · 장착 패널 =====
        GameObject rightPanel = CreateUIObject("RightDetailPanel", root.transform);
        RectTransform rpRt = rightPanel.GetComponent<RectTransform>();
        rpRt.anchorMin = new Vector2(1f, 0.5f);
        rpRt.anchorMax = new Vector2(1f, 0.5f);
        rpRt.pivot = new Vector2(1f, 0.5f);
        rpRt.anchoredPosition = new Vector2(-28f, -18f);
        rpRt.sizeDelta = new Vector2(476f, 754f);
        Image rpImg = rightPanel.AddComponent<Image>();
        rpImg.color = new Color(0.06f, 0.10f, 0.19f, 0.93f);

        // 우상단 [X] 닫기 버튼
        Button closeBtn = CreateIconSquareButton("CloseButton", rightPanel.transform, "pink", LoadSprite(SpriteIconClose), new Vector2(58f, 58f));
        RectTransform clsRt = closeBtn.GetComponent<RectTransform>();
        clsRt.anchorMin = new Vector2(1f, 1f);
        clsRt.anchorMax = new Vector2(1f, 1f);
        clsRt.pivot = new Vector2(1f, 1f);
        clsRt.anchoredPosition = new Vector2(-18f, -16f);

        // 선택 캐릭터 이름 & 역할/스킨 부제 (Bold 해제 + 진한 외곽선)
        TextMeshProUGUI detailName = CreateReadableNormalTMP(
            "DetailNameText", rightPanel.transform, font, "스타 바바리안", 31f,
            new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform dnRt = detailName.rectTransform;
        dnRt.anchorMin = new Vector2(0f, 1f);
        dnRt.anchorMax = new Vector2(1f, 1f);
        dnRt.pivot = new Vector2(0f, 1f);
        dnRt.offsetMin = new Vector2(26f, -64f);
        dnRt.offsetMax = new Vector2(-88f, -16f);

        TextMeshProUGUI detailRole = CreateReadableNormalTMP(
            "DetailRoleText", rightPanel.transform, font, "밸런스 돌격형  |  스킨: 오리지널", 18f,
            new Color(0.62f, 0.90f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform drRt = detailRole.rectTransform;
        drRt.anchorMin = new Vector2(0f, 1f);
        drRt.anchorMax = new Vector2(1f, 1f);
        drRt.pivot = new Vector2(0f, 1f);
        drRt.offsetMin = new Vector2(26f, -94f);
        drRt.offsetMax = new Vector2(-24f, -64f);

        // 특징 설명 & 스탯 요약 카드
        GameObject infoBox = CreateUIObject("DetailInfoBox", rightPanel.transform);
        RectTransform ibRt = infoBox.GetComponent<RectTransform>();
        ibRt.anchorMin = new Vector2(0f, 1f);
        ibRt.anchorMax = new Vector2(1f, 1f);
        ibRt.pivot = new Vector2(0.5f, 1f);
        ibRt.offsetMin = new Vector2(24f, -246f);
        ibRt.offsetMax = new Vector2(-24f, -104f);
        Image ibImg = infoBox.AddComponent<Image>();
        ibImg.color = new Color(0.10f, 0.15f, 0.26f, 0.92f);
        ibImg.raycastTarget = false;

        TextMeshProUGUI detailDesc = CreateReadableNormalTMP(
            "DetailDescText", infoBox.transform, font, "", 18f,
            new Color(0.90f, 0.94f, 0.98f, 1f), TextAlignmentOptions.TopLeft, darkOutlineColor);
        detailDesc.textWrappingMode = TextWrappingModes.Normal;
        RectTransform ddRt = detailDesc.rectTransform;
        ddRt.anchorMin = new Vector2(0f, 1f);
        ddRt.anchorMax = new Vector2(1f, 1f);
        ddRt.pivot = new Vector2(0f, 1f);
        ddRt.offsetMin = new Vector2(16f, -74f);
        ddRt.offsetMax = new Vector2(-16f, -12f);

        TextMeshProUGUI detailStats = CreateReadableNormalTMP(
            "DetailStatsText", infoBox.transform, font, "", 18f,
            new Color(0.98f, 0.88f, 0.56f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform dstRt = detailStats.rectTransform;
        dstRt.anchorMin = new Vector2(0f, 0f);
        dstRt.anchorMax = new Vector2(1f, 0f);
        dstRt.pivot = new Vector2(0f, 0f);
        dstRt.offsetMin = new Vector2(16f, 10f);
        dstRt.offsetMax = new Vector2(-16f, 64f);

        // 스킨 섹션 헤더
        TextMeshProUGUI skinHeader = CreateReadableNormalTMP(
            "SkinSectionHeader", rightPanel.transform, font, "스킨 선택 (실시간 외형 미리보기)", 19f,
            new Color(0.76f, 0.88f, 0.98f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform shRt = skinHeader.rectTransform;
        shRt.anchorMin = new Vector2(0f, 1f);
        shRt.anchorMax = new Vector2(1f, 1f);
        shRt.pivot = new Vector2(0f, 1f);
        shRt.offsetMin = new Vector2(26f, -286f);
        shRt.offsetMax = new Vector2(-24f, -256f);

        // 스킨 5종 슬롯 (세로 5행)
        int skinCount = HeroCustomizationCatalog.Skins.Length;
        SerializedProperty skinsProp = so.FindProperty("skinSlots");
        skinsProp.arraySize = skinCount;

        const float slotH = 54f;
        const float slotGap = 8f;
        const float skinStartY = -296f;

        for (int i = 0; i < skinCount; i++)
        {
            HeroCustomizationCatalog.SkinDef sDef = HeroCustomizationCatalog.Skins[i];
            GameObject slotObj = CreateUIObject("SkinSlot_" + i, rightPanel.transform);
            RectTransform slRt = slotObj.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(0f, 1f);
            slRt.anchorMax = new Vector2(1f, 1f);
            slRt.pivot = new Vector2(0.5f, 1f);
            slRt.offsetMin = new Vector2(24f, skinStartY - i * (slotH + slotGap) - slotH);
            slRt.offsetMax = new Vector2(-24f, skinStartY - i * (slotH + slotGap));

            Image slotBg = slotObj.AddComponent<Image>();
            slotBg.color = new Color(0.11f, 0.16f, 0.27f, 0.94f);
            Button slotBtn = slotObj.AddComponent<Button>();
            slotBtn.targetGraphic = slotBg;

            GameObject sFrameObj = CreateUIObject("SelectedFrame", slotObj.transform);
            StretchFull(sFrameObj.GetComponent<RectTransform>());
            Image sFrameImg = sFrameObj.AddComponent<Image>();
            sFrameImg.color = new Color(0.32f, 0.90f, 1f, 0.20f);
            sFrameImg.raycastTarget = false;
            Outline sBorder = sFrameObj.AddComponent<Outline>();
            sBorder.effectColor = new Color(0.32f, 0.90f, 1f, 1f);
            sBorder.effectDistance = new Vector2(2.5f, -2.5f);
            sFrameObj.SetActive(false);

            // 좌측 컬러 스와치
            GameObject swatchObj = CreateUIObject("Swatch", slotObj.transform);
            RectTransform swRt = swatchObj.GetComponent<RectTransform>();
            swRt.anchorMin = new Vector2(0f, 0.5f);
            swRt.anchorMax = new Vector2(0f, 0.5f);
            swRt.pivot = new Vector2(0f, 0.5f);
            swRt.anchoredPosition = new Vector2(16f, 0f);
            swRt.sizeDelta = new Vector2(30f, 30f);
            Image swImg = swatchObj.AddComponent<Image>();
            swImg.color = sDef.SwatchColor;
            swImg.raycastTarget = false;

            TextMeshProUGUI sNameTmp = CreateReadableNormalTMP(
                "NameText", slotObj.transform, font, sDef.DisplayName, 20f,
                new Color(0.95f, 0.97f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
            RectTransform snRt = sNameTmp.rectTransform;
            snRt.anchorMin = new Vector2(0f, 0f);
            snRt.anchorMax = new Vector2(1f, 1f);
            snRt.offsetMin = new Vector2(60f, 0f);
            snRt.offsetMax = new Vector2(-120f, 0f);

            TextMeshProUGUI sStateTmp = CreateReadableNormalTMP(
                "StateText", slotObj.transform, font, "보유", 17f,
                new Color(0.56f, 0.92f, 1f, 1f), TextAlignmentOptions.MidlineRight, darkOutlineColor);
            RectTransform ssRt = sStateTmp.rectTransform;
            ssRt.anchorMin = new Vector2(1f, 0f);
            ssRt.anchorMax = new Vector2(1f, 1f);
            ssRt.offsetMin = new Vector2(-126f, 0f);
            ssRt.offsetMax = new Vector2(-46f, 0f);

            GameObject sLockObj = CreateUIObject("LockBadge", slotObj.transform);
            RectTransform slkRt = sLockObj.GetComponent<RectTransform>();
            slkRt.anchorMin = new Vector2(1f, 0.5f);
            slkRt.anchorMax = new Vector2(1f, 0.5f);
            slkRt.pivot = new Vector2(1f, 0.5f);
            slkRt.anchoredPosition = new Vector2(-14f, 0f);
            slkRt.sizeDelta = new Vector2(22f, 22f);
            Image slkImg = sLockObj.AddComponent<Image>();
            ApplySprite(slkImg, lockSprite, 1f, new Color(0.84f, 0.88f, 0.94f, 0.95f));
            slkImg.preserveAspect = true;
            slkImg.raycastTarget = false;

            SerializedProperty elem = skinsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("button").objectReferenceValue = slotBtn;
            elem.FindPropertyRelative("slotBg").objectReferenceValue = slotBg;
            elem.FindPropertyRelative("swatchColor").objectReferenceValue = swImg;
            elem.FindPropertyRelative("selectedFrame").objectReferenceValue = sFrameImg;
            elem.FindPropertyRelative("nameText").objectReferenceValue = sNameTmp;
            elem.FindPropertyRelative("stateText").objectReferenceValue = sStateTmp;
            elem.FindPropertyRelative("lockBadge").objectReferenceValue = sLockObj;
        }

        // 하단 안내 문구 + [장착하기] 대형 버튼 (밝은 골드 버튼 위 짙은 회색 #263244 Non-Bold 텍스트로 선명한 가독성 확보)
        TextMeshProUGUI actionStatus = CreateReadableNormalTMP(
            "ActionStatusText", rightPanel.transform, font, "", 17f,
            new Color(0.84f, 0.92f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
        RectTransform asRt = actionStatus.rectTransform;
        asRt.anchorMin = new Vector2(0f, 0f);
        asRt.anchorMax = new Vector2(1f, 0f);
        asRt.pivot = new Vector2(0.5f, 0f);
        asRt.offsetMin = new Vector2(20f, 108f);
        asRt.offsetMax = new Vector2(-20f, 140f);

        GameObject equipObj = CreateUIObject("EquipButton", rightPanel.transform);
        RectTransform eqRt = equipObj.GetComponent<RectTransform>();
        eqRt.anchorMin = new Vector2(0.5f, 0f);
        eqRt.anchorMax = new Vector2(0.5f, 0f);
        eqRt.pivot = new Vector2(0.5f, 0f);
        eqRt.anchoredPosition = new Vector2(0f, 22f);
        eqRt.sizeDelta = new Vector2(424f, 78f);
        Image eqBg = equipObj.AddComponent<Image>();
        eqBg.color = Color.white;
        Button equipBtn = equipObj.AddComponent<Button>();
        equipBtn.targetGraphic = eqBg;
        ApplyButtonSprites(equipBtn, "large", "yellow-sparkle");

        // 밝은 골드 버튼 위이므로 Bold 없이 짙은 회색(#263244)으로 또렷하게 표시합니다.
        TextMeshProUGUI equipLbl = CreateTMP("Label", equipObj.transform, font, "장착하기", 28f, FontStyles.Normal, deepCharcoal, TextAlignmentOptions.Center);
        StretchFull(equipLbl.rectTransform);

        SetObjRef(so, "showcaseController", showcaseCtrl);
        SetObjRef(so, "lobbyUIManager", lobbyMgr);
        SetObjRef(so, "detailNameText", detailName);
        SetObjRef(so, "detailRoleText", detailRole);
        SetObjRef(so, "detailDescText", detailDesc);
        SetObjRef(so, "detailStatsText", detailStats);
        SetObjRef(so, "actionStatusText", actionStatus);
        SetObjRef(so, "equipButton", equipBtn);
        SetObjRef(so, "equipButtonLabel", equipLbl);
        SetObjRef(so, "closeButton", closeBtn);
        so.ApplyModifiedPropertiesWithoutUndo();

        root.SetActive(false);
        return ctrl;
    }

    // [28단계] Bold 를 해제(FontStyles.Normal)하고 진한 어두운 외곽선(Outline)을 붙여 가독성을 극대화한 TMP 생성 도우미입니다.
    private static TextMeshProUGUI CreateReadableNormalTMP(
        string name, Transform parent, TMP_FontAsset font, string text, float fontSize,
        Color textColor, TextAlignmentOptions alignment, Color outlineColor)
    {
        TextMeshProUGUI tmp = CreateTMP(name, parent, font, text, fontSize, FontStyles.Normal, textColor, alignment);
        Outline outline = tmp.gameObject.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = new Vector2(1.5f, -1.5f);
        return tmp;
    }

    // [29단계] 중앙 3D 단상을 비워 두는 좌·우 분할형 상점 UI(LobbyShopUI)를 자동 조립합니다.
    // 가독성 기준: 모든 텍스트는 Bold 해제(FontStyles.Normal), 밝은 슬롯/골드 버튼은 짙은 회색(#1E293B), 어두운 패널 위 밝은 텍스트는 진한 외곽선(#0B1222)을 적용합니다.
    private static LobbyShopUI BuildLobbyShopUI(
        Transform parent, TMP_FontAsset font, LobbyHeroShowcaseController showcaseCtrl, LobbyUIManager lobbyMgr)
    {
        GameObject root = CreateUIObject("LobbyShopUI", parent);
        StretchFull(root.GetComponent<RectTransform>());
        LobbyShopUI ctrl = root.AddComponent<LobbyShopUI>();

        Color darkOutlineColor = new Color32(11, 18, 34, 245); // #0B1222
        Color deepSlateText = new Color32(30, 41, 59, 255);    // #1E293B (밝은 슬롯·골드 버튼 위 고대비 짙은 회색)
        Sprite checkSprite = LoadSprite(SpriteIconAstronaut);

        // ===== 1) 좌측 상점 진열장 패널 (상단 2탭 + 보유 재화 + 6칸 그리드) =====
        GameObject leftPanel = CreateUIObject("LeftShopPanel", root.transform);
        RectTransform lpRt = leftPanel.GetComponent<RectTransform>();
        lpRt.anchorMin = new Vector2(0f, 0.5f);
        lpRt.anchorMax = new Vector2(0f, 0.5f);
        lpRt.pivot = new Vector2(0f, 0.5f);
        lpRt.anchoredPosition = new Vector2(28f, -18f);
        lpRt.sizeDelta = new Vector2(460f, 754f);
        Image lpImg = leftPanel.AddComponent<Image>();
        lpImg.color = new Color(0.06f, 0.10f, 0.19f, 0.93f);

        TextMeshProUGUI shopHeader = CreateReadableNormalTMP(
            "ShopHeader", leftPanel.transform, font, "아레나 상점", 30f,
            new Color(0.95f, 0.97f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform shRt = shopHeader.rectTransform;
        shRt.anchorMin = new Vector2(0f, 1f);
        shRt.anchorMax = new Vector2(1f, 1f);
        shRt.pivot = new Vector2(0f, 1f);
        shRt.offsetMin = new Vector2(24f, -62f);
        shRt.offsetMax = new Vector2(-20f, -14f);

        TextMeshProUGUI balanceTmp = CreateReadableNormalTMP(
            "BalanceSummaryText", leftPanel.transform, font, "보유 코인: 0   ·   보유 보석: 0", 17f,
            new Color(1.00f, 0.88f, 0.46f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform bsRt = balanceTmp.rectTransform;
        bsRt.anchorMin = new Vector2(0f, 1f);
        bsRt.anchorMax = new Vector2(1f, 1f);
        bsRt.pivot = new Vector2(0f, 1f);
        bsRt.offsetMin = new Vector2(24f, -90f);
        bsRt.offsetMax = new Vector2(-20f, -62f);

        // 상단 2탭 버튼 ([캐릭터] / [스킨], Non-Bold)
        Image charTabBg;
        TextMeshProUGUI charTabLbl;
        Button charTabBtn = CreateShopTabButton("CharacterTabButton", leftPanel.transform, font, new Vector2(-104f, -124f), new Vector2(200f, 46f), "캐릭터", darkOutlineColor, out charTabBg, out charTabLbl);

        Image skinTabBg;
        TextMeshProUGUI skinTabLbl;
        Button skinTabBtn = CreateShopTabButton("SkinTabButton", leftPanel.transform, font, new Vector2(104f, -124f), new Vector2(200f, 46f), "스킨", darkOutlineColor, out skinTabBg, out skinTabLbl);

        // 2×3 상품 카드 그리드 (고정 6칸 재사용)
        SerializedObject so = new SerializedObject(ctrl);
        SerializedProperty cardsProp = so.FindProperty("productCards");
        const int cardSlotsCount = 6;
        cardsProp.arraySize = cardSlotsCount;

        const float cardW = 198f;
        const float cardH = 182f;
        const float gapX = 16f;
        const float gapY = 14f;
        const float gridStartX = 24f;
        const float gridStartY = -160f;

        for (int i = 0; i < cardSlotsCount; i++)
        {
            int col = i % 2;
            int row = i / 2;

            GameObject cardObj = CreateUIObject("ShopCard_" + i, leftPanel.transform);
            RectTransform cRt = cardObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 1f);
            cRt.anchoredPosition = new Vector2(gridStartX + col * (cardW + gapX), gridStartY - row * (cardH + gapY));
            cRt.sizeDelta = new Vector2(cardW, cardH);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.11f, 0.16f, 0.27f, 0.94f);
            Button cardBtn = cardObj.AddComponent<Button>();
            cardBtn.targetGraphic = cardBg;

            // 선택 강조 배경 프레임 (활성 시 #1E293B 텍스트로 전환됨)
            GameObject frameObj = CreateUIObject("SelectedFrame", cardObj.transform);
            StretchFull(frameObj.GetComponent<RectTransform>());
            Image frameImg = frameObj.AddComponent<Image>();
            frameImg.color = new Color(0.38f, 0.88f, 1.00f, 1f);
            frameImg.raycastTarget = false;
            frameObj.SetActive(false);

            // 상단 컬러 포인트 바
            GameObject accentObj = CreateUIObject("AccentBar", cardObj.transform);
            RectTransform accRt = accentObj.GetComponent<RectTransform>();
            accRt.anchorMin = new Vector2(0f, 1f);
            accRt.anchorMax = new Vector2(1f, 1f);
            accRt.pivot = new Vector2(0.5f, 1f);
            accRt.offsetMin = new Vector2(0f, -9f);
            accRt.offsetMax = Vector2.zero;
            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = Color.white;
            accentImg.raycastTarget = false;

            // 중앙 아이콘 / 스킨 컬러 스와치
            GameObject iconObj = CreateUIObject("IconOrSwatch", cardObj.transform);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 0.5f);
            icRt.anchorMax = new Vector2(0.5f, 0.5f);
            icRt.pivot = new Vector2(0.5f, 0.5f);
            icRt.anchoredPosition = new Vector2(0f, 22f);
            icRt.sizeDelta = new Vector2(58f, 58f);
            Image icImg = iconObj.AddComponent<Image>();
            ApplySprite(icImg, checkSprite, 1f, Color.white);
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // 우상단 보유 완료 배지 (밝은 민트 배경 + #1E293B Non-Bold 글자)
            GameObject ownedObj = CreateUIObject("OwnedBadge", cardObj.transform);
            RectTransform owRt = ownedObj.GetComponent<RectTransform>();
            owRt.anchorMin = new Vector2(1f, 1f);
            owRt.anchorMax = new Vector2(1f, 1f);
            owRt.pivot = new Vector2(1f, 1f);
            owRt.anchoredPosition = new Vector2(-8f, -14f);
            owRt.sizeDelta = new Vector2(56f, 24f);
            Image owBg = ownedObj.AddComponent<Image>();
            owBg.color = new Color(0.46f, 0.94f, 0.78f, 0.96f);
            owBg.raycastTarget = false;
            TextMeshProUGUI owTxt = CreateTMP("OwnedLabel", ownedObj.transform, font, "보유", 14f, FontStyles.Normal, deepSlateText, TextAlignmentOptions.Center);
            StretchFull(owTxt.rectTransform);
            ownedObj.SetActive(false);

            // 상품명 (Non-Bold + 진한 외곽선)
            TextMeshProUGUI nameTmp = CreateReadableNormalTMP(
                "NameText", cardObj.transform, font, "", 20f,
                new Color(0.95f, 0.97f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            RectTransform nRt = nameTmp.rectTransform;
            nRt.anchorMin = new Vector2(0f, 0f);
            nRt.anchorMax = new Vector2(1f, 0f);
            nRt.pivot = new Vector2(0.5f, 0f);
            nRt.offsetMin = new Vector2(8f, 42f);
            nRt.offsetMax = new Vector2(-8f, 74f);

            // 가격 배지 텍스트 (Non-Bold + 진한 외곽선)
            TextMeshProUGUI priceTmp = CreateReadableNormalTMP(
                "PriceText", cardObj.transform, font, "", 17f,
                new Color(1.00f, 0.88f, 0.44f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            RectTransform pRt = priceTmp.rectTransform;
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(1f, 0f);
            pRt.pivot = new Vector2(0.5f, 0f);
            pRt.offsetMin = new Vector2(8f, 12f);
            pRt.offsetMax = new Vector2(-8f, 40f);

            SerializedProperty elem = cardsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("root").objectReferenceValue = cardObj;
            elem.FindPropertyRelative("button").objectReferenceValue = cardBtn;
            elem.FindPropertyRelative("cardBg").objectReferenceValue = cardBg;
            elem.FindPropertyRelative("accentBar").objectReferenceValue = accentImg;
            elem.FindPropertyRelative("iconOrSwatch").objectReferenceValue = icImg;
            elem.FindPropertyRelative("selectedFrame").objectReferenceValue = frameImg;
            elem.FindPropertyRelative("nameText").objectReferenceValue = nameTmp;
            elem.FindPropertyRelative("priceText").objectReferenceValue = priceTmp;
            elem.FindPropertyRelative("ownedBadge").objectReferenceValue = ownedObj;
        }

        // ===== 2) 우측 상품 상세 · 2단계 구매 확인 · 바로 장착 패널 =====
        GameObject rightPanel = CreateUIObject("RightShopDetailPanel", root.transform);
        RectTransform rpRt = rightPanel.GetComponent<RectTransform>();
        rpRt.anchorMin = new Vector2(1f, 0.5f);
        rpRt.anchorMax = new Vector2(1f, 0.5f);
        rpRt.pivot = new Vector2(1f, 0.5f);
        rpRt.anchoredPosition = new Vector2(-28f, -18f);
        rpRt.sizeDelta = new Vector2(476f, 754f);
        Image rpImg = rightPanel.AddComponent<Image>();
        rpImg.color = new Color(0.06f, 0.10f, 0.19f, 0.93f);

        // 우상단 [X] 닫기 버튼
        Button closeBtn = CreateIconSquareButton("CloseButton", rightPanel.transform, "pink", LoadSprite(SpriteIconClose), new Vector2(58f, 58f));
        RectTransform clsRt = closeBtn.GetComponent<RectTransform>();
        clsRt.anchorMin = new Vector2(1f, 1f);
        clsRt.anchorMax = new Vector2(1f, 1f);
        clsRt.pivot = new Vector2(1f, 1f);
        clsRt.anchoredPosition = new Vector2(-18f, -16f);

        TextMeshProUGUI detailName = CreateReadableNormalTMP(
            "DetailNameText", rightPanel.transform, font, "아스트랄 메이지", 31f,
            new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform dnRt = detailName.rectTransform;
        dnRt.anchorMin = new Vector2(0f, 1f);
        dnRt.anchorMax = new Vector2(1f, 1f);
        dnRt.pivot = new Vector2(0f, 1f);
        dnRt.offsetMin = new Vector2(26f, -66f);
        dnRt.offsetMax = new Vector2(-88f, -16f);

        TextMeshProUGUI detailCategory = CreateReadableNormalTMP(
            "DetailCategoryText", rightPanel.transform, font, "영웅 캐릭터  |  에너지 화력형", 18f,
            new Color(0.62f, 0.90f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform dcRt = detailCategory.rectTransform;
        dcRt.anchorMin = new Vector2(0f, 1f);
        dcRt.anchorMax = new Vector2(1f, 1f);
        dcRt.pivot = new Vector2(0f, 1f);
        dcRt.offsetMin = new Vector2(26f, -96f);
        dcRt.offsetMax = new Vector2(-24f, -66f);

        // 상품 설명 및 가격 정보 박스
        GameObject infoBox = CreateUIObject("ShopDetailInfoBox", rightPanel.transform);
        RectTransform ibRt = infoBox.GetComponent<RectTransform>();
        ibRt.anchorMin = new Vector2(0f, 1f);
        ibRt.anchorMax = new Vector2(1f, 1f);
        ibRt.pivot = new Vector2(0.5f, 1f);
        ibRt.offsetMin = new Vector2(24f, -330f);
        ibRt.offsetMax = new Vector2(-24f, -112f);
        Image ibImg = infoBox.AddComponent<Image>();
        ibImg.color = new Color(0.10f, 0.15f, 0.26f, 0.92f);
        ibImg.raycastTarget = false;

        TextMeshProUGUI detailDesc = CreateReadableNormalTMP(
            "DetailDescText", infoBox.transform, font, "", 19f,
            new Color(0.92f, 0.95f, 0.99f, 1f), TextAlignmentOptions.TopLeft, darkOutlineColor);
        detailDesc.textWrappingMode = TextWrappingModes.Normal;
        RectTransform ddRt = detailDesc.rectTransform;
        ddRt.anchorMin = new Vector2(0f, 1f);
        ddRt.anchorMax = new Vector2(1f, 1f);
        ddRt.pivot = new Vector2(0f, 1f);
        ddRt.offsetMin = new Vector2(18f, -142f);
        ddRt.offsetMax = new Vector2(-18f, -18f);

        TextMeshProUGUI detailPrice = CreateReadableNormalTMP(
            "DetailPriceText", infoBox.transform, font, "가격: 300 코인", 21f,
            new Color(1.00f, 0.88f, 0.44f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform dpRt = detailPrice.rectTransform;
        dpRt.anchorMin = new Vector2(0f, 0f);
        dpRt.anchorMax = new Vector2(1f, 0f);
        dpRt.pivot = new Vector2(0f, 0f);
        dpRt.offsetMin = new Vector2(18f, 16f);
        dpRt.offsetMax = new Vector2(-18f, 62f);

        // 인라인 2단계 구매 확인 바 (기본 비활성)
        GameObject confirmBar = CreateUIObject("ConfirmBarRoot", rightPanel.transform);
        RectTransform cfRt = confirmBar.GetComponent<RectTransform>();
        cfRt.anchorMin = new Vector2(0f, 0f);
        cfRt.anchorMax = new Vector2(1f, 0f);
        cfRt.pivot = new Vector2(0.5f, 0f);
        cfRt.offsetMin = new Vector2(24f, 174f);
        cfRt.offsetMax = new Vector2(-24f, 336f);
        Image cfBg = confirmBar.AddComponent<Image>();
        cfBg.color = new Color(0.11f, 0.19f, 0.34f, 0.96f);

        TextMeshProUGUI confirmPrompt = CreateReadableNormalTMP(
            "ConfirmPromptText", confirmBar.transform, font, "정말 구매하시겠습니까?", 19f,
            new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
        confirmPrompt.textWrappingMode = TextWrappingModes.Normal;
        RectTransform cpRt = confirmPrompt.rectTransform;
        cpRt.anchorMin = new Vector2(0f, 1f);
        cpRt.anchorMax = new Vector2(1f, 1f);
        cpRt.pivot = new Vector2(0.5f, 1f);
        cpRt.offsetMin = new Vector2(16f, -66f);
        cpRt.offsetMax = new Vector2(-16f, -14f);

        // [구매 확정] 밝은 골드 버튼 + #1E293B Non-Bold 텍스트
        GameObject confirmBuyObj = CreateUIObject("ConfirmBuyButton", confirmBar.transform);
        RectTransform cbBtnRt = confirmBuyObj.GetComponent<RectTransform>();
        cbBtnRt.anchorMin = new Vector2(0f, 0f);
        cbBtnRt.anchorMax = new Vector2(0f, 0f);
        cbBtnRt.pivot = new Vector2(0f, 0f);
        cbBtnRt.anchoredPosition = new Vector2(18f, 18f);
        cbBtnRt.sizeDelta = new Vector2(192f, 64f);
        Image cbBtnImg = confirmBuyObj.AddComponent<Image>();
        cbBtnImg.color = Color.white;
        Button confirmBuyBtn = confirmBuyObj.AddComponent<Button>();
        confirmBuyBtn.targetGraphic = cbBtnImg;
        ApplyButtonSprites(confirmBuyBtn, "medium", "yellow");
        TextMeshProUGUI confirmBuyLbl = CreateTMP("Label", confirmBuyObj.transform, font, "구매 확정", 22f, FontStyles.Normal, deepSlateText, TextAlignmentOptions.Center);
        StretchFull(confirmBuyLbl.rectTransform);

        // [취소] 핑크 버튼 + 진한 외곽선 Non-Bold 텍스트
        GameObject cancelBuyObj = CreateUIObject("CancelBuyButton", confirmBar.transform);
        RectTransform clBtnRt = cancelBuyObj.GetComponent<RectTransform>();
        clBtnRt.anchorMin = new Vector2(1f, 0f);
        clBtnRt.anchorMax = new Vector2(1f, 0f);
        clBtnRt.pivot = new Vector2(1f, 0f);
        clBtnRt.anchoredPosition = new Vector2(-18f, 18f);
        clBtnRt.sizeDelta = new Vector2(192f, 64f);
        Image clBtnImg = cancelBuyObj.AddComponent<Image>();
        clBtnImg.color = Color.white;
        Button cancelBuyBtn = cancelBuyObj.AddComponent<Button>();
        cancelBuyBtn.targetGraphic = clBtnImg;
        ApplyButtonSprites(cancelBuyBtn, "medium", "pink");
        TextMeshProUGUI cancelBuyLbl = CreateReadableNormalTMP("Label", cancelBuyObj.transform, font, "취소", 22f, Color.white, TextAlignmentOptions.Center, darkOutlineColor);
        StretchFull(cancelBuyLbl.rectTransform);
        confirmBar.SetActive(false);

        // 하단 피드백 안내 문구
        TextMeshProUGUI actionStatus = CreateReadableNormalTMP(
            "ActionStatusText", rightPanel.transform, font, "", 17f,
            new Color(0.84f, 0.92f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
        actionStatus.textWrappingMode = TextWrappingModes.Normal;
        RectTransform asRt = actionStatus.rectTransform;
        asRt.anchorMin = new Vector2(0f, 0f);
        asRt.anchorMax = new Vector2(1f, 0f);
        asRt.pivot = new Vector2(0.5f, 0f);
        asRt.offsetMin = new Vector2(20f, 110f);
        asRt.offsetMax = new Vector2(-20f, 162f);

        // 하단 대형 골드 주 액션 버튼 ([300 코인 구매] / [바로 장착하기], #1E293B Non-Bold 텍스트)
        GameObject primaryObj = CreateUIObject("PrimaryActionButton", rightPanel.transform);
        RectTransform prRt = primaryObj.GetComponent<RectTransform>();
        prRt.anchorMin = new Vector2(0.5f, 0f);
        prRt.anchorMax = new Vector2(0.5f, 0f);
        prRt.pivot = new Vector2(0.5f, 0f);
        prRt.anchoredPosition = new Vector2(0f, 22f);
        prRt.sizeDelta = new Vector2(424f, 78f);
        Image prBg = primaryObj.AddComponent<Image>();
        prBg.color = Color.white;
        Button primaryBtn = primaryObj.AddComponent<Button>();
        primaryBtn.targetGraphic = prBg;
        ApplyButtonSprites(primaryBtn, "large", "yellow-sparkle");

        TextMeshProUGUI primaryLbl = CreateTMP("Label", primaryObj.transform, font, "구매하기", 26f, FontStyles.Normal, deepSlateText, TextAlignmentOptions.Center);
        StretchFull(primaryLbl.rectTransform);

        SetObjRef(so, "showcaseController", showcaseCtrl);
        SetObjRef(so, "lobbyUIManager", lobbyMgr);
        SetObjRef(so, "characterTabButton", charTabBtn);
        SetObjRef(so, "characterTabBg", charTabBg);
        SetObjRef(so, "characterTabLabel", charTabLbl);
        SetObjRef(so, "skinTabButton", skinTabBtn);
        SetObjRef(so, "skinTabBg", skinTabBg);
        SetObjRef(so, "skinTabLabel", skinTabLbl);
        SetObjRef(so, "balanceSummaryText", balanceTmp);
        SetObjRef(so, "detailNameText", detailName);
        SetObjRef(so, "detailCategoryText", detailCategory);
        SetObjRef(so, "detailDescText", detailDesc);
        SetObjRef(so, "detailPriceText", detailPrice);
        SetObjRef(so, "actionStatusText", actionStatus);
        SetObjRef(so, "primaryActionButton", primaryBtn);
        SetObjRef(so, "primaryActionLabel", primaryLbl);
        SetObjRef(so, "confirmBarRoot", confirmBar);
        SetObjRef(so, "confirmPromptText", confirmPrompt);
        SetObjRef(so, "confirmBuyButton", confirmBuyBtn);
        SetObjRef(so, "cancelBuyButton", cancelBuyBtn);
        SetObjRef(so, "closeButton", closeBtn);
        so.ApplyModifiedPropertiesWithoutUndo();

        root.SetActive(false);
        return ctrl;
    }

    private static Button CreateShopTabButton(
        string name, Transform parent, TMP_FontAsset font, Vector2 anchoredPos, Vector2 size,
        string label, Color darkOutlineColor, out Image bgImg, out TextMeshProUGUI labelTmp)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        bgImg = obj.AddComponent<Image>();
        bgImg.color = new Color(0.13f, 0.19f, 0.32f, 0.94f);
        Button btn = obj.AddComponent<Button>();
        btn.targetGraphic = bgImg;

        labelTmp = CreateReadableNormalTMP("Label", obj.transform, font, label, 21f, Color.white, TextAlignmentOptions.Center, darkOutlineColor);
        StretchFull(labelTmp.rectTransform);
        return btn;
    }

    // =========================================================================
    // [30단계] 게임 모드 3종 선택 팝업 (LobbyModeSelectUI) 자동 구축
    // 가독성 기준: 모든 텍스트 Bold 해제(Normal), 밝은 선택 카드·버튼은 #1E293B, 어두운 패널 위 밝은 글자는 #0B1222 외곽선
    // =========================================================================
    private static LobbyModeSelectUI BuildLobbyModeSelectUI(Transform parent, TMP_FontAsset font, LobbyUIManager lobbyMgr)
    {
        Color darkOutlineColor = new Color(0.043f, 0.071f, 0.133f, 0.96f); // #0B1222
        Color deepSlateText = new Color(0.118f, 0.161f, 0.231f, 1f);       // #1E293B

        GameObject root = CreateUIObject("LobbyModeSelectUI", parent);
        StretchFull(root.GetComponent<RectTransform>());
        LobbyModeSelectUI ctrl = root.AddComponent<LobbyModeSelectUI>();

        // 1. 반투명 어두운 배경 (바깥 탭 시 닫기)
        GameObject backdrop = CreateUIObject("Backdrop", root.transform);
        StretchFull(backdrop.GetComponent<RectTransform>());
        Image backdropImg = backdrop.AddComponent<Image>();
        backdropImg.color = new Color(0.02f, 0.04f, 0.10f, 0.76f);
        Button backdropBtn = backdrop.AddComponent<Button>();
        backdropBtn.targetGraphic = backdropImg;
        backdropBtn.transition = Selectable.Transition.None;

        // 2. 중앙 모달 프레임 (1260 x 690)
        GameObject modal = CreateUIObject("ModeSelectModal", root.transform);
        SetCenterRect(modal.GetComponent<RectTransform>(), new Vector2(0f, 6f), new Vector2(1260f, 690f));
        Image modalImg = modal.AddComponent<Image>();
        modalImg.color = new Color(0.055f, 0.090f, 0.176f, 0.97f);

        // 상단 헤더 타이틀 + 부제목 + 닫기 [X] 버튼
        TextMeshProUGUI headerTitle = CreateReadableNormalTMP(
            "HeaderTitle", modal.transform, font, "게임 모드 선택", 34f,
            new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        SetTopStretchRect(headerTitle.rectTransform, 36f, 120f, -22f, 48f);

        TextMeshProUGUI headerSub = CreateReadableNormalTMP(
            "HeaderSubtitle", modal.transform, font, "원하는 모드를 선택하세요. 배틀로얄과 스피드 듀얼은 대기 초과 시 AI 봇이 자동 충원됩니다.", 18f,
            new Color(0.72f, 0.84f, 0.98f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        SetTopStretchRect(headerSub.rectTransform, 36f, 120f, -72f, 30f);

        Button closeBtn = CreateIconSquareButton("CloseButton", modal.transform, "pink", LoadSprite(SpriteIconClose), new Vector2(60f, 60f));
        RectTransform cbRt = closeBtn.GetComponent<RectTransform>();
        cbRt.anchorMin = new Vector2(1f, 1f);
        cbRt.anchorMax = new Vector2(1f, 1f);
        cbRt.pivot = new Vector2(1f, 1f);
        cbRt.anchoredPosition = new Vector2(-24f, -22f);

        CreateDivider("HeaderDivider", modal.transform, -112f, 1188f);

        // 3. 가로 3종 모드 카드 (배틀로얄 / 봇 연습전 / 스피드 듀얼)
        Sprite[] modeIcons =
        {
            LoadSprite(SpriteIconBattle),
            LoadSprite(SpriteIconAstronaut),
            LoadSprite(SpriteIconRocket)
        };

        SerializedObject so = new SerializedObject(ctrl);
        SerializedProperty cardsProp = so.FindProperty("modeCards");
        cardsProp.arraySize = 3;

        const float cardW = 376f;
        const float cardH = 408f;
        const float cardGap = 28f;
        float startX = -(cardW + cardGap);

        for (int i = 0; i < 3; i++)
        {
            GameObject cardObj = CreateUIObject("ModeCard_" + i, modal.transform);
            RectTransform cRt = cardObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.anchoredPosition = new Vector2(startX + i * (cardW + cardGap), 16f);
            cRt.sizeDelta = new Vector2(cardW, cardH);

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.09f, 0.14f, 0.24f, 0.96f);
            Button cardBtn = cardObj.AddComponent<Button>();
            cardBtn.targetGraphic = cardBg;

            // 선택 강조 테두리(상·하·좌·우 대신 상단 강조 리본 + 선택 배지)
            GameObject frameObj = CreateUIObject("SelectedFrame", cardObj.transform);
            RectTransform fRt = frameObj.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = new Vector2(0f, 8f);
            Image frameImg = frameObj.AddComponent<Image>();
            frameImg.color = new Color(0.18f, 0.62f, 0.92f, 1f);
            frameImg.raycastTarget = false;
            frameObj.SetActive(false);

            // 상단 모드 포인트 바
            GameObject accentObj = CreateUIObject("AccentBar", cardObj.transform);
            RectTransform accRt = accentObj.GetComponent<RectTransform>();
            accRt.anchorMin = new Vector2(0f, 1f);
            accRt.anchorMax = new Vector2(1f, 1f);
            accRt.pivot = new Vector2(0.5f, 1f);
            accRt.offsetMin = new Vector2(0f, -12f);
            accRt.offsetMax = Vector2.zero;
            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = GameModeCatalog.AllModes[i].AccentColor;
            accentImg.raycastTarget = false;

            // 우상단 [선택됨] 배지 (밝은 민트 배경 + #1E293B Non-Bold 텍스트)
            GameObject selTag = CreateUIObject("SelectedTag", cardObj.transform);
            RectTransform stRt = selTag.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(1f, 1f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(1f, 1f);
            stRt.anchoredPosition = new Vector2(-14f, -22f);
            stRt.sizeDelta = new Vector2(88f, 30f);
            Image selTagBg = selTag.AddComponent<Image>();
            selTagBg.color = new Color(0.42f, 0.94f, 0.78f, 0.98f);
            selTagBg.raycastTarget = false;
            TextMeshProUGUI selTagTmp = CreateTMP("SelectedTagText", selTag.transform, font, "선택됨", 16f, FontStyles.Normal, deepSlateText, TextAlignmentOptions.Center);
            StretchFull(selTagTmp.rectTransform);
            selTag.SetActive(false);

            // 상단 중앙 아이콘
            GameObject iconObj = CreateUIObject("ModeIcon", cardObj.transform);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 1f);
            icRt.anchorMax = new Vector2(0.5f, 1f);
            icRt.pivot = new Vector2(0.5f, 1f);
            icRt.anchoredPosition = new Vector2(0f, -34f);
            icRt.sizeDelta = new Vector2(78f, 78f);
            Image iconImg = iconObj.AddComponent<Image>();
            ApplySprite(iconImg, modeIcons[i], 1f, GameModeCatalog.AllModes[i].AccentColor);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // 모드 이름 (Non-Bold)
            TextMeshProUGUI titleTmp = CreateReadableNormalTMP(
                "TitleText", cardObj.transform, font, GameModeCatalog.AllModes[i].DisplayName, 30f,
                new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            SetTopStretchRect(titleTmp.rectTransform, 18f, 18f, -122f, 42f);

            // 인원 배지 필
            GameObject playersPill = CreateUIObject("PlayersBadge", cardObj.transform);
            RectTransform ppRt = playersPill.GetComponent<RectTransform>();
            ppRt.anchorMin = new Vector2(0.5f, 1f);
            ppRt.anchorMax = new Vector2(0.5f, 1f);
            ppRt.pivot = new Vector2(0.5f, 1f);
            ppRt.anchoredPosition = new Vector2(0f, -172f);
            ppRt.sizeDelta = new Vector2(210f, 36f);
            Image ppBg = playersPill.AddComponent<Image>();
            ppBg.color = new Color(0.14f, 0.22f, 0.36f, 0.96f);
            ppBg.raycastTarget = false;
            TextMeshProUGUI ppTmp = CreateReadableNormalTMP(
                "PlayersBadgeText", playersPill.transform, font, GameModeCatalog.AllModes[i].PlayersBadge, 18f,
                Color.white, TextAlignmentOptions.Center, darkOutlineColor);
            StretchFull(ppTmp.rectTransform);

            // 규칙 설명 (Non-Bold, 2~3줄 자동 줄바꿈)
            TextMeshProUGUI ruleTmp = CreateReadableNormalTMP(
                "RuleText", cardObj.transform, font, GameModeCatalog.AllModes[i].RuleSummary, 18f,
                new Color(0.82f, 0.89f, 0.98f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            ruleTmp.textWrappingMode = TextWrappingModes.Normal;
            SetTopStretchRect(ruleTmp.rectTransform, 22f, 22f, -224f, 96f);

            // 하단 보상 배지 텍스트 (Non-Bold)
            TextMeshProUGUI rewardTmp = CreateReadableNormalTMP(
                "RewardText", cardObj.transform, font, GameModeCatalog.AllModes[i].RewardBadge, 19f,
                new Color(1.00f, 0.88f, 0.44f, 1f), TextAlignmentOptions.Center, darkOutlineColor);
            RectTransform rwRt = rewardTmp.rectTransform;
            rwRt.anchorMin = new Vector2(0f, 0f);
            rwRt.anchorMax = new Vector2(1f, 0f);
            rwRt.pivot = new Vector2(0.5f, 0f);
            rwRt.offsetMin = new Vector2(16f, 22f);
            rwRt.offsetMax = new Vector2(-16f, 62f);

            SerializedProperty elem = cardsProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("root").objectReferenceValue = cardObj;
            elem.FindPropertyRelative("button").objectReferenceValue = cardBtn;
            elem.FindPropertyRelative("backgroundImage").objectReferenceValue = cardBg;
            elem.FindPropertyRelative("selectedFrame").objectReferenceValue = frameObj;
            elem.FindPropertyRelative("accentBar").objectReferenceValue = accentImg;
            elem.FindPropertyRelative("iconImage").objectReferenceValue = iconImg;
            elem.FindPropertyRelative("titleText").objectReferenceValue = titleTmp;
            elem.FindPropertyRelative("playersBadgeBg").objectReferenceValue = ppBg;
            elem.FindPropertyRelative("playersBadgeText").objectReferenceValue = ppTmp;
            elem.FindPropertyRelative("ruleText").objectReferenceValue = ruleTmp;
            elem.FindPropertyRelative("rewardText").objectReferenceValue = rewardTmp;
            elem.FindPropertyRelative("selectedTagObj").objectReferenceValue = selTag;
            elem.FindPropertyRelative("selectedTagText").objectReferenceValue = selTagTmp;
        }

        // 4. 하단 선택 요약 + 밝은 확정 버튼 (#1E293B Non-Bold 텍스트)
        TextMeshProUGUI summaryTmp = CreateReadableNormalTMP(
            "DetailSummaryText", modal.transform, font, "솔로 배틀로얄  ·  코인 100% · 트로피 100%", 20f,
            new Color(0.84f, 0.92f, 1f, 1f), TextAlignmentOptions.MidlineLeft, darkOutlineColor);
        RectTransform sumRt = summaryTmp.rectTransform;
        sumRt.anchorMin = new Vector2(0f, 0f);
        sumRt.anchorMax = new Vector2(1f, 0f);
        sumRt.pivot = new Vector2(0f, 0f);
        sumRt.offsetMin = new Vector2(36f, 34f);
        sumRt.offsetMax = new Vector2(-340f, 88f);

        GameObject confirmObj = CreateUIObject("ConfirmModeButton", modal.transform);
        RectTransform cfRt = confirmObj.GetComponent<RectTransform>();
        cfRt.anchorMin = new Vector2(1f, 0f);
        cfRt.anchorMax = new Vector2(1f, 0f);
        cfRt.pivot = new Vector2(1f, 0f);
        cfRt.anchoredPosition = new Vector2(-36f, 26f);
        cfRt.sizeDelta = new Vector2(284f, 68f);
        Image cfImg = confirmObj.AddComponent<Image>();
        cfImg.color = new Color(0.98f, 0.82f, 0.28f, 1f);
        Button confirmBtn = confirmObj.AddComponent<Button>();
        confirmBtn.targetGraphic = cfImg;
        TextMeshProUGUI confirmLbl = CreateTMP("ConfirmLabel", confirmObj.transform, font, "배틀로얄 선택 완료", 24f, FontStyles.Normal, deepSlateText, TextAlignmentOptions.Center);
        StretchFull(confirmLbl.rectTransform);

        SetObjRef(so, "panelRoot", root);
        SetObjRef(so, "backdropCloseButton", backdropBtn);
        SetObjRef(so, "closeButton", closeBtn);
        SetObjRef(so, "confirmButton", confirmBtn);
        SetObjRef(so, "confirmButtonLabel", confirmLbl);
        SetObjRef(so, "detailSummaryText", summaryTmp);
        SetObjRef(so, "lobbyUIManager", lobbyMgr);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ctrl);

        root.SetActive(false);
        return ctrl;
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
