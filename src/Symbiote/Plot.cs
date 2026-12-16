using System.Drawing.Drawing2D;
using static Symbiote.Design;
using static Symbiote.Canvas;

namespace Symbiote;

internal static class Plot
{
    internal static Reading[] Values(Tile tile) => tile.State.History.Where(r => r.Number is double n && double.IsFinite(n)).TakeLast(180).ToArray();

    static float X(Reading[] data, RectangleF area, int index)
    {
        long first = data[0].Time.UtcTicks, span = data[^1].Time.UtcTicks - first;
        return area.Left + area.Width * (span > 0
            ? (float)Math.Clamp((data[index].Time.UtcTicks - first) / (double)span, 0, 1) : index / (data.Length - 1f));
    }

    internal static int Hit(Reading[] data, RectangleF area, PointF p) =>
        data.Length < 2 || !area.Contains(p) ? -1 :
            Enumerable.Range(0, data.Length).MinBy(i => Math.Abs(X(data, area, i) - p.X));

    // The host gives all sensors in a sampling pass the same timestamp.
    // Avoid mixing observations from different passes when comparing cards.
    internal static int Match(Reading[] data, DateTimeOffset time) => Array.FindLastIndex(data, r => r.Time == time);

    internal static Reading? Draw(Graphics g, Reading[] data, RectangleF area, Color color, PointF mouse, bool axes = false, DateTimeOffset? at = null)
    {
        if (data.Length < 2 || area.Width < 30 || area.Height < 12) return null;
        double min = data.Min(n => n.Number!.Value), max = data.Max(n => n.Number!.Value);
        long span = data[^1].Time.UtcTicks - data[0].Time.UtcTicks;
        double scale = Math.Max(Math.Abs(min), Math.Abs(max));
        float Y(double value) => area.Bottom - area.Height * (min == max ? .5f :
            (float)((value / scale - min / scale) / (max / scale - min / scale)));
        if (axes)
        {
            for (int i = 0; i < 4; i++)
            {
                float y = area.Top + area.Height * i / 3;
                LineAt(g, Line, area.Left, y, area.Right, y);
                double number = min * (i / 3d) + max * ((3 - i) / 3d);
                if (min != max) Write(g, number.ToString("G4"), new(area.Left - 58, y - 11, 49, 22), Quiet, 11.5f, false, StringAlignment.Far);
                var time = data[0].Time.AddTicks(span * i / 3);
                Write(g, time.ToString("HH:mm:ss"), new(area.Left + (area.Width - 64) * i / 3, area.Bottom + 7, 64, 18), Quiet, 11.5f,
                    false, i == 0 ? StringAlignment.Near : i == 3 ? StringAlignment.Far : StringAlignment.Center);
            }
        }
        var points = data.Select((r, i) => new PointF(X(data, area, i), Y(r.Number!.Value))).ToArray();
        using var fill = new LinearGradientBrush(new PointF(0, area.Top - 2), new PointF(0, area.Bottom + 3), Fade(color, 70), Fade(color, 1));
        using var stroke = new Pen(color, axes ? 2.45f : 2) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        // Do not draw a line across a pause, missing source or sleep interval.
        int start = 0;
        for (int i = 1; i <= data.Length; i++)
        {
            if (i < data.Length && data[i].Time - data[i - 1].Time <= TimeSpan.FromSeconds(4)) continue;
            if (i - start > 1)
            {
                var section = points[start..i];
                g.FillPolygon(fill, [.. section, new PointF(section[^1].X, area.Bottom), new PointF(section[0].X, area.Bottom)]);
                g.DrawLines(stroke, section);
            }
            else Dot(g, points[start].X, points[start].Y, 1.8f, color);
            start = i;
        }
        int k = at.HasValue ? Match(data, at.Value) : Hit(data, area, mouse);
        if (k < 0 && at.HasValue) return null;
        bool hover = k >= 0;
        if (!hover) k = data.Length - 1;
        var end = points[k];
        if (hover) LineAt(g, Fade(color, 160), end.X, area.Top, end.X, area.Bottom);
        Dot(g, end.X, end.Y, axes ? 8 : 5, Fade(color, 54));
        Dot(g, end.X, end.Y, axes ? 4 : 2.6f, color);
        if (axes) Dot(g, end.X, end.Y, 1.9f, White);
        return hover ? data[k] : null;
    }
}

