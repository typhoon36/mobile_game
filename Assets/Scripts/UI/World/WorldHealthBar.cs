// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using TMPro;                        // TextMeshPro (TMP_Text, TextMeshProUGUI) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.UI;               // Image, Slider 도구입니다.

// 캐릭터/몬스터 머리 위에 떠 있는 체력바입니다. (World Space Canvas, 항상 카메라를 바라봅니다)
// 프리팹의 루트에 붙이거나, 프리팹이 없으면 CreateDefault() 가 코드로 만들어 줍니다.
public class WorldHealthBar : MonoBehaviour
{
    // ===== 프리팹으로 만들 때 연결하는 칸 (코드로 만들면 자동으로 채워집니다) =====
    [Header("프리팹 연결 (코드 생성 때는 자동)")]
    [SerializeField] private Canvas canvas;            // World Space 캔버스입니다. (이 오브젝트 루트에 있어야 합니다)
    [SerializeField] private Slider slider;            // 체력 게이지 슬라이더입니다. (Slider 방식, 없어도 됩니다)
    [SerializeField] private Image fillImage;          // 체력 게이지 색을 바꿀 Image 입니다. (Slider 의 Fill 이어도 됩니다)
    [SerializeField] private RectTransform fillRect;   // 코드 생성 체력바가 쓰는 "비율 늘리기" 방식의 채움 영역입니다.
    [SerializeField] private TMP_Text labelText;       // 이름과 레벨 글자입니다.
    [SerializeField] private float baseCanvasWidth = 200f; // 캔버스 가로 크기를 알 수 없을 때 쓰는 기본값입니다.

    // ===== 내부 변수 =====
    private Transform target;            // 따라다닐 대상입니다.
    private bool bound = false;          // 대상이 지정되었는지 나타냅니다.
    private float heightOffset = 1.8f;   // 대상 위치에서 위로 띄울 높이(m)입니다.
    private bool explicitVisible = false; // 스크립트가 "보여라"고 명령했는지 나타냅니다.
    private string baseName = "";        // 이름 글자입니다.
    private int shownLevel = -1;         // 글자에 반영된 레벨입니다. (바뀔 때만 글자를 다시 만듭니다)
    private string shownName = null;     // 글자에 반영된 이름입니다.
    private int level = 0;               // 현재 레벨입니다. (0 이하면 레벨을 표시하지 않습니다)

    // ===== 코드만으로 기본 체력바를 만들어 돌려주는 도우미 =====
    public static WorldHealthBar CreateDefault()
    {
        GameObject go = new GameObject("WorldHealthBar", typeof(RectTransform)); // 빈 오브젝트를 만듭니다. (UI 이므로 RectTransform 이 필요합니다)
        WorldHealthBar bar = go.AddComponent<WorldHealthBar>();                  // 이 스크립트를 붙입니다.
        bar.BuildDefaultLayout();                                                // 화면 요소를 코드로 만듭니다.
        return bar;                                                              // 완성된 체력바를 돌려줍니다.
    }

    // ===== Awake: 프리팹으로 만든 경우 필요한 참조를 보충합니다 =====
    private void Awake()
    {
        if (canvas == null) canvas = GetComponent<Canvas>();   // 캔버스를 찾습니다.
        if (slider != null)                                    // 슬라이더 방식이면
        {
            slider.minValue = 0f;                              // 최솟값 0 입니다.
            slider.maxValue = 1f;                              // 최댓값 1 입니다.
            slider.wholeNumbers = false;                       // 소수 값도 허용합니다.
            slider.interactable = false;                       // 마우스로 건드리지 못하게 합니다.
            if (fillImage == null && slider.fillRect != null)  // 색을 바꿀 Image 가 비어 있다면
            {
                fillImage = slider.fillRect.GetComponent<Image>(); // 슬라이더의 Fill 이미지를 씁니다.
            }
        }
    }

