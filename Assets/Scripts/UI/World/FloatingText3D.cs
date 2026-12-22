// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using TMPro;                        // TextMeshPro (TMP_Text, TextMeshPro) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.

// 월드(3D) 공간에서 떠오르며 서서히 투명해지는 글자입니다. (데미지, 회복, 경험치 표시용)
// 프리팹이 없어도 Spawn() 이 코드로 만들어 주고, 시간이 지나면 스스로 사라집니다.
public class FloatingText3D : MonoBehaviour
{
    // ===== Inspector 에서 조절하는 값 (프리팹으로 쓸 때) =====
    [Header("연출 값")]
    [SerializeField] private float lifetime = 1.0f;     // 글자가 살아 있는 시간(초)입니다.
    [SerializeField] private float riseSpeed = 2.5f;    // 처음 떠오르는 속도(m/초)입니다. 점점 느려집니다.
    [SerializeField] private float popScale = 1.4f;     // 나타날 때 순간적으로 커지는 배율입니다.
    [SerializeField] private TMP_Text label;            // 글자 컴포넌트입니다. (비워 두면 자식에서 찾거나 새로 만듭니다)

    // ===== 내부 변수 =====
    private float age = 0f;                             // 태어난 뒤 흐른 시간(초)입니다.
    private Color baseColor = Color.white;              // 처음 색입니다. (투명도만 바꿔 갑니다)
    private Vector3 baseScale = Vector3.one;            // 기본 크기입니다.

    // ===== 글자를 하나 만들어 띄우는 정적 도우미 =====
    // prefab: FloatingText3D 가 붙은 프리팹(없으면 null) / pos: 월드 위치 / size: 글자 크기
    public static FloatingText3D Spawn(GameObject prefab, Vector3 pos, string text, Color color, float size)
    {
        GameObject go;                                            // 만들 오브젝트입니다.
        if (prefab != null)                                       // 프리팹이 연결되어 있다면
        {
            go = Instantiate(prefab, pos, Quaternion.identity);   // 복제해서 만듭니다.
        }
        else                                                      // 없다면 코드로 만듭니다.
        {
            go = new GameObject("FloatingText3D");                // 빈 오브젝트를 만듭니다.
            go.transform.position = pos;                          // 위치에 놓습니다.
            TextMeshPro created = go.AddComponent<TextMeshPro>(); // 3D 공간용 TMP 글자를 붙입니다. (TMP_Text 의 한 종류입니다)
            created.alignment = TextAlignmentOptions.Center;      // 가운데 정렬입니다.
            created.fontStyle = FontStyles.Bold;                  // 굵게 합니다.
            created.rectTransform.sizeDelta = new Vector2(12f, 3f); // 글자가 줄바꿈되지 않도록 넉넉한 영역을 줍니다.
            created.raycastTarget = false;                        // 클릭을 막지 않게 합니다.
            if (TMP_Settings.defaultFontAsset != null) created.font = TMP_Settings.defaultFontAsset; // 프로젝트 기본(한글) 폰트를 씁니다.
        }
        FloatingText3D ft = go.GetComponent<FloatingText3D>();    // 이미 스크립트가 붙어 있는지 확인합니다.
        if (ft == null) ft = go.AddComponent<FloatingText3D>();   // 없다면 붙입니다.
        ft.Init(text, color, size);                               // 내용과 색을 정합니다.
        return ft;                                                // 만든 글자를 돌려줍니다.
    }

    // ===== 내용, 색, 크기를 정하고 시작합니다 =====
    private void Init(string text, Color color, float size)
    {
        if (label == null) label = GetComponentInChildren<TMP_Text>(); // 글자 컴포넌트를 찾습니다.
        if (label != null)                                        // 찾았다면
        {
            label.text = text;                                    // 내용을 넣습니다.
            label.color = color;                                  // 색을 넣습니다.
            label.fontSize = size;                                // 크기를 넣습니다.
        }
        baseColor = color;                                        // 처음 색을 기억합니다.
        baseScale = transform.localScale;                         // 기본 크기를 기억합니다.
        age = 0f;                                                 // 나이를 0 으로 시작합니다.
        FaceCamera();                                             // 처음부터 카메라를 바라보게 합니다.
    }

    // ===== Update: 떠오르고, 투명해지고, 카메라를 바라봅니다 =====
    private void Update()
    {
        age += Time.deltaTime;                                    // 나이를 먹습니다.
        float t = Mathf.Clamp01(age / lifetime);                  // 0(막 태어남) ~ 1(사라질 때) 진행도입니다.
        if (t >= 1f)                                              // 수명이 다 되었다면
        {
            Destroy(gameObject);                                  // 스스로 사라집니다.
            return;
        }
        transform.position += Vector3.up * (riseSpeed * (1f - t) * Time.deltaTime); // 위로 떠오르되 점점 느려집니다.
        float pop = Mathf.Lerp(popScale, 1f, Mathf.Clamp01(age * 8f)); // 나타나는 순간 커졌다가 빠르게 원래 크기로 돌아옵니다.
        transform.localScale = baseScale * pop;                   // 크기를 적용합니다.
        if (label != null)                                        // 글자가 있다면
        {
            Color c = baseColor;                                  // 처음 색에서
            c.a = baseColor.a * (1f - t * t);                     // 뒤로 갈수록 빠르게 투명해집니다.
            label.color = c;                                      // 색을 적용합니다.
        }
        FaceCamera();                                             // 카메라를 바라봅니다.
    }

    // ===== 빌보드: 항상 메인 카메라와 같은 방향을 봅니다 =====
    private void FaceCamera()
    {
        Camera cam = Camera.main;                                 // 메인 카메라입니다.
        if (cam != null) transform.rotation = cam.transform.rotation; // 카메라와 같은 회전을 써서 글자가 항상 정면으로 보입니다.
    }
}