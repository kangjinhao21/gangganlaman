using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 白天 / 夜晚主题切换：当日时间过半时把大背景换成夜晚图，角色窗口的底图也跟着变。
/// 只改 Sprite 和颜色，不动任何布局，所有引用都在 Inspector 里拖。
/// </summary>
public class DayNightTheme : MonoBehaviour
{
    [Header("场景引用")]
    [SerializeField] private Image backgroundImage;      // 大背景（DesktopRoot 上的 Image）
    [SerializeField] private Image portraitBackground;   // 角色窗口里的底图

    [Header("素材")]
    [SerializeField] private Sprite daySprite;
    [SerializeField] private Sprite nightSprite;

    [Header("角色窗口没有夜景图时，用白天图 + 夜色叠加")]
    [SerializeField] private Color dayTint = Color.white;
    [SerializeField] private Color nightTint = new Color(0.52f, 0.58f, 0.82f, 1f);

    [Header("时间过半的判定")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float nightThreshold = 0.5f;

    private bool isNight;

    private void Start()
    {
        Refresh(true);
    }

    private void Update()
    {
        Refresh(false);
    }

    private void Refresh(bool force)
    {
        var clock = TimeController.Instance;
        if (clock == null) return;

        bool night = clock.DailyMax > 0 &&
                     clock.Remaining <= Mathf.CeilToInt(clock.DailyMax * nightThreshold);

        if (!force && night == isNight) return;
        isNight = night;

        if (backgroundImage != null)
        {
            if (night && nightSprite != null) backgroundImage.sprite = nightSprite;
            else if (!night && daySprite != null) backgroundImage.sprite = daySprite;
        }

        if (portraitBackground != null)
        {
            // 角色窗口直接叠夜色，避免额外准备一张夜景图
            portraitBackground.color = night ? nightTint : dayTint;
        }
    }

    /// <summary>读档 / 重开时强制按当前时间重新判定一次。</summary>
    public void ForceRefresh()
    {
        Refresh(true);
    }
}
