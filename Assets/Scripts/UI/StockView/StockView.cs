using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Button = UnityEngine.UI.Button;

public class StockView : MonoBehaviour
{
    public StockController stockController; 
    // 买入数量输入框
    public TMP_InputField buyStockInput;
    // 卖出数量输入框
    public TMP_InputField sellStockInput;

    // 买入按钮
    public Button buyButton;
    // 买入25%按钮
    public Button buyChose25Button;
    // 买入50%按钮
    public Button buyChose50Button;
    // 买入75%按钮
    public Button buyChose75Button;
    // 买入100%按钮（全部买入）
    public Button buyChose100Button;

    // 卖出按钮
    public Button sellButton;
    // 卖出25%按钮
    public Button sellChose25Button;
    // 卖出50%按钮
    public Button sellChose50Button;
    // 卖出75%按钮
    public Button sellChose75Button;
    // 卖出100%按钮（全部卖出）
    public Button sellChose100Button;

    // 股票总价值文本
    public TMP_Text stockValue;
    // 可用现金文本
    public TMP_Text availableMoney;
    // 总资产文本
    public TMP_Text totalValue;
    // 投入本金文本
    public TMP_Text initialCapital;
    // 累计盈亏文本（P&L = Profit & Loss）
    public TMP_Text cumulativePL;
    // 当前股价
    public TMP_Text valuePreStock;
    // 持股
    public TMP_Text hasStock;

    void Start()
    {
        // 场景里有些标签还是默认拉丁字体，中文会变方框，这里统一兜底
        foreach (var tmp in GetComponentsInChildren<TMP_Text>(true))
        {
            if (tmp.font != null && tmp.font.name.StartsWith("LiberationSans") && Kurumi.UI.UiKit.Font != null)
                tmp.font = Kurumi.UI.UiKit.Font;
        }



        StockController.OnInit += InitStockController;

        // ====== 绑定买入相关按钮 ======
        buyButton.onClick.AddListener(OnBuyClick);
        buyChose25Button.onClick.AddListener(OnBuy25Percent);
        buyChose50Button.onClick.AddListener(OnBuy50Percent);
        buyChose75Button.onClick.AddListener(OnBuy75Percent);
        buyChose100Button.onClick.AddListener(OnBuy100Percent);

        // ====== 绑定卖出相关按钮 ======
        sellButton.onClick.AddListener(OnSellClick);
        sellChose25Button.onClick.AddListener(OnSell25Percent);
        sellChose50Button.onClick.AddListener(OnSell50Percent);
        sellChose75Button.onClick.AddListener(OnSell75Percent);
        sellChose100Button.onClick.AddListener(OnSell100Percent);
        InitStockController();




    }
    void InitStockController()
    {
        print("我收到");
        stockController = StockController.Instance;
        stockController.OnMoneyChanged += UpdateUI;
        stockController.OnStockChanged += UpdateUI;
        UpdateUI();
    }

    #region 买入按钮回调
    // 确认买入
    void OnBuyClick()
    {
        print(stockController);
        string s = (buyStockInput.text ?? "").Trim().Replace("¥", "").Replace("，", "").Replace(",", "");
        if (!decimal.TryParse(s, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out decimal money))
        {
            Debug.LogWarning("[StockView] 买入金额不是数字：" + s);
            return;
        }
        if (money <= 0m) return;
        if (stockController.Money < money) return;
        stockController.BuyStock(money);
        Debug.Log("执行买入");
       // stockController.TheStock = stockController.TheStock;
        // 在这里写你的买入逻辑，读取 buyStockInput.text
    }

    // 按比例填买入金额：向下取整到「买得起整股」的金额，避免 71.99 被写成 72 之后买不了
    void FillBuyByRatio(decimal ratio)
    {
        if (stockController == null) return;

        decimal money = stockController.Money;
        decimal price = stockController.Stock != null ? stockController.Stock.price : 0m;
        if (price <= 0m || money <= 0m) { buyStockInput.text = "0"; return; }

        decimal amount = decimal.Floor(money * ratio);
        int shares = (int)(amount / price);
        if (shares <= 0) { buyStockInput.text = "0"; return; }

        amount = shares * price;
        buyStockInput.text = amount.ToString("0.##");
    }

