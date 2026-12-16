using System.Globalization;
using System.Text.RegularExpressions;

namespace Symbiote;

public enum ViewMode { Image, Value, Chart, Gauge }
public enum Operation { Add, Subtract, Multiply, Divide, Percent, Greater, Less, Equal, Identity }
public enum Signal { Change, Text, Above, Below, Green, Red, Blue, Rise, Fall, Contains }

public record RegionSpec(double X, double Y, double Width, double Height)
{
    public (int X, int Y, int Width, int Height) Pixels(int width, int height)
    {
        int x = Math.Clamp((int)Math.Round(X * width), 0, width - 1);
        int y = Math.Clamp((int)Math.Round(Y * height), 0, height - 1);
        return (x, y, Math.Clamp((int)Math.Round(Width * width), 1, width - x),
                      Math.Clamp((int)Math.Round(Height * height), 1, height - y));
    }
}

public record Anchor(string AutomationId, string Name, int ControlType, RegionSpec Offset);
public record Source(string Process, string Title, RegionSpec Region, Anchor? Anchor = null);
public record Link(Guid Left, Operation Op, Guid Right)
{
    public double? Calculate(double? a, double? b)
    {
        if (a is not double x || b is not double y) return null;
        var result = Op switch
        {
            Operation.Add => x + y,
            Operation.Subtract => x - y,
            Operation.Multiply => x * y,
            Operation.Divide => x / y,
            Operation.Percent => 100 * x / y,
            Operation.Greater => x > y ? 1 : 0,
            Operation.Less => x < y ? 1 : 0,
            Operation.Identity => x,
            Operation.Equal => x == y ? 1 : 0,
            _ => double.NaN
        };
        return double.IsFinite(result) ? result : null;
    }
}

public sealed class Snip
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Utsnitt";
    public Calibration? Sensor { get; set; }
    public bool MirrorInput { get; set; }
    public bool DetectAnomaly { get; set; }
    public Source? Source { get; set; }
    public Link? Link { get; set; }
    public int Demo { get; set; }
    public ViewMode View { get; set; }
    public int X { get; set; } = 100;
    public int Y { get; set; } = 100;
    public int Width { get; set; } = 340;
    public int Height { get; set; } = 180;
    public double Opacity { get; set; } = 1;
    public bool Pinned { get; set; } = true;
    public bool Ocr { get; set; } = true;
    public bool Track { get; set; } = true;
    public bool Paused { get; set; }
    public bool Sound { get; set; } = true;
    public bool CopyOnAlert { get; set; }
    public Rule? Rule { get; set; }
}

public record Reading(DateTimeOffset Time, double? Number, string Text, int Color = 0, ulong Hash = 0)
{
    public static Reading Numeric(DateTimeOffset time, double? value) =>
        new(time, value, value?.ToString("0.####", CultureInfo.CurrentCulture) ?? "—");
    public bool Dominant(int shift)
    {
        int c = Color >> shift & 255;
        return c > 70 && new[] { 0, 8, 16 }.Where(i => i != shift)
            .All(i => c > (Color >> i & 255) * 1.25 + 15);
    }
}

public static partial class Numbers
{
    [GeneratedRegex(@"[-+−]?\d+(?:[ \u00a0\u202f]\d{3}(?!\d))*(?:[.,]\d+)*")]
    private static partial Regex Numeric();

    // A single separator is decimal. Mixed separators use the last as decimal.
    public static double? Extract(string text)
    {
        string raw = Numeric().Match(text).Value.Replace('−', '-');
        if (raw.Length == 0) return null;
        raw = string.Concat(raw.Where(c => !char.IsWhiteSpace(c)));
        int last = raw.LastIndexOfAny([',', '.']);
        if (last >= 0)
        {
            if (raw[..last].Contains(raw[last]))
            {
                if (raw.Split(raw[last]).Skip(1).Any(s => s.Length != 3)) return null;
                raw = raw.Replace(raw[last].ToString(), "");
            }
            else raw = raw[..last].Replace(",", "").Replace(".", "") + "." + raw[(last + 1)..];
        }
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
            && double.IsFinite(n) ? n : null;
    }
}
