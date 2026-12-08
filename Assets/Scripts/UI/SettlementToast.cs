using Kurumi.Integration;
using TMPro;
using UnityEngine;

/// <summary>
/// 每日结算提示条：结束当天时弹一条，把"今天收盘价、清仓股数、生活费、结余现金"念给玩家听。
/// 和别的面板一样，UI 全部在场景里搭好、拖引用，脚本不生成任何控件。
/// 挂法：挂在常驻物体上（例如 Controllers/SettlementToastHost），
/// root 拖那个平时隐藏的提示条，label 拖提示条里的 TMP 文字。
/// </summary>
public class SettlementToast : MonoBehaviour
{
    [Header("引用（常驻物体上）")]
    [Tooltip("提示条根节点，平时隐藏。留空则用脚本所在物体")]
    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI label;

    [Header("表现")]
    [Tooltip("停留秒数")]
    [SerializeField] private float holdSeconds = 3.5f;
    [SerializeField] private Color gainColor = new Color(1f, 0.93f, 0.76f);
    [SerializeField] private Color lossColor = new Color(1f, 0.62f, 0.5f);

    [Header("文案（占位：{0} 天数 {1} 收盘价 {2} 清仓股数 {3} 生活费 {4} 结余现金）")]
    [SerializeField] private string format =
        "第 {0} 天结算　收盘 ¥{1:0.00}　清仓 {2} 股　生活费 -¥{3}　结余 ¥{4:0.00}";

    private static SettlementToast instance;
    private GameBridge bridge;
    private float timer;
    private bool showing;
    private IntegrationSettlementSnapshot queued;

    private void Awake()
    {
        instance = this;
        if (root == null) root = gameObject;

        bridge = FindAnyObjectByType<GameBridge>();
        if (bridge != null)
        {
            // 结算分两步：SettlementCompleted 是"钱已经扣了"，
            // SettlementReadyForDisplay 才是"阅读/演出都结束了，可以给玩家看"。
            // 提示条必须等后者，否则会被遮罩挡在后面直接消失。
            bridge.SettlementReadyForDisplay += HandleSettlement;
        }

        if (root != gameObject) root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (bridge != null) bridge.SettlementReadyForDisplay -= HandleSettlement;
    }

    private void Update()
    {
        // 打工演出还没播完时先憋着，等演完再弹
        if (queued != null)
        {
            if (IsWorkPlaying()) return;
            var snapshot = queued;
            queued = null;
            Show(snapshot);
            return;
        }

        if (!showing) return;

        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;

        showing = false;
        if (root != null) root.SetActive(false);
    }

    private static bool IsWorkPlaying()
    {
        var panels = FindObjectsByType<WorkPanel>(FindObjectsInactive.Exclude);
        foreach (var panel in panels)
            if (panel != null && panel.IsWorking) return true;
        return false;
    }

    private void HandleSettlement(IntegrationSettlementSnapshot snapshot)
    {
        if (snapshot == null || label == null) return;

        // 演出中先排队，Update 里等它结束再弹
        if (IsWorkPlaying())
        {
            queued = snapshot;
            return;
        }

        Show(snapshot);
    }

    private void Show(IntegrationSettlementSnapshot snapshot)
    {
        label.text = string.Format(format,
            snapshot.Day, snapshot.ClosingPrice, snapshot.SharesLiquidated, snapshot.Charge, snapshot.CashAfter);

        label.color = snapshot.CashAfter >= snapshot.CashBefore ? gainColor : lossColor;

        if (root != null) root.SetActive(true);
        timer = holdSeconds;
        showing = true;
    }

    /// <summary>
    /// 复用同一条提示条弹一句话（道具生效、返还金额之类的即时反馈）。
    /// 场景里没有提示条时静默跳过，不影响主流程。
    /// </summary>
    public static void Notify(string message, bool good = true)
    {
        if (instance == null || instance.label == null || string.IsNullOrEmpty(message)) return;

        if (Kurumi.UI.UiKit.Font != null)
        {
            // 提示条原本挂的是拉丁字体，中文会显示成方框
            instance.label.font = Kurumi.UI.UiKit.Font;
        }

        instance.queued = null;
        instance.label.text = message;
        instance.label.color = good ? instance.gainColor : instance.lossColor;

        if (instance.root != null)
        {
            instance.root.SetActive(true);

            // 弹出动画可能把缩放/透明度留在 0，手动复位一次，保证这一句一定看得见
            instance.root.transform.localScale = Vector3.one;
            instance.root.transform.SetAsLastSibling();   // 压在最上层，别被其它面板盖住
            var group = instance.root.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
        }

        instance.timer = Mathf.Max(instance.holdSeconds, 2.5f);
        instance.showing = true;
    }

    /// <summary>外部想立刻关掉时调这个（例如进入下一天）。</summary>
    public void Hide()
    {
        showing = false;
        if (root != null) root.SetActive(false);
    }
}
