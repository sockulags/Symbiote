using System.Drawing.Drawing2D;
using System.Drawing.Text;
using static Symbiote.Design;

namespace Symbiote;

// All artwork and typography in this file use logical pixels. Native input controls
// retain the OS keyboard, caret, IME and accessibility behavior.
internal static class Canvas
{
    internal static readonly Color Sky = Color.FromArgb(103, 189, 255), Peach = Color.FromArgb(255, 166, 120),
        Rail = Color.FromArgb(17, 22, 33), Soft = Color.FromArgb(35, 44, 61), Quiet = Color.FromArgb(144, 158, 181);
    internal static Color Fade(Color c, int alpha) => Color.FromArgb(alpha, c);
    internal static void Prepare(Graphics g, float scale)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);
    }
    internal static GraphicsPath Round(RectangleF r, float rad)
    {
        var path = new GraphicsPath();
        float d = Math.Min(2 * rad, Math.Min(r.Width, r.Height));
        if (d < 1) { path.AddRectangle(r); return path; }
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    internal static void Plate(Graphics g, RectangleF r, Color bg, float radius = 9, Color? stroke = null)
    {
        if (r.Width < 1 || r.Height < 1) return;
        using var shape = Round(r, radius);
        using var brush = new SolidBrush(bg);
        g.FillPath(brush, shape);
        if (stroke is Color c) { using var pen = new Pen(c); g.DrawPath(pen, shape); }
    }
    internal static void Dot(Graphics g, float x, float y, float radius, Color c)
    {
        using var brush = new SolidBrush(c);
        g.FillEllipse(brush, x - radius, y - radius, radius * 2, radius * 2);
    }
    internal static void Glow(Graphics g, float x, float y, float w, float h, Color c)
    {
        using var ellipse = new GraphicsPath();
        ellipse.AddEllipse(x - w, y - h, 2 * w, 2 * h);
        using var glow = new PathGradientBrush(ellipse) { CenterColor = c, SurroundColors = [Fade(c, 0)] };
        g.FillPath(glow, ellipse);
    }
    internal static void LineAt(Graphics g, Color c, float x, float y, float xx, float yy)
    {
        using var pen = new Pen(c);
        g.DrawLine(pen, x, y, xx, yy);
    }
    internal static void Write(Graphics g, string? text, RectangleF rect, Color color, float px = 14, bool bold = false,
        StringAlignment align = StringAlignment.Near, bool wrap = false)
    {
        if (rect.Width < 2 || rect.Height < 2 || string.IsNullOrEmpty(text)) return;
        using var face = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = align,
            LineAlignment = wrap ? StringAlignment.Near : StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap
        };
        g.DrawString(text, face, brush, rect, format);
    }
    internal static void Brand(Graphics g, float x, float y, float size)
    {
        var state = g.Save();
        g.TranslateTransform(x, y); g.ScaleTransform(size / 40, size / 40);
        using var glow = new LinearGradientBrush(new Point(5, 5), new Point(32, 34), Color.FromArgb(132, 255, 211), Color.FromArgb(43, 207, 204));
        using var stroke = new Pen(glow, 3.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(stroke, 2, 20, 10, 4, 29, 4, 38, 20);
        g.DrawBezier(stroke, 2, 20, 11, 36, 30, 36, 38, 20);
        g.FillEllipse(glow, 13, 13, 14, 14);
        Dot(g, 22.5f, 17.5f, 2, White);
        g.Restore(state);
    }
    internal static void Glyph(Graphics g, string icon, float x, float y, float size, Color color)
    {
        var save = g.Save();
        g.TranslateTransform(x, y); g.ScaleTransform(size / 24, size / 24);
        using var pen = new Pen(color, 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        void L(float x1, float y1, float x2, float y2) => g.DrawLine(pen, x1, y1, x2, y2);
        void Rect(float a, float b, float w, float h) { using var p = Round(new(a, b, w, h), 2); g.DrawPath(pen, p); }
        void Circle(float a, float b, float r) => g.DrawEllipse(pen, a - r, b - r, 2 * r, 2 * r);
        void Lines(params PointF[] p) => g.DrawLines(pen, p);
        switch (icon)
        {
            case "grid": Rect(3, 3, 7, 7); Rect(14, 3, 7, 7); Rect(3, 14, 7, 7); Rect(14, 14, 7, 7); break;
            case "tools":
                Lines(new(2, 7), new(12, 2), new(22, 7), new(12, 12), new(2, 7));
                foreach (int i in new[] { 12, 17 }) Lines(new(2, i), new(12, i + 5), new(22, i));
                break;
            case "star-fill":
            case "star":
                var pts = Enumerable.Range(0, 10).Select(i => { float a = i * MathF.PI / 5, r = i % 2 == 0 ? 10.4f : 5.2f; return new PointF(12 + MathF.Sin(a) * r, 12 - MathF.Cos(a) * r); }).ToArray();
                if (icon == "star-fill") { using var fill = new SolidBrush(color); g.FillPolygon(fill, pts); }
                g.DrawPolygon(pen, pts); break;
            case "search": Circle(10, 10, 7); L(15, 15, 21, 21); break;
            case "info": Circle(12, 12, 9); L(12, 11, 12, 16); Dot(g, 12, 7.5f, 1.15f, color); break;
            case "plus": L(4, 12, 20, 12); L(12, 4, 12, 20); break;
            case "min": L(5, 12, 19, 12); break;
            case "max": Rect(5, 5, 14, 14); break;
            case "restore": Rect(4, 8, 12, 12); Lines(new(8, 5), new(8, 4), new(20, 4), new(20, 16), new(19, 16)); break;
            case "close": L(5, 5, 19, 19); L(19, 5, 5, 19); break;
            case "chevron": Lines(new(6, 9), new(12, 15), new(18, 9)); break;
            case "right": L(3, 12, 20, 12); Lines(new(13, 5), new(20, 12), new(13, 19)); break;
            case "open": Lines(new(6, 18), new(18, 6), new(8, 6)); L(18, 6, 18, 16); break;
            case "play": Lines(new(6, 3), new(20, 12), new(6, 21), new(6, 3)); break;
            case "pause": L(8, 5, 8, 19); L(16, 5, 16, 19); break;
            case "more": for (int i = 5; i < 24; i += 7) Dot(g, i, 12, 1.8f, color); break;
            case "rule": g.DrawBezier(pen, 3, 17, 8, 13, 2, 4, 12, 4); g.DrawBezier(pen, 21, 17, 16, 13, 22, 4, 12, 4); L(3, 17, 21, 17); L(12, 2, 12, 4); g.DrawArc(pen, 9, 16, 6, 5, 25, 130); break;
            case "link": Circle(5, 17, 3); Circle(19, 7, 3); g.DrawBezier(pen, 8, 17, 16, 17, 8, 7, 16, 7); break;
            case "chart": Lines(new(2, 15), new(7, 15), new(10, 5), new(14, 20), new(17, 10), new(19, 13), new(22, 13)); break;
            case "code": Lines(new(7, 6), new(1, 12), new(7, 18)); Lines(new(17, 6), new(23, 12), new(17, 18)); L(14, 4, 10, 20); break;
            case "network": Circle(12, 5, 3); Circle(5, 18, 3); Circle(19, 18, 3); L(7, 15, 11, 8); L(17, 15, 13, 8); L(8, 18, 16, 18); break;
            case "window": Rect(2, 3, 20, 18); L(2, 9, 22, 9); L(10, 9, 10, 21); break;
            case "capture": Rect(6, 6, 12, 12); foreach (int k in new[] { 0, 1, 2, 3 }) { Lines(new(2, 7), new(2, 2), new(7, 2)); g.TranslateTransform(24, 0); g.RotateTransform(90); } break;
            case "stack": Rect(3, 8, 13, 13); Lines(new(8, 5), new(8, 3), new(21, 3), new(21, 16), new(19, 16)); break;
            case "sliders": L(2, 7, 6, 7); L(12, 7, 22, 7); L(2, 17, 12, 17); L(18, 17, 22, 17); Circle(9, 7, 3); Circle(15, 17, 3); break;
            case "clock": Circle(12, 12, 9); L(12, 6, 12, 12); L(12, 12, 16, 15); break;
            case "users": Circle(9, 8, 4); g.DrawArc(pen, 2, 14, 14, 12, 180, 180); g.DrawArc(pen, 12, 4, 8, 8, 290, 143); g.DrawArc(pen, 8, 14, 14, 12, 285, 75); break;
            case "brush": g.DrawBezier(pen, 8, 14, 4, 12, 6, 19, 2, 21); g.DrawBezier(pen, 2, 21, 11, 22, 12, 19, 10, 16); Lines(new(7, 13), new(18, 2), new(22, 6), new(11, 17), new(7, 13)); break;
            case "dna": g.DrawBezier(pen, 4, 2, 4, 12, 20, 12, 20, 22); g.DrawBezier(pen, 20, 2, 20, 12, 4, 12, 4, 22); L(5, 5, 19, 5); L(5, 19, 19, 19); break;
            case "database": g.DrawEllipse(pen, 4, 3, 16, 6); L(4, 6, 4, 18); L(20, 6, 20, 18); g.DrawArc(pen, 4, 9, 16, 6, 0, 180); g.DrawArc(pen, 4, 15, 16, 6, 0, 180); break;
            case "trend": Lines(new(2, 18), new(8, 11), new(13, 15), new(22, 5), new(15, 5)); L(22, 5, 22, 12); break;
            case "pet": g.DrawEllipse(pen, 3, 5, 18, 13); Dot(g, 9, 11, 1.25f, color); Dot(g, 15, 11, 1.25f, color); for (int i = 6; i <= 18; i += 4) L(i, 18, i - 1, 21); break;
            default: Brand(g, 0, 0, 24); break;
        }
        g.Restore(save);
    }
}

// A real button retains focus cues, accessibility, mnemonics and Enter/Space activation.
internal sealed class PaintedButton : Button
{
    readonly Action<Graphics, int, int, bool> draw;
    bool hover, down;
    internal PaintedButton(string label, Action click, Action<Graphics, int, int, bool> draw)
    {
        this.draw = draw;
        AccessibleName = label;
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        DoubleBuffered = ResizeRedraw = true; Cursor = Cursors.Hand;
        Click += (_, _) => click();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; base.OnMouseUp(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        float scale = DeviceDpi / 96f;
        Canvas.Prepare(g, scale);
        int w = (int)Math.Round(Width / scale), h = (int)Math.Round(Height / scale);
        if (down && hover) g.TranslateTransform(0, 1);
        draw(g, w, h, Enabled && hover);
        if (Focused && ShowFocusCues) Canvas.Plate(g, new(1, 1, w - 3, h - 3), Color.Transparent, 8, Mint);
    }
    internal static PaintedButton ActionKey(string name, Action action, bool primary = false, string icon = "")
    {
        PaintedButton? button = null;
        button = new(name, action, (g, w, h, hot) =>
        {
            bool enabled = button!.Enabled;
            var fg = !enabled ? Canvas.Quiet : primary ? Ink : White;
            Canvas.Plate(g, new(.5f, .5f, w - 1, h - 1), primary && enabled ? (hot ? Color.FromArgb(138, 255, 225) : Mint) :
                hot ? Line : Canvas.Soft, 8, primary && enabled ? null : Line);
            if (icon != "") Canvas.Glyph(g, icon, 13, h / 2f - 9, 18, fg);
            int dx = icon == "" ? 0 : 24;
            Canvas.Write(g, button.Text, new(dx + 4, 0, w - dx - 8, h), fg, 13.5f, true, StringAlignment.Center);
        })
        { Text = name, UseMnemonic = false };
        return button;
    }
}
