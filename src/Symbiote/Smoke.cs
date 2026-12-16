using System.Text.Json;

namespace Symbiote;

internal sealed partial class Host
{
    // Use simulated sources and a disposable workspace. No user windows or saved data.
    internal static async Task TestWorkspace(string log)
    {
        var dir = Directory.CreateTempSubdirectory("Symbiote");
        var path = Path.Combine(dir.FullName, "test.json");
        using var host = new Host(path);
        try
        {
            host.Demo();
            var a = host.tiles.Values.First();
            var b = host.tiles.Values.Last();
            a.Shared = b.Shared = true;
            host.Serve();
            var rpc = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "tools/call",
                @params = new
                {
                    name = "propose_widget",
                    arguments = new { id = a.Node.Id, otherId = b.Node.Id, input = "chart", title = "Differens", operation = "subtract" }
                }
            });
            var result = await Bridge.Reply(rpc);
            if (!host.proposals.TryDequeue(out var pending) || host.tiles.Count != 2)
                throw new Exception("MCP proposal failed " + result);
            host.Accept(a, pending);
            var c = host.tiles.Values.Last();
            if (c.Shared) throw new Exception("Unexpected sharing");
            File.AppendAllText(log, "MCP pipe and widget approval OK\n");

            // Seed enough points to exercise chart drawing without waiting two minutes.
            var time = DateTimeOffset.Now;
            for (int i = 0; i < 80; i++)
            {
                double x = 62 + Math.Sin((i - 80) / 4d) * 24;
                double y = 38 + Math.Cos((i - 80) / 3d) * 12;
                a.State.Update(a.Node, Reading.Numeric(time.AddSeconds(i - 80), x));
                b.State.Update(b.Node, Reading.Numeric(time.AddSeconds(i - 80), y));
                c.State.Update(c.Node, Reading.Numeric(time.AddSeconds(i - 80), x - y));
            }
            await Task.Delay(1550);
            if (c.State.Current?.Time < time || c.State.Current?.Number is not double value ||
                value != a.State.Current?.Number - b.State.Current?.Number)
                throw new Exception("Live calculation failed");
            using var bitmap = new Bitmap(746, 478);
            using (var g = Graphics.FromImage(bitmap)) g.Clear(Color.FromArgb(8, 10, 15));
            a.DrawToBitmap(bitmap, new(22, 22, 340, 210));
            b.DrawToBitmap(bitmap, new(384, 22, 340, 210));
            c.DrawToBitmap(bitmap, new(203, 246, 340, 210));
            bitmap.Save("demo.png", System.Drawing.Imaging.ImageFormat.Png);
            await TestTools(host, a, b, c, dir.FullName, log);
            await TestRelease(host, a, b, c, dir.FullName, log);
            c.Shared = c.Node.CopyOnAlert = true;
            host.ResetSource(a);
            if (a.Shared || c.Shared || c.Node.CopyOnAlert || c.State.History.Any() || !b.Shared)
                throw new Exception("Stale sharing after a source change");
            File.AppendAllText(log, "Sharing reset OK\n");
            File.AppendAllText(log, "Demo rendering and live calculation OK\n");
        }
        finally { host.Quit(false); }
        using var restored = new Host(path);
        try
        {
            if (restored.Boards.Length != 1 || restored.Boards[0].Tiles.Length != 3 || !restored.Boards[0].Tiles.All(restored.tiles.ContainsKey))
                throw new Exception("Ghost restore failed");
            File.AppendAllText(log, "Ghost profile restore OK\n");
            if (restored.tiles.Count != 3 || restored.tiles.Values.Any(t => t.Shared) ||
                restored.tiles.Values.Last().Node.Link?.Op != Operation.Subtract)
                throw new Exception("Workspace restore failed");
            File.AppendAllText(log, "Workspace restore OK\n");
        }
        finally
        {
            restored.Quit(false);
            dir.Delete(true);
        }
    }
}
