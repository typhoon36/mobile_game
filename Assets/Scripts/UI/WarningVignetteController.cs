// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using UnityEngine;    // MonoBehaviour, Texture2D, Color, Mathf 등 유니티 기본 도구입니다.
using UnityEngine.UI; // uGUI RawImage 도구입니다.

// [22단계] 자기장 밖 피격·체류 경고 및 체력 20% 이하 위험 시 화면 테두리 비네트(Vignette)를 연출하는 컨트롤러입니다.
// 모바일 URP 포스트프로세싱 패스 비용 없이 uGUI 풀스크린 RawImage 로 동작하며,
// 시작 시 방사형 텍스처를 1회만 생성해 프레임 루프(Update) 내 GC 할당(0 B)과 평소 안전 상태 필레이트(0)를 보장합니다.
public class WarningVignetteController : MonoBehaviour
{
    [Header("오버레이 연결 (비워 두면 Canvas 최하단에 자동 생성)")]
    [SerializeField] private RawImage vignetteImage; // 화면 테두리에 씌울 풀스크린 RawImage 입니다.

    [Header("비네트 텍스처 설정 (시작 시 1회 생성)")]
    [SerializeField] private int textureResolution = 128;      // 프로시저럴 비네트 텍스처 해상도입니다. (128x128 권장)
    [SerializeField] private float vignetteInnerRadius = 0.46f; // 중앙 완전 투명 반경입니다. (클수록 중앙 시야가 넓어집니다)
    [SerializeField] private float vignetteOuterRadius = 1.05f; // 상하좌우 테두리에서 충분히 진해지는 최대 반경입니다.
    [SerializeField] private float vignetteFalloffPower = 1.35f; // 테두리 그라데이션 곡선 지수입니다.

    [Header("체력 20% 이하 저체력 경고")]
    [SerializeField] private float lowHpThreshold = 0.2f;       // 저체력 위험 경고 발동 체력 비율입니다. (0.2 = 20%)
    [SerializeField] private Color lowHpColor = new Color(0.98f, 0.06f, 0.10f, 1f); // 저체력 심장박동 비네트 색상입니다.
    [SerializeField] private float lowHpBaseAlpha = 0.48f;      // 20% 진입 시 박동 피크 알파입니다.
    [SerializeField] private float lowHpMaxAlpha = 0.78f;       // 0% 근접 시 박동 피크 최대 알파입니다.
    [SerializeField] private float lowHpMinBpm = 72f;           // 20% 진입 시 분당 심장박동 수입니다.
    [SerializeField] private float lowHpMaxBpm = 122f;          // 0% 근접 시 분당 심장박동 수입니다.

    [Header("자기장 밖 경고 및 피격 플래시")]
    [SerializeField] private Color zoneColor = new Color(0.95f, 0.14f, 0.48f, 1f);  // 자기장 밖 경고 비네트 색상입니다.
    [SerializeField] private Color hitFlashColor = new Color(1.0f, 0.18f, 0.18f, 1f); // 피격 순간 플래시 색상입니다.
    [SerializeField] private float zoneBaseAlpha = 0.34f;       // 자기장 밖 체류 최소 알파입니다.
    [SerializeField] private float zonePeakAlpha = 0.58f;       // 자기장 밖 체류 맥동 최대 알파입니다.
    [SerializeField] private float zonePulseSpeed = 4.5f;       // 자기장 밖 맥동 속도입니다.
    [SerializeField] private float zoneHitSpikeAlpha = 0.44f;   // 자기장 밖 피격 시 추가되는 순간 플래시 알파입니다.
    [SerializeField] private float combatHitSpikeAlpha = 0.28f; // 일반 전투 피격 시 추가되는 순간 플래시 알파입니다.
    [SerializeField] private float maxHitSpikeAlpha = 0.62f;    // 연속 피격 시 플래시 누적 상한입니다.
    [SerializeField] private float hitFlashDecaySpeed = 5.5f;   // 피격 플래시가 가라앉는 지수 감쇠 속도입니다.

    [Header("전환 및 최대 불투명도")]
    [SerializeField] private float stateFadeSpeed = 7.5f;       // 경고 상태 진입/해제 시 가중치 전환 속도입니다.
    [SerializeField] private float maxCombinedAlpha = 0.85f;    // 복합 경고 시에도 중앙·화면 가독성을 지키는 알파 상한입니다.

    // 부동소수점 나눗셈 오차(예: 20/100 → 0.20000001)로 정확히 20% 체력에서 누락되지 않게 여유 오차를 둡니다.
    private const float LowHpThresholdEpsilon = 0.0005f;

