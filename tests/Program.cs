using System.Text.Json;
using Symbiote;

// Local stand-in for both CLI protocols. No external accounts or network access.
if (args.Length != 0 && args[0] is "exec" or "-p")
{
    Console.InputEncoding = Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    var prompt = (await Console.In.ReadToEndAsync()).Trim();
    if (prompt == "timeout") await Task.Delay(TimeSpan.FromSeconds(15));
    if (prompt == "oversized") Console.Write(new string('x', 100005));
    if (prompt == "fail") { Environment.ExitCode = 4; return; }
    Console.Error.WriteLine("excluded diagnostic");
    Console.Write($"{args[0]}|{Directory.GetFileSystemEntries(Environment.CurrentDirectory).Length}|{prompt}");
    return;
}

var count = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception("FAIL: " + description);
    Console.WriteLine("OK  " + description);
    count++;
}

Check(Numbers.Extract("−1 284,50 kr") == -1284.5, "Swedish amount");
Check(Numbers.Extract("+1,284.50") == 1284.5, "US amount");
Check(Numbers.Extract("1.234.567") == 1234567, "Grouped digits");
Check(Numbers.Extract("72,5 %") == 72.5, "Percentage");
Check(Numbers.Extract("saknas") == null, "Missing value");
Check(new RegionSpec(.5, .25, .6, .25).Pixels(400, 200) == (200, 50, 200, 50), "Clipped scaled crop");
Check(new RegionSpec(1, 1, 0, 0).Pixels(5, 5) == (4, 4, 1, 1), "Crop stays in bounds");
var a = new Snip();
var b = new Snip();
var c = new Snip { Link = new(a.Id, Operation.Subtract, b.Id) };
var d = new Snip { Link = new(c.Id, Operation.Percent, b.Id) };
Check(Graph.Order([d, b, c, a]).SequenceEqual([a, b, c, d]), "Order chained calculations");
Check(c.Link.Calculate(8, 3) == 5 && d.Link.Calculate(3, 5) == 60, "Difference and percentage");
Check(d.Link.Calculate(3, 0) == null && c.Link.Calculate(3, null) == null, "Missing input propagation");
Check((d.Link with { Op = Operation.Multiply }).Calculate(double.MaxValue, 2) == null, "Overflow guard");
a.Link = new(c.Id, Operation.Add, b.Id);
try { Graph.Order([a, b, c]); throw new Exception("Cycle accepted"); }
catch (InvalidDataException) { Check(true, "Cycle rejected"); }
a.Link = null;
Check(Instruction.Parse("Säg till när den här blir grön.")?.Rule?.Signal == Signal.Green, "Swedish color rule");
Check(Instruction.Parse("visa graf")?.View == ViewMode.Chart, "Chart intent");
Check(Instruction.Parse("under -2,5")?.Rule == new Rule(Signal.Below, -2.5), "Negative threshold");
Check(Instruction.Parse("above 80 and under 90") == null, "Reject unknown compound intent");
var now = DateTimeOffset.UtcNow;
Reading At(int seconds, double n) => Reading.Numeric(now.AddSeconds(seconds), n);
var state = new MonitorState();
a.Rule = Instruction.Parse("Meddela mig om värdet går över 80")?.Rule;
Check(!state.Update(a, At(0, 80)) && state.Update(a, At(1, 81)), "Strict threshold crossing");
Check(!state.Update(a, At(12, 90)), "No alert while high");
Check(!state.Update(a, At(13, 30)) && state.Update(a, At(15, 99)), "Rearm after crossing");
state.Clear();
a.Rule = Instruction.Parse("Om värdet går upp med mer än 15 procent inom 5 minuter")?.Rule;
Check(!state.Update(a, At(0, 100)) && state.Update(a, At(250, 116)), "Moving window rise");
Check(!state.Update(a, At(600, 160)), "Expired baseline");
var color = new Reading(now, null, "Done", 0x00ff00);
Check(new Rule(Signal.Green).Matches(color, null, []) && !new Rule(Signal.Red).Matches(color, null, []), "Color classification");
Check(Instruction.Parse("text contains done")?.Rule?.Matches(color, null, []) == true, "Text match");
a.Rule = null;
for (var i = 601; i < 6000; i++) state.Update(a, At(i, i));
Check(state.History.Count() == 3601, "Bounded history");
a.Track = false;
state.Update(a, At(6001, 1));
Check(!state.History.Any(), "History disabled");
Check(await Bridge.Reply("""{"jsonrpc":"2.0","method":"notifications/initialized"}""") == null, "MCP notification");
var list = await Bridge.Reply("""{"jsonrpc":"2.0","method":"tools/list","id":3}""");
Check(JsonDocument.Parse(list!).RootElement.GetProperty("result").GetProperty("tools").GetArrayLength() == 5, "MCP tools");
Proposal? proposal = null;
object Execute(Request r) => Bridge.Execute(r, [(a, state)], p => proposal = p);
try { Execute(new("read_snip", b.Id, null)); throw new Exception("Private snippet leaked"); }
catch (InvalidOperationException) { Check(true, "Unshared data rejected"); }
Execute(new("propose_widget", a.Id, "chart"));
Check(proposal?.Instruction.View == ViewMode.Chart && a.View == ViewMode.Image, "Proposal requires approval");
var message = JsonSerializer.Serialize(new { method = "tools/call", id = 5, @params = new { name = "read_snip", arguments = new { id = a.Id } } });
var reply = await Bridge.Reply(message, r => Task.FromResult(JsonSerializer.Serialize(new { result = Execute(r) })));
Check(reply!.Contains("current") && reply.Contains("\"isError\":false"), "MCP call end to end");
try { Execute(new("propose_widget", a.Id, "chart", "Test", b.Id, "add")); throw new Exception("Leaked second source"); }
catch (InvalidOperationException) { Check(true, "Unshared second source rejected"); }
Bridge.Execute(new("propose_widget", a.Id, "chart", "Cost", b.Id, "subtract"),
    [(a, state), (b, state)], p => proposal = p);