internal sealed class MonitorPanel : Control
{
    readonly Host host;
    internal Tile? Source;
    internal MonitorPanel(Host host)
    {
        this.host = host;
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Ink;
        AccessibleName = "Valt utsnitt";
        MouseMove += (_, _) => Invalidate();
        MouseLeave += (_, _) => Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float s = DeviceDpi / 96f, w = Width / s, h = Height / s;
        Prepare(g, s);
        if (Source is not { IsDisposed: false } t) return;
        Plate(g, new(.5f, .5f, w - 1, h - 1), Design.Panel, 16, Line);
        var r = t.State.Current;
        var fault = t.Node.Paused ? "Pausad" : t.Feed?.Status ?? t.Status;
        var accent = fault != null || t.Flash > DateTimeOffset.Now ? Gold : Mint;
        var label = fault != null ? "Vilar" : t.Node.Demo > 0 ? "Demo" : t.Node.Link != null ? "Beräknad" : "Live";
        float badge = label == "Beräknad" ? 90 : 70;
        Plate(g, new(22, 20, badge, 23), Fade(accent, 24), 11);
        Dot(g, 34, 31.5f, 3, accent);
        Write(g, label, new(44, 19, badge - 24, 24), accent, 12, true);
        Write(g, t.Node.Name, new(34 + badge, 14, w - 96 - badge, 34), White, 16, true);
        var cursor = PointToClient(Cursor.Position);
        var mouse = new PointF(cursor.X / s, cursor.Y / s);
        var data = Plot.Values(t);
        const float gap = 54;
        float bottom = h - gap;
        var body = new RectangleF(22, 54, w - 44, bottom - 68);
        if (fault != null)
            Write(g, fault, body, Gold, 18, true, StringAlignment.Center);
        else if (t.Node.View == ViewMode.Image && t.Picture is Bitmap b)
        {
            float factor = Math.Min(body.Width / b.Width, body.Height / b.Height);
            float bw = b.Width * factor, bh = b.Height * factor;
            g.DrawImage(b, (w - bw) / 2, body.Y + (body.Height - bh) / 2, bw, bh);
        }
        else if (data.Length < 2 || r?.Number == null || bottom < 182)
        {
            Write(g, r?.Text is { Length: > 0 } value ? value : "Väntar på värde", new(24, 56, w - 48, body.Height * .65f), White, 25, true);
            Write(g, !t.Node.Track ? "Historik av" : host.Describe(t.Node), new(24, bottom - 56, w - 48, 40), Muted, 13);
        }
        else
        {
            var hover = Plot.Draw(g, data, new(64, 121, w - 94, bottom - 161), accent, mouse, true);
            var point = hover ?? r;
            string value = point.Number?.ToString("N2") ?? "—";
            if (value.Length > 10) value = point.Number?.ToString("G5") ?? "—";
            float labelWidth = w < 420 ? 137 : 175;
            float size = Math.Clamp((w - labelWidth - 34) / (.59f * value.Length), 16, 37);
            Write(g, value, new(22, 46, w - labelWidth - 25, 58), White, size, true);
            Write(g, hover == null ? "Senast uppdaterad" : "Historiskt värde", new(w - labelWidth, 54, labelWidth - 23, 22), Muted, 12.5f, false, StringAlignment.Far);
            Write(g, point.Time.ToString("HH:mm:ss"), new(w - labelWidth, 75, labelWidth - 23, 22), hover == null ? White : accent, 14, true, StringAlignment.Far);
        }
        LineAt(g, Line, 1, bottom, w - 1, bottom);
    }
}
