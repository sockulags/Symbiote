using System.Net.Http;
using System.Net;
using System.Net.Http.Headers;

namespace Symbiote;

internal sealed partial class Host
{
    static async Task TestRelease(Host host, Tile a, Tile b, Tile c, string dir, string log)
    {
        void Tested(bool passed, string name)
        {
            if (!passed) throw new Exception(name + " failed");
            File.AppendAllText(log, name + " OK\n");
        }
        static IEnumerable<Control> Descendants(Control form)
        {
            foreach (Control child in form.Controls)
            {
                yield return child;
                foreach (var c in Descendants(child)) yield return c;
            }
        }
        void Snapshot(Form form, string name)
        {
            using var picture = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(picture, new Rectangle(Point.Empty, form.Size));
            picture.Save(name, System.Drawing.Imaging.ImageFormat.Png);
        }
        using (var bench = new Workbench(host))
        {
            bench.Show();
            await Task.Delay(50);
            Snapshot(bench, "welcome.png");
            bench.RefreshList(c);
            await Task.Delay(150);
            Tested(bench.Current == c && bench.VisibleTools == 3, "Live studio selection");
            Snapshot(bench, "studio.png");
            bench.Navigate(1);
            Tested(bench.VisibleTools == 13, "Tool library");
            var star = Descendants(bench).OfType<Button>().Single(b => b.AccessibleName == "Växla favorit för Ghost Windows");
            star.PerformClick();
            Tested(star.Visible && star.Parent!.ClientRectangle.Contains(star.Bounds), "Favorite button inside tool card");
            Snapshot(bench, "library.png");
            bench.SearchFor("evoluTion");
            Tested(bench.VisibleTools == 1, "Swedish tool search");
            bench.SearchFor("nonexistent tool");
            Tested(bench.VisibleTools == 0, "Empty results");
            bench.Navigate(2);
            Tested(bench.VisibleTools == 1, "Favorites filter");
            bench.Size = new(850, 560);
            bench.Home();
            await Task.Delay(100);
            var monitor = Descendants(bench).OfType<MonitorPanel>().Single();
            Tested(monitor.Controls.Count == 4 && monitor.Controls.Cast<Control>().All(b => b.Visible && monitor.ClientRectangle.Contains(b.Bounds)), "Compact monitor actions");
            Snapshot(bench, "compact.png");
            bench.Close();
        }
        using (var again = new Workbench(host))
        {
            again.RefreshList(b);
            again.Navigate(2);
            Tested(again.VisibleTools == 1 && again.Current == b, "Restored favorites and selection");
            again.Favorite("Ghost Windows");
            Tested(again.VisibleTools == 0, "Unstar last item");
        }
        using (var sim = new Simulator(host.All, c)) { sim.Show(); sim.Close(); }
        using (var cases = new CaseFile(host.All, c)) { cases.Show(); cases.Close(); }
        using (var memory = new Memory(host, a)) { memory.Show(); memory.Close(); }
        using (var dna = new Dna(host, c)) { dna.Show(); dna.Close(); }
        using (var panel = new Sharing(host, a, false)) { panel.Show(); panel.Close(); }
        using (var panel = new Sharing(host, a, true)) { panel.Show(); panel.Close(); }
        Tested(true, "Studio, What If, Forensics, Memory, DNA and sharing dialogs");
        using (var pet = new Creature(a, 1000, false))
        {
            pet.Show(); await Task.Delay(420);
            Snapshot(pet, "pet.png");
            pet.Close();
        }
        Tested(Creature.React(null, false, false, false) == Mood.Faint && Creature.React(new(DateTimeOffset.Now, null, "failed"), false, false, false) == Mood.Panic, "Pet state transitions");
        var profile = new GhostProfile(Guid.NewGuid(), "Driftcentral", [a.Node.Id, b.Node.Id, c.Node.Id], 0);
        host.UpdateBoard(profile);
        using (var board = new GhostWindow(host, profile))
        {
            board.Show(); await Task.Delay(100);
            Tested(board.VisibleCards == 3, "Ghost composite renders all sources");
            board.Search("Differens");
            Tested(board.VisibleCards == 1, "Ghost live search");
            board.Search("missing-fixture");
            Tested(board.VisibleCards == 0, "Ghost filter clears stale cards");
            board.Search("");
            await Task.Delay(120);
            var x = Plot.Values(a);
            var y = Plot.Values(b);
            var difference = Plot.Values(c);
            var rect = new RectangleF(0, 0, 400, 100);
            int point = Plot.Hit(x, rect, new(240, 50));
            var time = x[point].Time;
            var yi = Plot.Match(y, time);
            var di = Plot.Match(difference, time);
            Tested(yi >= 0 && di >= 0 && difference[di].Number == x[point].Number - y[yi].Number &&
                Plot.Match(y, time.AddTicks(1)) == -1 && Plot.Hit(x, rect, new(-1, 10)) == -1, "Ghost timestamp alignment and missing observations");
            board.Inspect(time);
            Snapshot(board, "ghost.png");
            board.Inspect(null);
            board.Close();
        }
        var shortcut = Path.Combine(dir, "test.lnk");
        GhostShortcut.Save(profile, shortcut);
        Tested(File.Exists(shortcut) && new FileInfo(shortcut).Length > 70, "Windows Shell Link in temp folder");
        using (var request = EventWaitHandle.OpenExisting(EventName(profile.Id)))
        {
            request.Set(); host.PumpGhosts();
            var launched = Application.OpenForms.OfType<GhostWindow>().Single();
            Tested(launched.VisibleCards == 3, "Ghost activation in running app");
            launched.Close();
        }
        using (var council = new CouncilWindow(host, a))
        {
            council.Show();
            Tested(council.Prompt().Contains("S1") && !council.Prompt().Contains(a.Node.Name), "Council sensor aliases");
            Snapshot(council, "council.png");
            Button Tab(string name) => Descendants(council).OfType<Button>().Single(b => b.AccessibleName == name);
            var answer = Descendants(council).OfType<TextBox>().Single(b => b.AccessibleName == "Svar");
            answer.Text = "Prov från Codex";
            Tab("Antigravity").PerformClick();
            Tested(answer.TextLength == 0 && !Tab("Kör med klient…").Enabled, "Council manual client tab");
            Tab("Codex").PerformClick();
            Tested(answer.Text == "Prov från Codex" && Tab("Jämför svar").Enabled, "Council answer retained across tabs");
            council.Close();
        }
        var codex = LocalClient.Configure(0, "codex.exe", dir);
        var claude = LocalClient.Configure(1, "claude.exe", dir);
        Tested(!codex.UseShellExecute && codex.RedirectStandardInput && codex.ArgumentList.Contains("read-only") &&
            !claude.UseShellExecute && claude.ArgumentList.Contains("--strict-mcp-config"), "Council CLI argument policy");
        using (var evolution = new EvolutionWindow(host, c))
        {
            evolution.Show();
            evolution.Demo();
            for (int i = 0; i < 80 && evolution.Result == null; i++) await Task.Delay(75);
            Tested(evolution.Result is { Recommended: true, Winner.Formula.Pair.Op: Operation.Subtract } &&
                host.tiles.Count == 6 && host.All.Skip(3).All(t => t.Node.Rule == null), "Evolution demo learns delayed difference without applying it");
            await Task.Delay(100);
            Snapshot(evolution, "evolution.png");
            var trio = host.All.Skip(3).ToArray();
            using var watching = new Creature(trio[2], 1000, false, host, [trio[0], trio[1]]);
            watching.Show();
            watching.Observe();
            Tested(watching.FocusNote != null && host.Bulletin?.Id == trio[2].Node.Id, "Evolution report available to pet");
            watching.Close();
            var candidate = evolution.Result!.Winner;
            var additions = candidate.Formula.Build(candidate.Rule);
            host.ImportRecipe(additions.ToList());
            host.Sample();
            await Task.Delay(200);
            var proposed = host.tiles[additions.Last().Id];
            Tested(proposed.State.Current?.Number != null && !proposed.Shared && proposed.Node.Rule == candidate.Rule, "Approved formula evaluates on live graph");
            host.Remove(proposed);
            foreach (var t in trio) host.Remove(t);
            evolution.Close();
        }
        var region = new RegionSpec(.25, .25, .5, .5);
        Tested(Layer.Position(region, new(200, 100, 800, 400)) == new Rectangle(400, 200, 400, 200) &&
            Layer.Position(region, new(-800, 0, 400, 200)) == new Rectangle(-700, 50, 200, 100), "Portal follows moved and resized window coordinates");
        using (var portal = new Layer(PaintMode.Portal, new("fixture", "target", region), 0, a, "", ""))
        using (var preview = new Bitmap(240, 120))
        {
            portal.Size = preview.Size;
            portal.DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
            Tested(preview.GetPixel(1, 1).ToArgb() == Design.Mint.ToArgb(), "Portal bitmap rendering");
        }
        var path = Path.Combine(dir, "recipe.png");
        File.WriteAllBytes(path, Recipe.Create([a.Node, b.Node, c.Node]).Png());
        var recipe = Dna.ReadPng(path);
        Tested(recipe.Items.Length == 3 && recipe.Items[2].Op == Operation.Subtract, "PNG recipe roundtrip");
        var api = host.local;
        api.Server = await SensorServer.Start(0);
        api.Server.Share("demo", "%");
        api.Names.Add(a.Node.Id, "demo");
        api.Update(a);
        using var http = new HttpClient { BaseAddress = new Uri(api.Server.Url) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", api.Server.Secret);
        Tested((await http.GetStringAsync("/api/sensors")).Contains("demo") &&
            (await http.GetStringAsync("/swagger/index.html")).Contains("swagger", StringComparison.OrdinalIgnoreCase), "Single-file API and Swagger");
        var channel = host.hive;
        channel.Server = await SensorServer.Start(0, IPAddress.Loopback);
        channel.Server.Share("demo", "%");
        channel.Names.Add(a.Node.Id, "demo");
        channel.Update(a);
        using var reader = new Receiver(channel.Server.Invite("demo"));
        Tested((await reader.Read())?.Value != null, "Windows loopback TLS");
        host.Unpublish(a);
        Tested(await reader.Read() == null && await http.GetStringAsync("/api/sensors") == "[]", "Both channels revoked");
        await api.Stop();
        await channel.Stop();
    }
}