    // 买入25%
    void OnBuy25Percent()
    {
        FillBuyByRatio(0.25m);
        Debug.Log("选择买入25%");
    }

    // 买入50%
    void OnBuy50Percent()
    {
        FillBuyByRatio(0.5m);
        Debug.Log("选择买入50%");
    }

    // 买入75%
    void OnBuy75Percent()
    {
        FillBuyByRatio(0.75m);
        Debug.Log("选择买入75%");
    }

    // 买入100%（满仓可买）
    void OnBuy100Percent()
    {
        FillBuyByRatio(1m);
        Debug.Log("选择买入100%");
    }
    #endregion

    #region 卖出按钮回调
    // 确认卖出
    void OnSellClick()
    {
        string s = (sellStockInput.text ?? "").Trim().Replace("股", "").Replace("，", "").Replace(",", "");
        if (!decimal.TryParse(s, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out decimal raw))
        {
            Debug.LogWarning("[StockView] 卖出股数不是数字：" + s);
            return;
        }
        int n = (int)decimal.Floor(raw);
        if (n <= 0) return;
        if (stockController.Stock.has < n) return;
        stockController.SellStock(n);
        
        Debug.Log("执行卖出");
      //  stockController.TheStock = stockController.TheStock;
        // 读取 sellStockInput.text 执行卖出
    }

    // 卖出25%
    void OnSell25Percent()
    {
        sellStockInput.text = (stockController.Stock.has / 4).ToString("F0");
        Debug.Log("选择卖出25%");
    }

    // 卖出50%
    void OnSell50Percent()
    {
        sellStockInput.text = (stockController.Stock.has / 2).ToString("F0");
        Debug.Log("选择卖出50%");
    }

    // 卖出75%
    void OnSell75Percent()
    {
        sellStockInput.text = (3*stockController.Stock.has / 4).ToString("F0");
        Debug.Log("选择卖出75%");
    }

    // 卖出100%（全部持仓）
    void OnSell100Percent()
    {
        sellStockInput.text = (stockController.Stock.has ).ToString("F0");
        Debug.Log("选择卖出100%");
    }
    #endregion
    void UpdateUI(decimal money)
    {
        UpdateUI();
    }
    void UpdateUI(Stock stock)
    {
        UpdateUI();
    }
    void UpdateUI()
    {
        
        Stock stock = stockController.Stock;
        decimal money = stockController.Money;
        stockValue.text = Kurumi.UI.MoneyText.WithSymbol(stock.price * stock.has);
        availableMoney.text = Kurumi.UI.MoneyText.WithSymbol(money);
        totalValue.text= Kurumi.UI.MoneyText.WithSymbol(stock.price * stock.has+money);
        initialCapital.text = Kurumi.UI.MoneyText.WithSymbol(stock.initial);
        cumulativePL.text= Kurumi.UI.MoneyText.WithSymbol(stock.price * stock.has - stock.initial);
        valuePreStock.text="目前每股 "+ '¥' + (stock.price).ToString("F2")+ "  | 目前持股 "+ (stock.has).ToString();
       // stockController.TheStock = stockController.TheStock;
        // valuePreStock.text = '¥' + (stock.price ).ToString("F2");
    }
    /*
     
     
    // 股票总价值文本
    public TMP_Text stockValue;
    // 可用现金文本
    public TMP_Text availableMoney;
    // 总资产文本
    public TMP_Text totalValue;
    // 投入本金文本
    public TMP_Text initialCapital;
    // 累计盈亏文本（P&L = Profit & Loss）
    public TMP_Text cumulativePL;
     */
    // Update is called once per frame
    void Update()
    {
        
    }
}
