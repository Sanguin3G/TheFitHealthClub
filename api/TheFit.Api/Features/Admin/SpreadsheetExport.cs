using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace TheFit.Api.Features.Admin;

public sealed record ExportSheet(string Name, string[] Headers, List<object?[]> Rows);

/// <summary>
/// Zero-dependency CSV (UTF-8 BOM) and OOXML Excel (.xlsx) exporter.
/// Guards string cells against spreadsheet formula injection (=, +, -, @, tab, CR).
/// </summary>
public static class SpreadsheetExport
{
    private static readonly XNamespace NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace NsR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace NsPkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace NsCt = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static byte[] ToCsv(ExportSheet sheet)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", sheet.Headers.Select(CsvCell)));
        foreach (var row in sheet.Rows)
        {
            var cells = new string[sheet.Headers.Length];
            for (var i = 0; i < cells.Length; i++)
                cells[i] = CsvCell(i < row.Length ? row[i] : null);
            sb.AppendLine(string.Join(",", cells));
        }
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public static byte[] ToXlsx(IReadOnlyList<ExportSheet> sheets)
    {
        if (sheets.Count == 0) throw new ArgumentException("At least one sheet is required.", nameof(sheets));

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var namedSheets = sheets.Select((s, idx) => (Name: UniqueSheetName(s.Name, idx + 1, usedNames), Sheet: s)).ToList();

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteXml(zip, "[Content_Types].xml", new XDocument(
                new XElement(NsCt + "Types",
                    new XElement(NsCt + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    new XElement(NsCt + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                    new XElement(NsCt + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                    new XElement(NsCt + "Override", new XAttribute("PartName", "/xl/styles.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")),
                    namedSheets.Select((_, i) =>
                        new XElement(NsCt + "Override",
                            new XAttribute("PartName", $"/xl/worksheets/sheet{i + 1}.xml"),
                            new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))))));

            WriteXml(zip, "_rels/.rels", new XDocument(
                new XElement(NsPkgRel + "Relationships",
                    new XElement(NsPkgRel + "Relationship",
                        new XAttribute("Id", "rId1"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                        new XAttribute("Target", "xl/workbook.xml")))));

            WriteXml(zip, "xl/workbook.xml", new XDocument(
                new XElement(NsMain + "workbook",
                    new XAttribute(XNamespace.Xmlns + "r", NsR),
                    new XElement(NsMain + "sheets",
                        namedSheets.Select((entry, i) =>
                            new XElement(NsMain + "sheet",
                                new XAttribute("name", entry.Name),
                                new XAttribute("sheetId", i + 1),
                                new XAttribute(NsR + "id", $"rId{i + 1}")))))));

            var wbRels = new XElement(NsPkgRel + "Relationships",
                namedSheets.Select((_, i) =>
                    new XElement(NsPkgRel + "Relationship",
                        new XAttribute("Id", $"rId{i + 1}"),
                        new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                        new XAttribute("Target", $"worksheets/sheet{i + 1}.xml"))));
            wbRels.Add(new XElement(NsPkgRel + "Relationship",
                new XAttribute("Id", $"rId{namedSheets.Count + 1}"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                new XAttribute("Target", "styles.xml")));
            WriteXml(zip, "xl/_rels/workbook.xml.rels", new XDocument(wbRels));

            WriteXml(zip, "xl/styles.xml", BuildStyles());

            for (var i = 0; i < namedSheets.Count; i++)
                WriteXml(zip, $"xl/worksheets/sheet{i + 1}.xml", BuildWorksheet(namedSheets[i].Sheet));
        }

        return ms.ToArray();
    }

    private static XDocument BuildStyles() => new(
        new XElement(NsMain + "styleSheet",
            new XElement(NsMain + "fonts", new XAttribute("count", 2),
                new XElement(NsMain + "font",
                    new XElement(NsMain + "sz", new XAttribute("val", 11)),
                    new XElement(NsMain + "name", new XAttribute("val", "Calibri"))),
                new XElement(NsMain + "font",
                    new XElement(NsMain + "b"),
                    new XElement(NsMain + "sz", new XAttribute("val", 11)),
                    new XElement(NsMain + "color", new XAttribute("rgb", "FF1F3A2E")),
                    new XElement(NsMain + "name", new XAttribute("val", "Calibri")))),
            new XElement(NsMain + "fills", new XAttribute("count", 3),
                new XElement(NsMain + "fill", new XElement(NsMain + "patternFill", new XAttribute("patternType", "none"))),
                new XElement(NsMain + "fill", new XElement(NsMain + "patternFill", new XAttribute("patternType", "gray125"))),
                new XElement(NsMain + "fill",
                    new XElement(NsMain + "patternFill", new XAttribute("patternType", "solid"),
                        new XElement(NsMain + "fgColor", new XAttribute("rgb", "FFF3EFE7")),
                        new XElement(NsMain + "bgColor", new XAttribute("indexed", 64))))),
            new XElement(NsMain + "borders", new XAttribute("count", 1),
                new XElement(NsMain + "border",
                    new XElement(NsMain + "left"), new XElement(NsMain + "right"),
                    new XElement(NsMain + "top"), new XElement(NsMain + "bottom"),
                    new XElement(NsMain + "diagonal"))),
            new XElement(NsMain + "cellStyleXfs", new XAttribute("count", 1),
                new XElement(NsMain + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0))),
            new XElement(NsMain + "cellXfs", new XAttribute("count", 2),
                new XElement(NsMain + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0)),
                new XElement(NsMain + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 1), new XAttribute("fillId", 2), new XAttribute("borderId", 0), new XAttribute("xfId", 0),
                    new XAttribute("applyFont", 1), new XAttribute("applyFill", 1)))));

