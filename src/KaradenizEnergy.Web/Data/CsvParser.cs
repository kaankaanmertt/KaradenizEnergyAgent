using System.Text;

namespace KaradenizEnergy.Web.Data;

/// <summary>RFC 4180 uyumlu küçük CSV okuyucu (tırnaklı alan, alan içi virgül, kaçışlı tırnak).</summary>
public static class CsvParser
{
    public sealed record Row(int LineNo, IReadOnlyDictionary<string, string> Fields)
    {
        public string Get(string column) => Fields.TryGetValue(column, out var v) ? v : string.Empty;
    }

    public sealed record Table(IReadOnlyList<string> Header, IReadOnlyList<Row> Rows);

    public static Table Parse(string content)
    {
        var lines = SplitRecords(content);
        if (lines.Count == 0) return new Table([], []);

        var header = lines[0].Fields.Select(h => h.Trim().TrimStart('﻿')).ToList();
        var rows = new List<Row>();
        foreach (var (lineNo, fields) in lines.Skip(1))
        {
            if (fields.Count == 1 && string.IsNullOrWhiteSpace(fields[0])) continue; // boş satır
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < header.Count; i++)
                dict[header[i]] = i < fields.Count ? fields[i].Trim() : string.Empty;
            rows.Add(new Row(lineNo, dict));
        }
        return new Table(header, rows);
    }

    private static List<(int LineNo, List<string> Fields)> SplitRecords(string content)
    {
        var result = new List<(int, List<string>)>();
        var fields = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var recordStartLine = 1;

        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"') { sb.Append('"'); i++; }
                    else inQuotes = false;
                }
                else
                {
                    if (c == '\n') line++;
                    sb.Append(c);
                }
                continue;
            }

            switch (c)
            {
                case '"': inQuotes = true; break;
                case ',': fields.Add(sb.ToString()); sb.Clear(); break;
                case '\r': break;
                case '\n':
                    fields.Add(sb.ToString()); sb.Clear();
                    result.Add((recordStartLine, fields));
                    fields = [];
                    line++;
                    recordStartLine = line;
                    break;
                default: sb.Append(c); break;
            }
        }

        if (sb.Length > 0 || fields.Count > 0)
        {
            fields.Add(sb.ToString());
            result.Add((recordStartLine, fields));
        }
        return result;
    }
}
