using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>背包：物品的增删、容量校验、道具效果入口。</summary>
public partial class BackpackController : MonoBehaviour
{
    public event UnityAction<BackpackItems> OnClickItemButton;
    public event UnityAction OnBackpackCapacityChanged;

    /// <summary>道具使用结果（鉴别结论、行情报告文本等），界面上用来显示。</summary>
    public event Action<string> OnItemMessage;

    public static BackpackController Instance { get; set; }

    [Header("测试参数（策划确认后替换）")]
    [SerializeField] private int itemTimeGain = 1;   // 时间类道具用掉后增加几格时间
    [SerializeField] private int maxItemSlots = 8;   // 道具栏槽位：9 种道具，留 8 格够一套打法

    [Header("信息类道具参数（A 侧读渠道时来问 B）")]
    [SerializeField] private float rumorAccuracy = 0.8f;   // 谣言鉴别器生效后的准确率
    [SerializeField] private int mailAdvanceSlots = 2;     // 邮件加急券：邮件提前几格

    PlayerModel playerModel;

    // 已激活、还没被 A 侧用完的信息类道具：道具名 → 剩余次数
    readonly Dictionary<string, int> infoCharges = new Dictionary<string, int>();
    // 这些次数在当天结束就作废（高速网络是“当日下一次”）
    readonly HashSet<string> dailyCharges = new HashSet<string>();
    bool subscribedDayStart;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        playerModel = new PlayerModel();
    }

    public void InitPlayerModel(PlayerModel pm)
    {
        if (pm != null) playerModel = pm;
    }

    /// <summary>使用一件物品（参数是背包界面上的格子，用来取物品数据）。</summary>

    private static void MarkUsed(string itemName)
    {
        Kurumi.Core.ItemDailyLimit.MarkUsed(itemName);
    }

    /// <summary>使用道具后给玩家的结果提示（走每日结算那种弹窗）。</summary>
    private static string UseResultText(ItemData data)
    {
        if (data == null) return "道具已使用";
        string n = data.itemName;
        switch (data.effect)
        {
            case ItemEffect.GainTime: return "「" + n + "」已使用：时间 +1 格";
            case ItemEffect.ReduceInfoCost: return "「" + n + "」已使用：今天的信息费已减免";
            case ItemEffect.InfoDiscount: return "「" + n + "」已使用：信息费折扣生效";
            case ItemEffect.ReduceMailWait: return "「" + n + "」已使用：邮件加急生效";
            case ItemEffect.RaiseAccuracy: return "「" + n + "」已使用：情报准确率提升";
            case ItemEffect.Insurance: return "「" + n + "」已登记：下次翻牌亏损时补偿";
            case ItemEffect.StopLoss: return "「" + n + "」已登记：下次翻牌限制亏损";
            case ItemEffect.Leverage: return "「" + n + "」已登记：下次翻牌放大收益";
            default: return "「" + n + "」已使用";
        }
    }

    private bool RejectUse(string reason)
    {
        Raise(reason);

        global::SettlementToast.Notify(reason, false);

        return false;
    }

    public bool UseItem(BackpackItems itemView)
    {
        if (itemView == null || itemView.itemData == null) return false;

        var data = itemView.itemData;

        var owned = playerModel.GetItem(data.itemName);

        if (owned == null || owned.count <= 0)
            return RejectUse("背包里没有这个道具");

        if (!data.canUse)
            return RejectUse("该道具不能主动使用");

        var gate = UnityEngine.Object
            .FindAnyObjectByType<AInteractionGate>();

        if (gate == null || !gate.CanAct)
            return RejectUse("当前状态不能使用道具");

        // 每日 / 整局使用上限（0 = 不限）
        if (!Kurumi.Core.ItemDailyLimit.CanUse(data.itemName, data.dailyUseLimit, true, data.runUseLimit))
        {
            Raise(data.itemName + " 今天已经用过了");
            return false;
        }

        // ① 有 A 侧正式接口的道具（速溶咖啡 / 高速网络 / 临时订阅会员）先走 A：
        //    只有 A 执行成功才扣物，避免"效果没生效但道具被吞"。
        if (TryUseThroughAStage(data, out string stageReason, out bool handled))
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayItemUse();
                Kurumi.Core.ItemUsageLog.Add(data.itemName,
                    data.itemName + " 已使用",
                    "走 A 侧正式接口生效（咖啡 / 网络 / 会员）");
                global::SettlementToast.Notify(UseResultText(data), true);
                MarkUsed(data.itemName);
                return true;
            }

        if (handled)
        {
            return RejectUse(
                string.IsNullOrEmpty(stageReason)
                    ? "道具使用失败"
                    : stageReason);
        }

        // ①.5 ALL IN 专属道具：统一交给 AllModeEffects 执行
        if (IsAllModeItem(data))
        {
            if (!Kurumi.Core.GameMode.IsAllIn)
            {
                return RejectUse(
                    data.itemName + " 只在 ALL IN 模式可用");
            }

            // 先执行效果，执行失败则保留道具。
            if (!ApplyAllModeItem(data))
            {
                return RejectUse(
                    data.itemName + " 未满足使用条件");
            }

            // 效果成功后扣除库存。
            if (!playerModel.ItemSubtract(data.itemName))
            {
                Debug.LogError(
                    "[Item] 效果已执行，但扣除库存失败：" +
                    data.itemName);

                return false;
            }

            Kurumi.Core.ItemUsageLog.Add(
                data.itemName,
                data.itemName + " 已使用",
                "ALL IN 专属效果：" +
                Kurumi.Core.AllModeEffects.Describe());

            MarkUsed(data.itemName);

            Raise(data.itemName + " 已使用");

            return true;
        }

        // ② 其余道具走 B 自己的实现
        // 先判断"能不能用"，通过了才扣物品：避免效果失败还把道具吞掉
        if (!CanApplyEffect(data, out string reason))
        {
            Debug.LogWarning($"[Item] 无法使用“{data.itemName}”：{reason}");
            return false;
        }

        // 效果成功后才扣除道具。
        if (!ApplyItemEffect(data))
            return RejectUse("道具未成功生效");

        if (!playerModel.ItemSubtract(data.itemName))
        {
            Debug.LogError(
                "[Item] 效果已生效，但库存扣除失败：" +
                data.itemName);
            return false;
        }
        global::SettlementToast.Notify(UseResultText(data), true);
        if (AudioManager.Instance != null) AudioManager.Instance.PlayItemUse();

        bool investment = data.effect == ItemEffect.Insurance
                       || data.effect == ItemEffect.Leverage
                       || data.effect == ItemEffect.StopLoss;

        Kurumi.Core.ItemUsageLog.Add(
            data.itemName,
            investment
                ? data.itemName + " 已使用，等待下一次翻牌生效"
                : data.itemName + " 已使用",
            investment
                ? "单次翻牌只允许一件投资道具生效，下次翻牌时结算"
                : "效果已生效",
            0m,
investment);

        MarkUsed(data.itemName);

        return true;
    }

    /// <summary>
    /// A 侧已经提供正式接口的道具，统一在这里执行。
    /// handled=false 表示"这不是 A 侧道具"，交给 B 自己的逻辑。
    /// 契约：A 返回 false 时 B 不扣物、不扣钱、不改任何状态。
    /// </summary>
    private bool TryUseThroughAStage(ItemData data, out string reason, out bool handled)
    {
        reason = null;
        handled = false;

        if (data == null) return false;

        // 速溶咖啡：A 的 TimeController.TryUseCoffee() 自带"每天 1 次 / 时间不能超上限 / 牌阵未结束"校验
        if (data.itemName == "速溶咖啡" && data.effect == ItemEffect.GainTime)
        {
            handled = true;

            TimeController clock = TimeController.Instance;
            if (clock == null) { reason = "场景里没有 TimeController"; return false; }
            if (playerModel.GetItem(data.itemName) == null) { reason = "背包里没有这个道具"; return false; }
            if (clock.Remaining >= clock.DailyMax) { reason = "今天的时间已经满了，先翻一张牌再用"; return false; }

            if (!clock.TryUseCoffee()) { reason = "今天已经喝过咖啡了（或牌阵已结束）"; return false; }

            playerModel.ItemSubtract(data.itemName);
            Debug.Log("[Item] 使用“速溶咖啡”，时间 +1 格（走 A 的 TryUseCoffee）。");
            return true;
        }

        // 高速网络(2) / 临时订阅会员(8)：A 的 InformationWindowController 负责"当日减免一次/两次阅读"
        int infoItemId = data.itemName == "高速网络" ? 2
                       : data.itemName == "临时订阅会员" ? 8
                       : 0;

        if (infoItemId != 0)
        {
            handled = true;

            var info = UnityEngine.Object.FindAnyObjectByType<InformationWindowController>();
            if (info == null) { reason = "场景里没有 InformationWindowController"; return false; }
            if (playerModel.GetItem(data.itemName) == null) { reason = "背包里没有这个道具"; return false; }

            // A 判断"能不能减免"时会回头问 B 还有没有豁免次数；
            // 先替玩家记一次，激活失败再回滚，避免"永远没次数 -> 永远用不了"
            string chargeKey = infoItemId == 2 ? "高速网络" : "临时订阅会员";
            bool seeded = false;
            if (!infoCharges.ContainsKey(chargeKey))
            {
                infoCharges[chargeKey] = infoItemId == 2 ? 1 : 2;
                dailyCharges.Add(chargeKey);
                seeded = true;
            }

            if (!info.CanActivateInfoDiscount(infoItemId))
            {
                if (seeded) { infoCharges.Remove(chargeKey); dailyCharges.Remove(chargeKey); }
                reason = infoItemId == 8 ? "临时订阅会员要第 2 天才开放（今天第 1 天）" : "现在用不了（今天已用过或本日阅读次数已用完）";
                return false;
            }

            if (!info.TryActivateInfoDiscount(infoItemId))
            {
                if (seeded) { infoCharges.Remove(chargeKey); dailyCharges.Remove(chargeKey); }
                reason = "减免激活失败";
                return false;
            }

            playerModel.ItemSubtract(data.itemName);
            Debug.Log($"[Item] 使用“{data.itemName}”，本次阅读耗时减免（走 A 的 InfoDiscount）。");
            return true;
        }

        // 停用：邮件加急券：减少选中邮件的等待 2 格，每日一次，到达判定归 A
        if (data.itemName == "邮件加急券")
        {
            handled = true;
            reason = "邮件加急券已下线：可以在背包里丢弃，不返还金钱";
            return false;
        }

        // 谣言鉴别器：立刻判定当前选中的可疑信息，结果由 A 给出
        if (data.itemName == "谣言鉴别器")
        {
            handled = true;

            var info = UnityEngine.Object.FindAnyObjectByType<InformationWindowController>();
            if (info == null) { reason = "场景里没有 InformationWindowController"; return false; }
            if (playerModel.GetItem(data.itemName) == null) { reason = "背包里没有这个道具"; return false; }

            if (!info.CanIdentifySelectedRumor())
            {
                reason = "先在信息里选中一条读过、且还没判定过的可疑消息";
                return false;
            }

            if (!info.TryIdentifySelectedRumor(out bool judgedTrue)) { reason = "鉴别失败"; return false; }

            playerModel.ItemSubtract(data.itemName);
            Raise(judgedTrue ? "鉴别结果：这条消息是真的" : "鉴别结果：这条消息是谣言");
            Debug.Log("[Item] 使用“谣言鉴别器”，判定结果 judgedTrue=" + judgedTrue);
            return true;
        }

        // 行情分析报告：读取一份当日行情判断，文案由 A 生成
        if (data.itemName == "行情分析报告")
        {
            handled = true;

            var info = UnityEngine.Object
                .FindAnyObjectByType<InformationWindowController>();

            if (info == null)
            {
                reason = "信息系统未初始化";
                return false;
            }

            if (playerModel.GetItem(data.itemName) == null)
            {
                reason = "背包里没有这个道具";
                return false;
            }

            if (!info.CanShowMarketReport())
            {
                reason = "当前无法生成行情分析报告";
                return false;
            }

            if (!info.TryShowMarketReport(out string report) ||
                string.IsNullOrWhiteSpace(report))
            {
                reason = "行情报告生成失败";
                return false;
            }

            if (!playerModel.ItemSubtract(data.itemName))
            {
                reason = "背包库存异常";
                return false;
            }

            Raise(report);

            return true;
        }

        return false;
    }

    /// <summary>把道具使用结果抛给界面（背包详情栏会显示）。</summary>
    private void Raise(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        OnItemMessage?.Invoke(message);
    }

    /// <summary>物品效果现在能不能生效（不产生任何副作用）。</summary>
    private bool CanApplyEffect(ItemData data, out string reason)
    {
        reason = null;
        if (data == null) { reason = "物品数据为空"; return false; }

        if (!data.canUse)
        {
            reason = "是持有型道具，不能主动使用";
            return false;
        }

        var effect = data.effect;
        if (effect == ItemEffect.Auto)
            effect = data.ItemType == ItemType.Time ? ItemEffect.GainTime : ItemEffect.Auto;

        switch (effect)
        {
            case ItemEffect.GainTime:
                if (TimeController.Instance == null) { reason = "场景里没有 TimeController"; return false; }
                return true;

            case ItemEffect.Insurance:
            case ItemEffect.Leverage:
            case ItemEffect.StopLoss:
                if (InvestmentItemResolver.Instance == null) { reason = "场景里缺少 InvestmentItemResolver"; return false; }
                if (!InvestmentItemResolver.Instance.CanActivate(data)) { reason = "已经有投资类道具待生效"; return false; }
                return true;

            case ItemEffect.ReduceInfoCost:
                if (dailyCharges.Contains(data.itemName)) { reason = "今天已经生效过了"; return false; }
                return true;

            case ItemEffect.InfoDiscount:
                if (infoCharges.ContainsKey(data.itemName)) { reason = "剩余次数还没用完"; return false; }
                return true;

            case ItemEffect.ReduceMailWait:
                if (mailWaitReduced) { reason = "已经在生效中"; return false; }
                return true;

            case ItemEffect.RaiseAccuracy:
                if (accuracyBoosted) { reason = "已经在生效中"; return false; }
                return true;

            default:
                reason = "没有配置 effect，效果未实现";
                return false;
        }
    }

    /// <summary>道具效果。按 ItemData.effect 分发；effect 还是 Auto 时回退到 ItemType 的旧逻辑。</summary>
    private bool ApplyItemEffect(ItemData data)
    {
        if (data == null || !data.canUse)
            return false;

        var effect = data.effect;
        if (effect == ItemEffect.Auto)
            effect = data.ItemType == ItemType.Time
                ? ItemEffect.GainTime : ItemEffect.Auto;

        switch (effect)
        {
            case ItemEffect.GainTime:
            {
                var clock = TimeController.Instance;
                return clock != null && itemTimeGain == 1 &&
                    clock.TryUseCoffee();
            }
            case ItemEffect.Insurance:
            case ItemEffect.Leverage:
            case ItemEffect.StopLoss:
            {
                var resolver = InvestmentItemResolver.Instance;
                return resolver != null && resolver.Activate(data);
            }
            case ItemEffect.ReduceInfoCost:
                infoCharges[data.itemName] = 1;
                dailyCharges.Add(data.itemName);
                return true;

            case ItemEffect.InfoDiscount:
                infoCharges[data.itemName] = 2;
                return true;

            case ItemEffect.ReduceMailWait:
                mailWaitReduced = true;
                return true;

            case ItemEffect.RaiseAccuracy:
                accuracyBoosted = true;
                return true;

            default:
                Debug.LogWarning("[Item] 未实现的道具效果：" + data.itemName);
                return false;
        }
    }

    /// <summary>道具栏槽位是否已满（给商店买不了时提示用）。</summary>
    public bool IsSlotFull => playerModel.Backpack.Count >= maxItemSlots;

    /// <summary>道具栏槽位上限。</summary>
    public int MaxItemSlots => maxItemSlots;

    /// <summary>把一件物品放进背包：槽位、容量两重校验（同种可叠加），任一不过返回 false。</summary>
    public bool AddItem(BackpackItemData item)
    {
        if (item == null || item.itemData == null) return false;

        // 同种道具可以叠加：再来一件就加数量，不占新槽位
        var owned = playerModel.GetItem(item.itemData.itemName);
        if (owned != null)
        {
            int add = item.itemData.size * Mathf.Max(1, item.count);
            if (UsedCapacity + add > BackpackCapacity)
            {
                Debug.LogWarning($"[Backpack] 容量不足：已用 {UsedCapacity}/{BackpackCapacity}，需要 {add}。");
                return false;
            }
            owned.count += Mathf.Max(1, item.count);
            UsedCapacity += add;
            return true;
        }

        // 道具栏槽位上限
        if (playerModel.Backpack.Count >= maxItemSlots)
        {
            Debug.LogWarning($"[Backpack] 道具栏已满（{maxItemSlots} 格），先丢一件再用。");
            return false;
        }

        int need = item.itemData.size * Mathf.Max(1, item.count);
        if (UsedCapacity + need > BackpackCapacity)
        {
            Debug.LogWarning($"[Backpack] 容量不足：已用 {UsedCapacity}/{BackpackCapacity}，需要 {need}。");
            return false;
        }

        playerModel.Backpack.Add(item);
        UsedCapacity += need;
        return true;
    }

    /// <summary>丢弃道具，按配置表返还 0 元。</summary>
    /// <summary>出售能拿到的信用点：原信用点价的 1/2，最少 1，向上取整。</summary>
    public int SellCreditValue(ItemData d)
    {
        if (d == null) return 1;
        int creditPrice = Mathf.Max(1, Mathf.RoundToInt(d.price * 0.01f));
        return Mathf.Max(1, Mathf.CeilToInt(creditPrice * 0.5f));
    }

    /// <summary>卖掉背包里的一件道具，换成信用点。</summary>
    public bool SellItem(BackpackItems itemView)
    {
        if (itemView == null || itemView.itemData == null) return false;
        int value = SellCreditValue(itemView.itemData);
        if (!DiscardItem(itemView)) return false;
        Kurumi.Economy.CreditEconomy.Add(value);
        SettlementToast.Notify($"出售：卖掉「{itemView.itemData.itemName}」，获得 {value} 信用点");
        return true;
    }

    public bool DiscardItem(string itemName)
    {
        var data = playerModel.GetItem(itemName);
        if (data == null) return false;

        int size = data.itemData != null ? data.itemData.size * Mathf.Max(1, data.count) : 0;
        playerModel.Backpack.Remove(data);
        UsedCapacity = Mathf.Max(0, UsedCapacity - size);
        Debug.Log($"[Backpack] 丢弃“{itemName}”，返还 0 元。");
        return true;
    }

    public bool DiscardItem(BackpackItems itemView)
    {
        if (itemView == null || itemView.itemData == null) return false;
        return DiscardItem(itemView.itemData.itemName);
    }

    // ---------------- 给 A 侧信息渠道调用的接口 ----------------
    // 用法：A 在读某条情报之前先问 CanActivateInfoDiscount，扣时间时再调 TryActivateInfoDiscount；
    // 邮件排期时读 MailAdvanceSlots；算准确率时读 IsAccuracyBoosted。

    bool mailWaitReduced;
    bool accuracyBoosted;

    /// <summary>邮件要提前几格（0 表示没有加急券）。</summary>
    public int MailAdvanceSlots => mailWaitReduced ? mailAdvanceSlots : 0;

    /// <summary>是否已经用了谣言鉴别器。</summary>
    public bool IsAccuracyBoosted => accuracyBoosted;

    /// <summary>谣言鉴别器生效后的准确率。</summary>
    public float BoostedAccuracy => rumorAccuracy;

    /// <summary>直接把“速溶咖啡”用掉换时间（不经过背包 UI）。</summary>
    public bool TryUseCoffee()
    {
        var owned = playerModel.GetItem("速溶咖啡");

        if (owned == null ||
            owned.itemData == null ||
            owned.count <= 0)
        {
            return false;
        }

        var data = owned.itemData;

        if (!Kurumi.Core.ItemDailyLimit.CanUse(
            data.itemName,
            data.dailyUseLimit,
            true,
            data.runUseLimit))
        {
            return false;
        }

        var clock = TimeController.Instance;

        if (clock == null || !clock.TryUseCoffee())
            return false;

        if (!playerModel.ItemSubtract(data.itemName))
            return false;

        MarkUsed(data.itemName);

        return true;
    }

    /// <summary>这个道具现在能不能减一次阅读耗时。</summary>
    public bool CanActivateInfoDiscount(string itemId)
    {
        return !string.IsNullOrEmpty(itemId)
               && infoCharges.TryGetValue(itemId, out int left)
               && left > 0;
    }

    /// <summary>扣掉一次减免。返回 true 表示这次阅读少花 1 格。</summary>
    public bool TryActivateInfoDiscount(string itemId)
    {
        if (!CanActivateInfoDiscount(itemId)) return false;

        int left = --infoCharges[itemId];
        if (left <= 0)
        {
            infoCharges.Remove(itemId);
            dailyCharges.Remove(itemId);
        }
        return true;
    }

    /// <summary>取用一次邮件加急。</summary>
    public bool ConsumeMailAdvance()
    {
        if (!mailWaitReduced) return false;
        mailWaitReduced = false;
        return true;
    }

    private void Update()
    {
        // TimeController 可能晚于本组件出现，所以延迟订阅
        if (subscribedDayStart || TimeController.Instance == null) return;
        subscribedDayStart = true;
        TimeController.Instance.DayStarted += HandleNewDay;
    }

    /// <summary>是不是 ALL IN 模式专属的那批道具。</summary>
    private static bool IsAllModeItem(ItemData data)
    {
        switch (data.effect)
        {
            case ItemEffect.AllVolatility:
            case ItemEffect.AllWorkAsset:
            case ItemEffect.AllGamble:
            case ItemEffect.AllLiquidationFloor:
            case ItemEffect.AllBagSlot:
            case ItemEffect.AllShopSlot:
            case ItemEffect.AllFreezeTimer:
            case ItemEffect.AllGrudge:
            case ItemEffect.AllDeadWood:
            case ItemEffect.AllWeakMind:
            case ItemEffect.MarkTriangle:
            case ItemEffect.MarkDollar:
            case ItemEffect.MarkSquare:
            case ItemEffect.MarkStar:
            case ItemEffect.MarkUp:
            case ItemEffect.MarkDown:
            case ItemEffect.MarkClear:
            case ItemEffect.AllRevive:
            case ItemEffect.AllTT4:
            case ItemEffect.AllTT2:
            case ItemEffect.AllLuckyWall:
            case ItemEffect.AllBindKing:
            case ItemEffect.AllPerseverance:
            case ItemEffect.AllHajia:
            case ItemEffect.AllClearEvents:
            case ItemEffect.AllGenerateItems:
            case ItemEffect.AllRandomEvent:
            case ItemEffect.AllPauseAtAction:
            case ItemEffect.AllSoaring:
            case ItemEffect.AllCountdownBonus:
            case ItemEffect.AllOrNothing:
            case ItemEffect.AllMagnitudeUp:
            case ItemEffect.AllMagnitudeSwing:
            case ItemEffect.AllCreditInterestCap:
            case ItemEffect.AllCreditCashInterest:
            case ItemEffect.AllCreditRewardBonus:
            case ItemEffect.AllCreditDoubleInterest:
                return true;
            default:
                return false;
        }
    }

    private bool ApplyAllModeItem(ItemData data)
    {
        switch (data.effect)
        {
            case ItemEffect.AllVolatility:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.VolatilityMultiplier, 3f, data.itemName);

            case ItemEffect.AllWorkAsset:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.WorkAssetPercent, 0.01f, data.itemName);

            case ItemEffect.AllGamble:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.GambleAssets, 0f, data.itemName);

            case ItemEffect.AllLiquidationFloor:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.LiquidationFloor, 0f, data.itemName);

            case ItemEffect.AllBagSlot:
                BackpackCapacity += 1;
                Raise("背包容量 +1");
                return true;

            case ItemEffect.AllOrNothing:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.AllOrNothing, 15f, data.itemName);

            case ItemEffect.AllMagnitudeUp:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.MagnitudeUpUpgrade, 1f, data.itemName);

            case ItemEffect.AllMagnitudeSwing:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.MagnitudeSwing, 2f, data.itemName);

            case ItemEffect.AllShopSlot:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.ShopSlot, 1f, data.itemName);

            case ItemEffect.AllFreezeTimer:
                Kurumi.Core.AllInClock.Freeze(10f);
                Raise("ALL IN 倒计时暂停 10 秒");
                return true;

            case ItemEffect.AllGrudge:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.GrudgeMagnitude, 0.05f, data.itemName);

            case ItemEffect.AllDeadWood:
                Raise("……什么也没发生");
                return true;

            case ItemEffect.MarkTriangle:
                Kurumi.Core.CardMarks.BeginPlacement(Kurumi.Core.CardMark.Triangle);
                return true;
            case ItemEffect.MarkDollar:
                Kurumi.Core.CardMarks.BeginPlacement(Kurumi.Core.CardMark.Dollar);
                return true;
            case ItemEffect.MarkSquare:
                Kurumi.Core.CardMarks.BeginPlacement(Kurumi.Core.CardMark.Square);
                return true;
            case ItemEffect.MarkStar:
                Kurumi.Core.CardMarks.BeginPlacement(Kurumi.Core.CardMark.Star);
                return true;
            case ItemEffect.MarkUp:
                Kurumi.Core.CardMarks.BeginPlacement(Kurumi.Core.CardMark.Up);
                return true;
            case ItemEffect.MarkDown:
                Kurumi.Core.CardMarks.BeginPlacement(Kurumi.Core.CardMark.Down);
                return true;
            case ItemEffect.MarkClear:
                Kurumi.Core.CardMarks.BeginClear();
                return true;

            case ItemEffect.AllWeakMind:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.WeakMind, 0.005f, data.itemName);

            case ItemEffect.AllRevive:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.BankruptcyClear, 0f, data.itemName);

            case ItemEffect.AllTT4:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.DailyMaxPlus, 2f, data.itemName);

            case ItemEffect.AllTT2:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.RefillToday, 0f, data.itemName);

            case ItemEffect.AllLuckyWall:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.LuckyWall, 0f, data.itemName);

            case ItemEffect.AllBindKing:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.NextDayForcedFlip, 100f, data.itemName);

            case ItemEffect.AllPerseverance:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.WorkPermanentBonus, 5f, data.itemName);

            case ItemEffect.AllHajia:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.NextFlipPositive, 0f, data.itemName);

            case ItemEffect.AllClearEvents:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.ClearEvents, 0f, data.itemName);

            case ItemEffect.AllGenerateItems:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.GenerateItems, 0f, data.itemName);

            case ItemEffect.AllRandomEvent:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.RandomEvent, 0f, data.itemName);

            case ItemEffect.AllPauseAtAction:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.PauseAtAction, 0f, data.itemName);

            case ItemEffect.AllSoaring:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.Soaring, 2f, data.itemName);

            case ItemEffect.AllCountdownBonus:
                return Kurumi.Core.AllModeEffects.TryApply(
                    Kurumi.Core.AllEffect.CountdownBonus, 5f, data.itemName);

            case ItemEffect.AllCreditInterestCap:
            case ItemEffect.AllCreditCashInterest:
            case ItemEffect.AllCreditRewardBonus:
            case ItemEffect.AllCreditDoubleInterest:
                return Kurumi.Economy.CreditEconomy
                    .TryApplyCreditItem(data.effect);
            default:
                return false;
        }
    }

    private void OnDestroy()
    {
        if (subscribedDayStart && TimeController.Instance != null)
            TimeController.Instance.DayStarted -= HandleNewDay;
    }

    private void HandleNewDay()
    {
        // “当日下一次”类的减免跨天作废
        foreach (var name in dailyCharges) infoCharges.Remove(name);
        dailyCharges.Clear();
    }

    public BackpackItemData GetItemData(int i) => playerModel.GetItem(i);

    public void ClickItemButton(BackpackItems itemView) => OnClickItemButton?.Invoke(itemView);

    public List<BackpackItemData> Backpack
    {
        get => playerModel.Backpack;
        set => playerModel.Backpack = value;
    }

    public int BackpackCapacity
    {
        get => playerModel.BackpackCapacity;
        set
        {
            if (playerModel.BackpackCapacity == value) return;
            playerModel.BackpackCapacity = value;
            OnBackpackCapacityChanged?.Invoke();
        }
    }

    /// <summary>读档用：背包被整体替换后，通知所有界面刷新。</summary>
    public void NotifyBackpackRestored()
    {
        OnBackpackCapacityChanged?.Invoke();
        playerModel?.NotifyBackpackChanged();
    }

    public int UsedCapacity
    {
        get => playerModel.UsedCapacity;
        set => playerModel.UsedCapacity = value;
    }
}
