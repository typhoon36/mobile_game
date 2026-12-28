// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System.Collections.Generic;   // Dictionary(사전) 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.

// 캐릭터/몬스터의 "겉모습"을 담당합니다. (회전, 애니메이션, 발밑 링, 사망 연출)
// 프리팹에 붙어 있지 않아도 NetworkManager 가 스폰할 때 자동으로 붙여 줍니다.
public class PlayerVisualController : MonoBehaviour
{
    // ===== Animator 파라미터 이름 (Animator Controller 에 만든 이름과 같아야 합니다) =====
    [Header("Animator 파라미터 이름 (없는 이름은 그냥 무시됩니다)")]
    [SerializeField] private string speedParam = "Speed";        // 이동 속도(Float) 입니다.
    [SerializeField] private string isMovingParam = "IsMoving";  // 움직이는 중인지(Bool) 입니다.
    [SerializeField] private string attackParam = "Attack";      // 공격 모션(Trigger) 입니다.
    [SerializeField] private string isDeadParam = "IsDead";      // 사망 상태(Bool) 입니다.

    // ===== 회전/이동 감지 값 =====
    [Header("회전 / 이동 감지")]
    [SerializeField] private float rotateSpeed = 12f;       // 방향을 돌리는 부드러움입니다. (클수록 빠름)
    [SerializeField] private float yawOffset = 0f;          // 모델의 앞이 +Z 가 아닐 때 보정하는 각도(도)입니다.
    [SerializeField] private float moveThreshold = 0.25f;   // 이 속도(m/초)보다 빠르면 "움직이는 중"으로 봅니다.
    [SerializeField] private float lookHoldSeconds = 0.3f;  // 조준 방향을 받은 뒤 그쪽을 유지하는 시간(초)입니다.
    [SerializeField] private float teleportDistance = 4f;   // 한 프레임에 이만큼 움직이면 순간이동(부활 등)으로 보고 속도 계산을 건너뜁니다.

    // ===== 공격/사망 연출 값 =====
    [Header("공격 / 사망 연출")]
    [SerializeField] private float attackAnimCooldown = 0.4f; // 공격 모션을 다시 재생할 수 있는 최소 간격(초)입니다.
    [SerializeField] private float deathHideDelay = 2.5f;     // 사망 모션이 있을 때 모델을 숨기기까지의 시간(초)입니다.

    // ===== 발밑 링 값 =====
    [Header("발밑 링")]
    [SerializeField] private float playerRingRadius = 0.75f;  // 플레이어 링 반지름(m)입니다.
    [SerializeField] private float bossRingExtra = 0.3f;      // 보스 링은 서버 반경에 이 값을 더합니다.
    [SerializeField] private float ringWidth = 0.12f;         // 링 선 굵기입니다.
    [SerializeField] private int ringSegments = 32;           // 링을 이루는 점의 수입니다.
    [SerializeField] private float ringHeight = 0.03f;        // 링이 바닥에서 떠 있는 높이(m)입니다.
    [SerializeField] private Color localRingColor = new Color(0.2f, 0.7f, 1f, 0.85f);   // 내 캐릭터 링(파랑)입니다.
    [SerializeField] private Color enemyRingColor = new Color(1f, 0.25f, 0.25f, 0.85f);  // 적 플레이어 링(빨강)입니다.
    [SerializeField] private Color bossRingColor = new Color(0.65f, 0.25f, 0.95f, 0.85f); // 보스 링(보라)입니다.

