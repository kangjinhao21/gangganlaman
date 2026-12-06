public partial class CardTestUI
{
    public void RefreshAfterRestore(CardBoardController.State state)
    {
        dayEnded = state.dayEndSent;
        RefreshTime();
        if (dayButtonLabel) dayButtonLabel.text = dayEnded ? "进入次日" : "结束当天";
        if (resultText) resultText.text = state.hasLastOutcome ?
            $"本次涨跌：{(state.lastOutcome > 0 ? "+" : "")}{state.lastOutcome:0.#}%" : "本次涨跌：无";
        // 按钮最终可用状态由 B 的统一日终/终局阶段刷新。
    }
}
