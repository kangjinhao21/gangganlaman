using Kurumi.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class StageCheckPanelBuilder
{
    static TMP_FontAsset FontAsset => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/NotoSansSC-Bold SDF.asset");

    static readonly Color DimColor = new Color(0.06f, 0.05f, 0.09f, 0.72f);
    static readonly Color Cream = new Color(0.98f, 0.94f, 0.86f, 1f);
    static readonly Color Ink = new Color(0.28f, 0.17f, 0.13f, 1f);
    static readonly Color ButtonColor = new Color(0.79f, 0.53f, 0.36f, 1f);

    [MenuItem("Tools/GH2026/建阶段校验面板")]
    public static void Build()
    {
        var canvas = Object.FindAnyObjectByType<Canvas>();
        if (canvas == null) { Debug.LogError("没有 Canvas"); return; }

        var old = GameObject.Find("StageCheckPanelRoot");
        if (old != null) Object.DestroyImmediate(old);

        var root = new GameObject("StageCheckPanelRoot", typeof(RectTransform));
        root.transform.SetParent(canvas.transform, false);
        Stretch(root.GetComponent<RectTransform>());

        var dim = NewImage(root.transform, "显示层", DimColor);
        Stretch(dim.rectTransform);

        var win = NewImage(dim.transform, "窗口", Cream);
        var wrt = win.rectTransform;
        wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 0.5f);
        wrt.pivot = new Vector2(0.5f, 0.5f);
        wrt.sizeDelta = new Vector2(820f, 540f);

        var title = NewText(win.transform, "标题", "阶段资产校验", 40, TextAlignmentOptions.Center);
        SetRect(title.rectTransform, 0f, 220f, 760f, 60f);

        var body = NewText(win.transform, "正文", "", 24, TextAlignmentOptions.TopLeft);
        SetRect(body.rectTransform, 0f, 30f, 720f, 320f);

        var result = NewText(win.transform, "结果", "", 23, TextAlignmentOptions.Center);
        SetRect(result.rectTransform, 0f, -150f, 720f, 70f);

        var check = NewButton(win.transform, "校验", "校验", 200f, 62f, new Vector2(-130f, -228f));
        var close = NewButton(win.transform, "关闭", "关闭", 180f, 58f, new Vector2(160f, -228f));

        var entry = NewButton(canvas.transform, "资产校验按钮", "资产校验", 150f, 56f, new Vector2(0f, -470f));

        var panel = root.AddComponent<StageCheckPanel>();
        var so = new SerializedObject(panel);
        so.FindProperty("visibleRoot").objectReferenceValue = dim.gameObject;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("bodyText").objectReferenceValue = body;
        so.FindProperty("resultText").objectReferenceValue = result;
        so.FindProperty("checkButton").objectReferenceValue = check;
        so.FindProperty("closeButton").objectReferenceValue = close;
        so.FindProperty("entryButton").objectReferenceValue = entry.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();

        close.onClick.AddListener(panel.Close);
        check.onClick.AddListener(panel.CheckNow);
        entry.onClick.AddListener(() => StageCheckPanel.ShowPanel(null));

        dim.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[StageCheck] 面板已生成");
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetRect(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, y);
    }

    private static Image NewImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = true;
        return img;
    }

    private static TMP_Text NewText(Transform parent, string name, string content, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = content;
        t.font = FontAsset != null ? FontAsset : TMP_Settings.defaultFontAsset;
        t.fontSize = size;
        t.alignment = align;
        t.color = Ink;
        t.raycastTarget = false;
        return t;
    }

    private static Button NewButton(Transform parent, string name, string label, float w, float h, Vector2 pos)
    {
        var img = NewImage(parent, name, ButtonColor);
        SetRect(img.rectTransform, pos.x, pos.y, w, h);
        var btn = img.gameObject.AddComponent<Button>();
        var txt = NewText(img.transform, "文字", label, 24, TextAlignmentOptions.Center);
        Stretch(txt.rectTransform);
        txt.color = Color.white;
        return btn;
    }
}
