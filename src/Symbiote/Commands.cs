using System.Globalization;
using System.Text;
using static Symbiote.Design;

namespace Symbiote;

internal sealed partial class Host
{
    static readonly string[] Operators = ["+", "−", "×", "÷", "% av", ">", "<", "="];

    void Welcome()
    {
        using var d = new Studio("Kom igång");
        d.Caption("Klipp ut en levande del av ett fönster. Använd ögat i systemfältet eller " +
            (keys.Active ? "tryck Win + Skift + X." : "dubbelklicka på ikonen. Genvägen är upptagen."), 54, White);
        d.Caption("Dra från Koppla till en annan ruta för att räkna med värden. Klicka på Regel för att skapa ett larm. Högerklicka för fler val.", 70);
        d.Button("Öppna Studion", () => Center());
        d.Button("Nytt utsnitt", () => Select(), true);
        d.Button("Prova med två simulerade mätvärden", Demo);
        d.ShowDialog();
    }

    void BuildTray()
    {
        var m = tray.ContextMenuStrip!;
        m.Items.Clear();
        m.Add("Symbiote   /   Studion", () => Center());
        GhostMenu(m);
        if (local.Server != null) m.Add("API på   ·   Hantera", () => new Sharing(this, null, false).Show());
        if (hive.Server != null) m.Add("Hive på   ·   Hantera", () => new Sharing(this, null, true).Show());
        foreach (var layer in layers.ToArray()) m.Add("Ta bort lager   ·   " + layer.Text, layer.Close);
        m.Add("Nytt utsnitt     Win + Skift + X", () => Select());
        m.Add("Nytt utsnitt som följer en kontroll", () => Select(follow: true));
        m.Add("Frys skärm   Ctrl + Win + Skift + F", Freeze);
        m.Add("Stitch och Visual SQL…", () => Tables());
        if (tiles.Count > 0) m.Add("Distill   ·   Exportera verktyg…", () => Distill());
        m.Add("Starta demo", Demo);
        m.Add("Visa alla och återställ klick", () =>
        {
            foreach (var t in tiles.Values) { Pass(t, false); t.Rescue(); t.Show(); t.BringToFront(); }
        });
        if (proposals.Count > 0) m.Add($"Granska agentförslag ({proposals.Count})", Review);
        m.Items.Add(new ToolStripSeparator());
        foreach (var t in tiles.Values)
            m.Add((t.Node.Paused ? "Ⅱ   " : "◉   ") + t.Node.Name, () =>
            { Pass(t, false); t.Rescue(); t.Show(); t.Activate(); });
        m.Items.Add(new ToolStripSeparator());
        m.Add("Kom igång", Welcome);
        m.Add("Avsluta Symbiote", () => Quit());
    }

    void Demo() => StartDemo();
    internal Tile StartDemo()
    {
        var b = Screen.FromPoint(Cursor.Position).WorkingArea;
        int x = Math.Max(b.Left, b.Left + (b.Width - 730) / 2);
        int y = Math.Max(b.Top, b.Top + (b.Height - 430) / 2);
        var first = Add(new Snip { Name = "Belastning  ·  A", Demo = 1, X = x, Y = y, View = ViewMode.Chart, Height = 210 });
        Add(new Snip { Name = "Belastning  ·  B", Demo = 2, X = x + 362, Y = y, View = ViewMode.Gauge, Height = 210 });
        return first;
    }

    async void Select(Tile? replace = null, bool follow = false)
    {
        if (selecting) return;
        selecting = true;
        var backdrop = Form.ActiveForm as Workbench;
        var originalState = backdrop?.WindowState;
        if (backdrop != null) backdrop.Hide();
        Tile? captured = null;
        try
        {
            await Task.Delay(200);
            using var selector = new Selector();
            if (selector.ShowDialog() != DialogResult.OK) return;
            var area = selector.Selection;
            selector.Hide();
            await Task.Delay(100);
            var (source, window) = Desktop.Select(area);
            if (follow)
            {
                var anchor = await Task.Run(() => Desktop.Detect(window, source.Region)).WaitAsync(TimeSpan.FromSeconds(4));
                if (anchor == null) throw new InvalidOperationException("Ingen unik UIA-kontroll. Prova ett mindre område eller ett vanligt utsnitt.");
                source = source with { Anchor = anchor };
            }
            if (replace == null)
            {
                var rect = Screen.FromRectangle(area).WorkingArea;
                int width = Math.Clamp(area.Width, 300, 680);
                captured = Add(new Snip
                {
                    Name = source.Process + "  ·  " + (tiles.Count + 1),
                    Source = source,
                    X = area.Right + width + 15 < rect.Right ? area.Right + 15 : area.Left - width - 15,
                    Y = area.Top,
                    Width = width,
                    Height = Math.Clamp(70 + area.Height * width / area.Width, 150, 500)
                }, window);
            }
            else if (!replace.IsDisposed)
            {
                replace.Node.Source = source;
                replace.Node.Sensor = null;
                ResetSource(replace);
                replace.Feed!.Replace(window);
                Notify("Ny källa", "Historik, delning och automatisk kopiering återställdes i berörda rutor.");
                Save();
            }
        }
        catch (Exception e) { Notify("Kunde inte välja området", e.Message); }
        finally
        {
            selecting = false;
            if (!quitting && backdrop is { IsDisposed: false })
            {
                backdrop.RefreshList(captured ?? backdrop.Current);
                if (captured != null) backdrop.Home();
                backdrop.WindowState = originalState ?? FormWindowState.Normal;
                backdrop.Show(); backdrop.Activate();
            }
        }
    }

