using System.Drawing.Drawing2D;
using static Symbiote.Design;
using static Symbiote.Canvas;

namespace Symbiote;

internal static class Artwork
{
    static LinearGradientBrush Wash(float y, float y2, Color top, Color bottom) =>
        new(new PointF(0, y), new PointF(0, y2), top, bottom) { WrapMode = WrapMode.TileFlipXY };
    static void Star(Graphics g, float x, float y, float r, Color c)
    {
        using var brush = new SolidBrush(c);
        g.FillPolygon(brush, new PointF[] { new(x,y-r), new(x+.2f*r,y-.2f*r), new(x+.8f*r,y), new(x+.2f*r,y+.2f*r),
            new(x,y+r),new(x-.2f*r,y+.2f*r),new(x-.8f*r,y),new(x-.2f*r,y-.2f*r) });
    }
    internal static void SkyField(Graphics g, int w, int h, Color tone)
    {
        var random = new Random(632);
        for (int i = 0; i < w * h / 1000; i++)
        {
            float x = random.Next(w), y = random.Next(h);
            Dot(g, x, y, random.Next(4, 13) / 10f, Fade(tone, random.Next(35, 145)));
        }
        // Contour lines around the companion.
        for (int i = 0; i < 10; i++)
        {
            using var pen = new Pen(Fade(tone, 36 - 3 * i), .85f);
            g.DrawBezier(pen, -8, .74f * h + i * 6, .32f * w, .2f * h + i * 11, .56f * w, 1.08f * h + i * 4, w + 8, .34f * h + i * 5);
        }
    }

