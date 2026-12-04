#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Kurumi.Integration.Validation
{
    // Editor-only verification, guarded to run in the disposable copy only.
    // No original private state is read through reflection. SerializedObject
    // configures only Inspector-visible fixture parameters in the isolated scene.
    public static class IntegrationRegressionScenarios
    {
        private static int checks;
        public static void EnsureIsolatedCopy()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!project.Replace('\\', '/').Contains("/Temp/Stage2IntegrationValidation/Project") ||
                !File.Exists(Path.Combine(project, ".stage2-validation-copy")))
                throw new InvalidOperationException("Run the suite only in the marked disposable validation project.");
        }
        private static T One<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include).Single();
        private static T Maybe<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include).SingleOrDefault();
        private static void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        private static InformationReaderView View(string prefix)
        {
            string field = prefix == "NewsOverlay" ? "news" : prefix == "ChatOverlay" ? "chat" : prefix == "MailOverlay" ? "mail" : "dm";
            return (InformationReaderView)new SerializedObject(One<InformationWindowController>()).FindProperty(field).objectReferenceValue;
        }
        private static Button NamedButton(string prefix) => Object.FindObjectsByType<Button>(FindObjectsInactive.Include).Single(b => b.name.StartsWith(prefix, StringComparison.Ordinal));
        private static RectTransform Grid() => Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include).Single(t => t.name.StartsWith("CardGrid", StringComparison.Ordinal));
        private static Button Card() => Grid().GetComponentsInChildren<Button>(true).First(b => b.gameObject.activeSelf && b.interactable);
        private static InformationArticleView[] Rows(InformationReaderView v) => v.scrollRect.content.GetComponentsInChildren<InformationArticleView>(true).Where(a => a != v.articleTemplate && a.gameObject.activeSelf).ToArray();
        private static InformationArticleView Article(InformationReaderView v, InformationPage page) => Rows(v).Single(a => a.titleText.text.Contains(page.title));
        private static void Open(InformationReaderView v) => v.entryButton.onClick.Invoke();
        private static void Close(InformationReaderView v) => v.returnButton.onClick.Invoke();
        private static void SetPriceAndCash(decimal price, decimal cash)
        {
            var s = One<StockController>(); s.Stock.price = price; s.Money = cash; s.Stock = s.Stock;
        }
        private static TMP_Text Bulletin() => Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include).Single(t => t.name.StartsWith("EventBulletin", StringComparison.Ordinal));
        public static void ConfigureBeforePlay(string scenario)
        {
            EnsureIsolatedCopy();
            var market = Maybe<MarketEventController>();
            if (market && scenario != "default" && scenario != "original-a2" && !scenario.StartsWith("merge-")) market.enabled = false;
        }
        private static void SetPool(MarketEventController market, string property, MarketEventDefinition[] values)
        {
            var inspector = new SerializedObject(market);
            var pool = inspector.FindProperty(property); pool.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) pool.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            inspector.ApplyModifiedPropertiesWithoutUndo();
        }
        private static MarketEventDefinition.Node Node(int id, int parent, int duration, float chance = 0, float up = 0, float down = 0) => new MarketEventDefinition.Node
        {
            id = id, parentId = parent, duration = duration,
            upChancePoints = chance, upMagnitudePoints = up, downMagnitudePoints = down,
            headline = "fixture-node-" + id,
            news = "fixture-news-" + id, chat = "fixture-chat-" + id,
            mail = "fixture-mail-" + id, dm = "fixture-dm-" + id
        };
        private static MarketEventDefinition Event(string id, bool real, bool crosses, params MarketEventDefinition.Node[] nodes)
        {
            var data = ScriptableObject.CreateInstance<MarketEventDefinition>();
            data.eventId = id; data.isTrueEvent = real; data.crossesDays = crosses; data.nodes = nodes;
            foreach (var n in nodes) n.headline = id + "-node-" + n.id;
            return data;
        }
        private static MarketEventController ConfigureMarket(MarketEventDefinition[] morning, MarketEventDefinition[] insert = null, int count = 1)
        {
            var m = One<MarketEventController>(); Check(!m.enabled, "Fixture must precede the first market Start.");
            SetPool(m, "morningPool", morning); SetPool(m, "insertPool", insert ?? Array.Empty<MarketEventDefinition>());
            m.morningCount = count; m.maxInserts = 1; m.maxActive = 2; m.maxNewPerDay = 2;
            m.insertChance = 0; m.baseUpChance = 0; m.upRange = Vector2.one * 8; m.downRange = Vector2.one * 8;
            return m;
        }
        private static void ChannelsHave(string id)
        {
            foreach (var v in Object.FindObjectsByType<InformationReaderView>(FindObjectsInactive.Include))
                Check(v.pages.Count(p => p.eventId == id) == 1, "One publication in each channel: " + id + "/" + v.name);
        }
        private static int Published(string prefix) => View("NewsOverlay").pages.Count(p => p.eventId != null && p.eventId.StartsWith(prefix, StringComparison.Ordinal));
        private static Rect WorldRect(RectTransform t)
        {
            var c = new Vector3[4]; t.GetWorldCorners(c); return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }
        private static void FontChecks()
        {
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                Check(t.font, "Missing font: " + t.name);
                foreach (char c in t.text.Where(c => c >= '\u4e00' && c <= '\u9fff').Distinct())
                    Check(t.font.HasCharacter(c, true, true), "Missing glyph " + c + " in " + t.font.name);
            }
        }
        public static IEnumerator Run(string scenario)
        {
            EnsureIsolatedCopy(); checks = 0;
            Check(Application.isPlaying, "Scenario must execute in actual Unity Play Mode.");
            IEnumerator work;
            switch (scenario)
            {
                case "merge-config": work = MergeRegressionScenarios.Configuration(); break;
                case "merge-stage3": work = MergeRegressionScenarios.Stage3(); break;
                case "merge-economy": work = MergeRegressionScenarios.Economy(); break;
                case "merge-result-victory": work = MergeRegressionScenarios.Results(true); break;
                case "merge-result-bankrupt": work = MergeRegressionScenarios.Results(false); break;
                case "default": work = DefaultScene(); break;
                case "true-order": work = TrueOrder(); break;
                case "false": work = FalseEvent(); break;
                case "bounds": work = Bounds(); break;
                case "branches": work = Branches(); break;
                case "multi-slot": work = MultiSlot(); break;
                case "insert-limit": case "active-limit": case "new-limit": work = InsertLimits(scenario); break;
                case "bulletins": work = Bulletins(); break;
                case "cross-day": work = CrossDay(); break;
                case "endings": work = Endings(); break;
                case "trading": work = Trading(); break;
                case "readers": work = Readers(); break;
                case "original-card": work = OriginalCard(); break;
                case "original-a2": work = OriginalA2(); break;
                case "original-price": work = OriginalPrice(); break;
                default: throw new ArgumentOutOfRangeException(nameof(scenario));
            }
            yield return work; FontChecks();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../../state/Stage2Integration/T05-cases"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, scenario + ".json"), "{\"scenario\":\"" + scenario + "\",\"result\":\"passed\",\"checks\":" + checks + ",\"privateLegacyReflection\":false,\"unityPlayMode\":" + Application.isPlaying.ToString().ToLowerInvariant() + ",\"unityVersion\":\"" + Application.unityVersion + "\"}");
            Debug.Log("[Integration QA] " + scenario + " passed, checks=" + checks);
        }
        private static IEnumerator DefaultScene()
        {
            var m = One<MarketEventController>(); var s = One<StockController>(); var clock = One<TimeController>();
            Check(m.enabled, "Market controller active."); Check(View("NewsOverlay").pages.Any(p => !string.IsNullOrEmpty(p.eventId)), "Configured morning pool publishes articles.");
            Check(clock.DailyMax == 10 && clock.Remaining == 10, "A ten-slot scene override retained.");
            Check(Grid().GetComponentsInChildren<Button>().Length == 16, "A 4x4 scene override retained.");
            Check(m.morningCount == 1 && m.insertChance == 15 && m.maxInserts == 1, "Original configuration retained.");
            Canvas.ForceUpdateCanvases();
            Check(!WorldRect((RectTransform)Bulletin().transform.parent).Overlaps(WorldRect((RectTransform)One<StockView>().transform)), "Bulletin overlaps B stock UI.");
            Check(Bulletin().text.Length > 0, "Morning bulletin visible."); SetPriceAndCash(100, 1000);
            float pct = float.NaN; Action<float> capture = p => pct = p; var board = One<CardBoardController>();
            board.CardRevealed += capture; Card().onClick.Invoke(); board.CardRevealed -= capture;
            Check(!float.IsNaN(pct) && Math.Abs(pct) >= 8 && Math.Abs(pct) <= 14, "Existing event magnitude range used.");
            Check(s.Stock.price == 100m * (decimal)(1f + pct / 100f), "Event result reaches real stock."); yield return null;
        }
        private static IEnumerator TrueOrder()
        {
            var data = Event("order", true, true, Node(1, 0, 1, 100, 2), Node(2, 1, 20));
            var m = ConfigureMarket(new[] { data }); m.enabled = true; yield return null;
            ChannelsHave("order/1"); SetPriceAndCash(100, 1000);
            var board = One<CardBoardController>(); var s = One<StockController>(); var observed = new List<float>();
            Action<float> capture = observed.Add; board.CardRevealed += capture; Card().onClick.Invoke();
            Check(observed.Single() == 10 && s.Stock.price == 110, "First card uses root before spending advances the node."); ChannelsHave("order/2");
            Card().onClick.Invoke(); Check(observed[1] == -8 && s.Stock.price == 101.2m, "Second card uses the new child.");
            Check(One<TimeController>().Remaining == One<TimeController>().DailyMax - 2, "One cost per flip."); board.CardRevealed -= capture;
        }
        private static IEnumerator FalseEvent()
        {
            var m = ConfigureMarket(new[] { Event("false", false, false, Node(1, 0, 50, 100, 200, 200)) });
            m.enabled = true; yield return null; ChannelsHave("false/1");
            Check(m.RollPercent() == -8, "False event changes neither chance nor magnitudes.");
            SetPriceAndCash(100, 1000); Card().onClick.Invoke(); Check(One<StockController>().Stock.price == 92, "Fake message does not modify the real roll.");
        }
        private static IEnumerator Bounds()
        {
            var a = Event("bounds-a", true, true, Node(1, 0, 100, 200, 2, 4));
            var b = Event("bounds-b", true, true, Node(1, 0, 100, 0, 3, 1));
            var m = ConfigureMarket(new[] { a, b }, count: 2); m.enabled = true; yield return null;
            int before = One<TimeController>().Remaining;
            for (int i = 0; i < 50; i++) Check(m.RollPercent() == 13, "100% clamp and additive up magnitude.");
            a.nodes[0].upChancePoints = -200;
            for (int i = 0; i < 50; i++) Check(m.RollPercent() == -13, "0% clamp and additive down magnitude.");
            a.nodes[0].downMagnitudePoints = -50; Check(m.RollPercent() == 0, "Magnitude lower bound.");
            Check(One<TimeController>().Remaining == before, "Sampling costs no action.");
        }
        private static IEnumerator Branches()
        {
            var m = ConfigureMarket(new[] { Event("branch", true, true, Node(1, 0, 1), Node(2, 1, 20, 100), Node(3, 1, 20, -100)) });
            m.enabled = true; yield return null; Check(One<TimeController>().TrySpend(1), "Branch step accepted.");
            var ids = View("NewsOverlay").pages.Where(p => p.eventId != null && p.eventId.StartsWith("branch/")).Select(p => p.eventId).ToArray();
            Check(ids.Length == 2 && ids.Contains("branch/1"), "One root and one direct child published.");
            Check(ids.Contains("branch/2") != ids.Contains("branch/3"), "Sibling branches are mutually exclusive."); ChannelsHave(ids.Single(id => id != "branch/1"));
        }
        private static IEnumerator MultiSlot()
        {
            var m = ConfigureMarket(new[] { Event("multi", true, true, Node(1, 0, 1), Node(2, 1, 1), Node(3, 2, 10, 100, 5)) });
            m.enabled = true; yield return null; int calls = 0, slots = 0; var clock = One<TimeController>();
            Action<int> spent = n => { calls++; slots += n; }; clock.TimeSpent += spent; Check(clock.TrySpend(3), "Three-slot spend accepted."); clock.TimeSpent -= spent;
            Check(calls == 1 && slots == 3 && clock.Remaining == clock.DailyMax - 3, "One notification carries the full actual cost.");
            ChannelsHave("multi/1"); ChannelsHave("multi/2"); ChannelsHave("multi/3"); Check(m.RollPercent() == 13, "Multi-slot spend traverses all elapsed nodes.");
        }
        private static IEnumerator InsertLimits(string scenario)
        {
            var m = ConfigureMarket(new[] { Event("morning", true, true, Node(1, 0, 100)) }, new[] {
                Event("insert-a", true, false, Node(1, 0, 1)), Event("insert-b", true, false, Node(1, 0, 1)) });
            m.insertChance = 100; if (scenario == "active-limit") m.maxActive = 1; if (scenario == "new-limit") m.maxNewPerDay = 1;
            m.enabled = true; yield return null; Open(View("ChatOverlay")); Close(View("ChatOverlay"));
            Check(Published("insert-") == 0, "Reading never inserts an event.");
            Card().onClick.Invoke(); Card().onClick.Invoke(); Card().onClick.Invoke();
            Check(Published("insert-") == (scenario == "insert-limit" ? 1 : 0), "Insert, active and total-new limits enforced.");
        }
        private static IEnumerator Bulletins()
        {
            var m = ConfigureMarket(new[] { Event("notice-a", true, true, Node(1, 0, 100)), Event("notice-b", false, true, Node(1, 0, 100)) }, count: 2);
            m.enabled = true; yield return null; string first = Bulletin().text; Check(first.Length > 0, "First notice displayed.");
            yield return new WaitForSecondsRealtime(1.7f); Check(Bulletin().text == first, "First notice lasts before two seconds.");
            yield return new WaitForSecondsRealtime(0.5f); Check(Bulletin().text == first, "Stage 3 bulletin persists beyond two seconds.");
            var eventButton = (Button)new SerializedObject(m).FindProperty("eventPanelButton").objectReferenceValue;
            var page = (TMP_Text)new SerializedObject(m).FindProperty("eventPageText").objectReferenceValue;
            Check(page && page.text == "1/2", "Event page starts at first of two notices.");
            Check(eventButton.onClick.GetPersistentEventCount() == 1 && eventButton.onClick.GetPersistentMethodName(0) == "NextEvent", "Panel has exactly one switch binding.");
            Canvas.ForceUpdateCanvases();
            var eventPointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = RectTransformUtility.WorldToScreenPoint(null, eventButton.transform.position) };
            var eventHits = new List<RaycastResult>(); EventSystem.current.RaycastAll(eventPointer, eventHits);
            Check(eventHits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(eventHits[0].gameObject) == eventButton.gameObject, "Actual panel hit resolves to switch button.");
            ExecuteEvents.ExecuteHierarchy(eventHits[0].gameObject, eventPointer, ExecuteEvents.pointerClickHandler);
            string second = Bulletin().text; Check(second.Length > 0 && second != first && page.text == "2/2", "Stage 3 panel switches once and updates page.");
            yield return new WaitForSecondsRealtime(2.1f); Check(Bulletin().text == second, "Selected bulletin remains visible."); Check(One<TimeController>().Remaining == One<TimeController>().DailyMax, "Notice timing costs no action.");
        }
        private static IEnumerator CrossDay()
        {
            var m = ConfigureMarket(new[] { Event("long", true, true, Node(1, 0, 3, 100, 2), Node(2, 1, 20)), Event("short", true, false, Node(1, 0, 99, 0, 4)) }, count: 2);
            m.enabled = true; yield return null; Check(m.RollPercent() == 14, "Both initial effects active.");
            var news = View("NewsOverlay"); var paid = news.pages.Single(p => p.hasOffer); SetPriceAndCash(100, 1000); Open(news); yield return null;
            Check(news.pages[0].isRead, "Visible article marked read."); Article(news, paid).payButton.onClick.Invoke(); Check(paid.purchased, "Article purchased."); Close(news);
            var future = new InformationPage { firstDay = 2, title = "fixture-future", body = "future" }; news.pages = news.pages.Concat(new[] { future }).ToArray();
            var clock = One<TimeController>(); var bridge = One<GameBridge>(); int days = 0, spendCalls = 0;
            Action day = () => days++; Action<int> spend = _ => spendCalls++; clock.DayStarted += day; clock.TimeSpent += spend;
            bridge.RequestEndDay(); m.morningCount = 0; Check(bridge.TryStartNextDay() && !bridge.TryStartNextDay(), "Unique next day.");
            Check(days == 1 && spendCalls == 0 && clock.Remaining == clock.DailyMax, "One DayStarted, no TimeSpent while refilling.");
            Check(m.RollPercent() == 10, "Short removed and long root retained across the day."); Check(paid.purchased && news.pages[0].isRead, "Purchase and read states retained.");
            Open(news); Check(Rows(news).Any(a => a.titleText.text.Contains(future.title)), "Future article appears on day two."); Close(news);
            Check(m.RollPercent() == 10, "Long root still has one slot."); Open(View("MailOverlay")); Close(View("MailOverlay"));
            Check(m.RollPercent() == -8, "Second action enters the retained long event's child."); ChannelsHave("long/2");
            Check(news.pages.Single(p => p.eventId == "long/2").firstDay == bridge.CurrentDay, "Market and bridge date synchronized."); clock.DayStarted -= day; clock.TimeSpent -= spend;
        }
        private static IEnumerator Endings()
        {
            var m = ConfigureMarket(Array.Empty<MarketEventDefinition>(), count: 0); m.baseUpChance = 100; m.enabled = true; yield return null;
            var bridge = One<GameBridge>(); var clock = One<TimeController>(); var s = One<StockController>(); var board = One<CardBoardController>();
            int started = 0, calls = 0, slots = 0, shown = 0; Action day = () => started++; Action<int> spend = n => { calls++; slots += n; }; Action<IntegrationSettlementSnapshot> display = _ => shown++;
            clock.DayStarted += day; clock.TimeSpent += spend; bridge.SettlementReadyForDisplay += display;
            SetPriceAndCash(100, 2000); s.BuyStock(100); bridge.RequestEndDay(); board.RequestEndDay(); bridge.RequestEndDay();
            Check(bridge.SettlementCount == 1 && calls == 0, "Active end settles once with no time spend."); Check(bridge.TryStartNextDay() && !bridge.TryStartNextDay(), "First transition unique.");
            SetPriceAndCash(100, 2000); s.BuyStock(100); while (clock.Remaining > 1) Card().onClick.Invoke(); decimal before = s.Money, price = s.Stock.price;
            Card().onClick.Invoke(); Check(s.Money == before + price * 1.08m - bridge.LastSettlement.Charge, "Last card priced before liquidation.");
            Check(bridge.LastSettlement.ClosingPrice == price * 1.08m && bridge.SettlementCount == 2, "Final closing snapshot correct.");
            Check(Grid().GetComponentsInChildren<Button>().All(b => !b.IsInteractable()), "Cards locked.");
            var v = One<StockView>(); Check(!v.buyButton.IsInteractable() && !v.sellButton.IsInteractable(), "Trading locked."); decimal locked = s.Money; v.buyStockInput.text = "100";
            v.buyButton.OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }); Check(s.Money == locked && s.Stock.has == 0, "UI click cannot trade after end.");
            Check(bridge.TryStartNextDay(), "Next day for reading case."); while (clock.Remaining > 1) { Open(View("ChatOverlay")); Close(View("ChatOverlay")); }
            var news = View("NewsOverlay"); Open(news); yield return null;
            Check(clock.Remaining == 0 && One<InformationWindowController>().IsReading && bridge.HasPendingSettlementPresentation, "Last-slot reading stays open with deferred presentation.");
            Check(bridge.SettlementCount == 3, "Third day settled exactly once."); var paid = news.pages.Single(p => p.hasOffer); var pay = Article(news, paid).payButton; decimal after = s.Money;
            pay.onClick.Invoke(); Check(s.Money == after && !paid.purchased && !pay.IsInteractable(), "Payment locked after day end."); int shownBefore = shown; Close(news);
            Check(s.Money == after && bridge.SettlementCount == 3 && shown == shownBefore + 1, "Exit only presents, never settles again.");
            Check(bridge.TryStartNextDay() && !bridge.TryStartNextDay(), "Third transition unique.");
            Check(started == 3 && bridge.DayAdvanceCount == 3 && calls == slots && slots == 2 * clock.DailyMax, "No duplicated clock notifications."); clock.DayStarted -= day; clock.TimeSpent -= spend; bridge.SettlementReadyForDisplay -= display;
        }
        private static IEnumerator Trading()
        {
            var s = One<StockController>(); var v = One<StockView>(); SetPriceAndCash(100, 4000);
            Button[] buy = { v.buyChose25Button, v.buyChose50Button, v.buyChose75Button, v.buyChose100Button }; string[] cash = { "1000", "2000", "3000", "4000" };
            for (int i = 0; i < buy.Length; i++) { buy[i].onClick.Invoke(); Check(v.buyStockInput.text == cash[i], "Buy percentage " + i); }
            v.buyStockInput.text = "800"; v.buyButton.onClick.Invoke(); Check(s.Stock.has == 8 && s.Money == 3200, "Buy actual shares.");
            Button[] sell = { v.sellChose25Button, v.sellChose50Button, v.sellChose75Button, v.sellChose100Button }; string[] shares = { "2", "4", "6", "8" };
            for (int i = 0; i < sell.Length; i++) { sell[i].onClick.Invoke(); Check(v.sellStockInput.text == shares[i], "Sell percentage " + i); }
            v.sellStockInput.text = "2"; v.sellButton.onClick.Invoke(); Check(s.Stock.has == 6 && s.Money == 3400, "Sell actual shares.");
            Check(v.availableMoney.text.Contains("3400") && v.stockValue.text.Contains("600") && v.totalValue.text.Contains("4000"), "Asset UI follows B model."); Check(One<TimeController>().Remaining == One<TimeController>().DailyMax, "Existing trading time rule retained."); yield return null;
        }
        private static IEnumerator Readers()
        {
            var s = One<StockController>(); var clock = One<TimeController>(); var news = View("NewsOverlay"); var paid = news.pages.Single(p => p.hasOffer); Open(news);
            s.Money = 10; Article(news, paid).payButton.onClick.Invoke(); Check(s.Money == 10 && !paid.purchased, "Insufficient balance unchanged.");
            s.Money = 20; var pay = Article(news, paid).payButton; pay.onClick.Invoke(); pay.onClick.Invoke(); Check(s.Money == 0 && paid.purchased && clock.Remaining == clock.DailyMax - 1, "Exact payment once, no time cost."); Close(news); Open(news);
            Check(paid.purchased && !Article(news, paid).payButton.gameObject.activeSelf, "Reopen preserves purchase."); Close(news);
            s.Money = 1000;
            One<GameBridge>().RequestEndDay();
            Check(One<GameBridge>().TryStartNextDay() && paid.purchased, "Purchase survives into a fresh day for all four reader tests.");
            foreach (string prefix in new[] { "NewsOverlay", "ChatOverlay", "MailOverlay", "DMOverlay" })
            {
                var v = View(prefix); v.pages[0].body = string.Join("\n", Enumerable.Repeat("fixture long article", 150)); int before = clock.Remaining; Open(v); yield return null;
                // B animates the whole window for 0.22 s. Measure scroll movement only
                // after that presentation completes; keep the original position tolerance.
                yield return new WaitForSecondsRealtime(0.3f); Canvas.ForceUpdateCanvases();
                Check(Rows(v).Length == v.pages.Count(p => p.firstDay <= One<GameBridge>().CurrentDay), "Independent articles."); Check(v.scrollRect.content.rect.height > v.scrollRect.viewport.rect.height, "Long content scrolls.");
                Vector3 exit = v.returnButton.transform.position; v.scrollRect.verticalNormalizedPosition = 0; yield return null;
                Check(clock.Remaining == before - 1 && (exit - v.returnButton.transform.position).sqrMagnitude < 0.01f, $"Scrolling and fixed exit cost nothing: channel={prefix}, time={before}->{clock.Remaining}, exit={exit}->{v.returnButton.transform.position}.");
                var card = Card(); var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, card.transform.position), button = PointerEventData.InputButton.Left };
                var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits); Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(v.transform), "Reader captures raycast above desktop.");
                int t = clock.Remaining; ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler); Check(clock.Remaining == t && card.interactable, "Masked click never reaches card."); Close(v);
            }
        }
        private static IEnumerator OriginalCard()
        {
            var board = One<CardBoardController>(); var clock = One<TimeController>(); var s = One<StockController>(); Check(!Maybe<GameBridge>() && !Maybe<MarketEventController>(), "Original CardTest remains independent.");
            SetPriceAndCash(100, 1000); var v = One<StockView>(); v.buyStockInput.text = "200"; v.buyButton.onClick.Invoke(); Check(s.Stock.has == 2 && s.Money == 800, "Original buy works.");
            var card = Card(); card.onClick.Invoke(); card.onClick.Invoke(); Check(clock.Remaining == 5 && s.Stock.price == 100, "Original independent card/stock behavior retained.");
            board.RequestEndDay(); NamedButton("TestNextDayButton").onClick.Invoke(); Check(clock.Remaining == 6, "Original time reset."); yield return null; Check(Grid().GetComponentsInChildren<Button>().Length == 9, "Original card reset.");
        }
        private static IEnumerator OriginalA2()
        {
            Check(!Maybe<GameBridge>() && !Maybe<StockController>(), "Original A2 independent."); Check(View("NewsOverlay").pages.Any(p => !string.IsNullOrEmpty(p.eventId)), "Legacy A2 morning event dependency resolves and publishes."); ChannelsHave(View("NewsOverlay").pages.First(p => !string.IsNullOrEmpty(p.eventId)).eventId); var news = View("NewsOverlay"); var paid = news.pages.Single(p => p.hasOffer);
            Open(news); Article(news, paid).payButton.onClick.Invoke(); Check(paid.purchased, "Original test wallet still pays."); Close(news); One<CardBoardController>().RequestEndDay(); NamedButton("TestNextDayButton").onClick.Invoke();
            Check(One<TimeController>().Remaining == 6 && paid.purchased, "Original A2 next day and purchase state."); yield return null;
        }
        private static IEnumerator OriginalPrice()
        {
            Check(!Maybe<GameBridge>() && !Maybe<TimeController>(), "Price independent."); var s = One<StockController>(); var d = One<StockDebug>(); var v = One<StockView>(); SetPriceAndCash(100, 1000);
            v.buyStockInput.text = "200"; v.buyButton.onClick.Invoke(); Check(s.Stock.has == 2 && s.Money == 800, "Price buy."); d.priceButton.onClick.Invoke(); Check(s.Stock.price == 110, "Original debug multiplier.");
            v.sellStockInput.text = "1"; v.sellButton.onClick.Invoke(); Check(s.Stock.has == 1 && s.Money == 910, "Price sell."); d.结算.onClick.Invoke(); Check(s.Stock.has == 0 && s.Money == 920, "Original settle/next-day debug retained."); yield return null;
        }
    }
}
#endif
