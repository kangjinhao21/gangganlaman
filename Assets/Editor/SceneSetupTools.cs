using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 场景自检工具（只读，不创建任何物体）。
/// 面板一律手动搭：这里只负责告诉你"我们自己的脚本"还有哪些引用空着，不替你生成 UI。
/// </summary>
public static class SceneSetupTools
{
    private const string MenuRoot = "Tools/GH2026/";

    [MenuItem(MenuRoot + "检查场景接线（找空引用）")]
    public static void InspectScene()
    {
        var missing = new StringBuilder();
        int count = 0;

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
            ("ItemsDic", typeof(ItemsDic)),
        };

        foreach (var c in critical)
        {
            var found = Object.FindAnyObjectByType(c.type, FindObjectsInactive.Include);
            if (found != null) continue;

            Debug.LogError($"[Inspect] 场景里没有 {c.name}，相关功能会失效。");
            count++;
        }

        var all = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
        foreach (var mb in all)
        {
            if (mb == null) continue;

            // 只看我们自己写的脚本（Assembly-CSharp），Unity 内置组件的 m_ 字段全是噪音
            if (mb.GetType().Assembly.GetName().Name != "Assembly-CSharp") continue;

            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            while (it.NextVisible(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                if (it.name == "m_Script") continue;
                if (it.objectReferenceValue != null) continue;

                missing.AppendLine($"  · {mb.GetType().Name}.{it.name}　（物体：{GetPath(mb.transform)}）");
                count++;
            }
        }

        if (count == 0)
        {
            Debug.Log("[Inspect] 干净：所有脚本的引用都接上了。");
            return;
        }

        Debug.LogWarning($"[Inspect] 发现 {count} 处待接的引用：\n{missing}");
    }

    private static string GetPath(Transform t)
    {
        var sb = new StringBuilder(t.name);
        while (t.parent != null)
        {
            t = t.parent;
            sb.Insert(0, t.name + "/");
        }
        return sb.ToString();
    }
}
