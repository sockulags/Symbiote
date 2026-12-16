using System.Drawing.Drawing2D;
using static Symbiote.Design;

namespace Symbiote;

internal sealed class GhostWindow : Bench
{
    readonly Host host;
    GhostProfile profile;
    readonly TextBox title, search;
    readonly ComboBox columns, filter;
    readonly FlowLayoutPanel wall;
    readonly Label count;
    readonly List<Tile> hidden = [];
    readonly Button tuck;
    Guid? related;
    internal GhostWindow(Host host, GhostProfile profile) : base("Ghost Windows", 1008, 586)
    {
        this.host = host; this.profile = profile with { Tiles = profile.Tiles.ToArray() };
        title = Field(profile.Name, 192);
        title.MaxLength = 72;
        title.TextChanged += (_, _) => Text = title.Text + "    /    Ghost Windows";
        Text = profile.Name + "    /    Ghost Windows";
        ActionButton("Välj rutor", SelectTiles, true);
        columns = Choices(["Auto", "1 spalt", "2 spalter", "3 spalter", "4 spalter"], 102);
        columns.SelectedIndex = profile.Columns;
        ActionButton("Spara", SaveProfile);
        ActionButton("Öppna", Browse);
        ActionButton("Genväg…", Shortcut);
        tuck = ActionButton("Göm original", Toggle);
        Tools.SetFlowBreak(ActionButton("Ta bort vy", DeleteProfile), true);
        Tool(new Label { Text = "Sök", AutoSize = true, Padding = new(0, 4, 2, 0), ForeColor = Muted });
        search = Field("", 196);
        search.PlaceholderText = "Sök namn, text eller värde";
        filter = Choices(["Alla rutor", "Aktiva larm", "Beräkningar", "Källor", "Saknar värde"], 148);
        ActionButton("Rensa filter", () => { related = null; filter.SelectedIndex = 0; search.Clear(); RefreshWall(); });
        count = Tool(new Label { Width = 308, Height = 28, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Mint, UseMnemonic = false });
        wall = Body(new FlowLayoutPanel { AutoScroll = true, Padding = new(8) });
        wall.ClientSizeChanged += (_, _) => LayoutTiles();
        columns.SelectedIndexChanged += (_, _) => LayoutTiles();
        search.TextChanged += (_, _) => RefreshWall();
        filter.SelectedIndexChanged += (_, _) => RefreshWall();
        FormClosed += (_, _) => RestoreTiles();
        Every(500, RefreshWall);
        RefreshWall();
        Shown += (_, _) => { LayoutTiles(); Activate(); };
    }
    void SelectTiles()
    {
        using var form = new Studio("Ghost Windows");
        form.Caption("Välj upp till 48 rutor. Dra kort för att flytta dem i vyn. Originalen fortsätter mäta.");
        var tiles = host.All;
        var list = form.Items(tiles.Select(t => t.Node.Name).ToArray());
        for (int i = 0; i < tiles.Length; i++) list.SetItemChecked(i, profile.Tiles.Contains(tiles[i].Node.Id));
        form.Button("Använd urval", () => Guard(() =>
        {
            var ids = list.CheckedIndices.Cast<int>().Select(i => tiles[i].Node.Id).ToArray();
            if (ids.Length is < 1 or > 48) throw new InvalidOperationException("Välj 1–48 rutor.");
            RestoreTiles();
            profile = profile with { Tiles = profile.Tiles.Intersect(ids).Union(ids).ToArray() };
            related = null; search.Clear(); filter.SelectedIndex = 0; RefreshWall();
        }), true);
        form.ShowDialog(this);
    }
    void SaveProfile()
    {
        var name = title.Text.Trim();
        if (name == "" || profile.Tiles.Length == 0) throw new InvalidOperationException("Välj rutor och skriv ett namn.");
        if (host.Boards.Any(b => b.Id != profile.Id && string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Namnet används. Välj ett nytt namn.");
        if (Tiles.Any(t => t.Transient) || Tiles.Length != profile.Tiles.Length) throw new InvalidOperationException("Välj bort tillfälliga eller saknade rutor innan du sparar.");
        if (host.Boards.Any(b => b.Id == profile.Id && b.Name != name)) profile = profile with { Id = Guid.NewGuid() };
        profile = profile with { Name = name, Columns = columns.SelectedIndex };
        host.UpdateBoard(profile with { Tiles = profile.Tiles.ToArray() });
        Status.Text = "Sparad lokalt. Öppna vyn igen från ögat i systemfältet eller skapa en genväg.";
    }
    void Browse()
    {
        var list = host.Boards;
        if (list.Length == 0) throw new InvalidOperationException("Inga sparade vyer ännu.");
        using var d = new Studio("Öppna Ghost");
        var item = d.Pick(list.Select(b => b.Name).ToArray());
        d.Button("Öppna i nytt fönster", () => host.OpenGhost(list[item.SelectedIndex].Id), true);
        d.ShowDialog(this);
    }
    void DeleteProfile()
    {
        if (host.Boards.FirstOrDefault(b => b.Id == profile.Id) is not GhostProfile saved) throw new InvalidOperationException("Vyn har inte sparats.");
        if (MessageBox.Show(this, $"Ta bort den sparade vyn {saved.Name}? Rutor och eventuella genvägsfiler finns kvar.", "Ghost Windows",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { host.UpdateBoard(saved, true); Close(); }
    }
    void Shortcut()
    {
        using var pick = new SaveFileDialog
        {
            Filter = "Genväg|*.lnk",
            FileName = "Symbiote - " + string.Concat(title.Text.Split(Path.GetInvalidFileNameChars())),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Title = "Spara vyn och skapa en genväg",
            DereferenceLinks = false
        };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        SaveProfile();
        GhostShortcut.Save(profile, Path.ChangeExtension(pick.FileName, ".lnk"));
        Status.Text = "Genvägen öppnar den sparade vyn. Låt Symbiote.exe ligga kvar på samma plats.";
    }
    Tile[] Tiles => profile.Tiles.Join(host.All, id => id, t => t.Node.Id, (_, t) => t).ToArray();
    void RestoreTiles()
    {
        foreach (var t in hidden.Where(t => !t.IsDisposed)) t.Show();
        hidden.Clear(); tuck.Text = "Göm original";
    }
    void Toggle()
    {
        if (hidden.Count != 0) RestoreTiles();
        else
        {
            foreach (var t in Tiles.Where(t => t.Visible && !t.Shared && !t.Broadcast && t.Recorder == null))
            { t.Hide(); hidden.Add(t); }
            if (hidden.Count > 0) tuck.Text = "Visa original";
        }
    }
    static bool Alarm(Tile t) => t.Flash > DateTimeOffset.Now || t.Anomaly;
    internal int VisibleCards => wall.Controls.Count;
    internal void Search(string query) => search.Text = query;
    internal void RefreshWall()
    {
        var all = Tiles;
        var focus = all.FirstOrDefault(t => t.Node.Id == related);
        var links = focus == null ? null : Package.Select(host.All.Select(t => t.Node), [focus.Node.Id]).Select(x => x.Id).ToHashSet();
        bool Match(Tile t)
        {
            if (links != null && !links.Contains(t.Node.Id) && t.Node.Link?.Left != related && t.Node.Link?.Right != related) return false;
            if (!(t.Node.Name + " " + t.State.Current?.Text).Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
            return filter.SelectedIndex switch { 1 => Alarm(t), 2 => t.Node.Link != null, 3 => t.Node.Link == null, 4 => t.State.Current == null, _ => true };
        }
        var shown = all.Where(Match).ToArray();
        count.Text = $"{shown.Length} / {profile.Tiles.Length} rutor" + (focus == null ? "" : "   ·   Kopplade till " + focus.Node.Name);
        if (!wall.Controls.Cast<Card>().Select(c => c.Tile).SequenceEqual(shown))
        {
            wall.SuspendLayout();
            while (wall.Controls.Count > 0) wall.Controls[0].Dispose();
            foreach (var t in shown)
            {
                var card = new Card(host, t);
                card.MouseDoubleClick += (_, _) => host.Reveal(t);
                card.MouseDown += (_, e) =>
                {
                    if (e.Button == MouseButtons.Right && !t.IsDisposed)
                    {
                        var menu = Design.Menu();
                        menu.Add("Visa kopplingar", () => { related = t.Node.Id; RefreshWall(); });
                        menu.Add("Visa originalrutan", () => host.Reveal(t));
                        menu.Add("Studion", () => host.Center(t));
                        menu.Add("Fråga rådet", () => new CouncilWindow(host, t).Show());
                        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
                        menu.Show(Cursor.Position);
                    }
                };
                card.MouseUp += (_, e) =>
                {
                    if (e.Button != MouseButtons.Left || wall.GetChildAtPoint(wall.PointToClient(Cursor.Position)) is not Card dest || dest == card) return;
                    int from = Array.IndexOf(profile.Tiles, t.Node.Id), to = Array.IndexOf(profile.Tiles, dest.Tile.Node.Id);
                    (profile.Tiles[from], profile.Tiles[to]) = (profile.Tiles[to], profile.Tiles[from]);
                    RefreshWall();
                };
                wall.Controls.Add(card);
            }
            wall.ResumeLayout(); LayoutTiles();
        }
        foreach (Card c in wall.Controls) c.Invalidate();
        if (all.Length < profile.Tiles.Length) Status.Text = "En sparad källa saknas. Öppna Välj rutor för att byta ut den.";
        else if (shown.Length == 0) Status.Text = "Inga träffar. Välj rutor eller rensa filtret.";
        else if (Status.Text == "" || Status.Text.StartsWith("Inga träffar") || Status.Text.StartsWith("En sparad"))
            Status.Text = "Dubbelklick visar originalet. Dra mellan kort för att byta plats. Högerklick visar kopplingar och fler verktyg.";
    }
    void LayoutTiles()
    {
        if (wall.Controls.Count == 0) return;
        int available = Math.Max(240, wall.ClientSize.Width - wall.Padding.Horizontal - 2);
        int n = Math.Min(wall.Controls.Count, columns.SelectedIndex > 0 ? columns.SelectedIndex : Math.Clamp(available / 292, 1, 4));
        int rows = (wall.Controls.Count + n - 1) / n;
        var size = new Size(Math.Max(214, available / n - 12), Math.Clamp((wall.ClientSize.Height - 18) / rows - 12, 184, 372));
        foreach (Card c in wall.Controls) c.Size = size;
    }
    sealed class Card : Control
    {
        public readonly Tile Tile;
        readonly Host host;
        public Card(Host host, Tile t)
        {
            this.host = host; Tile = t; AccessibleName = t.Node.Name;
            BackColor = Design.Panel; Margin = new(6); DoubleBuffered = ResizeRedraw = true; Cursor = Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Tile.IsDisposed) return;
            var g = e.Graphics;
            var n = Tile.Node;
            var sample = Tile.State.Current;
            var fault = n.Paused ? "Pausad" : Tile.Feed?.Status ?? Tile.Status;
            var accent = Alarm(Tile) || fault != null ? Gold : n.Link == null ? Mint : Lilac;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(accent);
            g.FillEllipse(brush, 16, 20, 7, 7);
            Design.Text(g, n.Name, new(32, 4, Width - 47, 38), White, 11, true);
            Rectangle middle = new(16, 48, Width - 32, Height - 92);
            if (fault != null) Design.Text(g, fault, middle, Gold, 11);
            else if (n.View == ViewMode.Image && Tile.Picture is Bitmap b)
            {
                double scale = Math.Min(middle.Width / (double)b.Width, middle.Height / (double)b.Height);
                var w = (int)(b.Width * scale); var h = (int)(b.Height * scale);
                g.DrawImage(b, (Width - w) / 2, middle.Y + (middle.Height - h) / 2, w, h);
            }
            else
            {
                Design.Text(g, sample?.Number?.ToString("N2") ?? sample?.Text ?? "—", middle with { Height = 47 }, White, 22, true);
                var data = Tile.State.History.Where(r => r.Number != null).TakeLast(180).Select(r => r.Number!.Value).ToArray();
                if (data.Length > 1)
                {
                    double low = data.Min(), high = data.Max();
                    var points = data.Select((v, i) => new PointF(16 + middle.Width * i / (data.Length - 1f),
                        middle.Bottom - (middle.Height - 56) * (high == low ? .5f : (float)((v - low) / (high - low))))).ToArray();
                    using var stroke = new Pen(accent, 2);
                    using var fill = new LinearGradientBrush(new Point(0, middle.Top + 48), new Point(0, middle.Bottom + 5), Color.FromArgb(100, accent), Color.FromArgb(0, accent));
                    g.FillPolygon(fill, [.. points, new(middle.Right, middle.Bottom + 3), new(middle.Left, middle.Bottom + 3)]);
                    g.DrawLines(stroke, points);
                }
            }
            Design.Text(g, n.Rule?.Summary ?? host.Describe(n), new(16, Height - 36, Width - 110, 30), accent, 9);
            Design.Text(g, sample?.Time.ToString("HH:mm:ss") ?? "—", new(Width - 90, Height - 36, 74, 30), Muted, 9, false, TextFormatFlags.Right);
        }
    }
}