    // ===== 내부 변수 =====
    private bool isPlayer, isLocal, isBoss;     // 어떤 종류의 엔티티인지 나타냅니다.
    private float radius;                       // 서버가 알려 준 몸 반경입니다. (보스 링 크기에 씁니다)
    private Animator animator;                  // 찾아낸 Animator 입니다. (없으면 null)
    private Transform modelTransform;           // 실제로 돌릴 모델입니다. (Animator 가 달린 자식, 없으면 루트)
    private readonly Dictionary<string, AnimatorControllerParameterType> paramTypes = new Dictionary<string, AnimatorControllerParameterType>(); // 컨트롤러에 실제로 있는 파라미터 목록입니다.
    private bool paramsCached = false;          // 파라미터 목록을 만들었는지 나타냅니다.
    private Renderer[] renderers;               // 모델을 숨길 때 쓰는 그리기 도구 목록입니다.
    private bool[] rendererWasEnabled;          // 각 그리기 도구가 원래 켜져 있었는지 기억합니다.
    private bool modelHidden = false;           // 지금 모델이 숨겨져 있는지 나타냅니다.
    private GameObject ringObj;                 // 발밑 링 오브젝트입니다. (캐릭터와 별개로 따라다닙니다)
    private Vector3 lastPos;                    // 직전 프레임의 위치입니다.
    private bool hasLastPos = false;            // 직전 위치를 기록했는지 나타냅니다.
    private float speed = 0f;                   // 부드럽게 다듬은 이동 속도(m/초)입니다.
    private Vector3 lookDir = Vector3.forward;  // 외부에서 받은 조준 방향입니다.
    private float lookTimer = 0f;               // 조준 방향을 유지할 남은 시간입니다.
    private bool dead = false;                  // 사망 상태인지 나타냅니다.
    private bool syncedDead = false;            // Animator 에 마지막으로 보낸 사망 값입니다.
    private float deadTimer = 0f;               // 사망한 뒤 흐른 시간입니다.
    private float lastAttackTime = -10f;        // 마지막으로 공격 모션을 재생한 시각입니다.

    public bool IsDead { get { return dead; } } // 사망 상태를 읽을 수 있게 합니다.

    // ===== 초기화: NetworkManager 가 스폰 직후 한 번 부릅니다 =====
    public void Init(bool player, bool local, bool boss, float serverRadius)
    {
        isPlayer = player; isLocal = local; isBoss = boss; radius = serverRadius; // 종류를 기억합니다.
        animator = GetComponentInChildren<Animator>();            // 자식에서 Animator 를 찾습니다. (없으면 null)
        if (animator != null) animator.applyRootMotion = false;   // 위치는 서버가 정하므로 애니메이션이 모델을 밀지 못하게 합니다.
        modelTransform = (animator != null && animator.transform != transform) ? animator.transform : transform; // Animator 가 자식에 있으면 그 자식을 돌립니다.
        renderers = GetComponentsInChildren<Renderer>(true);      // 숨길 때 쓸 그리기 도구를 모읍니다.
        rendererWasEnabled = new bool[renderers.Length];          // 원래 상태 기록칸입니다.
        for (int i = 0; i < renderers.Length; i++) rendererWasEnabled[i] = renderers[i] != null && renderers[i].enabled; // 원래 켜져 있던 것만 기억합니다.
        CacheParameters();                                        // 컨트롤러가 있으면 파라미터 목록을 만듭니다.
        BuildRing();                                              // 필요한 종류라면 발밑 링을 만듭니다.
        lastPos = transform.position;                             // 현재 위치를 기준으로 삼습니다.
        hasLastPos = true;                                        // 기록 완료입니다.
    }

    // 회전 부드러움과 모델 앞 방향 보정값을 NetworkManager 의 설정으로 맞춥니다.
    public void SetTuning(float rotateLerp, float yawDegrees)
    {
        rotateSpeed = rotateLerp;  // 회전 속도입니다.
        yawOffset = yawDegrees;    // 앞 방향 보정입니다.
    }

    // ===== 외부 명령 =====
    // 조준/공격 방향을 알려 줍니다. 잠시 동안 이동 방향보다 우선합니다.
    public void SetLookDirection(Vector3 dir)
    {
        dir.y = 0f;                                  // 높이는 무시합니다.
        if (dir.sqrMagnitude < 0.0001f) return;      // 방향이 없으면 무시합니다.
        lookDir = dir.normalized;                    // 길이 1 로 정리해 기억합니다.
        lookTimer = lookHoldSeconds;                 // 유지 시간을 새로 채웁니다.
    }