    // ===== 내부 상태 변수 (모두 값 타입 / 1회 할당 참조) =====
    private Texture2D proceduralTexture; // 시작 시 1회 생성해 파괴 시 해제하는 방사형 비네트 텍스처입니다.
    private float lowHpWeight = 0f;      // 저체력 경고 진입/해제 가중치(0~1)입니다. (박동 파형을 뭉개지 않도록 분리)
    private float lastLowHpSeverity = 0f; // 해제 페이드 아웃 중 급격한 강도 끊김을 막는 마지막 위험도입니다.
    private float zoneWeight = 0f;       // 자기장 밖 경고 진입/해제 가중치(0~1)입니다.
    private float hitFlashAlpha = 0f;
    private bool lastHitWasZone = false;
    private float heartbeatPhase = 0f;
    private float zonePulsePhase = 0f;
    private bool initialized = false;

    // ===== Awake / OnDestroy =====
    private void Awake()
    {
        EnsureInitialized();
    }

    private void OnDestroy()
    {
        if (proceduralTexture != null)
        {
            Destroy(proceduralTexture);
            proceduralTexture = null;
        }
    }

    // Inspector 에서 RawImage 가 비어 있어도 즉시 동작하도록 오버레이와 텍스처를 1회 준비합니다.
    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        if (vignetteImage == null)
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            Transform host = parentCanvas != null ? parentCanvas.transform : transform;
            GameObject go = new GameObject("WarningVignetteOverlay", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(host, false);
            // HUD 버튼·조이스틱·팝업을 가리지 않도록 Canvas 의 가장 뒤(인덱스 0)에 배치합니다.
            go.transform.SetAsFirstSibling();

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            vignetteImage = go.GetComponent<RawImage>();
        }

