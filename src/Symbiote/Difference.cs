using System.Drawing.Imaging;
using System.Text.RegularExpressions;

namespace Symbiote;

internal sealed class Difference : Bench
{
    readonly Surface view;
    readonly Tile a;
    readonly Tile[] choices;
    readonly ComboBox other, mode, shift;
    readonly TextBox ignore;
    readonly TrackBar slider;
    readonly NumericUpDown tolerance;
    readonly TextBox detail;
    Bitmap? output;

    internal Difference(Tile first, Tile[] sources) : base("X-Ray Diff   ·   " + first.Node.Name, 1040, 650)
    {
        a = first; choices = sources;
        other = Choices(sources.Select(t => t.Node.Name).ToArray());
        mode = Choices(["Dela bild", "Pixlar", "Text", "Numeriskt", "Layout", "Färg", "Tabellrader"]);
        slider = Tool(new TrackBar { Minimum = 0, Maximum = 100, Value = 50, Width = 150, TickStyle = TickStyle.None });
        shift = Choices(["0 px", "1 px", "2 px"], 70);
        tolerance = Tool(new NumericUpDown { Minimum = 0, Maximum = 255, Value = 15, Width = 60 });
        ignore = Field("", 170);
        ignore.PlaceholderText = "Ignorera regex";
        ActionButton("Tid & datum", () => ignore.Text = @"\b(\d\d:\d\d(:\d\d)?|\d{4}-\d\d-\d\d)\b");
        detail = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Bottom,
            BackColor = Design.Panel,
            ForeColor = Design.White,
            Height = 118,
            BorderStyle = BorderStyle.None
        };
        Controls.Add(detail); detail.BringToFront();
        view = Body(new Surface());
        view.Paint += (_, e) => { if (output != null) e.Graphics.DrawImage(output, view.Fit(output)); };
        slider.ValueChanged += (_, _) => Guard(Render);
        Every(400, Render);
        Disposed += (_, _) => output?.Dispose();
    }

    static byte[] Raw(Bitmap bitmap, byte[]? write = null)
    {
        var data = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), write == null ? ImageLockMode.ReadOnly : ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            if (write != null) { Marshal.Copy(write, 0, data.Scan0, write.Length); return write; }
            var bytes = new byte[bitmap.Width * bitmap.Height * 4];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            return bytes;
        }
        finally { bitmap.UnlockBits(data); }
    }

    internal static (Bitmap Image, double Fraction) Compare(Bitmap a, Bitmap b, int offset, int threshold, int split)
    {
        double f = Math.Min(1, 800d / Math.Max(a.Width, a.Height));
        int w = Math.Max(1, (int)(a.Width * f)), h = Math.Max(1, (int)(a.Height * f));
        using var first = new Bitmap(a, w, h);
        using var second = new Bitmap(b, w, h);
        var x = Raw(first); var y = Raw(second);
        int changes = 0;
        bool Match(int i, int j) => Math.Abs(x[i] - y[j]) <= threshold && Math.Abs(x[i + 1] - y[j + 1]) <= threshold && Math.Abs(x[i + 2] - y[j + 2]) <= threshold;
        for (int p = 0; p < w * h; p++)
        {
            int i = p * 4;
            if (split >= 0)
            {
                if (p % w >= w * split / 100) Array.Copy(y, i, x, i, 4);
                if (p % w == w * split / 100) { x[i] = 190; x[i + 1] = 235; x[i + 2] = 97; }
                continue;
            }
            bool ok = Match(i, i);
            for (int dy = -offset; !ok && dy <= offset; dy++)
                for (int dx = -offset; !ok && dx <= offset; dx++)
                    if (p % w + dx >= 0 && p % w + dx < w && p / w + dy >= 0 && p / w + dy < h) ok = Match(i, i + 4 * (dy * w + dx));
            if (ok) { x[i] /= 3; x[i + 1] /= 3; x[i + 2] /= 3; }
            else { changes++; x[i] = 123; x[i + 1] = 69; x[i + 2] = 255; }
        }
        var result = new Bitmap(w, h);
        Raw(result, x);
        return (result, changes / (double)(w * h));
    }

    void Render()
    {
        var b = choices[other.SelectedIndex];
        if (a.IsDisposed || b.IsDisposed) { Close(); return; }
        var left = a.State.Current; var right = b.State.Current;
        if (left == null || right == null) { Status.Text = "Väntar på båda källorna."; output?.Dispose(); output = null; view.Invalidate(); detail.Clear(); return; }
        string Strip(string s) => ignore.Text == "" ? s : Regex.Replace(s, ignore.Text, "", RegexOptions.None, TimeSpan.FromMilliseconds(70));
        string Rows(Tile t) => string.Join("\r\n", t.Feed?.Scan?.Lines([]).Select(r => Strip(r.Cells[0])) ?? []);
        var l = Strip(left.Text); var r = Strip(right.Text);
        if (mode.SelectedIndex == 6) { l = Rows(a); r = Rows(b); }
        var info = mode.SelectedIndex switch
        {
            3 => $"{left.Number} − {right.Number} = {left.Number - right.Number}",
            4 => $"A   {a.Feed?.Area}     B   {b.Feed?.Area}\r\nOrdens positioner markeras i grönt och lila.",
            5 => $"Mittpixel A   #{left.Color:X6}      B   #{right.Color:X6}",
            6 => "Bara A   " + string.Join(" | ", l.Split("\r\n").Except(r.Split("\r\n"))) + "\r\nBara B   " + string.Join(" | ", r.Split("\r\n").Except(l.Split("\r\n"))),
            _ => l == r ? "Samma text    " + l : "A   " + l + "\r\nB   " + r
        };
        if (info != detail.Text) detail.Text = info;
        if (a.Feed?.Image is not Bitmap x || b.Feed?.Image is not Bitmap y) { Status.Text = "Jämförelse av mätvärden."; return; }
        var diff = Compare(x, y, shift.SelectedIndex, (int)tolerance.Value, mode.SelectedIndex == 1 ? -1 : slider.Value);
        output?.Dispose(); output = diff.Image;
        if (mode.SelectedIndex == 4)
        {
            using var g = Graphics.FromImage(output);
            foreach (var (tile, color) in new[] { (a, Design.Mint), (b, Design.Lilac) })
            {
                using var pen = new Pen(color, 2);
                foreach (var word in tile.Feed?.Scan?.Words ?? [])
                    if (Strip(word.Text).Length > 0) g.DrawRectangle(pen, (int)(word.X * output.Width), (int)(word.Y * output.Height),
                        (int)(word.Width * output.Width), (int)(word.Height * output.Height));
            }
        }
        Status.Text = (mode.SelectedIndex == 1 ? $"Avvikelse {diff.Fraction:P2}     " : "") + "Reglage för delning   ·   Positionstolerans i visningspixlar   ·   Färgtolerans per kanal   ·   Regex gäller text.";
        view.Invalidate();
    }
}
