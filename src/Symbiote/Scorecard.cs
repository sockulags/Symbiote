using static Symbiote.Canvas;
using static Symbiote.Design;

namespace Symbiote;

internal sealed class Scorecard : Control
{
    Discovery? result;
    string goal = "", signal = "";
    internal Scorecard()
    {
        DoubleBuffered = ResizeRedraw = true;
        BackColor = Ink; Dock = DockStyle.Top; Height = 327;
        Visible = false;
    }
    internal void Present(Discovery found, string goal, string signal, string text)
    {
        result = found; this.goal = goal; this.signal = signal;
        AccessibleName = "Resultat av regelsökning"; AccessibleDescription = text;
        Visible = true;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (result == null) return;
        var g = e.Graphics;
        float scale = DeviceDpi / 96f, w = Width / scale;
        Prepare(g, scale);
        var win = result.Winner;
        Plate(g, new(1, 1, w - 2, 99), Design.Panel, 12, Line);
        Glyph(g, "trend", 18, 16, 19, Lilac);
        Write(g, goal, new(45, 12, w - 56, 26), Muted, 14, true);
        string sign = win.Rule.Signal == Signal.Above ? ">" : "<";
        Write(g, signal + "   " + sign + "   " + win.Rule.Threshold.ToString("G10"), new(18, 44, w - 36, 53), White, 17, true, StringAlignment.Near, true);
        void Metric(float x, Score score, string label, Color c)
        {
            float width = (w - 18) / 2;
            Plate(g, new(x, 115, width, 152), Design.Panel, 12, Line);
            Write(g, label, new(x + 17, 126, width - 34, 22), Muted, 13, true);
            Write(g, score.Balanced.ToString("P0"), new(x + 16, 147, width - 32, 40), c, 28, true);
            Plate(g, new(x + 17, 194, width - 34, 5), Line, 2);
            Plate(g, new(x + 17, 194, (width - 34) * (float)score.Balanced, 5), c, 2);
            Write(g, $"{score.Hits} av {score.Hits + score.Misses} träffar", new(x + 17, 210, width - 30, 22), White, 14, true);
            Write(g, $"{score.FalsePositives} falska positiva  ·  {score.Count} punkter", new(x + 17, 232, width - 30, 24), Muted, 12.5f);
        }
        Metric(1, win.Training, "Träning", Sky);
        Metric((w + 16) / 2, win.Validation, "Kontroll från " + DateTimeOffset.FromUnixTimeSeconds(result.Split).ToLocalTime().ToString("HH:mm:ss"), result.Recommended ? Mint : Gold);
        Write(g, $"Balanserad träffsäkerhet per mätpunkt   ·   {result.Formulas} uttryck   ·   {result.Tested:N0} villkor", new(2, 281, w - 6, 46), Muted, 13, false, StringAlignment.Near, true);
    }
}
