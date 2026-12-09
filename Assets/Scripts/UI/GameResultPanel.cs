using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Kurumi.Save;

/// <summary>
/// 结局面板：三种结局
/// 1) 暴富结局（分支结局）：还清债务，且手上的钱达到 richThreshold
/// 2) 普通胜利：还清债务
/// 3) 失败（破产）：债务到期还不上
/// 按你的习惯，UI 全部在场景里搭好、拖引用，脚本不生成任何控件。
/// </summary>
public class GameResultPanel : MonoBehaviour
{
    /// <summary>通关标记：主菜单读这个决定用不用胜利背景。</summary>
    public const string MainMenuVictoryKey = "menu_victory_unlocked";

    public enum EndingKind
    {
        NormalVictory,
        RichVictory,
        Bankruptcy
    }

    [Header("面板引用（拖场景里的物体）")]
    [Tooltip("面板根节点，平时隐藏。留空则用脚本所在物体")]
    [SerializeField] private GameObject root;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [Tooltip("可选：面板下方的按钮，结局后回到开始菜单")]
    [SerializeField] private Button restartButton;

    [Header("数据来源（留空会自动在场景里找）")]
    [SerializeField] private DebtController debtController;
    [SerializeField] private StockController stockController;

    [Header("分支结局阈值")]
    [Tooltip("还清债务后，手上剩余的钱达到这个数就进入暴富分支结局")]
    [SerializeField] private decimal richThreshold = 10000m;

    [Header("文案")]
    [SerializeField] private string victoryTitle = "债务还清！";
    [SerializeField] private string victoryBodyFormat = "你在第 {0} 天还清了全部债务，手上还剩 ¥{1:0.00}。";

    [SerializeField] private string richTitle = "暴富结局";
    [SerializeField] private string richBodyFormat = "第 {0} 天，你不光还清了全部债务，还剩下 ¥{1:0.00}。\n你不再是那个被债务追着跑的人，这次是钱在追你。";

    [SerializeField] private string bankruptTitle = "破产了……";
    [SerializeField] private string bankruptBodyFormat = "第 {0} 天债务到期，你还有 ¥{1:0.00} 没还上。";

    [Header("结局 CG（从 Resources/EndingCG 按名字加载）")]
    [System.NonSerialized] private Image backgroundImage;
    private static readonly Color cgTint = new Color(0.78f, 0.78f, 0.82f, 1f);
    private const string FailureCgPath = "EndingCG/end_failure";
    private const string NormalCgPath = "EndingCG/end_normal";
    private const string RichCgPath = "EndingCG/end_rich";

    [Header("颜色")]
    [SerializeField] private Color victoryColor = new Color(0.55f, 0.9f, 0.55f);
    [SerializeField] private Color richColor = new Color(1f, 0.85f, 0.35f);
    [SerializeField] private Color bankruptColor = new Color(0.95f, 0.4f, 0.4f);

    public EndingKind LastEnding { get; private set; }

    /// <summary>有结局面板正在显示时，暂停菜单不再响应 ESC（避免叠在上面）。</summary>
    public static bool AnyShown { get; private set; }

    private void Awake()
    {
        // 静态标记跟着场景走：重开一局/回主菜单再进游戏时，上一局的"结局面板已显示"
        // 会残留成 true，导致立绘的颜艺切换被卡住（只显示默认图）。
        AnyShown = false;
        GameSession.Reset();

        if (root == null) root = gameObject;
        if (debtController == null) debtController = FindAnyObjectByType<DebtController>();
        if (stockController == null) stockController = FindAnyObjectByType<StockController>();

        if (restartButton != null) restartButton.onClick.AddListener(BackToMainMenu);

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
        AnyShown = false;
        GameSession.Reset();

        if (debtController == null) return;
        debtController.OnVictory -= HandleVictory;
        debtController.OnBankrupt -= HandleBankrupt;
    }

    private void HandleVictory()
    {
        int day = debtController != null ? debtController.Day : 1;
        decimal money = stockController != null ? stockController.Money : 0m;

        if (money >= richThreshold)
        {
            LastEnding = EndingKind.RichVictory;
            Show(richTitle, string.Format(richBodyFormat, day, money), richColor);
            return;
        }

        LastEnding = EndingKind.NormalVictory;
        Show(victoryTitle, string.Format(victoryBodyFormat, day, money), victoryColor);
    }

    private void HandleBankrupt()
    {
        int day = debtController != null ? debtController.Day : 1;
        decimal debt = debtController != null ? debtController.Debt : 0m;

        LastEnding = EndingKind.Bankruptcy;
        Show(bankruptTitle, string.Format(bankruptBodyFormat, day, debt), bankruptColor);
    }

