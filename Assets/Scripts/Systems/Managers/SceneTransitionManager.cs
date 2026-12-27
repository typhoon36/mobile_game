// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System.Collections;           // 코루틴에 필요합니다.
using TMPro;                        // TextMeshProUGUI 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.SceneManagement;  // 비동기 씬 전환 도구입니다.
using UnityEngine.UI;               // Canvas, CanvasScaler, Image, CanvasGroup 도구입니다.

// 씬 전환 시 부드러운 SF 다크 페이드 인/아웃 연출을 제공하는 싱글톤 매니저입니다.
// DontDestroyOnLoad 로 유지되며, 씬에 배치되어 있지 않아도 Ensure() 로 안전하게 자동 생성됩니다.
public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; } // 전역 싱글톤 인스턴스입니다.

    // ===== 페이드 연출 설정 =====
    [Header("페이드 연출 설정")]
    [SerializeField] private float fadeOutDuration = 0.25f;             // 화면이 어두워지는 시간(초)입니다. (실시간 매치 진입 지연 최소화)
    [SerializeField] private float fadeInDuration = 0.35f;              // 새 씬 로드 후 화면이 밝아지는 시간(초)입니다.
    [SerializeField] private bool fadeInOnStart = true;                 // 게임 최초 시작 시 페이드 인 연출을 재생할지 여부입니다.
    [SerializeField] private Color fadeColor = new Color(0.03f, 0.05f, 0.11f, 1f); // SF 다크 네이비 페이드 색상입니다.
    [SerializeField] private int overlaySortingOrder = 9999;            // 모든 UI 보다 위에 그려질 Canvas 정렬 순서입니다.

    [Header("로딩 안내 문구 (선택)")]
    [SerializeField] private bool showLoadingLabel = true;              // 페이드 화면 하단에 LOADING 문구를 표시할지 여부입니다.
    [SerializeField] private string loadingTextContent = "LOADING...";  // 표시할 안내 문구입니다.
    [SerializeField] private TMP_FontAsset labelFont;                   // 사용할 TMP 폰트입니다. (비워 두면 기본 폰트 사용)

    // ===== 공개 상태 프로퍼티 =====
    public bool IsTransitioning { get; private set; }                   // 현재 씬 전환이 진행 중인지 나타냅니다.

    // ===== 내부 참조 =====
    private CanvasGroup overlayGroup;                                   // 페이드 투명도와 클릭 차단을 제어하는 CanvasGroup 입니다.
    private Image overlayImage;                                         // 화면 전체를 덮는 배경 Image 입니다.
    private TextMeshProUGUI loadingLabel;                               // 하단 로딩 문구입니다.
    private Coroutine activeRoutine;                                    // 현재 실행 중인 페이드 코루틴입니다.
    private string activeTargetScene = "";                              // 현재 전환 중인 목표 씬 이름입니다.

    // ===== Awake: 싱글톤 등록 및 오버레이 캔버스 구축 =====
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);                                        // 중복 인스턴스는 즉시 제거합니다.
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);                                  // 모든 씬 전환 동안 유지됩니다.
        BuildOverlayCanvas();                                           // 최상위 페이드 Canvas 를 코드로 안전하게 구축합니다.
    }

    // ===== Start: 게임 최초 진입 시 부드러운 페이드 인을 재생합니다 =====
    private void Start()
    {
        if (fadeInOnStart && !IsTransitioning)
        {
            SetOverlayAlpha(1f, false);                                 // 시작 프레임은 어둡게 시작하고 클릭은 막지 않습니다.
            activeRoutine = StartCoroutine(FadeRoutine(1f, 0f, fadeInDuration, false));
        }
        else
        {
            SetOverlayAlpha(0f, false);
        }
    }

    // ===== OnDestroy: 싱글톤 참조 정리 =====
    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ===== 없으면 즉시 생성해 주는 정적 도우미 =====
    public static SceneTransitionManager Ensure()
    {
        if (Instance != null) return Instance;
        SceneTransitionManager existing = FindAnyObjectByType<SceneTransitionManager>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }
        GameObject go = new GameObject("SceneTransitionManager");
        return go.AddComponent<SceneTransitionManager>();
    }

    // ===== 정적 호출 도우미: 어느 스크립트에서나 한 줄로 페이드 씬 전환을 요청합니다 =====
    public static void TransitionTo(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        SceneTransitionManager mgr = Ensure();
        mgr.LoadSceneWithFade(sceneName);
    }

    // ===== 인스턴스 메서드: 페이드 아웃 -> 비동기 씬 로드 -> 페이드 인 =====
    public void LoadSceneWithFade(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        if (IsTransitioning)
        {
            // 같은 씬으로 중복 요청이 들어온 경우(예: 서버 스냅샷 연속 수신)는 경고 없이 조용히 무시합니다.
            if (activeTargetScene != sceneName)
            {
                Debug.LogWarning("[SceneTransition] 이미 씬 전환이 진행 중이어서 요청을 무시합니다: " + sceneName);
            }
            return;
        }

        activeTargetScene = sceneName;
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(TransitionRoutine(sceneName));
    }

    // ===== 씬 전환 전체 코루틴 =====
    private IEnumerator TransitionRoutine(string sceneName)
    {
        IsTransitioning = true;

        // 1단계: 화면을 어둡게 페이드 아웃하며 전환 중 중복 클릭을 차단합니다.
        if (loadingLabel != null) loadingLabel.gameObject.SetActive(showLoadingLabel);
        yield return FadeRoutine(overlayGroup != null ? overlayGroup.alpha : 0f, 1f, fadeOutDuration, true);

        // 2단계: 비동기 씬 로드로 WebSocket/네트워크 프레임 정지를 최소화합니다.
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op != null)
        {
            while (!op.isDone)
            {
                yield return null;
            }
        }
        else
        {
            // 예외 폴백: 비동기 로드가 실패한 경우 동기 로드로 안전하게 복구합니다.
            SceneManager.LoadScene(sceneName);
        }

        // 3단계: 새 씬의 Awake/Start 및 카메라 초기화가 끝날 수 있도록 1프레임 대기합니다.
        yield return null;

        // 4단계: 화면을 부드럽게 밝히며 입력 차단을 해제합니다.
        if (loadingLabel != null) loadingLabel.gameObject.SetActive(false);
        yield return FadeRoutine(1f, 0f, fadeInDuration, false);

        IsTransitioning = false;
        activeTargetScene = "";
        activeRoutine = null;
    }

    // ===== 투명도 보간 코루틴 (Time.unscaledDeltaTime 사용) =====
    private IEnumerator FadeRoutine(float fromAlpha, float toAlpha, float duration, bool blockInput)
    {
        if (overlayGroup == null) yield break;

        float safeDuration = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        SetOverlayAlpha(fromAlpha, blockInput);

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            // SmoothStep 곡선으로 시작과 끝이 자연스럽게 감속되도록 합니다.
            float smooth = t * t * (3f - 2f * t);
            SetOverlayAlpha(Mathf.Lerp(fromAlpha, toAlpha, smooth), blockInput);
            yield return null;
        }

        SetOverlayAlpha(toAlpha, blockInput && toAlpha > 0.01f);
    }

    // ===== 오버레이 투명도와 Raycast 차단 상태를 함께 갱신합니다 =====
    private void SetOverlayAlpha(float alpha, bool blockInput)
    {
        if (overlayGroup == null) return;
        overlayGroup.alpha = alpha;
        overlayGroup.blocksRaycasts = blockInput;
        overlayGroup.interactable = blockInput;
    }

    // ===== 최상위 페이드 전용 Canvas(1920x1080, Match=0.5)를 생성합니다 =====
    private void BuildOverlayCanvas()
    {
        GameObject canvasObj = new GameObject("FadeOverlayCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = overlaySortingOrder;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // 전체 화면 페이드 패널입니다.
        GameObject panelObj = new GameObject("FadePanel", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        panelObj.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRt = panelObj.GetComponent<RectTransform>();
        panelRt.anchorMin = Vector2.zero;
        panelRt.anchorMax = Vector2.one;
        panelRt.offsetMin = Vector2.zero;
        panelRt.offsetMax = Vector2.zero;

        overlayGroup = panelObj.GetComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        overlayGroup.blocksRaycasts = false;
        overlayGroup.interactable = false;

        overlayImage = panelObj.GetComponent<Image>();
        overlayImage.color = fadeColor;
        overlayImage.raycastTarget = true;                              // blocksRaycasts 가 true 일 때만 입력을 가로막습니다.

        // 우측 하단에 표시되는 은은한 LOADING 문구입니다.
        GameObject labelObj = new GameObject("LoadingLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObj.transform.SetParent(panelObj.transform, false);
        RectTransform labelRt = labelObj.GetComponent<RectTransform>();
        labelRt.anchorMin = new Vector2(1f, 0f);
        labelRt.anchorMax = new Vector2(1f, 0f);
        labelRt.pivot = new Vector2(1f, 0f);
        labelRt.anchoredPosition = new Vector2(-64f, 44f);
        labelRt.sizeDelta = new Vector2(420f, 64f);

        loadingLabel = labelObj.GetComponent<TextMeshProUGUI>();
        loadingLabel.font = labelFont != null ? labelFont : TMP_Settings.defaultFontAsset;
        loadingLabel.text = loadingTextContent;
        loadingLabel.fontSize = 30f;
        loadingLabel.fontStyle = FontStyles.Bold;
        loadingLabel.alignment = TextAlignmentOptions.BottomRight;
        loadingLabel.color = new Color(0.55f, 0.88f, 1f, 0.92f);
        loadingLabel.raycastTarget = false;
        loadingLabel.gameObject.SetActive(false);
    }
}
