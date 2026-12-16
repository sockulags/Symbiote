using static Symbiote.Canvas;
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
    DateTimeOffset? inspected;
    string counter = "";
    internal void Inspect(DateTimeOffset? time)
    {
        if (inspected == time) return;
        inspected = time;
        UpdateCounter();
        foreach (Card card in wall.Controls)
        {
            card.Inspected = inspected;
            card.Invalidate();
        }
    }
    void UpdateCounter() => count.Text = inspected.HasValue
        ? $"Historik   ·   {inspected.Value:HH:mm:ss}   ·   {wall.Controls.Count} rutor" : counter;
    internal GhostWindow(Host host, GhostProfile profile) : base("Ghost Windows", 1008, 586)
    {
        this.host = host; this.profile = profile with { Tiles = profile.Tiles.ToArray() };
        title = Field(profile.Name, 192);
        title.MaxLength = 72;
        title.TextChanged += (_, _) => Text = "Ghost Windows    /    " + title.Text;
        Text = "Ghost Windows    /    " + profile.Name;
        ActionButton("Välj rutor", SelectTiles, true);
        columns = Choices(["Auto", "1 spalt", "2 spalter", "3 spalter", "4 spalter"], 102);
        columns.SelectedIndex = profile.Columns;
        ActionButton("Spara", SaveProfile);
        ActionButton("Öppna", Browse);
        ActionButton("Genväg…", Shortcut);
        tuck = ActionButton("Göm original", Toggle);
        Tools.SetFlowBreak(ActionButton("Ta bort vy", DeleteProfile), true);
        search = Tool(new InputFrame("", 248, "search", placeholder: "Sök namn, text eller värde")).Edit;
        search.AccessibleName = "Sök namn, text eller värde";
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
        counter = $"{shown.Length} / {profile.Tiles.Length} rutor" + (focus == null ? "" : "   ·   Kopplade till " + focus.Node.Name);
        if (!wall.Controls.Cast<Card>().Select(c => c.Tile).SequenceEqual(shown))
        {
            Inspect(null);
            wall.SuspendLayout();
            while (wall.Controls.Count > 0) wall.Controls[0].Dispose();
            foreach (var t in shown)
            {
                var card = new Card(host, t);
                card.MouseMove += (_, e) => Inspect(e.Button == MouseButtons.None ? card.TimeAt(e.Location) : null);
                card.MouseLeave += (_, _) => Inspect(null);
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
        UpdateCounter();
        foreach (Card c in wall.Controls) c.Invalidate();
        if (all.Length < profile.Tiles.Length) Status.Text = "En sparad källa saknas. Öppna Välj rutor för att byta ut den.";
        else if (shown.Length == 0) Status.Text = "Inga träffar. Välj rutor eller rensa filtret.";
        else if (Status.Text == "" || Status.Text.StartsWith("Inga träffar") || Status.Text.StartsWith("En sparad"))
            Status.Text = "Peka i en graf för att jämföra samma tid. Dubbelklick visar originalet. Dra för att byta plats. Högerklick visar fler verktyg.";
    }
    void LayoutTiles()
    {
        if (wall.Controls.Count == 0) return;
        int available = Math.Max(Px(240), wall.ClientSize.Width - wall.Padding.Horizontal - 2);
        int n = Math.Min(wall.Controls.Count, columns.SelectedIndex > 0 ? columns.SelectedIndex : Math.Clamp(available / Px(292), 1, 4));
        int rows = (wall.Controls.Count + n - 1) / n;
        var size = new Size(Math.Max(Px(211), available / n - Px(12)), Math.Clamp((wall.ClientSize.Height - Px(18)) / rows - Px(12), Px(184), Px(504)));
        foreach (Card c in wall.Controls) c.Size = size;
    }
    sealed class Card : Control
    {
        public readonly Tile Tile;
        readonly Host host;
        public Card(Host host, Tile t)
        {
            this.host = host; Tile = t; AccessibleName = t.Node.Name;
            BackColor = Ink; Margin = new((int)Math.Round(6 * t.DeviceDpi / 96d)); DoubleBuffered = ResizeRedraw = true; Cursor = Cursors.Hand;
        }
        internal DateTimeOffset? Inspected;
        float ScaleFactor => DeviceDpi / 96f;
        bool Axes => Height / ScaleFactor >= 275 && Width / ScaleFactor > 281;
        RectangleF Graph => Axes ? new(59, 121, Width / ScaleFactor - 84, Height / ScaleFactor - 206)
            : new(19, 104, Width / ScaleFactor - 42, Height / ScaleFactor - 164);
        internal DateTimeOffset? TimeAt(Point mouse)
        {
            if (Tile.IsDisposed || Tile.Node.Paused || (Tile.Feed?.Status ?? Tile.Status) != null ||
                Tile.Node.View == ViewMode.Image && Tile.Picture != null) return null;
            var data = Plot.Values(Tile);
            int i = Plot.Hit(data, Graph, new(mouse.X / ScaleFactor, mouse.Y / ScaleFactor));
            return i < 0 ? null : data[i].Time;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Tile.IsDisposed) return;
            var g = e.Graphics;
            var n = Tile.Node;
            var sample = Tile.State.Current;
            var fault = n.Paused ? "Pausad" : Tile.Feed?.Status ?? Tile.Status;
            var accent = Alarm(Tile) || fault != null ? Gold : n.Link == null ? Mint : Lilac;
            float dpi = DeviceDpi / 96f, w = Width / dpi, h = Height / dpi;
            Prepare(g, dpi);
            var p = PointToClient(Cursor.Position);
            bool over = ClientRectangle.Contains(p);
            Plate(g, new(.5f, .5f, w - 1, h - 1), Design.Panel, 13, over ? accent : Line);
            Plate(g, new(15, 14, 30, 30), Fade(accent, 25), 8);
            Glyph(g, n.Link != null ? "link" : n.View == ViewMode.Image ? "capture" : "chart", 21, 20, 18, accent);
            Write(g, n.Name, new(56, 10, w - 77, 38), White, 15, true);
            var middle = new RectangleF(18, 55, w - 36, h - 109);
            bool historical = false;
            if (fault != null) Write(g, fault, middle, Gold, 15, true, StringAlignment.Center);
            else if (n.View == ViewMode.Image && Tile.Picture is Bitmap b)
            {
                float factor = Math.Min(middle.Width / b.Width, middle.Height / b.Height);
                var bw = b.Width * factor; var bh = b.Height * factor;
                g.DrawImage(b, (w - bw) / 2, middle.Y + (middle.Height - bh) / 2, bw, bh);
            }
            else
            {
                var data = Plot.Values(Tile);
                historical = Inspected.HasValue && (data.Length > 0 || sample?.Number != null);
                var focus = Plot.Draw(g, data, Graph, accent, PointF.Empty, Axes, Inspected);
                if (historical)
                {
                    sample = data.Length == 1 && data[0].Time == Inspected ? data[0] : focus;
                }
                Write(g, sample?.Number?.ToString("N2") ?? sample?.Text ?? "—", middle with { Height = 43 }, historical ? accent : White, 32, true);
            }
            LineAt(g, Line, 17, h - 46, w - 17, h - 46);
            string status = historical ? sample == null ? "Saknar mätpunkt" : "Historik" :
                Inspected.HasValue && fault == null ? "Live" : n.Rule?.Summary ?? host.Describe(n);
            Write(g, status, new(17, h - 46, w - 110, 46), accent, 12.5f, true);
            Write(g, sample?.Time.ToString("HH:mm:ss") ?? "—", new(w - 95, h - 46, 77, 46), Muted, 12.5f, false, StringAlignment.Far);
        }
    }
}
