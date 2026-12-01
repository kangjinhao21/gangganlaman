using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一次性场景搭建工具。点菜单跑一次，把结局面板生成成真正的场景物体，
/// 之后你可以随便调位置 / 改字号 / 换图，脚本不再管它。
/// </summary>
public static class SceneSetupTools
{
    private const string MenuRoot = "Tools/GH2026/";

    [MenuItem(MenuRoot + "1. 添加投资道具解析器")]
    public static void AddInvestmentResolver()
    {
        var exist = Object.FindAnyObjectByType<InvestmentItemResolver>();
        if (exist != null)
        {
            Debug.Log($"[Setup] 场景里已经有 InvestmentItemResolver（在 {exist.name} 上）。");
            Selection.activeGameObject = exist.gameObject;
            return;
        }

        // 优先挂到 Controllers 这类汇总物体上，找不到就新建一个
        GameObject host = GameObject.Find("Controllers");
        if (host == null) host = GameObject.Find("GameRoot");
        if (host == null)
        {
            host = new GameObject("Controllers");
            Undo.RegisterCreatedObjectUndo(host, "Create Controllers");
        }

        Undo.AddComponent<InvestmentItemResolver>(host);
        EditorSceneManager.MarkSceneDirty(host.scene);
        Selection.activeGameObject = host;
        Debug.Log($"[Setup] 已在 {host.name} 上添加 InvestmentItemResolver，记得 Ctrl+S 保存场景。");
    }

    [MenuItem(MenuRoot + "3. 检查场景接线（找空引用）")]
    public static void InspectScene()
    {
        int missing = 0;

        var critical = new (string name, System.Type type)[]
        {
            ("GameBridge", typeof(Kurumi.Integration.GameBridge)),
            ("TimeController", typeof(TimeController)),
            ("StockController", typeof(StockController)),
            ("BackpackController", typeof(BackpackController)),
            ("ShopController", typeof(ShopController)),
            ("WorkController", typeof(WorkController)),
            ("DebtController", typeof(DebtController)),
            ("InvestmentItemResolver", typeof(InvestmentItemResolver)),
            ("GameResultPanel", typeof(GameResultPanel)),
        };

        foreach (var c in critical)
        {
            var found = Object.FindAnyObjectByType(c.type, FindObjectsInactive.Include);
            if (found == null)
            {
                Debug.LogError($"[Inspect] 场景里没有 {c.name}，相关功能会失效。");
                missing++;
            }
        }

        var all = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
        foreach (var mb in all)
        {
            if (mb == null) continue;

            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (it.name == "m_Script") continue;
                if (it.objectReferenceValue != null) continue;

                Debug.LogWarning($"[Inspect] {mb.GetType().Name}.{it.name} 是空的（物体：{mb.name}）", mb);
                missing++;
            }
        }