    private static XDocument BuildWorksheet(ExportSheet sheet)
    {
        var colWidths = sheet.Headers.Select(h => Math.Clamp(h.Length + 4, 12, 48)).ToArray();
        var rows = new List<XElement> { BuildRow(1, sheet.Headers, isHeader: true, colWidths) };

        for (var r = 0; r < sheet.Rows.Count; r++)
            rows.Add(BuildRow(r + 2, sheet.Rows[r], isHeader: false, colWidths));

        var cols = new XElement(NsMain + "cols",
            colWidths.Select((w, i) =>
                new XElement(NsMain + "col",
                    new XAttribute("min", i + 1),
                    new XAttribute("max", i + 1),
                    new XAttribute("width", w),
                    new XAttribute("customWidth", 1))));

        return new XDocument(new XElement(NsMain + "worksheet", cols, new XElement(NsMain + "sheetData", rows)));
    }

    private static XElement BuildRow(int rowNum, object?[] values, bool isHeader, int[] colWidths)
    {
        var row = new XElement(NsMain + "row", new XAttribute("r", rowNum));
        for (var c = 0; c < colWidths.Length; c++)
        {
            var val = c < values.Length ? values[c] : null;
            if (val is null) continue;
            var cellRef = $"{ColumnName(c)}{rowNum}";
            if (!isHeader && IsNumeric(val, out var num))
            {
                colWidths[c] = Math.Clamp(Math.Max(colWidths[c], num.Length + 3), 12, 48);
                row.Add(new XElement(NsMain + "c", new XAttribute("r", cellRef), new XAttribute("t", "n"),
                    new XElement(NsMain + "v", num)));
            }
            else
            {
                var s = SafeText(FormatValue(val));
                colWidths[c] = Math.Clamp(Math.Max(colWidths[c], Math.Min(s.Length + 3, 48)), 12, 48);
                var cell = new XElement(NsMain + "c", new XAttribute("r", cellRef), new XAttribute("t", "inlineStr"),
                    new XElement(NsMain + "is", new XElement(NsMain + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), s)));
                if (isHeader) cell.Add(new XAttribute("s", 1));
                row.Add(cell);
            }
        }
        return row;
    }

    private static void WriteXml(ZipArchive zip, string path, XDocument doc)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        doc.Save(writer);
    }

    private static string CsvCell(object? value)
    {
        var s = SafeText(FormatValue(value));
        return $"\"{s.Replace("\"", "\"\"")}\"";
    }

    private static string FormatValue(object? value) => value switch
    {
        null => "",
        DateOnly d => d.ToString("dd/MM/yyyy"),
        TimeOnly t => t.ToString("HH:mm"),
        DateTimeOffset dto => dto.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm"),
        DateTime dt => dt.ToString("dd/MM/yyyy HH:mm"),
        bool b => b ? "Có" : "Không",
        _ => value.ToString() ?? "",
    };

    private static string SafeText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var cleaned = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            if (ch == '\t' || ch == '\n' || ch == '\r' || (ch >= 0x20 && ch <= 0xD7FF) || (ch >= 0xE000 && ch <= 0xFFFD))
                cleaned.Append(ch);
        }
        var s = cleaned.ToString();
        return s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? $"'{s}" : s;
    }

    private static bool IsNumeric(object value, out string formatted)
    {
        switch (value)
        {
            case int i: formatted = i.ToString(System.Globalization.CultureInfo.InvariantCulture); return true;
            case long l: formatted = l.ToString(System.Globalization.CultureInfo.InvariantCulture); return true;
            case double d when !double.IsNaN(d) && !double.IsInfinity(d):
                formatted = d.ToString(System.Globalization.CultureInfo.InvariantCulture); return true;
            case decimal m: formatted = m.ToString(System.Globalization.CultureInfo.InvariantCulture); return true;
            default: formatted = ""; return false;
        }
    }

    private static string ColumnName(int zeroBased)
    {
        var sb = new StringBuilder();
        var n = zeroBased + 1;
        while (n > 0)
        {
            n--;
            sb.Insert(0, (char)('A' + (n % 26)));
            n /= 26;
        }
        return sb.ToString();
    }

    private static string UniqueSheetName(string raw, int index, HashSet<string> used)
    {
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var cleaned = new string(raw.Select(c => invalid.Contains(c) ? '-' : c).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(cleaned)) cleaned = $"Sheet{index}";
        if (cleaned.Length > 31) cleaned = cleaned[..31];
        var candidate = cleaned;
        var suffix = 2;
        while (!used.Add(candidate))
        {
            var tag = $" ({suffix++})";
            candidate = cleaned[..Math.Min(cleaned.Length, 31 - tag.Length)] + tag;
        }
        return candidate;
    }
}
