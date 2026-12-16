namespace Symbiote;

// Immutable, numeric-only snapshot. A second with a missing reading never borrows a later value.
public sealed record Series(Guid Id, string Name, Dictionary<long, double> Values)
{
    public static Series Read(Snip node, IEnumerable<Reading> history)
    {
        var index = new Dictionary<long, double>();
        foreach (var r in history.TakeLast(4000))
        {
            long key = r.Time.ToUnixTimeSeconds();
            if (r.Number is double x && double.IsFinite(x)) index[key] = x;
            else index.Remove(key);
        }
        return new(node.Id, node.Name, index);
    }
}

public readonly record struct Score(int Hits, int Misses, int FalsePositives, int TrueNegatives)
{
    public int Count => Hits + Misses + FalsePositives + TrueNegatives;
    public bool Enough => Hits + Misses >= 5 && FalsePositives + TrueNegatives >= 5;
    public double Balanced => Enough ? .5 * (Hits / (double)(Hits + Misses) + TrueNegatives / (double)(TrueNegatives + FalsePositives)) : 0;
    public string Summary => $"{Hits}/{Hits + Misses} träffar   ·   {FalsePositives} falska positiva   ·   {Balanced:P0} balanserad träffsäkerhet";
}

public record Formula(Guid Start, Link? Pair = null, Link? Extension = null)
{
    public int Depth => Extension != null ? 2 : Pair != null ? 1 : 0;
    public Formula Append(Operation op, Guid id) => Pair == null
        ? this with { Pair = new(Start, op, id) }
        : this with { Extension = new(Guid.Empty, op, id) };

    public string Describe(Func<Guid, string> name)
    {
        string expression = name(Start);
        foreach (var link in new[] { Pair, Extension }.OfType<Link>())
        {
            var symbol = link.Op switch { Operation.Add => "+", Operation.Subtract => "−", Operation.Multiply => "×", _ => "÷" };
            expression = $"({expression} {symbol} {name(link.Right)})";
        }
        return expression;
    }
    public Snip[] Build(Rule rule)
    {
        Snip Make(Link link, string name, int offset) => new()
        {
            Link = link,
            Name = name,
            View = ViewMode.Chart,
            X = 100 + offset,
            Y = 140,
            Height = 210,
            Sound = false
        };
        var first = Make(Pair ?? new(Start, Operation.Identity, Start), "Evolution · signal", 0);
        Snip[] result = Extension == null ? [first] : [first, Make(Extension with { Left = first.Id }, "Evolution · signal", 358)];
        if (result.Length == 2) first.Name = "Evolution · delsteg";
        result[^1].Rule = rule;
        return result;
    }
}

public record Trial(Formula Formula, Rule Rule, Score Training, Score Validation);
public record Discovery(Trial Winner, int Tested, int Formulas, long Split, int Horizon)
{
    public bool Recommended => Winner.Training.Balanced >= .70 && Winner.Validation.Balanced >= .70;
}

