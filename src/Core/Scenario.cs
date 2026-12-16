using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Symbiote;

public record Bounds(double Min, double Max);

public sealed class Scenario
{
    readonly List<Snip> plan;
    readonly Dictionary<Guid, double?> baseline;
    public Scenario(IEnumerable<Snip> nodes, Dictionary<Guid, double?> snapshot)
    {
        plan = Graph.Order(nodes);
        baseline = new(snapshot);
    }

    public Dictionary<Guid, double?> Evaluate(IReadOnlyDictionary<Guid, double> variables)
    {
        Dictionary<Guid, double?> results = [];
        foreach (var n in plan)
        {
            double? v = n.Link is Link l ? l.Calculate(results[l.Left], results[l.Right])
                : variables.TryGetValue(n.Id, out var x) ? x : baseline.GetValueOrDefault(n.Id);
            results[n.Id] = v.HasValue && double.IsFinite(v.Value) ? v : null;
        }
        return results;
    }

    // Coordinate search with bounded subdivision. Discontinuous formulas may only yield a near miss.
    public (Dictionary<Guid, double> Inputs, double Result) Seek(Guid target, double goal, Dictionary<Guid, Bounds> limits)
    {
        if (!double.IsFinite(goal) || limits.Count == 0 || limits.Values.Any(x => x.Min > x.Max ||
            !double.IsFinite(x.Min) || !double.IsFinite(x.Max)))
            throw new ArgumentException("Kontrollera gränser och mål.");
        Dictionary<Guid, double> values = limits.ToDictionary(p => p.Key, p => Math.Clamp(baseline.GetValueOrDefault(p.Key) ?? 0, p.Value.Min, p.Value.Max));
        double? Value() => Evaluate(values).GetValueOrDefault(target);
        var best = new Dictionary<Guid, double>(values);
        double? achieved = Value();
        double error = achieved.HasValue ? Math.Abs(achieved.Value - goal) : double.PositiveInfinity;
        void TryPoint()
        {
            var v = Value();
            if (v.HasValue && Math.Abs(v.Value - goal) < error)
            {
                achieved = v;
                error = Math.Abs(v.Value - goal);
                best = new(values);
            }
        }
        var random = new Random(21);
        for (int pass = 0; pass < 6 && error > 1e-8; pass++)
        {
            // Escape a zero product or invalid denominator.
            if (pass == 1) for (int i = 0; i < 64; i++)
            {
                foreach (var (id, b) in limits) values[id] = b.Min + random.NextDouble() * (b.Max - b.Min);
                TryPoint();
            }
            foreach (var (id, b) in limits)
            {
                values = new(best);
                double step = (b.Max - b.Min) / 24;
                double center = pass == 0 ? (b.Max + b.Min) / 2 : best[id];
                for (int level = 0; level < 9; level++)
                {
                    for (int i = -12; i <= 12; i++)
                    {
                        values[id] = Math.Clamp(center + i * step, b.Min, b.Max);
                        TryPoint();
                    }
                    center = best[id];
                    step /= 10;
                }
            }
        }
        if (!achieved.HasValue) throw new InvalidOperationException("Inget beräkningsbart resultat. Kontrollera källorna.");
        return (best, achieved.Value);
    }
}

public record Finding(DateTimeOffset Time, Guid Id, string Source, string Event, string Value);
public static class Investigation
{
    public static IEnumerable<Finding> Changes(Snip node, IEnumerable<Reading> log)
    {
        Reading? last = null;
        foreach (var r in log)
        {
            var kind = last == null ? "Första mätning" : r.Number != last.Number ? "Värde ändrat" :
                r.Text != last.Text ? "Text ändrad" : r.Hash != last.Hash ? "Bild ändrad" : null;
            if (kind != null) yield return new(r.Time, node.Id, node.Name, kind,
                r.Text.Length > 0 ? r.Text : $"#{r.Color:X6}");
            last = r;
        }
    }

    public static string Report(IEnumerable<Finding> timeline, DateTimeOffset focus, Func<Finding, byte[]?>? evidence = null)
    {
        static string E(string text) => WebUtility.HtmlEncode(text);
        var html = new StringBuilder("""
        <!doctype html><html lang="sv"><meta charset="utf-8"><title>Symbiote • Incident</title>
        <style>body{max-width:1100px;margin:3rem auto;font:16px system-ui;color:#162037}
        td,th{padding:10px;text-align:left;border-bottom:1px solid #ccd}td{overflow-wrap:anywhere}
        table{width:100%;border-collapse:collapse}img{max-width:360px;display:block;margin:10px}
        tr.hot{background:#ffedc8}time{font-variant-numeric:tabular-nums;white-space:nowrap}</style>
        <h1>Symbiote • Incident</h1><p>Observationer från lokala mätningar. Tidsordning visar inte orsak.</p>
        """);
        html.Append($"<p>Fokus {focus:O}</p><table><tr><th>Tid</th><th>Källa</th><th>Observation</th><th>Underlag</th></tr>");
        int pictures = 0;
        foreach (var f in timeline)
        {
            html.Append($"<tr class='{(f.Time == focus ? "hot" : "")}'><td><time>{f.Time:HH:mm:ss.fff}</time></td><td>{E(f.Source)}</td><td>{E(f.Event)}</td><td>{E(f.Value)}");
            if (pictures < 20 && evidence?.Invoke(f) is byte[] bytes)
            {
                pictures++;
                html.Append($"<img alt='Bild nära mättillfället' src='data:image/jpeg;base64,{Convert.ToBase64String(bytes)}'>");
            }
            html.Append("</td></tr>");
        }
        return html.Append("</table></html>").ToString();
    }
}

public record Placement(Guid Id, int X, int Y, int Width, int Height, bool Visible);
public record DeskContext(string Notes, string References, string Sql, Placement[] Layout);
public sealed class ContextBook
{
    public Dictionary<string, DeskContext> Entries { get; set; } = [];
    string? candidate;
    int streak;
    public string? Observe(string? text, string prefix)
    {
        var match = Regex.Match(text ?? "", @"(?<![A-Z0-9])" + Regex.Escape(prefix) + @"-\d{1,12}\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
        var key = match.Success ? match.Value.ToUpperInvariant() : null;
        streak = key != null && candidate == key ? streak + 1 : 1;
        candidate = key;
        return streak >= 2 ? key : null;
    }
}
