using Symbiote;

internal static class EmergenceChecks
{
    internal static void Run(Action<bool, string> check)
    {
        void Throws<T>(Action action, string test) where T : Exception
        {
            try { action(); throw new Exception("Expected error: " + test); }
            catch (T) { check(true, test); }
        }
        var x = new Snip { Name = "x" }; var y = new Snip { Name = "y" }; var z = new Snip { Name = "z" };
        Reading At(int i, double v) => Reading.Numeric(DateTimeOffset.UnixEpoch.AddSeconds(i), v);
        Reading[] Log(int channel) => Enumerable.Range(0, 360).Select(i => At(i, Demonstration.Value(channel, i))).ToArray();
        Series a = Series.Read(x, Log(3)), b = Series.Read(y, Log(4)), goal = Series.Read(z, Log(5));
        var demo = Evolution.Search(goal, 20, 6, [a, b]);
        check(demo.Recommended && demo.Winner.Validation.Balanced > .98 && demo.Winner.Formula.Pair?.Op == Operation.Subtract,
            "Discovery recovers a delayed difference without prior knowledge");
        check(demo.Split == 240 && demo.Winner.Training.Count == 234 && demo.Winner.Validation.Count == 114,
            "Chronological holdout purges overlapping forecast windows");
        check(demo.Tested > 100 && demo.Formulas == 10, "Search counts real thresholds and expressions");
        var flipped = goal with { Values = goal.Values.ToDictionary(x => x.Key, x => x.Key < demo.Split ? x.Value : 40 - x.Value) };
        var degraded = Evolution.Search(flipped, 20, 6, [a, b]);
        check(!degraded.Recommended && degraded.Winner.Formula == demo.Winner.Formula && degraded.Winner.Rule == demo.Winner.Rule &&
            degraded.Winner.Training == demo.Winner.Training, "Inverting holdout rejects winner without refitting it");
        var sparse = a with { Values = a.Values.Where(x => x.Key != 44).ToDictionary() };
        check(Evolution.Search(goal, 20, 6, [sparse, b]).Winner.Training.Count == 233, "No interpolation over gaps");
        check(Series.Read(x, [At(1, double.NaN), At(2, 1), new(DateTimeOffset.UnixEpoch.AddSeconds(2), null, "gone")]).Values.Count == 0,
            "Missing or non-finite values excluded");
        Throws<InvalidOperationException>(() => Evolution.Search(goal, 999, 6, [a]), "Single class rejected");
        Throws<ArgumentException>(() => Evolution.Search(goal, 20, 6, [goal]), "Target input rejected");
        Throws<ArgumentException>(() => Evolution.Search(goal, 20, 6, [a, a]), "Duplicate input rejected");
        Throws<InvalidOperationException>(() => Evolution.Search(goal, 20, 599, [a]), "Insufficient common history rejected");
        Throws<OperationCanceledException>(() => Evolution.Search(goal, 20, 6, [a], new CancellationToken(true)), "Local search can be cancelled");
        var q = new Snip();
        var c = Series.Read(q, Log(2));
        var complex = goal with { Values = Enumerable.Range(6, 354).ToDictionary(i => (long)i, i => a.Values[i - 6] - b.Values[i - 6] + c.Values[i - 6]) };
        var evolved = Evolution.Search(complex, 60, 6, [a, b, c]);
        check(evolved.Winner.Formula.Depth == 2 && evolved.Winner.Validation.Balanced > .97, "Second generation learns a three-source expression");
        var nodes = evolved.Winner.Formula.Build(evolved.Winner.Rule);
        check(nodes.Length == 2 && nodes[1].Link?.Left == nodes[0].Id && nodes[0].Rule == null && !nodes[1].Sound &&
            nodes[1].Rule == evolved.Winner.Rule && Graph.Order([x, y, q, .. nodes]).Count == 5 && x.Rule == null, "Proposed graph is detached and only the output carries a rule");
        var alias = new Formula(x.Id).Build(new(Signal.Above, 7)).Single();
        check(alias.Link!.Calculate(13, 13) == 13 && !alias.CopyOnAlert, "A one-input proposal preserves the source");
        var frozen = Enumerable.Range(0, 45).Select(i => At(i, Math.Min(31, i))).ToArray();
        check(Observer.Inspect(x.Id, frozen).Any(i => i.Kind == "Stillastående"), "Flatline with previously varying values");
        var gap = frozen.Select((r, i) => i <= 37 ? r : r with { Time = r.Time.AddHours(2) }).ToArray();
        check(!Observer.Inspect(x.Id, gap).Any(i => i.Kind == "Stillastående"), "No flatline across a sleep gap");
        check(Observer.Connection(x.Id, frozen, y.Id, frozen)?.Partner == y.Id, "Bläck links synchronized signals");
        var weak = new Notice(x.Id, "Avvikelse", "weak", 3);
        check(Observer.Together([weak, weak]) == null && Observer.Together([weak, weak with { Id = y.Id }])?.Weight == 7, "Weak signals must be distinct");
        var observer = new Observer();
        observer.Rate(weak, false); observer.Rate(weak, false);
        check(observer.Prioritize([weak]) == null && observer.Prioritize([weak with { Weight = 9 }]) != null, "Feedback never silences alarms");
        observer.Forget();
        check(observer.Prioritize([weak]) == weak, "Forget local feedback");
        Evidence[] facts = [new("private-name", [new(DateTimeOffset.UnixEpoch, 72.5, "private-text")],
            [new(DateTimeOffset.UnixEpoch, x.Id, "private", "private", "secret")])];
        var redacted = Council.Brief(facts, false);
        check(!redacted.Contains("private") && !redacted.Contains("secret") && redacted.Contains("72.5") && redacted.Contains("S1"), "Council excludes names and OCR by default");
        check(Council.Brief(facts, true).Contains("private-text") && !Council.Brief(facts, true).Contains("secret"), "Text opt-in does not include alarm content");
        check(Enumerable.Range(0, 3).Select(i => Council.Ask(i, "why", redacted)).Distinct().Count() == 3, "Three independent role prompts");
        var report = Council.Summarize(["Kategori: data\nHypotes: A\nTest: B", "Kategori: DATA\r\nMotbevis: C", ""]);
        check(report.Contains("2 × data") && report.Contains("Codex   /   B") && report.Contains("Claude Code   /   C") && report.Contains("2 av 3"), "Compare independent responses, preserving disagreements");
        check(Council.Summarize(["plain", "", ""]).Contains("utan kategori"), "No manufactured consensus from missing fields");
    }
}
