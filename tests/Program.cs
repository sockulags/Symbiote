using System.Text.Json;
using Symbiote;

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
Console.WriteLine($"{count} checks passed");
