using System.Drawing.Drawing2D;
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
        ClientSize = new(236, 286);
        StartPosition = FormStartPosition.CenterScreen;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseDown += (_, e) => { if (e.Button == MouseButtons.Right || e.Y < 32 && e.X > 199) Close(); else { moved = false; drag = e.Location; } };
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
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color accent = mood switch { Mood.Faint => Muted, Mood.Panic => Color.FromArgb(255, 123, 111), Mood.Busy => Gold, Mood.Sleep => Lilac, _ => Mint };
        float t = Environment.TickCount64 % 600000 / 1000f;
        using var edge = new Pen(Line);
        g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        Design.Text(g, FocusTile.Node.Name, new(13, 0, 177, 34), Muted, 9, true);
        Design.Text(g, "×", new(207, 0, 24, 34), White, 14);
        var status = mood switch { Mood.Panic => "LARM", Mood.Sleep => "SOVER", Mood.Busy => "JOBBAR", Mood.Faint => "SAKNAR DATA", _ => "LUGN" };
        Design.Text(g, status, new(14, 206, 117, 30), accent, 8, true);
        Design.Text(g, FocusTile.State.Current?.Text ?? "—", new(118, 206, 102, 30), White, 10, true, TextFormatFlags.Right);
        using var band = new SolidBrush(Design.Panel);
        g.FillRectangle(band, 1, 241, Width - 2, 44);
        Design.Text(g, (focus?.Kind ?? "Bläck") + "    /    Varför?", new(14, 242, 210, 40), accent, 10, true);
        float speed = mood switch { Mood.Busy => 5f, Mood.Panic => 13f, Mood.Sleep => .7f, _ => 2.2f };
        float wave = MathF.Sin(t * speed);
        float x = 118 + (mood == Mood.Busy ? 36 * wave : mood == Mood.Panic ? 6 * wave : 4 * MathF.Sin(t * 1.5f));
        float y = mood == Mood.Faint ? 148 : mood == Mood.Sleep ? 140 + wave * 2 : 109 + wave * 7;
        using var shadow = new SolidBrush(Color.FromArgb(100, 0, 0, 0));
        g.FillEllipse(shadow, x - 54, 178, 108, 11);
        using var path = new GraphicsPath();
        path.AddEllipse(x - 100, y - 90, 200, 180);
        using var glow = new PathGradientBrush(path) { CenterColor = Color.FromArgb(75, accent), SurroundColors = [Color.Transparent] };
        g.FillPath(glow, path);
        g.TranslateTransform(x, y);
        if (mood == Mood.Faint) g.RotateTransform(76);
        float size = (float)swell;
        g.ScaleTransform(size * (1 - wave * .022f), size * (1 + wave * .03f) * (mood == Mood.Sleep ? .68f : 1f));
        using var line = new Pen(accent, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var dot = new SolidBrush(accent);
        using var dark = new SolidBrush(Color.FromArgb(15, 27, 42));
        for (int i = -3; i <= 3; i++)
        {
            float sway = 9 * MathF.Sin(t * speed + i * .88f);
            using var tail = new Pen(Color.FromArgb(175, accent), 6 - Math.Abs(i) * .65f) { EndCap = LineCap.Round };
            float end = i * 13 + sway, tip = 49 - Math.Abs(i) * 3 + 5 * MathF.Cos(t * speed + i);
            g.DrawBezier(tail, i * 10, 8, i * 17, 23, i * 13 - sway, 46, end, tip);
            g.FillEllipse(dot, end - 2, tip - 2, 4, 4);
        }
        g.DrawBezier(line, 0, -38, -2, -56, 8 + wave * 5, -52, 10 + wave * 6, -64);
        g.FillEllipse(dot, 6 + wave * 6, -68, 8, 8);
        using var body = new GraphicsPath();
        body.AddBezier(-48, 3, -50, -65, 49, -65, 48, 3);
        body.AddBezier(48, 3, 48, 39, -48, 39, -48, 3);
        using var skin = new LinearGradientBrush(new Point(0, -46), new Point(0, 32), accent, Color.FromArgb(34, 63, 105));
        g.FillPath(skin, body); g.DrawPath(line, body);
        g.FillEllipse(dark, -37, -27, 74, 46);
        using var highlight = new SolidBrush(Color.FromArgb(135, Color.White));
        g.FillEllipse(highlight, -20, -40, 15, 4);
        foreach (int sign in new[] { -1, 1 })
        {
            int eye = 15 * sign;
            if (mood == Mood.Faint)
            {
                g.DrawLine(line, eye - 4, -10, eye + 4, -2); g.DrawLine(line, eye - 4, -2, eye + 4, -10);
            }
            else if (mood == Mood.Sleep || t % 4 < .12f) g.DrawArc(line, eye - 6, -10, 12, 8, 10, 160);
            else
            {
                int h = mood == Mood.Panic ? 19 : 13;
                g.FillEllipse(dot, eye - 4, -6 - h / 2, 8, h);
                g.FillEllipse(Brushes.White, eye - 2, -10, 3, 3);
            }
        }
        if (mood == Mood.Panic) g.DrawEllipse(line, -3, 4, 6, 7);
        else if (mood != Mood.Faint) g.DrawArc(line, -5, 2, 10, 7, 5, 170);
    }
}
