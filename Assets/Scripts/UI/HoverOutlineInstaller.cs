using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 给场景里所有可点的控件（Button）自动挂上：
///   HoverOutline —— 悬停描边
///   UiHoverEffect —— 悬停放大 / 点击让立绘弹一下
/// 包含运行时才生成出来的卡牌，所以卡牌中途生成也能生效。
/// 挂在任意常驻物体上即可，不需要手动一个个拖。
/// </summary>
[DisallowMultipleComponent]
public class HoverOutlineInstaller : MonoBehaviour
{
    [Tooltip("只在这些人底下找；留空则全场扫描")]
    [SerializeField] private RectTransform[] roots;

    [Tooltip("多久扫一次（秒），给运行时新生成的卡牌用")]
    [SerializeField] private float scanInterval = 0.5f;

    [Tooltip("是否同时挂悬停放大")]
    [SerializeField] private bool addHoverScale = true;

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

        if (addHoverScale && button.GetComponent<UiHoverEffect>() == null)
            button.gameObject.AddComponent<UiHoverEffect>();
    }
}