public static class Evolution
{
    static readonly Operation[] Ops = [Operation.Add, Operation.Subtract, Operation.Multiply, Operation.Divide];
    record Candidate(Formula Formula, Rule Rule, Score Score)
    {
        public double Fitness => Score.Balanced - .015 * Formula.Depth;
    }
    public static Discovery Search(Series target, double limit, int seconds, Series[] inputs, CancellationToken token = default)
    {
        if (!double.IsFinite(limit) || seconds is < 1 or > 600 || inputs.Length is < 1 or > 8 ||
            inputs.Select(x => x.Id).Append(target.Id).Distinct().Count() != inputs.Length + 1)
            throw new ArgumentException("Välj ett separat mål, 1–8 olika ingångar och 1–600 sekunder.");
        token.ThrowIfCancellationRequested();
        var times = target.Values.Keys.Order().ToArray();
        if (times.Length < 60) throw new InvalidOperationException("Väntar på minst 60 numeriska mätningar i målet.");
        long split = times[times.Length * 2 / 3];
        // Freeze the winner before touching validation outcomes. Purge training labels across the split.
        var keys = times.Select(time => time - seconds).Where(k => inputs.All(x => x.Values.ContainsKey(k))).ToArray();
        long[] train = keys.Where(k => k + seconds < split).ToArray();
        long[] check = keys.Where(k => k >= split).ToArray();
        bool Event(long key) => target.Values[key + seconds] > limit;
        if (train.Length < 30 || check.Length < 15)
            throw new InvalidOperationException("För få gemensamma mätsekunder. Prova kortare försprång eller färre källor.");
        void CheckLabels(long[] keys)
        {
            int hits = keys.Count(Event);
            if (hits < 5 || hits > keys.Length - 5)
                throw new InvalidOperationException("Båda delarna behöver minst fem mätningar över gränsen och fem utanför.");
        }
        CheckLabels(train);
        var map = inputs.ToDictionary(s => s.Id);
        double? Value(Formula f, long k)
        {
            double? v = map[f.Start].Values[k];
            if (f.Pair is Link first) v = first.Calculate(v, map[first.Right].Values[k]);
            if (f.Extension is Link last) v = last.Calculate(v, map[last.Right].Values[k]);
            return v;
        }
        int tested = 0, formulas = 0;
        var candidates = new List<Candidate>();
        void Fit(Formula f)
        {
            token.ThrowIfCancellationRequested();
            formulas++;
            var samples = new (double Value, bool Hit)[train.Length];
            int positives = 0;
            for (int i = 0; i < train.Length; i++)
            {
                if (Value(f, train[i]) is not double v || !double.IsFinite(v)) return;
                bool hit = Event(train[i]);
                if (hit) positives++;
                samples[i] = (v, hit);
            }
            Array.Sort(samples, (x, y) => x.Value.CompareTo(y.Value));
            int belowHits = 0, belowFalse = 0;
            Candidate? best = null;
            void Test(Signal signal, double threshold, Score score)
            {
                tested++;
                if (best == null || score.Balanced > best.Score.Balanced)
                    best = new(f, new(signal, threshold), score);
            }
            for (int i = 0; i < samples.Length - 1; i++)
            {
                if (samples[i].Hit) belowHits++; else belowFalse++;
                double low = samples[i].Value, high = samples[i + 1].Value;
                if (low >= high) continue;
                double midpoint = low / 2 + high / 2;
                int aboveHits = positives - belowHits, aboveFalse = samples.Length - positives - belowFalse;
                Test(Signal.Above, midpoint < high ? midpoint : low, new(aboveHits, belowHits, aboveFalse, belowFalse));
                Test(Signal.Below, midpoint > low ? midpoint : high, new(belowHits, aboveHits, belowFalse, aboveFalse));
            }
            if (best != null) candidates.Add(best);
        }
        // Keep the best parents from each generation and mutate them by one supported graph operation.
        foreach (var input in inputs) Fit(new(input.Id));
        for (int depth = 0; depth < 2; depth++)
        {
            var parents = candidates.Where(c => c.Formula.Depth == depth).OrderByDescending(c => c.Fitness).Take(8).ToArray();
            foreach (var p in parents)
                foreach (var right in inputs.Where(x => x.Id != p.Formula.Start && x.Id != p.Formula.Pair?.Right))
                    foreach (var op in Ops) Fit(p.Formula.Append(op, right.Id));
        }
        var winner = candidates.MaxBy(c => c.Fitness) ?? throw new InvalidOperationException("Inga varierande, beräkningsbara ingångar.");
        CheckLabels(check);
        int tp = 0, tn = 0, fp = 0, fn = 0;
        foreach (long k in check)
        {
            if (Value(winner.Formula, k) is not double v)
                throw new InvalidOperationException("Vinnaren gav ogiltiga värden i kontrollen. Förslaget stoppas.");
            bool predicted = winner.Rule.Signal == Signal.Above ? v > winner.Rule.Threshold : v < winner.Rule.Threshold;
            if (predicted) { if (Event(k)) tp++; else fp++; }
            else if (Event(k)) fn++; else tn++;
        }
        return new(new(winner.Formula, winner.Rule, winner.Score, new(tp, fn, fp, tn)), tested, formulas, split, seconds);
    }
}

// Reproducible, simulated teaching case. The third channel follows the first two with a delay.
public static class Demonstration
{
    public static double Value(int channel, double t)
    {
        double X(double s) => Math.Round(64 + 17 * Math.Sin(.41 * s) + 10 * Math.Cos(.23 * s), 1);
        double Y(double s) => Math.Round(42 + 14 * Math.Cos(.55 * s) + 9 * Math.Sin(.18 * s), 1);
        return channel switch
        {
            1 => Math.Round(62 + Math.Sin(t / 4) * 24, 1),
            2 => Math.Round(38 + 12 * Math.Cos(t / 3), 1),
            3 => X(t),
            4 => Y(t),
            5 => Math.Round(X(t - 6) - Y(t - 6), 1),
            _ => throw new ArgumentOutOfRangeException(nameof(channel))
        };
    }
}
