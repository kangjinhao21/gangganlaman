using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

// Explicit batch entry point; never runs during ordinary editing or changes saved content.
[InitializeOnLoad]
public static class ArticleRemovalValidation
{
    const string Key = "ArticleRemovalValidation.running";
    static IEnumerator routine;
    static int frames, checks;
    static readonly List<string> errors = new List<string>();
    static ArticleRemovalValidation()
    {
        EditorApplication.delayCall += () => { if (EditorApplication.isPlaying && SessionState.GetBool(Key, false)) StartTests(); };
        EditorApplication.playModeStateChanged += mode => {
            if (!SessionState.GetBool(Key, false)) return;
            if (mode == PlayModeStateChange.EnteredPlayMode) StartTests();
        };
    }
    public static void StartTests() { frames = 0; routine = Run(); EditorApplication.update -= Tick; EditorApplication.update += Tick; Application.logMessageReceived -= Log; Application.logMessageReceived += Log; }
    public static void Begin()
    {
        Directory.CreateDirectory("Logs/ArticleRemoval");
        foreach (var path in new[] { "Assets/Scenes/CardTest_A_Final.unity", "Assets/Scenes/CardTest_AStage2.unity", "Assets/Scenes/CardTest_Stage2Integration.unity", "Assets/_Recovery/0.unity" })
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (var root in scene.GetRootGameObjects()) Inspect(root);
        }
        var deps = AssetDatabase.GetDependencies("Assets/Scenes/CardTest_A_Final.unity", true).Where(p => p.EndsWith(".prefab")).ToArray();
        foreach (var path in deps) Inspect(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        File.WriteAllLines("Logs/ArticleRemoval/prefab-dependencies.txt", deps);
        EditorSceneManager.OpenScene("Assets/Scenes/CardTest_A_Final.unity");
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }
    static void Inspect(GameObject root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
            Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "Missing script: " + t.name);
            Check(!new[] { "TradePanel", "TradeText", "PayButton" }.Any(n => t.name.StartsWith(n)), "Payment control: " + t.name);
        }
        foreach (var reader in root.GetComponentsInChildren<InformationReaderView>(true)) Check(reader.IsConfigured(), "Reader references: " + reader.name);
    }
    static void Log(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message + "\n" + stack); }
    static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
    static T One<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include).Single();
    static void Tick()
    {
        if (++frames < 90) return;
        try { if (routine.MoveNext()) return; Finish(); }
        catch (Exception e) { errors.Add(e.ToString()); Finish(); }
    }
    static void Finish()
    {
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick;
        File.WriteAllText("Logs/ArticleRemoval/runtime-result.txt", "PlayMode=" + Application.isPlaying + "\nChecks=" + checks + "\nErrors=" + errors.Count + "\n" + string.Join("\n", errors));
        EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
    }
    static IEnumerator Run()
    {
        Check(Application.isPlaying, "Actual play mode required");
        var controller = One<InformationWindowController>(); var clock = One<TimeController>();
        Check(controller.isActiveAndEnabled, "Controller enabled");
        var readers = Object.FindObjectsByType<InformationReaderView>(FindObjectsInactive.Include);
        Check(readers.Length == 4, "Four channels");
        // Synthetic articles exist only in Play Mode, leaving formal event assets untouched.
        string body = string.Join("\n", Enumerable.Repeat("验证阅读与滚动", 150));
        controller.Publish(1, "article-removal-qa", "阅读验证", new[] { body, body, body, body }, true);
        foreach (var view in readers)
        {
            int before = clock.Remaining;
            view.entryButton.onClick.Invoke();
            for (int f=0;f<30;f++) yield return null;
            Check(controller.IsReading && view.gameObject.activeInHierarchy, "Channel opens: " + view.name);
            Check(clock.Remaining == before - 1, "Entry costs one slot");
            var rows = view.scrollRect.content.GetComponentsInChildren<InformationArticleView>().Where(a => a != view.articleTemplate).ToArray();
            Check(rows.Length > 0 && rows.All(a=>a.IsConfigured()), "Readable article instances");
            var row = rows.Single(a => a.bodyText.text == body);
            row.OnPointerClick(new PointerEventData(EventSystem.current));
            var page = view.pages.Single(p=>p.eventId == "article-removal-qa");
            Check(page.isRead && row.titleText.text.Contains("已选择"), "Selection and read state");
            Canvas.ForceUpdateCanvases();
            Check(view.scrollRect.content.rect.height > view.scrollRect.viewport.rect.height, "Scrollable layout");
            view.scrollRect.verticalNormalizedPosition = 0;
            yield return null;
            Check(view.scrollRect.verticalNormalizedPosition < 0.01f && clock.Remaining == before - 1, "Scroll without action cost");
            Inspect(view.gameObject);
            view.returnButton.onClick.Invoke();
            yield return null;
            Check(!controller.IsReading && page.isRead, "Close preserves read state");
        }
        bool verdict;
        Check(controller.TryIdentifySelectedRumor(out verdict), "Truth identification retained");
        var state = controller.CaptureState();
        Check(controller.ValidateState(state), "Reader state valid");
        string json = JsonUtility.ToJson(state);
        Check(!json.Contains("purchased") && !json.Contains("hasOffer") && !json.Contains("unlockedText"), "No purchase state serialized");
        controller.RestoreState(state); controller.RefreshAfterRestore();
        Check(controller.CaptureState().channels.Sum(c=>c.pages.Count(p=>p.hasJudgment)) == 1, "Judgment restored");
        // The formal scene does not yet wire B's save bridge. Bind a runtime-only fixture.
        var save = new GameObject("SaveCompatibilityFixture").AddComponent<AStageSaveCoordinator>();
        var inspector = new SerializedObject(save);
        inspector.FindProperty("clock").objectReferenceValue = clock;
        inspector.FindProperty("board").objectReferenceValue = One<CardBoardController>();
        inspector.FindProperty("cardUI").objectReferenceValue = One<CardTestUI>();
        inspector.FindProperty("market").objectReferenceValue = One<MarketEventController>();
        inspector.FindProperty("readers").objectReferenceValue = controller;
        inspector.FindProperty("details").objectReferenceValue = One<EventDetailWindow>();
        inspector.FindProperty("gate").objectReferenceValue = One<AInteractionGate>();
        inspector.ApplyModifiedPropertiesWithoutUndo();
        string snapshot;
        Check(save.TryCaptureJson(out snapshot), "Capture v2 snapshot");
        Check(snapshot.Contains("\"version\":2"), "Version bumped");
        string legacy = snapshot.Replace("\"version\":2", "\"version\":1").Replace("\"isRead\":true", "\"isRead\":true,\"purchased\":true");
        Check(save.ValidateJson(legacy, 1) && save.TryRestoreJson(legacy, 1), "v1 ignored purchase fields and restored");
        Check(!save.ValidateJson(snapshot.Replace("\"version\":2", "\"version\":99"), 1), "Unknown save version rejected");
        Check(controller.TryActivateInfoDiscount(2), "High speed network retained");
        int t0=clock.Remaining; readers[0].entryButton.onClick.Invoke(); yield return null;
        Check(clock.Remaining == t0, "High speed network free entry"); readers[0].returnButton.onClick.Invoke(); yield return null;
        controller.Publish(1,"delayed-qa","延迟验证",new[]{"","","邮件正文",""},true,new EventPresentationCatalog.Entry{mailDelaySlots=3,keepWaitingAcrossDays=true});
        Check(controller.CaptureState().waiting.Any(m=>m.page.data.eventId=="delayed-qa" && m.left==3), "Mail delay retained");
        Check(controller.TryExpediteSelectedMail(), "Mail expedite retained");
        controller.AdvanceWaitingMail(1);
        Check(readers.Sum(v=>v.pages.Count(p=>p.eventId=="delayed-qa"))==1,"Expedited mail delivered once");
    }
}
