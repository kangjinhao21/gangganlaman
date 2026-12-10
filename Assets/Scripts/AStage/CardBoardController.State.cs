using System;
using TMPro;
using UnityEngine;

public partial class CardBoardController
{
    // 供印记显示系统读取卡牌按钮。
    public System.Collections.Generic.IReadOnlyList<UnityEngine.UI.Button>
        MarkBadgeButtons => buttons;

    // 查询指定卡牌是否已经翻开。
    public bool IsCardRevealed(int index)
    {
        return revealed != null &&
            index >= 0 &&
            index < revealed.Length &&
            revealed[index];
    }
    [Serializable]
    public class State
    {
        public bool[] revealed;
        public float[] outcomes;
        public bool locked, dayEndSent, hasLastOutcome;
        public float lastOutcome;
    }
    public State CaptureState() => new State {
        revealed = revealed == null ? null : (bool[])revealed.Clone(),
        outcomes = outcomes == null ? null : (float[])outcomes.Clone(),
        locked = locked, dayEndSent = dayEndSent,
        hasLastOutcome = hasLastOutcome, lastOutcome = lastOutcome };
    public bool ValidateState(State state)
    {
        if (state == null || state.revealed == null || state.outcomes == null ||
            state.revealed.Length != boardSize * boardSize ||
            state.outcomes.Length != state.revealed.Length ||
            (state.dayEndSent && !state.locked) || float.IsNaN(state.lastOutcome) ||
            float.IsInfinity(state.lastOutcome)) return false;
        foreach (float value in state.outcomes)
            if (float.IsNaN(value) || float.IsInfinity(value)) return false;
        return gridParent && cardButtonPrefab && timeController;
    }
    public void RestoreState(State state)
    {
        if (!ValidateState(state)) throw new ArgumentException("牌阵存档无效。");
        ResetBoard();
        revealed = (bool[])state.revealed.Clone();
        outcomes = (float[])state.outcomes.Clone();
        locked = state.locked; dayEndSent = state.dayEndSent;
        hasLastOutcome = state.hasLastOutcome; lastOutcome = state.lastOutcome;
        for (int i = 0; i < buttons.Count; i++)
        {
            var button = buttons[i];
            button.interactable = !locked && !revealed[i];
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label) label.text = revealed[i] ? FormatPercent(outcomes[i]) : "?";
            button.GetComponent<GH.Game.UI.CardFaceFlip>()?.RestoreFace(revealed[i]);
        }
        // 不调用 CardRevealed、AfterSuccessfulFlip 或 DayEndRequested。
    }
}
