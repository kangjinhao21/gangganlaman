using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kurumi.Editor.MarketEvents
{
    internal sealed class MarketEventImportPlan
    {
        internal const string OutputFolder = "Assets/Scripts/Config/Imported";
        internal const string ShortOutputFolder = OutputFolder + "/ShortEvents";
        static readonly string[] ShortFields = {
            "ID", "上一级ID", "事件名称", "根节点", "持续时间", "影响数据",
            "文案", "群聊/论坛", "邮件", "新闻网", "私聊"
        };
        static readonly string[] Fields = {
            "ID", "上一级ID", "事件名称", "根节点", "持续时间", "触发时间", "影响数据",
            "文案", "群聊/论坛", "邮件", "新闻网", "私聊"
        };
        static readonly Regex Chance = new Regex(@"^上涨概率\s*([+\-]?\s*[0-9]+(?:\.[0-9]+)?)\s*[%％]$");
        internal readonly List<Tree> Trees = new List<Tree>();
        internal readonly List<string> Errors = new List<string>();

        internal sealed class Entry
        {
            internal MarketEventDefinition.Node Node;
            internal int Row, Trigger;
            internal string TotalCell;
        }

        internal sealed class Tree
        {
            internal string Name;
            internal int Total, StartRow;
            internal bool IsShort;
            internal readonly List<Entry> Entries = new List<Entry>();
            internal string EventId => IsShort ? "Short_" + Entries[0].Node.id.ToString(CultureInfo.InvariantCulture) : Name;
            internal string Path => IsShort ? ShortOutputFolder + "/" + EventId + ".asset" : OutputFolder + "/" + Name + ".asset";
        }

        internal static MarketEventImportPlan ReadSelected(string path, bool longEvents, bool shortEvents)
        {
            var plan = new MarketEventImportPlan();
            if (!longEvents && !shortEvents) plan.Errors.Add("请至少选择一个工作表。");
            if (longEvents)
            {
                try
                {
                    var longPlan = Read(path);
                    plan.Trees.AddRange(longPlan.Trees);
                    plan.Errors.AddRange(longPlan.Errors);
                }
                catch (InvalidDataException e) { plan.Errors.Add("长事件：" + e.Message); }
            }
            if (shortEvents)
            {
                try { plan.ReadShort(path); }
                catch (InvalidDataException e) { plan.Errors.Add("短事件：" + e.Message); }
            }
            return plan;
        }

        void ReadShort(string path)
        {
            var rows = EventWorkbook.Read(path, ShortFields, "短事件");
            if (rows.Count == 0) Errors.Add("短事件工作表没有事件节点。");
            var ids = new HashSet<int>();
            foreach (var row in rows)
            {
                try
                {
                    var entry = Parse(row, true);
                    if (!ids.Add(entry.Node.id))
                        throw new InvalidDataException($"重复根节点 ID {entry.Node.id}。");
                    var tree = new Tree {
                        Name = entry.Node.headline, StartRow = row.Number,
                        Total = entry.Node.duration, IsShort = true
                    };
                    tree.Entries.Add(entry);
                    Trees.Add(tree);
                }
                catch (InvalidDataException e) { Errors.Add($"短事件 第 {row.Number} 行：{e.Message}"); }
            }
        }

        internal static MarketEventImportPlan Read(string path)
        {
            var plan = new MarketEventImportPlan();
            Tree current = null;
            foreach (var row in EventWorkbook.Read(path, Fields))
            {
                string id = row["ID"].Trim();
                bool section = id.Length > 0 && Fields.Skip(1).All(f => string.IsNullOrWhiteSpace(row[f]))
                    && !int.TryParse(id, out _);
                if (section || current == null)
                {
                    current = new Tree { Name = section ? id : null, StartRow = row.Number };
                    plan.Trees.Add(current);
                }
                if (section) continue;
                try { current.Entries.Add(Parse(row)); }
                catch (InvalidDataException e) { plan.Errors.Add($"长事件 第 {row.Number} 行：{e.Message}"); }
            }

            if (plan.Trees.Count == 0) plan.Errors.Add("工作表没有事件节点。");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var tree in plan.Trees)
            {
                plan.Validate(tree);
                if (tree.Name != null && !names.Add(tree.Name))
                    plan.Errors.Add($"第 {tree.StartRow} 行：重复的事件树名称「{tree.Name}」。");
            }
            return plan;
        }

        static int Integer(string raw, string field)
        {
            if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                throw new InvalidDataException($"{field} 需要整数，当前为「{raw}」。");
            return n;
        }

        static string Copy(string value)
        {
            string marker = value.Trim();
            return marker == "" || marker == "0" || marker == "—" ? "" : value;
        }

        static Entry Parse(EventWorkbook.Row row, bool shortEvent = false)
        {
            int id = Integer(row["ID"], "ID");
            int parent = Integer(row["上一级ID"], "上一级ID");
            if (id <= 0 || parent < 0) throw new InvalidDataException("ID 必须为正数，上一级ID 必须为非负数。");
            if (Integer(row["根节点"], "根节点") != (parent == 0 ? 1 : 0))
                throw new InvalidDataException($"节点 {id} 的根节点标记与上一级ID 冲突。");
            if (shortEvent && parent != 0)
                throw new InvalidDataException($"独立短事件 {id} 必须为根节点，上一级ID 必须为 0。");
            int duration = shortEvent ? Integer(row["持续时间"], "持续时间") : 1;
            if (duration <= 0) throw new InvalidDataException("短事件持续时间必须是正整数。");
            string title = Copy(row["事件名称"]);
            if (title.Length == 0) throw new InvalidDataException($"节点 {id} 缺少事件名称。");
            string effect = row["影响数据"].Trim();
            float chance = 0;
            if (effect != "0" && !(shortEvent && effect == "无影响"))
            {
                var m = Chance.Match(effect);
                if (!m.Success || !float.TryParse(Regex.Replace(m.Groups[1].Value, @"\s", ""),
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out chance)
                    || float.IsInfinity(chance))
                    throw new InvalidDataException($"影响数据「{effect}」无法确定，请填写“上涨概率 +3%”一类的明确修正或 0。");
            }
            return new Entry {
                Row = row.Number, Trigger = shortEvent ? 0 : Integer(row["触发时间"], "触发时间"), TotalCell = row["持续时间"].Trim(),
                Node = new MarketEventDefinition.Node {
                    id = id, parentId = parent, duration = duration, headline = title, upChancePoints = chance,
                    bulletinBody = Copy(row["文案"]), news = Copy(row["新闻网"]), chat = Copy(row["群聊/论坛"]),
                    mail = Copy(row["邮件"]), dm = Copy(row["私聊"])
                }
            };
        }

        void Validate(Tree tree)
        {
            var roots = tree.Entries.Where(e => e.Node.parentId == 0).ToList();
            if (roots.Count != 1)
                Errors.Add($"第 {tree.StartRow} 行起的树有 {roots.Count} 个根节点，需要恰好 1 个。");
            else
            {
                var root = roots[0];
                tree.Name ??= root.Node.headline.Trim();
                if (root.Trigger != 0) Errors.Add($"第 {root.Row} 行：根节点必须从 T0 开始。");
                if (!int.TryParse(root.TotalCell, NumberStyles.Integer, CultureInfo.InvariantCulture, out tree.Total) || tree.Total <= 0)
                    Errors.Add($"第 {root.Row} 行：总持续时间必须是正整数。");
            }

            if (tree.Name != null && (tree.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || tree.Name.IndexOfAny("\\/:*?\"<>|".ToCharArray()) >= 0 || tree.Name.EndsWith(".")
                || Regex.IsMatch(tree.Name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)", RegexOptions.IgnoreCase)))
                Errors.Add($"第 {tree.StartRow} 行：树名「{tree.Name}」不能用作资源文件名。");

            var byId = new Dictionary<int, Entry>();
            var children = tree.Entries.ToLookup(e => e.Node.parentId);
            foreach (var e in tree.Entries)
            {
                if (byId.ContainsKey(e.Node.id)) Errors.Add($"第 {e.Row} 行：重复 ID {e.Node.id}（首次位于第 {byId[e.Node.id].Row} 行）。");
                else byId.Add(e.Node.id, e);
            }
            foreach (var e in tree.Entries)
            {
                int parent = e.Node.parentId;
                if (parent != 0 && !byId.ContainsKey(parent)) Errors.Add($"第 {e.Row} 行：无效父节点 {parent}。");
                if (parent != 0 && e.TotalCell != "" && e.TotalCell != "继承" && e.TotalCell != tree.Total.ToString(CultureInfo.InvariantCulture))
                    Errors.Add($"第 {e.Row} 行：非根节点的持续时间与树总时长不一致。");
                if (e.Trigger < 0 || e.Trigger >= tree.Total)
                    Errors.Add($"第 {e.Row} 行：触发时刻 T{e.Trigger} 超出 [0, {tree.Total})。");
                var nextTimes = children[e.Node.id].Select(c => c.Trigger).Distinct().ToArray();
                if (nextTimes.Length > 1)
                    Errors.Add($"第 {e.Row} 行：节点 {e.Node.id} 的直接子节点触发时刻不同，单个 Duration 无法表示。");
                int end = nextTimes.Length == 0 ? tree.Total : nextTimes[0];
                if (end <= e.Trigger) Errors.Add($"第 {e.Row} 行：节点 {e.Node.id} 的结束时刻必须晚于触发时刻。");
                else if (e.Trigger >= 0) e.Node.duration = end - e.Trigger;
            }

            var checkedIds = new HashSet<int>();
            foreach (var e in tree.Entries)
            {
                var path = new HashSet<int>();
                int id = e.Node.id;
                while (!checkedIds.Contains(id) && byId.TryGetValue(id, out var ancestor))
                {
                    if (!path.Add(id))
                    {
                        Errors.Add($"第 {ancestor.Row} 行：节点 {id} 存在循环引用。");
                        break;
                    }
                    id = ancestor.Node.parentId;
                }
                checkedIds.UnionWith(path);
            }
        }
    }
}