Check(proposal?.Formula == new Link(a.Id, Operation.Subtract, b.Id) && proposal.Name == "Cost", "Agent widget formula");
var transform = Transform.Learn("ABC-150", "id=150&limit=5");
Check(transform?.Apply("ABC-342") == "id=342&limit=5", "Reflex learned numeric expression");
Check(transform?.Apply("Missing") == null && Transform.Learn("A", "ABBBA") == null, "Reflex rejects ambiguous examples");
Check(Transform.Learn("abc", "ID: ABC")?.Apply("abd") == "ID: ABD", "Reflex case and prefix");
var customers = Sheet.Paste("Kunder", "OrgNr\tKund\n001\tA\n002\tB");
customers.Ingest([new(["OrgNr", "Kund"], 0, .1), new(["002", "B"], .3, .1), new(["003", "C"], .6, .1)]);
Check(customers.Rows.Count == 3 && customers.Duplicates == 1, "Stitch deduplicates overlap and header");
Check(customers.Follow("002")?.Top == .3 && customers.Follow("001") == null, "Follow Me visible only");
customers.Ingest([new(["003", "D"], 0, .1), new(["003", "D"], .3, .1)]);
Check(customers.Review.Contains("003") && customers.Follow("003") == null, "Ambiguous position blocked");
customers.Correct("003", 1, "E");
Check(customers.Rows["003"][1] == "E" && customers.Review.Count == 0, "Stitch manual correction");
var bills = Sheet.Paste("Fakturor", "OrgNr\tKronor\n003\t500\n001\t720");
Dictionary<string, GridData> db = new() { [customers.Name] = customers.Snapshot(), [bills.Name] = bills.Snapshot() };
var resultSet = VisualSql.Run(db, VisualSql.Join(customers, bills, 1, false));
Check(resultSet.Lookup()["001"] == "720" && resultSet.Lookup()["002"] == "", "Ghost lookup by ID");
Check(VisualSql.Run(db, VisualSql.Join(customers, bills, 1, true)).Rows.Single()[0] == "002", "Missing customers SQL");
Check(VisualSql.Run(db, "SELECT SUM(Kronor) FROM Fakturor").Rows[0][0] == "1220", "SQLite numeric aggregation");
foreach (var forbidden in new[] { "DROP TABLE Kunder", "SELECT 1; DELETE FROM Kunder", "SELECT load_extension('invalid')", "WITH t AS (SELECT 1) DELETE FROM Kunder" })
{
    try { VisualSql.Run(db, forbidden); throw new Exception("Unexpected SQL success"); }
    catch (Exception e) when (e is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException) { Check(true, "Read-only SQL " + forbidden[..5]); }
}
var temp = Directory.CreateTempSubdirectory();
try
{
    foreach (var ext in new[] { "csv", "xml", "sqlite", "json" })
    {
        var path = Path.Combine(temp.FullName, "output." + ext);
        VisualSql.Export(path, resultSet);
        Check(new FileInfo(path).Length > 12, "Export " + ext);
    }
}
finally { temp.Delete(true); }
var history = Enumerable.Range(0, 100).Select(i => At(i, 100 + i)).ToArray();
var predicted = Insights.Predict(history, 259);
Check(predicted != null && Math.Abs(predicted.SlopePerMinute - 60) < .001 && Math.Abs(predicted.MinutesToTarget!.Value - 1) < .01, "Linear forecast");
Check(Insights.Predict(history.Append(At(101, 1000)))?.Unusual == true, "Anomaly baseline excludes current sample");
var rng = new Random(118);
var noise = Enumerable.Range(0, 110).Select(i => At(i, rng.NextDouble())).ToArray();
var delayed = noise.Select((r, i) => At(i + 7, -r.Number!.Value)).ToArray();
Check(Insights.Compare(noise, delayed) is { LagSeconds: 7, Pairs: 110, Correlation: < -.99 }, "Lagged negative association");
Check(Insights.Compare(history.Take(3), history) == null, "No association on insufficient samples");
Check(Package.Select([b, a, c, d], [c.Id]).Count == 3, "Distill includes transitive sources only");
EmergenceChecks.Run(Check);
await EmergenceChecks.Client(Check);
await ReleaseChecks.Run(Check);
Console.WriteLine($"{count} checks passed");
