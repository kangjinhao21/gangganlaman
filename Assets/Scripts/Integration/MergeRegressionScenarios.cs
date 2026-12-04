#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using Object = UnityEngine.Object;
namespace Kurumi.Integration.Validation
{
    public static class MergeRegressionScenarios
    {
        static T One<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include).Single();
        static T Ref<T>(Object o, string field) where T : Object => (T)new SerializedObject(o).FindProperty(field).objectReferenceValue;
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        // Channel references are stable even when B renames a window during layout work.
        static InformationReaderView View(string name) => Ref<InformationReaderView>(One<InformationWindowController>(),
            name == "NewsOverlay" ? "news" : name == "ChatOverlay" ? "chat" : name == "MailOverlay" ? "mail" : "dm");
        static Button DayButton() => Ref<Button>(One<GameBridge>(), "nextDayButton");
        static void NextDay() { One<GameBridge>().RequestEndDay(); Check(One<GameBridge>().TryStartNextDay(), "Advance one settled day"); }
        public static IEnumerator Configuration()
        {
            var clock = One<TimeController>(); var board = One<CardBoardController>(); var ui = One<CardTestUI>(); var bridge = One<GameBridge>();
            var grid = Ref<RectTransform>(board, "gridParent"); var day = DayButton();
            Check(clock.Remaining == 10 && clock.DailyMax == 10, "10 time slots resolved through prefab override");
            Check(new SerializedObject(board).FindProperty("boardSize").intValue == 4 && grid.GetComponentsInChildren<Button>().Length == 16, "4x4 cards in actual scene");
            var layout = grid.GetComponent<GridLayoutGroup>();
            Check(layout.cellSize == new Vector2(80, 90) && layout.spacing == new Vector2(20, 15), $"Formal card size and spacing in actual scene: cell={layout.cellSize}, spacing={layout.spacing}, grid={grid.rect}");
            Check(grid.GetComponentsInChildren<GH.Game.UI.CardFaceFlip>().Length == 16 && grid.GetComponentsInChildren<GH.Game.UI.UICardDeal>().Length == 16, "B flip and deal animations retained on every card");
            Check(new SerializedObject(bridge).FindProperty("useSingleDayButton").boolValue, "Single day button enabled");
            Check(day == Ref<Button>(ui, "endDayButton") && day.onClick.GetPersistentEventCount() == 1 && day.onClick.GetPersistentMethodName(0) == "OnDayButtonClicked", "Top-left button uses A handler exactly once");
            Check(Ref<TMP_Text>(ui, "dayButtonLabel") == day.GetComponentInChildren<TMP_Text>(), "Day label points to the same button");
            Check(!Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include).Any(g => g.name.StartsWith("TestNextDayButton") || g.name.Contains("等待翻牌") || g.name.StartsWith("StatusText")), "Obsolete next-day button and wait prompt removed");
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
            {
                Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go) == 0, "No missing script: " + go.name);
                foreach (var component in go.GetComponents<Component>().Where(x => x))
                {
                    var prop = new SerializedObject(component).GetIterator();
                    while (prop.Next(true))
                        if (prop.propertyType == SerializedPropertyType.ObjectReference)
                            Check(prop.objectReferenceValue != null || prop.objectReferenceEntityIdValue == default, "Reference: " + go.name + "/" + prop.propertyPath);
                }
            }
            var titles = new[] { "新闻", "论坛/聊天", "邮件", "私聊" }; int index = 0;
            foreach (var prefix in new[] { "NewsOverlay", "ChatOverlay", "MailOverlay", "DMOverlay" })
            {
                var reader = View(prefix);
                Check(reader.channelTitle == titles[index++] && reader.entryButton.image.sprite != null, "B icon entry and correct channel identity " + prefix);
                Check(reader.entryButton.GetComponentInChildren<TMP_Text>().color.a == 0, "B icon-only label remains hidden " + prefix);
            }
            Canvas.ForceUpdateCanvases();
            var entries = Object.FindObjectsByType<InformationReaderView>(FindObjectsInactive.Include).Select(v => v.entryButton).Concat(new[] { One<WorkView>().workButton, One<ShopView>().shopButton, One<BackpackView>().OpenBackpack, day });
            foreach (var entry in entries)
            {
                var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, entry.transform.position) };
                var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
                Check(hits.Count > 0 && (hits[0].gameObject.transform == entry.transform || hits[0].gameObject.transform.IsChildOf(entry.transform)), "Entry receives actual pointer: " + entry.name);
            }
            var economy = One<StockController>(); economy.Stock.price = 100;
            var card = grid.GetComponentsInChildren<Button>().First(); float result = 0;
            Action<float> capture = p => result = p; board.CardRevealed += capture;
            card.onClick.Invoke(); card.onClick.Invoke(); board.CardRevealed -= capture;
            Check(clock.Remaining == 9 && economy.Stock.price == 100m * (decimal)(1f + result / 100f), "One flip costs once and updates stock");
            int spent = 0, started = 0; clock.TimeSpent += n => spent += n; clock.DayStarted += () => started++;
            day.onClick.Invoke();
            Check(clock.Remaining == 0 && spent == 0 && bridge.SettlementCount == 1, "Manual day end clears time without spending or duplicate settlement");
            Check(day.GetComponentInChildren<TMP_Text>().text == "进入次日" && day.IsInteractable(), "Same button changes to next-day action");
            day.onClick.Invoke(); yield return null;
            Check(clock.Remaining == 10 && started == 1 && bridge.CurrentDay == 2 && bridge.SettlementCount == 1, "Same button enters next day exactly once");
            Check(grid.GetComponentsInChildren<Button>().Length == 16 && day.GetComponentInChildren<TMP_Text>().text == "结束当天", "Grid and day label reset");
        }
        public static IEnumerator Stage3()
        {
            var clock = One<TimeController>(); var info = One<InformationWindowController>(); var market = One<MarketEventController>();
            var so = new SerializedObject(market);
            Check(so.FindProperty("morningPool").arraySize == 3 && so.FindProperty("insertPool").arraySize == 10, "Complete A long/short event pools retained");
            int spent = 0; clock.TimeSpent += n => spent += n;
            Check(!clock.TryUseCoffee(), "Coffee rejects full clock"); clock.TrySpend(1); int previous = spent;
            Check(clock.TryUseCoffee() && clock.Remaining == 10 && spent == previous, "Coffee adds one without advancing events");
            clock.TrySpend(1); Check(!clock.TryUseCoffee(), "Coffee limited to one slot per day");
            Check(!info.TryActivateInfoDiscount(8), "Membership unavailable on first day");
            Check(info.TryActivateInfoDiscount(2) && !info.TryActivateInfoDiscount(2), "Network activates once per day");
            var news = View("NewsOverlay"); int time = clock.Remaining;
            news.entryButton.onClick.Invoke(); yield return null;
            Check(clock.Remaining == time, "Network grants one free channel opening"); news.returnButton.onClick.Invoke();
            news.entryButton.onClick.Invoke(); Check(clock.Remaining == time - 1, "Second opening uses time"); news.returnButton.onClick.Invoke();
            NextDay(); clock.TrySpend(1); Check(clock.TryUseCoffee(), "Coffee resets next day");
            Check(info.TryActivateInfoDiscount(8), "Membership grants two free reads from day two");
            time = clock.Remaining;
            foreach (var prefix in new[] { "NewsOverlay", "ChatOverlay" }) { var v = View(prefix); v.entryButton.onClick.Invoke(); v.returnButton.onClick.Invoke(); }
            Check(clock.Remaining == time && !info.TryActivateInfoDiscount(2), "Shared free-read cap is two");
            news.entryButton.onClick.Invoke(); Check(clock.Remaining == time - 1, "Third opening charges time"); news.returnButton.onClick.Invoke();
            NextDay();
            info.Publish(One<GameBridge>().CurrentDay, "merge-rumor", "Rumor fixture", new[] { "visible", "visible", "visible", "visible" }, true);
            var rumor = news.pages.Single(p => p.eventId == "merge-rumor");
            news.pages = new[] { rumor }; news.entryButton.onClick.Invoke(); yield return null;
            Check(rumor.isRead && rumor.hasTruthSource && info.TryIdentifyRumor(rumor, out _), "Rumor identifier accepts a visible sourced article");
            Check(!info.TryIdentifyRumor(rumor, out _), "Rumor identifier only once per day"); news.returnButton.onClick.Invoke();
            NextDay(); news.entryButton.onClick.Invoke(); yield return null;
            Check(info.TryIdentifyRumor(rumor, out _), "Rumor identifier resets next day"); news.returnButton.onClick.Invoke();
            One<GameBridge>().RequestEndDay(); Check(!clock.TryUseCoffee() && !info.TryActivateInfoDiscount(2), "A items reject ended day");
        }
        public static IEnumerator Economy()
        {
            var stock = One<StockController>(); var work = One<WorkController>(); var view = One<WorkView>(); var panel = One<WorkPanel>();
            var clock = One<TimeController>(); var bridge = One<GameBridge>(); decimal before = stock.Money;
            Check(work.WorkCount == 2 && work.IncomePerWork == 50 && work.TimeCostPerWork == 3 && work.DailyMaxWorks == 2 &&
                !Object.FindObjectsByType<WorkActionController>(FindObjectsInactive.Include).Any(), "Only B work with formal values; obsolete A controller absent");
            Check(bridge.LastSettlement == null && new SerializedObject(bridge).FindProperty("settlementCharge").intValue == 40, "B formal daily charge retained");
            var desktop = Ref<CanvasGroup>(view, "desktopGroup");
            Check(desktop && desktop.interactable && desktop.blocksRaycasts, "Desktop lock reference valid");
            work.enabled = false; Check(!work.Work() && stock.Money == before && clock.Remaining == 10, "Disabled work rejects without side effects"); work.enabled = true;
            bool nestedRejected = false;
            Action<int> nested = _ => nestedRejected = !work.Work(); clock.TimeSpent += nested;
            int countEvents = 0; work.OnWorkCountChanged += () => countEvents++;
            for (int i = 0; i < 3; i++) { view.enabled = false; view.enabled = true; }
            view.workButton.onClick.Invoke(); view.workButton.onClick.Invoke();
            clock.TimeSpent -= nested;
            Check(nestedRejected && !desktop.interactable && !desktop.blocksRaycasts, "Reentrant work rejected and desktop locked during presentation");
            Check(stock.Money == before + 50 && work.WorkCount == 1 && clock.Remaining == 7 && countEvents == 1, "No repeated listener or busy payment");
            panel.gameObject.SetActive(false); view.workButton.onClick.Invoke(); panel.gameObject.SetActive(false);
            Check(desktop.interactable && desktop.blocksRaycasts, "Desktop restored when work panel closes");
            Check(stock.Money == before + 100 && clock.Remaining == 4 && work.WorkCount == 0 && !work.Work(), "Two-work limit holds even with sufficient time");
            NextDay(); Check(work.WorkCount == 2 && countEvents == 3, "Shared count reset forwarded once");
            clock.TrySpend(7); before = stock.Money; view.workButton.onClick.Invoke(); panel.gameObject.SetActive(false);
            Check(bridge.LastSettlement.CashBefore == before + 50 && clock.Remaining == 0 && !work.Work(), "Last-slot wage precedes settlement");
            Check(bridge.TryStartNextDay(), "Resume economy tests");
            var shop = One<ShopView>(); shop.shopButton.onClick.Invoke(); yield return null;
            var shopPanel = One<ShopPanel>();
            Check(clock.Remaining == 9 && shopPanel.gameObject.activeInHierarchy && shopPanel.ShopItemsList.Any(x => x.itemData), "B shop opens, charges one slot, populates items");
            var slot = shopPanel.ShopItemsList.First(x => x.itemData); shopPanel.UpdateItemDes(slot);
            var itemData = slot.itemData; before = stock.Money; int used = One<BackpackController>().UsedCapacity;
            shopPanel.buyButton.onClick.Invoke();
            Check(stock.Money == before - (decimal)itemData.price && One<BackpackController>().UsedCapacity == used + itemData.size, "Shop purchase credits bag and debits shared cash once");
            shopPanel.closeButton.onClick.Invoke();
            var bagView = One<BackpackView>(); bagView.OpenBackpack.onClick.Invoke(); yield return null;
            Check(One<BackpackPanel>().itemButtonList.Any(x => x.itemData && x.itemData.itemName == itemData.itemName), "Purchased item appears in B backpack UI");
            One<BackpackPanel>().Close.onClick.Invoke();
            var timeData = ScriptableObject.CreateInstance<ItemData>(); timeData.itemName = "merge-time-fixture"; timeData.ItemType = ItemType.Time; timeData.canUse = true; timeData.size = 1;
            var bag = One<BackpackController>(); Check(bag.AddItem(new BackpackItemData(timeData, 1)), "Add B time item");
            var fixture = new GameObject("merge-bag-fixture").AddComponent<BackpackItems>(); fixture.itemData = timeData;
            int prior = clock.Remaining; Check(bag.UseItem(fixture) && clock.Remaining == prior + 1, "B existing time-item effect remains functional"); Object.Destroy(fixture.gameObject);
            var debt = One<DebtController>(); decimal debtBefore = debt.Debt; int debtDay = debt.Day;
            Check(debt.DueDay == 7 && new SerializedObject(debt).FindProperty("initialDebt").intValue == 2000 && new SerializedObject(debt).FindProperty("dailyInterestRate").floatValue == 0, "B formal debt configuration retained");
            NextDay(); Check(debt.Day == debtDay + 1 && debt.Debt == debtBefore, "Debt advances exactly once with B formal zero interest");
            stock.Money = 1000; debtBefore = debt.Debt;
            Check(debt.Repay(100) && debt.Debt == debtBefore - 100 && stock.Money == 900, "Debt repayment shares economy cash");
            bridge.RequestEndDay(); before = stock.Money;
            Check(!One<ShopController>().BuyItem(new BackpackItemData(timeData, 1)) && stock.Money == before, "Shop blocked after day end");
        }

        public static IEnumerator Results(bool victory)
        {
            var stock = One<StockController>(); var debt = One<DebtController>();
            var result = One<GameResultPanel>(); var root = Ref<GameObject>(result, "root");
            Check(root && !root.activeSelf && Ref<Button>(result, "restartButton"), "B result panel is wired and initially hidden");
            if (victory)
            {
                stock.Money = 2500;
                Check(debt.Repay(2000) && debt.IsVictory && stock.Money == 500, "B repayment triggers victory with correct cash");
                Check(root.activeSelf && Ref<TMP_Text>(result, "titleText").text == "债务还清！", "B victory panel opens");
            }
            else
            {
                stock.Money = 0;
                // Preserve B's existing due-date boundary; this batch does not change its rules.
                while (debt.Day <= debt.DueDay)
                {
                    DayButton().onClick.Invoke();
                    var toast = One<SettlementToast>();
                    Check(Ref<GameObject>(toast, "root").activeSelf && Ref<TMP_Text>(toast, "label").text.Contains("生活费 -¥40"), "B settlement toast retains formal expense");
                    DayButton().onClick.Invoke(); yield return null;
                }
                Check(debt.IsBankrupt && root.activeSelf && Ref<TMP_Text>(result, "titleText").text == "破产了……", "B bankruptcy panel opens after its configured deadline");
            }
            Ref<Button>(result, "restartButton").onClick.Invoke();
            yield return null; yield return null;
            Check(One<GameBridge>().CurrentDay == 1 && One<TimeController>().Remaining == 10 &&
                One<StockController>().Money == 1000 && One<DebtController>().Debt == 2000 &&
                One<WorkController>().WorkCount == 2, "B restart reloads scene and resets all shared systems");
            Check(!Ref<GameObject>(One<GameResultPanel>(), "root").activeSelf && DayButton().IsInteractable(), "Restart hides result and restores the single day button");
        }
    }
}
#endif