    // 공격 모션을 재생합니다. (너무 자주 부르면 최소 간격으로 걸러집니다)
    public void TriggerAttack()
    {
        if (dead) return;                                              // 죽었으면 공격 모션이 없습니다.
        if (Time.time - lastAttackTime < attackAnimCooldown) return;   // 방금 재생했다면 건너뜁니다.
        lastAttackTime = Time.time;                                    // 재생 시각을 기록합니다.
        if (CanDriveAnimator() && HasParam(attackParam, AnimatorControllerParameterType.Trigger)) animator.SetTrigger(attackParam); // 파라미터가 있을 때만 재생합니다.
    }

    // 사망 상태를 바꿉니다. (같은 값이 반복해서 와도 안전합니다)
    public void SetDead(bool value)
    {
        if (value == dead) return;               // 바뀐 것이 없으면 끝냅니다.
        dead = value;                            // 새 상태를 기억합니다.
        deadTimer = 0f;                          // 사망 경과 시간을 0 으로 시작합니다.
        if (!dead)                               // 부활했다면
        {
            SetModelVisible(true);               // 모델을 다시 보이게 합니다.
            hasLastPos = false;                  // 부활 위치 이동이 달리기로 오인되지 않게 합니다.
            speed = 0f;                          // 속도도 0 으로 되돌립니다.
        }
        ApplyDeadParam();                        // Animator 에도 알립니다.
        UpdateRing();                            // 링을 즉시 맞춥니다.
    }

    // [21단계] 재접속·부활·강제 스냅(Hard Snap) 직후 호출해 순간이동 구간이 달리기·회전으로 오인되지 않게 기준 좌표를 즉시 리셋합니다.
    public void NotifyTeleport(Vector3 newWorldPos)
    {
        lastPos = newWorldPos;                   // 스냅된 새 좌표를 직전 위치 기준으로 즉시 갱신합니다.
        hasLastPos = true;                       // 다음 LateUpdate 에서 delta 가 0 으로 계산되게 합니다.
        speed = 0f;                              // 이전 이동 관성 속도를 0 으로 초기화합니다.
        UpdateRing();                            // 발밑 링도 스냅된 위치로 즉시 맞춥니다.
    }

