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
        void Snapshot(Form form, string name)
        {
            using var picture = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(picture, new Rectangle(Point.Empty, form.Size));
            picture.Save(name, System.Drawing.Imaging.ImageFormat.Png);
        }
        using (var bench = new Workbench(host))
        {
            bench.RefreshList(c); bench.Show();
            await Task.Delay(150);
            Snapshot(bench, "studio.png");
            bench.Close();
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