    public string Describe(Snip n) => n.Link is { Op: Operation.Identity } simple
        ? tiles[simple.Left].Node.Name : n.Link is Link l
        ? $"{tiles[l.Left].Node.Name} {Operators[(int)l.Op]} {tiles[l.Right].Node.Name}"
        : n.Demo > 0 ? "Simulering" : n.Source?.Process ?? "";

    public void Link(Tile left, Point end, Workbench? studio = null)
    {
        var options = tiles.Values.Where(t => t != left).ToArray();
        if (options.Length == 0) { Notify("Koppla", "Skapa ett andra utsnitt först."); return; }
        Tile? graph = null;
        using var d = new Studio("Koppla");
        d.Caption($"Första värdet     {left.Node.Name}    {left.State.Current?.Number:N2}", 30, White);
        var op = d.Pick(["+   Summa", "−   Differens", "×   Produkt", "÷   Kvot", "%   Andel i procent",
            ">   Större än", "<   Mindre än", "=   Lika med"], 1);
        var right = d.Pick(options.Select(t => $"{t.Node.Name}     {t.State.Current?.Number:N2}").ToArray(),
            Math.Max(0, Array.FindIndex(options, t => t.Bounds.Contains(end))));
        var preview = d.Caption("", 36, Mint);
        void Refresh()
        {
            var other = options[right.SelectedIndex];
            var formula = new Link(left.Node.Id, (Operation)op.SelectedIndex, other.Node.Id);
            var result = formula.Calculate(left.State.Current?.Number, other.State.Current?.Number);
            preview.Text = result.HasValue ? $"Just nu     {result:N2}" : "Väntar på giltiga värden från båda rutorna.";
        }
        op.SelectedIndexChanged += (_, _) => Refresh();
        right.SelectedIndexChanged += (_, _) => Refresh();
        Refresh();
        var name = d.Field("Resultat " + (tiles.Count + 1));
        d.Button("Skapa levande graf", () =>
        {
            var other = options[right.SelectedIndex];
            if (left.IsDisposed || other.IsDisposed) return;
            graph = Add(new Snip
            {
                Name = name.Text,
                Link = new(left.Node.Id, (Operation)op.SelectedIndex, other.Node.Id),
                X = (left.Left + other.Left) / 2,
                Y = Math.Max(left.Bottom, other.Bottom) + 10,
                Height = 210,
                View = ViewMode.Chart
            });
        }, true);
        d.ShowDialog((Form?)studio ?? left);
        if (studio is { IsDisposed: false } && graph != null)
        {
            studio.RefreshList(graph);
            studio.Activate();
        }
    }

    public void Instruct(Tile t)
    {
        using var d = new Studio("Regel eller vy");
        d.Caption("Prova ”säg till när värdet går över 80”, ”blir grön”, ”texten innehåller klar”, ”ökar 15 % inom 5 minuter” eller ”visa graf”.", 70);
        var text = d.Field("");
        var preview = d.Caption(t.Node.Rule?.Summary ?? "Skriv ett villkor eller välj en vy.", 46, Mint);
        var apply = d.Button("Använd", () => Apply(t, Instruction.Parse(text.Text)!), true);
        apply.Enabled = false;
        text.TextChanged += (_, _) =>
        {
            var plan = Instruction.Parse(text.Text);
            apply.Enabled = plan != null;
            preview.Text = plan?.Summary ?? "Okänd instruktion. Prova något av exemplen.";
        };
        if (t.Node.Rule != null)
            d.Button("Ta bort larm", () => { t.Node.Rule = null; t.State.Invalidate(); Save(); });
        d.ShowDialog(t);
    }

    void Apply(Tile t, Instruction plan)
    {
        var n = t.Node;
        if (n.Source == null && t.Mirror == null && plan.Rule?.Signal is Signal.Change or Signal.Red or Signal.Green or Signal.Blue)
        {
            Notify("Kräver ett bildutsnitt", "Prova en talgräns eller ”texten ändras” på beräknade värden.");
            return;
        }
        if (plan.View is ViewMode v) n.View = v;
        if (plan.Rule is Rule r) { n.Rule = r; t.State.Invalidate(); }
        if (n.View == ViewMode.Chart || n.Rule?.Minutes > 0) n.Track = true;
        if (plan.View != null || plan.Rule?.Signal is Signal.Text or Signal.Contains or Signal.Above or Signal.Below
            or Signal.Rise or Signal.Fall) n.Ocr = true;
        Save();
    }

