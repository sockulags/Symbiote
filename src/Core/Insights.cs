namespace Symbiote;

public record Forecast(int Count, double Mean, double SlopePerMinute, double Deviation, double? MinutesToTarget)
{
    public bool Unusual => Math.Abs(Deviation) >= 3;
}

public record Association(int LagSeconds, int Pairs, double Correlation);

public static class Insights
{
    // Exclude the observation being scored from the baseline. Use real sample times.
    public static Forecast? Predict(IEnumerable<Reading> series, double? target = null)
    {
        var data = series.Where(x => x.Number.HasValue).TakeLast(181).ToArray();
        if (data.Length < 13) return null;
        var prior = data[..^1];
        var mean = prior.Average(r => r.Number!.Value);
        double Time(Reading r) => (r.Time - data[0].Time).TotalMinutes;
        var center = prior.Average(Time);
        var variance = prior.Sum(r => Math.Pow(r.Number!.Value - mean, 2)) / prior.Length;
        var spread = prior.Sum(r => Math.Pow(Time(r) - center, 2));
        if (spread <= 0) return null;
        var slope = prior.Sum(r => (Time(r) - center) * (r.Number!.Value - mean)) / spread;
        var current = data[^1].Number!.Value;
        var score = (current - mean) / Math.Max(1e-8, Math.Sqrt(variance));
        var eta = (target - current) / slope;
        return new(prior.Length, mean, slope, score, eta is > 0 and < 1440 ? eta : null);
    }

    // One point per wall-clock second. Do not interpolate across missing measurements.
    public static Association? Compare(IEnumerable<Reading> first, IEnumerable<Reading> second, int maxLag = 30)
    {
        static Dictionary<long, double> Index(IEnumerable<Reading> series) =>
            series.Where(r => r.Number.HasValue).TakeLast(600)
            .GroupBy(r => r.Time.ToUnixTimeSeconds()).ToDictionary(g => g.Key, g => g.Last().Number!.Value);
        var a = Index(first);
        var b = Index(second);
        Association? best = null;
        for (int lag = -maxLag; lag <= maxLag; lag++)
        {
            double xx = 0, yy = 0, xy = 0, mx = 0, my = 0;
            int n = 0;
            foreach (var (time, x) in a)
            {
                if (!b.TryGetValue(time + lag, out var y)) continue;
                n++;
                double dx = x - mx, dy = y - my;
                mx += dx / n;
                my += dy / n;
                xx += dx * (x - mx);
                yy += dy * (y - my);
                xy += dx * (y - my);
            }
            if (n < Math.Max(20, Math.Min(a.Count, b.Count) * .6) || xx <= 0 || yy <= 0) continue;
            var coefficient = xy / Math.Sqrt(xx * yy);
            if (!double.IsFinite(coefficient)) continue;
            if (best == null || Math.Abs(coefficient) > Math.Abs(best.Correlation) + 1e-8 ||
                Math.Abs(Math.Abs(coefficient) - Math.Abs(best.Correlation)) < 1e-8 && Math.Abs(lag) < Math.Abs(best.LagSeconds))
                best = new(lag, n, coefficient);
        }
        return best;
    }
}

public record Transform(string Prefix, string Mode, string Suffix)
{
    static string Convert(string mode, string s) => mode switch
    {
        "siffror" => string.Concat(s.Where(char.IsAsciiDigit)),
        "versaler" => s.ToUpperInvariant(),
        "gemener" => s.ToLowerInvariant(),
        _ => s
    };

    public static Transform? Learn(string example, string output)
    {
        if (example.Trim().Length == 0 || output.Length > 300) return null;
        foreach (var mode in new[] { "original", "versaler", "gemener", "siffror" })
        {
            var needle = Convert(mode, example.Trim());
            if (needle.Length == 0) continue;
            int i = output.IndexOf(needle, StringComparison.Ordinal);
            if (i >= 0 && i == output.LastIndexOf(needle, StringComparison.Ordinal))
                return new(output[..i], mode, output[(i + needle.Length)..]);
        }
        return null;
    }

    public string? Apply(string text)
    {
        var value = Convert(Mode, text.Trim());
        if (value.Length == 0 || value.Any(char.IsControl) || value.Length + Prefix.Length + Suffix.Length > 300)
            return null;
        return Prefix + value + Suffix;
    }
}

public record Calibration(bool Dial, double X, double Y, double StartX, double StartY,
    double EndX, double EndY, double Min, double Max, bool Clockwise, int Color)
{
    public static double Angle(double dx, double dy) => (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
    public double Span(double from, double to) => ((Clockwise ? to - from : from - to) + 360) % 360;
}

public static class Package
{
    public static List<Snip> Select(IEnumerable<Snip> workspace, IEnumerable<Guid> chosen)
    {
        var ordered = Graph.Order(workspace);
        var ids = chosen.ToHashSet();
        foreach (var n in ordered.AsEnumerable().Reverse())
            if (ids.Contains(n.Id) && n.Link is Link l)
            {
                ids.Add(l.Left);
                ids.Add(l.Right);
            }
        return ordered.Where(n => ids.Contains(n.Id)).ToList();
    }
}