    // ===== 코드로 기본 체력바 모양을 만듭니다 (프리팹이 없을 때) =====
    private void BuildDefaultLayout()
    {
        canvas = gameObject.AddComponent<Canvas>();            // 캔버스를 붙입니다.
        canvas.renderMode = RenderMode.WorldSpace;             // 3D 공간에 놓이는 캔버스입니다.
        canvas.sortingOrder = 50;                              // 다른 그림보다 앞에 그립니다.
        RectTransform root = (RectTransform)transform;         // 루트 사각형입니다.
        root.sizeDelta = new Vector2(200f, 50f);               // 가로 200, 세로 50 (캔버스 단위)입니다.

        // 어두운 바탕 막대를 만듭니다.
        GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        RectTransform bgRt = (RectTransform)bg.transform;      // 바탕의 사각형입니다.
        bgRt.SetParent(root, false);                           // 루트 아래에 넣습니다.
        bgRt.anchorMin = new Vector2(0f, 0f);                  // 아래쪽에 붙고 가로로 꽉 채웁니다.
        bgRt.anchorMax = new Vector2(1f, 0f);                  // (왼쪽 아래 ~ 오른쪽 아래)
        bgRt.pivot = new Vector2(0.5f, 0f);                    // 기준점은 아래 가운데입니다.
        bgRt.sizeDelta = new Vector2(0f, 14f);                 // 높이 14 입니다.
        bgRt.anchoredPosition = Vector2.zero;                  // 맨 아래에 놓습니다.
        Image bgImg = bg.GetComponent<Image>();                // 바탕 이미지입니다.
        bgImg.color = new Color(0f, 0f, 0f, 0.65f);            // 반투명 검정입니다.
        bgImg.raycastTarget = false;                           // 클릭을 막지 않게 합니다.

        // 체력 채움 막대를 만듭니다. (anchorMax.x 를 바꿔 길이를 조절합니다)
        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillRect = (RectTransform)fill.transform;              // 채움의 사각형입니다.
        fillRect.SetParent(bgRt, false);                       // 바탕 아래에 넣습니다.
        fillRect.anchorMin = new Vector2(0f, 0f);              // 바탕 전체를 채우는 기준입니다.
        fillRect.anchorMax = new Vector2(1f, 1f);              // 이 값의 x 가 체력 비율이 됩니다.
        fillRect.offsetMin = new Vector2(2f, 2f);              // 테두리 여백입니다.
        fillRect.offsetMax = new Vector2(-2f, -2f);            // 테두리 여백입니다.
        fillImage = fill.GetComponent<Image>();                // 채움 이미지입니다.
        fillImage.color = Color.green;                         // 기본 색입니다. (SetColor 로 바뀝니다)
        fillImage.raycastTarget = false;                       // 클릭을 막지 않게 합니다.

        // 이름/레벨 글자를 만듭니다.
        GameObject lb = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform lbRt = (RectTransform)lb.transform;      // 글자의 사각형입니다.
        lbRt.SetParent(root, false);                           // 루트 아래에 넣습니다.
        lbRt.anchorMin = Vector2.zero;                         // 루트 전체를 기준으로 하되
        lbRt.anchorMax = Vector2.one;                          // (왼쪽 아래 ~ 오른쪽 위)
        lbRt.offsetMin = new Vector2(0f, 16f);                 // 막대 위쪽 공간만 쓰도록 아래를 비웁니다.
        lbRt.offsetMax = Vector2.zero;                         // 위쪽은 꽉 채웁니다.
        labelText = lb.GetComponent<TextMeshProUGUI>();        // 글자 컴포넌트입니다.
        labelText.alignment = TextAlignmentOptions.Bottom;     // 아래 가운데 정렬입니다.
        labelText.fontStyle = FontStyles.Bold;                 // 굵게 합니다.
        labelText.enableAutoSizing = true;                     // 글자가 길면 자동으로 줄입니다.
        labelText.fontSizeMin = 14f;                           // 최소 크기입니다.
        labelText.fontSizeMax = 28f;                           // 최대 크기입니다.
        labelText.color = Color.white;                         // 흰색 글자입니다.
        labelText.raycastTarget = false;                       // 클릭을 막지 않게 합니다.

        canvas.enabled = false;                                // 처음에는 숨깁니다.
    }

