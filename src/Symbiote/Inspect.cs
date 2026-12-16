using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using static Symbiote.Design;

namespace Symbiote;

internal static class Instruments
{
    internal static double? Measure(Bitmap b, Calibration c)
    {
        var ink = Color.FromArgb(c.Color);
        double x = c.X * b.Width, y = c.Y * b.Height;
        double sx = c.StartX * b.Width, sy = c.StartY * b.Height;
        double ex = c.EndX * b.Width, ey = c.EndY * b.Height;
        bool Match(double px, double py)
        {
            if (px < 0 || px >= b.Width || py < 0 || py >= b.Height) return false;
            var col = b.GetPixel((int)px, (int)py);
            return Math.Abs(ink.R - col.R) + Math.Abs(ink.G - col.G) + Math.Abs(ink.B - col.B) < 105;
        }
        double fraction;
        if (c.Dial)
        {
            double from = Calibration.Angle(sx - x, sy - y);
            double span = c.Span(from, Calibration.Angle(ex - x, ey - y));
            double r = Math.Sqrt(Math.Pow(sx - x, 2) + Math.Pow(sy - y, 2));
            if (span < 5 || r < 8) return null;
            int[] scores = new int[361];
            for (int i = 0; i <= 360; i++)
            {
                double angle = (from + (c.Clockwise ? 1 : -1) * span * i / 360) * Math.PI / 180;
                double dx = Math.Cos(angle) * r / 100, dy = Math.Sin(angle) * r / 100;
                for (int j = 22; j <= 85; j += 2) if (Match(x + j * dx, y + j * dy)) scores[i]++;
            }
            int peak = scores.Max();
            if (peak < 13) return null;
            var best = Enumerable.Range(0, 361).Where(i => scores[i] >= peak - 2).ToArray();
            if (best[^1] - best[0] > 35) return null;
            fraction = best.Average() / 360;
        }
        else
        {
            if (Math.Abs(sx - ex) + Math.Abs(sy - ey) < 8) return null;
            int filled = 0;
            for (int i = 0; i < 200; i++)
            {
                double t = (i + .5) / 200;
                if (Match(sx + (ex - sx) * t, sy + (ey - sy) * t)) filled++;
            }
            fraction = filled / 200d;
        }
        return Math.Round(c.Min + (c.Max - c.Min) * fraction, 2);
    }
}

internal sealed class Inspect : Bench
{
    readonly Bitmap image;
    readonly Surface view;
    readonly ComboBox mode;
    readonly TextBox options, tableName, search;
    readonly List<Point> points = [];
    readonly List<Rectangle> marks = [];
    readonly List<double> cuts = [];
    readonly Tile? tile;
    readonly Host host;
    readonly Rectangle origin;
    readonly Label tip;
    readonly Button infer;
    Point? start;
    Rectangle selection;
    Scan? scan;

