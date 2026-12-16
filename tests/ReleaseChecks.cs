using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Symbiote;

internal static class ReleaseChecks
{
    internal static async Task Run(Action<bool, string> check)
    {
        var now = DateTimeOffset.UtcNow;
        Snip a = new() { Name = "A", CopyOnAlert = true, Source = new("Excel", "Private title", new(0, 0, 1, 1)) };
        Snip b = new() { Name = "B", Rule = new(Signal.Above, 42) };
        Snip c = new() { Name = "C", Link = new(a.Id, Operation.Subtract, b.Id), View = ViewMode.Chart };
        var nodes = new[] { a, b, c };
        Dictionary<Guid, double?> reference = new() { [a.Id] = 100, [b.Id] = 11, [c.Id] = 89 };
        var sim = new Scenario(nodes, reference);
        check(sim.Evaluate(new Dictionary<Guid, double> { { a.Id, 133 } })[c.Id] == 122 && reference[a.Id] == 100, "Isolated what-if propagation");
        var answer = sim.Seek(c.Id, 139.25, new() { [a.Id] = new(0, 200), [b.Id] = new(11, 11) });
        check(Math.Abs(answer.Result - 139.25) < 1e-6 && answer.Inputs[b.Id] == 11, "Goal seek with locked input");
        check(sim.Seek(c.Id, 999, new() { [a.Id] = new(0, 120), [b.Id] = new(5, 11) }).Result == 115, "Unreachable goal respects bounds");
        var report = Investigation.Report(Investigation.Changes(a, [new(now, 23, "<script>alert(1)</script>"), new(now, 24, "next")]), now);
        check(!report.Contains("<script>") && report.Contains("next"), "Escaped incident evidence");
        var context = new ContextBook();
        check(context.Observe("PR-315", "PR") == null && context.Observe("pr-315", "PR") == "PR-315" && context.Observe("PR-316", "PR") == null, "Only switch on stable ID");
        var json = Recipe.Create(nodes).Json();
        check(!json.Contains("Private title") && !json.Contains("CopyOnAlert"), "No window metadata or clipboard actions in DNA");
        var recipe = Recipe.Parse(json);
        var map = recipe.Bind(new() { [0] = b.Id, [1] = a.Id });
        check(map.Count == 3 && map[2].Link!.Left == map[0].Id && map[0].Link!.Left == b.Id && !map[0].CopyOnAlert, "Recipe rebinds graph to local inputs");
        try { Recipe.Parse(json.Replace("\"Left\":0", "\"Left\":2")); throw new Exception("Cycle in recipe"); }
        catch (InvalidDataException) { check(true, "Reject cyclic recipe"); }
        var sampleDir = Directory.CreateTempSubdirectory();
        try
        {
            string sdk = Path.Combine(sampleDir.FullName, "SDK"); Clients.Generate(sdk);
            check(Directory.GetFiles(sdk).Length == 5, "Generate API schema and four SDKs");
        }
        finally { sampleDir.Delete(true); }
        await using (var local = await SensorServer.Start(0))
        {
            local.Share("order-count", "pcs");
            local.Publish("order-count", new(now, 23, "SECRET"));
            using var http = new HttpClient { BaseAddress = new Uri(local.Url) };
            check((await http.GetAsync("/api/sensors")).StatusCode == HttpStatusCode.Unauthorized, "API requires session key");
            var spec = await http.GetStringAsync("/openapi.json");
            check(JsonDocument.Parse(spec).RootElement.GetProperty("paths").EnumerateObject().Count() == 3, "OpenAPI schema");
            check((await http.GetStringAsync("/swagger/index.html")).Contains("swagger", StringComparison.OrdinalIgnoreCase), "Swagger UI loads");
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", local.Secret);
            string sample = await http.GetStringAsync("/api/sensors/order-count");
            check(sample.Contains("23") && !sample.Contains("SECRET"), "No raw text in API");
            check((await http.GetStringAsync("/metrics")).Contains("} 23"), "Prometheus output");
            http.DefaultRequestHeaders.Add("Origin", "https://other.invalid");
            check((await http.GetAsync("/metrics")).StatusCode == HttpStatusCode.Forbidden, "Browser origin blocked");
            http.DefaultRequestHeaders.Remove("Origin");
            using var ws = new ClientWebSocket();
            ws.Options.SetRequestHeader("Authorization", "Bearer " + local.Secret);
            using var cancel = new CancellationTokenSource(8000);
            await ws.ConnectAsync(new Uri(local.Url.Replace("http:", "ws:") + "/ws"), cancel.Token);
            async Task<string> Read()
            {
                var buffer = new byte[4096];
                var frame = await ws.ReceiveAsync(buffer, cancel.Token);
                return Encoding.UTF8.GetString(buffer, 0, frame.Count);
            }
            check((await Read()).Contains("order-count"), "Initial WebSocket snapshot");
            local.Publish("order-count", new(now.AddMinutes(-1), 23, ""));
            check((await Read()).Contains("stale"), "Stale values marked on stream");
            local.Revoke("order-count");
            check(await Read() == "[]", "Revocation on active stream");
            ws.Abort();
        }
        await using (var hive = await SensorServer.Start(0, IPAddress.Loopback))
        {
            hive.Share("load", "ms");
            hive.Share("other", "");
            hive.Publish("load", Reading.Numeric(DateTimeOffset.UtcNow, 42));
            var invite = Pairing.Parse(hive.Invite("load").Encode());
            using var peer = new Receiver(invite);
            check((await peer.Read())?.Value == 42, "Pinned TLS sensor transfer");
            using var wrong = new Receiver(invite with { Name = "other" });
            check(await wrong.Read() == null, "Hive token scoped to one sensor");
            using var untrusted = new Receiver(invite with { Certificate = new string('A', 64) });
            try { await untrusted.Read(); throw new Exception("Untrusted certificate"); }
            catch (HttpRequestException) { check(true, "Reject wrong certificate pin"); }
            hive.Revoke("load");
            check(await peer.Read() == null, "Remote revocation");
        }
    }
}
