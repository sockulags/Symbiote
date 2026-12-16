using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Symbiote;

public record PageRow(string[] Cells, double Top, double Height);
public record GridData(string[] Headers, string[][] Rows)
{
    public Dictionary<string, string> Lookup()
    {
        if (Headers.Length < 2) throw new InvalidOperationException("Välj ID först och visningsvärde som andra kolumn.");
        return Rows.Where(r => r[0].Length > 0).GroupBy(r => r[0])
            .ToDictionary(g => g.Key, g => g.Count() == 1 ? g.First()[1] : "Flera träffar");
    }
}

public sealed class Sheet(string name, string[] headers)
{
    public string Name { get; } = name;
    public string[] Headers { get; } = Validate(headers);
    public Dictionary<string, string[]> Rows { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Review { get; } = [];
    public int Duplicates { get; private set; }
    public int Ignored { get; private set; }
    public long Revision { get; private set; }
    public PageRow[] Visible { get; private set; } = [];
    public GridData Snapshot() => new(Headers, Rows.Values.ToArray());
    public void Hide() => Visible = [];

    static string[] Validate(string[] columns)
    {
        if (columns.Length is < 1 or > 64 || columns.Any(string.IsNullOrWhiteSpace)
            || columns.Distinct(StringComparer.OrdinalIgnoreCase).Count() != columns.Length)
            throw new InvalidDataException("Använd 1–64 olika kolumnnamn.");
        return columns;
    }

    public void Ingest(IEnumerable<PageRow> page)
    {
        var seen = new HashSet<string>();
        List<PageRow> valid = [];
        foreach (var row in page)
        {
            var c = row.Cells.Select(v => v.Trim()).ToArray();
            if (c.Length == 0 || c[0] == "") { Ignored++; continue; }
            if (c.SequenceEqual(Headers, StringComparer.OrdinalIgnoreCase)) continue;
            var id = c[0];
            bool uncertain = c.Length != Headers.Length || c.Any(string.IsNullOrEmpty) || !seen.Add(id);
            if (uncertain) Review.Add(id);
            var cells = Enumerable.Range(0, Headers.Length).Select(i => c.ElementAtOrDefault(i) ?? "").ToArray();
            valid.Add(row with { Cells = cells });
            if (Rows.TryGetValue(id, out var existing))
            {
                if (existing.SequenceEqual(cells)) { Duplicates++; continue; }
                Review.Add(id);
            }
            if (Rows.Count >= 50000 && !Rows.ContainsKey(id)) throw new InvalidOperationException("Gräns 50 000 rader.");
            Rows[id] = cells;
            Revision++;
        }
        Visible = valid.ToArray();
    }

    public PageRow? Follow(string key)
    {
        var matches = Visible.Where(r => r.Cells[0] == key).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    public void Correct(string id, int column, string value)
    {
        if (column == 0) throw new InvalidOperationException("ID är låst.");
        var copy = Rows[id].ToArray();
        copy[column] = value;
        Rows[id] = copy;
        Review.Remove(id);
        Revision++;
    }

    public static Sheet Paste(string name, string tsv)
    {
        var lines = tsv.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2) throw new InvalidDataException("Kopiera en rubrikrad och minst en datarad.");
        var sheet = new Sheet(name, lines[0].Split('\t').Select(h => h.Trim()).ToArray());
        sheet.Ingest(lines.Skip(1).Select((s, i) => new PageRow(s.Split('\t'), (i + 1d) / lines.Length, 1d / lines.Length)));
        return sheet;
    }
}

public static class VisualSql
{
    static string Q(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
    public static string All(Sheet a) => $"SELECT * FROM {Q(a.Name)}";
    public static string Join(Sheet a, Sheet b, int value, bool missing)
    {
        string left = Q(a.Headers[0]), right = Q(b.Headers[0]);
        string label = b.Headers[value];
        if (a.Headers.Contains(label, StringComparer.OrdinalIgnoreCase)) label = b.Name + "_" + label;
        var extra = string.Concat(a.Headers.Skip(1).Select(name => ", a." + Q(name)));
        return $"SELECT a.{left}, b.{Q(b.Headers[value])} AS {Q(label)}{extra}\r\nFROM {Q(a.Name)} a " +
            $"LEFT JOIN {Q(b.Name)} b ON a.{left} = b.{right}" + (missing ? $"\r\nWHERE b.{right} IS NULL" : "");
    }

    static void Insert(SqliteConnection db, string name, GridData data)
    {
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"CREATE TABLE {Q(name)} ({string.Join(",", data.Headers.Select(h => Q(h) + " TEXT"))})";
        cmd.ExecuteNonQuery();
        string[] fields = data.Headers.Select((_, i) => "$p" + i).ToArray();
        cmd.CommandText = $"INSERT INTO {Q(name)} VALUES ({string.Join(",", fields)})";
        foreach (var f in fields) cmd.Parameters.Add(f, SqliteType.Text);
        foreach (var row in data.Rows)
        {
            for (int i = 0; i < fields.Length; i++) cmd.Parameters[i].Value = row[i];
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public static GridData Run(Dictionary<string, GridData> sources, string query)
    {
        if (query.Length > 8192 || !Regex.IsMatch(query, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase)
            || query.TrimEnd().TrimEnd(';').Contains(';')) throw new InvalidOperationException("Skriv en SELECT-fråga.");
        using var db = new SqliteConnection("Data Source=:memory:;Pooling=False");
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA temp_store=MEMORY";
        cmd.ExecuteNonQuery();
        foreach (var (name, data) in sources) Insert(db, name, data);
        // SQLite authorizer allows SELECT, column reads and ordinary scalar/aggregate functions only.
        raw.sqlite3_limit(db.Handle!, 0, 1000000);
        raw.sqlite3_limit(db.Handle!, 2, 128);
        strdelegate_authorizer policy = (_, action, _, function, _, _) =>
            action is 20 or 21 || (action == 31 && !string.Equals(function, "load_extension",
                StringComparison.OrdinalIgnoreCase)) ? 0 : 1;
        if (raw.sqlite3_set_authorizer(db.Handle!, policy, null) != 0) throw new InvalidOperationException();
        int remaining = 10000;
        raw.sqlite3_progress_handler(db.Handle!, 1000, _ => --remaining > 0 ? 0 : 1, null);
        cmd.CommandText = query;
        using var reader = cmd.ExecuteReader();
        var headers = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        var rows = new List<string[]>();
        int budget = 12000000;
        while (reader.Read())
        {
            var row = Enumerable.Range(0, headers.Length)
                .Select(i => Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? "").ToArray();
            budget -= row.Sum(v => v.Length);
            if (rows.Count >= 50000 || budget < 0) throw new InvalidOperationException("För stort resultat. Använd LIMIT.");
            rows.Add(row);
        }
        return new(headers, rows.ToArray());
    }

    public static void Export(string path, GridData data)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".sqlite")
        {
            var tmp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = tmp, Pooling = false }.ToString()))
                {
                    db.Open();
                    Insert(db, "Result", data);
                }
                File.Move(tmp, path, true);
            }
            finally { File.Delete(tmp); }
            return;
        }
        if (ext == ".json") { File.WriteAllText(path, JsonSerializer.Serialize(data)); return; }
        var rows = data.Rows.Prepend(data.Headers);
        if (ext == ".xml")
        {
            const string ns = "urn:schemas-microsoft-com:office:spreadsheet";
            using var xml = XmlWriter.Create(path);
            xml.WriteStartElement("Workbook", ns);
            xml.WriteStartElement("Worksheet", ns);
            xml.WriteAttributeString("ss", "Name", ns, "Symbiote");
            xml.WriteStartElement("Table", ns);
            foreach (var row in rows)
            {
                xml.WriteStartElement("Row", ns);
                foreach (var value in row)
                {
                    xml.WriteStartElement("Cell", ns);
                    xml.WriteStartElement("Data", ns);
                    xml.WriteAttributeString("ss", "Type", ns, "String");
                    xml.WriteString(value);
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
            return;
        }
        static string Escape(string value)
        {
            if (value.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        File.WriteAllLines(path, rows.Select(row => string.Join(";", row.Select(Escape))), new UTF8Encoding(true));
    }
}
