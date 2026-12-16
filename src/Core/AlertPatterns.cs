namespace Symbiote;

public record AlarmHistory(string Name, long[] Seconds);

public static class AlertPatterns
{
    // Match alert episodes one to one so that bursts cannot inflate the overlap.
    static int Coincidences(long[] a, long[] b)
    {
        int i = 0, j = 0, matches = 0;
        while (i < a.Length && j < b.Length)
        {
            if (a[i] < b[j] - 2) i++;
            else if (a[i] > b[j] + 2) j++;
            else { i++; j++; matches++; }
        }
        return matches;
    }
    public static string[] Find(IEnumerable<AlarmHistory> sources)
    {
        var series = sources.Take(9).Select(s => s with { Seconds = s.Seconds.Distinct().Order().TakeLast(128).ToArray() }).ToArray();
        List<string> found = [];
        for (int i = 0; i < series.Length; i++)
        {
            var a = series[i].Seconds;
            if (a.Length < 5) continue;
            for (int j = 0; j < i; j++)
            {
                var b = series[j].Seconds;
                int hits = Coincidences(a, b);
                if (hits >= 5 && hits >= .9 * Math.Max(a.Length, b.Length))
                    found.Add($"{series[j].Name} och {series[i].Name} larmade inom två sekunder vid {hits} tillfällen ({b.Length} respektive {a.Length} larm). Kontrollera om reglerna överlappar.");
            }
            if (a.Length < 7) continue;
            var gaps = a.Skip(1).Zip(a, (x, y) => x - y).ToArray();
            var baseline = gaps[..^2].Order().ToArray();
            long period = baseline[baseline.Length / 2];
            bool Near(long s) => Math.Abs(s - period) <= Math.Max(2, period * .1);
            if (period >= 15 && baseline.Count(Near) >= .85 * baseline.Length && gaps.TakeLast(2).All(Near))
                found.Add($"{series[i].Name} har ett återkommande intervall på cirka {period} s. De två senaste intervallen var {gaps[^2]} och {gaps[^1]} s.");
        }
        return found.ToArray();
    }
}
