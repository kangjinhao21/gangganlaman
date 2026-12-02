using UnityEditor;
using UnityEngine;

/// <summary>
/// 场景自检工具（只读，不创建任何物体）。
/// 面板一律手动搭：这里只负责告诉你哪些引用还空着，不替你生成 UI。
/// </summary>
public static class SceneSetupTools
{
    private const string MenuRoot = "Tools/GH2026/";

    [MenuItem(MenuRoot + "检查场景接线（找空引用）")]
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
            ("ItemsDic", typeof(ItemsDic)),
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
}
