using static Symbiote.Canvas;
using static Symbiote.Design;

namespace Symbiote;

internal enum Mood { Happy, Busy, Sleep, Panic, Faint }

internal sealed partial class Creature : Form
{
    readonly Tile tile;
    readonly double warning;
    readonly bool reverse;
    readonly System.Windows.Forms.Timer clock = new() { Interval = 35 };
    Point? drag;
    long changed = Environment.TickCount64;
    string? last;
    double swell = 1, velocity;
    internal Creature(Tile tile, double warning, bool reverse, Host? host = null, Tile[]? extra = null, bool followInitially = false)
    {
        this.tile = tile; this.warning = warning; this.reverse = reverse;
        this.host = host; follow = followInitially;
        watched = [tile, .. extra ?? []];
        brain = host?.Attention ?? new Observer();
        Text = "Symbiote   ·   Bläck";
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Ink;
        DoubleBuffered = TopMost = true;
        ShowInTaskbar = false;
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new(248, 304);
        Cursor = Cursors.Hand;
        AccessibleName = "Bläck. Klicka för att visa lägesrapport. Tryck Esc för att stänga.";
        StartPosition = FormStartPosition.CenterScreen;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); else if (e.KeyCode == Keys.Enter) Explain(); };
        MouseDown += (_, e) => { if (e.Button == MouseButtons.Right || e.Y < 40 * DeviceDpi / 96 && e.X > Width - 42 * DeviceDpi / 96) Close(); else { moved = false; drag = e.Location; } };
        MouseUp += (_, e) =>
        {
            bool ask = drag.HasValue && !moved && e.Button == MouseButtons.Left;
            drag = null;
            if (ask && !IsDisposed) Explain();
        };
        MouseMove += (_, e) =>
        {
            if (drag is Point d && e.Button == MouseButtons.Left && (moved || Math.Abs(d.X - e.X) + Math.Abs(d.Y - e.Y) > 4))
            { moved = true; follow = false; Location = new(Cursor.Position.X - d.X, Cursor.Position.Y - d.Y); }
        };
        clock.Tick += (_, _) =>
        {
            if (tile.IsDisposed) { Close(); return; }
            if (Environment.TickCount64 >= nextCheck) Observe();
            if (follow && drag == null) MoveToFocus();
            if (tile.State.Current?.Text != last) { last = tile.State.Current?.Text; changed = Environment.TickCount64; }
            double target = .9 + .28 * Math.Clamp(Math.Abs(tile.State.Current?.Number ?? 0) / Math.Max(1, Math.Abs(warning)), 0, 1.3);
            velocity = (velocity + (target - swell) * .075) * .81; swell += velocity;
            Invalidate();
        };
        Shown += (_, _) => { Observe(); clock.Start(); };
        Disposed += (_, _) => clock.Dispose();
    }
    public static Mood React(Reading? reading, bool high, bool idle, bool alarm)
    {
        var text = reading?.Text ?? "";
        bool Word(params string[] words) => words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        if (reading == null || Word("offline", "unavailable", "downstream timeout")) return Mood.Faint;
        if (alarm || high || Word("failed", "misslyck", "error", "fel:")) return Mood.Panic;
        if (idle) return Mood.Sleep;
        if (Word("build", "deploy", "körs", "loading", "väntar")) return Mood.Busy;
        return Mood.Happy;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var val = tile.State.Current;
        var mood = React(val, reverse ? val?.Number < warning : val?.Number > warning, Environment.TickCount64 - changed > 16000, tile.Flash > DateTimeOffset.Now);
        if (focus is { Weight: >= 7 }) mood = Mood.Panic;
        else if (focus != null && mood is Mood.Happy or Mood.Sleep) mood = Mood.Busy;
        var g = e.Graphics;
        float scale = DeviceDpi / 96f;
        Prepare(g, scale);
        Color accent = mood switch { Mood.Faint => Muted, Mood.Panic => Color.FromArgb(255, 123, 111), Mood.Busy => Gold, Mood.Sleep => Lilac, _ => Mint };
        float t = Environment.TickCount64 % 600000 / 1000f;
        Plate(g, new(.5f, .5f, 247, 303), Color.FromArgb(16, 25, 38), 12, Fade(accent, 95));
        Artwork.SkyField(g, 248, 237, accent);
        Write(g, FocusTile.Node.Name, new(17, 4, 185, 34), White, 14, true);
        Glyph(g, "close", 214, 13, 16, Muted);
        Artwork.Jelly(g, 124, 122, 1.05f, t, mood, (float)swell);
        var status = mood switch { Mood.Panic => "Larm", Mood.Sleep => "Sover", Mood.Busy => "Jobbar", Mood.Faint => "Saknar data", _ => "Lugn" };
        Dot(g, 21, 230, 4, accent);
        Write(g, status, new(32, 212, 90, 36), accent, 13, true);
        Write(g, FocusTile.State.Current?.Text ?? "—", new(116, 212, 112, 36), White, 17, true, StringAlignment.Far);
        Plate(g, new(14, 255, 220, 35), Fade(accent, 22), 8, Fade(accent, 64));
        Write(g, focus == null ? "Fråga Bläck" : focus.Kind + "   ·   Varför?", new(22, 255, 188, 35), accent, 13.5f, true);
        Glyph(g, "right", 202, 263, 18, accent);
    }
}
