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

    [Header("夜间整体色调（乘在处理范围内的所有 UI 上）")]
    [SerializeField] private bool tintUI = true;
    [Tooltip("乘算系数：越小越暗，偏蓝就把 B 留高")]
    [SerializeField] private Color nightUiTint = new Color(0.58f, 0.62f, 0.86f, 1f);

    [Header("作用范围")]
    [Tooltip("留空则用本物体所在的 Canvas；只处理这个根节点下的 Graphic")]
    [SerializeField] private Transform tintRoot;

    [Header("时间过半的判定")]
    [Range(0.1f, 0.9f)]
    [SerializeField] private float nightThreshold = 0.5f;

    private bool isNight;
    private readonly List<Graphic> tinted = new List<Graphic>();
    private readonly List<Color> originalColors = new List<Color>();
    private bool collected;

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

        ApplyUiTint(night);
    }

    private void ApplyUiTint(bool night)
    {
        if (!tintUI) return;

        // 角色窗口单独叠色（不参与整体乘算，避免叠两次）
        if (portraitBackground != null)
            portraitBackground.color = night ? nightTint : dayTint;

        Transform root = tintRoot != null ? tintRoot : ResolveRoot();
        if (root == null) return;

        if (!collected)
        {
            tinted.Clear();
            originalColors.Clear();
            foreach (var g in root.GetComponentsInChildren<Graphic>(true))
            {
                if (g == null || g == portraitBackground) continue;
                tinted.Add(g);
                originalColors.Add(g.color);
            }
            collected = true;
        }

        for (int i = 0; i < tinted.Count; i++)
        {
            var g = tinted[i];
            if (g == null) continue;
            Color baseColor = originalColors[i];
            if (night)
            {
                g.color = new Color(
                    baseColor.r * nightUiTint.r,
                    baseColor.g * nightUiTint.g,
                    baseColor.b * nightUiTint.b,
                    baseColor.a);
            }
            else
            {
                g.color = baseColor;
            }
        }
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
        collected = false;
        Refresh(true);
    }
}