    // ===== 매 프레임 (NetworkManager 가 위치를 옮긴 "뒤"에 실행됩니다) =====
    private void LateUpdate()
    {
        float dt = Time.deltaTime;                   // 이번 프레임 시간입니다.
        if (dt <= 0f) return;                        // 시간이 멈춰 있으면 계산하지 않습니다.
        if (!paramsCached) CacheParameters();        // 컨트롤러가 나중에 연결된 경우를 대비합니다.

        Vector3 pos = transform.position;            // 지금 위치입니다.
        Vector3 delta = pos - lastPos;               // 직전 프레임 대비 이동량입니다.
        delta.y = 0f;                                // 높이 변화는 무시합니다.
        if (!hasLastPos || delta.magnitude > teleportDistance) { delta = Vector3.zero; speed = 0f; } // 처음이거나 순간이동이면 속도 계산을 건너뜁니다.
        hasLastPos = true;                           // 기록했다고 표시합니다.
        lastPos = pos;                               // 이번 위치를 저장합니다.
        speed = Mathf.Lerp(speed, delta.magnitude / dt, 1f - Mathf.Exp(-12f * dt)); // 속도를 부드럽게 다듬습니다.

        ApplyDeadParam();                            // 사망 값을 Animator 와 맞춥니다.

        if (dead)                                    // 죽어 있다면
        {
            deadTimer += dt;                         // 사망 경과 시간을 셉니다.
            float wait = HasParam(isDeadParam, AnimatorControllerParameterType.Bool) && CanDriveAnimator() ? deathHideDelay : 0f; // 사망 모션이 있으면 기다렸다가, 없으면 바로 숨깁니다.
            if (!modelHidden && deadTimer >= wait) SetModelVisible(false); // 시간이 되면 모델을 숨깁니다.
            UpdateRing();                            // 링을 숨깁니다.
            return;                                  // 죽은 동안은 회전/이동 애니메이션을 하지 않습니다.
        }

        Vector3 want = Vector3.zero;                 // 바라보고 싶은 방향입니다.
        if (lookTimer > 0f) { lookTimer -= dt; want = lookDir; }   // 조준 방향이 있으면 그쪽이 우선입니다.
        else if (speed > moveThreshold && delta.sqrMagnitude > 1e-8f) want = delta.normalized; // 없으면 이동 방향을 봅니다.
        if (want.sqrMagnitude > 0.0001f)             // 돌릴 방향이 있다면
        {
            Quaternion target = Quaternion.LookRotation(want, Vector3.up) * Quaternion.Euler(0f, yawOffset, 0f); // 목표 회전입니다. (모델 앞 방향 보정 포함)
            modelTransform.rotation = Quaternion.Slerp(modelTransform.rotation, target, 1f - Mathf.Exp(-rotateSpeed * dt)); // Slerp 로 부드럽게 돌립니다.
        }

        if (CanDriveAnimator())                      // 컨트롤러가 연결되어 있을 때만
        {
            if (HasParam(speedParam, AnimatorControllerParameterType.Float)) animator.SetFloat(speedParam, speed); // 속도 값을 넣습니다.
            if (HasParam(isMovingParam, AnimatorControllerParameterType.Bool)) animator.SetBool(isMovingParam, speed > moveThreshold); // 움직임 여부를 넣습니다.
        }
        UpdateRing();                                // 링을 발밑으로 옮깁니다.
    }

    // 꺼질 때 링도 같이 숨깁니다. (몬스터가 비활성화되는 경우 등)
    private void OnDisable() { if (ringObj != null) ringObj.SetActive(false); }

    // 켜질 때 속도 계산 기준을 새로 잡습니다. (비활성 동안의 이동이 달리기로 오인되지 않게)
    private void OnEnable() { hasLastPos = false; }

    // 사라질 때 링도 함께 지웁니다.
    private void OnDestroy() { if (ringObj != null) Destroy(ringObj); }

    // ===== Animator 안전 도우미 =====
    // Animator 와 컨트롤러가 모두 연결되어 있고 켜져 있을 때만 true 입니다. (아니면 아무것도 건드리지 않아 경고가 나지 않습니다)
    private bool CanDriveAnimator()
    {
        return animator != null && animator.runtimeAnimatorController != null && animator.isActiveAndEnabled;
    }

    // 컨트롤러에 실제로 있는 파라미터(이름, 종류)를 미리 기억해 둡니다.
    private void CacheParameters()
    {
        paramTypes.Clear();                                       // 이전 목록을 비웁니다.
        paramsCached = false;                                     // 아직 만들지 못했다고 표시합니다.
        if (animator == null || animator.runtimeAnimatorController == null) return; // 컨트롤러가 없으면 다음에 다시 시도합니다.
        foreach (AnimatorControllerParameter p in animator.parameters) paramTypes[p.name] = p.type; // 이름과 종류를 저장합니다.
        paramsCached = true;                                      // 목록 완성입니다.
    }

    // 이름과 종류가 모두 맞는 파라미터가 있는지 확인합니다.
    private bool HasParam(string name, AnimatorControllerParameterType type)
    {
        AnimatorControllerParameterType found;                    // 찾은 종류입니다.
        return !string.IsNullOrEmpty(name) && paramTypes.TryGetValue(name, out found) && found == type; // 이름과 종류가 같을 때만 true 입니다.
    }

