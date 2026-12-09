using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 同步已有资源的展示键，不覆盖原事件配置和人工填写内容。
public static class EventPresentationCatalogTools
{
    private static readonly string[] Roots =
    {
        "Assets/Scripts/Config/Imported",
        "Assets/Resources/Events"
    };

    // 仅用于外层简报，具体效果仍读取事件资源正文。
    private static readonly Dictionary<string, string> AllInSummaries =
        new Dictionary<string, string>
        {
            { "all_work_honest", "打工收益与行动规则调整" },
            { "all_work_boring", "行情波动加剧" },
            { "all_silence", "交易进入静默状态" },
            { "all_fly_up", "下一次翻牌迎来利好" },
            { "all_step_up", "接下来数次翻牌迎来利好" },
            { "all_ground", "下一次翻牌迎来重大利好" },
            { "all_fly_down", "下一次翻牌遭遇利空" },
            { "all_step_down", "接下来数次翻牌遭遇利空" },
            { "all_collapse", "下一次翻牌面临下跌" },
            { "all_all_in_buy", "买入规则发生变化" },
            { "all_cataclysm", "正面结果面临反转" },
            { "all_crazy_face", "角色表情出现异常" },
            { "all_eruption", "翻牌影响范围扩大" },
            { "all_jiahao", "倒计时显示出现异常" },
            { "all_made_in_heaven", "倒计时流速加快" },
            { "all_shake_uncertain", "行情跳动频率加快" },
            { "all_slime_monsoon", "市场避险情绪升温" },
            { "all_tendinitis", "按钮操作规则变化" },
            { "all_treasure", "商店价格出现变化" },
            { "all_walpurgis", "夜间商店出现特殊优惠" }
        };

    private static MarketEventDefinition[] Definitions()
    {
        var list = new List<MarketEventDefinition>();
        foreach (var guid in AssetDatabase.FindAssets("t:MarketEventDefinition", Roots))
        {
            var data = AssetDatabase.LoadAssetAtPath<MarketEventDefinition>(
                AssetDatabase.GUIDToAssetPath(guid));
            if (data) list.Add(data);
        }
        list.Sort((a, b) => string.CompareOrdinal(a.eventId, b.eventId));
        return list.ToArray();
    }

    private static string Key(string eventId, int nodeId) => eventId + "/" + nodeId;

    private static bool TryIndexDefinitions(
        MarketEventDefinition[] definitions,
        out Dictionary<string, MarketEventDefinition.Node> nodes)
    {
        nodes = new Dictionary<string, MarketEventDefinition.Node>();
        var eventIds = new HashSet<string>();
        foreach (var data in definitions)
        {
            if (string.IsNullOrWhiteSpace(data.eventId) ||
                !eventIds.Add(data.eventId) || data.nodes == null)
            {
                Debug.LogError("事件编号为空、重复或节点缺失：" + data.name, data);
                return false;
            }
            foreach (var node in data.nodes)
            {
                if (node == null || nodes.ContainsKey(Key(data.eventId, node.id)))
                {
                    Debug.LogError("事件节点为空或重复：" + data.eventId, data);
                    return false;
                }
                nodes.Add(Key(data.eventId, node.id), node);
            }
        }
        return true;
    }

