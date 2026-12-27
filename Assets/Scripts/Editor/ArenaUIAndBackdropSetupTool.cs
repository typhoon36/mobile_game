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

    // 3D 프리팹 경로
    private const string PlayerPrefabPath = "Assets/_Projects/Prefabs/Characters/Player.prefab";
    private const string BossPrefabPath = "Assets/_Projects/Prefabs/Enemies/Boss_ArenaWarden.prefab";
    private const string DronePrefabPath = "Assets/_Projects/Prefabs/Enemies/Drone.prefab";
    private const string CapsulePrefabPath = "Assets/_Projects/Prefabs/Items/ItemCapsule.prefab";
    private const string GemPrefabPath = "Assets/_Projects/Prefabs/Items/ExpGem.prefab";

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
        Debug.Log("[ArenaSetup] TitleScene 셋업 완료.");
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
    // 2. TitleScene 셋업 (3D SF 디오라마 + 카메라 + UI 스킨 + SceneTransitionManager)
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

        // 2-2. 우주 스카이박스 / 낮은 환경광(0.45) / 안개 설정
        ConfigureSciFiRenderSettings(0.0085f);
        ConfigureDirectionalLight(new Vector3(42f, -34f, 0f), new Color(0.78f, 0.88f, 1f, 1f), 0.85f);

        // 2-3. 3D SF 디오라마 구축 ("아레나 대치 쇼케이스")
        DestroyExistingRoot("TitleDiorama_Root");
        GameObject dioramaRoot = new GameObject("TitleDiorama_Root");
        Transform rootTf = dioramaRoot.transform;

        // 우주 별빛 및 성운 먼지 파티클 배치 (구형 반경 40m, Prewarm 활성화)
        CreateStarfieldVFX(rootTf, 40f);

        // 바닥 플랫폼 (5x3 타일 + 중앙 시작 발판 + 원형 네온)
        BuildArenaFloorPatch(rootTf, new Vector3(0f, 0f, 1.5f), 5, 3, 4f);
        GameObject titlePedestal = PlacePrefab(StartTileAPath, "CenterPedestal", rootTf, new Vector3(0f, 0f, 1.5f), Vector3.zero, Vector3.one);
        SnapTopToY(titlePedestal, 0.02f);
        PlacePrefab(NeonCircle1Path, "CenterNeonRing", rootTf, new Vector3(0f, 0.04f, 1.5f), Vector3.zero, Vector3.one * 1.15f);

        // 배경 구조물 (벽 / 기둥 / 방벽 / 네온 / 파티클)
        PlacePrefab(Wall21APath, "BackWall_Center", rootTf, new Vector3(0f, 0f, 8.2f), new Vector3(0f, 180f, 0f), Vector3.one * 1.25f);
        PlacePrefab(Wall21APath, "BackWall_Left", rootTf, new Vector3(-7.2f, 0f, 7.2f), new Vector3(0f, 155f, 0f), Vector3.one * 1.15f);
        PlacePrefab(Wall21APath, "BackWall_Right", rootTf, new Vector3(7.2f, 0f, 7.2f), new Vector3(0f, -155f, 0f), Vector3.one * 1.15f);
        PlacePrefab(Pillar1APath, "Pillar_Left", rootTf, new Vector3(-4.8f, 0f, 4.6f), Vector3.zero, Vector3.one);
        PlacePrefab(Pillar1BPath, "Pillar_Right", rootTf, new Vector3(4.8f, 0f, 4.6f), Vector3.zero, Vector3.one);
        PlacePrefab(BarrierRoundPath, "Barrier_FrontLeft", rootTf, new Vector3(-4.4f, 0f, -1.6f), new Vector3(0f, 32f, 0f), Vector3.one);
        PlacePrefab(BarrierRoundPath, "Barrier_FrontRight", rootTf, new Vector3(4.4f, 0f, -1.2f), new Vector3(0f, -35f, 0f), Vector3.one);
        PlacePrefab(Neon1Path, "NeonAccent_Left", rootTf, new Vector3(-4.8f, 2.8f, 4.4f), Vector3.zero, Vector3.one);
        PlacePrefab(Neon2Path, "NeonAccent_Right", rootTf, new Vector3(4.8f, 2.8f, 4.4f), Vector3.zero, Vector3.one);
        PlacePrefab(GrateSmokePath, "VFX_Smoke_Left", rootTf, new Vector3(-3.8f, 0.1f, 3.6f), Vector3.zero, Vector3.one);
        PlacePrefab(SparksPath, "VFX_Sparks_Right", rootTf, new Vector3(3.4f, 0.4f, 3.8f), Vector3.zero, Vector3.one);

        // 캐릭터 / 보스 / 드론 / 아이템 배치 (인게임 프리팹 통일)
        GameObject hero = PlacePrefab(PlayerPrefabPath, "Actor_Player", rootTf, new Vector3(-2.15f, 0.04f, -0.45f), new Vector3(0f, 146f, 0f), Vector3.one * 1.08f);
        AddDioramaPresenter(hero, false, 0f, false, 0f, 0f, 0f, true, 6.0f, 9.5f);

        GameObject boss = PlacePrefab(BossPrefabPath, "Actor_BossWarden", rootTf, new Vector3(2.35f, 0.04f, 3.35f), new Vector3(0f, -150f, 0f), Vector3.one * 1.12f);
        AddDioramaPresenter(boss, false, 0f, false, 0f, 0f, 0f, true, 7.0f, 11.0f);

        GameObject droneL = PlacePrefab(DronePrefabPath, "Actor_Drone_Left", rootTf, new Vector3(-4.1f, 1.45f, 2.1f), new Vector3(0f, 128f, 0f), Vector3.one * 0.92f);
        AddDioramaPresenter(droneL, false, 0f, true, 0.22f, 1.9f, 0.2f, false, 5f, 8f);

        GameObject droneR = PlacePrefab(DronePrefabPath, "Actor_Drone_Right", rootTf, new Vector3(4.15f, 1.65f, 0.85f), new Vector3(0f, -135f, 0f), Vector3.one * 0.92f);
        AddDioramaPresenter(droneR, false, 0f, true, 0.20f, 2.2f, 2.1f, false, 5f, 8f);

        GameObject capsule = PlacePrefab(CapsulePrefabPath, "Prop_ItemCapsule", rootTf, new Vector3(-0.35f, 0.04f, 3.1f), new Vector3(0f, 20f, 0f), Vector3.one);
        AddDioramaPresenter(capsule, false, 0f, false, 0f, 0f, 0f, false, 5f, 8f);

        GameObject gem = PlacePrefab(GemPrefabPath, "Prop_ExpGem", rootTf, new Vector3(-1.05f, 0.65f, 0.85f), Vector3.zero, Vector3.one * 1.15f);
        AddDioramaPresenter(gem, true, 42f, true, 0.14f, 2.5f, 0.9f, false, 5f, 8f);

        // SF 포인트 라이트 (시안 키라이트 + 오렌지/마젠타 보스 림라이트)
        CreatePointLight("Light_HeroCyan", rootTf, new Vector3(-2.6f, 3.2f, -2.6f), new Color(0.28f, 0.84f, 1f, 1f), 7.5f, 16f);
        CreatePointLight("Light_BossRimOrange", rootTf, new Vector3(3.4f, 4.2f, 5.4f), new Color(1f, 0.42f, 0.24f, 1f), 9.5f, 18f);
        CreatePointLight("Light_ArenaViolet", rootTf, new Vector3(0f, 5.2f, 1.2f), new Color(0.58f, 0.36f, 1f, 1f), 5.0f, 20f);

        // 2-4. 메인 카메라에 BackdropCameraController 부착 및 구도 설정
        Camera mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.fieldOfView = 46f;
            mainCam.transform.position = new Vector3(0f, 2.75f, -7.2f);
            mainCam.transform.LookAt(new Vector3(0.15f, 1.45f, 1.6f));

            BackdropCameraController camCtrl = mainCam.GetComponent<BackdropCameraController>();
            if (camCtrl == null) camCtrl = mainCam.gameObject.AddComponent<BackdropCameraController>();
            camCtrl.ConfigurePanAndSway(new Vector3(0f, 2.75f, -7.2f), new Vector3(0.15f, 1.45f, 1.6f), 1.15f, 0.18f, 0.14f);
            EditorUtility.SetDirty(camCtrl);
        }

        // 2-5. TitleScene UI 스킨 고도화 + 설정 버튼/팝업 배치
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        TitleUIManager titleMgr = Object.FindAnyObjectByType<TitleUIManager>();
        if (canvas != null)
        {
            EnsureStandardCanvasScaler(canvas);
            Transform uiRoot = titleMgr != null ? titleMgr.transform : canvas.transform;

            // 타이틀 텍스트 강조 (SF 시안-화이트 톤)
            TextMeshProUGUI titleText = FindChildComponent<TextMeshProUGUI>(uiRoot, "TitleText");
            if (titleText != null)
            {
                titleText.color = new Color(0.86f, 0.97f, 1f, 1f);
                titleText.fontSize = 86f;
                titleText.fontStyle = FontStyles.Bold;
                RectTransform rt = titleText.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -86f);
                rt.sizeDelta = new Vector2(1400f, 130f);
            }

            // 로그인 중앙 카드 프레임 (바닥 네온과 겹치지 않도록 진한 남색 #0A1128 / Alpha 235 적용)
            Transform existingCard = uiRoot.Find("TitleLoginCard");
            if (existingCard != null) Object.DestroyImmediate(existingCard.gameObject);
            GameObject cardObj = CreateUIObject("TitleLoginCard", uiRoot);
            cardObj.transform.SetAsFirstSibling();                      // 기존 입력칸·버튼 뒤쪽에 배치합니다.
            RectTransform cardRt = cardObj.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0f);
            cardRt.anchorMax = new Vector2(0.5f, 0f);
            cardRt.pivot = new Vector2(0.5f, 0f);
            cardRt.anchoredPosition = new Vector2(0f, 92f);
            cardRt.sizeDelta = new Vector2(720f, 360f);
            Image cardImg = cardObj.AddComponent<Image>();
            ApplySprite(cardImg, LoadSprite(SpriteLoginContainer), 2.5f, new Color32(10, 17, 40, 235));
            cardImg.raycastTarget = false;

            // 닉네임 입력칸 리스킨 및 정렬
            TMP_InputField nickInput = FindChildComponent<TMP_InputField>(uiRoot, "NicknameInput");
            if (nickInput != null)
            {
                RectTransform rt = nickInput.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 304f);
                rt.sizeDelta = new Vector2(540f, 82f);
                Image inputImg = nickInput.GetComponent<Image>();
                if (inputImg != null)
                {
                    ApplySprite(inputImg, LoadSprite(SpriteInputSelected), 2.5f, Color.white);
                }
            }

            // 접속 버튼 리스킨 (4-State 스프라이트 완비)
            Button connectBtn = FindChildComponent<Button>(uiRoot, "ConnectButton");
            if (connectBtn != null)
            {
                RectTransform rt = connectBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 184f);
                rt.sizeDelta = new Vector2(460f, 98f);
                ApplyButtonSprites(connectBtn, "large", "blue-sparkle");
            }

            // 상태 안내 문구 정렬
            TextMeshProUGUI statusText = FindChildComponent<TextMeshProUGUI>(uiRoot, "StatusText");
            if (statusText != null)
            {
                RectTransform rt = statusText.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, 114f);
                rt.sizeDelta = new Vector2(650f, 52f);
                statusText.fontSize = 24f;
            }

            // 우상단 설정 버튼 + SettingsPopup 배치 및 연결
            Button settingsBtn = CreateOrReplaceTopRightSettingsButton(uiRoot, new Vector2(-48f, -42f), new Vector2(84f, 84f));
            SettingsPopupUI settingsPopup = InstantiateOrReplaceSettingsPopup(uiRoot, settingsPrefab, false);

            if (titleMgr != null)
            {
                SerializedObject so = new SerializedObject(titleMgr);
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
    // 3. LobbyScene 셋업 (3D 히어로 디오라마 + UI 스킨 + Match=0.5 + 설정 팝업)
    // =========================================================================
    private static void SetupLobbySceneInternal(GameObject settingsPrefab)
    {
        Scene scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);

        // 3-1. 우주 스카이박스 / 낮은 환경광(0.45) / 안개 설정
        ConfigureSciFiRenderSettings(0.009f);
        ConfigureDirectionalLight(new Vector3(38f, -26f, 0f), new Color(0.80f, 0.90f, 1f, 1f), 0.9f);

        // 3-2. 3D SF 디오라마 구축 ("출격 대기 격납고 / 히어로 쇼케이스")
        DestroyExistingRoot("LobbyDiorama_Root");
        GameObject dioramaRoot = new GameObject("LobbyDiorama_Root");
        Transform rootTf = dioramaRoot.transform;

        // 우주 별빛 및 성운 먼지 파티클 배치 (구형 반경 38m, Prewarm 활성화)
        CreateStarfieldVFX(rootTf, 38f);

        // 바닥 플랫폼 및 좌측 히어로 발판 (우측 로비 UI 와 겹치지 않도록 X=-1.55 에 중심 배치)
        BuildArenaFloorPatch(rootTf, new Vector3(0f, 0f, 2.0f), 5, 4, 4f);
        GameObject lobbyPedestal = PlacePrefab(StartTileAPath, "HeroPedestal", rootTf, new Vector3(-1.55f, 0f, 0f), Vector3.zero, Vector3.one * 0.95f);
        SnapTopToY(lobbyPedestal, 0.03f);
        PlacePrefab(NeonCircle2Path, "HeroNeonRing", rootTf, new Vector3(-1.55f, 0.05f, 0f), Vector3.zero, Vector3.one * 0.95f);

        // 격납고 배경 구조물 및 에너지 게이트
        PlacePrefab(Wall21APath, "HangarWall_Center", rootTf, new Vector3(-0.5f, 0f, 8.8f), new Vector3(0f, 180f, 0f), Vector3.one * 1.25f);
        PlacePrefab(Pillar1APath, "HangarPillar_Left", rootTf, new Vector3(-4.8f, 0f, 4.2f), Vector3.zero, Vector3.one);
        PlacePrefab(Pillar1BPath, "HangarPillar_Right", rootTf, new Vector3(5.2f, 0f, 4.8f), Vector3.zero, Vector3.one);
        PlacePrefab(ForceFieldPath, "HangarForceField", rootTf, new Vector3(-1.55f, 0.05f, 5.2f), Vector3.zero, Vector3.one * 0.9f);
        PlacePrefab(Neon3Path, "HangarNeon_Left", rootTf, new Vector3(-4.6f, 2.6f, 3.8f), Vector3.zero, Vector3.one);
        PlacePrefab(GrateSmokePath, "VFX_HangarSmoke", rootTf, new Vector3(-2.6f, 0.08f, 2.8f), Vector3.zero, Vector3.one);

        // 히어로 캐릭터 + 호위 드론 + 원경 보스 실루엣 + 회전 보석
        GameObject hero = PlacePrefab(PlayerPrefabPath, "Lobby_PlayerHero", rootTf, new Vector3(-1.55f, 0.05f, 0f), new Vector3(0f, 162f, 0f), Vector3.one * 1.12f);
        AddDioramaPresenter(hero, false, 0f, false, 0f, 0f, 0f, true, 6.5f, 10.5f);

        GameObject drone = PlacePrefab(DronePrefabPath, "Lobby_EscortDrone", rootTf, new Vector3(-3.35f, 1.55f, 1.25f), new Vector3(0f, 138f, 0f), Vector3.one * 0.88f);
        AddDioramaPresenter(drone, false, 0f, true, 0.18f, 2.0f, 0.4f, false, 5f, 8f);

        GameObject boss = PlacePrefab(BossPrefabPath, "Lobby_BackgroundBoss", rootTf, new Vector3(3.45f, 0.04f, 6.2f), new Vector3(0f, -158f, 0f), Vector3.one * 1.15f);
        AddDioramaPresenter(boss, false, 0f, false, 0f, 0f, 0f, true, 8.0f, 12.0f);

        GameObject gem = PlacePrefab(GemPrefabPath, "Lobby_FloatingGem", rootTf, new Vector3(-0.35f, 0.72f, 0.95f), Vector3.zero, Vector3.one * 1.05f);
        AddDioramaPresenter(gem, true, 48f, true, 0.12f, 2.6f, 1.2f, false, 5f, 8f);

        // 히어로 스포트라이트 / 원경 보스 백라이트
        CreatePointLight("Light_HeroSpot", rootTf, new Vector3(-1.8f, 3.4f, -2.4f), new Color(0.38f, 0.88f, 1f, 1f), 8.5f, 14f);
        CreatePointLight("Light_HeroRim", rootTf, new Vector3(-3.4f, 2.6f, 2.2f), new Color(0.55f, 0.42f, 1f, 1f), 5.5f, 12f);
        CreatePointLight("Light_BossSilhouette", rootTf, new Vector3(4.1f, 4.0f, 7.6f), new Color(1f, 0.36f, 0.22f, 1f), 9.0f, 16f);

        // 3-3. 메인 카메라에 BackdropCameraController 설정 (매칭 대기 시 포커스 줌인 연동)
        BackdropCameraController camCtrl = null;
        Camera mainCam = Camera.main ?? Object.FindAnyObjectByType<Camera>();
        if (mainCam != null)
        {
            mainCam.clearFlags = CameraClearFlags.Skybox;
            mainCam.fieldOfView = 44f;
            mainCam.transform.position = new Vector3(0.35f, 2.15f, -5.2f);
            mainCam.transform.LookAt(new Vector3(-0.55f, 1.25f, 0.35f));

            camCtrl = mainCam.GetComponent<BackdropCameraController>();
            if (camCtrl == null) camCtrl = mainCam.gameObject.AddComponent<BackdropCameraController>();
            camCtrl.ConfigurePanAndSway(new Vector3(0.35f, 2.15f, -5.2f), new Vector3(-0.55f, 1.25f, 0.35f), 0.55f, 0.12f, 0.15f);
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