    // 사망 값이 바뀌었다면 Animator 에 한 번만 보냅니다.
    private void ApplyDeadParam()
    {
        if (syncedDead == dead) return;                           // 이미 같은 값이면 끝냅니다.
        if (!CanDriveAnimator()) return;                          // 보낼 수 없는 상태면 다음 프레임에 다시 시도합니다.
        if (HasParam(isDeadParam, AnimatorControllerParameterType.Bool)) animator.SetBool(isDeadParam, dead); // 파라미터가 있을 때만 보냅니다.
        syncedDead = dead;                                        // 보낸 값을 기억합니다.
    }

    // ===== 모델 숨김/표시 =====
    private void SetModelVisible(bool visible)
    {
        modelHidden = !visible;                                   // 숨김 상태를 기억합니다.
        if (renderers == null) return;                            // 초기화 전이면 끝냅니다.
        for (int i = 0; i < renderers.Length; i++)                // 모든 그리기 도구를
        {
            if (renderers[i] == null) continue;                   // 이미 사라졌다면 건너뜁니다.
            renderers[i].enabled = visible && rendererWasEnabled[i]; // 보일 때는 "원래 켜져 있던 것"만 켭니다.
        }
    }

    // ===== 발밑 링 =====
    private void BuildRing()
    {
        if (ringObj != null) Destroy(ringObj);                    // 이미 있으면 지우고 새로 만듭니다.
        ringObj = null;                                           // 참조를 비웁니다.
        if (!isPlayer && !isBoss) return;                         // 플레이어와 보스만 링이 있습니다.

        ringObj = new GameObject("GroundRing_" + gameObject.name); // 캐릭터와 별개의 오브젝트입니다. (크기/회전의 영향을 받지 않습니다)
        LineRenderer lr = ringObj.AddComponent<LineRenderer>();   // 선 그리기 도구를 붙입니다.
        lr.loop = true;                                           // 끝점과 시작점을 이어 원을 만듭니다.
        lr.useWorldSpace = false;                                 // 링 오브젝트 기준 좌표를 씁니다.
        lr.widthMultiplier = ringWidth;                           // 선 굵기입니다.
        lr.positionCount = ringSegments;                          // 점의 수입니다.
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 그림자는 만들지 않습니다.
        lr.receiveShadows = false;                                // 그림자를 받지 않습니다.
        Color c = isBoss ? bossRingColor : (isLocal ? localRingColor : enemyRingColor); // 종류별 색입니다.
        Shader sh = Shader.Find("Sprites/Default");               // 투명도가 되는 단순 셰이더입니다.
        Material mat = sh != null ? new Material(sh) : new Material(Shader.Find("Standard")); // 없으면 표준 셰이더입니다.
        mat.color = c;                                            // 색을 정합니다.
        lr.material = mat;                                        // 머티리얼을 적용합니다.
        lr.startColor = c; lr.endColor = c;                       // 선 색입니다.
        float r = isBoss ? radius + bossRingExtra : playerRingRadius; // 링 반지름입니다. (보스는 몸 크기에 맞춥니다)
        for (int i = 0; i < ringSegments; i++)                    // 원을 이루는 점마다
        {
            float a = 2f * Mathf.PI * i / ringSegments;           // 각도입니다.
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); // 바닥 평면(XZ) 위의 점입니다.
        }
        ringObj.SetActive(false);                                 // 첫 프레임까지는 숨깁니다.
    }

    // 링을 발밑으로 옮기고, 죽었으면 숨깁니다.
    private void UpdateRing()
    {
        if (ringObj == null) return;                              // 링이 없는 종류면 끝냅니다.
        bool show = !dead && isActiveAndEnabled;                  // 살아 있고 켜져 있을 때만 보입니다.
        if (ringObj.activeSelf != show) ringObj.SetActive(show);  // 바뀔 때만 켜고 끕니다.
        if (!show) return;                                        // 숨길 때는 여기까지입니다.
        Vector3 p = transform.position;                           // 캐릭터 위치입니다.
        ringObj.transform.position = new Vector3(p.x, ringHeight, p.z); // 발밑(Y=0.03)에 놓습니다.
    }
}