    // Bläck's body is built in a local coordinate system, independent of the window scale.
    internal static void Jelly(Graphics g, float cx, float cy, float scale, float time, Mood mood = Mood.Happy, float breath = 1)
    {
        var saved = g.Save();
        g.TranslateTransform(cx, cy); g.ScaleTransform(scale, scale);
        Color tint = mood switch { Mood.Panic => Color.FromArgb(255, 132, 119), Mood.Faint => Muted, Mood.Busy => Gold, Mood.Sleep => Lilac, _ => Mint };
        Color deep = mood == Mood.Happy ? Color.FromArgb(0, 112, 136) : Color.FromArgb(75, 68, 124);
        float speed = mood switch { Mood.Busy => 4, Mood.Sleep => .65f, Mood.Panic => 10, _ => 2.3f };
        float v = time * speed;
        float wave = MathF.Sin(v);
        Glow(g, 0, 66, 65, 9, Fade(tint, 68));
        Glow(g, 0, 65, 41, 4, Fade(tint, 90));
        Glow(g, 0, 0, 124, 104, Fade(tint, 51));
        Star(g, -77, -22, 5, Fade(tint, 145)); Star(g, 64, -53, 7, Fade(White, 205)); Star(g, 82, 18, 4, Fade(tint, 200));
        g.TranslateTransform(mood == Mood.Panic ? wave * 3 : 0, (mood == Mood.Sleep ? 19 : -2) + wave * 3);
        if (mood == Mood.Faint) g.RotateTransform(70);
        g.ScaleTransform(breath * (1 - .013f * wave), breath * (1 + .018f * wave) * (mood == Mood.Sleep ? .75f : 1));
        using var stroke = new Pen(Fade(tint, 200), 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(stroke, 1, -29, -3, -55, 19, -45, 15 + wave * 4, -61);
        Glow(g, 15 + wave * 4, -61, 18, 18, Fade(tint, 134));
        Dot(g, 15 + wave * 4, -61, 5, tint); Dot(g, 14 + wave * 4, -63, 1.8f, White);
        for (int i = -3; i <= 3; i++)
        {
            int k = Math.Abs(i);
            float sway = MathF.Sin(v + i * .94f);
            float end = i * 15 + sway * 6, tip = 53 - k * 4 + 5 * MathF.Cos(v + i);
            if (k == 3) { end = i * 20 + 5 * sway; tip -= 20; }
            using var leg = new GraphicsPath();
            if (k == 3) leg.AddBezier(i * 10, 8, i * 17, 30, end - 6 * i + sway * 9, tip + 13, end, tip);
            else leg.AddBezier(i * 10, 8, i * 16, 29, end + sway * 6, tip - 6, end, tip);
            using var gel = Wash(16, 54, deep, tint);
            using var basePen = new Pen(gel, k == 3 ? 9 : 11) { EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawPath(basePen, leg);
            using var shine = new Pen(Fade(tint, 120), 2) { EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.TranslateTransform(-1.5f, -1); g.DrawPath(shine, leg); g.TranslateTransform(1.5f, 1);
            Dot(g, end, tip, 3.8f, tint); Dot(g, end - 1, tip - 1, 1.7f, White);
        }
        using var shell = new GraphicsPath();
        shell.AddBezier(-49, 2, -49, -59, 49, -59, 49, 2);
        shell.AddBezier(49, 2, 49, 42, -49, 42, -49, 2);
        using var jelly = Wash(-47, 34, tint, deep);
        g.FillPath(jelly, shell);
        using var rim = new PathGradientBrush(shell) { CenterColor = Fade(tint, 0), SurroundColors = [Fade(tint, 175)], FocusScales = new PointF(.72f, .62f) };
        g.FillPath(rim, shell);
        g.DrawPath(stroke, shell);
        using var reflection = new Pen(Fade(White, 176), 3.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawBezier(reflection, -33, -25, -29, -30, -24, -33, -17, -34);
        Dot(g, -10, -36, 2, White);
        using var glass = Round(new(-39, -21, 78, 43), 21);
        using var shade = Wash(-21, 22, Color.FromArgb(9, 24, 46), Color.FromArgb(17, 46, 68));
        g.FillPath(shade, glass);
        using var lip = new Pen(Fade(White, 65), 1.2f);
        g.DrawPath(lip, glass);
        foreach (int side in new[] { -1, 1 })
        {
            int x = side * 17;
            Glow(g, x, -2, 18, 17, Fade(tint, 56));
            if (mood == Mood.Sleep || time % 4.5f < .105f) g.DrawArc(stroke, x - 6, -6, 12, 8, 5, 170);
            else if (mood == Mood.Faint) { g.DrawLine(stroke, x - 4, -6, x + 4, 2); g.DrawLine(stroke, x - 4, 2, x + 4, -6); }
            else
            {
                using var eye = new SolidBrush(tint);
                g.FillEllipse(eye, x - 4.5f, -10, 9, mood == Mood.Panic ? 19 : 15);
                Dot(g, x - 1.6f, -6.8f, 2, White);
            }
            Glow(g, side * 27, 6, 9, 5, Color.FromArgb(130, 255, 140, 171));
        }
        if (mood == Mood.Panic) g.DrawEllipse(stroke, -3, 4, 6, 7);
        else if (mood != Mood.Faint) g.DrawArc(stroke, -5, 1, 10, 8, 5, 170);
        g.Restore(saved);
    }

    internal static void Cover(Graphics g, int w, int h, string icon, Color accent)
    {
        var state = g.Save();
        g.SetClip(new RectangleF(0, 0, w, h), CombineMode.Intersect);
        float scale = Math.Min(w / 245f, h / 96f);
        Glow(g, w * .52f, h * .48f, w * .7f, h * 1.1f, Fade(accent, 40));
        for (int i = 11; i < w; i += 14)
            for (int j = 10; j < h; j += 14) Dot(g, i, j, .8f, Fade(accent, 40));
        g.TranslateTransform(w / 2f, h / 2f); g.ScaleTransform(scale, scale);
        if (icon == "window")
        {
            // Three offset glass panels, each with its own miniature chart.
            g.RotateTransform(-8);
            for (int j = 2; j >= 0; j--)
            {
                var rect = new RectangleF(-60 + j * 24, -25 - j * 4, 76, 58);
                using var shape = Round(rect, 7);
                using var face = Wash(rect.Top, rect.Bottom, Color.FromArgb(36, 74 + j * 9, 94 + j * 9), Color.FromArgb(23, 39, 65));
                using var border = new Pen(Fade(accent, 235 - j * 57), 1.35f);
                g.FillPath(face, shape);
                g.DrawPath(border, shape);
                for (int k = 0; k < 3; k++) Dot(g, rect.Left + 7 + 5 * k, rect.Top + 7, 1.1f, accent);
                LineAt(g, Fade(accent, 74), rect.Left + 1, rect.Top + 14, rect.Right - 1, rect.Top + 14);
                var pts = new[] { 15, 11, 17, 7, 12, 26, 18, 22, 14 };
                g.DrawLines(border, pts.Select((y, i) => new PointF(rect.Left + 7 + i * 7.7f, rect.Bottom - 5 - pts[(i + j) % pts.Length])).ToArray());
            }
        }
        else if (icon == "trend")
        {
            // A pair of evolving waveforms with samples and a highlighted prediction.
            for (int layer = 0; layer < 9; layer++)
            {
                using var p = new Pen(Fade(accent, layer == 0 ? 245 : 128 - layer * 14), layer == 0 ? 2.5f : 1.2f) { LineJoin = LineJoin.Round };
                var points = Enumerable.Range(0, 161).Select(i =>
                {
                    float t = i / 160f;
                    return new PointF(i - 80, (float)(16 - 40 * t + 14 * Math.Sin(4 * Math.PI * t + layer * .26) + 5 * Math.Sin(8 * Math.PI * t)) + layer * 3);
                }).ToArray();
                g.DrawLines(p, points);
                if (layer == 0)
                    foreach (var i in new[] { 0, 48, 93, 135, 160 })
                    {
                        var xy = points[i];
                        Glow(g, xy.X, xy.Y, 12, 12, Fade(accent, 171));
                        Dot(g, xy.X, xy.Y, 3.6f, accent); Dot(g, xy.X, xy.Y, 1.65f, White);
                    }
            }
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 51, y = i == 1 ? -11 : 9;
                var local = g.Save();
                g.TranslateTransform(x, y); g.RotateTransform((i - 1) * 11);
                using var bubble = Round(new(-23, -19, 46, 36), 10);
                using var tail = new GraphicsPath();
                tail.AddPolygon(new PointF[] { new(-11, 14), new(-13, 24), new(1, 14) });
                using var face = Wash(-19, 24, Fade(accent, 95), Fade(accent, 12));
                using var edge = new Pen(accent, 1.4f);
                g.FillPath(face, bubble); g.FillPath(face, tail);
                g.DrawPath(edge, bubble); g.DrawLines(edge, new PointF[] { new(-11, 17), new(-13, 24), new(-3, 17) });
                if (i == 1) Star(g, 0, -1, 12, accent);
                else for (int j = -1; j < 2; j++) Dot(g, j * 8, -1, 2.1f, accent);
                g.Restore(local);
            }
        }
        Star(g, -89, -18, 4, Fade(White, 185)); Star(g, 87, 20, 5, Fade(accent, 170));
        g.Restore(state);
    }
}