    /// <summary>
    /// I05：外部（例如利息吃穿、贷款失败）直接给结局时用这个。
    /// 旧入口 Show() 依赖 LastEnding，默认值恰好是 NormalVictory，
    /// 结果破产结局会走成"胜利"：解锁模式 + 播放胜利音效 + 换主菜单胜利背景。
    /// </summary>
    public void ShowEnding(EndingKind kind, string title, string body, Color titleColor)
    {
        LastEnding = kind;
        Show(title, body, titleColor);
    }

    public void Show(string title, string body, Color titleColor)
    {
        // 通关时先解锁下一档天数模式（7 → 21 → 60 → 365 → 无限），文案要用到返回值
        int unlockedDays = 0;
        if (LastEnding != EndingKind.Bankruptcy)
        {
            unlockedDays = Kurumi.Core.GameMode.MarkCleared(Kurumi.Core.GameMode.Selected);
        }

        ApplyEndingCg(LastEnding);

        if (titleText != null)
        {
            titleText.text = title;
            titleText.color = titleColor;
        }
        if (bodyText != null)
        {
            string suffix = unlockedDays > 0
                ? "\n\n\u5df2\u89e3\u9501\u300c" + Kurumi.Core.GameMode.Label(unlockedDays)
                  + "\u300d\u6a21\u5f0f\uff1a\u56de\u5230\u4e3b\u83dc\u5355\u70b9\u300c\u65b0\u6e38\u620f\u300d\u53ef\u9009\u62e9\u5929\u6570"
                : "";
            bodyText.text = body + suffix;
        }
        if (restartButton != null) restartButton.gameObject.SetActive(true);
        if (AudioManager.Instance != null)
        {
            if (LastEnding == EndingKind.Bankruptcy) AudioManager.Instance.PlayFailure();
            else AudioManager.Instance.PlayVictory();
        }

        // 通关过一次，主菜单就永久换成胜利背景
        if (LastEnding != EndingKind.Bankruptcy)
        {
            PlayerPrefs.SetInt(MainMenuVictoryKey, 1);
            PlayerPrefs.Save();
        }
        AnyShown = true;
        // 业务级终局位：A 的 AInteractionGate 接进来后直接读这个，不用猜面板显不显示
        GameSession.SetOver(LastEnding.ToString());
        SetGateGameOver(true);
        root.SetActive(true);
    }

    /// <summary>按结局换背景 CG：失败/普通胜利/暴富各一张。</summary>
    private void ApplyEndingCg(EndingKind kind)
    {
        if (backgroundImage == null)
        {
            // 面板根节点通常才是那张全屏遮罩，脚本本身可能挂在一个空物体上
            if (root != null) backgroundImage = root.GetComponent<Image>();
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
            if (backgroundImage == null)
            {
                var searchRoot = root != null ? root.transform : transform;
                foreach (var img in searchRoot.GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject.name.Contains("背景")) { backgroundImage = img; break; }
                }
            }
        }
        if (backgroundImage == null)
        {
            Debug.LogWarning("[GameResultPanel] 找不到可以铺 CG 的 Image");
            return;
        }

        string path = kind == EndingKind.Bankruptcy ? FailureCgPath
                    : kind == EndingKind.RichVictory ? RichCgPath
                    : NormalCgPath;
        Sprite cg = Resources.Load<Sprite>(path);
        if (cg == null) return;

        backgroundImage.sprite = cg;
        backgroundImage.type = Image.Type.Simple;
        backgroundImage.preserveAspect = false;
        Color tint = cgTint;
        tint.a = 1f;
        backgroundImage.color = tint;

        if (bodyText != null) bodyText.color = new Color(1f, 0.97f, 0.93f, 1f);
    }

    public void Hide()
    {
        AnyShown = false;
        GameSession.Reset();
        SetGateGameOver(false);
        root.SetActive(false);
    }

    /// <summary>通知 A 的交互锁：终局后除了结局界面别的都不许点。</summary>
    private static void SetGateGameOver(bool value)
    {
        var gate = UnityEngine.Object.FindAnyObjectByType<AInteractionGate>();
        if (gate != null) gate.SetGameOver(value);
    }

    /// <summary>
    /// 结局按钮：回开始菜单（开始菜单里的「继续游戏」会读最近的存档）。
    /// </summary>
    public void BackToMainMenu()
    {
        Time.timeScale = 1f;
        MenuReturn.FromPause = false;
        SceneManager.LoadScene(MenuReturn.MainMenuSceneName);
    }

    /// <summary>兼容旧调用：效果等同于回开始菜单。</summary>
    public void Restart() => BackToMainMenu();
}
