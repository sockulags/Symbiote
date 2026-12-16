using System.Text.RegularExpressions;

namespace Symbiote;

public record Rule(Signal Signal, double Threshold = 0, int Minutes = 0, string Pattern = "")
{
    public string Summary => Signal switch
    {
        Signal.Above => $"Värde > {Threshold}",
        Signal.Below => $"Värde < {Threshold}",
        Signal.Rise => $"Upp > {Threshold} % inom {Minutes} min",
        Signal.Fall => $"Ned > {Threshold} % inom {Minutes} min",
        Signal.Change => "Bilden ändras",
        Signal.Text => "Texten ändras",
        Signal.Green => "Mitten blir grön",
        Signal.Red => "Mitten blir röd",
        Signal.Blue => "Mitten blir blå",
        _ => $"Texten innehåller ”{Pattern}”"
    };

    public bool Matches(Reading r, Reading? previous, IEnumerable<Reading> history)
    {
        return Signal switch
        {
            Signal.Change => previous != null && previous.Hash != r.Hash,
            Signal.Text => previous != null && previous.Text != r.Text,
            Signal.Above => r.Number > Threshold,
            Signal.Below => r.Number < Threshold,
            Signal.Green => r.Dominant(8),
            Signal.Red => r.Dominant(16),
            Signal.Blue => r.Dominant(0),
            Signal.Contains => r.Text.Contains(Pattern, StringComparison.OrdinalIgnoreCase),
            Signal.Rise or Signal.Fall => r.Number is double now && history.Any(old =>
                old.Time >= r.Time.AddMinutes(-Minutes) && old.Number is double n && n != 0 &&
                (Signal == Signal.Rise ? now - n : n - now) * 100 / Math.Abs(n) > Threshold),
            _ => false
        };
    }
}

public record Instruction(Rule? Rule, ViewMode? View)
{
    public string Summary => Rule?.Summary ?? $"Visa {View}";
    public static Instruction? Parse(string input)
    {
        if (input.Length > 300) return null;
        var s = input.Trim().TrimEnd('.', '!').ToLowerInvariant();
        const string prefix = @"^(?:(?:säg till|meddela mig|larma|varna mig|notify me|alert me) )?(?:(?:om|när|when|if) )?(?:(?:den här|den|det|värdet|value|it|bilden) )?";
        bool Is(string expression) => Regex.IsMatch(s, prefix + "(?:" + expression + ")$");
        if (Is(@"(?:visa |show )?(graf|chart|trend|diagram)")) return new(null, ViewMode.Chart);
        if (Is(@"(?:visa |show )?(mätare|gauge)")) return new(null, ViewMode.Gauge);
        if (Is(@"(?:visa |show )?(värde|siffra|number)")) return new(null, ViewMode.Value);
        if (Is(@"ändras|förändras|changes")) return new(new(Signal.Change), null);
        if (Is(@"texten ändras|text changes")) return new(new(Signal.Text), null);
        if (Is(@"(?:blir |turns )?(grön[at]?|green)")) return new(new(Signal.Green), null);
        if (Is(@"(?:blir |turns )?(röd|rött|red)")) return new(new(Signal.Red), null);
        if (Is(@"(?:blir |turns )?(blå|blått|blue)")) return new(new(Signal.Blue), null);

        var text = Regex.Match(s, prefix + @"(?:texten |text )?(?:innehåller|contains) (.+)$");
        if (text.Success) return new(new(Signal.Contains, Pattern: text.Groups[1].Value), null);
        var limit = Regex.Match(s, prefix +
            @"(?:(?:är|går|blir|is) )?(över|under|above|below|>|<|större än|mindre än|överstiger|understiger)\s*([-+]?\d+(?:[.,]\d+)?)\s*(?:%|kr|ms|s)?$");
        if (limit.Success && Numbers.Extract(limit.Groups[2].Value) is double n)
            return new(new(limit.Groups[1].Value is "under" or "below" or "<" or "mindre än" or "understiger"
                ? Signal.Below : Signal.Above, n), null);
        var delta = Regex.Match(s, prefix +
            @"(ökar|går upp|minskar|går ner|rises|falls) (?:med )?(?:mer än )?(\d+(?:[.,]\d+)?)\s*(?:%|procent|percent) (?:inom|på|in) (\d{1,2}) (?:minuter|minut|min|minutes|minute)$");
        if (delta.Success && Numbers.Extract(delta.Groups[2].Value) is double p &&
            int.Parse(delta.Groups[3].Value) is int minutes and >= 1 and <= 60)
            return new(new(delta.Groups[1].Value is "ökar" or "går upp" or "rises" ? Signal.Rise : Signal.Fall,
                p, minutes), null);
        return null;
    }
}

public sealed class MonitorState
{
    private readonly Queue<Reading> samples = new();
    public IEnumerable<Reading> History => samples;
    public Reading? Current { get; private set; }
    private DateTimeOffset lastAlert;
    private bool matched;

    public void Invalidate()
    {
        Current = null;
        matched = false;
    }

    public void Clear()
    {
        samples.Clear();
        Invalidate();
        lastAlert = default;
    }

    public bool Update(Snip snip, Reading next)
    {
        var rule = snip.Rule;
        var hit = rule?.Matches(next, Current, samples) == true;
        var alert = hit && (!matched || rule!.Signal is Signal.Change or Signal.Text)
            && next.Time - lastAlert >= TimeSpan.FromSeconds(10);
        if (alert) lastAlert = next.Time;
        matched = hit;
        Current = next;
        if (snip.Track)
        {
            samples.Enqueue(next);
            while (samples.Count > 4000 || samples.Peek().Time < next.Time.AddHours(-1))
                samples.Dequeue();
        }
        else samples.Clear();
        return alert;
    }
}

// Derived nodes are immutable links to existing nodes. Validate persisted graphs before opening them.
public static class Graph
{
    public static List<Snip> Order(IEnumerable<Snip> items)
    {
        var byId = items.ToDictionary(n => n.Id);
        List<Snip> sorted = [];
        HashSet<Guid> visiting = [], done = [];
        void Visit(Guid id)
        {
            if (done.Contains(id)) return;
            if (!visiting.Add(id) || !byId.TryGetValue(id, out var item))
                throw new InvalidDataException("Cykel eller saknad datakälla.");
            if (item.Link is Link link)
            {
                Visit(link.Left);
                Visit(link.Right);
            }
            sorted.Add(item);
            done.Add(id);
        }
        foreach (var id in byId.Keys) Visit(id);
        return sorted;
    }
}
