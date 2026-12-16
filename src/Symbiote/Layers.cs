using System.Text.RegularExpressions;
using static Symbiote.Design;

namespace Symbiote;

internal enum PaintMode { Portal, Redact, Highlight, Translate, Calculate, Explain, Monitor }

internal sealed class Layer : Form
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    readonly System.Windows.Forms.Timer clock = new() { Interval = 110 };
    readonly nint window;
    readonly Source target;
    readonly Tile? tile;
    readonly Feed? feed;
    readonly PaintMode mode;
    readonly string parameter;
    readonly string label;
    readonly Dictionary<string, string> translations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Open"] = "Öppna",
        ["Save"] = "Spara",
        ["File"] = "Arkiv",
        ["Edit"] = "Redigera",
        ["Build"] = "Bygg",
        ["Failed"] = "Misslyckad",
        ["Success"] = "Klart",
        ["Error"] = "Fel",
        ["Errors"] = "Fel",
        ["Warning"] = "Varning",
        ["Start"] = "Starta",
        ["Cancel"] = "Avbryt",
        ["New"] = "Ny",
        ["Search"] = "Sök",
        ["Status"] = "Status",
        ["Delete"] = "Radera",
        ["Customer"] = "Kund",
        ["Name"] = "Namn",
        ["Amount"] = "Belopp",
        ["Order"] = "Order",
        ["Price"] = "Pris",
        ["Settings"] = "Inställningar",
        ["Help"] = "Hjälp",
        ["Close"] = "Stäng",
        ["Copy"] = "Kopiera",
        ["Next"] = "Nästa",
        ["Back"] = "Bakåt",
        ["Refresh"] = "Uppdatera",
        ["Loading"] = "Laddar"
    };
    bool sampling;
    long next;
    protected override bool ShowWithoutActivation => true;
    public Layer(PaintMode mode, Source target, nint window, Tile? tile, string parameter, string label)
    {
        this.mode = mode; this.target = target; this.window = window; this.tile = tile; this.parameter = parameter; this.label = label;
        Text = mode + "   /   " + target.Process;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        DoubleBuffered = TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Ink;
        Opacity = .998;
        if (mode is PaintMode.Highlight or PaintMode.Translate or PaintMode.Calculate)
        {
            BackColor = TransparencyKey = Color.Fuchsia;
            feed = new Feed(new Snip { Source = target }, window);
        }
        if (mode == PaintMode.Translate)
            foreach (string item in parameter.Split(','))
            {
                var parts = item.Split('=', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && parts[0] != "") translations[parts[0]] = parts[1];
            }
        Bounds = new Rectangle(-30000, -30000, 2, 2);
        Shown += (_, _) => { Desktop.PassThrough(Handle, true); clock.Start(); };
        clock.Tick += (_, _) => Follow();
    }
    internal static Rectangle Position(RegionSpec crop, Rectangle windowBounds)
    {
        var (x, y, w, h) = crop.Pixels(windowBounds.Width, windowBounds.Height);
        return new(windowBounds.X + x, windowBounds.Y + y, w, h);
    }
    void Follow()
    {
        if (tile?.IsDisposed == true || Desktop.App(window) != target.Process) { Close(); return; }
        if (Desktop.IsIconic(window) || GetForegroundWindow() != window || !Desktop.IsWindowVisible(window))
        {
            if (Visible) { Hide(); feed?.Stop("Inaktiv"); }
            return;
        }
        var b = Desktop.Bounds(window);
        if (b.IsEmpty || b.Width < 1 || b.Height < 1) { Hide(); return; }
        Bounds = Position(target.Region, b);
        if (!Visible) Show();
        if (feed != null)
        {
            feed.Refresh();
            if (Environment.TickCount64 >= next && !sampling) Scan();
        }
        Invalidate();
    }
    async void Scan()
    {
        sampling = true;
        next = Environment.TickCount64 + 900;
        try { await feed!.Sample(DateTimeOffset.Now); }
        finally { sampling = false; }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (mode == PaintMode.Portal)
        {
            if (tile?.Picture is Bitmap b)
            {
                double scale = Math.Min(Width / (double)b.Width, Height / (double)b.Height);
                var w = (int)(b.Width * scale); var h = (int)(b.Height * scale);
                g.DrawImage(b, (Width - w) / 2, (Height - h) / 2, w, h);
            }
            else Design.Text(g, tile?.State.Current?.Number?.ToString("N2") ?? "—", ClientRectangle, Mint, 20, true, TextFormatFlags.HorizontalCenter);
            using var border = new Pen(Mint, 2);
            g.DrawRectangle(border, 1, 1, Width - 2, Height - 2);
            return;
        }
        if (mode == PaintMode.Redact) { Design.Text(g, "•••", ClientRectangle, Muted, 10, true, TextFormatFlags.HorizontalCenter); return; }
        if (mode == PaintMode.Explain) { TextRenderer.DrawText(g, parameter, Font, ClientRectangle, Lilac, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix); return; }
        if (feed?.Scan is not Scan scan) return;
        using var fill = new SolidBrush(Design.Panel);
        using var pen = new Pen(Gold, 2);
        foreach (var word in scan.Words)
        {
            var box = new Rectangle((int)(word.X * Width), (int)(word.Y * Height), (int)(word.Width * Width), (int)(word.Height * Height));
            if (mode == PaintMode.Highlight)
            {
                if (word.Text.Contains(parameter, StringComparison.OrdinalIgnoreCase)) g.DrawRectangle(pen, Rectangle.Inflate(box, 2, 2));
                continue;
            }
            string? translated = translations.GetValueOrDefault(word.Text);
            if (mode == PaintMode.Calculate)
            {
                if (Numbers.Extract(word.Text) is not double value || Numbers.Extract(parameter) is not double factor) continue;
                translated = $"{value * factor:N2} {label}";
            }
            if (string.IsNullOrEmpty(translated)) continue;
            box.Width = Math.Max(box.Width, TextRenderer.MeasureText(translated, Font).Width + 6);
            box.Height = Math.Max(box.Height, Font.Height + 3);
            box.X = Math.Max(0, Math.Min(Width - box.Width, box.X));
            g.FillRectangle(fill, box);
            Design.Text(g, translated, box, Mint, 9, true);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { clock.Dispose(); feed?.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed partial class Host
{
    readonly List<Layer> layers = [];
    internal void BrushesWindow(Tile? t)
    {
        using var d = new Studio("Portaler och penslar");
        var mode = d.Pick(["Portal   /   Visa vald ruta","Redact   /   Täck visuellt","Highlight   /   Markera ord",
            "Translate   /   Lokal ordlista","Calculate   /   Multiplicera","Explain   /   Anteckning","Monitor   /   Ny sensor"], t == null ? 2 : 0);
        var tip = d.Caption("", 72);
        var input = d.Field("");
        var unit = d.Field("SEK");
        var note = d.Caption("Lagret släpper igenom klick och syns när målfönstret är aktivt. Ta bort det från systemfältet.", 62);
        void Change()
        {
            var kind = (PaintMode)mode.SelectedIndex;
            input.Visible = kind is not (PaintMode.Portal or PaintMode.Redact or PaintMode.Monitor);
            unit.Visible = kind == PaintMode.Calculate;
            input.Text = kind switch { PaintMode.Calculate => "11,24", PaintMode.Translate => "Invoice=Faktura,Total=Summa", PaintMode.Highlight => "error", _ => "" };
            tip.Text = kind switch
            {
                PaintMode.Portal => t == null ? "Välj en källruta i studion först." : $"Rita en rektangel i ett annat program. Den visar {t.Node.Name}.",
                PaintMode.Redact => "Visuell maskering. Använd aldrig för hemligheter eller skärmdelning. Inspelningar kan se originalet.",
                PaintMode.Highlight => "Skriv ett ord. Windows OCR markerar träffarna i området.",
                PaintMode.Translate => "Engelska gränssnittsord till svenska. Lägg till egna ordpar med komma.",
                PaintMode.Calculate => "Ange faktor och enhet. Kontrolleras per OCR-ord. Ingen kurs hämtas online.",
                PaintMode.Explain => "Skriv anteckningen som ska visas i rektangeln.",
                _ => "Markera området för att skapa en ny sensor."
            };
        }
        Change(); mode.SelectedIndexChanged += (_, _) => Change();
        d.Button("Rita i ett fönster", () => Paint((PaintMode)mode.SelectedIndex, t, input.Text, unit.Text), true);
        d.ShowDialog();
    }
    internal async void Paint(PaintMode mode, Tile? t, string text, string label)
    {
        if (selecting) return;
        if (mode == PaintMode.Portal && t == null) { Notify("Portal", "Välj en källruta först."); return; }
        selecting = true;
        try
        {
            await Task.Delay(250);
            using var select = new Selector();
            if (select.ShowDialog() != DialogResult.OK) return;
            select.Hide(); await Task.Delay(120);
            if (mode == PaintMode.Monitor) { FromArea(select.Selection); return; }
            var (source, hwnd) = Desktop.Select(select.Selection);
            if (mode == PaintMode.Portal && t?.Feed?.Window == hwnd) throw new InvalidOperationException("Välj ett annat målfönster.");
            var layer = new Layer(mode, source, hwnd, mode == PaintMode.Portal ? t : null, text, label);
            layers.Add(layer); layer.FormClosed += (_, _) => layers.Remove(layer); layer.Show();
            Desktop.SetForegroundWindow(hwnd);
        }
        catch (Exception ex) { Notify("Lager", ex.Message); }
        finally { selecting = false; }
    }
}
