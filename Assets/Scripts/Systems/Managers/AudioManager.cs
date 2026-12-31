// ===== 이 스크립트가 가져다 쓸 도구(라이브러리) 목록입니다 =====
using System.Collections;           // 코루틴에 필요합니다.
using System.Collections.Generic;   // Dictionary, HashSet 도구입니다.
using UnityEngine;                  // 유니티의 기본 도구입니다.
using UnityEngine.SceneManagement;  // 씬이 바뀔 때 BGM 을 고르기 위해 씁니다.
using UnityEngine.UI;               // Button 에 클릭음을 연결하기 위해 씁니다.

// 효과음 종류입니다. (다른 스크립트가 이 이름으로 소리를 부릅니다)
public enum SfxType { Shoot, Hit, Explosion, Pickup, LevelUp, CardSelect, Death, Victory, ButtonClick, BossShoot, BossChargeWarn, BossChargeImpact, LoginSuccess, UiError }

// BGM 과 효과음을 담당하는 싱글톤입니다. (씬이 바뀌어도 사라지지 않습니다)
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; } // 게임 전체에서 딱 하나만 존재합니다.

    // ===== BGM 슬롯 (비워 두면 그 구간은 조용합니다) =====
    [Header("BGM")]
    [SerializeField] private AudioClip titleBgm;    // [26단계] 타이틀 전용 BGM 입니다. (비워 두면 lobbyBgm 으로 자동 폴백)
    [SerializeField] private AudioClip lobbyBgm;    // 로비 BGM 입니다.
    [SerializeField] private AudioClip battleBgm;   // 인게임 아레나 BGM 입니다.
    [SerializeField] private AudioClip bossBgm;     // 보스 등장(Phase 2~3) 긴장감 BGM 입니다.
    [SerializeField] private float bgmFadeSeconds = 1f; // BGM 이 바뀔 때 서서히 줄고 커지는 시간(초)입니다.

    // ===== 효과음 슬롯 (비워 두면 그 소리는 재생하지 않습니다) =====
    [Header("SFX")]
    [SerializeField] private AudioClip sfxShoot;        // 투사체 발사입니다.
    [SerializeField] private AudioClip sfxHit;          // 피격 적중입니다.
    [SerializeField] private AudioClip sfxExplosion;    // 드론/캡슐/유성 폭발입니다.
    [SerializeField] private AudioClip sfxPickup;       // 보석 획득입니다.
    [SerializeField] private AudioClip sfxLevelUp;      // 레벨업입니다.
    [SerializeField] private AudioClip sfxCardSelect;   // 카드 선택입니다.
    [SerializeField] private AudioClip sfxDeath;        // 사망입니다.
    [SerializeField] private AudioClip sfxVictory;      // 매치 승리입니다.
    [SerializeField] private AudioClip sfxButtonClick;  // UI 버튼 클릭입니다.

    [Header("SFX - 보스 패턴 (비워 두면 기본 효과음 폴백)")]
    [SerializeField] private AudioClip sfxBossShoot;        // 보스 투사체 발사입니다. (비우면 sfxShoot 저피치 폴백)
    [SerializeField] private AudioClip sfxBossChargeWarn;   // 보스 돌진 전조 경고입니다. (비우면 무음)
    [SerializeField] private AudioClip sfxBossChargeImpact; // 보스 돌진 종료 충격파입니다. (비우면 sfxExplosion 저피치 폴백)

    [Header("SFX - 타이틀 / UI 피드백 (26단계, 비워 두면 폴백)")]
    [SerializeField] private AudioClip sfxLoginSuccess;     // 로그인 성공 확인음입니다. (비우면 sfxVictory / sfxPickup 폴백)
    [SerializeField] private AudioClip sfxUiError;          // 입력 오류·접속 실패 경고음입니다. (비우면 sfxButtonClick 저피치 폴백)

    // ===== 볼륨과 풀 설정 =====
    [Header("볼륨 / 풀")]
    [SerializeField] private float defaultBgmVolume = 0.5f;  // 저장된 값이 없을 때 쓰는 BGM 볼륨입니다.
    [SerializeField] private float defaultSfxVolume = 0.8f;  // 저장된 값이 없을 때 쓰는 효과음 볼륨입니다.
    [SerializeField] private int sfxPoolSize = 8;            // 동시에 낼 수 있는 효과음 수입니다.
    [SerializeField] private float sfxMinInterval = 0.04f;   // 같은 소리를 다시 낼 수 있는 최소 간격(초)입니다.
    [SerializeField] private float maxHearDistance = 35f;    // 이 거리보다 먼 소리는 들리지 않습니다.

    [Header("씬 / 버튼")]
    [SerializeField] private string titleSceneName = "TitleScene";       // [26단계] 타이틀 씬 이름입니다.
    [SerializeField] private string gameSceneName = "Game_BattleRoyale"; // 인게임 씬 이름입니다. (NetworkManager 와 같게)
    [SerializeField] private bool autoHookButtons = true;                // 켜면 모든 Button 에 클릭음을 자동 연결합니다.

    // ===== 저장 이름표 =====
    private const string KeyBgm = "audio_bgm_vol";   // BGM 볼륨 저장 이름입니다.
    private const string KeySfx = "audio_sfx_vol";   // 효과음 볼륨 저장 이름입니다.
    private const string KeyMute = "audio_muted";    // 음소거 저장 이름입니다.

    // ===== 내부 변수 =====
    private AudioSource bgmSource;                   // BGM 전용 재생기입니다.
    private AudioSource[] sfxSources;                // 효과음 재생기 풀입니다.
    private int nextSfx = 0;                         // 풀이 가득 찼을 때 순서대로 덮어쓰기 위한 번호입니다.
    private float bgmVolume, sfxVolume;              // 현재 볼륨입니다.
    private bool muted = false;                      // 음소거 여부입니다.
    private float fadeFactor = 1f;                   // 페이드 중 BGM 볼륨 배율입니다. (0~1)
    private Coroutine bgmRoutine;                    // 진행 중인 BGM 전환 코루틴입니다.
    private AudioClip bgmTarget;                     // 지금 재생하려는 BGM 입니다.
    private bool inTitleScene = false;               // [26단계] 지금 타이틀 씬인지 나타냅니다.
    private bool inGameScene = false;                // 지금 인게임 씬인지 나타냅니다.
    private int battlePhase = 0;                     // 지금 페이즈입니다.
    private bool matchOver = false;                  // 매치가 끝났는지 나타냅니다.
    private float lastCardSelectTime = -10f;         // 마지막 카드 선택음/전용 UI 효과음 시각입니다. (클릭음 중복 방지)
    private readonly Dictionary<AudioClip, float> lastPlay = new Dictionary<AudioClip, float>(); // 클립별 마지막 재생 시각입니다.
    private readonly HashSet<EntityId> hookedButtons = new HashSet<EntityId>(); // 클릭음을 이미 연결한 버튼입니다.

    // ===== 공개 읽기 값 =====
    public float BgmVolume { get { return bgmVolume; } }
    public float SfxVolume { get { return sfxVolume; } }
    public bool Muted { get { return muted; } }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; } // 중복이면 없앱니다.
        Instance = this;
        DontDestroyOnLoad(gameObject);                    // 씬이 바뀌어도 사라지지 않게 합니다.
        bgmVolume = PlayerPrefs.GetFloat(KeyBgm, defaultBgmVolume);      // 저장된 볼륨을 불러옵니다.
        sfxVolume = PlayerPrefs.GetFloat(KeySfx, defaultSfxVolume);
        muted = PlayerPrefs.GetInt(KeyMute, 0) == 1;
        GameObject b = new GameObject("BgmSource");       // BGM 재생기를 만듭니다.
        b.transform.SetParent(transform, false);
        bgmSource = b.AddComponent<AudioSource>();
        bgmSource.loop = true; bgmSource.playOnAwake = false; bgmSource.spatialBlend = 0f; // 2D 소리입니다.
        sfxSources = new AudioSource[Mathf.Max(1, sfxPoolSize)];
        for (int i = 0; i < sfxSources.Length; i++)       // 효과음 재생기 풀을 만듭니다.
        {
            GameObject s = new GameObject("SfxSource_" + i);
            s.transform.SetParent(transform, false);
            sfxSources[i] = s.AddComponent<AudioSource>();
            sfxSources[i].playOnAwake = false; sfxSources[i].spatialBlend = 0f;
        }
        SceneManager.sceneLoaded += OnSceneLoaded;        // 씬이 열릴 때 BGM 을 고릅니다.
    }

    private void Start()
    {
        string activeName = SceneManager.GetActiveScene().name;
        inTitleScene = activeName == titleSceneName;      // 지금 씬이 타이틀인지 확인합니다.
        inGameScene = activeName == gameSceneName;        // 지금 씬이 인게임인지 확인합니다.
        RefreshBgm();                                     // 알맞은 BGM 을 재생합니다.
        HookButtons();                                    // 버튼에 클릭음을 연결합니다.
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    // 없으면 새로 만들어 주는 도우미입니다.
    public static void Ensure()
    {
        if (Instance != null) return;
        new GameObject("AudioManager").AddComponent<AudioManager>();
    }

    // ===== 다른 스크립트가 부르는 정적 도우미들 (매니저가 없어도 안전합니다) =====
    public static void Sfx(SfxType t, float volume = 1f) { if (Instance != null) Instance.PlayType(t, volume); } // 거리와 상관없이 재생합니다.
    public static void SfxAt(SfxType t, Vector3 pos) { if (Instance != null) Instance.PlayTypeAt(t, pos); }   // 거리에 따라 작아집니다.
    public static void Phase(int p) { if (Instance != null) Instance.SetBattlePhase(p); }                      // 페이즈에 맞춰 BGM 을 바꿉니다.
    public static void MatchEnded(bool victory) { if (Instance != null) Instance.OnMatchEnded(victory); }      // 매치 종료를 알립니다.

    // ===== 볼륨 / 음소거 =====
    public void SetBgmVolume(float v)
    {
        SetBgmVolume(v, true);
    }

    // saveImmediately 를 false 로 주면 드래그 중 디스크 I/O 없이 실시간 볼륨만 반영합니다. (종료 시 SaveSettings 호출)
    public void SetBgmVolume(float v, bool saveImmediately)
    {
        bgmVolume = Mathf.Clamp01(v);                     // 0~1 로 제한합니다.
        PlayerPrefs.SetFloat(KeyBgm, bgmVolume);          // 메모리 캐시에 기록합니다.
        if (saveImmediately) PlayerPrefs.Save();          // 즉시 저장 옵션일 때만 디스크에 씁니다.
        ApplyBgmVolume();                                 // 지금 재생 중인 BGM 에 바로 반영합니다.
    }

    public void SetSfxVolume(float v)
    {
        SetSfxVolume(v, true);
    }

    // saveImmediately 를 false 로 주면 드래그 중 디스크 I/O 없이 실시간 볼륨만 반영합니다.
    public void SetSfxVolume(float v, bool saveImmediately)
    {
        sfxVolume = Mathf.Clamp01(v);
        PlayerPrefs.SetFloat(KeySfx, sfxVolume);
        if (saveImmediately) PlayerPrefs.Save();
    }

    // 슬라이더 조작 종료나 설정 팝업 닫힘 시 PlayerPrefs 를 한 번에 디스크에 확정 저장합니다.
    public void SaveSettings()
    {
        PlayerPrefs.SetFloat(KeyBgm, bgmVolume);
        PlayerPrefs.SetFloat(KeySfx, sfxVolume);
        PlayerPrefs.SetInt(KeyMute, muted ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void SetMuted(bool value)
    {
        muted = value;
        PlayerPrefs.SetInt(KeyMute, muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyBgmVolume();
        if (muted) foreach (AudioSource s in sfxSources) s.Stop(); // 음소거하면 재생 중인 효과음도 끊습니다.
    }

    private void ApplyBgmVolume()
    {
        if (bgmSource != null) bgmSource.volume = muted ? 0f : bgmVolume * fadeFactor; // 페이드 배율까지 곱합니다.
    }

    // ===== BGM =====
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        inTitleScene = scene.name == titleSceneName;      // 타이틀 씬인지 확인합니다.
        inGameScene = scene.name == gameSceneName;        // 인게임 씬인지 확인합니다.
        battlePhase = 0; matchOver = false;               // 새 씬이니 상태를 처음으로 되돌립니다.
        RefreshBgm();
        HookButtons();
    }

    private void SetBattlePhase(int p)
    {
        battlePhase = p;
        if (inGameScene) RefreshBgm();                    // 인게임에서만 페이즈에 따라 바꿉니다.
    }

    private void OnMatchEnded(bool victory)
    {
        matchOver = true;
        RefreshBgm();                                     // BGM 을 서서히 끕니다.
        if (victory) PlayType(SfxType.Victory, 1f);       // 승리하면 승리음을 냅니다.
    }

    private void RefreshBgm()
    {
        AudioClip want;
        if (inTitleScene) want = titleBgm != null ? titleBgm : lobbyBgm;            // [26단계] 타이틀 BGM (비우면 lobbyBgm 폴백)
        else if (!inGameScene) want = lobbyBgm;                                     // 로비 BGM 입니다.
        else if (matchOver) want = null;                                            // 매치가 끝나면 조용히 합니다.
        else want = (battlePhase >= 2 && bossBgm != null) ? bossBgm : battleBgm;    // Phase 2 부터 보스 BGM 입니다.
        RequestBgm(want);
    }

    private void RequestBgm(AudioClip clip)
    {
        if (clip == bgmTarget) return;                    // 이미 그 BGM 이면 아무것도 하지 않습니다.
        bgmTarget = clip;
        if (bgmRoutine != null) StopCoroutine(bgmRoutine);
        bgmRoutine = StartCoroutine(BgmRoutine(clip));
    }

    // 지금 BGM 을 서서히 줄이고, 새 BGM 으로 바꿔 서서히 키웁니다.
    private IEnumerator BgmRoutine(AudioClip clip)
    {
        float fade = Mathf.Max(0.01f, bgmFadeSeconds);
        while (bgmSource.isPlaying && fadeFactor > 0f)    // 서서히 작아집니다.
        {
            fadeFactor = Mathf.Max(0f, fadeFactor - Time.unscaledDeltaTime / fade);
            ApplyBgmVolume();
            yield return null;
        }
        fadeFactor = 0f; ApplyBgmVolume();
        bgmSource.Stop();
        bgmSource.clip = clip;
        if (clip == null) { bgmRoutine = null; yield break; } // 새 BGM 이 없으면 조용히 끝냅니다.
        bgmSource.Play();
        while (fadeFactor < 1f)                           // 서서히 커집니다.
        {
            fadeFactor = Mathf.Min(1f, fadeFactor + Time.unscaledDeltaTime / fade);
            ApplyBgmVolume();
            yield return null;
        }
        bgmRoutine = null;
    }

    // ===== 효과음 =====
    // 효과음 종류에 맞는 클립과 피치 범위를 돌려줍니다. (보스 전용 슬롯이 비어 있으면 기본 효과음의 저피치 폴백을 씁니다)
    private AudioClip GetClip(SfxType t, out float pitchMin, out float pitchMax)
    {
        pitchMin = 0.95f; pitchMax = 1.05f;               // 기본 피치 흔들림 범위입니다.
        switch (t)
        {
            case SfxType.Shoot: return sfxShoot;
            case SfxType.Hit: return sfxHit;
            case SfxType.Explosion: return sfxExplosion;
            case SfxType.Pickup: return sfxPickup;
            case SfxType.LevelUp: return sfxLevelUp;
            case SfxType.CardSelect: return sfxCardSelect;
            case SfxType.Death: return sfxDeath;
            case SfxType.Victory: return sfxVictory;
            case SfxType.BossShoot:
                if (sfxBossShoot != null) return sfxBossShoot; // 전용 클립이 있으면 그대로 씁니다.
                pitchMin = 0.78f; pitchMax = 0.88f;            // 비어 있으면 일반 발사음을 낮게 변조해 보스 느낌을 냅니다.
                return sfxShoot;
            case SfxType.BossChargeWarn:
                return sfxBossChargeWarn;                      // 비어 있으면 null 이 반환되어 무음으로 안전하게 건너뜁니다.
            case SfxType.BossChargeImpact:
                if (sfxBossChargeImpact != null) return sfxBossChargeImpact; // 전용 클립이 있으면 그대로 씁니다.
                pitchMin = 0.75f; pitchMax = 0.85f;            // 비어 있으면 폭발음을 낮게 변조해 묵직한 충격음을 냅니다.
                return sfxExplosion;
            case SfxType.LoginSuccess:
                if (sfxLoginSuccess != null) return sfxLoginSuccess;         // [26단계] 로그인 성공 전용 확인음입니다.
                pitchMin = 1.02f; pitchMax = 1.08f;
                return sfxVictory != null ? sfxVictory : sfxPickup;          // 미연결 시 승리/획득음으로 폴백합니다.
            case SfxType.UiError:
                pitchMin = 0.70f; pitchMax = 0.78f;                          // 낮고 단호한 피치로 오류 피드백을 줍니다.
                return sfxUiError != null ? sfxUiError : sfxButtonClick;
            default: return sfxButtonClick;
        }
    }

    private void PlayType(SfxType t, float volume)
    {
        if (t == SfxType.CardSelect || t == SfxType.UiError || t == SfxType.LoginSuccess)
        {
            lastCardSelectTime = Time.unscaledTime; // 전용 UI 효과음 직후 버튼 클릭음 중복을 막습니다.
        }
        float pitchMin, pitchMax;
        AudioClip clip = GetClip(t, out pitchMin, out pitchMax);
        if (clip == null) return;                         // 클립이 비어 있으면 조용히 무시합니다.
        PlayClip(clip, volume, pitchMin, pitchMax);
    }

    private void PlayTypeAt(SfxType t, Vector3 pos)
    {
        float pitchMin, pitchMax;
        AudioClip clip = GetClip(t, out pitchMin, out pitchMax);
        if (clip == null) return;
        float vol = 1f;
        if (NetworkManager.Instance != null)              // 내 위치와의 거리로 볼륨을 정합니다.
        {
            Vector3 me = NetworkManager.Instance.MyWorldPosition;
            float d = new Vector2(pos.x - me.x, pos.z - me.z).magnitude;
            vol = Mathf.Clamp01(1f - d / maxHearDistance);
            if (vol < 0.05f) return;                      // 너무 멀면 재생하지 않습니다.
        }
        PlayClip(clip, vol, pitchMin, pitchMax);
    }

    private void PlayClip(AudioClip clip, float volume, float pitchMin = 0.95f, float pitchMax = 1.05f)
    {
        if (muted || sfxVolume <= 0f) return;             // 음소거면 재생하지 않습니다.
        float last;
        if (lastPlay.TryGetValue(clip, out last) && Time.unscaledTime - last < sfxMinInterval) return; // 같은 소리가 너무 잦으면 건너뜁니다.
        lastPlay[clip] = Time.unscaledTime;
        AudioSource src = null;
        for (int i = 0; i < sfxSources.Length; i++)       // 쉬고 있는 재생기를 찾습니다.
        {
            if (!sfxSources[i].isPlaying) { src = sfxSources[i]; break; }
        }
        if (src == null) { src = sfxSources[nextSfx]; nextSfx = (nextSfx + 1) % sfxSources.Length; } // 모두 사용 중이면 가장 오래된 것을 덮어씁니다.
        src.clip = clip;
        src.pitch = Random.Range(pitchMin, pitchMax);     // 같은 소리가 반복돼도 단조롭지 않게 피치 범위를 적용합니다.
        src.volume = Mathf.Clamp01(volume * sfxVolume);
        src.Play();
    }

    // ===== 버튼 클릭음 자동 연결 =====
    // 런타임에 동적으로 생성된 UI 버튼에도 클릭음을 다시 연결할 수 있도록 공개 메서드를 제공합니다.
    public void RefreshButtonHooks()
    {
        HookButtons();
    }

    private void HookButtons()
    {
        if (!autoHookButtons) return;
        foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include)) // 꺼져 있는 버튼까지 모두 찾습니다.
        {
            if (b == null) continue;
            if (hookedButtons.Add(b.GetEntityId())) b.onClick.AddListener(OnAnyButtonClicked); // 처음 보는 버튼만 연결합니다.
        }
    }

    private void OnAnyButtonClicked()
    {
        if (Time.unscaledTime - lastCardSelectTime < 0.15f) return; // 방금 카드 선택음이 났다면 클릭음은 생략합니다.
        PlayType(SfxType.ButtonClick, 1f);
    }
}