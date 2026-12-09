#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AllInContentBuilder
{
    private const string EventDirectory =
        "Assets/Resources/Events";

    private const string ScenePath =
        "Assets/Scenes/CardTest_A_Final.unity";

    [MenuItem("Tools/GH2026/绑定 ALL IN 事件")]
    public static void Build()
    {
        // 禁止在播放模式下修改场景。
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[ALL IN] 请先退出播放模式。");
            return;
        }

        var scene = UnityEngine.SceneManagement
            .SceneManager.GetActiveScene();

        // 只允许修改正式游戏场景。
        if (scene.path != ScenePath)
        {
            Debug.LogError(
                "[ALL IN] 请先打开正式游戏场景。");
            return;
        }

        // 查找正式场景的市场事件控制器。
        MarketEventController controller = null;

        foreach (var item in
            Object.FindObjectsByType<MarketEventController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None))
        {
            if (item.gameObject.scene != scene)
                continue;

            if (controller != null)
            {
                Debug.LogError(
                    "[ALL IN] 场景中存在多个市场事件控制器。");
                return;
            }

            controller = item;
        }

        if (controller == null)
        {
            Debug.LogError(
                "[ALL IN] 未找到市场事件控制器。");
            return;
        }

        // 获取场景中的事件池属性。
        var so = new SerializedObject(controller);

        var morning = so.FindProperty("morningPool");
        var insert = so.FindProperty("insertPool");

        if (morning == null || insert == null)
        {
            Debug.LogError(
                "[ALL IN] 未找到事件池字段。");
            return;
        }

        // 记录已有事件，避免重复绑定。
        var existing =
            new Dictionary<string, MarketEventDefinition>();

        foreach (var pool in new[] { morning, insert })
        {
            for (int i = 0; i < pool.arraySize; i++)
            {
                var data = pool.GetArrayElementAtIndex(i)
                    .objectReferenceValue
                    as MarketEventDefinition;

                if (data == null ||
                    string.IsNullOrWhiteSpace(data.eventId))
                {
                    Debug.LogError(
                        "[ALL IN] 事件池存在空引用或空编号。");
                    return;
                }

                if (existing.TryGetValue(
                    data.eventId, out var old) &&
                    old != data)
                {
                    Debug.LogError(
                        "[ALL IN] 重复事件编号：" +
                        data.eventId);
                    return;
                }

                existing[data.eventId] = data;
            }
        }

        // 查找已经存在的 ALL IN 事件资源。
        string[] guids = AssetDatabase.FindAssets(
            "t:MarketEventDefinition",
            new[] { EventDirectory });

        var additions = new List<MarketEventDefinition>();

        int totalAllIn = 0;

        foreach (string guid in guids)
        {
            string path =
                AssetDatabase.GUIDToAssetPath(guid);

            var data = AssetDatabase
                .LoadAssetAtPath<MarketEventDefinition>(path);

            if (data == null || !data.allModeOnly)
                continue;

            totalAllIn++;

            if (string.IsNullOrWhiteSpace(data.eventId) ||
                data.nodes == null ||
                !System.Array.Exists(data.nodes,
                    n => n != null && n.parentId == 0))
            {
                Debug.LogError(
                    "[ALL IN] 事件资源配置无效：" + path);
                return;
            }

            if (existing.TryGetValue(
                data.eventId, out var old))
            {
                if (old != data)
                {
                    Debug.LogError(
                        "[ALL IN] 重复事件编号：" +
                        data.eventId);
                    return;
                }

                continue;
            }

            additions.Add(data);
            existing.Add(data.eventId, data);
        }

        // 固定新增资源的排列顺序。
        additions.Sort((a, b) =>
            string.CompareOrdinal(a.eventId, b.eventId));

        // 只追加尚未绑定的资源。
        Undo.RecordObject(
            controller, "绑定 ALL IN 事件");

        foreach (var data in additions)
        {
            int index = insert.arraySize;

            insert.InsertArrayElementAtIndex(index);

            insert.GetArrayElementAtIndex(index)
                .objectReferenceValue = data;

            Debug.Log(
                "[ALL IN] 新增绑定：" + data.eventId);
        }

        so.ApplyModifiedProperties();

        if (additions.Count > 0)
        {
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        Debug.Log(
            $"[ALL IN] 专属资源共 {totalAllIn} 个，" +
            $"新增绑定 {additions.Count} 个，" +
            $"当前插入池共 {insert.arraySize} 个事件。");
    }
}
#endif