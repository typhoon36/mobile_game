// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using TMPro;                        // TextMeshPro (TMP_Text, TextMeshPro) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.

// [23단계 풀링 고도화] 월드(3D) 공간에서 떠오르며 서서히 투명해지는 글자입니다. (데미지, 회복, 경험치 표시용)
// 프리팹이 없어도 코드로 자동 생성하며, SimpleObjectPool 로 재사용해 전투 중 Instantiate/Destroy 및 문자열 GC 를 제거합니다.
public class FloatingText3D : MonoBehaviour
{
    // ===== Inspector 에서 조절하는 값 (프리팹으로 쓸 때) =====
    [Header("연출 값")]
    [SerializeField] private float lifetime = 1.0f;     // 글자가 살아 있는 시간(초)입니다.
    [SerializeField] private float riseSpeed = 2.5f;    // 처음 떠오르는 속도(m/초)입니다. 점점 느려집니다.
    [SerializeField] private float popScale = 1.4f;     // 나타날 때 순간적으로 커지는 배율입니다.
    [SerializeField] private TMP_Text label;            // 글자 컴포넌트입니다. (비워 두면 자식에서 찾거나 새로 만듭니다)

    // ===== 정적 풀 보관함 (씬 종속 PoolRoot 아래에서 관리, ArenaManager.Cleanup() 에서 일괄 정리) =====
    private static SimpleObjectPool<FloatingText3D> pool;
    private static GameObject poolPrefabKey;
    private static Transform poolRoot;
    private static Camera cachedMainCamera;
    private const int DefaultPrewarmCount = 20;
    private const int DefaultMaxPoolSize = 64;

    // ===== 내부 상태 변수 =====
    private float age = 0f;                             // 태어난 뒤 흐른 시간(초)입니다.
    private Color baseColor = Color.white;              // 처음 색입니다. (투명도만 바꿔 갑니다)
    private Vector3 originalScale = Vector3.one;        // 최초 생성 시 원본 스케일입니다. (재사용 시 popScale 누적 방지)
    private bool hasOriginalScale = false;              // 원본 스케일을 저장했는지 나타냅니다.
    private bool isPooled = false;                      // 풀에서 관리되는 인스턴스인지 나타냅니다.
    private bool isReleased = false;                    // 중복 반납을 막는 안전 플래그입니다.

    // ===== 아레나 진입 시 플로팅 텍스트 풀을 사전 워밍업합니다 =====
    public static void PrewarmPool(GameObject prefab, int prewarmCount = DefaultPrewarmCount, int maxSize = DefaultMaxPoolSize)
    {
        EnsurePool(prefab, maxSize);
        if (pool != null) pool.Prewarm(prewarmCount);
    }

    // ===== 씬 이탈 시 풀과 모든 활성/비활성 플로팅 텍스트를 누수 없이 정리합니다 =====
    public static void ClearPool()
    {
        if (pool != null)
        {
            pool.Clear();
            pool = null;
        }
        poolPrefabKey = null;
        cachedMainCamera = null;
        if (poolRoot != null)
        {
            Destroy(poolRoot.gameObject);
            poolRoot = null;
        }
    }

    // ===== 기존 호환 정적 도우미: 일반 문자열 표시 =====
    public static FloatingText3D Spawn(GameObject prefab, Vector3 pos, string text, Color color, float size)
    {
        FloatingText3D ft = Acquire(prefab, pos);
        if (ft == null) return null;
        ft.InitVisual(color, size);
        if (ft.label != null) ft.label.text = text;
        return ft;
    }

    // ===== [23단계 Zero-GC] 데미지(-25) / 회복(+15) 정수를 문자열 결합 없이 TMP_Text.SetText 로 직접 표시합니다 =====
    public static FloatingText3D SpawnSignedInt(GameObject prefab, Vector3 pos, int amount, bool isNegative, Color color, float size)
    {
        FloatingText3D ft = Acquire(prefab, pos);
        if (ft == null) return null;
        ft.InitVisual(color, size);
        if (ft.label != null)
        {
            ft.label.SetText(isNegative ? "-{0:0}" : "+{0:0}", (float)amount);
        }
        return ft;
    }

    // ===== [23단계 Zero-GC] 경험치(+30 EXP)를 문자열 결합 없이 TMP_Text.SetText 로 직접 표시합니다 =====
    public static FloatingText3D SpawnExp(GameObject prefab, Vector3 pos, int gain, Color color, float size)
    {
        FloatingText3D ft = Acquire(prefab, pos);
        if (ft == null) return null;
        ft.InitVisual(color, size);
        if (ft.label != null)
        {
            ft.label.SetText("+{0:0} EXP", (float)gain);
        }
        return ft;
    }

    // ===== 풀 초기화 및 꺼내기 =====
    private static void EnsurePool(GameObject prefab, int maxSize)
    {
        if (pool != null && poolRoot != null && poolPrefabKey == prefab) return;

        // 프리팹이 바뀌었거나 씬 언로드로 PoolRoot 가 사라졌다면 깨끗하게 다시 만듭니다.
        ClearPool();
        poolPrefabKey = prefab;

        GameObject rootGo = new GameObject("FloatingTextPoolRoot");
        poolRoot = rootGo.transform;

        pool = new SimpleObjectPool<FloatingText3D>(
            createFunc: () => CreateInstance(poolPrefabKey),
            destroyFunc: DestroyInstance,
            maxCapacity: maxSize,
            initialCapacity: DefaultPrewarmCount
        );
    }

