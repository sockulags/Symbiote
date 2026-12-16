using System.Drawing.Drawing2D;

namespace Symbiote;

internal sealed partial class Creature
{
    readonly Host? host;
    readonly Tile[] watched;
    readonly Observer brain;
    bool moved, follow;
    long nextCheck, focusSince;
    int observedRevision;
    bool opened;
    Notice? focus, seen;
    readonly List<Notice> notes = [];
    Tile FocusTile => watched.FirstOrDefault(t => !t.IsDisposed && t.Node.Id == focus?.Id) ?? tile;
    internal Notice? FocusNote => focus;
    internal void Observe()
    {
        nextCheck = Environment.TickCount64 + 2200;
        var active = watched.Where(t => !t.IsDisposed && !t.Node.Paused).ToArray();
        notes.Clear();
        var histories = new Dictionary<Tile, Reading[]>();
        foreach (var t in active)
        {
            var id = t.Node.Id;
            if (t.State.Current is not Reading current) { notes.Add(new(id, "Saknar data", "Ingen aktuell mätning.", 5)); continue; }
            if (t.Flash > DateTimeOffset.Now) notes.Add(new(id, "Larm", t.Alerts.LastOrDefault()?.Value ?? "Rutan larmade nyss.", 9));
            if (t == tile && (reverse ? current.Number < warning : current.Number > warning))
                notes.Add(new(id, "Gränsvärde", $"{current.Number:G6} är {(reverse ? "under" : "över")} din gräns {warning}.", 8));
            if (React(current, false, false, false) is Mood.Panic or Mood.Faint)
                notes.Add(new(id, "Feltext", "Avläst text innehåller ett felord eller ett offlinebesked.", 7));
            if (!t.Node.Track) continue;
            var log = histories[t] = t.State.History.TakeLast(240).ToArray();
            notes.AddRange(Observer.Inspect(id, log));
        }
        if (Observer.Together(notes) is Notice pair) notes.Add(pair);
        var ids = histories.Keys.ToArray();
        for (int i = 0; i < ids.Length; i++)
            for (int j = i + 1; j < ids.Length; j++)
                if (Observer.Connection(ids[i].Node.Id, histories[ids[i]], ids[j].Node.Id, histories[ids[j]]) is Notice link) notes.Add(link);
        if (host?.Bulletin is Notice report && report != seen && active.Any(t => t.Node.Id == report.Id))
            notes.Add(report);
        var old = focus;
        if (host != null && observedRevision != host.Revision)
        {
            observedRevision = host.Revision;
            old = null;
        }
        focus = brain.Prioritize(notes);
        if (old?.Id != focus?.Id || old?.Kind != focus?.Kind)
        {
            if (old != null && !opened && Environment.TickCount64 - focusSince >= 10000 &&
                !notes.Any(n => n.Id == old.Id && n.Kind == old.Kind))
                brain.Passed(old);
            focusSince = Environment.TickCount64;
            opened = false;
        }
        if (follow && focus?.Partner is Guid other && old?.Partner != other) PointTo(FocusTile, other);
    }
    void MoveToFocus()
    {
        if (focus == null || !FocusTile.Visible) return;
        var r = FocusTile.Bounds;
        var area = Screen.FromRectangle(r).WorkingArea;
        int x = Math.Clamp(r.Right + Width + 8 < area.Right ? r.Right + 8 : r.Left - Width - 8, area.Left, Math.Max(area.Left, area.Right - Width));
        int y = Math.Clamp(r.Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
        int Step(int d) => Math.Sign(d) * Math.Min(38, (int)Math.Ceiling(Math.Abs(d) * .17));
        if (x != Left || y != Top) Location = new(Left + Step(x - Left), Top + Step(y - Top));
    }
    void PointTo(Tile first, Guid id)
    {
        if (!first.Visible || watched.FirstOrDefault(t => !t.IsDisposed && t.Visible && t.Node.Id == id) is not Tile second) return;
        var a = new Point(first.Left + first.Width / 2, first.Top + 20);
        var b = new Point(second.Left + second.Width / 2, second.Top + 20);
        new Tentacle(a, b).Show();
    }
    void Explain()
    {
        opened = true;
        var item = focus;
        var source = FocusTile;
        using var form = new Studio("Bläck");
        form.Caption(source.Node.Name + "    /    " + (item?.Kind ?? "Lägesrapport"), 40, Design.White);
        string Title(Guid id) => watched.FirstOrDefault(t => t.Node.Id == id)?.Node.Name ?? "";
        var text = item == null ? $"Jag följer {watched.Count(t => !t.IsDisposed)} rutor. Inget prioriterat just nu. Min gräns för {tile.Node.Name} är {(reverse ? "under" : "över")} {warning}." :
            (item.Partner is Guid id ? "Tillsammans med " + Title(id) + "\n" : "") + item.Reason;
        form.Caption(text, item?.Kind == "Evolution" ? 236 : 112);
        if (item != null)
        {
            if (item.Kind is "Evolution" or "Larmmönster") seen = item;
            if (item.Partner is Guid other) form.Button("Visa sambandet", () => PointTo(source, other));
            form.Button("Viktigt för mig", () => brain.Rate(item, true), true);
            form.Button("Visa mer sällan", () => brain.Rate(item, false));
            if (host != null) form.Button("Fråga rådet om detta", () => new CouncilWindow(host, null, text).Show());
        }
        if (item?.Kind != "Evolution" && host?.Boards.Where(b => b.Tiles.Contains(source.Node.Id))
            .OrderByDescending(b => watched.Count(t => b.Tiles.Contains(t.Node.Id))).FirstOrDefault() is GhostProfile profile)
            form.Button("Öppna Ghost   ·   " + profile.Name, () => host.OpenGhost(profile.Id));
        form.Button(follow ? "Stanna här" : "Följ det du ser", () => follow = !follow);
        form.Button("Glöm prioriteringar", () => brain.Forget());
        clock.Stop();
        try { form.ShowDialog(this); }
        finally { if (!IsDisposed) { Observe(); clock.Start(); } }
    }
}

internal sealed class Tentacle : Form
{
    readonly Point a, b;
    readonly System.Windows.Forms.Timer clock = new() { Interval = 35 };
    int frame;
    protected override bool ShowWithoutActivation => true;
    internal Tentacle(Point start, Point end)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        DoubleBuffered = TopMost = true;
        BackColor = TransparencyKey = Color.Fuchsia;
        Bounds = new(Math.Min(start.X, end.X) - 24, Math.Min(start.Y, end.Y) - 88,
            Math.Abs(end.X - start.X) + 48, Math.Abs(end.Y - start.Y) + 176);
        a = new(start.X - Left, start.Y - Top); b = new(end.X - Left, end.Y - Top);
        Shown += (_, _) => { Desktop.PassThrough(Handle, true); clock.Start(); };
        clock.Tick += (_, _) => { if (++frame > 90) Close(); else Invalidate(); };
        Disposed += (_, _) => clock.Dispose();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int bend = (int)(62 * Math.Sin(.09 * frame));
        using var stroke = new Pen(Design.Mint, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawBezier(stroke, a, new Point((a.X + b.X) / 2, a.Y + bend), new Point((a.X + b.X) / 2, b.Y - bend), b);
        foreach (var p in new[] { a, b }) e.Graphics.DrawEllipse(stroke, p.X - 8, p.Y - 8, 16, 16);
    }
}
