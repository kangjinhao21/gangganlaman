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
    private float sfxCooldown;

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

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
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
            currentBgm = "";
            return;
        }

        currentBgm = clipName;
        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
    }

    public void StopBgm()
    {
        currentBgm = "";
        bgmSource.Stop();
    }

    // ---------------- 音效 ----------------

    public void PlaySfx(string clipName, float volumeScale = 1f)
    {
        // 防止同一帧里翻牌/结算叠成噪音
        if (Time.unscaledTime - sfxCooldown < 0.02f) return;
        sfxCooldown = Time.unscaledTime;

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
    public void PlayVictory() => PlaySfx("09_final_victory");
    public void PlayFailure() => PlaySfx("10_final_failure");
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
        if (bgmSource != null) bgmSource.volume = musicVolume;
        if (sfxSource != null) sfxSource.volume = sfxVolume;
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