    public void Copy(Tile t)
    {
        try
        {
            if (!string.IsNullOrEmpty(t.State.Current?.Text)) Clipboard.SetText(t.State.Current.Text);
            else if (t.Picture is Bitmap b) Clipboard.SetImage(b);
            else Notify("Inget värde", "Väntar på data från källan.");
        }
        catch (Exception e) { Notify("Urklipp", e.Message); }
    }

    void Export(Tile t)
    {
        using var dialog = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "Symbiote.csv" };
        if (dialog.ShowDialog(t) != DialogResult.OK) return;
        try
        {
            var rows = t.State.History.Select(r =>
                $"{r.Time:O},{r.Number?.ToString("R", CultureInfo.InvariantCulture)},#{r.Color:X6}");
            File.WriteAllLines(dialog.FileName, rows.Prepend("time,value,centerColor"), Encoding.UTF8);
        }
        catch (Exception e) { Notify("Export", e.Message); }
    }

    void Pass(Tile tile, bool value)
    {
        tile.Passes = value;
        // WinForms enables layered windows and sets their alpha when opacity is below one.
        tile.Opacity = value ? Math.Min(.995, tile.Node.Opacity) : tile.Node.Opacity;
        Desktop.PassThrough(tile.Handle, value);
        if (value) Notify("Klick går igenom rutan", "Återställ i systemfältet genom att välja rutan.");
    }

    public void MenuFor(Tile t)
    {
        var n = t.Node;
        var m = Design.Menu();
        m.Closed += (_, _) => keys.BeginInvoke(m.Dispose);
        m.Add("Studion   /   What If, API, Bläck…", () => Center(t));
        m.Add("Verktyg   ·   Freeze, Stitch, Lab…", () => Extras(t));
        m.Add("Regel eller vy…", () => Instruct(t));
        m.Add("Koppla till…", () => Link(t, Cursor.Position));
        m.Add("Kopiera     Ctrl + C", () => Copy(t));
        m.Add("Inställningar…", () =>
        {
            using var d = new Studio("Utseende");
            var name = d.Field(n.Name);
            d.Caption("Vy", 22);
            int first = n.Source == null && t.Mirror == null ? 1 : 0;
            string[] modes = ["Bild", "Värde", "Graf", "Mätare 0–100"];
            var view = d.Pick(modes[first..], (int)n.View - first);
            d.Caption("Opacitet", 22);
            var opacity = d.Pick(["100 %", "85 %", "70 %", "55 %", "40 %"], (int)Math.Round((1 - n.Opacity) / .15));
            d.Button("Spara", () =>
            {
                if (name.Text.Trim().Length > 0) t.Text = n.Name = name.Text.Trim();
                t.Opacity = n.Opacity = 1 - opacity.SelectedIndex * .15;
                Apply(t, new(null, (ViewMode)(view.SelectedIndex + first)));
            }, true);
            d.ShowDialog(t);
        });
        m.Items.Add(new ToolStripSeparator());
        if (t.Feed is Feed feed)
        {
            m.Add("Visa källfönster", () =>
            {
                if (feed.Window == 0) return;
                if (Desktop.IsIconic(feed.Window)) Desktop.ShowWindow(feed.Window, 9);
                Desktop.SetForegroundWindow(feed.Window);
            });
            m.Add("Markera om området", () => Select(t));
            m.Add("Följ ny kontroll via UIA", () => Select(t, true), n.Source?.Anchor != null);
            m.Add("Läs text med OCR", () => { n.Ocr = !n.Ocr; ResetSource(t); Save(); }, n.Ocr);
        }
        m.Add("Pausa", () => SetPaused(t), n.Paused);
        m.Add("Alltid överst", () => { t.TopMost = n.Pinned = !n.Pinned; Save(); }, n.Pinned);
        m.Add("Släpp igenom klick", () => Pass(t, true));
        m.Add("Ljud vid larm", () => { n.Sound = !n.Sound; Save(); }, n.Sound);
        m.Add("Kopiera vid larm", () => { n.CopyOnAlert = !n.CopyOnAlert; Save(); }, n.CopyOnAlert);
        m.Add("Historik i minnet", () =>
        {
            InvalidateInsights();
            n.Track = !n.Track;
            if (!n.Track) n.DetectAnomaly = false;
            if (!n.Track && n.Rule?.Minutes > 0) { n.Rule = null; Notify("Historik av", "Tidsregeln är borttagen."); }
            t.State.Clear(); t.Alerts.Clear();
            Save();
        }, n.Track);
        m.Add("Exportera mätvärden…", () => Export(t));
        m.Add("Dela med MCP", () => Share(t), t.Shared);
        m.Items.Add(new ToolStripSeparator());
        m.Add("Ta bort", () => Remove(t));
        m.Show(Cursor.Position);
    }
}
