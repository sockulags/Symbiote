using static Symbiote.Canvas;
using RPanel = System.Windows.Forms.Panel;
using static Symbiote.Design;

namespace Symbiote;

internal sealed partial class Host
{
    Workbench? bench;
    Memory? memory;
    internal void Center(Tile? t = null)
    {
        if (bench == null || bench.IsDisposed) bench = new Workbench(this);
        bench.RefreshList(t ?? bench.Current);
        if (t != null) bench.Home();
        bench.Show();
        if (bench.WindowState == FormWindowState.Minimized) bench.WindowState = FormWindowState.Normal;
        bench.Activate();
    }
    internal void SwitchDesk(Tile t)
    {
        if (memory != null && !memory.IsDisposed) memory.Close();
        memory = new Memory(this, t);
        memory.Show();
    }
    internal void Pet(Tile t)
    {
        using var d = new Studio("Bläck");
        d.Caption("Gränsen gäller för " + t.Node.Name + ". Välj fler rutor för samband. Klicka på Bläck för att fråga varför. Högerklick stänger.", 66);
        var others = All.Where(x => x != t).ToArray();
        var list = d.Items(others.Select(x => x.Node.Name).ToArray());
        var follow = d.Pick(["Stanna där jag placerar dig", "Följ avvikelser på skrivbordet"]);
        var mode = d.Pick(["Larma över", "Larma under"]);
        var threshold = d.Field("80");
        d.Button("Visa på skrivbordet", () =>
        {
            if (Numbers.Extract(threshold.Text) is double n)
            {
                var selected = list.CheckedIndices.Cast<int>().Select(i => others[i]).ToArray();
                if (selected.Length > 7) { Notify("Bläck", "Välj högst sju extra rutor."); return; }
                new Creature(t, n, mode.SelectedIndex == 1, this, selected, follow.SelectedIndex == 1).Show();
            }
            else Notify("Bläck", "Ange ett numeriskt gränsvärde.");
        }, true);
        d.ShowDialog();
    }
    internal string FavoritesFile => file + ".favorites";
    internal bool ShortcutActive => keys.Active;
    internal void CaptureFromStudio() => Select();
    internal void SetPaused(Tile t)
    {
        t.Node.Paused = !t.Node.Paused;
        t.State.Invalidate(); UpdateNetwork(t);
        t.Feed?.Stop("Ansluter…");
        Save();
    }
    void StopFeatures()
    {
        foreach (var layer in layers.ToArray()) layer.Close();
        foreach (var peer in peers.Values) peer.Dispose();
        local.Stop().GetAwaiter().GetResult();
        hive.Stop().GetAwaiter().GetResult();
    }
}

internal sealed partial class Workbench : Shell
{
    readonly Host host;
    readonly InputFrame search = new("", 320, "search", "Ctrl K", 38, "Sök verktyg");
    readonly RPanel side = new() { BackColor = Rail }, sources = new() { AutoScroll = true };
    readonly RPanel page = new() { AutoScroll = true, BackColor = Ink };
    readonly PaintedButton add, demo, api, hive, guide;
    readonly List<PaintedButton> navigation = [];
    readonly HashSet<string> favorites = [];
    readonly System.Windows.Forms.Timer pulse = new() { Interval = 750 };
    readonly ToolTip hints = new();
    readonly Feature[] catalog;
    Tile[] available = [];
    internal Tile? Current { get; private set; }
    Tile Required => Current is { IsDisposed: false } t ? t : throw new InvalidOperationException("Välj ett utsnitt eller starta demon.");
    int section, group;
    int sidebar => Units(ClientSize.Width) < 980 ? 202 : 238;
    string Query => search.Edit.Text.Trim();
    bool ready;
    readonly List<Control> library = [];
    readonly List<Action<int, int>> position = [];
    int LogicalWidth => Math.Max(490, Units(page.Width) - (section == 0 && Query == "" && Units(page.Height) >= 638 && Units(page.Width) >= 736 ? 56 : 74));
    bool Compact => Units(side.Height) < 566;
    bool Welcome => Current == null && section == 0 && Query.Length == 0;