    internal Inspect(Host host, Bitmap image, Rectangle origin, Tile? tile, int tool = 0)
        : base("Freeze   ·   Stitch   ·   Lab", 1070, 690)
    {
        this.image = image;
        this.tile = tile;
        this.host = host;
        this.origin = origin;
        mode = Choices(["Frys & markera", "Anteckna", "Stitch", "Mätare medurs", "Mätare moturs", "Stapelmätare"], 164);
        search = Field("", 118);
        search.PlaceholderText = "Sök text";
        search.TextChanged += (_, _) => view!.Invalidate();
        ActionButton("Kopiera text", () => { var txt = SelectedText(); if (txt.Length > 0) Clipboard.SetText(txt); });
        ActionButton("Spara PNG", SaveImage);
        ActionButton("Nytt utsnitt", Live);
        ActionButton("Ångra", () => { if (marks.Count > 0) marks.RemoveAt(marks.Count - 1); view!.Invalidate(); });
        Tools.SetFlowBreak(Tools.Controls[^1], true);
        tableName = Field("Data", 120);
        options = Field("", 285);
        infer = ActionButton("Läs rubriker", () =>
        {
            if (scan == null || scan.Words.Length == 0) throw new InvalidOperationException("Vänta på OCR. Ingen text hittades.");
            if (cuts.Count == 0) cuts.AddRange(scan.Suggest());
            options.Text = string.Join(",", scan.Lines(cuts.ToArray())[0].Cells);
            view!.Invalidate();
        });
        ActionButton("Använd", Apply, true);
        ActionButton("Nollställ", Reset);
        tip = Tool(new Label { AutoSize = true, ForeColor = Lilac, Padding = new Padding(5, 6, 0, 0) });
        view = Body(new Surface());
        view.Paint += Draw;
        view.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) start = view.Pixel(image, e.Location); };
        view.MouseMove += (_, e) =>
        {
            var p = view.Pixel(image, e.Location);
            if (start.HasValue && mode.SelectedIndex < 2) { selection = RegionOf(start.Value, p); view.Invalidate(); }
            Status.Text = $"{p.X}, {p.Y}    #{image.GetPixel(p.X, p.Y).ToArgb() & 0xffffff:X6}      {selection.Width} × {selection.Height} px      {SelectedText()}";
        };
        view.MouseUp += (_, e) => { if (start != null) ClickImage(view.Pixel(image, e.Location)); start = null; };
        mode.SelectedIndexChanged += (_, _) => Reset();
        mode.SelectedIndex = tool;
        Reset();
        Shown += async (_, _) =>
        {
            try
            {
                using var copy = (Bitmap)image.Clone();
                var result = await Task.Run(() => Vision.Scan(copy));
                if (IsDisposed) return;
                scan = result;
                Status.Text = scan.Text;
                view.Invalidate();
            }
            catch (Exception e) { if (!IsDisposed) Status.Text = e.Message; }
        };
        Disposed += (_, _) => image.Dispose();
    }

    static Rectangle RegionOf(Point a, Point b) => Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X) + 1, Math.Max(a.Y, b.Y) + 1);
    void Reset()
    {
        points.Clear(); cuts.Clear(); selection = Rectangle.Empty;
        options.Visible = mode.SelectedIndex >= 2;
        options.PlaceholderText = "Kolumner, t.ex. Id,Kund,Pris";
        options.Text = mode.SelectedIndex >= 3 ? "0,100" : "";
        infer.Visible = tableName.Visible = mode.SelectedIndex == 2;
        tip.Text = mode.SelectedIndex switch
        {
            0 => "Dra för att mäta. Sök eller kopiera text i området.",
            1 => "Dra för att rita ramar. Spara som PNG.",
            2 => "Klicka mellan kolumner. Skriv rubriker med komma.",
            5 => "Klicka på start, slut och sedan fyllnadsfärgen.",
            _ => "Klicka på centrum, min, max och visarens färg."
        };
        view.Invalidate();
    }

    void ClickImage(Point p)
    {
        if (mode.SelectedIndex < 2)
        {
            selection = RegionOf(start!.Value, p);
            if (mode.SelectedIndex == 1) { marks.Add(selection); selection = Rectangle.Empty; }
        }
        else if (mode.SelectedIndex == 2)
        {
            double x = (double)p.X / image.Width;
            if (cuts.RemoveAll(c => Math.Abs(c - x) < .008) == 0) cuts.Add(x);
            cuts.Sort();
        }
        else points.Add(p);
        view.Invalidate();
    }
    Rectangle Box(Word w) => new((int)(w.X * image.Width), (int)(w.Y * image.Height), (int)(w.Width * image.Width), (int)(w.Height * image.Height));
    string SelectedText() => scan == null ? "" : selection.IsEmpty ? scan.Text : string.Join(" ", scan.Words.Where(w => selection.IntersectsWith(Box(w))).Select(w => w.Text));
    void Draw(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        var r = view.Fit(image);
        g.DrawImage(image, r);
        g.TranslateTransform(r.X, r.Y);
        g.ScaleTransform((float)r.Width / image.Width, (float)r.Height / image.Height);
        using var pen = new Pen(Mint, Math.Max(1f, 2f * image.Width / r.Width));
        foreach (var m in marks) g.DrawRectangle(pen, m);
        if (!selection.IsEmpty) g.DrawRectangle(pen, selection);
        if (scan != null && search.Text.Length > 0)
            foreach (var word in scan.Words.Where(w => w.Text.Contains(search.Text, StringComparison.OrdinalIgnoreCase))) g.DrawRectangle(pen, Box(word));
        pen.Color = Color.DeepPink;
        foreach (double c in cuts) g.DrawLine(pen, (int)(c * image.Width), 0, (int)(c * image.Width), image.Height);
        foreach (var point in points) g.DrawEllipse(pen, point.X - 4, point.Y - 4, 8, 8);
        if (points.Count >= 2) g.DrawLine(pen, points[0], points[1]);
        if (points.Count >= 3 && mode.SelectedIndex != 5) g.DrawLine(pen, points[0], points[2]);
    }
    void SaveImage()
    {
        using var save = new SaveFileDialog { Filter = "PNG|*.png", FileName = "Freeze" };
        if (save.ShowDialog() != DialogResult.OK) return;
        using var copy = new Bitmap(image);
        using (var g = Graphics.FromImage(copy))
        using (var pen = new Pen(Color.DeepPink, 3)) foreach (var m in marks) g.DrawRectangle(pen, m);
        using var crop = copy.Clone(selection.IsEmpty ? new Rectangle(Point.Empty, copy.Size) : selection, PixelFormat.Format32bppArgb);
        crop.Save(save.FileName, ImageFormat.Png);
    }
    void Live()
    {
        if (selection.Width < 8 || selection.Height < 8 || origin.IsEmpty) throw new InvalidOperationException("Välj ett område på minst 8 × 8.");
        var area = new Rectangle(origin.X + selection.X * origin.Width / image.Width, origin.Y + selection.Y * origin.Height / image.Height,
            selection.Width * origin.Width / image.Width, selection.Height * origin.Height / image.Height);
        Hide();
        try { host.FromArea(area); Close(); }
        catch { Show(); throw; }
    }

    void Apply()
    {
        if (mode.SelectedIndex < 2) { Live(); return; }
        if (mode.SelectedIndex == 2)
        {
            if (scan == null) throw new InvalidOperationException("Vänta på OCR.");
            var headers = options.Text.Split(',', StringSplitOptions.TrimEntries);
            if (headers.Length != cuts.Count + 1) throw new InvalidOperationException("Antal rubriker ska motsvara antal kolumner.");
            var sheet = new Sheet(tableName.Text.Trim(), headers);
            sheet.Ingest(scan.Lines(cuts.ToArray()));
            if (tile != null && !tile.IsDisposed) { tile.Node.Ocr = true; host.Save(); }
            host.Tables().Add(new Binding(sheet, tile, cuts.ToArray()));
            Close(); return;
        }
        if (tile == null || tile.IsDisposed) throw new InvalidOperationException("Starta Lab från ett levande utsnitt.");
        bool dial = mode.SelectedIndex != 5;
        if (points.Count != (dial ? 4 : 3)) throw new InvalidOperationException("Kontrollera antalet punkter. Nollställ för att börja om.");
        var limits = options.Text.Split(',');
        if (limits.Length != 2 || Numbers.Extract(limits[0]) is not double min || Numbers.Extract(limits[1]) is not double max || min == max)
            throw new InvalidOperationException("Ange min,max. Använd punkt för decimal.");
        var a = points[dial ? 1 : 0]; var b = points[dial ? 2 : 1]; var center = points[0];
        var c = new Calibration(dial, (double)center.X / image.Width, (double)center.Y / image.Height, (double)a.X / image.Width,
            (double)a.Y / image.Height, (double)b.X / image.Width, (double)b.Y / image.Height, min, max, mode.SelectedIndex != 4,
            image.GetPixel(points[^1].X, points[^1].Y).ToArgb());
        var value = Instruments.Measure(image, c) ?? throw new InvalidOperationException("Ingen entydig avläsning. Kontrollera punkter och kontrast.");
        if (MessageBox.Show(this, $"Avläst värde {value}. Använd kalibreringen?", "Lab", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        host.Calibrate(tile, c);
        Close();
    }
}
