using UnityEngine;
using Kurumi.Core;

public partial class BackpackController
{
    // 判断是否属于标记类道具。
    public static bool IsMarkItem(ItemEffect effect)
    {
        switch (effect)
        {
            case ItemEffect.MarkTriangle:
            case ItemEffect.MarkDollar:
            case ItemEffect.MarkSquare:
            case ItemEffect.MarkStar:
            case ItemEffect.MarkUp:
            case ItemEffect.MarkDown:
            case ItemEffect.MarkClear:
                return true;

            default:
                return false;
        }
    }

    // 将道具效果转换为对应印记。
    private static CardMark GetMarkKind(ItemEffect effect)
    {
        switch (effect)
        {
            case ItemEffect.MarkTriangle:
                return CardMark.Triangle;

            case ItemEffect.MarkDollar:
                return CardMark.Dollar;

            case ItemEffect.MarkSquare:
                return CardMark.Square;

            case ItemEffect.MarkStar:
                return CardMark.Star;

            case ItemEffect.MarkUp:
                return CardMark.Up;

            case ItemEffect.MarkDown:
                return CardMark.Down;

            default:
                return CardMark.None;
        }
    }

    // 进入选牌模式，此时不扣除道具。
    private bool BeginMarkUse(ItemData data)
    {
        if (!GameMode.IsAllIn)
            return RejectUse("仅限 ALL IN 模式使用");

        var board = FindAnyObjectByType<CardBoardController>();

        if (board == null || board.IsDayEnded)
            return RejectUse("当前无法选择卡牌");

        if (board.SelectionMode)
            return RejectUse("请先完成或取消当前选牌");

        bool clear = data.effect == ItemEffect.MarkClear;

        CardMark kind = GetMarkKind(data.effect);

        if (!clear && kind == CardMark.None)
            return RejectUse("印记类型无效");

        string itemName = data.itemName;

        bool started = board.EnterSelectionMode(
            index => CommitMarkUse(
                board, index, itemName, kind, clear),

            index => clear
                ? CardMarks.Has(index)
                : CardMarks.CanAdd(index)
        );

        if (!started)
            return RejectUse("没有符合条件的卡牌");

        SettlementToast.Notify(
            clear
                ? "请选择需要清除印记的牌，ESC取消"
                : "请选择需要添加印记的牌，ESC取消",
            true);

        return true;
    }

    // 玩家选中卡牌后才正式结算。
    private void CommitMarkUse(
        CardBoardController board,
        int index,
        string itemName,
        CardMark kind,
        bool clear)
    {
        var owned = playerModel.GetItem(itemName);

        if (owned == null ||
            owned.itemData == null ||
            owned.count <= 0)
        {
            board.ExitSelectionMode();
            RejectUse("道具库存不足");
            return;
        }

        var data = owned.itemData;

        if (!ItemDailyLimit.CanUse(
            itemName,
            data.dailyUseLimit,
            true,
            data.runUseLimit))
        {
            board.ExitSelectionMode();
            RejectUse("已达到使用次数上限");
            return;
        }

        // 检查目标卡牌是否合法。
        if (clear && !CardMarks.Has(index))
        {
            RejectUse("这张牌没有印记");
            return;
        }

        if (!clear && !CardMarks.CanAdd(index))
        {
            RejectUse("这张牌已经有两个印记");
            return;
        }

        // 保存修改前的印记状态，用于扣除失败时回滚。
        string previousMarks = CardMarks.Serialize();

        if (clear)
        {
            CardMarks.Clear(index);
        }
        else if (!CardMarks.TryAdd(index, kind))
        {
            RejectUse("无法添加印记");
            return;
        }

        // 成功应用印记后才消耗一件道具。
        if (!playerModel.ItemSubtract(itemName))
        {
            CardMarks.Deserialize(previousMarks);
            board.ExitSelectionMode();

            RejectUse("道具扣除失败，印记已恢复");
            return;
        }

        MarkUsed(itemName);

        board.ExitSelectionMode();

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayItemUse();

        ItemUsageLog.Add(
            itemName,
            itemName + " 已使用",
            clear
                ? "已清除目标卡牌印记"
                : "目标卡牌印记：" +
                    CardMarks.Describe(index));
    }
}