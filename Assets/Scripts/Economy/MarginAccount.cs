using System;
using Kurumi.UI;
using UnityEngine;
using UnityEngine.Events;

namespace Kurumi.Economy
{
    /// <summary>
    /// ALL IN 模式的钱包扩展：贷款 + 杠杆账户。
    /// 只在这个模式里被按钮和价格跳动驱动，普通模式不碰它。
    /// </summary>
    public class MarginAccount : MonoBehaviour
    {
        public enum LoanKind
        {
            Normal = 0,   // 普通贷款
            Usury = 1,    // 高利贷
        }

        [Serializable]
        public class LoanProduct
        {
            public string name = "普通贷款";
            public decimal limit = 3000m;
            [Tooltip("每个结算日收取的利息比例")]
            public float dailyRate = 0.05f;
            [Tooltip("说明文字")]
            public string description = "";
        }

        [Header("贷款产品")]
        [SerializeField] private LoanProduct normalLoan = new LoanProduct
        {
            name = "普通贷款",
            limit = 3000m,
            dailyRate = 0.05f,
            description = "额度 3000，每天结算收 5% 利息。还不上时会被强制收走全部资产。",
        };

        [SerializeField] private LoanProduct usuryLoan = new LoanProduct
        {
            name = "高利贷",
            limit = 2000m,
            dailyRate = 0.2f,
            description = "额度 2000，每天结算收 20% 利息。来得快，死得也快。",
        };

        [Header("杠杆参数")]
        [SerializeField] private int minMultiplier = 1;
        [SerializeField] private int maxMultiplier = 100;

        [Tooltip("保证金亏到这个比例以下就强制平仓（0.3 = 只剩 30% 保证金）")]
        [SerializeField] private float liquidationRatio = 0.3f;

        [Tooltip("保证金亏到这个比例以下提示追保")]
        [SerializeField] private float callRatio = 0.5f;

        [Tooltip("保证金亏到这个比例以下进入警戒")]
        [SerializeField] private float warnRatio = 0.7f;

        public static MarginAccount Instance { get; private set; }

        public event UnityAction OnChanged;

        // 贷款
        private decimal normalDebt;
        private decimal usuryDebt;

        // 杠杆
        private int multiplier = 1;
        private decimal marginCash;      // 保证金（占用中的现金）
        private decimal openMargin;      // 开仓时的保证金，用来算维持担保比例
        private decimal borrowed;        // 借来的钱（持仓成本里不含保证金的部分）
        private int leverShares;
        private bool leverOpen;

        public int Multiplier
        {
            get => multiplier;
            set => multiplier = Mathf.Clamp(value, minMultiplier, maxMultiplier);
        }

        public int MinMultiplier => minMultiplier;
        public int MaxMultiplier => maxMultiplier;
        public bool LeverOpen => leverOpen;
        public decimal NormalDebt => normalDebt;
        public decimal UsuryDebt => usuryDebt;
        public decimal TotalDebt => normalDebt + usuryDebt;
        public decimal BorrowedCapital => borrowed;
        public decimal MarginCash => marginCash;
        public int LeverShares => leverShares;
        public float LiquidationRatio => liquidationRatio;
        public float CallRatio => callRatio;
        public float WarnRatio => warnRatio;
        public LoanProduct NormalLoan => normalLoan;
        public LoanProduct UsuryLoan => usuryLoan;

        /// <summary>持仓市值 + 保证金现金。</summary>
        public decimal Collateral
        {
            get
            {
                decimal price = StockController.Instance != null ? StockController.Instance.Stock.price : 0m;
                return leverShares * price;
            }
        }

        /// <summary>维持担保比例：担保物 ÷ 负债。没有负债时返回 99 表示安全。</summary>
        public decimal Ratio
        {
            get
            {
                if (openMargin <= 0m) return 99m;
                decimal ratio = Equity / openMargin;
                return ratio < 0m ? 0m : ratio;
            }
        }

