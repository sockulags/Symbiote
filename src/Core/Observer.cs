namespace Symbiote;

public record Notice(Guid Id, string Kind, string Reason, int Weight, Guid? Partner = null);

// Personal feedback affects the creature only. It never suppresses a user's configured alerts.
public sealed class Observer
{
    readonly Dictionary<(Guid, string), int> weights = [];
    readonly Dictionary<(Guid, string), int> skipped = [];
    public void Rate(Notice item, bool useful)
    {
        skipped.Remove((item.Id, item.Kind));
        weights[(item.Id, item.Kind)] = Math.Clamp(Preference(item) + (useful ? 1 : -1), -3, 3);
    }
    public void Passed(Notice item)
    {
        if (item.Weight >= 7) return;
        var key = (item.Id, item.Kind);
        skipped[key] = skipped.GetValueOrDefault(key) + 1;
        if (skipped[key] >= 3 && Preference(item) >= 0) Rate(item, false);
    }
    public int Preference(Notice item) => weights.GetValueOrDefault((item.Id, item.Kind));
    public void Forget() { weights.Clear(); skipped.Clear(); }
    public Notice? Prioritize(IEnumerable<Notice> items) => items
        .Where(x => x.Weight >= 8 || Preference(x) > -2)
        .MaxBy(x => x.Weight + Preference(x));

    public static IEnumerable<Notice> Inspect(Guid id, Reading[] log)
    {
        if (log.Length < 13) yield break;
        // A missing series after sleep is not a continuous flat line.
        int streak = 1, record = 1;
        for (int i = 1; i < log.Length; i++)
        {
            double gap = (log[i].Time - log[i - 1].Time).TotalSeconds;
            if (gap > 0 && gap <= 3 && log[i].Text.Length > 0 && log[i].Text == log[i - 1].Text) streak++;
            else { record = Math.Max(record, streak); streak = 1; }
        }
        if (streak >= 10 && log.Length - streak >= 20 && streak > record * 2)
            yield return new(id, "Stillastående", $"Samma värde i {(log[^1].Time - log[^streak].Time).TotalSeconds:N0} s. Tidigare längsta följd var {record} mätningar.", 6);
        if (log[^1].Number != null && Insights.Predict(log) is { } p && Math.Abs(p.Deviation) >= 2)
            yield return new(id, "Avvikelse", $"Nu {log[^1].Number:G5}. Snitt {p.Mean:G5} på {p.Count} tidigare tal. Avvikelse {p.Deviation:+0.0;-0.0} σ.", p.Unusual ? 6 : 3);
    }
    public static Notice? Together(IEnumerable<Notice> notes)
    {
        var signals = notes.Where(n => n.Kind == "Avvikelse" && n.Weight == 3).DistinctBy(x => x.Id).Take(2).ToArray();
        return signals.Length == 2 ? new(signals[0].Id, "Samtidigt", "Två värden avviker samtidigt. " +
            string.Join(" ", signals.Select(n => n.Reason)), 7, signals[1].Id) : null;
    }
    public static Notice? Connection(Guid left, Reading[] a, Guid right, Reading[] b)
    {
        var r = Insights.Compare(a, b, 0);
        if (r == null || r.Pairs < 30 || Math.Abs(r.Correlation) < .85) return null;
        return new(left, "Samband", $"Korrelation {r.Correlation:F2} över {r.Pairs} samtidiga sekunder. Gemensam variation visar inte orsak.", 2, right);
    }
}