    // ===== 대상을 지정하고 크기를 맞춥니다 =====
    // widthMeters: 체력바의 월드 가로 길이(m)입니다.
    public void Bind(Transform followTarget, float height, float widthMeters)
    {
        target = followTarget;                                 // 따라다닐 대상을 정합니다.
        heightOffset = height;                                 // 띄울 높이를 정합니다.
        bound = true;                                          // 지정 완료 표시를 켭니다.
        explicitVisible = false;                               // 첫 데이터를 받기 전에는 숨깁니다.
        RectTransform rt = transform as RectTransform;         // 루트 사각형입니다.
        float canvasW = rt != null ? rt.rect.width : baseCanvasWidth; // 캔버스 가로 크기입니다.
        if (canvasW < 1f) canvasW = baseCanvasWidth;           // 이상한 값이면 기본값을 씁니다.
        transform.localScale = Vector3.one * (widthMeters / canvasW); // 월드에서 widthMeters 미터가 되도록 크기를 맞춥니다.
        if (target != null) transform.position = target.position + Vector3.up * heightOffset; // 바로 제 위치에 놓습니다.
        if (canvas != null) canvas.enabled = false;            // 처음에는 숨깁니다.
    }

    // ===== [18단계] 체력바 높이를 나중에 바꿉니다 (엔티티 종류별 오프셋 적용용) =====
    public void SetHeightOffset(float height)
    {
        heightOffset = height;                                 // 새 높이를 기억합니다.
    }

    // ===== 체력바 색을 정합니다 =====
    public void SetColor(Color c)
    {
        if (fillImage != null) fillImage.color = c;            // 채움 색을 바꿉니다.
    }

    // ===== 이름을 정합니다 (바뀔 때만 글자를 다시 만듭니다) =====
    public void SetName(string name)
    {
        baseName = name;                                       // 이름을 기억합니다.
        RefreshLabel();                                        // 글자를 갱신합니다. (같으면 아무 일도 안 합니다)
    }

    // ===== 레벨, 체력, 표시 여부를 갱신합니다 =====
    // lv 가 0 이하면 레벨을 표시하지 않습니다. (몬스터용)
    public void SetInfo(int lv, float hp, float maxHp, bool show)
    {
        level = lv;                                            // 레벨을 기억합니다.
        explicitVisible = show;                                // 보일지 기억합니다.
        RefreshLabel();                                        // 이름/레벨 글자를 갱신합니다.
        float ratio = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f; // 체력 비율(0~1)입니다.
        if (slider != null)                                    // 슬라이더 방식이면
        {
            slider.value = ratio;                              // 값을 넣습니다.
        }
        else if (fillRect != null)                             // 코드 생성(비율 늘리기) 방식이면
        {
            fillRect.anchorMax = new Vector2(ratio, 1f);       // 오른쪽 끝을 비율만큼으로 줄입니다.
            if (fillRect.gameObject.activeSelf != (ratio > 0.001f)) fillRect.gameObject.SetActive(ratio > 0.001f); // 0 이면 채움을 숨깁니다.
        }
        else if (fillImage != null && fillImage.type == Image.Type.Filled) // Image fillAmount 방식이면
        {
            fillImage.fillAmount = ratio;                      // 채움 비율을 넣습니다.
        }
    }

    // ===== 이름/레벨이 바뀌었을 때만 글자를 다시 만듭니다 =====
    private void RefreshLabel()
    {
        if (labelText == null) return;                         // 글자 칸이 없으면 끝냅니다.
        if (level == shownLevel && baseName == shownName) return; // 바뀐 것이 없으면 끝냅니다. (불필요한 문자열 생성 방지)
        shownLevel = level;                                    // 반영한 레벨을 기억합니다.
        shownName = baseName;                                  // 반영한 이름을 기억합니다.
        labelText.text = level > 0 ? baseName + "  Lv." + level : baseName; // 레벨이 있으면 함께 표시합니다.
    }

    // ===== LateUpdate: 대상을 따라가고, 카메라를 바라보고, 숨김/삭제를 처리합니다 =====
    private void LateUpdate()
    {
        if (!bound) return;                                    // 아직 대상이 없다면 아무것도 안 합니다.
        if (target == null)                                    // 대상이 삭제되었다면
        {
            Destroy(gameObject);                               // 체력바도 함께 삭제합니다.
            return;
        }
        transform.position = target.position + Vector3.up * heightOffset; // 대상 머리 위로 따라갑니다.
        Camera cam = Camera.main;                              // 메인 카메라입니다.
        if (cam != null) transform.rotation = cam.transform.rotation; // 빌보드: 카메라와 같은 방향을 봐서 항상 정면으로 보입니다.
        bool visible = explicitVisible && target.gameObject.activeInHierarchy; // 보여 달라고 했고 대상도 켜져 있어야 보입니다.
        if (canvas != null && canvas.enabled != visible) canvas.enabled = visible; // 바뀔 때만 켜고 끕니다.
    }
}