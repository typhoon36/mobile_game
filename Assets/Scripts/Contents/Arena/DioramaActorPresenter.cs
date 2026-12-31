// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine; // 유니티의 기본 도구입니다.

// 타이틀/로비 3D SF 디오라마에 배치된 캐릭터·보스·드론·아이템의 대기 연출을 담당하는 경량 스크립트입니다.
// 인게임용 PlayerVisualController 와 분리되어 발밑 링이나 서버 이동 연산과 충돌하지 않습니다.
public class DioramaActorPresenter : MonoBehaviour
{
    // ===== 회전 / 부유 연출 설정 =====
    [Header("회전 / 부유 연출")]
    [SerializeField] private bool enableTurntable = false;      // 켜면 제자리에서 천천히 회전합니다. (아이템/턴테이블용)
    [SerializeField] private float turntableSpeed = 18f;        // 초당 회전 각도(도)입니다.
    [SerializeField] private bool enableHoverBob = false;       // 켜면 위아래로 부드럽게 떠다닙니다. (드론/보석용)
    [SerializeField] private float hoverAmplitude = 0.18f;      // 상하 부유 폭(m)입니다.
    [SerializeField] private float hoverSpeed = 2.0f;           // 상하 부유 속도입니다.
    [SerializeField] private float hoverPhaseOffset = 0f;       // 여러 액터가 어긋나게 움직이도록 하는 위상 오프셋입니다.

    // ===== Animator 대기 / 포즈 연출 설정 =====
    [Header("Animator 연출 (파라미터가 없으면 안전하게 무시됩니다)")]
    [SerializeField] private bool disableRootMotion = true;     // 애니메이션이 디오라마 위치를 밀지 못하게 막습니다.
    [SerializeField] private bool playPeriodicEmote = false;    // 켜면 일정 간격으로 공격/준비 포즈를 1회 재생합니다.
    [SerializeField] private string emoteTriggerParam = "Attack"; // 주기적으로 발동할 Animator Trigger 이름입니다.
    [SerializeField] private float emoteIntervalMin = 5.5f;     // 포즈 재생 최소 간격(초)입니다.
    [SerializeField] private float emoteIntervalMax = 9.0f;     // 포즈 재생 최대 간격(초)입니다.

    [Header("군집 영웅 위상·템포 분산 (26단계)")]
    [SerializeField, Range(0f, 1f)] private float animStartNormalizedTime = 0f; // 여러 영웅이 동시에 똑같이 흔들리지 않도록 시작 위상을 분산합니다.
    [SerializeField] private float animSpeedScale = 1.0f;       // 영웅별 미세한 호흡·동작 템포 차이입니다. (예: 0.94 ~ 1.08)
    [SerializeField] private float firstEmoteDelayMin = 2.0f;   // 씬 진입 후 첫 포즈까지의 최소 대기 시간(초)입니다.
    [SerializeField] private float firstEmoteDelayMax = 5.5f;   // 씬 진입 후 첫 포즈까지의 최대 대기 시간(초)입니다.

    // ===== 내부 변수 =====
    private Vector3 initialLocalPos;                            // 시작 시 로컬 위치입니다. (부유 기준점)
    private Animator animator;                                  // 자식에서 찾은 Animator 입니다.
    private bool hasEmoteTrigger = false;                       // 컨트롤러에 해당 Trigger 파라미터가 존재하는지 여부입니다.
    private float nextEmoteTime = 0f;                           // 다음 포즈를 재생할 시각입니다.

    // ===== Awake: 초기 위치와 Animator 를 안전하게 캐싱합니다 =====
    private void Awake()
    {
        initialLocalPos = transform.localPosition;

        // 디오라마 액터에 인게임용 PlayerVisualController 가 붙어 있다면 비활성화해 발밑 링 생성을 막습니다.
        PlayerVisualController ingameVisual = GetComponent<PlayerVisualController>();
        if (ingameVisual != null)
        {
            ingameVisual.enabled = false;
        }

        // 물리/충돌이 필요 없는 디오라마이므로 Rigidbody 가 있다면 운동학(Kinematic)으로 고정합니다.
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (disableRootMotion) animator.applyRootMotion = false;
            animator.speed = Mathf.Clamp(animSpeedScale, 0.5f, 1.8f);
            CacheEmoteParameter();
        }

        ScheduleFirstEmote();
    }

    // ===== Start: 첫 프레임에 애니메이션 시작 위상을 영웅마다 다르게 분산합니다 =====
    private void Start()
    {
        if (animator != null && animator.runtimeAnimatorController != null && animStartNormalizedTime > 0.001f)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            animator.Play(state.shortNameHash, 0, Mathf.Repeat(animStartNormalizedTime, 1f));
        }
    }

    // ===== Update: 부유·회전·간헐 포즈 연출을 처리합니다 =====
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;                      // 타임스케일과 무관하게 일정하게 연출합니다.
        if (dt <= 0f) return;

        if (enableTurntable)
        {
            transform.Rotate(Vector3.up, turntableSpeed * dt, Space.Self);
        }

        if (enableHoverBob)
        {
            float offsetY = Mathf.Sin(Time.unscaledTime * hoverSpeed + hoverPhaseOffset) * hoverAmplitude;
            transform.localPosition = new Vector3(initialLocalPos.x, initialLocalPos.y + offsetY, initialLocalPos.z);
        }

        if (playPeriodicEmote && hasEmoteTrigger && animator != null && animator.isActiveAndEnabled)
        {
            if (Time.unscaledTime >= nextEmoteTime)
            {
                animator.SetTrigger(emoteTriggerParam);
                ScheduleNextEmote();
            }
        }
    }

    // ===== Animator 컨트롤러에 Trigger 파라미터가 실제로 있는지 검사합니다 =====
    private void CacheEmoteParameter()
    {
        hasEmoteTrigger = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (string.IsNullOrEmpty(emoteTriggerParam)) return;

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == emoteTriggerParam && parameters[i].type == AnimatorControllerParameterType.Trigger)
            {
                hasEmoteTrigger = true;
                break;
            }
        }
    }

    // ===== 씬 진입 후 첫 포즈 시각을 영웅마다 엇갈리게 예약합니다 =====
    private void ScheduleFirstEmote()
    {
        float minSec = Mathf.Max(0.5f, firstEmoteDelayMin);
        float maxSec = Mathf.Max(minSec, firstEmoteDelayMax);
        nextEmoteTime = Time.unscaledTime + Random.Range(minSec, maxSec);
    }

    // ===== 다음 포즈 재생 시각을 무작위로 예약합니다 =====
    private void ScheduleNextEmote()
    {
        float minSec = Mathf.Max(1f, emoteIntervalMin);
        float maxSec = Mathf.Max(minSec, emoteIntervalMax);
        nextEmoteTime = Time.unscaledTime + Random.Range(minSec, maxSec);
    }
}
