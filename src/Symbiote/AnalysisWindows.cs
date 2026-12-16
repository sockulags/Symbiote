using static Symbiote.Design;

namespace Symbiote;

internal sealed class Simulator : Bench
{
    readonly Tile[] list;
    readonly Tile[] inputs;
    readonly DataGridView table;
    readonly ComboBox variable, target;
    readonly TextBox min, max, amount, goal;
    readonly TrackBar slider;
    readonly Dictionary<Guid, Bounds> limits = [];
    readonly Dictionary<Guid, double> values = [];
    readonly Dictionary<Guid, double?> reference = [];
    readonly Label summary;
    Scenario simulation = null!;
    bool updating;
    Guid Input => inputs[variable.SelectedIndex].Node.Id;
    Guid Output => list[target.SelectedIndex].Node.Id;

    internal Simulator(Tile[] tiles, Tile initial) : base("What If   /   Simulering", 1020, 560)
    {
        list = tiles;
        inputs = list.Where(t => t.Node.Link == null).ToArray();
        variable = Choices(inputs.Select(t => t.Node.Name).ToArray(), 200);
        variable.SelectedIndex = Math.Max(0, Array.IndexOf(inputs, initial));
        min = Field("", 90); max = Field("", 90); amount = Field("", 105);
        ActionButton("Min / max / värde", Apply);
        slider = Tool(new TrackBar { Maximum = 1000, Width = 218, TickStyle = TickStyle.None });
        Tools.SetFlowBreak(slider, true);
        target = Choices(list.Select(t => t.Node.Name).ToArray(), 200);
        target.SelectedIndex = initial.Node.Link == null ? list.Length - 1 : Array.IndexOf(list, initial);
        goal = Field("", 120); goal.PlaceholderText = "Målvärde";
        ActionButton("Sök lösning", Seek, true);
        ActionButton("Ny ögonblicksbild", Snapshot);
        summary = new Label
        {
            Dock = DockStyle.Top,
            Height = 78,
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            ForeColor = Lilac,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0)
        };
        Controls.Add(summary); summary.BringToFront();
        table = Body(Table());
        variable.SelectedIndexChanged += (_, _) => LoadInput();
        target.SelectedIndexChanged += (_, _) => ShowData();
        slider.Scroll += (_, _) =>
        {
            if (updating) return;
            var bounds = limits[Input];
            values[Input] = bounds.Min + (bounds.Max - bounds.Min) * slider.Value / 1000;
            amount.Text = values[Input].ToString("G9"); ShowData();
        };
        Snapshot();
    }
    void Snapshot()
    {
        foreach (var t in list)
        {
            double? v = t.IsDisposed ? null : t.State.Current?.Number;
            reference[t.Node.Id] = v;
            if (t.Node.Link != null) continue;
            double n = v ?? 0;
            values[t.Node.Id] = n;
            limits[t.Node.Id] = new(Math.Min(0, n * 2), Math.Max(100, n * 2));
        }
        simulation = new Scenario(list.Select(t => t.Node), reference);
        LoadInput(); ShowData();
        Status.Text = "Fast simuleringskopia. Saknade ingångar börjar på 0. Ange min, max och värde per ingång. Lås med min = max.";
    }
    void LoadInput()
    {
        updating = true;
        var l = limits[Input];
        min.Text = l.Min.ToString("G9"); max.Text = l.Max.ToString("G9"); amount.Text = values[Input].ToString("G9");
        slider.Value = l.Max == l.Min ? 0 : Math.Clamp((int)(1000 * (values[Input] - l.Min) / (l.Max - l.Min)), 0, 1000);
        updating = false;
    }
    static double Number(TextBox field)
    {
        if (!double.TryParse(field.Text.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ||
            !double.IsFinite(v) || Math.Abs(v) > 1e15) throw new FormatException("Ange ett tal mellan −10¹⁵ och 10¹⁵.");
        return v;
    }
    void Apply()
    {
        double a = Number(min), b = Number(max), n = Number(amount);
        if (a > b) throw new InvalidOperationException("Min måste vara högst max.");
        limits[Input] = new(a, b); values[Input] = Math.Clamp(n, a, b);
        LoadInput(); ShowData();
    }
    void Seek()
    {
        Apply();
        var desired = Number(goal);
        var chain = Package.Select(list.Select(t => t.Node), [Output]);
        var relevant = chain.Where(t => t.Link == null).ToDictionary(t => t.Id, t => limits[t.Id]);
        var answer = new Scenario(chain, reference).Seek(Output, desired, relevant);
        foreach (var pair in answer.Inputs) values[pair.Key] = pair.Value;
        LoadInput(); ShowData();
        Status.Text = $"Mål   {desired:G8}      Förslag   {answer.Result:G8}      Restfel   {Math.Abs(answer.Result - desired):G5}     ·     Numerisk sökning, ingen garanti för globalt optimum.";
    }
    void ShowData()
    {
        var next = simulation.Evaluate(values);
        summary.Text = $"SIMULERING     /     {target.Text}        {reference[Output]:N2}    →    {next[Output]:N2}";
        Fill(table, new(["Utsnitt", "Verkligt", "Scenario", "Skillnad"], list.Select(t =>
        {
            var v = t.Node.Id;
            return new[]{t.Node.Name,reference[v]?.ToString("N2")??"—",next[v]?.ToString("N2")??"—",
                (next[v]-reference[v])?.ToString("+0.##;-0.##;0")??"—"};
        }).ToArray()));
    }
}

