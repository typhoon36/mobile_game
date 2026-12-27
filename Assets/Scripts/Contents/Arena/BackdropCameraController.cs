// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine; // 유니티의 기본 도구입니다.

// 타이틀/로비 씬의 3D SF 디오라마를 비추는 시네마틱 배경 카메라 컨트롤러입니다.
// Orbit(공전) 모드와 PanAndSway(부드러운 좌우 패닝 + 미세 부유) 모드를 지원합니다.
public class BackdropCameraController : MonoBehaviour
{
    // 카메라 움직임 방식입니다.
    public enum CameraMotionMode
    {
        PanAndSway, // 기준 위치를 중심으로 좌우로 천천히 패닝하며 미세하게 호흡하는 연출입니다.
        Orbit       // lookTarget 주위를 지정 반경으로 천천히 공전하는 연출입니다.
    }

    // ===== 카메라 타겟 / 모드 설정 =====
    [Header("타겟 및 연출 모드")]
    [SerializeField] private Transform lookTarget;                         // 카메라가 바라볼 중심 타겟입니다. (비어 있으면 lookPoint 사용)
    [SerializeField] private Vector3 lookPoint = new Vector3(0f, 1.4f, 0f); // lookTarget 이 없을 때 바라볼 월드 좌표입니다.
    [SerializeField] private Vector3 lookOffset = new Vector3(0f, 1.2f, 0f); // lookTarget 기준 시선 높이 오프셋입니다.
    [SerializeField] private CameraMotionMode motionMode = CameraMotionMode.PanAndSway; // 카메라 연출 방식입니다.

    // ===== PanAndSway 모드 설정 =====
    [Header("패닝 연출 (PanAndSway)")]
    [SerializeField] private Vector3 basePosition = new Vector3(0f, 3.2f, -8.5f); // 카메라의 기준 시작 위치입니다.
    [SerializeField] private float panHorizontalAmplitude = 1.6f;          // 좌우 패닝 폭(m)입니다.
    [SerializeField] private float panVerticalAmplitude = 0.25f;           // 상하 미세 부유 폭(m)입니다.
    [SerializeField] private float panSpeed = 0.22f;                       // 패닝 주기 속도입니다. (작을수록 느리고 묵직함)

    // ===== Orbit 모드 설정 =====
    [Header("공전 연출 (Orbit)")]
    [SerializeField] private float orbitRadius = 9.5f;                     // 중심으로부터의 공전 반경(m)입니다.
    [SerializeField] private float orbitHeight = 3.4f;                     // 공전 카메라의 기본 높이(m)입니다.
    [SerializeField] private float orbitDegreesPerSecond = 6.5f;           // 초당 공전 각도(도)입니다.
    [SerializeField] private float orbitStartAngle = -18f;                 // 시작 공전 각도(도)입니다.
    [SerializeField] private float orbitHeightBobAmplitude = 0.2f;         // 공전 중 높이 미세 호흡 폭(m)입니다.
    [SerializeField] private float orbitHeightBobSpeed = 0.45f;            // 공전 중 높이 호흡 속도입니다.

    // ===== 매칭 포커스 줌인 연출 (로비 연동용) =====
    [Header("매칭 대기 포커스 연출")]
    [SerializeField] private float focusZoomDistance = 1.4f;               // 포커스 활성화 시 타겟 쪽으로 다가가는 거리(m)입니다.
    [SerializeField] private float focusSpeedMultiplier = 1.6f;            // 포커스 활성화 시 카메라 이동 속도 배율입니다.
    [SerializeField] private float smoothLerpSpeed = 4.5f;                 // 카메라 위치/회전 보간 부드러움입니다.

    // ===== 외부 읽기 전용 프로퍼티 =====
    public bool IsFocusBoostActive { get; private set; }                   // 현재 매칭 포커스 연출이 켜져 있는지 나타냅니다.

    // ===== 내부 상태 변수 =====
    private float motionTime = 0f;                                         // 누적 연출 시간입니다.
    private float currentZoom = 0f;                                        // 현재 보간된 줌인 거리(m)입니다.
    private bool initialized = false;                                      // 첫 프레임 스냅 완료 여부입니다.

    // ===== Start: 첫 프레임에 카메라를 목표 위치로 즉시 배치합니다 =====
    private void Start()
    {
        ApplyCameraPose(0f, true);                                         // 시작할 때 카메라가 튀지 않도록 즉시 위치를 잡습니다.
        initialized = true;
    }

