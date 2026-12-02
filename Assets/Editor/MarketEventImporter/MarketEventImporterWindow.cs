using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Kurumi.Editor.MarketEvents
{
    internal sealed class MarketEventImporterWindow : EditorWindow
    {
        [SerializeField] string source;
        [SerializeField] bool includeLong = true;
        [SerializeField] bool includeShort;
        MarketEventImportPlan plan;
        string message;
        MessageType messageType;
        Vector2 scroll;
        readonly HashSet<string> expandedRows = new HashSet<string>();

        [MenuItem("Tools/Market Event Importer")]
        static void Open() => GetWindow<MarketEventImporterWindow>("Market Event Importer");

        void OnGUI()
        {
            EditorGUILayout.LabelField("飞书市场事件表", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                includeLong = EditorGUILayout.ToggleLeft("长事件", includeLong, GUILayout.Width(100));
                includeShort = EditorGUILayout.ToggleLeft("短事件", includeShort, GUILayout.Width(100));
            }
            if (EditorGUI.EndChangeCheck())
            {
                plan = null;
                if (!string.IsNullOrEmpty(source)) Preview();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("选择 XLSX…", GUILayout.Width(110)))
                {
                    string folder = string.IsNullOrEmpty(source) ? "" : Path.GetDirectoryName(source);
                    var file = EditorUtility.OpenFilePanel("选择飞书事件表", folder, "xlsx");
                    if (!string.IsNullOrEmpty(file)) { source = file; Preview(); }
                }
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(source)))
                    if (GUILayout.Button("重新预览", GUILayout.Width(90))) Preview();
            }
            if (!string.IsNullOrEmpty(source)) EditorGUILayout.LabelField(source, EditorStyles.wordWrappedLabel);
            if (message != null) EditorGUILayout.HelpBox(message, messageType);
            if (plan == null) return;

            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                foreach (var error in plan.Errors) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (plan.Errors.Count > 0) return;

                EditorGUILayout.LabelField($"长事件 {plan.Trees.Count(t => !t.IsShort)} 棵 · 短事件 {plan.Trees.Count(t => t.IsShort)} 条 · {plan.Trees.Sum(t => t.Entries.Count)} 个节点", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("事件真假待策划核定，资源使用现有类型的布尔默认值 true。新短事件默认不跨日。正式事件池归属待核定。重导按 ID 保留涨跌幅修正及资源级设置，节点列表以本次预览为准。", MessageType.Info);
                foreach (var tree in plan.Trees)
                {
                    EditorGUILayout.Space();
                    bool exists = File.Exists(tree.Path);
                    GUILayout.Label($"{tree.Name}　{tree.Entries.Count} 节点　总时长 {tree.Total}", EditorStyles.boldLabel);
                    GUILayout.Label((exists ? "覆盖　" : "新建　") + tree.Path, EditorStyles.wordWrappedLabel);
                    foreach (var e in tree.Entries)
                    {
                        var n = e.Node;
                        string rowKey = tree.Path + "/" + e.Row;
                        string timing = tree.IsShort ? "" : $"T{e.Trigger}　";
                        string label = $"#{n.id}　父 {n.parentId}　{timing}Duration {n.duration}　{n.upChancePoints:+0.###;-0.###;0} 个百分点　{n.headline}";
                        if (EditorGUILayout.Foldout(expandedRows.Contains(rowKey), label, true))
                        {
                            expandedRows.Add(rowKey);
                            using (new EditorGUI.IndentLevelScope())
                            {
                                Field("简报", n.bulletinBody);
                                Field("群聊/论坛", n.chat);
                                Field("邮件", n.mail);
                                Field("新闻网", n.news);
                                Field("私聊", n.dm);
                            }
                        }
                        else expandedRows.Remove(rowKey);
                    }
                }
            }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                if (GUILayout.Button("导入预览中的事件树", GUILayout.Height(30)))
                {
                    try
                    {
                        bool saved = MarketEventAssetWriter.Write(plan, paths => EditorUtility.DisplayDialog(
                            "确认覆盖已有事件资源", "以下资源将按预览更新，保留 GUID。表中已移除的节点也会移除。\n\n" +
                            string.Join("\n", paths), "确认覆盖", "取消"));
                        message = saved ? $"已保存 {plan.Trees.Count} 棵事件树到 {MarketEventImportPlan.OutputFolder}。" : "已取消导入。";
                        messageType = MessageType.Info;
                    }
                    catch (Exception e) { Report(e); }
                }
        }

        static void Field(string name, string value) =>
            EditorGUILayout.LabelField(name + "　" + value, EditorStyles.wordWrappedLabel);

        void Preview()
        {
            expandedRows.Clear();
            message = null;
            plan = null;
            scroll = Vector2.zero;
            try { plan = MarketEventImportPlan.ReadSelected(source, includeLong, includeShort); }
            catch (Exception e) { Report(e); }
        }

        void Report(Exception e)
        {
            message = e.Message;
            messageType = MessageType.Error;
        }
    }
}

