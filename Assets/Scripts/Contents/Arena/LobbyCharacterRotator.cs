// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine;              // 유니티의 기본 도구입니다.
using UnityEngine.EventSystems; // UI 버튼·팝업 위를 터치했을 때 캐릭터 회전을 막기 위해 사용합니다.
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;  // Unity Input System (마우스·터치 통합 포인터) 도구입니다.
#endif

// [27단계] 로비 중앙 원형 단상 위의 장착 캐릭터를 터치/마우스 드래그로 360도 회전시키는 컴포넌트입니다.
// 브롤스타즈 로비처럼 손가락을 뗀 뒤에도 부드러운 관성 감속으로 멈추며, 매 프레임 Zero-GC 로 동작합니다.
public class LobbyCharacterRotator : MonoBehaviour
{
    // ===== 회전 감도 및 관성 설정 =====
    [Header("드래그 회전 설정")]
    [SerializeField] private Transform targetTransform;        // 회전시킬 대상 캐릭터입니다. (비워 두면 자기 자신을 회전합니다)
    [SerializeField] private float dragSensitivity = 0.42f;    // 가로 드래그 1px 당 회전 각도(도)입니다.
    [SerializeField] private float maxAngularSpeed = 540f;     // 관성 회전 최대 각속도(도/초)입니다.
    [SerializeField] private float inertiaDamping = 6.5f;      // 드래그 종료 후 관성이 멈추는 감속 속도입니다.
    [SerializeField] private float stopSpeedThreshold = 2.0f;  // 이 속도 이하가 되면 관성 회전을 완전히 정지합니다.

    // ===== 내부 상태 변수 =====
    private bool isDragging = false;
    private bool inputBlocked = false;
    private Vector2 lastPointerPos;
    private float angularVelocity = 0f;
    private float initialYaw = 180f;

    private void Awake()
    {
        if (targetTransform == null) targetTransform = transform;
        initialYaw = targetTransform.localEulerAngles.y;
    }

    // 팝업이 열려 있거나 매칭 중일 때 외부에서 드래그 회전을 잠시 차단할 수 있습니다.
    public void SetInputBlocked(bool blocked)
    {
        inputBlocked = blocked;
        if (blocked)
        {
            isDragging = false;
        }
    }

    // [28단계] 로비 단상 앵커(showcasePivot)로 회전 대상을 연결해 캐릭터 교체 시에도 360도 각도를 유지합니다.
    public void SetTargetTransform(Transform newTarget)
    {
        if (newTarget == null) return;
        targetTransform = newTarget;
        initialYaw = targetTransform.localEulerAngles.y;
    }

    // 캐릭터 회전 각도를 로비 기본 정면 각도로 되돌립니다.
    public void ResetRotation()
    {
        isDragging = false;
        angularVelocity = 0f;
        if (targetTransform != null)
        {
            Vector3 euler = targetTransform.localEulerAngles;
            euler.y = initialYaw;
            targetTransform.localEulerAngles = euler;
        }
    }

    private void Update()
    {
        if (targetTransform == null) return;

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0.0001f) return;

        if (!inputBlocked)
        {
            bool pressedThisFrame;
            bool isHeld;
            bool releasedThisFrame;
            Vector2 pointerPos;
            int pointerId;

            if (TryReadPointerState(out pressedThisFrame, out isHeld, out releasedThisFrame, out pointerPos, out pointerId))
            {
                if (pressedThisFrame)
                {
                    // UI 버튼·패널·팝업 위를 눌렀을 때는 캐릭터 드래그를 시작하지 않습니다.
                    if (!IsPointerOverUI(pointerId))
                    {
                        isDragging = true;
                        lastPointerPos = pointerPos;
                        angularVelocity = 0f;
                    }
                }
                else if (isDragging && isHeld)
                {
                    float deltaX = pointerPos.x - lastPointerPos.x;
                    lastPointerPos = pointerPos;

                    // 오른쪽으로 드래그하면 캐릭터가 반시계(-Y)로 돌아 손가락을 자연스럽게 따라옵니다.
                    float deltaYaw = -deltaX * dragSensitivity;
                    targetTransform.Rotate(Vector3.up, deltaYaw, Space.World);
                    angularVelocity = Mathf.Clamp(deltaYaw / dt, -maxAngularSpeed, maxAngularSpeed);
                }

                if (releasedThisFrame || !isHeld)
                {
                    isDragging = false;
                }
            }
            else
            {
                isDragging = false;
            }
        }

        // 드래그를 놓은 뒤 관성 감속 회전 적용
        if (!isDragging && Mathf.Abs(angularVelocity) > 0.01f)
        {
            targetTransform.Rotate(Vector3.up, angularVelocity * dt, Space.World);
            angularVelocity = Mathf.Lerp(angularVelocity, 0f, 1f - Mathf.Exp(-inertiaDamping * dt));
            if (Mathf.Abs(angularVelocity) < stopSpeedThreshold)
            {
                angularVelocity = 0f;
            }
        }
    }

    // Unity Input System (터치/마우스)을 우선 사용하고, 레거시 설정 환경도 안전하게 지원합니다.
    private static bool TryReadPointerState(out bool pressed, out bool held, out bool released, out Vector2 pos, out int pointerId)
    {
        pressed = false;
        held = false;
        released = false;
        pos = Vector2.zero;
        pointerId = -1;

#if ENABLE_INPUT_SYSTEM
        // 1) 모바일 터치스크린 우선 처리
        Touchscreen ts = Touchscreen.current;
        if (ts != null)
        {
            var touch = ts.primaryTouch;
            if (touch.press.wasPressedThisFrame || touch.press.isPressed || touch.press.wasReleasedThisFrame)
            {
                pressed = touch.press.wasPressedThisFrame;
                held = touch.press.isPressed;
                released = touch.press.wasReleasedThisFrame;
                pos = touch.position.ReadValue();
                pointerId = touch.touchId.ReadValue();
                return true;
            }
        }

        // 2) PC/에디터 마우스 좌클릭 드래그 처리
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            pressed = mouse.leftButton.wasPressedThisFrame;
            held = mouse.leftButton.isPressed;
            released = mouse.leftButton.wasReleasedThisFrame;
            pos = mouse.position.ReadValue();
            pointerId = -1;
            return pressed || held || released;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.touchCount > 0)
        {
            UnityEngine.Touch t = Input.GetTouch(0);
            pressed = t.phase == UnityEngine.TouchPhase.Began;
            held = t.phase == UnityEngine.TouchPhase.Moved || t.phase == UnityEngine.TouchPhase.Stationary;
            released = t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled;
            pos = t.position;
            pointerId = t.fingerId;
            return true;
        }
        if (Input.GetMouseButtonDown(0) || Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
        {
            pressed = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
            released = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
            pointerId = -1;
            return true;
        }
#endif
        return false;
    }

    private static bool IsPointerOverUI(int pointerId)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        if (pointerId >= 0) return es.IsPointerOverGameObject(pointerId);
        return es.IsPointerOverGameObject();
    }
}