        /// <summary>杠杆账户的净资产（用于展示收益）。</summary>
        public decimal Equity
        {
            get
            {
                decimal price = StockController.Instance != null ? StockController.Instance.Stock.price : 0m;
                return leverShares * price - borrowed;
            }
        }

        private void Awake()
        {
            Instance = this;

            // 老存档/旧场景里可能还存着 1.x 的比值，统一纠正成保证金口径
            if (liquidationRatio > 1f) liquidationRatio = 0.3f;
            if (callRatio > 1f) callRatio = 0.5f;
            if (warnRatio > 1f) warnRatio = 0.7f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Notify() => OnChanged?.Invoke();

        // ================= 贷款 =================

        /// <summary>总资产 = 现金 + 普通持仓市值，贷款额度按它折算。</summary>
        public decimal TotalAssets
        {
            get
            {
                var sc = StockController.Instance;
                if (sc == null) return 0m;
                decimal shares = sc.Stock != null ? sc.Stock.has : 0;
                decimal price = sc.Stock != null ? sc.Stock.price : 0m;
                return sc.Money + shares * price;
            }
        }

        /// <summary>贷前本金 = 总资产 ? 全部负债；借到的钱不算本金，避免用贷来的钱继续贷。</summary>
        public decimal LoanBase
        {
            get
            {
                decimal net = TotalAssets - TotalDebt - BorrowedCapital;
                return net > 0m ? net : 0m;
            }
        }

        /// <summary>普通贷款最多借到本金的 100%（1 倍），高利贷 1000%（10 倍）。</summary>
        public decimal LoanLimit(LoanKind kind)
        {
            decimal basis = LoanBase;
            return kind == LoanKind.Normal ? basis * 1m : basis * 10m;
        }

        public decimal LoanDebt(LoanKind kind) => kind == LoanKind.Normal ? normalDebt : usuryDebt;

        public bool CanBorrow(LoanKind kind, decimal amount, out string reason)
        {
            reason = null;
            if (amount <= 0m) { reason = "金额必须大于 0"; return false; }
            if (StockController.Instance == null) { reason = "经济系统未就绪"; return false; }

            decimal left = LoanLimit(kind) - LoanDebt(kind);
            if (amount > left)
            {
                reason = "超出额度，还能借 " + Kurumi.UI.MoneyText.WithSymbol(left);
                return false;
            }
            return true;
        }

        public bool Borrow(LoanKind kind, decimal amount)
        {
            if (!CanBorrow(kind, amount, out _)) return false;

            if (kind == LoanKind.Normal) normalDebt += amount;
            else usuryDebt += amount;

            StockController.Instance.Money += amount;
            Debug.Log("[Margin] 借入 " + (kind == LoanKind.Normal ? "普通贷款" : "高利贷") + " " + amount.ToString("0") + "，当前总负债 " + TotalDebt.ToString("0"));
            Notify();
            return true;
        }

        public bool Repay(LoanKind kind, decimal amount)
        {
            if (StockController.Instance == null) return false;

            decimal debt = LoanDebt(kind);
            if (debt <= 0m || amount <= 0m) return false;

            decimal pay = Math.Min(debt, Math.Min(amount, StockController.Instance.Money));
            if (pay <= 0m) return false;

            StockController.Instance.Money -= pay;
            if (kind == LoanKind.Normal) normalDebt -= pay;
            else usuryDebt -= pay;

            Notify();
            return true;
        }

        /// <summary>结算日：贷款计息；负债超过全部资产就算被强制收走（失败）。</summary>
        public bool AccrueDailyInterest()
        {
            bool changed = false;
            if (normalDebt > 0m)
            {
                normalDebt = Math.Round(normalDebt * (decimal)(1f + normalLoan.dailyRate), 2);
                changed = true;
            }
            if (usuryDebt > 0m)
            {
                usuryDebt = Math.Round(usuryDebt * (decimal)(1f + usuryLoan.dailyRate), 2);
                changed = true;
            }
            if (changed) Notify();
            return changed;
        }

        /// <summary>负债是否已经吃穿全部资产（贷款导致的失败线）。</summary>
        public bool IsDebtCrushing()
        {
            if (StockController.Instance == null) return false;

            // 口径：现金 + 普通持仓 + 杠杆净资产。杠杆仓位里的保证金和浮盈亏都算玩家的钱，
            // 漏掉它会出现「杠杆爆赚却被判定被利息吃穿」。
            decimal wealth = StockController.Instance.Money +
                             (StockController.Instance.Stock != null
                                 ? StockController.Instance.Stock.has * StockController.Instance.Stock.price
                                 : 0m) +
                             Equity;
            return TotalDebt > 0m && TotalDebt >= wealth;
        }

        // ================= 存档 =================

        [System.Serializable]
        public class AccountState
        {
            public float normalDebt;
            public float usuryDebt;
            public float marginCash;
            public float openMargin;
            public float borrowed;
            public int multiplier;
            public int leverShares;
            public bool leverOpen;
        }

        public string CaptureState() => JsonUtility.ToJson(new AccountState
        {
            normalDebt = (float)normalDebt,
            usuryDebt = (float)usuryDebt,
            marginCash = (float)marginCash,
            openMargin = (float)openMargin,
            borrowed = (float)borrowed,
            multiplier = multiplier,
            leverShares = leverShares,
            leverOpen = leverOpen
        });

        private static bool ValidAccountAmount(float value)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value < 0f)
            {
                return false;
            }