    private static FloatingText3D Acquire(GameObject prefab, Vector3 pos)
    {
        EnsurePool(prefab, DefaultMaxPoolSize);
        FloatingText3D ft = pool.Get();
        if (ft == null) return null;

        ft.isReleased = false;
        ft.transform.SetPositionAndRotation(pos, Quaternion.identity);
        ft.transform.localScale = ft.originalScale;
        ft.gameObject.SetActive(true);
        return ft;
    }

    private static FloatingText3D CreateInstance(GameObject prefab)
    {
        GameObject go;
        if (prefab != null)
        {
            go = Instantiate(prefab, poolRoot);
        }
        else
        {
            go = new GameObject("FloatingText3D");
            if (poolRoot != null) go.transform.SetParent(poolRoot, false);
            TextMeshPro created = go.AddComponent<TextMeshPro>(); // 3D 공간용 TMP 글자를 붙입니다.
            created.alignment = TextAlignmentOptions.Center;      // 가운데 정렬입니다.
            created.fontStyle = FontStyles.Bold;                  // 굵게 합니다.
            created.rectTransform.sizeDelta = new Vector2(12f, 3f); // 글자가 줄바꿈되지 않도록 넉넉한 영역을 줍니다.
            created.raycastTarget = false;                        // 클릭을 막지 않게 합니다.
            if (TMP_Settings.defaultFontAsset != null) created.font = TMP_Settings.defaultFontAsset; // 프로젝트 기본(한글) 폰트를 씁니다.
        }

        FloatingText3D ft = go.GetComponent<FloatingText3D>();
        if (ft == null) ft = go.AddComponent<FloatingText3D>();
        if (ft.label == null) ft.label = go.GetComponentInChildren<TMP_Text>(true);
        ft.originalScale = go.transform.localScale;
        ft.hasOriginalScale = true;
        ft.isPooled = true;
        ft.isReleased = true;
        go.SetActive(false); // 풀 대기 상태는 비활성으로 시작합니다.
        return ft;
    }

    private static void DestroyInstance(FloatingText3D ft)
    {
        if (ft != null && ft.gameObject != null)
        {
            Destroy(ft.gameObject);
        }
    }

    // ===== 재사용 시 색·알파·스케일·수명을 완전히 초기화합니다 =====
    private void InitVisual(Color color, float size)
    {
        if (!hasOriginalScale)
        {
            originalScale = transform.localScale;
            hasOriginalScale = true;
        }
        if (label == null) label = GetComponentInChildren<TMP_Text>(true);

        baseColor = color;
        age = 0f;
        transform.localScale = originalScale * popScale; // 재사용 시에도 원본 스케일 기준으로 팝 연출을 시작합니다.

        if (label != null)
        {
            label.color = color;  // 이전 사용 때 0 으로 줄었던 알파값을 완전히 복구합니다.
            label.fontSize = size;
        }
        FaceCamera();
    }

    // ===== Update: 떠오르고, 투명해지고, 수명 만료 시 Destroy 대신 풀로 반납합니다 (GC 0) =====
    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        float life = lifetime > 0.01f ? lifetime : 0.01f;
        float t = Mathf.Clamp01(age / life);
        if (t >= 1f)
        {
            ReturnToPool();
            return;
        }

        transform.position += Vector3.up * (riseSpeed * (1f - t) * dt); // 위로 떠오르되 점점 느려집니다.
        float pop = Mathf.Lerp(popScale, 1f, Mathf.Clamp01(age * 8f));  // 나타나는 순간 커졌다가 빠르게 원래 크기로 돌아옵니다.
        transform.localScale = originalScale * pop;

        if (label != null)
        {
            Color c = baseColor;
            c.a = baseColor.a * (1f - t * t); // 뒤로 갈수록 빠르게 투명해집니다.
            label.color = c;
        }
        FaceCamera();
    }

    // 사용 완료 시 상태를 깨끗이 초기화하고 풀로 반납합니다.
    private void ReturnToPool()
    {
        if (!isPooled || pool == null)
        {
            Destroy(gameObject);
            return;
        }
        if (isReleased) return;
        isReleased = true;

        age = 0f;
        transform.localScale = originalScale;
        if (label != null) label.color = baseColor;
        gameObject.SetActive(false);
        pool.Release(this);
    }

    // ===== 빌보드: 캐싱된 메인 카메라와 같은 방향을 봅니다 (매 프레임 Camera.main 태그 탐색 제거) =====
    private void FaceCamera()
    {
        if (cachedMainCamera == null || !cachedMainCamera.isActiveAndEnabled)
        {
            cachedMainCamera = Camera.main;
        }
        if (cachedMainCamera != null)
        {
            transform.rotation = cachedMainCamera.transform.rotation;
        }
    }
}
