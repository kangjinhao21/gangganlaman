using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 结算 / 结局面板：还清债务 → 胜利；债务到期还不上 → 破产。
/// 按你的习惯，UI 全部在场景里搭好、拖引用，脚本不生成任何控件。
/// 挂法：做个空物体或直接挂面板根节点，把下面几个字段拖上。
/// </summary>
public class GameResultPanel : MonoBehaviour
{
    [Header("面板引用（拖场景里的物体）")]
    [Tooltip("面板根节点，平时隐藏。留空则用脚本所在物体")]
    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [Tooltip("可选：重开一局的按钮")]
    [SerializeField] private Button restartButton;

    [Header("数据来源（留空会自动在场景里找）")]
    [SerializeField] private DebtController debtController;
    [SerializeField] private StockController stockController;

    [Header("文案")]
    [SerializeField] private string victoryTitle = "债务还清！";
    [SerializeField] private string bankruptTitle = "破产了……";
    [SerializeField] private string victoryBodyFormat = "你在第 {0} 天还清了全部债务，手上还剩 ¥{1:0.00}。";
    [SerializeField] private string bankruptBodyFormat = "第 {0} 天债务到期，你还有 ¥{1:0.00} 没还上。";

    private void Awake()
    {
        if (root == null) root = gameObject;
        if (debtController == null) debtController = FindAnyObjectByType<DebtController>();
        if (stockController == null) stockController = FindAnyObjectByType<StockController>();

        if (restartButton != null) restartButton.onClick.AddListener(Restart);

        // 订阅放在 Awake：面板根节点可能就是本物体，SetActive(false) 之后 Start 不会再跑
        if (debtController != null)
        {
            debtController.OnVictory += HandleVictory;
            debtController.OnBankrupt += HandleBankrupt;
        }
        else
        {
            Debug.LogWarning("[Result] 场景里没有 DebtController，结局面板不会触发。");
        }

        root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (debtController == null) return;
        debtController.OnVictory -= HandleVictory;
        debtController.OnBankrupt -= HandleBankrupt;
    }

    private void HandleVictory()
    {
        int day = debtController != null ? debtController.Day : 1;
        decimal money = stockController != null ? stockController.Money : 0m;
        Show(victoryTitle, string.Format(victoryBodyFormat, day, money), new Color(0.55f, 0.9f, 0.55f));
    }

    private void HandleBankrupt()
    {
        int day = debtController != null ? debtController.Day : 1;
        decimal debt = debtController != null ? debtController.Debt : 0m;
        Show(bankruptTitle, string.Format(bankruptBodyFormat, day, debt), new Color(0.95f, 0.4f, 0.4f));
    }

    public void Show(string title, string body, Color titleColor)
    {
        if (titleText != null)
        {
            titleText.text = title;
            titleText.color = titleColor;
        }
        if (bodyText != null) bodyText.text = body;
        if (restartButton != null) restartButton.gameObject.SetActive(true);
        root.SetActive(true);
    }

    public void Hide() => root.SetActive(false);

    public void Restart()
    {
        // 重开当前场景；如果以后有开始菜单，改成加载菜单场景
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