    [MenuItem("Tools/A Stage/Sync Presentation Entries")]
    public static void Sync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("请先退出播放模式。");
            return;
        }
        var catalog = Selection.activeObject as EventPresentationCatalog;
        if (!catalog) { Debug.LogError("请先选中 EventPresentationCatalog 资源。"); return; }
        var definitions = Definitions();
        if (!TryIndexDefinitions(definitions, out var nodes)) return;

        var entries = new List<EventPresentationCatalog.Entry>(
            catalog.entries ?? Array.Empty<EventPresentationCatalog.Entry>());
        var existing = new Dictionary<string, EventPresentationCatalog.Entry>();
        foreach (var entry in entries)
        {
            if (entry == null || !nodes.ContainsKey(Key(entry.eventId, entry.nodeId)) ||
                existing.ContainsKey(Key(entry.eventId, entry.nodeId)))
            {
                Debug.LogError("已有展示配置为空、重复或节点不存在，请先检查目录。", catalog);
                return;
            }
            existing.Add(Key(entry.eventId, entry.nodeId), entry);
        }

        Undo.RecordObject(catalog, "Sync Event Presentation Entries");
        int added = 0, filled = 0, allIn = 0;
        foreach (var data in definitions)
        {
            foreach (var node in data.nodes)
            {
                string key = Key(data.eventId, node.id);
                if (!existing.TryGetValue(key, out var entry))
                {
                    entry = new EventPresentationCatalog.Entry
                    {
                        eventId = data.eventId,
                        nodeId = node.id
                    };
                    entries.Add(entry);
                    existing.Add(key, entry);
                    added++;
                }
                if (!data.allModeOnly) continue;
                allIn++;
                bool changed = false;
                if (string.IsNullOrWhiteSpace(entry.publicTitle))
                {
                    entry.publicTitle = node.headline;
                    changed = true;
                }
                if (string.IsNullOrWhiteSpace(entry.shortSummary))
                {
                    entry.shortSummary = AllInSummaries.TryGetValue(data.eventId, out var summary)
                        ? summary : "特殊事件规则见详情";
                    changed = true;
                }
                // detailBody 留空时运行时读取 node.bulletinBody；不复制、不覆盖。
                // 图片、邮件延迟和跨日等待配置保持原值。
                if (changed) filled++;
            }
        }
        catalog.entries = entries.ToArray();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        Debug.Log($"展示配置总数 {entries.Count}；新增 {added}；补齐专属标题/概括 {filled}；ALL IN 节点 {allIn}。", catalog);
    }

    [MenuItem("Tools/A Stage/Validate Presentation Catalog")]
    public static void Validate()
    {
        var catalog = Selection.activeObject as EventPresentationCatalog;
        if (!catalog) { Debug.LogError("请先选中 EventPresentationCatalog 资源。"); return; }
        var definitions = Definitions();
        if (!TryIndexDefinitions(definitions, out var nodes)) return;
        var keys = new HashSet<string>();
        int errors = 0, missingBodies = 0, missingImages = 0, allInMissingImages = 0;
        var allInIds = new HashSet<string>();
        foreach (var data in definitions)
            if (data.allModeOnly) allInIds.Add(data.eventId);
        foreach (var entry in catalog.entries ?? Array.Empty<EventPresentationCatalog.Entry>())
        {
            if (entry == null) { errors++; continue; }
            string key = Key(entry.eventId, entry.nodeId);
            if (!keys.Add(key) || !nodes.TryGetValue(key, out var node))
            {
                Debug.LogError("重复或不存在的节点键：" + key, catalog);
                errors++;
                continue;
            }
            if (entry.mailDelaySlots < 0) errors++;
            if (string.IsNullOrWhiteSpace(entry.detailBody) &&
                string.IsNullOrWhiteSpace(node.bulletinBody)) missingBodies++;
            if (!entry.image)
            {
                missingImages++;
                if (allInIds.Contains(entry.eventId)) allInMissingImages++;
            }
            if (allInIds.Contains(entry.eventId) &&
                (string.IsNullOrWhiteSpace(entry.publicTitle) ||
                 string.IsNullOrWhiteSpace(entry.shortSummary)))
            {
                Debug.LogError("专属事件缺少标题或概括：" + key, catalog);
                errors++;
            }
        }
        foreach (var key in nodes.Keys)
            if (!keys.Contains(key))
            {
                Debug.LogError("缺少展示配置：" + key, catalog);
                errors++;
            }
        Debug.Log($"配置错误 {errors}；正文缺失 {missingBodies}；未绑定图片 {missingImages}（ALL IN {allInMissingImages}）。图片待正式素材补齐。", catalog);
    }
}
