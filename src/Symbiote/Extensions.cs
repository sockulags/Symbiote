namespace Symbiote;

internal sealed partial class Host
{
    DataLab? data;
    readonly Dictionary<Tile, Reflex> reflexes = [];
    internal DataLab Tables()
    {
        if (data == null || data.IsDisposed) data = new DataLab();
        data.Show();
        data.WindowState = FormWindowState.Normal;
        data.Activate();
        return data;
    }

    internal void FromArea(Rectangle area)
    {
        var (source, hwnd) = Desktop.Select(area);
        Add(new Snip
        {
            Name = source.Process + " · " + (tiles.Count + 1),
            Source = source,
            X = area.X,
            Y = area.Bottom + 10,
            Width = Math.Clamp(area.Width, 300, 780),
            Height = Math.Clamp(area.Height + 70, 160, 540)
        }, hwnd);
    }

    internal void Calibrate(Tile t, Calibration? calibration)
    {
        ResetSource(t);
        t.Node.Sensor = calibration;
        t.Node.View = calibration == null ? ViewMode.Image : ViewMode.Value;
        if (calibration != null) t.Node.Ocr = false;
        Save();
    }

    void ForgetExtras(Tile t)
    {
        if (data is { IsDisposed: false }) data.Forget(t);
        if (reflexes.Remove(t, out var reflex)) reflex.Close();
        t.Recorder = null;
    }

    async void Freeze()
    {
        if (selecting) return;
        try
        {
            await Task.Delay(180);
            var bounds = Screen.FromPoint(Cursor.Position).Bounds;
            var bitmap = new Bitmap(bounds.Width, bounds.Height);
            using (var g = Graphics.FromImage(bitmap)) g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
            new Inspect(this, bitmap, bounds, null).Show();
        }
        catch (Exception ex) { Notify("Freeze", ex.Message); }
    }

    void Extras(Tile t)
    {
        if (t.IsDisposed) return;
        var m = Design.Menu();
        m.Closed += (_, _) => keys.BeginInvoke(m.Dispose);
        void Option(string label, Action action, bool check = false) => m.Add(label, () =>
        {
            try { if (!t.IsDisposed) action(); }
            catch (Exception e) { Notify("Symbiote", e.Message); }
        }, check);
        void Inspect(int mode)
        {
            if (t.Feed?.Image is not Bitmap bitmap) throw new InvalidOperationException("Väntar på bild.");
            new Inspect(this, (Bitmap)bitmap.Clone(), t.Feed.Area, t, mode).Show();
        }
        if (t.Feed != null)
        {
            Option("Freeze   ·   Inspektera utsnitt", () => Inspect(0));
            Option("Stitch   ·   Samla tabell", () => Inspect(2));
            Option("Lab   ·   Kalibrera mätare", () => Inspect(3));
            if (t.Node.Sensor != null) Option("Ta bort kalibrering", () => Calibrate(t, null));
            Option("Black Box   ·   Bildbuffert i RAM", () =>
            {
                if (t.Recorder != null) t.Recorder = null;
                else { t.Recorder = new Recorder(); if (t.Feed.Image is Bitmap first) t.Recorder.Push(first, DateTimeOffset.Now, t.State.Current?.Text ?? ""); Notify("Black Box", "Upp till 60 s sparas i minnet. Avmarkera för att kasta bufferten."); }
            }, t.Recorder != null);
            if (t.Recorder != null)
            {
                Option("Spela upp bildbuffert", () => new Replay(t, tiles.Values.Where(o => o != t && o.Recorder != null).ToArray(), false).Show());
                Option("Visa senaste larmklipp", () => new Replay(t, [], true).Show());
            }
        }
        Option("Visual SQL   ·   Tabeller och Ghost", () => Tables());
        Option("Reflex   ·   Lär en fältkoppling", () =>
        {
            if (!reflexes.TryGetValue(t, out var r) || r.IsDisposed) reflexes[t] = r = new Reflex(t);
            r.Show(); r.Activate();
        });
        Option("Precognition   ·   Samband och prognos", () => new Trends(tiles.Values.ToArray(), t).Show());
        Option("X-Ray Diff   ·   Jämför två rutor", () =>
        {
            var others = tiles.Values.Where(o => o != t).ToArray();
            if (others.Length == 0) throw new InvalidOperationException("Skapa två utsnitt först.");
            new Difference(t, others).Show();
        });
        Option("Distill   ·   Exportera verktyg", () => Distill(t));
        m.Show(Cursor.Position);
    }

    void Distill(Tile? t = null)
    {
        using var form = new Studio("Distill");
        form.Caption("Välj rutor. Nödvändiga källor följer med, inklusive fönstertitlar, kontrollnamn, regler och kalibrering.");
        var choices = form.Items(tiles.Values.Where(x => !x.Transient).Select(x => x.Node.Name).ToArray());
        var nodes = tiles.Values.Where(x => !x.Transient).Select(x => x.Node).ToArray();
        for (int i = 0; i < nodes.Length; i++) choices.SetItemChecked(i, t == null || t.Node == nodes[i]);
        form.Caption("Välj en ny mapp via filnamnet. Konfigurationen sparas i klartext. Dela den bara om du får dela dess innehåll.", 60);
        form.Button("Skapa portabel app", () =>
        {
            try
            {
                var ids = choices.CheckedIndices.Cast<int>().Select(i => nodes[i].Id).ToArray();
                if (ids.Length == 0) return;
                using var pick = new SaveFileDialog { Filter = "Program|*.exe", FileName = "Monitor.exe", Title = "Skapar en ny undermapp med samma namn" };
                if (pick.ShowDialog() != DialogResult.OK) return;
                Flush();
                string path = Portable.Export(pick.FileName, Package.Select(nodes, ids));
                MessageBox.Show($"Verktyget finns i {path}\nBehåll .exe och .json tillsammans.", "Distill");
            }
            catch (Exception e) { Notify("Distill", e.Message); }
        }, true);
        form.ShowDialog();
    }
}

internal static class Portable
{
    internal static string Export(string path, List<Snip> selection)
    {
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "Symbiote.dll")) || new FileInfo(Environment.ProcessPath!).Length < 10000000)
            throw new InvalidOperationException("Kör den publicerade fristående exe-filen för att exportera.");
        string directory = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
        if (Directory.Exists(directory)) throw new IOException("Välj ett nytt namn. Mappen finns redan.");
        string tmp = directory + "." + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(tmp);
        try
        {
            string target = Path.Combine(tmp, Path.GetFileName(path));
            File.Copy(Environment.ProcessPath!, target);
            var config = System.Text.Json.JsonSerializer.SerializeToNode(selection)!.AsArray();
            foreach (var item in config) item!["CopyOnAlert"] = false;
            File.WriteAllText(target + ".symbiote.json", config.ToJsonString());
            Directory.Move(tmp, directory);
        }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
        return directory;
    }
}
