using System.Collections.Generic;
using GH.Game.UI;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 给场景里所有可点的控件自动补上：
///   HoverOutline —— 悬停描边 + 点击让立绘弹一下（所有按钮、卡牌）
///   UIPressEffect —— 悬停放大 / 按下回缩（普通按钮；卡牌的缩放在 UICardDeal 里处理）
/// 包含运行时才生成出来的卡牌，所以卡牌中途生成也能生效。
/// </summary>
[DisallowMultipleComponent]
public class HoverOutlineInstaller : MonoBehaviour
{
    [Tooltip("只在这些人底下找；留空则全场扫描")]
    [SerializeField] private RectTransform[] roots;

    [Tooltip("多久扫一次（秒），给运行时新生成的卡牌用")]
    [SerializeField] private float scanInterval = 0.5f;

    [Tooltip("是否给普通按钮挂悬停放大（卡牌由 UICardDeal 自己处理）")]
    [SerializeField] private bool addPressEffect = true;

    private readonly HashSet<Button> done = new HashSet<Button>();
    private float nextScan;

    private void Start()
    {
        Scan();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        Scan();
    }

    private void Scan()
    {
        nextScan = Time.unscaledTime + Mathf.Max(0.1f, scanInterval);

        if (roots != null && roots.Length > 0)
        {
            foreach (var root in roots)
            {
                if (root == null) continue;
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                    Attach(button);
            }
        }
        else
        {
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include))
                Attach(button);
        }
    }

    private void Attach(Button button)
    {
        if (button == null) return;
        if (!done.Add(button)) return;

        // 描边默认描 Button 的 targetGraphic（卡牌就是牌面图），
        // 这样描边和点击区域完全对齐。
        if (button.GetComponent<HoverOutline>() == null)
        {
            var hover = button.gameObject.AddComponent<HoverOutline>();
            hover.SetTarget(button.targetGraphic);
        }

        // 卡牌自己（UICardDeal / CardFaceFlip）负责缩放，别再加第二个改缩放的组件
        bool isCard = button.GetComponent<UICardDeal>() != null
                      || button.GetComponent<CardFaceFlip>() != null;
        if (!addPressEffect || isCard) return;

        if (button.GetComponent<UIPressEffect>() == null)
            button.gameObject.AddComponent<UIPressEffect>();
    }
}
