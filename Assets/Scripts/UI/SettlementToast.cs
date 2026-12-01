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
    [SerializeField] private Color gainColor = new Color(0.55f, 0.9f, 0.55f);
    [SerializeField] private Color lossColor = new Color(1f, 0.62f, 0.5f);

    [Header("文案（占位：{0} 天数 {1} 收盘价 {2} 清仓股数 {3} 生活费 {4} 结余现金）")]
    [SerializeField] private string format =
        "第 {0} 天结算　收盘 ¥{1:0.00}　清仓 {2} 股　生活费 -¥{3}　结余 ¥{4:0.00}";

    private GameBridge bridge;
    private float timer;
    private bool showing;

    private void Awake()
    {
        if (root == null) root = gameObject;

        bridge = FindAnyObjectByType<GameBridge>();
        if (bridge != null)
        {
            bridge.SettlementCompleted += HandleSettlement;
        }

        if (root != gameObject) root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (bridge != null) bridge.SettlementCompleted -= HandleSettlement;
    }

    private void Update()
    {
        if (!showing) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        showing = false;
        if (root != null) root.SetActive(false);
    }

    private void HandleSettlement(IntegrationSettlementSnapshot snapshot)
    {
        if (snapshot == null || label == null) return;

        label.text = string.Format(format,
            snapshot.Day, snapshot.ClosingPrice, snapshot.SharesLiquidated, snapshot.Charge, snapshot.CashAfter);

        label.color = snapshot.CashAfter >= snapshot.CashBefore ? gainColor : lossColor;

        if (root != null) root.SetActive(true);
        timer = holdSeconds;
        showing = true;
    }

    /// <summary>外部想立刻关掉时调这个（例如进入下一天）。</summary>
    public void Hide()
    {
        showing = false;
        if (root != null) root.SetActive(false);
    }
}
