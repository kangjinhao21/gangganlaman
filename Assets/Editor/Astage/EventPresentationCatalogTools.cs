using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 正式内容维护工具：同步节点键，不编造文案，不覆盖人工补充内容。
public static class EventPresentationCatalogTools
{
    private static MarketEventDefinition[] Definitions()
    {
        var list = new List<MarketEventDefinition>();
        foreach (var guid in AssetDatabase.FindAssets("t:MarketEventDefinition",
            new[] { "Assets/Scripts/Config/Imported" }))
        {
            var data = AssetDatabase.LoadAssetAtPath<MarketEventDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (data) list.Add(data);
        }
        return list.ToArray();
    }
    [MenuItem("Tools/A Stage/Sync Presentation Entries")]
    public static void Sync()
    {
        var catalog = Selection.activeObject as EventPresentationCatalog;
        if (!catalog) { Debug.LogError("请先选中 EventPresentationCatalog 资源。"); return; }
        var entries = new List<EventPresentationCatalog.Entry>(catalog.entries ?? Array.Empty<EventPresentationCatalog.Entry>());
        var definitions = Definitions();
        Undo.RecordObject(catalog, "Sync Event Presentation Entries");
        int added = 0;
        foreach (var data in definitions)
        {
            if (data.nodes == null) continue;
            foreach (var node in data.nodes)
            {
                if (node == null || entries.Exists(x => x != null && x.eventId == data.eventId && x.nodeId == node.id)) continue;
                entries.Add(new EventPresentationCatalog.Entry { eventId = data.eventId, nodeId = node.id });
                added++;
            }
        }
        catalog.entries = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        Debug.Log($"已新增 {added} 个展示配置。标题与原正文继续读取事件资源，详情/图片请按正式内容填写。", catalog);
    }
    [MenuItem("Tools/A Stage/Validate Presentation Catalog")]
    public static void Validate()
    {
        var catalog = Selection.activeObject as EventPresentationCatalog;
        if (!catalog) { Debug.LogError("请先选中 EventPresentationCatalog 资源。"); return; }
        var definitions = Definitions();
        var keys = new HashSet<string>();
        int errors = 0, missingBodies = 0, missingImages = 0;
        var eventIds = new HashSet<string>();
        foreach (var data in definitions)
            if (string.IsNullOrWhiteSpace(data.eventId) || !eventIds.Add(data.eventId))
            { Debug.LogError("事件 Event Id 为空或重复：" + data.name, data); errors++; }
        foreach (var entry in catalog.entries ?? Array.Empty<EventPresentationCatalog.Entry>())
        {
            if (entry == null) { errors++; continue; }
            string key = entry.eventId + "/" + entry.nodeId;
            var definition = Array.Find(definitions, d => d.eventId == entry.eventId);
            if (!keys.Add(key) || !definition || definition.nodes == null ||
                !Array.Exists(definition.nodes, n => n != null && n.id == entry.nodeId))
            { Debug.LogError("重复或不存在的节点键：" + key, catalog); errors++; }
            if (entry.mailDelaySlots < 0) errors++;
            if (string.IsNullOrWhiteSpace(entry.detailBody)) missingBodies++;
            if (!entry.image) missingImages++;
        }
        foreach (var data in definitions)
            if (data.nodes != null)
                foreach (var node in data.nodes)
                    if (node != null && !keys.Contains(data.eventId + "/" + node.id))
                    { Debug.LogError("缺少展示配置：" + data.eventId + "/" + node.id, catalog); errors++; }
        Debug.Log($"配置错误 {errors}；未单独填写详情 {missingBodies}；未绑定图片 {missingImages}。空项需按策划核定，不能直接当作已完成。", catalog);
    }
}
