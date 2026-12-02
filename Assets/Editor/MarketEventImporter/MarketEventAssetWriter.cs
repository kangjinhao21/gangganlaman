using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Kurumi.Editor.MarketEvents
{
    internal static class MarketEventAssetWriter
    {
        // Inspect the whole batch before asking for confirmation or changing an asset.
        internal static bool Write(MarketEventImportPlan plan, Func<string[], bool> confirmOverwrite)
        {
            if (plan == null || plan.Errors.Count != 0 || plan.Trees.Count == 0)
                throw new InvalidOperationException("请先通过预览校验。");

            var existing = new Dictionary<string, MarketEventDefinition>();
            foreach (var tree in plan.Trees)
            {
                var main = AssetDatabase.LoadMainAssetAtPath(tree.Path);
                if (main is MarketEventDefinition target)
                {
                    if (!AssetDatabase.IsOpenForEdit(target) || new FileInfo(tree.Path).IsReadOnly)
                        throw new IOException("资源不可写：" + tree.Path);
                    var ids = new HashSet<int>();
                    if (target.nodes != null && target.nodes.Any(n => n == null || !ids.Add(n.id)))
                        throw new InvalidDataException("已有资源含空节点或重复 ID，无法按 ID 保留手工字段：" + tree.Path);
                    existing.Add(tree.Path, target);
                }
                else if (main != null || File.Exists(tree.Path) || Directory.Exists(tree.Path) || File.Exists(tree.Path + ".meta"))
                    throw new IOException("目标路径被其他资源占用：" + tree.Path);
            }
            if (existing.Count > 0 && (confirmOverwrite == null || !confirmOverwrite(existing.Keys.ToArray()))) return false;
            if (!AssetDatabase.IsValidFolder(MarketEventImportPlan.OutputFolder) &&
                string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Scripts/Config", "Imported")))
                throw new IOException("无法创建资源目录。");
            if (plan.Trees.Any(t => t.IsShort) && !AssetDatabase.IsValidFolder(MarketEventImportPlan.ShortOutputFolder) &&
                string.IsNullOrEmpty(AssetDatabase.CreateFolder(MarketEventImportPlan.OutputFolder, "ShortEvents")))
                throw new IOException("无法创建短事件资源目录。");

            var originals = new Dictionary<MarketEventDefinition, string>();
            var created = new List<string>();
            try
            {
                foreach (var tree in plan.Trees)
                {
                    bool update = existing.TryGetValue(tree.Path, out var target);
                    if (update) originals.Add(target, EditorJsonUtility.ToJson(target));
                    else
                    {
                        target = ScriptableObject.CreateInstance<MarketEventDefinition>();
                        target.eventId = tree.EventId;
                        if (tree.IsShort) target.crossesDays = false;
                    }
                    var old = (target.nodes ?? Array.Empty<MarketEventDefinition.Node>()).ToDictionary(n => n.id);
                    target.nodes = tree.Entries.Select(e => {
                        if (!old.TryGetValue(e.Node.id, out var node)) node = new MarketEventDefinition.Node();
                        var src = e.Node;
                        node.id = src.id;
                        node.parentId = src.parentId;
                        node.duration = src.duration;
                        node.upChancePoints = src.upChancePoints;
                        node.headline = src.headline;
                        node.bulletinBody = src.bulletinBody;
                        node.chat = src.chat;
                        node.news = src.news;
                        node.mail = src.mail;
                        node.dm = src.dm;
                        return node;
                    }).ToArray();

                    if (!update)
                    {
                        AssetDatabase.CreateAsset(target, tree.Path);
                        if (AssetDatabase.GetAssetPath(target) != tree.Path)
                            throw new IOException("创建失败：" + tree.Path);
                        created.Add(tree.Path);
                    }
                    EditorUtility.SetDirty(target);
                    AssetDatabase.SaveAssetIfDirty(target);
                    if (EditorUtility.IsDirty(target)) throw new IOException("保存失败：" + tree.Path);
                }
                return true;
            }
            catch
            {
                foreach (var path in created) AssetDatabase.DeleteAsset(path);
                foreach (var pair in originals)
                {
                    EditorJsonUtility.FromJsonOverwrite(pair.Value, pair.Key);
                    EditorUtility.SetDirty(pair.Key);
                    AssetDatabase.SaveAssetIfDirty(pair.Key);
                }
                throw;
            }
        }
    }
}

