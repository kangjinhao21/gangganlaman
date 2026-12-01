using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 债务 HUD：运行时生成（不改场景），显示欠款、到期日，并提供还款按钮。
/// 由 GameRoot 自动挂载并 Bind，不需要手动接线。
/// </summary>
public class DebtHud : MonoBehaviour
{
    [SerializeField] private Vector2 offset = new Vector2(-24f, -24f);
    [SerializeField] private Vector2 size = new Vector2(260f, 92f);

    private DebtController debt;
    private StockController economy;
    private TMP_Text label;
    private Button repayButton;

    public void Bind(DebtController debtController, StockController stockController)
    {
        debt = debtController;
        economy = stockController;
    }

    private void Start()
    {
        if (debt == null) debt = FindAnyObjectByType<DebtController>();
        if (economy == null) economy = StockController.Instance;
        if (debt == null) { enabled = false; return; }

        Build();
        debt.OnDebtChanged += Refresh;
        debt.OnBankrupt += HandleBankrupt;
        Refresh(debt.Debt);
    }

    private void OnDestroy()
    {
        if (debt == null) return;
        debt.OnDebtChanged -= Refresh;
        debt.OnBankrupt -= HandleBankrupt;
    }

    private void Build()
    {
        // Canvas
        var canvasGo = new GameObject("DebtHudCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 背景板
        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasGo.transform, false);
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(1f, 1f);
        panelRect.pivot = new Vector2(1f, 1f);
        panelRect.anchoredPosition = offset;
        panelRect.sizeDelta = size;
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        // 文本
        var textGo = new GameObject("DebtText", typeof(RectTransform));
        textGo.transform.SetParent(panel.transform, false);
        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.45f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.offsetMin = new Vector2(12f, 0f);
        textRect.offsetMax = new Vector2(-12f, -8f);

        label = textGo.AddComponent<TextMeshProUGUI>();
        label.fontSize = 20f;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.text = "欠款加载中…";

        // 还款按钮
        var buttonGo = new GameObject("RepayButton", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(panel.transform, false);
        var buttonRect = buttonGo.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0f, 0f);
        buttonRect.anchorMax = new Vector2(1f, 0.45f);
        buttonRect.offsetMin = new Vector2(12f, 8f);
        buttonRect.offsetMax = new Vector2(-12f, 0f);

        buttonGo.GetComponent<Image>().color = new Color(0.22f, 0.55f, 0.35f, 0.95f);
        repayButton = buttonGo.GetComponent<Button>();
        repayButton.onClick.AddListener(RepayAll);

        var buttonTextGo = new GameObject("Text", typeof(RectTransform));
        buttonTextGo.transform.SetParent(buttonGo.transform, false);
        var buttonTextRect = buttonTextGo.GetComponent<RectTransform>();
        buttonTextRect.anchorMin = Vector2.zero;
        buttonTextRect.anchorMax = Vector2.one;
        buttonTextRect.offsetMin = Vector2.zero;
        buttonTextRect.offsetMax = Vector2.zero;

        var buttonText = buttonTextGo.AddComponent<TextMeshProUGUI>();
        buttonText.fontSize = 18f;
        buttonText.color = Color.white;
        buttonText.alignment = TextAlignmentOptions.Center;
        buttonText.text = "全额还款";
    }

    private void Refresh(decimal amount)
    {
        if (label == null) return;

        int left = Mathf.Max(0, debt.DueDay - debt.Day);
        label.text = debt.IsBankrupt
            ? "已破产"
            : $"欠款 ¥{amount:0.00}    距到期 {left} 天";

        if (repayButton != null)
            repayButton.interactable = !debt.IsBankrupt && amount > 0m &&
                                       economy != null && economy.Money >= amount;
    }

    private void RepayAll()
    {
        if (debt == null) return;
        if (!debt.Repay(debt.Debt))
            Debug.Log("[Debt] 现金不足，无法全额还款。");
    }

    private void HandleBankrupt()
    {
        if (label != null) label.text = "已破产";
        if (repayButton != null) repayButton.interactable = false;
    }
}