            try
            {
                decimal amount = (decimal)value;

                return amount >= 0m;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        public static bool ValidateState(string json)
        {
            // 非 ALL IN 模式允许没有贷款状态。
            if (string.IsNullOrEmpty(json))
                return true;

            try
            {
                AccountState s =
                    JsonUtility.FromJson<AccountState>(json);

                if (s == null)
                    return false;

                if (!ValidAccountAmount(s.normalDebt) ||
                    !ValidAccountAmount(s.usuryDebt) ||
                    !ValidAccountAmount(s.marginCash) ||
                    !ValidAccountAmount(s.openMargin) ||
                    !ValidAccountAmount(s.borrowed))
                {
                    return false;
                }

                if (s.multiplier < 1 ||
                    s.leverShares < 0)
                {
                    return false;
                }

                // 已开仓必须有有效持仓及保证金。
                if (s.leverOpen)
                {
                    return s.leverShares > 0 &&
                        s.openMargin > 0f &&
                        s.marginCash > 0f;
                }

                // 未开仓时不得残留杠杆仓位。
                return s.leverShares == 0 &&
                    s.borrowed == 0f &&
                    s.marginCash == 0f &&
                    s.openMargin == 0f;
            }
            catch
            {
                return false;
            }
        }

        public bool RestoreState(string json)
        {
            if (string.IsNullOrEmpty(json)) return true;
            if (!ValidateState(json)) return false;

            AccountState s = JsonUtility.FromJson<AccountState>(json);
            normalDebt = (decimal)s.normalDebt;
            usuryDebt = (decimal)s.usuryDebt;
            marginCash = (decimal)s.marginCash;
            openMargin = (decimal)s.openMargin;
            borrowed = (decimal)s.borrowed;
            multiplier = s.multiplier;
            leverShares = s.leverShares;
            leverOpen = s.leverOpen;
            Notify();
            return true;
        }

        /// <summary>开新局：清空负债与杠杆仓位（跨局残留会把新档直接压死）。</summary>
        public void ResetForNewGame()
        {
            normalDebt = 0m;
            usuryDebt = 0m;
            marginCash = 0m;
            openMargin = 0m;
            borrowed = 0m;
            multiplier = 1;
            leverShares = 0;
            leverOpen = false;
            Notify();
        }

        // ================= 杠杆 =================

        public bool CanOpenLeverage(decimal margin, out string reason)
        {
            reason = null;
            if (StockController.Instance == null) { reason = "经济系统未就绪"; return false; }
            if (leverOpen) { reason = "已有持仓，先平仓"; return false; }
            if (margin <= 0m) { reason = "保证金必须大于 0"; return false; }
            if (margin > StockController.Instance.Money) { reason = "现金不足"; return false; }
            if (StockController.Instance.Stock == null || StockController.Instance.Stock.price <= 0m)
            {
                reason = "股价异常";
                return false;
            }
            return true;
        }

        /// <summary>用 margin 现金做保证金，按 multiplier 倍融资开仓。</summary>
        public bool OpenLeverage(decimal margin, out string reason)
        {
            if (!CanOpenLeverage(margin, out reason)) return false;

            var stock = StockController.Instance.Stock;
            decimal total = margin * multiplier;
            decimal loan = total - margin;
            int shares = (int)(total / stock.price);
            if (shares <= 0)
            {
                reason = "资金不足以买入 1 股";
                return false;
            }

            StockController.Instance.Money -= margin;
            marginCash = margin;
            openMargin = margin;
            borrowed = shares * stock.price - margin;
            if (borrowed < 0m) borrowed = 0m;
            leverShares = shares;
            leverOpen = true;

            Debug.Log("[Margin] 开仓 " + multiplier + "x：保证金 " + margin.ToString("0") + "，借入 " + borrowed.ToString("0") + "，持仓 " + shares + " 股");
            Notify();
            return true;
        }

        /// <summary>平仓：卖出持仓、还掉借来的钱，剩余回现金。</summary>
        public decimal CloseLeverage()
        {
            if (!leverOpen || StockController.Instance == null) return 0m;

            var stock = StockController.Instance.Stock;
            decimal payout = leverShares * stock.price - borrowed;
            if (payout < 0m) payout = 0m;

            StockController.Instance.Money += payout;

            leverOpen = false;
            leverShares = 0;
            borrowed = 0m;
            marginCash = 0m;
            openMargin = 0m;

            Debug.Log("[Margin] 平仓，返还 " + payout.ToString("0.00"));
            Notify();
            return payout;
        }

        /// <summary>「遍历死地而后生」：把贷款债务整体抹掉，玩家带着现有现金继续。</summary>
        public void ClearDebtForSurvival()
        {
            normalDebt = 0m;
            usuryDebt = 0m;
            borrowed = 0m;
            leverOpen = false;
            leverShares = 0;
            marginCash = 0m;
            openMargin = 0m;
            Notify();
        }

        /// <summary>每次价格跳动后调用：跌破平仓线就爆仓。</summary>
        public bool CheckLiquidation()
        {
            if (!leverOpen) return false;
            if (Ratio >= (decimal)liquidationRatio) return false;

            // 屹立不倒：爆仓前把资产拉回警戒线（50%），本次不强平。
            if (Kurumi.Core.AllModeEffects.TryConsumeLiquidationFloor())
            {
                decimal need = openMargin * 0.5m - Equity;
                if (need > 0m) borrowed = System.Math.Max(0m, borrowed - need);
                Notify();
                global::SettlementToast.Notify("屹立不倒：把资产拉回了警戒线。", true);
                return false;
            }

            ForceLiquidate();
            return true;
        }

        /// <summary>强平：持仓被强制卖出，剩下的钱先还借款。</summary>
        public void ForceLiquidate()
        {
            if (!leverOpen || StockController.Instance == null) return;

            var stock = StockController.Instance.Stock;
            decimal proceeds = leverShares * stock.price;
            decimal left = proceeds - borrowed;
            if (left < 0m) left = 0m;

            StockController.Instance.Money += left;

            leverOpen = false;
            leverShares = 0;
            borrowed = 0m;
            marginCash = 0m;
            openMargin = 0m;

            Debug.LogWarning("[Margin] 爆仓：维持担保比例跌破 " + liquidationRatio + "，强制平仓返还 " + left.ToString("0.00"));
            Notify();
            Busted?.Invoke();
        }

        public event UnityAction Busted;
    }
}
