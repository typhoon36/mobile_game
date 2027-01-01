// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine; // 유니티의 기본 도구입니다.

// [27단계] 모바일 노치·펀치홀·하단 제스처 바 영역을 자동으로 피해 UI 를 안전 영역(Safe Area) 안에 맞추는 컴포넌트입니다.
// 해상도·회전·SafeArea 가 바뀔 때만 앵커를 다시 계산하므로 평소 Update() 의 GC 할당은 0 B 입니다.
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    // ===== 적용 축 설정 =====
    [Header("안전 영역 적용 축")]
    [SerializeField] private bool conformX = true; // 가로(좌우 노치·카메라 홀) 안전 영역을 적용할지 여부입니다.
    [SerializeField] private bool conformY = true; // 세로(상단 상태바·하단 제스처 바) 안전 영역을 적용할지 여부입니다.

    // ===== 내부 캐시 (변경 감지용) =====
    private RectTransform targetRect;
    private Rect lastSafeArea = Rect.zero;
    private int lastScreenWidth = -1;
    private int lastScreenHeight = -1;
    private ScreenOrientation lastOrientation = ScreenOrientation.AutoRotation;

    private void Awake()
    {
        targetRect = GetComponent<RectTransform>();
        ApplySafeArea(true);
    }

    private void OnEnable()
    {
        if (targetRect == null) targetRect = GetComponent<RectTransform>();
        ApplySafeArea(true);
    }

    private void Update()
    {
        // 화면 크기·방향·안전 영역이 그대로라면 아무 연산도 하지 않고 즉시 빠져나갑니다. (GC 0)
        Rect currentSafeArea = Screen.safeArea;
        if (currentSafeArea == lastSafeArea
            && Screen.width == lastScreenWidth
            && Screen.height == lastScreenHeight
            && Screen.orientation == lastOrientation)
        {
            return;
        }

        ApplySafeArea(false);
    }

    // 현재 기기의 Screen.safeArea 를 0~1 정규화 앵커로 변환해 RectTransform 에 적용합니다.
    public void ApplySafeArea(bool force)
    {
        if (targetRect == null) return;

        int screenW = Screen.width;
        int screenH = Screen.height;
        if (screenW <= 0 || screenH <= 0) return;

        Rect safeArea = Screen.safeArea;
        if (!force
            && safeArea == lastSafeArea
            && screenW == lastScreenWidth
            && screenH == lastScreenHeight
            && Screen.orientation == lastOrientation)
        {
            return;
        }

        lastSafeArea = safeArea;
        lastScreenWidth = screenW;
        lastScreenHeight = screenH;
        lastOrientation = Screen.orientation;

        if (!conformX)
        {
            safeArea.x = 0f;
            safeArea.width = screenW;
        }
        if (!conformY)
        {
            safeArea.y = 0f;
            safeArea.height = screenH;
        }

        Vector2 anchorMin = safeArea.position;
        Vector2 anchorMax = safeArea.position + safeArea.size;
        anchorMin.x = Mathf.Clamp01(anchorMin.x / screenW);
        anchorMin.y = Mathf.Clamp01(anchorMin.y / screenH);
        anchorMax.x = Mathf.Clamp01(anchorMax.x / screenW);
        anchorMax.y = Mathf.Clamp01(anchorMax.y / screenH);

        targetRect.anchorMin = anchorMin;
        targetRect.anchorMax = anchorMax;
        targetRect.offsetMin = Vector2.zero;
        targetRect.offsetMax = Vector2.zero;
    }
}