        if (vignetteImage != null)
        {
            vignetteImage.raycastTarget = false; // 터치/클릭 입력을 절대 가로막지 않습니다.
            if (vignetteImage.texture == null)
            {
                proceduralTexture = CreateRadialVignetteTexture(Mathf.Clamp(textureResolution, 32, 256));
                vignetteImage.texture = proceduralTexture;
            }
            vignetteImage.color = Color.clear;
            vignetteImage.enabled = false; // 안전 상태에서는 렌더링 자체를 꺼 GPU 필레이트 비용을 0으로 유지합니다.
        }
    }

    // 피격 발생 시(자기장 피해 또는 전투 피해) 순간 충격 플래시를 추가합니다. (GC 0)
    public void NotifyDamaged(float damage, bool isOutsideZone)
    {
        if (damage <= 0f) return;
        float spike = isOutsideZone ? zoneHitSpikeAlpha : combatHitSpikeAlpha;
        hitFlashAlpha = Mathf.Min(maxHitSpikeAlpha, hitFlashAlpha + spike);
        lastHitWasZone = isOutsideZone;
    }

    // 매치 리셋/사망/로비 복귀 시 모든 경고 상태를 즉시 초기화합니다. (GC 0)
    public void ResetWarnings()
    {
        lowHpWeight = 0f;
        lastLowHpSeverity = 0f;
        zoneWeight = 0f;
        hitFlashAlpha = 0f;
        heartbeatPhase = 0f;
        zonePulsePhase = 0f;
        if (vignetteImage != null)
        {
            vignetteImage.color = Color.clear;
            vignetteImage.enabled = false;
        }
    }

    // BattleHUDManager.Update() 에서 매 프레임 호출합니다. (할당 0 B)
    public void UpdateWarningState(float dt, float hp, float maxHp, bool isDead, bool matchEnded, bool isOutsideSafeZone)
    {
        if (!initialized) EnsureInitialized();
        if (vignetteImage == null || dt <= 0f) return;

        bool canWarn = !isDead && !matchEnded && maxHp > 0f;
        float fadeK = 1f - Mathf.Exp(-stateFadeSpeed * dt);

        // 1) 체력 20% 이하 저체력 심장박동(이중 펄스) 경고 계산
        // 부동소수점 오차(LowHpThresholdEpsilon)를 포함해 정확히 20%(예: 20/100)에서도 확실히 발동합니다.
        float hpRatio = canWarn ? Mathf.Clamp01(hp / maxHp) : 1f;
        bool isLowHp = canWarn && hp > 0f && hpRatio <= (lowHpThreshold + LowHpThresholdEpsilon);
        if (isLowHp)
        {
            lastLowHpSeverity = lowHpThreshold > 0.0001f ? Mathf.Clamp01(1f - hpRatio / lowHpThreshold) : 1f;
        }

        // 진입/해제 가중치(lowHpWeight)만 부드럽게 보간해 심장박동 피크가 뭉개지지 않고 또렷하게 맥동하게 합니다.
        lowHpWeight = Mathf.Lerp(lowHpWeight, isLowHp ? 1f : 0f, fadeK);
        if (lowHpWeight < 0.001f) lowHpWeight = 0f;

        float currentLowHpAlpha = 0f;
        if (lowHpWeight > 0f)
        {
            float bpm = Mathf.Lerp(lowHpMinBpm, lowHpMaxBpm, lastLowHpSeverity);
            heartbeatPhase += dt * (bpm / 60f);
            if (heartbeatPhase >= 1f) heartbeatPhase -= Mathf.Floor(heartbeatPhase);

            // 심장박동 2단 리듬(Lub-Dub): 0.14 지점 강한 박동 + 0.34 지점 보조 박동
            float d1 = (heartbeatPhase - 0.14f) * 10.5f;
            float d2 = (heartbeatPhase - 0.34f) * 12.0f;
            float pulse = Mathf.Clamp01(Mathf.Exp(-d1 * d1) + 0.72f * Mathf.Exp(-d2 * d2));
            float peak = Mathf.Lerp(lowHpBaseAlpha, lowHpMaxAlpha, lastLowHpSeverity);
            currentLowHpAlpha = lowHpWeight * peak * (0.42f + 0.58f * pulse);
        }

        // 2) 자기장 밖 체류 경고 계산
        bool isZoneWarn = canWarn && isOutsideSafeZone;
        zoneWeight = Mathf.Lerp(zoneWeight, isZoneWarn ? 1f : 0f, fadeK);
        if (zoneWeight < 0.001f) zoneWeight = 0f;

        float currentZoneAlpha = 0f;
        if (zoneWeight > 0f)
        {
            zonePulsePhase += dt * zonePulseSpeed;
            if (zonePulsePhase > 628.3185f) zonePulsePhase -= 628.3185f;
            float wave = 0.5f + 0.5f * Mathf.Sin(zonePulsePhase);
            currentZoneAlpha = zoneWeight * Mathf.Lerp(zoneBaseAlpha, zonePeakAlpha, wave);
        }

        // 3) 피격 순간 충격 플래시 감쇠 (사망·종료 시에는 빠르게 정리)
        if (hitFlashAlpha > 0f)
        {
            float decay = canWarn ? hitFlashDecaySpeed : 10f;
            hitFlashAlpha *= Mathf.Exp(-decay * dt);
            if (hitFlashAlpha < 0.002f) hitFlashAlpha = 0f;
        }

        // 4) 3계층 알파 및 색조 합성
        float baseAlpha = Mathf.Max(currentLowHpAlpha, currentZoneAlpha) + Mathf.Min(currentLowHpAlpha, currentZoneAlpha) * 0.25f;
        float totalAlpha = Mathf.Min(maxCombinedAlpha, baseAlpha + hitFlashAlpha);

        if (totalAlpha <= 0.002f)
        {
            if (vignetteImage.enabled) vignetteImage.enabled = false;
            return;
        }

        float weightSum = currentLowHpAlpha + currentZoneAlpha + hitFlashAlpha;
        float invWeight = weightSum > 0.0001f ? (1f / weightSum) : 0f;

        Color activeHitCol = lastHitWasZone ? Color.Lerp(hitFlashColor, zoneColor, 0.5f) : hitFlashColor;
        float r = (lowHpColor.r * currentLowHpAlpha + zoneColor.r * currentZoneAlpha + activeHitCol.r * hitFlashAlpha) * invWeight;
        float g = (lowHpColor.g * currentLowHpAlpha + zoneColor.g * currentZoneAlpha + activeHitCol.g * hitFlashAlpha) * invWeight;
        float b = (lowHpColor.b * currentLowHpAlpha + zoneColor.b * currentZoneAlpha + activeHitCol.b * hitFlashAlpha) * invWeight;

        if (!vignetteImage.enabled) vignetteImage.enabled = true;
        vignetteImage.color = new Color(r, g, b, totalAlpha);
    }

    // 중앙은 완전 투명(0)이고 테두리·모서리로 갈수록 부드럽게 불투명(1)해지는 방사형 텍스처를 1회 생성합니다.
    private Texture2D CreateRadialVignetteTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "ProceduralWarningVignette";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Color32[] pixels = new Color32[size * size];
        float invHalf = 2f / Mathf.Max(1, size - 1);
        float range = Mathf.Max(0.05f, vignetteOuterRadius - vignetteInnerRadius);
        float power = Mathf.Max(0.5f, vignetteFalloffPower);

        for (int y = 0; y < size; y++)
        {
            float ny = y * invHalf - 1f;
            int rowOffset = y * size;
            for (int x = 0; x < size; x++)
            {
                float nx = x * invHalf - 1f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float t = Mathf.Clamp01((dist - vignetteInnerRadius) / range);
                // Smoothstep + 거듭제곱 감쇠로 중앙 시야를 가리지 않는 자연스러운 테두리 곡선을 만듭니다.
                float smooth = t * t * (3f - 2f * t);
                float alpha = Mathf.Pow(smooth, power);
                byte aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                pixels[rowOffset + x] = new Color32(255, 255, 255, aByte);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true); // makeNoLongerReadable = true 로 CPU 복사본 메모리를 즉시 해제합니다.
        return tex;
    }
}
