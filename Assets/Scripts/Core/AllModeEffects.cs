using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>ALL IN 模式专属的效果类型。事件和道具都通过它挂到同一条逻辑上。</summary>
    public enum AllEffect
    {
        None = 0,
        WorkOnly,            // 今天只能打工
        WorkMultiplier,      // 打工收入倍率
        VolatilityMultiplier,// 当天涨跌幅倍率
        NoFlip,              // 今天不能翻牌
        ForcedFlipDelta,
        ForcedFlipThree,   // 连续三次翻牌都强制涨（步步高升）     // 前 N 次翻牌固定为某个百分比
        WorkAssetPercent,    // 打工收入 = 总资产的百分比（有下限）
        GambleAssets,        // 50% 四倍资产 / 50% 只剩 25%
        LiquidationFloor,    // 亏损时兜住平仓警戒线
        BagSlot,             // 背包容量 +1
        ShopSlot,            // 商店容量 +1
        FreezeAllTimer,      // 冻结 ALL IN 倒计时 N 秒
        GrudgeMagnitude,     // 下一次翻牌幅度乘以前一次亏损的 5%
        DeadWood,            // 没有效果
        WeakMind,            // 上一次亏了 → 今天不能翻牌/买股票，打工按资产百分比
        BankruptcyClear,     // 破产时清空债务并保住本金
        AllOrNothing,        // 本金 x15，再按本金全额贷高利贷
        MagnitudeUpUpgrade,  // 永久 +N% 涨幅
        MagnitudeSwing,      // 永久 ±N% 涨跌幅
        BuyAll,              // 今天买股票只能梭哈全部本金
        ForcedRamp,          // 前三次必涨/必跌，幅度按 rand(n,50) 递推
        LuckyWall,           // 持有期间所有跌幅翻成涨幅
        Curse,               // 当天所有正面结果翻成负面
        DailyMaxPlus,        // 每天时间上限永久 +N
        RefillToday,         // 立刻回满今天的时间
        NextDayForcedFlip,   // 直接结束今天，换明天第一次翻牌必涨/必跌 param%
        WorkPermanentBonus,  // 打工收益永久 +param%（按层数累加）
        NextFlipPositive,    // 下一次翻牌必涨，幅度取 10~16 区间
        ClearEvents,         // 立刻清空当天所有事件
        GenerateItems,       // 随机获得 2 件商店道具
        RandomEvent,         // 立刻插入一个随机事件
        PauseAtAction,       // 倒计时暂停到玩家下一次点击
        Soaring,             // 蒸蒸日上：N 秒内每次跳动都必涨
        Tendinitis,          // 腱鞘炎：除暂停菜单外，所有按钮要连点 3 下
        MadeInHeaven,        // 天堂制造：ALL 倒计时递减速度 xN
        ShakeFrequency,      // 震荡不定：行情跳动频率 xN
        JiaHao,              // 嘉豪：计时器数字停住，但时间照常流
        FreeShop,            // 王之财宝：商店全部免费
        WalpurgisNight,      // 瓦尔普吉斯之夜：商店半价，且每次进入都刷新
        Eruption,            // 爆裂黎明：翻牌时上下左右各连带翻开
        CrazyFace,           // 强强：表情与音效恒为大涨
        CountdownBonus       // 砸砸瓦鲁多：每次倒计时额外 +N 秒（永久）
    }

    /// <summary>
    /// ALL IN 模式的临时/长期状态。事件当天生效的效果都进这里，由各个系统在关键点查询。
    /// </summary>
    public static class AllModeEffects
    {
        // 当日效果
        static float workMultiplier = 1f;
        static bool workOnlyToday;
        static float volatilityMultiplier = 1f;
        static bool flipLockedToday;
        static bool buyLockedToday;
        static float forcedDelta;
        static int forcedLeft;
        static float timeDriftMultiplier = 1f;
        static float workAssetPercent;
        static float workAssetMinimum;

        // 长期效果（道具留在背包就一直生效）
        public static int BagBonus { get; private set; }
        public static int ShopBonus { get; private set; }
        static float grudgeFactor;      // 上一次亏损幅度 × 0.05
        static bool liquidationFloor;
        static bool bankruptcyClear;
        static bool rescueUsed;
        static float upMagnitudeBonus;
        static float downMagnitudeBonus;
        static bool buyAllToday;
        static bool luckyWall;
        static bool curseToday;
        static int rampLeft;
        static int rampN = 1;
        static float rampSign = 1f;
        static bool nextFlipForced;
        static bool nextFlipPositive;
        static float nextFlipForcedPercent;
        static float permanentWorkBonus;

        // 天堂制造：倒计时递减倍率（1 = 正常）
        static float countdownSpeed = 1f;
        public static float CountdownSpeed => countdownSpeed;

        // 震荡不定：行情跳动频率倍率
        static float tickSpeed = 1f;
        public static float TickSpeed => tickSpeed;

        // 嘉豪：计时器数字冻结（时间照常流动）
        static bool jiaHaoToday;
        public static bool JiaHaoActive => jiaHaoToday;

        // 商店类事件
        static bool freeShopToday;
        static bool halfShopToday;
        public static bool ShopFreeToday => freeShopToday;
        public static bool ShopHalfToday => halfShopToday;
        public static bool ShopRefreshOnEntryToday => halfShopToday;

        // 爆裂黎明
        static bool eruptionToday;
        public static bool EruptionActive => eruptionToday;

        // 强强：表情/音效恒为大涨
        static bool crazyFaceToday;
        // 腱鞘炎需要连续点击的次数，0 表示未生效。
        static int tendinitisClicks;
        public static bool CrazyFaceActive => crazyFaceToday;

        // 砸砸瓦鲁多：倒计时基础时长加成（永久累加）
        static float countdownBonus;
        public static float CountdownBonus => countdownBonus;

        // 蒸蒸日上：窗口期内每个跳动都强制上涨
        static float soaringUntil = -1f;

        // 上一次翻牌结果，供「强者思维 / 弱者思维」判断
        static float lastFlipPercent;
        static bool hasLastFlip;

        // 关掉 Domain Reload 时静态字段会跨 Play 会话残留，进场先清一遍。
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ResetForNewGame();
        }

        public static bool Enabled => GameMode.IsAllIn;
        public static float VolatilityMultiplier => Enabled ? volatilityMultiplier : 1f;
        public static float TimeDriftMultiplier => Enabled ? timeDriftMultiplier : 1f;
        public static bool BuyAllToday => Enabled && buyAllToday;
        public static bool Soaring => Enabled && UnityEngine.Time.time < soaringUntil;
        public static bool InvertPositiveResults => Enabled && curseToday;
        public static float UpMagnitudeBonus => Enabled ? upMagnitudeBonus : 0f;
        public static float DownMagnitudeBonus => Enabled ? downMagnitudeBonus : 0f;
        public static bool WorkOnly => Enabled && workOnlyToday;
        public static bool CanFlip => !Enabled || (!flipLockedToday && !buyLockedToday);
        public static bool CanBuy => !Enabled || !buyLockedToday;

        /// <summary>每天开始时清掉当日效果，长期道具效果保留。</summary>
        public static void OnNewDay()
        {
            // 当日打工效果。
            workMultiplier = 1f;
            workOnlyToday = false;
            workAssetPercent = 0f;
            workAssetMinimum = 0f;

            // 当日交易及翻牌限制。
            volatilityMultiplier = 1f;
            flipLockedToday = false;
            buyLockedToday = false;
            buyAllToday = false;
            curseToday = false;

            // 当日强制翻牌效果。
            forcedDelta = 0f;
            forcedLeft = 0;

            rampLeft = 0;
            rampN = 1;
            rampSign = 1f;

            // 行情及倒计时效果。
            timeDriftMultiplier = 1f;
            countdownSpeed = 1f;
            tickSpeed = 1f;
            jiaHaoToday = false;

            // 当日商店效果。
            freeShopToday = false;
            halfShopToday = false;

            // 当日特殊事件。
            eruptionToday = false;
            crazyFaceToday = false;
            soaringUntil = -1f;

            // 清除腱鞘炎。
            tendinitisClicks = 0;
            Kurumi.UI.ClickGateOverlay.Close();

            // 清除当日暂停及剩余冻结请求。
            Kurumi.UI.AllInMode.ResumeAfterAction();
            AllInClock.ResetForNewGame();
        }

        // 幸运壁垒：每经过一个时间单位（翻一次牌）自毁概率 +1%（基础 1%）
        static int wallUnits;
        public static int LuckyWallUnits => wallUnits;

        public static void OnFlip(float percent)
        {
            if (!Enabled) return;

            lastFlipPercent = percent;
            hasLastFlip = true;

            if (percent < 0f && grudgeFactor > 0f)
            {
                nextMagnitudeBonus = grudgeFactor * -percent;
            }
        }

        // 每次翻牌前检查幸运壁垒是否自毁。
        private static void CheckLuckyWall()
        {
            if (!Enabled || !luckyWall) return;

            wallUnits++;

            float chance = Mathf.Clamp01(
                wallUnits * 0.01f);

            if (UnityEngine.Random.value < chance)
            {
                luckyWall = false;
                wallUnits = 0;

                SettlementToast.Notify(
                    "幸运壁垒碎了：这次没挡住。",
                    false);
            }
        }

        // 根据效果分别处理上涨和下跌。
        private static float AdjustResultDirection(float percent)
        {
            if (!Enabled) return percent;

            if (curseToday && percent > 0f)
                return -percent;

            if (luckyWall && percent < 0f && !curseToday)
                return -percent;

            return percent;
        }

        static float nextMagnitudeBonus;

        /// <summary>翻牌百分比出口：先套固定值，再套倍率与强者思维加成。</summary>
        public static float AdjustFlipPercent(float percent)
        {
            if (!Enabled) return percent;

            // 在确定翻牌结果之前检查壁垒。
            CheckLuckyWall();

            if (Soaring)
            {
                float normal = Kurumi.UI.AllInMode.NormalRangePercent;

                return AdjustResultDirection(
                    UnityEngine.Random.Range(
                        Mathf.Max(0.1f, normal), 50f)
                    * VolatilityMultiplier);
            }

            if (nextFlipForced)
            {
                nextFlipForced = false;

                return AdjustResultDirection(
                    nextFlipForcedPercent
                    * VolatilityMultiplier);
            }

            if (nextFlipPositive)
            {
                nextFlipPositive = false;

                return AdjustResultDirection(
                    UnityEngine.Random.Range(10f, 16f)
                    * VolatilityMultiplier);
            }

            if (forcedLeft > 0)
            {
                forcedLeft--;
                percent = forcedDelta;
            }

            if (rampLeft > 0)
            {
                float magnitude = Mathf.Abs(
                    UnityEngine.Random.Range(rampN, 51));

                rampLeft--;

                rampN = Mathf.Min(
                    50,
                    rampN + Mathf.RoundToInt(magnitude));

                percent = magnitude * rampSign;
            }

            percent *= VolatilityMultiplier;

            // 分别处理幸运壁垒和灾厄洪流。
            percent = AdjustResultDirection(percent);

            if (percent > 0f)
                percent += upMagnitudeBonus;
            else if (percent < 0f)
                percent -= downMagnitudeBonus;

            if (nextMagnitudeBonus > 0f)
            {
                percent += percent >= 0f
                    ? nextMagnitudeBonus
                    : -nextMagnitudeBonus;

                nextMagnitudeBonus = 0f;
            }

            return percent;
        }

        // 自动行情特殊效果。
        // 不消耗专门用于翻牌的效果次数。
        public static float AdjustAutomaticPercent(float percent)
        {
            if (!Enabled) return percent;

            // 蒸蒸日上：持续期间自动行情必涨。
            if (Soaring)
            {
                percent = Mathf.Max(
                    0.001f,
                    Mathf.Abs(percent));
            }

            // 通用波动倍率。
            percent *= VolatilityMultiplier;

            // 自动行情专属倍率。
            percent *= TimeDriftMultiplier;

            return percent;
        }

        /// <summary>打工收入出口。</summary>
        public static int AdjustWorkIncome(int amount, decimal totalAssets)
        {
            if (!Enabled) return amount;

            if (workAssetPercent > 0f)
            {
                int byAsset = Mathf.FloorToInt((float)totalAssets * workAssetPercent);
                amount = Mathf.Max(byAsset, Mathf.FloorToInt(workAssetMinimum));
            }
            amount = Mathf.RoundToInt(amount * workMultiplier * (1f + permanentWorkBonus));
            return amount;
        }

        // 「所有或一无所有」：现金 x15，然后按这份现金全额贷一笔高利贷。
        static bool ApplyAllOrNothing()
        {
            var stock = StockController.Instance;
            var margin = Kurumi.Economy.MarginAccount.Instance;

            if (stock == null || margin == null)
                return false;

            decimal principal = stock.Money;

            if (principal <= 0m)
                return false;

            if (principal > decimal.MaxValue / 30m)
                return false;

            stock.Money = principal * 15m;

            decimal amount = stock.Money;

            if (!margin.Borrow(
                Kurumi.Economy.MarginAccount.LoanKind.Usury,
                amount))
            {
                // 借贷失败，恢复原有现金。
                stock.Money = principal;

                return false;
            }

            return true;
        }


        /// <summary>腱鞘炎：把所有按钮（暂停菜单那棵子树除外）交给全屏拦截层，连点 N 下才生效。</summary>
        static void EnableTendinitis(int clicks)
        {
            var pauseRoot = GameObject.Find("暂停菜单(Panel)");
            var list = new System.Collections.Generic.List<UnityEngine.UI.Button>();
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(UnityEngine.FindObjectsInactive.Exclude))
            {
                if (b == null || !b.isActiveAndEnabled) continue;
                if (b.GetComponentInParent<PauseMenu>() != null) continue;
                if (pauseRoot != null && b.transform.IsChildOf(pauseRoot.transform)) continue;
                list.Add(b);
            }
            Kurumi.UI.ClickGateOverlay.Open(list, clicks);
            UnityEngine.Debug.Log($"[ALLIN] 腱鞘炎：接管 {list.Count} 个按钮，需连点 {clicks} 下");
        }

        /// <summary>道具生效入口。type 对应道具资源上的 allEffect 字段。</summary>
        public static void Apply(AllEffect effect, float param, string displayName)
        {
            TryApply(effect, param, displayName);
        }

        public static bool TryApply(AllEffect effect, float param, string displayName)
        {
            switch (effect)
            {
                case AllEffect.ShakeFrequency:
                    tickSpeed = param <= 0f ? 2f : Mathf.Max(1f, param);
                    break;
                case AllEffect.CountdownBonus:
                    countdownBonus += Mathf.Max(0f, param <= 0f ? 5f : param);
                    break;
                case AllEffect.Eruption:
                    eruptionToday = true;
                    break;
                case AllEffect.CrazyFace:
                    crazyFaceToday = true;
                    break;
                case AllEffect.FreeShop:
                    freeShopToday = true;
                    break;
                case AllEffect.WalpurgisNight:
                    halfShopToday = true;
                    break;
                case AllEffect.JiaHao:
                    jiaHaoToday = true;
                    break;
                case AllEffect.MadeInHeaven:
                    countdownSpeed = param <= 0f ? 2f : Mathf.Max(1f, param);
                    UnityEngine.Debug.Log($"[ALLIN] 天堂制造：倒计时速度 x{countdownSpeed:0.##}");
                    break;
                case AllEffect.Tendinitis:
                    tendinitisClicks = param <= 0f
                        ? 3
                        : Mathf.Max(1, Mathf.RoundToInt(param));

                    EnableTendinitis(tendinitisClicks);
                    break;
                case AllEffect.Soaring:
                    soaringUntil = UnityEngine.Time.time + Mathf.Max(0.2f, param);
                    UnityEngine.Debug.Log($"[ALLIN] 蒸蒸日上：{param:0.#} 秒内必涨");
                    break;
                case AllEffect.WorkOnly:
                    workOnlyToday = true;
                    workMultiplier = Mathf.Max(1f, param);
                    flipLockedToday = true;
                    buyLockedToday = true;
                    break;
                case AllEffect.WorkMultiplier:
                    workMultiplier *= Mathf.Max(0.01f, param);
                    break;
                case AllEffect.VolatilityMultiplier:
                    volatilityMultiplier *= Mathf.Max(0.01f, param);
                    break;
                case AllEffect.NoFlip:
                    flipLockedToday = true;
                    timeDriftMultiplier *= Mathf.Max(1f, param);
                    break;
                case AllEffect.ForcedFlipDelta:
                    forcedDelta = param;
                    forcedLeft = 1;
                    break;
                case AllEffect.ForcedFlipThree:
                    forcedDelta = param;
                    forcedLeft = 3;
                    break;
                case AllEffect.WorkAssetPercent:
                    workAssetPercent = param;
                    workAssetMinimum = 200f;
                    break;
                case AllEffect.GambleAssets:
                    ApplyGamble();
                    break;
                case AllEffect.LiquidationFloor:
                    liquidationFloor = true;
                    rescueUsed = false;
                    break;
                case AllEffect.BagSlot:
                    BagBonus += 1;
                    break;
                case AllEffect.ShopSlot:
                    ShopBonus += 1;
                    break;
                case AllEffect.FreezeAllTimer:
                    AllInClock.Freeze(param);
                    break;
                case AllEffect.GrudgeMagnitude:
                    grudgeFactor = Mathf.Max(0.01f, param); // 0.05 = 上次亏损的 5%
                    break;
                case AllEffect.WeakMind:
                    grudgeFactor = Mathf.Max(grudgeFactor, param);
                    break;
                case AllEffect.BankruptcyClear:
                    bankruptcyClear = true;
                    rescueUsed = false;
                    break;
                case AllEffect.AllOrNothing:
                    if (!ApplyAllOrNothing())
                        return false;
                    break;
                case AllEffect.MagnitudeUpUpgrade:
                    upMagnitudeBonus += Mathf.Max(0f, param);
                    break;
                case AllEffect.MagnitudeSwing:
                    upMagnitudeBonus += Mathf.Max(0f, param);
                    downMagnitudeBonus += Mathf.Max(0f, param);
                    break;
                case AllEffect.ForcedRamp:
                    rampLeft = 3;
                    rampN = 1;
                    rampSign = param >= 0f ? 1f : -1f;
                    break;
                case AllEffect.LuckyWall:
                    if (!luckyWall)
                    {
                        luckyWall = true;
                        wallUnits = 0;
                    }
                    break;
                case AllEffect.Curse:
                    curseToday = true;
                    break;
                case AllEffect.DailyMaxPlus:
                    {
                        var clock = TimeController.Instance;

                        if (clock == null || param <= 0f)
                            return false;

                        clock.AddDailyMax(Mathf.RoundToInt(param));
                    }
                    break;
                case AllEffect.NextDayForcedFlip:
                    {
                        var clock = TimeController.Instance;
                        var board = UnityEngine.Object
                            .FindAnyObjectByType<CardBoardController>();

                        if (clock == null || board == null ||
                            board.IsDayEnded ||
                            clock.Remaining <= 0 ||
                            clock.Remaining != clock.DailyMax)
                        {
                            return false;
                        }

                        nextFlipForcedPercent = param;
                        nextFlipForced = true;

                        board.RequestEndDay();
                    }
                    break;
                case AllEffect.WorkPermanentBonus:
                    permanentWorkBonus += Mathf.Max(0.01f, param) * 0.01f;
                    break;
                case AllEffect.NextFlipPositive:
                    nextFlipPositive = true;
                    break;
                case AllEffect.ClearEvents:
                    {
                        var events = UnityEngine.Object
                            .FindAnyObjectByType<MarketEventController>();

                        if (events == null ||
                            events.ActiveEventCount == 0)
                        {
                            return false;
                        }

                        events.ClearAllActive();
                    }
                    break;
                case AllEffect.GenerateItems:
                    {
                        var bag = UnityEngine.Object
                            .FindAnyObjectByType<BackpackController>();

                        var dic = ItemsDic.Instance;

                        if (bag == null ||
                            dic == null ||
                            dic.itemsList == null)
                            return false;

                        var pool = new List<ItemData>();

                        foreach (var data in dic.itemsList)
                        {
                            if (data == null ||
                                data.shopWeight <= 0 ||
                                data.itemName == "邮件加急券")
                                continue;

                            if (data.allModeOnly && !GameMode.IsAllIn)
                                continue;

                            if (Kurumi.Economy.CreditEconomy.IsCreditItem(data.effect) &&
    !Kurumi.Economy.CreditEconomy.Enabled)
                                continue;

                            pool.Add(data);
                        }

                        int added = 0;

                        while (added < 2 && pool.Count > 0)
                        {
                            var pick = pool[
                                UnityEngine.Random.Range(0, pool.Count)];

                            pool.Remove(pick);

                            if (bag.AddItem(new BackpackItemData(pick)))
                                added++;
                        }

                        if (added == 0)
                            return false;
                    }
                    break;
                case AllEffect.RandomEvent:
                    {
                        var events = UnityEngine.Object
                            .FindAnyObjectByType<MarketEventController>();

                        if (events == null ||
                            !events.TryInsertRandomEvent())
                        {
                            return false;
                        }
                    }
                    break;
                case AllEffect.PauseAtAction:
                    Kurumi.UI.AllInMode.PauseUntilAction();
                    break;
                case AllEffect.RefillToday:
                    {
                        var clock = TimeController.Instance;
                        var board = UnityEngine.Object
                            .FindAnyObjectByType<CardBoardController>();

                        if (clock == null || board == null ||
                            board.IsDayEnded ||
                            clock.Remaining <= 0 ||
                            clock.Remaining >= clock.DailyMax)
                        {
                            return false;
                        }

                        clock.RefillToday();
                    }
                    break;
                case AllEffect.BuyAll:
                    buyAllToday = true;
                    break;
                case AllEffect.DeadWood:
                    break;

                case AllEffect.None:
                default:
                    return false;
            }

            if (AudioManager.Instance != null) AudioManager.Instance.PlayItemUse();
            SettlementToast.Notify("「" + displayName + "」已使用", true);

            return true;
        }

        static void ApplyGamble()
        {
            var acc = Kurumi.Economy.MarginAccount.Instance;
            var stock = StockController.Instance;
            if (stock == null) return;

            decimal assets = stock.Money + (acc != null ? acc.TotalAssets - stock.Money : 0m);
            if (acc != null) assets = acc.TotalAssets;
            if (assets <= 0m) return;

            bool win = UnityEngine.Random.value < 0.5f;
            decimal delta = win ? assets * 3m : -assets * 0.75m;
            stock.Money += delta;
            SettlementToast.Notify(win
                ? "孤注一掷：赢了，资产变成四倍！"
                : "孤注一掷：输了，只剩四分之一。", win);
        }

        /// <summary>「屹立不倒」：爆仓前消费一次，返回是否还有护身符。</summary>
        public static bool TryConsumeLiquidationFloor()
        {
            if (!Enabled || !liquidationFloor || rescueUsed) return false;
            rescueUsed = true;
            return true;
        }

        /// <summary>「遍历死地而后生」：真破产前消费一次。</summary>
        public static bool TryConsumeBankruptcyClear()
        {
            if (!Enabled || !bankruptcyClear || rescueUsed) return false;
            rescueUsed = true;
            return true;
        }

        /// <summary>亏损后可能触发平仓/破产时调用，返回被抬到的现金值。</summary>
        public static void RescueLiquidation(ref decimal money)
        {
            if (!Enabled || !liquidationFloor || rescueUsed) return;
            var acc = Kurumi.Economy.MarginAccount.Instance;
            if (acc == null || acc.TotalDebt <= 0m) return;

            // 警戒线：让维持担保比例刚好回到 50% 的净资产
            decimal need = acc.TotalDebt * 0.5m - money;
            if (need <= 0m) return;
            money += need;
            rescueUsed = true;
            SettlementToast.Notify("屹立不倒：把资产拉回了警戒线。", true);
        }

        /// <summary>真正破产前调用；成功兜住返回 true。</summary>
        public static bool TryPreventBankruptcy(ref decimal money, decimal debt)
        {
            if (!Enabled || !bankruptcyClear || rescueUsed) return false;
            rescueUsed = true;
            money = money < 5000m ? 5000m : money;
            SettlementToast.Notify("遍历死地而后生：债务一笔勾销。", true);
            return true;
        }

        // ================= 存档 / 跨局复位 =================

        [System.Serializable]
        public class EffectState
        {
            // 当日基础效果。
            public float workMultiplier;
            public bool workOnlyToday;
            public float volatilityMultiplier;
            public bool flipLockedToday;
            public bool buyLockedToday;
            public float forcedDelta;
            public int forcedLeft;
            public float timeDriftMultiplier;
            public float workAssetPercent;
            public float workAssetMinimum;

            // 长期扩容效果。
            public int bagBonus;
            public int shopBonus;

            // 生存保护及强者思维。
            public float grudgeFactor;
            public bool liquidationFloor;
            public bool bankruptcyClear;
            public bool rescueUsed;
            public float lastFlipPercent;
            public bool hasLastFlip;
            public float nextMagnitudeBonus;

            // 倒计时及行情。
            public float countdownSpeed;
            public float countdownBonus;
            public float tickSpeed;
            public bool jiaHaoToday;
            public float soaringRemaining;
            public float clockPending;

            // 当日特殊效果。
            public bool freeShopToday;
            public bool halfShopToday;
            public bool eruptionToday;
            public bool crazyFaceToday;
            public bool curseToday;
            public bool buyAllToday;
            public int tendinitisClicks;

            // 幸运壁垒及累计次数。
            public bool luckyWall;
            public int wallUnits;

            // 永久数值加成。
            public float upMagnitudeBonus;
            public float downMagnitudeBonus;
            public float permanentWorkBonus;

            // 连续强制翻牌。
            public int rampLeft;
            public int rampN;
            public float rampSign;

            // 等待下一次翻牌的效果。
            public bool nextFlipForced;
            public bool nextFlipPositive;
            public float nextFlipForcedPercent;
        }

        // 获取所有特殊效果的当前状态。
        public static string CaptureState()
        {
            return JsonUtility.ToJson(new EffectState
            {
                workMultiplier = workMultiplier,
                workOnlyToday = workOnlyToday,
                volatilityMultiplier = volatilityMultiplier,
                flipLockedToday = flipLockedToday,
                buyLockedToday = buyLockedToday,
                forcedDelta = forcedDelta,
                forcedLeft = forcedLeft,
                timeDriftMultiplier = timeDriftMultiplier,
                workAssetPercent = workAssetPercent,
                workAssetMinimum = workAssetMinimum,

                bagBonus = BagBonus,
                shopBonus = ShopBonus,

                grudgeFactor = grudgeFactor,
                liquidationFloor = liquidationFloor,
                bankruptcyClear = bankruptcyClear,
                rescueUsed = rescueUsed,
                lastFlipPercent = lastFlipPercent,
                hasLastFlip = hasLastFlip,
                nextMagnitudeBonus = nextMagnitudeBonus,

                countdownSpeed = countdownSpeed,
                countdownBonus = countdownBonus,
                tickSpeed = tickSpeed,
                jiaHaoToday = jiaHaoToday,

                soaringRemaining = Mathf.Max(
                    0f, soaringUntil - UnityEngine.Time.time),

                clockPending = AllInClock.CapturePending(),

                freeShopToday = freeShopToday,
                halfShopToday = halfShopToday,
                eruptionToday = eruptionToday,
                crazyFaceToday = crazyFaceToday,
                curseToday = curseToday,
                buyAllToday = buyAllToday,
                tendinitisClicks = tendinitisClicks,

                luckyWall = luckyWall,
                wallUnits = wallUnits,

                upMagnitudeBonus = upMagnitudeBonus,
                downMagnitudeBonus = downMagnitudeBonus,
                permanentWorkBonus = permanentWorkBonus,

                rampLeft = rampLeft,
                rampN = rampN,
                rampSign = rampSign,

                nextFlipForced = nextFlipForced,
                nextFlipPositive = nextFlipPositive,
                nextFlipForcedPercent = nextFlipForcedPercent
            });
        }

        // 检查浮点数是否合法。
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value);
        }

        private static bool IsNonNegative(float value)
        {
            return IsFinite(value) && value >= 0f;
        }

        // 校验特殊效果存档。
        public static bool ValidateState(string json)
        {
            // 暂时兼容旧存档。
            if (string.IsNullOrEmpty(json))
                return true;

            try
            {
                var s = JsonUtility.FromJson<EffectState>(json);

                if (s == null) return false;

                return
                    IsNonNegative(s.workMultiplier) &&
                    IsNonNegative(s.volatilityMultiplier) &&
                    IsNonNegative(s.timeDriftMultiplier) &&
                    IsNonNegative(s.workAssetPercent) &&
                    IsNonNegative(s.workAssetMinimum) &&

                    IsFinite(s.forcedDelta) &&
                    s.forcedLeft >= 0 &&
                    s.forcedLeft <= 3 &&

                    s.bagBonus >= 0 &&
                    s.shopBonus >= 0 &&

                    IsNonNegative(s.grudgeFactor) &&
                    IsFinite(s.lastFlipPercent) &&
                    IsNonNegative(s.nextMagnitudeBonus) &&

                    IsNonNegative(s.countdownSpeed) &&
                    IsNonNegative(s.countdownBonus) &&
                    IsNonNegative(s.tickSpeed) &&
                    IsNonNegative(s.soaringRemaining) &&
                    IsNonNegative(s.clockPending) &&

                    s.wallUnits >= 0 &&
                    s.wallUnits <= 100 &&
                    s.tendinitisClicks >= 0 &&

                    IsNonNegative(s.upMagnitudeBonus) &&
                    IsNonNegative(s.downMagnitudeBonus) &&
                    IsNonNegative(s.permanentWorkBonus) &&

                    s.rampLeft >= 0 &&
                    s.rampLeft <= 3 &&
                    s.rampN >= 0 &&
                    s.rampN <= 50 &&
                    IsFinite(s.rampSign) &&

                    IsFinite(s.nextFlipForcedPercent);
            }
            catch
            {
                return false;
            }
        }

        // 直接恢复状态，不重新执行道具。
        public static void RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                ResetForNewGame();
                return;
            }

            if (!ValidateState(json))
            {
                throw new System.ArgumentException(
                    "ALL IN 特殊效果存档无效");
            }

            var s = JsonUtility.FromJson<EffectState>(json);

            workMultiplier = s.workMultiplier > 0f
                ? s.workMultiplier : 1f;

            workOnlyToday = s.workOnlyToday;

            volatilityMultiplier = s.volatilityMultiplier > 0f
                ? s.volatilityMultiplier : 1f;

            flipLockedToday = s.flipLockedToday;
            buyLockedToday = s.buyLockedToday;

            forcedDelta = s.forcedDelta;
            forcedLeft = s.forcedLeft;

            timeDriftMultiplier = s.timeDriftMultiplier > 0f
                ? s.timeDriftMultiplier : 1f;

            workAssetPercent = s.workAssetPercent;
            workAssetMinimum = s.workAssetMinimum;

            BagBonus = s.bagBonus;
            ShopBonus = s.shopBonus;

            grudgeFactor = s.grudgeFactor;
            liquidationFloor = s.liquidationFloor;
            bankruptcyClear = s.bankruptcyClear;
            rescueUsed = s.rescueUsed;

            lastFlipPercent = s.lastFlipPercent;
            hasLastFlip = s.hasLastFlip;
            nextMagnitudeBonus = s.nextMagnitudeBonus;

            countdownSpeed = s.countdownSpeed > 0f
                ? s.countdownSpeed : 1f;

            countdownBonus = s.countdownBonus;

            tickSpeed = s.tickSpeed > 0f
                ? s.tickSpeed : 1f;

            jiaHaoToday = s.jiaHaoToday;

            soaringUntil = s.soaringRemaining > 0f
                ? UnityEngine.Time.time + s.soaringRemaining
                : -1f;

            AllInClock.RestorePending(s.clockPending);

            freeShopToday = s.freeShopToday;
            halfShopToday = s.halfShopToday;
            eruptionToday = s.eruptionToday;
            crazyFaceToday = s.crazyFaceToday;
            curseToday = s.curseToday;
            buyAllToday = s.buyAllToday;

            luckyWall = s.luckyWall;
            wallUnits = s.luckyWall ? s.wallUnits : 0;

            upMagnitudeBonus = s.upMagnitudeBonus;
            downMagnitudeBonus = s.downMagnitudeBonus;
            permanentWorkBonus = s.permanentWorkBonus;

            rampLeft = s.rampLeft;
            rampN = Mathf.Max(1, s.rampN);
            rampSign = s.rampSign < 0f ? -1f : 1f;

            nextFlipForced = s.nextFlipForced;
            nextFlipPositive = s.nextFlipPositive;
            nextFlipForcedPercent = s.nextFlipForcedPercent;

            // 重新建立腱鞘炎拦截层。
            Kurumi.UI.ClickGateOverlay.Close();

            tendinitisClicks = s.tendinitisClicks;

            if (Enabled && tendinitisClicks > 0)
            {
                EnableTendinitis(tendinitisClicks);
            }
        }

        /// <summary>
        /// 开新局 / 回主菜单时把长期道具效果也清掉。
        /// 这些是静态字段，不清会像 GameResultPanel.AnyShown 那样残留到下一局。
        /// </summary>
        public static void ResetForNewGame()
        {
            // 先清除全部当日效果。
            OnNewDay();

            // 背包及商店扩容。
            BagBonus = 0;
            ShopBonus = 0;

            // 投资幅度加成。
            upMagnitudeBonus = 0f;
            downMagnitudeBonus = 0f;

            // 打工永久收益加成。
            permanentWorkBonus = 0f;

            // 永久倒计时加成。
            countdownBonus = 0f;

            // 强者思维及历史翻牌记录。
            grudgeFactor = 0f;
            lastFlipPercent = 0f;
            hasLastFlip = false;
            nextMagnitudeBonus = 0f;

            // 生存保护效果。
            liquidationFloor = false;
            bankruptcyClear = false;
            rescueUsed = false;

            // 幸运壁垒。
            luckyWall = false;
            wallUnits = 0;

            // 等待下一次翻牌的效果。
            nextFlipForced = false;
            nextFlipForcedPercent = 0f;
            nextFlipPositive = false;
        }

        public static string Describe()
        {
            var sb = new System.Text.StringBuilder();
            if (workOnlyToday) sb.Append("· 今天只能打工\n");
            if (Mathf.Abs(workMultiplier - 1f) > 0.01f) sb.Append("· 打工收入 x").Append(workMultiplier.ToString("0.##")).Append('\n');
            if (Mathf.Abs(volatilityMultiplier - 1f) > 0.01f) sb.Append("· 涨跌幅 x").Append(volatilityMultiplier.ToString("0.##")).Append('\n');
            if (flipLockedToday) sb.Append("· 今天不能翻牌\n");
            if (buyLockedToday) sb.Append("· 今天不能买股票\n");
            if (forcedLeft > 0) sb.Append("· 前 ").Append(forcedLeft).Append(" 次翻牌固定 ").Append(forcedDelta.ToString("0")).Append("%\n");
            if (Mathf.Abs(timeDriftMultiplier - 1f) > 0.01f) sb.Append("· 时间流逝涨跌 x").Append(timeDriftMultiplier.ToString("0.##")).Append('\n');
            if (BagBonus > 0) sb.Append("· 背包 +").Append(BagBonus).Append('\n');
            if (ShopBonus > 0) sb.Append("· 商店 +").Append(ShopBonus).Append('\n');
            if (grudgeFactor > 0f) sb.Append("· 强者思维：亏得越多，下次幅度越大\n");
            if (liquidationFloor) sb.Append("· 屹立不倒：兜住平仓线\n");
            if (bankruptcyClear) sb.Append("· 遍历死地而后生：破产前清债\n");
            return sb.Length == 0 ? "当前没有生效中的 ALL IN 效果\n" : sb.ToString();
        }
    }

    /// <summary>ALL IN 倒计时的冻结请求队列，由 AllInMode 每帧取走。</summary>
    public static class AllInClock
    {
        static float pending;

        public static void Freeze(float seconds) => pending += Mathf.Max(0f, seconds);

        /// <summary>新开一局时清掉待冻结的时间（静态状态不会随场景重载复位）。</summary>
        public static void ResetForNewGame() => pending = 0f;

        /// <summary>存档用：尚未消费的冻结秒数。</summary>
        public static float CapturePending() => pending;
        public static void RestorePending(float seconds) => pending = Mathf.Max(0f, seconds);

        public static float TakePending()
        {
            float v = pending;
            pending = 0f;
            return v;
        }
    }
}