    internal Workbench(Host host) : base(true, true)
    {
        this.host = host;
        Text = "Symbiote   /   Studion";
        ClientSize = new(1160, 770); MinimumSize = new(840, 548);
        catalog = Catalog();
        if (File.Exists(host.FavoritesFile))
            Guard(() => favorites.UnionWith(File.ReadLines(host.FavoritesFile).Take(100).Intersect(catalog.Select(t => t.Name))));
        Controls.AddRange([side, page]);
        side.Controls.Add(sources);
        TitleStrip.Controls.Add(search);
        search.Edit.AccessibleName = "Sök verktyg";
        page.AutoScrollMargin = new(0, 12);
        search.Edit.TextChanged += (_, _) => { group = 0; Compose(); };
        search.Edit.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && Query != "")
            {
                e.SuppressKeyPress = true;
                if (Results().FirstOrDefault() is Feature tool) Launch(tool);
            }
        };
        add = PaintedButton.ActionKey("Nytt utsnitt", host.CaptureFromStudio, true, "plus");
        demo = PaintedButton.ActionKey("Demo", Demo, false, "play");
        TitleStrip.Controls.AddRange([add, demo]);
        hints.SetToolTip(add, host.ShortcutActive ? "Markera ett område  ·  Win + Skift + X" : "Markera ett område");
        hints.SetToolTip(demo, "Skapa två simulerade mätvärden");
        string[] labels = ["Översikt", "Alla verktyg", "Favoriter"];
        string[] icons = ["grid", "tools", "star"];
        for (int i = 0; i < labels.Length; i++)
        {
            int k = i;
            var nav = new PaintedButton(labels[i], () => Navigate(k), (g, w, h, hot) =>
            {
                bool on = (Query.Length > 0 ? 1 : section) == k;
                if (on || hot) Plate(g, new(0, 0, w, h), on ? Fade(Mint, 27) : Soft, 9);
                var color = on ? Mint : hot ? White : Muted;
                Glyph(g, icons[k], 14, h / 2f - 10, 20, color);
                Write(g, labels[k], new(46, 0, w - 84, h), color, 14.5f, true);
                if (k != 0) Write(g, (k == 1 ? catalog.Length : favorites.Count).ToString(), new(w - 46, 0, 31, h), on ? Mint : Quiet, 13, false, StringAlignment.Far);
            });
            navigation.Add(nav); side.Controls.Add(nav);
        }
        api = Service(false, "Invisible API", "code");
        hive = Service(true, "Hive Mind", "network");
        guide = new PaintedButton("Hjälp och genvägar", HelpWindow, (g, w, h, hot) =>
        {
            if (hot) Plate(g, new(0, 0, w, h), Soft, 9);
            Glyph(g, "info", 14, h / 2f - 9, 18, Muted);
            Write(g, "Hjälp", new(45, 0, w - 110, h), White, 14, true);
            Write(g, "v1.2", new(w - 70, 0, 55, h), Quiet, 12, false, StringAlignment.Far);
        });
        side.Controls.AddRange([api, hive, guide]);
        side.Paint += (_, e) =>
        {
            var g = e.Graphics; Prepare(g, DeviceDpi / 96f); int w = Units(side.Width), h = Units(side.Height);
            LineAt(g, Line, w - 1, 0, w - 1, h);
            int divider = Compact ? 131 : 171;
            LineAt(g, Line, 23, divider, w - 23, divider);
            Write(g, "MINA UTSNITT", new(27, divider + 9, w - 70, 32), Quiet, 11.5f, true);
            Write(g, available.Length.ToString(), new(w - 57, divider + 9, 30, 32), Quiet, 12, false, StringAlignment.Far);
            if (available.Length == 0 && h >= 424)
                Write(g, "Dina utsnitt visas här när du har skapat dem.", new(27, divider + 54, w - 54, 70), Muted, 13, false, StringAlignment.Near, true);
            if (!Compact) Write(g, "ANSLUTNINGAR", new(27, h - 190, w - 40, 32), Quiet, 11.5f, true);
            LineAt(g, Line, 23, h - 70, w - 23, h - 70);
        };
        pulse.Tick += (_, _) =>
        {
            if (!Visible || WindowState == FormWindowState.Minimized) return;
            RefreshList(Current);
            foreach (Control c in sources.Controls) c.Invalidate();
            api.Invalidate(); hive.Invalidate();
            foreach (Control c in page.Controls) if (c is MonitorPanel || c.Tag is "pulse") c.Invalidate();
        };
        Shown += (_, _) => { Arrange(); navigation[0].Focus(); pulse.Start(); };
        Disposed += (_, _) => { pulse.Dispose(); hints.Dispose(); };
        Resize += (_, _) => Arrange();
        DpiChanged += (_, _) => BeginInvoke(Arrange);
        ready = true;
        Arrange(); Compose();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.K)) { search.Edit.Focus(); search.Edit.SelectAll(); return true; }
        if (keyData is Keys.PageDown or Keys.PageUp or (Keys.Control | Keys.Home) or (Keys.Control | Keys.End))
        {
            int y = keyData switch
            {
                Keys.PageDown => -page.AutoScrollPosition.Y + page.ClientSize.Height,
                Keys.PageUp => -page.AutoScrollPosition.Y - page.ClientSize.Height,
                Keys.Control | Keys.End => page.DisplayRectangle.Height,
                _ => 0
            };
            page.AutoScrollPosition = new(0, Math.Max(0, y));
            return true;
        }
        if (keyData == Keys.F1) { HelpWindow(); return true; }
        if (keyData == Keys.Escape)
        {
            if (Query.Length > 0) search.Edit.Clear();
            else if (section != 0) Home();
            else Close();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Symbiote", MessageBoxButtons.OK, MessageBoxIcon.Information); }
    }
    void HelpWindow()
    {
        using var form = new Studio("Hjälp och genvägar");
        form.Caption("Följ ett värde", 28, Mint);
        form.Caption("Välj Nytt utsnitt och dra en ram runt något i ett öppet program. Markera en siffra om du vill följa utvecklingen som en graf.", 68);
        form.Caption("Koppla ihop två rutor", 28, Mint);
        form.Caption("Välj en ruta i sidomenyn och tryck Koppla. Du kan också dra från Koppla på skrivbordet till en annan ruta.", 62);
        form.Caption((host.ShortcutActive ? "Win + Skift + X      Nytt utsnitt" : "Dubbelklicka på ögat i systemfältet för ett nytt utsnitt.") +
            "\nCtrl + Win + Skift + F      Frys skärmen\nCtrl + K      Sök verktyg och öppna med Enter\nCtrl + D      Växla favorit på ett verktyg\nEsc      Gå tillbaka eller stäng", 126, White);
        form.Button("Prova med demodata", Demo, true);
        form.ShowDialog(this);
    }
    void Demo()
    {
        RefreshList(host.StartDemo());
        Home(); Activate();
    }
    PaintedButton Service(bool network, string name, string icon) =>
        new(name, () => Guard(() => new Sharing(host, Current, network).Show()), (g, w, h, hot) =>
        {
            bool online = host.Publisher(network).Server != null;
            if (hot) Plate(g, new(0, 0, w, h), Soft, 8);
            Glyph(g, icon, 14, h / 2f - 9, 18, Muted);
            Write(g, name, new(45, 0, w - 86, h), Muted, 13.5f, true);
            Write(g, online ? "På" : "Av", new(w - 40, 0, 25, h), online ? Mint : Quiet, 12, true, StringAlignment.Far);
        });

    void Arrange()
    {
        if (!ready || WindowState == FormWindowState.Minimized) return;
        int w = Units(TitleStrip.Width), h = Units(ClientSize.Height - TitleStrip.Bottom - Padding.Bottom), sw = sidebar;
        if (w < 700 || h < 320) return;
        add.Visible = demo.Visible = !Welcome;
        Set(search, sw + 28, 14, Math.Min(365, w - sw - 443), 38);
        Set(add, w - 287, 14, 140, 38);
        Set(demo, w - 392, 14, 94, 38);
        side.SetBounds(Padding.Left, TitleStrip.Bottom, Px(sw), Px(h));
        page.SetBounds(side.Right, TitleStrip.Bottom, ClientSize.Width - Padding.Right - side.Right, Px(h));
        for (int i = 0; i < 3; i++) Set(navigation[i], 14, Compact ? 6 + 39 * i : 18 + 46 * i, sw - 29, Compact ? 37 : 42);
        Set(sources, 10, Compact ? 172 : 218, sw - 20, Math.Max(34, h - (Compact ? 318 : 414)));
        Set(api, 14, h - 146, sw - 29, 36); Set(hive, 14, h - 110, sw - 29, 36); Set(guide, 14, h - 58, sw - 29, 46);
        side.Invalidate();
        PositionSources(); Flow();
    }
    void Set(Control c, int x, int y, int width, int height) => c.SetBounds(Px(x), Px(y), Px(width), Px(height));
    void PositionSources()
    {
        int i = 0;
        sources.Visible = sources.Controls.Count != 0;
        int rowHeight = Compact ? 39 : 49;
        sources.SuspendLayout();
        foreach (Control item in sources.Controls)
        {
            int y = Px(i++ * rowHeight) + sources.AutoScrollPosition.Y;
            item.SetBounds(Px(4), y, Px(sidebar - (sources.Controls.Count * rowHeight > Units(sources.Height) ? 47 : 29)), Px(rowHeight - 3));
        }
        sources.ResumeLayout();
    }
    internal void RefreshList(Tile? initial)
    {
        var next = host.All;
        var previous = Current;
        Current = initial != null && next.Contains(initial) ? initial : next.FirstOrDefault();
        if (!available.SequenceEqual(next))
        {
            available = next;
            sources.SuspendLayout();
            while (sources.Controls.Count > 0) sources.Controls[0].Dispose();
            foreach (var tile in available)
            {
                var t = tile;
                var row = new PaintedButton(t.Node.Name, () => { RefreshList(t); Home(); }, (g, w, h, hot) =>
                {
                    bool selected = t == Current;
                    if (selected || hot) Plate(g, new(0, 0, w, h), selected ? Soft : Design.Panel, 8);
                    var current = t.State.Current;
                    var color = t.Node.Paused || current == null ? Quiet : t.Flash > DateTimeOffset.Now ? Gold : t.Node.Link == null ? Mint : Lilac;
                    Dot(g, 16, h / 2f, 4, color);
                    string name = w < 190 ? t.Node.Name.Replace("  ·  ", " · ") : t.Node.Name;
                    Write(g, name, new(28, 0, w - 80, h), selected ? White : Muted, w < 190 ? 13 : 13.5f, selected);
                    Write(g, t.Node.Paused ? "Paus" : current?.Number?.ToString("G4") ?? "—", new(w - 51, 0, 41, h), color, 12.5f, true, StringAlignment.Far);
                });
                row.MouseDown += (_, e) => { if (e.Button == MouseButtons.Right && !t.IsDisposed) host.MenuFor(t); };
                hints.SetToolTip(row, t.Node.Name);
                sources.Controls.Add(row);
            }
            sources.ResumeLayout(); PositionSources(); side.Invalidate();
        }
        for (int i = 0; i < available.Length; i++)
        {
            var row = sources.Controls[i]; var t = available[i];
            if (row.AccessibleName != t.Node.Name) { row.AccessibleName = t.Node.Name; hints.SetToolTip(row, t.Node.Name); }
        }
        if (previous != Current)
        {
            if (Current != null) sources.ScrollControlIntoView(sources.Controls[Array.IndexOf(available, Current)]);
            sources.Invalidate(true); Compose();
        }
    }
    internal void Home() => Navigate(0);
    internal void Navigate(int index)
    {
        section = index; group = 0;
        if (search.Edit.Text.Length > 0) search.Edit.Clear(); else Compose();
    }
    internal void SearchFor(string query) => search.Edit.Text = query;
    internal int VisibleTools => library.Count;
    void Place(Control c, Func<int, int, Rectangle> bounds)
    {
        page.Controls.Add(c);
        position.Add((w, h) =>
        {
            var r = bounds(w, h);
            c.SetBounds(Px(28 + r.X) + page.AutoScrollPosition.X, Px(r.Y) + page.AutoScrollPosition.Y, Px(r.Width), Px(r.Height));
        });
    }
    // Anchor children to their own card, including when the page is scrolled.
    void Inside(Control card, PaintedButton button, Func<int, int, Rectangle> bounds)
    {
        card.Controls.Add(button);
        position.Add((_, _) =>
        {
            var r = bounds(Units(card.Width), Units(card.Height));
            Set(button, r.X, r.Y, r.Width, r.Height);
        });
    }
    void Flow()
    {
        page.SuspendLayout();
        foreach (var layout in position) layout(LogicalWidth, Units(page.Height));
        page.ResumeLayout();
    }
    void Compose()
    {
        if (!ready) return;
        page.SuspendLayout(); page.AutoScrollPosition = Point.Empty;
        position.Clear(); library.Clear();
        while (page.Controls.Count > 0) page.Controls[0].Dispose();
        if (section == 0 && Query == "") Overview(); else Library();
        Arrange();
        page.ResumeLayout();
        foreach (var nav in navigation) nav.Invalidate();
    }
}