        Debug.Log($"[Inspect] 检查完毕：{all.Length} 个 MonoBehaviour，发现 {missing} 处待确认。");
    }

    [MenuItem(MenuRoot + "0. 一键补全（道具表 + 解析器 + 结局面板）")]
    public static void SetupAll()
    {
        EnsureItemsDic();
        AddInvestmentResolver();
        BuildResultPanel();
        BuildSettlementToast();
        Debug.Log("[Setup] 一键补全结束：Ctrl+S 保存场景，然后进 Play 试一局。");
    }

    [MenuItem(MenuRoot + "0a. 补全道具表 ItemsDic")]
    public static void EnsureItemsDic()
    {
        var dic = Object.FindAnyObjectByType<ItemsDic>(FindObjectsInactive.Include);
        if (dic == null)
        {
            GameObject host = GameObject.Find("Controllers");
            if (host == null) host = GameObject.Find("GameRoot");

            var go = new GameObject("ItemsDic");
            if (host != null) go.transform.SetParent(host.transform, false);
            Undo.RegisterCreatedObjectUndo(go, "Create ItemsDic");

            dic = go.AddComponent<ItemsDic>();
            Debug.Log($"[Setup] 新建了 ItemsDic（挂在 {(host != null ? host.name : "根节点")} 下）。");
        }

        var guids = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/Resources/ShopItems" });
        var list = dic.itemsList;
        int added = 0;
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (asset == null) continue;
            if (list.Contains(asset)) continue;
            list.Add(asset);
            added++;
        }

        EditorUtility.SetDirty(dic);
        EditorSceneManager.MarkSceneDirty(dic.gameObject.scene);
        Debug.Log($"[Setup] ItemsDic 现在有 {list.Count} 个道具（本次补充 {added} 个）。");
    }

    [MenuItem(MenuRoot + "2. 搭建结局面板")]
    public static void BuildResultPanel()
    {
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[Setup] 当前场景里没有 Canvas，先建一个 UI Canvas 再点这个菜单。");
            return;
        }

        var old = Object.FindAnyObjectByType<GameResultPanel>(FindObjectsInactive.Include);
        if (old != null)
        {
            Debug.LogWarning($"[Setup] 场景里已经有结局面板了（{old.name}），先手动删掉再重来。");
            Selection.activeGameObject = old.gameObject;
            return;
        }

        var font = TMP_Settings.defaultFontAsset;
        if (font == null) Debug.LogWarning("[Setup] 没有默认 TMP 字体，文字可能不显示，记得手动指定字体。");

        // 根节点：铺满 Canvas 的半透明黑底
        var root = new GameObject("结局面板(Panel)", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);

        var title = CreateText(root.transform, "标题", font, 64, TextAlignmentOptions.Center, new Color(0.55f, 0.9f, 0.55f));
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 0.62f);
        titleRect.anchorMax = new Vector2(0.5f, 0.62f);
        titleRect.pivot = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(900, 110);
        titleRect.anchoredPosition = Vector2.zero;
        title.text = "债务还清！";

        var body = CreateText(root.transform, "正文", font, 34, TextAlignmentOptions.Center, Color.white);
        var bodyRect = body.rectTransform;
        bodyRect.anchorMin = new Vector2(0.5f, 0.46f);
        bodyRect.anchorMax = new Vector2(0.5f, 0.46f);
        bodyRect.pivot = new Vector2(0.5f, 0.5f);
        bodyRect.sizeDelta = new Vector2(1100, 160);
        bodyRect.anchoredPosition = Vector2.zero;
        body.text = "你在第 1 天还清了全部债务，手上还剩 ¥0.00。";

        var button = CreateButton(root.transform, "重开一局", font);
        var buttonRect = button.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0.3f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.3f);
        buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.sizeDelta = new Vector2(240, 72);
        buttonRect.anchoredPosition = Vector2.zero;

        var panel = root.AddComponent<GameResultPanel>();
        var so = new SerializedObject(panel);
        so.FindProperty("root").objectReferenceValue = root;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("bodyText").objectReferenceValue = body;
        so.FindProperty("restartButton").objectReferenceValue = button.GetComponent<Button>();
        so.FindProperty("debtController").objectReferenceValue = Object.FindAnyObjectByType<DebtController>();
        so.FindProperty("stockController").objectReferenceValue = Object.FindAnyObjectByType<StockController>();
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(root, "Build Result Panel");
        root.SetActive(false);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Setup] 结局面板搭好了（默认隐藏）。位置字号不满意直接改，记得 Ctrl+S 保存场景。");
    }

    [MenuItem(MenuRoot + "2b. 搭建每日结算提示")]
    public static void BuildSettlementToast()
    {
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("[Setup] 当前场景里没有 Canvas，先建一个 UI Canvas 再点这个菜单。");
            return;
        }

        var old = Object.FindAnyObjectByType<SettlementToast>(FindObjectsInactive.Include);
        if (old != null)
        {
            Debug.LogWarning($"[Setup] 场景里已经有每日结算提示了（{old.name}），先手动删掉再重来。");
            Selection.activeGameObject = old.gameObject;
            return;
        }

        var font = TMP_Settings.defaultFontAsset;
        if (font == null) Debug.LogWarning("[Setup] 没有默认 TMP 字体，文字可能不显示，记得手动指定字体。");

        // 提示条本体：Canvas 顶部居中的一条深色底
        var bar = new GameObject("每日结算提示(Toast)",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = bar.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(940f, 64f);
        rect.anchoredPosition = new Vector2(0f, -150f);

        var bg = bar.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.09f, 0.07f, 0.92f);
        bg.raycastTarget = false;

        var label = CreateText(bar.transform, "内容", font, 26, TextAlignmentOptions.Center, Color.white);
        var labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(18f, 0f);
        labelRect.offsetMax = new Vector2(-18f, 0f);
        label.text = "第 1 天结算　收盘 ¥100.00　清仓 0 股　生活费 -¥40　结余 ¥960.00";

        // 常驻宿主：脚本必须挂在不会被隐藏的物体上，否则 Awake 不执行、订阅不到结算事件
        GameObject hostParent = GameObject.Find("Controllers");
        var host = new GameObject("SettlementToastHost");
        if (hostParent != null) host.transform.SetParent(hostParent.transform, false);

        var toast = host.AddComponent<SettlementToast>();
        var so = new SerializedObject(toast);
        so.FindProperty("root").objectReferenceValue = bar;
        so.FindProperty("label").objectReferenceValue = label;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(bar, "Build Settlement Toast");
        bar.SetActive(false);

        EditorSceneManager.MarkSceneDirty(bar.scene);
        Selection.activeGameObject = bar;
        Debug.Log("[Setup] 每日结算提示搭好了（默认隐藏）。位置/字号/停留秒数随便调，记得 Ctrl+S 保存场景。");
    }

    private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font,
        float size, TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.alignment = align;
        text.color = color;
        text.text = name;
        text.raycastTarget = false;
        return text;
    }

    private static GameObject CreateButton(Transform parent, string label, TMP_FontAsset font)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = new Color(0.2f, 0.55f, 0.35f, 1f);

        var text = CreateText(go.transform, "文字", font, 30, TextAlignmentOptions.Center, Color.white);
        var rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        text.text = label;

        return go;
    }
}
