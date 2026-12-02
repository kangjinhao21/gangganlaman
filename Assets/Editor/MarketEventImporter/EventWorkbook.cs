using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Kurumi.Editor.MarketEvents
{
    // Read the exported XLSX directly. Feishu's worksheet dimension can be A1
    // even when there are hundreds of populated cells.
    internal static class EventWorkbook
    {
        static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        static readonly Regex ExcelEscape = new Regex(@"_x([0-9A-Fa-f]{4})_");

        internal sealed class Row
        {
            internal int Number;
            internal Dictionary<string, string> Fields = new Dictionary<string, string>();
            internal string this[string field] => Fields.TryGetValue(field, out var value) ? value : "";
        }

        static XDocument ReadXml(ZipArchive zip, string name)
        {
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException("缺少 XLSX 部件 " + name);
            using var stream = entry.Open();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64000000
            });
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        static string RichText(XElement element)
        {
            // Read displayed rich-text runs only (phonetic annotations are separate).
            var runs = element.Elements().SelectMany(x => x.Name == Main + "r"
                ? x.Elements(Main + "t") : new[] { x }.Where(t => t.Name == Main + "t"));
            return ExcelEscape.Replace(string.Concat(runs.Select(t => t.Value)),
                m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        }

        static string Value(XElement cell, string[] strings)
        {
            string type = (string)cell.Attribute("t");
            string raw = cell.Element(Main + "v")?.Value ?? "";
            if (cell.Element(Main + "f") != null || type == "e")
                throw new InvalidDataException($"{cell.Attribute("r")?.Value} 需要明确的值，请先将公式或错误单元格转换成值。");
            if (type == "inlineStr") return RichText(cell.Element(Main + "is") ?? new XElement("empty"));
            if (type != "s") return raw;
            if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                || index >= strings.Length)
                throw new InvalidDataException("无效的共享字符串索引 " + raw);
            return strings[index];
        }

        static string PartPath(XElement relationship)
        {
            if ((string)relationship.Attribute("TargetMode") == "External")
                throw new InvalidDataException("工作表必须位于 XLSX 文件内。");
            var uri = new Uri(new Uri("file:///xl/workbook.xml"), (string)relationship.Attribute("Target"));
            return Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
        }

        internal static List<Row> Read(string path, string[] fields, string sheetName = "长事件")
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            var book = ReadXml(zip, "xl/workbook.xml");
            var sheet = book.Descendants(Main + "sheet").SingleOrDefault(x => (string)x.Attribute("name") == sheetName)
                ?? throw new InvalidDataException($"找不到「{sheetName}」工作表。");
            var links = ReadXml(zip, "xl/_rels/workbook.xml.rels").Root.Elements().ToList();
            var sheetLink = links.Single(x => (string)x.Attribute("Id") == (string)sheet.Attribute(Rel + "id"));
            var shared = links.SingleOrDefault(x => ((string)x.Attribute("Type")).EndsWith("/sharedStrings", StringComparison.Ordinal));
            var strings = shared == null ? Array.Empty<string>() :
                ReadXml(zip, PartPath(shared)).Root.Elements(Main + "si").Select(RichText).ToArray();

            var rows = ReadXml(zip, PartPath(sheetLink)).Root.Element(Main + "sheetData")?.Elements(Main + "row").ToList();
            if (rows == null || rows.Count == 0) throw new InvalidDataException($"「{sheetName}」没有表头。");
            var columns = new Dictionary<string, string>();
            foreach (var cell in rows[0].Elements(Main + "c"))
            {
                string label = Value(cell, strings).Trim();
                if (!fields.Contains(label)) continue;
                if (columns.ContainsValue(label)) throw new InvalidDataException("重复表头 " + label);
                columns.Add(Column(cell), label);
            }
            var missing = fields.Except(columns.Values).ToArray();
            if (missing.Length != 0) throw new InvalidDataException("缺少列 " + string.Join("、", missing));
            var result = new List<Row>();
            foreach (var xml in rows.Skip(1))
            {
                var row = new Row { Number = (int)xml.Attribute("r") };
                foreach (var cell in xml.Elements(Main + "c"))
                    if (columns.TryGetValue(Column(cell), out var field))
                        row.Fields.Add(field, Value(cell, strings));
                if (row.Fields.Values.Any(v => !string.IsNullOrWhiteSpace(v))) result.Add(row);
            }
            return result;
        }

        static string Column(XElement cell) =>
            new string(((string)cell.Attribute("r")).TakeWhile(c => c >= 'A' && c <= 'Z').ToArray());
    }
}

