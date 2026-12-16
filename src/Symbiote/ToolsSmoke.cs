namespace Symbiote;

internal sealed partial class Host
{
    internal static int CheckPackage(List<Snip> list)
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            using var host = new Host(Path.Combine(dir.FullName, "test.json"));
            foreach (var n in list) host.Add(n);
            Application.DoEvents();
            int result = host.tiles.Count == list.Count ? 0 : 1;
            host.Quit(false);
            return result;
        }
        finally { dir.Delete(true); }
    }

    static async Task TestTools(Host host, Tile a, Tile b, Tile c, string dir, string log)
    {
        void Tested(bool passed, string name)
        {
            if (!passed) throw new Exception(name + " failed");
            File.AppendAllText(log, name + " OK\n");
        }

        using var chart = new Bitmap(200, 100);
        using var g = Graphics.FromImage(chart);
        g.Clear(Color.Black);
        g.FillRectangle(Brushes.Lime, 0, 45, 120, 10);
        var bar = new Calibration(false, 0, 0, 0, .5, 1, .5, 0, 100, true, Color.Lime.ToArgb());
        Tested(Instruments.Measure(chart, bar) == 60, "Lab bar");
        using var dial = new Bitmap(200, 200);
        using (var gd = Graphics.FromImage(dial))
        using (var needle = new Pen(Color.Red, 6))
        {
            gd.Clear(Color.Black);
            gd.DrawLine(needle, 100, 100, 100, 14);
        }
        var scale = new Calibration(true, .5, .5, .05, .5, .95, .5, 0, 100, true, Color.Red.ToArgb());
        Tested(Instruments.Measure(dial, scale) is > 49 and < 51, "Lab dial");
        using (var inspect = new Inspect(host, new Bitmap(chart), new(0, 0, 200, 100), null))
        {
            inspect.Show();
            await Task.Delay(150);
            inspect.Close();
        }
        var diff = Difference.Compare(chart, dial, 0, 12, -1);
        diff.Image.Dispose();
        Tested(diff.Fraction > 0, "Freeze and X-Ray");
        var now = DateTimeOffset.Now;
        var rec = a.Recorder = new Recorder();
        rec.Push(chart, now.AddSeconds(-72), "expired");
        rec.Push(chart, now, "start");
        rec.Alert(now);
        rec.Push(dial, now.AddSeconds(1), "end");
        var gif = Path.Combine(dir, "clip.gif");
        Recorder.Gif(gif, rec.Snapshot(true));
        Tested(rec.Snapshot().Length == 2 && rec.Snapshot(true).Length == 2, "Black Box time window");
        using (var read = Image.FromFile(gif))
        {
            int count = read.GetFrameCount(System.Drawing.Imaging.FrameDimension.Time);
            Tested(count == 2, $"Black Box GIF ({count} frames)");
        }
        using (var replay = new Replay(a, [], false)) { replay.Show(); replay.Close(); }
        using (var trends = new Trends([a, b, c], a)) { trends.Show(); trends.Close(); }
        using (var reflex = new Reflex(a)) { reflex.Show(); reflex.Close(); }

        var doc = new Scan("", [new("001", .1, .1, .15, .1), new("Gamma", .6, .1, .15, .1), new("002", .1, .6, .15, .1), new("Vega", .6, .6, .15, .1)]);
        var rows = doc.Lines(doc.Suggest());
        Tested(rows.Length == 2 && rows[1].Cells[1] == "Vega", "Stitch OCR geometry");
        using (var lab = new DataLab())
        {
            lab.Show();
            lab.Example();
            for (int i = 0; i < 60 && !lab.ExampleReady; i++) await Task.Delay(100);
            Tested(lab.ExampleReady, "Visual SQL and Ghost lookup");
            await Task.Delay(750);
            using var picture = new Bitmap(lab.Width, lab.Height);
            lab.DrawToBitmap(picture, new Rectangle(Point.Empty, lab.Size));
            picture.Save("tables.png", System.Drawing.Imaging.ImageFormat.Png);
        }
        var bundle = Portable.Export(Path.Combine(dir, "Mini.exe"), Package.Select([a.Node, b.Node, c.Node], [c.Node.Id]));
        string exe = Path.Combine(bundle, "Mini.exe");
        var bindings = System.Text.Json.JsonSerializer.Deserialize<List<Snip>>(File.ReadAllText(exe + ".symbiote.json"))!;
        Tested(bindings.Count == 3 && File.Exists(exe) && bindings.All(n => !n.CopyOnAlert), "Distill package");
        using var app = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "--check-package") { UseShellExecute = false })!;
        await app.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        Tested(app.ExitCode == 0, "Distill executable startup");
    }
}