internal sealed class CaseFile : Bench
{
    readonly List<Finding> timeline;
    readonly Dictionary<Guid, Recorded[]> pictures;
    readonly DataGridView table;
    readonly PictureBox image;
    readonly TrackBar time;
    readonly CheckBox evidence;
    readonly Tile[] selected;
    int index;
    internal CaseFile(Tile[] all, Tile source, bool includeAll = false) : base("Forensics   /   " + source.Node.Name, 1060, 670)
    {
        var related = Package.Select(all.Select(t => t.Node), [source.Node.Id]).Select(n => n.Id).ToHashSet();
        selected = all.Where(t => includeAll || related.Contains(t.Node.Id)).ToArray();
        timeline = selected.SelectMany(t => Investigation.Changes(t.Node, t.State.History).Concat(t.Alerts))
            .OrderBy(f => f.Time).TakeLast(3000).ToList();
        pictures = selected.Where(t => t.Recorder != null).ToDictionary(t => t.Node.Id, t =>
            t.Recorder!.Snapshot().Union(t.Recorder.Snapshot(true)).OrderBy(f => f.Time).ToArray());
        if (!includeAll) ActionButton("Visa alla källor", () => new CaseFile(all, source, true).Show());
        ActionButton("Föregående larm", () => SelectIndex(timeline.FindLastIndex(Math.Max(-1, index - 1), f => f.Event == "Larm")));
        evidence = Tool(new CheckBox { Text = "Inkludera bilder", AutoSize = true });
        ActionButton("Exportera HTML", ExportReport, true);
        time = new TrackBar { Dock = DockStyle.Bottom, Maximum = Math.Max(0, timeline.Count - 1), TickStyle = TickStyle.None };
        Controls.Add(time); time.BringToFront();
        image = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Height = 208, Dock = DockStyle.Bottom, Visible = pictures.Count > 0 };
        Controls.Add(image); image.BringToFront();
        table = Body(Table());
        Fill(table, new(["Tid", "Källa", "Händelse", "Värde"], timeline.Select(f => new[] { f.Time.ToString("HH:mm:ss.fff"), f.Source, f.Event, f.Value }).ToArray()));
        table.CellClick += (_, e) => SelectIndex(e.RowIndex);
        time.ValueChanged += (_, _) => SelectIndex(time.Value);
        Disposed += (_, _) => image.Image?.Dispose();
        if (timeline.Count > 0) SelectIndex(timeline.Count - 1); else Status.Text = "Ingen historik ännu.";
    }
    Recorded? Frame(Guid id, DateTimeOffset focus)
    {
        var r = pictures.GetValueOrDefault(id)?.MinBy(r => (r.Time - focus).Duration());
        return r != null && (r.Time - focus).Duration().TotalSeconds <= 1 ? r : null;
    }
    void SelectIndex(int next)
    {
        if (next < 0 || next >= timeline.Count) return;
        index = next; time.Value = next;
        table.CurrentCell = table.Rows[index].Cells[0];
        var f = timeline[index];
        Status.Text = $"{f.Time:HH:mm:ss.fff}   {f.Source}    {f.Value}    ·    Ögonblicksbild, samband visar inte orsak.";
        if (!image.Visible && pictures.Count == 0) return;
        var available = selected.Select(t => (t.Node.Name, Frame: Frame(t.Node.Id, f.Time))).Where(p => p.Frame != null).Take(4).ToList();
        image.Image?.Dispose(); image.Image = null;
        if (available.Count == 0) return;
        var canvas = new Bitmap(360 * available.Count, 220);
        using var g = Graphics.FromImage(canvas);
        for (int i = 0; i < available.Count; i++)
        {
            using var b = available[i].Frame!.Decode();
            double scale = Math.Min(350d / b.Width, 190d / b.Height);
            g.DrawImage(b, i * 360, 0, (int)(b.Width * scale), (int)(b.Height * scale));
            Design.Text(g, available[i].Name, new(i * 360, 195, 350, 24), Mint);
        }
        image.Image = canvas;
    }
    void ExportReport()
    {
        if (timeline.Count == 0) return;
        using var save = new SaveFileDialog { Filter = "HTML|*.html", FileName = "Incident" };
        if (save.ShowDialog() != DialogResult.OK) return;
        var focus = timeline[index].Time;
        var slice = timeline.Where(f => (f.Time - focus).Duration().TotalSeconds <= 30);
        File.WriteAllText(save.FileName, Investigation.Report(slice, focus, evidence.Checked ? f => Frame(f.Id, f.Time)?.Bytes : null));
        Status.Text = "Sparade ±30 s inklusive text och mätningar. Granska rapporten innan du delar den.";
    }
}
