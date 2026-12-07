using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 把一根 Slider 接到 AudioManager 的音量上：有 AudioManager 就用它，
/// 没有就先存到 PlayerPrefs，等 AudioManager 起来再读。
/// </summary>
[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour
{
    public enum Channel { Music, Sfx }

    [SerializeField] private Channel channel = Channel.Music;
    [SerializeField] private TMPro.TMP_Text valueLabel;

    private Slider slider;
    private bool ready;

    private void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
    }

    private void OnEnable()
    {
        float value = LoadValue();
        slider.SetValueWithoutNotify(value);
        UpdateLabel(value);
        slider.onValueChanged.AddListener(HandleChanged);
        ready = true;
    }

    private void OnDisable()
    {
        if (ready) slider.onValueChanged.RemoveListener(HandleChanged);
        ready = false;
    }

    private void Start()
    {
        // 等 AudioManager 起来之后再用真实音量对齐一次
        float value = LoadValue();
        slider.SetValueWithoutNotify(value);
        UpdateLabel(value);
    }

    private void HandleChanged(float value)
    {
        UpdateLabel(value);
        if (AudioManager.Instance != null)
        {
            if (channel == Channel.Music) AudioManager.Instance.SetMusicVolume(value);
            else AudioManager.Instance.SetSfxVolume(value);
        }
        else
        {
            PlayerPrefs.SetFloat(Key, value);
        }
    }

    private string Key => channel == Channel.Music ? "audio_music_volume" : "audio_sfx_volume";

    private float LoadValue()
    {
        if (AudioManager.Instance != null)
            return channel == Channel.Music ? AudioManager.Instance.MusicVolume : AudioManager.Instance.SfxVolume;
        return PlayerPrefs.GetFloat(Key, channel == Channel.Music ? 0.6f : 0.8f);
    }

    private void UpdateLabel(float value)
    {
        if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(value * 100f) + "%";
    }
}