    // ===== LateUpdate: 매 프레임 부드럽게 카메라를 이동·회전합니다 =====
    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;                                 // 타임스케일과 무관하게 부드럽게 동작합니다.
        if (dt <= 0f) return;
        ApplyCameraPose(dt, !initialized);
        initialized = true;
    }

    // ===== 외부 연동 API: 로비에서 매칭 대기 중일 때 포커스 줌인을 켜고 끕니다 =====
    public void SetFocusBoost(bool active)
    {
        IsFocusBoostActive = active;
    }

    // ===== 외부 설정 도우미 (에디터 셋업 툴이나 런타임 초기화에서 사용) =====
    public void ConfigurePanAndSway(Vector3 camPos, Vector3 targetPos, float horizAmp, float vertAmp, float speed)
    {
        motionMode = CameraMotionMode.PanAndSway;
        basePosition = camPos;
        lookPoint = targetPos;
        panHorizontalAmplitude = horizAmp;
        panVerticalAmplitude = vertAmp;
        panSpeed = speed;
    }

    public void ConfigureOrbit(Vector3 targetPos, float radius, float height, float degPerSec, float startAngle)
    {
        motionMode = CameraMotionMode.Orbit;
        lookPoint = targetPos;
        orbitRadius = radius;
        orbitHeight = height;
        orbitDegreesPerSecond = degPerSec;
        orbitStartAngle = startAngle;
    }

    // ===== 내부: 현재 모드와 시간에 맞춰 카메라 위치와 시선을 계산합니다 =====
    private void ApplyCameraPose(float dt, bool snap)
    {
        float speedMult = IsFocusBoostActive ? focusSpeedMultiplier : 1f;  // 매칭 포커스 시 속도를 약간 올립니다.
        motionTime += dt * speedMult;

        float targetZoom = IsFocusBoostActive ? focusZoomDistance : 0f;    // 목표 줌인 거리입니다.
        float lerpT = snap ? 1f : 1f - Mathf.Exp(-smoothLerpSpeed * dt);   // 프레임레이트에 독립적인 보간 계수입니다.
        currentZoom = Mathf.Lerp(currentZoom, targetZoom, lerpT);

        // 카메라가 바라볼 최종 월드 좌표를 구합니다.
        Vector3 focus = lookTarget != null ? (lookTarget.position + lookOffset) : lookPoint;
        Vector3 desiredPos;

        if (motionMode == CameraMotionMode.Orbit)
        {
            // 중심점 주위를 원형으로 천천히 공전합니다.
            float angleRad = (orbitStartAngle + motionTime * orbitDegreesPerSecond) * Mathf.Deg2Rad;
            float bobY = Mathf.Sin(motionTime * orbitHeightBobSpeed) * orbitHeightBobAmplitude;
            float r = Mathf.Max(1.5f, orbitRadius - currentZoom);
            desiredPos = new Vector3(
                focus.x + Mathf.Sin(angleRad) * r,
                focus.y + orbitHeight + bobY,
                focus.z - Mathf.Cos(angleRad) * r
            );
        }
        else
        {
            // 기준 위치를 중심으로 좌우 사인파 패닝 + 미세 상하 호흡을 적용합니다.
            float swayX = Mathf.Sin(motionTime * panSpeed * Mathf.PI * 2f) * panHorizontalAmplitude;
            float swayY = Mathf.Sin(motionTime * panSpeed * Mathf.PI * 1.3f + 0.7f) * panVerticalAmplitude;
            Vector3 offsetPos = basePosition + new Vector3(swayX, swayY, 0f);

            // 포커스 줌인 시 타겟 방향으로 currentZoom 만큼 전진합니다.
            Vector3 toFocus = focus - offsetPos;
            float dist = toFocus.magnitude;
            if (dist > 1.5f && currentZoom > 0.001f)
            {
                offsetPos += (toFocus / dist) * Mathf.Min(currentZoom, dist - 1.5f);
            }
            desiredPos = offsetPos;
        }

        // 위치와 회전을 부드럽게 적용합니다.
        if (snap)
        {
            transform.position = desiredPos;
            Vector3 dir = focus - desiredPos;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }
        else
        {
            transform.position = Vector3.Lerp(transform.position, desiredPos, lerpT);
            Vector3 dir = focus - transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, lerpT);
            }
        }
    }
}
