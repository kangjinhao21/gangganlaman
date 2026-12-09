using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 白天 / 夜晚主题：时间过半时把大背景换成夜晚图，并让整套界面色调偏蓝偏深。
/// 做法是给每个 Graphic（Image / TMP 文字）乘一个夜色系数，白天按原色还原，
/// 不新增任何遮罩物体，也不改布局。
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

    [Header("角色窗口的昼 / 夜底图（有夜景图就直接换图，不再叠色）")]
    [SerializeField] private Sprite portraitDaySprite;
    [SerializeField] private Sprite portraitNightSprite;

    [Header("夜间整体色调（乘在处理范围内的所有 UI 上）")]
    [SerializeField] private bool tintUI = true;
    [Tooltip("乘算系数：越小越暗，偏蓝就把 B 留高")]
    [SerializeField] private Color nightUiTint = new Color(0.58f, 0.62f, 0.86f, 1f);

    [Header("道具按钮（商店 / 背包）的夜间色调")]
    [Tooltip("道具条目是打开面板时才实例化的，所以要单独给更强一点的蓝色")]
    [SerializeField] private Color nightItemTint = new Color(0.40f, 0.55f, 0.98f, 1f);

    [Header("作用范围")]
    [Tooltip("留空则用本物体所在的 Canvas；只处理这个根节点下的 Graphic")]
    [SerializeField] private Transform tintRoot;

    [Header("时间过半的判定")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float nightThreshold = 0.5f;

    private bool isNight;

    /// <summary>当前是否处于夜间（供事件池等外部系统查询）。</summary>
    public static bool IsNight { get; private set; }
    private float lastApplyTime = -10f;
    private readonly Dictionary<Graphic, Color> originals = new Dictionary<Graphic, Color>();

    private void Start()
    {
        Refresh(true);
    }

    private void Update()
    {
        Refresh(false);

        // 商店 / 背包的道具是打开面板时才实例化的，夜里新生成的要补上色
        if (isNight && Time.unscaledTime - lastApplyTime > 0.5f)
            ApplyUiTint(true);
    }

    private void Refresh(bool force)
    {
        var clock = TimeController.Instance;
        if (clock == null) return;

        bool night = clock.DailyMax > 0 &&
                     clock.Remaining <= Mathf.CeilToInt(clock.DailyMax * nightThreshold);

        if (!force && night == isNight) return;
        IsNight = night;
        isNight = night;

        if (backgroundImage != null)
        {
            if (night && nightSprite != null) backgroundImage.sprite = nightSprite;
            else if (!night && daySprite != null) backgroundImage.sprite = daySprite;
        }

        ApplyUiTint(night);

        // 背景音乐跟着昼夜走
        if (AudioManager.Instance != null) AudioManager.Instance.SetNight(night);
    }

    private void ApplyUiTint(bool night)
    {
        lastApplyTime = Time.unscaledTime;
        if (!tintUI) return;

        // 角色窗口：优先换夜景图；换图之后仍然叠夜色，
        // 这样夜景图里自带的边框也跟整套 UI 一样偏蓝偏深，不会突兀。
        if (portraitBackground != null)
        {
            if (portraitNightSprite != null && portraitDaySprite != null)
            {
                portraitBackground.sprite = night ? portraitNightSprite : portraitDaySprite;
                portraitBackground.color = night ? nightTint : Color.white;
            }
            else
            {
                portraitBackground.color = night ? nightTint : dayTint;
            }
        }

        Transform root = tintRoot != null ? tintRoot : ResolveRoot();
        if (root == null) return;

        // 每次都按当前节点重新遍历：卡牌是每天重新实例化的，
        // 只缓存一次的话新卡拿不到颜色。
        var alive = new List<Graphic>();
        foreach (var g in root.GetComponentsInChildren<Graphic>(true))
        {
            if (g == null || g == portraitBackground) continue;
            alive.Add(g);

            if (!originals.ContainsKey(g))
            {
                // 第一次见到它：此刻是白天色（新卡在白天生成），当成原色存起来
                originals[g] = g.color;
            }

            Color baseColor = originals[g];
            Color tint = IsItemButton(g) ? nightItemTint : nightUiTint;
            g.color = night
                ? new Color(
                    baseColor.r * tint.r,
                    baseColor.g * tint.g,
                    baseColor.b * tint.b,
                    baseColor.a)
                : baseColor;
        }

        // 清掉已销毁的键，避免字典越攒越大
        if (originals.Count > alive.Count * 2)
        {
            var stale = new List<Graphic>();
            foreach (var kv in originals)
                if (kv.Key == null) stale.Add(kv.Key);
            foreach (var k in stale) originals.Remove(k);
        }
    }

    /// <summary>判断这个 Graphic 是不是商店 / 背包里的道具按钮。</summary>
    private bool IsItemButton(Graphic graphic)
    {
        if (graphic.GetComponentInParent<ShopItems>(true) != null) return true;
        if (graphic.GetComponentInParent<BackpackItems>(true) != null) return true;
        return false;
    }

    private Transform ResolveRoot()
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas != null) return canvas.transform;
        return transform;
    }

    /// <summary>读档 / 重开时强制按当前时间重新判定一次。</summary>
    public void ForceRefresh()
    {
        Refresh(true);
    }
}
