using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 把 AudioManager 里剩下的音效挂到已有的游戏事件上。
/// 由 AudioManager 的 Bootstrap 自动创建，不需要在任何场景里手动摆放。
/// 挂的内容：翻牌盈亏（小赚/小亏/大赚/大亏）、事件刷新、清仓、按钮点击。
/// </summary>
public class AudioHooks : MonoBehaviour
{
    private CardBoardController board;
    private MarketEventController market;
    private StockController stock;
    private int lastHoldings = -1;

    private readonly HashSet<Button> boundButtons = new HashSet<Button>();
    private Coroutine bindRoutine;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Unbind();
    }

    private void Start()
    {
        Rebounce();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Rebounce();
    }

    private void Rebounce()
    {
        if (bindRoutine != null) StopCoroutine(bindRoutine);
        bindRoutine = StartCoroutine(BindNextFrame());
    }

    private IEnumerator BindNextFrame()
    {
        // 等一帧，保证场景里的控制器都 Awake/Start 完了
        yield return null;
        Bind();
    }

    private void Bind()
    {
        Unbind();

        board = FindAnyObjectByType<CardBoardController>();
        if (board != null) board.CardRevealed += HandleCardRevealed;

        market = FindAnyObjectByType<MarketEventController>();
        if (market != null)
        {
            market.DisplayChanged += HandleEventDisplay;
            lastEventCount = market.EventCount;
        }

        stock = FindAnyObjectByType<StockController>();
        if (stock != null) stock.OnStockChanged += HandleStockChanged;
        lastHoldings = -1;

        RefreshButtons();
    }

    private void Unbind()
    {
        if (board != null) board.CardRevealed -= HandleCardRevealed;
        if (market != null) market.DisplayChanged -= HandleEventDisplay;
        if (stock != null) stock.OnStockChanged -= HandleStockChanged;
        board = null;
        market = null;
        stock = null;
    }

    // ---------- 翻牌：小赚 / 小亏 / 大赚 / 大亏 ----------
    private void HandleCardRevealed(float percent)
    {
        var audio = AudioManager.Instance;
        if (audio == null) return;

        if (percent >= 12f) audio.PlayBigProfit();
        else if (percent > 0f) audio.PlayProfit();
        else if (percent <= -12f) audio.PlayBigLoss();
        else if (percent < 0f) audio.PlayLoss();
    }

    // ---------- 事件面板：只有真的多了一条事件才响 ----------
    private int lastEventCount = -1;

    private void HandleEventDisplay()
    {
        if (market == null) return;

        int count = market.EventCount;
        bool isNew = lastEventCount >= 0 && count > lastEventCount;
        lastEventCount = count;

        if (!isNew) return;

        var audio = AudioManager.Instance;
        if (audio != null) audio.PlayEvent();
    }

    // ---------- 清仓：持有股数归零 ----------
    private void HandleStockChanged(Stock changed)
    {
        if (changed == null) return;

        int holdings = changed.has;
        if (lastHoldings > 0 && holdings == 0)
        {
            var audio = AudioManager.Instance;
            if (audio != null) audio.PlaySoldOut();
        }
        lastHoldings = holdings;
    }

    // ---------- 按钮点击 ----------
    private void Update()
    {
        // 商店/背包的道具是运行时实例化的，隔一小会儿补一次
        if (Time.frameCount % 60 == 0) RefreshButtons();
    }

    private void RefreshButtons()
    {
        var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var button in buttons)
        {
            if (button == null || boundButtons.Contains(button)) continue;
            boundButtons.Add(button);
            button.onClick.AddListener(HandleButtonClick);
        }
    }

    private void HandleButtonClick()
    {
        var audio = AudioManager.Instance;
        if (audio != null) audio.PlayUiClick();
    }
}
