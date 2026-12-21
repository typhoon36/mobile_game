// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems;     // 터치/클릭 이벤트(IPointerDownHandler 등) 도구입니다.

// 가상 조이스틱 한 개를 담당하는 스크립트입니다. "터치 구역(TouchZone)" 오브젝트에 붙입니다.
// 이동 스틱(Move)과 공격 스틱(Aim) 두 개를 같은 스크립트로 만들고, Stick Type 으로 구분합니다.
public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    // ===== 스틱 종류입니다 =====
    public enum StickType
    {
        Move, // 왼쪽 아래 이동 스틱입니다.
        Aim   // 오른쪽 아래 공격/조준 스틱입니다.
    }

    // ===== 다른 스크립트(NetworkManager)가 찾아 쓰는 "현재 켜져 있는 스틱" 등록처입니다 =====
    public static VirtualJoystick MoveStick { get; private set; } // 현재 활성화된 이동 스틱입니다. (없으면 null)
    public static VirtualJoystick AimStick { get; private set; }  // 현재 활성화된 공격 스틱입니다. (없으면 null)

    // ===== Inspector 에서 연결/조절하는 값 =====
    [Header("종류")]
    [SerializeField] private StickType stickType = StickType.Move; // 이 스틱이 이동용인지 공격용인지 정합니다.

    [Header("화면 요소")]
    [SerializeField] private RectTransform touchZone;  // 터치를 받는 투명한 영역입니다. (비우면 이 오브젝트 자신을 씁니다)
    [SerializeField] private RectTransform background; // 스틱의 둥근 바탕(Base)입니다. 반드시 TouchZone 의 자식이어야 합니다.
    [SerializeField] private RectTransform handle;     // 손가락을 따라 움직이는 작은 동그라미(Handle)입니다. Background 의 자식입니다.

    [Header("조절 값 (캔버스 단위, 1920x1080 기준)")]
    [SerializeField] private float handleRange = 110f;   // 핸들이 바탕 중심에서 최대로 움직이는 거리입니다.
    [SerializeField] private float deadZone = 0.12f;     // 이 비율(0~1)보다 작게 밀면 입력이 없는 것으로 봅니다. (손떨림 방지)
    [SerializeField] private float dragThreshold = 0.4f; // 공격 스틱을 이 비율 이상 밀어야 "드래그(수동 조준)"로 봅니다.
    [SerializeField] private bool floating = true;       // 켜면 터치한 자리에 바탕이 나타납니다. 끄면 고정 위치입니다.

    // ===== 내부 변수 =====
    private RectTransform zone;                          // 실제로 쓰는 터치 구역입니다.
    private Vector3 homeLocalPos;                        // 바탕의 원래(대기) 위치입니다.
    private bool isPressed = false;                      // 지금 손가락/마우스가 눌려 있는지 나타냅니다.
    private int activePointerId = int.MinValue;          // 이 스틱을 쥐고 있는 손가락 번호입니다. (다른 손가락은 무시합니다)
    private Vector2 rawOffset = Vector2.zero;            // 바탕 중심에서 손가락까지의 방향과 세기입니다. (길이 0~1)
    private bool everDragged = false;                    // 이번 누름 동안 한 번이라도 드래그 기준을 넘었는지 나타냅니다.
    private bool tapPending = false;                     // "드래그 없는 짧은 탭"이 끝났고 아직 공격으로 처리되지 않았는지 나타냅니다.

    // ===== 공개 프로퍼티들 (NetworkManager 가 읽습니다) =====
    public bool IsPressed { get { return isPressed; } }  // 지금 눌려 있는지입니다.

    // 이동 스틱용 방향입니다. 데드존을 적용하고, 밀수록 길이가 1 에 가까워집니다. (길이 0~1)
    public Vector2 Direction
    {
        get
        {
            if (!isPressed) return Vector2.zero;          // 안 눌렀다면 입력이 없습니다.
            float m = rawOffset.magnitude;                // 얼마나 밀었는지입니다.
            if (m < deadZone) return Vector2.zero;        // 데드존 안이면 입력이 없습니다.
            float scaled = Mathf.InverseLerp(deadZone, 1f, m); // 데드존을 뺀 나머지 구간을 0~1 로 늘립니다.
            return rawOffset.normalized * scaled;         // 방향 × 세기입니다.
        }
    }

    // 공격 스틱용 조준 방향입니다. 길이가 항상 1 입니다. (누르지 않았거나 중심이면 0)
    public Vector2 AimDirection
    {
        get
        {
            if (!isPressed || rawOffset.sqrMagnitude < 0.0001f) return Vector2.zero; // 입력이 없으면 0 입니다.
            return rawOffset.normalized;                                             // 길이 1 의 방향입니다.
        }
    }

    // 지금 "드래그(수동 조준) 중"인지 나타냅니다. (눌려 있고, 기준 이상 밀었을 때)
    public bool IsDragging { get { return isPressed && rawOffset.magnitude >= dragThreshold; } }

    // 처리되지 않은 "짧은 탭"이 있는지 나타냅니다. (공격 스틱을 드래그 없이 눌렀다 뗀 경우)
    public bool HasPendingTap { get { return tapPending; } }

    // 탭을 공격으로 처리한 뒤 호출해서 표시를 지웁니다.
    public void ClearTap() { tapPending = false; }

    // ===== Awake: 처음 한 번 준비합니다 =====
    private void Awake()
    {
        zone = touchZone != null ? touchZone : (RectTransform)transform; // 터치 구역을 정합니다.
        if (background != null) homeLocalPos = background.localPosition;  // 바탕의 원래 위치를 기억합니다.
    }

    // ===== OnEnable / OnDisable: 켜질 때 등록하고, 꺼질 때 등록을 지웁니다 =====
    private void OnEnable()
    {
        if (stickType == StickType.Move) MoveStick = this; // 이동 스틱으로 등록합니다.
        else AimStick = this;                              // 공격 스틱으로 등록합니다.
    }

    private void OnDisable()
    {
        if (MoveStick == this) MoveStick = null; // 내가 등록돼 있었다면 지웁니다.
        if (AimStick == this) AimStick = null;   // 내가 등록돼 있었다면 지웁니다.
        ResetStick();                            // 눌림 상태를 모두 초기화합니다.
        tapPending = false;                      // 남은 탭 표시도 지웁니다.
    }

    // ===== 손가락이 닿았을 때 =====
    public void OnPointerDown(PointerEventData eventData)
    {
        if (isPressed) return;                    // 이미 다른 손가락이 쥐고 있다면 무시합니다.
        isPressed = true;                         // 눌렸다고 표시합니다.
        activePointerId = eventData.pointerId;    // 이 손가락을 기억합니다.
        everDragged = false;                      // 드래그 기록을 처음으로 되돌립니다.
        rawOffset = Vector2.zero;                 // 입력을 0 에서 시작합니다.

        // 떠다니는 방식이면 터치한 자리로 바탕을 옮깁니다.
        if (floating && background != null)
        {
            Vector2 local;                        // 터치 구역 안의 좌표입니다.
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, eventData.position, eventData.pressEventCamera, out local))
            {
                Rect r = zone.rect;                                              // 터치 구역의 사각형입니다.
                float mx = Mathf.Max(0f, r.width * 0.5f - handleRange);          // 바탕이 구역 밖으로 나가지 않게 가로 여유를 구합니다.
                float my = Mathf.Max(0f, r.height * 0.5f - handleRange);         // 세로 여유입니다.
                local.x = Mathf.Clamp(local.x, r.center.x - mx, r.center.x + mx); // 가로 범위 안으로 가둡니다.
                local.y = Mathf.Clamp(local.y, r.center.y - my, r.center.y + my); // 세로 범위 안으로 가둡니다.
                background.localPosition = new Vector3(local.x, local.y, 0f);     // 바탕을 그 자리로 옮깁니다.
            }
        }
        UpdateOffset(eventData);                  // 손가락 위치로 입력을 계산합니다.
    }

    // ===== 손가락을 끌 때 =====
    public void OnDrag(PointerEventData eventData)
    {
        if (!isPressed || eventData.pointerId != activePointerId) return; // 내 손가락이 아니면 무시합니다.
        UpdateOffset(eventData);                                          // 입력을 다시 계산합니다.
    }

    // ===== 손가락을 뗐을 때 =====
    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isPressed || eventData.pointerId != activePointerId) return; // 내 손가락이 아니면 무시합니다.
        if (stickType == StickType.Aim && !everDragged)                   // 공격 스틱을 드래그 없이 눌렀다 뗐다면
        {
            tapPending = true;                                            // "짧은 탭"으로 기록합니다. (NetworkManager 가 오토에임 1발로 처리합니다)
        }
        ResetStick();                                                     // 스틱을 원래 상태로 돌립니다.
    }

    // ===== 손가락 위치로 입력(rawOffset)과 핸들 위치를 계산합니다 =====
    private void UpdateOffset(PointerEventData eventData)
    {
        if (background == null) return;                                   // 바탕이 없으면 계산할 수 없습니다.
        Vector2 local;                                                    // 바탕 안의 좌표입니다.
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, eventData.position, eventData.pressEventCamera, out local))
        {
            return;                                                       // 좌표를 구하지 못하면 끝냅니다.
        }
        Vector2 offset = local - background.rect.center;                  // 바탕 중심에서 손가락까지의 거리입니다. (중심 기준)
        rawOffset = Vector2.ClampMagnitude(offset / Mathf.Max(1f, handleRange), 1f); // 길이를 0~1 로 맞춥니다.
        if (rawOffset.magnitude >= dragThreshold) everDragged = true;     // 기준 이상 밀었다면 "드래그했다"고 기록합니다.
        if (handle != null) handle.anchoredPosition = rawOffset * handleRange; // 핸들을 손가락 쪽으로 옮깁니다.
    }

    // ===== 스틱을 눌리지 않은 상태로 되돌립니다 =====
    private void ResetStick()
    {
        isPressed = false;                                // 눌림을 끕니다.
        activePointerId = int.MinValue;                   // 쥔 손가락 기록을 지웁니다.
        rawOffset = Vector2.zero;                         // 입력을 0 으로 만듭니다.
        if (handle != null) handle.anchoredPosition = Vector2.zero;   // 핸들을 중앙으로 돌립니다.
        if (background != null) background.localPosition = homeLocalPos; // 바탕을 원래 자리로 돌립니다.
    }
}