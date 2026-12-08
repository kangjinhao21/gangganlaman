using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// 全局音频：BGM（主菜单 / 白天 / 夜晚）+ 音效，音量存在 PlayerPrefs 里。
/// 素材放在 Assets/Resources/Audio，按文件名前缀匹配，换素材不用改代码。
/// </summary>
public class AudioManager : MonoBehaviour
{
    private static AudioManager instance;

    /// <summary>单例；第一次用的时候自动建，任何脚本都能直接取。</summary>
    public static AudioManager Instance
    {
        get
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<AudioManager>();
            if (instance == null)
            {
                var go = new GameObject("AudioManager");
                instance = go.AddComponent<AudioManager>();
            }
            return instance;
        }
        private set => instance = value;
    }

    private const string PrefMusic = "audio_music_volume";
    private const string PrefSfx = "audio_sfx_volume";

    [Header("音量（0-1）")]
    [Range(0f, 1f)][SerializeField] private float musicVolume = 0.6f;
    [Range(0f, 1f)][SerializeField] private float sfxVolume = 0.8f;

    [Header("开关")]
    [SerializeField] private bool autoBindSceneBgm = true;

    private AudioSource bgmSource;
    private AudioSource sfxSource;

    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private string currentBgm = "";
    private bool isNightBgm;
    private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

    public float MusicVolume => musicVolume;
    public float SfxVolume => sfxVolume;

    /// <summary>任何场景启动都会自动建一个，主菜单里不需要手动放物体。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("AudioManager");
        go.AddComponent<AudioManager>();
        go.AddComponent<AudioHooks>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (GetComponent<AudioHooks>() == null) gameObject.AddComponent<AudioHooks>();

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop = true;
        bgmSource.playOnAwake = false;
        bgmSource.volume = musicVolume;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.volume = sfxVolume;

        LoadClips();
        EnsureListener();

        musicVolume = PlayerPrefs.GetFloat(PrefMusic, musicVolume);
        sfxVolume = PlayerPrefs.GetFloat(PrefSfx, sfxVolume);
        ApplyVolumes();

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Instance = null;
        }
    }

    private void LoadClips()
    {
        foreach (var clip in Resources.LoadAll<AudioClip>("Audio"))
        {
            clips[clip.name] = clip;
        }
    }

    private AudioListener ownListener;

    /// <summary>
    /// 场景里没有 AudioListener 时补一个（主菜单这种没相机的场景否则完全没声音）；
    /// 进游戏场景后场景自带 Listener，就把我们补的那个撤掉，保证全场只有一个，避免 “2 audio listeners” 警告。
    /// </summary>
    private void EnsureListener()
    {
        var all = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);

        if (ownListener != null)
        {
            // 自己补的那个还在，但场上已经有别人了 → 撤掉自己的
            if (all.Length > 1)
            {
                Debug.Log("[AudioManager] 场景自带 AudioListener，撤销自动补的那个，保持只有一个");
                Destroy(ownListener);
                ownListener = null;
            }
            return;
        }

        if (all.Length == 0)
        {
            ownListener = gameObject.AddComponent<AudioListener>();
            Debug.Log("[AudioManager] 场景缺少 AudioListener，已自动补上");
        }
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureListener();
        if (!autoBindSceneBgm) return;
        if (scene.name == "MainMenu") PlayMenuBgm();
        else PlayDayBgm(true);
    }

    // ---------------- BGM ----------------

    public void PlayMenuBgm() => PlayLoop("13_menu_loop");

    public void PlayDayBgm(bool force = false)
    {
        isNightBgm = false;
        if (force || currentBgm != "11_bgm_day_loop") PlayLoop("11_bgm_day_loop");
    }

    public void PlayNightBgm()
    {
        isNightBgm = true;
        if (currentBgm != "12_bgm_night_loop") PlayLoop("12_bgm_night_loop");
    }

    /// <summary>昼夜切换时调一下，内部自己决定放哪首。</summary>
    public void SetNight(bool night)
    {
        if (night) PlayNightBgm();
        else PlayDayBgm();
    }

    public bool IsNightBgm => isNightBgm;

    private void PlayLoop(string clipName)
    {
        if (currentBgm == clipName && bgmSource.isPlaying) return;

        if (!TryGetClip(clipName, out var clip))
        {
            Debug.LogWarning($"[AudioManager] 找不到音频 {clipName}，已加载 {clips.Count} 个");
            currentBgm = "";
            return;
        }

        currentBgm = clipName;
        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
        Debug.Log($"[AudioManager] BGM 播放 {clipName} len={clip.length:0.0}s vol={bgmSource.volume:0.00} muted={bgmSource.mute}");
    }

    public void StopBgm()
    {
        currentBgm = "";
        bgmSource.Stop();
    }

    // ---------------- 音效 ----------------

    public void PlaySfx(string clipName, float volumeScale = 1f)
    {
        // 同一个音效短时间内只放一次（翻牌和结算会连着触发），
        // 但不同音效不再互相压制——否则翻牌音会把随后的涨跌音吃掉。
        if (lastPlayed.TryGetValue(clipName, out float last) && Time.unscaledTime - last < 0.02f) return;
        lastPlayed[clipName] = Time.unscaledTime;

        if (!TryGetClip(clipName, out var clip)) return;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }

    public void PlayCardFlip() => PlaySfx("01_card_flip", 0.9f);
    public void PlayProfit() => PlaySfx("02_profit");
    public void PlayLoss() => PlaySfx("03_loss");
    public void PlayBigProfit() => PlaySfx("04_big_profit");
    public void PlayBigLoss() => PlaySfx("05_big_loss");
    public void PlayEvent() => PlaySfx("06_event");
    public void PlaySoldOut() => PlaySfx("07_sold_out");
    public void PlayUiClick() => PlaySfx("08_ui_click", 0.7f);
    public void PlayVictory()
    {
        PlaySfx("09_final_victory");
        DuckBgm(3.5f);
    }

    public void PlayFailure()
    {
        PlaySfx("10_final_failure");
        DuckBgm(3.5f);
    }
    public void PlayItemUse() => PlaySfx("14_item_use", 0.85f);

    /// <summary>按金额正负播盈亏音，超过阈值用“大赚/大亏”。</summary>
    public void PlayMoneyChange(decimal delta, decimal bigThreshold = 100m)
    {
        if (delta == 0m) return;
        bool gain = delta > 0m;
        bool big = System.Math.Abs(delta) >= bigThreshold;
        if (gain) { if (big) PlayBigProfit(); else PlayProfit(); }
        else { if (big) PlayBigLoss(); else PlayLoss(); }
    }

    // ---------------- 音量 ----------------

    public void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        ApplyVolumes();
        PlayerPrefs.SetFloat(PrefMusic, musicVolume);
        PlayerPrefs.Save();
    }

    public void SetSfxVolume(float value)
    {
        sfxVolume = Mathf.Clamp01(value);
        ApplyVolumes();
        PlayerPrefs.SetFloat(PrefSfx, sfxVolume);
        PlayerPrefs.Save();
    }

    private void ApplyVolumes()
    {
        if (bgmSource != null) bgmSource.volume = musicVolume * (ducking ? DuckFactor : 1f);
        if (sfxSource != null) sfxSource.volume = sfxVolume;
    }

    // ---------------- 结局音效时压低 BGM ----------------

    private const float DuckFactor = 0.25f;
    private float duckUntil = -1f;
    private bool ducking;

    /// <summary>播结局音效时把 BGM 压到 25%，过一会儿淡回来。</summary>
    public void DuckBgm(float seconds = 3.5f)
    {
        duckUntil = Time.unscaledTime + Mathf.Max(0.2f, seconds);
        ducking = true;
        ApplyVolumes();
    }

    private void Update()
    {
        if (!ducking) return;

        if (Time.unscaledTime >= duckUntil)
        {
            ducking = false;
            duckUntil = -1f;
            ApplyVolumes();
        }
    }

    private bool TryGetClip(string name, out AudioClip clip)
    {
        if (clips.TryGetValue(name, out clip)) return true;
        // 没按约定命名时，退化成“名字里包含关键字”
        foreach (var kv in clips)
        {
            if (kv.Key.Contains(name))
            {
                clip = kv.Value;
                return true;
            }
        }
        return false;
    }
}
