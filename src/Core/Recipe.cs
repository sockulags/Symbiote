using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using QRCoder;
using ZXing;
using ZXing.Common;

namespace Symbiote;

// Explicit allowlist. Do not copy source identifiers, credentials, file paths, scripts or clipboard actions.
public record Gene(string Name, ViewMode View, int X, int Y, int Width, int Height, int? Left, int? Right,
    Operation Op, Rule? Rule, bool Anomaly);
public record Recipe(int Version, Gene[] Items)
{
    public const int Limit = 128;
    static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };
    public static Recipe Create(IEnumerable<Snip> selection)
    {
        var list = Graph.Order(selection);
        return new Recipe(1, list.Select(n => new Gene(n.Name, n.View, n.X, n.Y, n.Width, n.Height,
            n.Link == null ? null : list.FindIndex(x => x.Id == n.Link.Left), n.Link == null ? null : list.FindIndex(x => x.Id == n.Link.Right),
            n.Link?.Op ?? Operation.Identity, n.Rule, n.DetectAnomaly)).ToArray()).Validate();
    }

    Recipe Validate()
    {
        if (Version != 1 || Items == null || Items.Length is 0 or > Limit) throw new InvalidDataException("Fel receptversion eller storlek.");
        for (int i = 0; i < Items.Length; i++)
        {
            var n = Items[i];
            if (n == null || n.Name == null || n.Name.Length > 300 || n.Name.Any(char.IsControl) ||
                !Enum.IsDefined(n.Op) || !Enum.IsDefined(n.View) || n.Left.HasValue != n.Right.HasValue ||
                n.Left >= i || n.Left < 0 || n.Right >= i || n.Right < 0 ||
                n.Rule is Rule r && (!Enum.IsDefined(r.Signal) || !double.IsFinite(r.Threshold) ||
                r.Minutes is < 0 or > 60 || r.Pattern == null || r.Pattern.Length > 300 || r.Pattern.Any(char.IsControl)))
                throw new InvalidDataException("Ogiltigt recept.");
        }
        return this;
    }
    public string Json() => JsonSerializer.Serialize(this, Options);
    public static Recipe Parse(string json)
    {
        if (json.Length > 256000) throw new InvalidDataException("För stort recept.");
        return (JsonSerializer.Deserialize<Recipe>(json, Options) ?? throw new InvalidDataException()).Validate();
    }
    public List<Snip> Bind(Dictionary<int, Guid> inputs)
    {
        Validate();
        var result = new List<Snip>();
        for (int i = 0; i < Items.Length; i++)
        {
            var g = Items[i];
            Link link = g.Left.HasValue ? new(result[g.Left.Value].Id, g.Op, result[g.Right!.Value].Id) :
                new(inputs[i], Operation.Identity, inputs[i]);
            result.Add(new Snip
            {
                Name = g.Name,
                View = g.View,
                MirrorInput = link.Op == Operation.Identity,
                X = Math.Clamp(g.X, -32000, 32000),
                Y = Math.Clamp(g.Y, -32000, 32000),
                Width = Math.Clamp(g.Width, 238, 2000),
                Height = Math.Clamp(g.Height, 132, 1800),
                Link = link,
                Rule = g.Rule,
                DetectAnomaly = g.Anomaly
            });
        }
        return result;
    }

    public byte[] Png()
    {
        using var buffer = new MemoryStream();
        using (var compressor = new BrotliStream(buffer, CompressionLevel.Optimal, true))
            compressor.Write(Encoding.UTF8.GetBytes(Json()));
        string payload = "SYM1." + Convert.ToBase64String(buffer.ToArray());
        if (payload.Length > 2200) throw new InvalidOperationException("Receptet är för stort för QR. Välj JSON.");
        using var generator = new QRCodeGenerator();
        using var matrix = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(matrix);
        return png.GetGraphic(7);
    }

    public static Recipe ReadQr(byte[] rgb, int width, int height)
    {
        var reader = new BarcodeReaderGeneric { Options = new DecodingOptions { PossibleFormats = [BarcodeFormat.QR_CODE] } };
        var result = reader.Decode(rgb, width, height, RGBLuminanceSource.BitmapFormat.BGRA32);
        if (result == null || !result.Text.StartsWith("SYM1.", StringComparison.Ordinal)) throw new InvalidDataException("Inget Symbiote-recept hittades.");
        using var source = new MemoryStream(Convert.FromBase64String(result.Text[5..]));
        using var unzip = new BrotliStream(source, CompressionMode.Decompress);
        var bytes = new byte[256001];
        int length = unzip.ReadAtLeast(bytes, bytes.Length, false);
        if (length == bytes.Length) throw new InvalidDataException("För stort recept.");
        return Parse(Encoding.UTF8.GetString(bytes, 0, length));
    }
}
