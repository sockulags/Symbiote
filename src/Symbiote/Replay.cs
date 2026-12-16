using System.Drawing.Imaging;
using System.Windows.Media.Imaging;

namespace Symbiote;

internal record Recorded(DateTimeOffset Time, byte[] Bytes, string Text)
{
    internal Bitmap Decode()
    {
        using var stream = new MemoryStream(Bytes);
        using var frame = new Bitmap(stream);
        return new Bitmap(frame);
    }
}

internal sealed class Recorder
{
    readonly Queue<Recorded> frames = [];
    readonly Queue<Recorded> clip = [];
    long size;
    DateTimeOffset? trigger;
    public void Alert(DateTimeOffset time)
    {
        trigger = time;
        clip.Clear();
        foreach (var f in frames.Where(f => f.Time >= time.AddSeconds(-5))) clip.Enqueue(f);
    }
    public void Push(Bitmap image, DateTimeOffset time, string text)
    {
        using var stream = new MemoryStream();
        double scale = Math.Min(1, 960d / Math.Max(image.Width, image.Height));
        using var small = new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)));
        small.Save(stream, ImageFormat.Jpeg);
        var item = new Recorded(time, stream.ToArray(), text);
        frames.Enqueue(item);
        size += item.Bytes.Length;
        while (frames.Count > 0 && (size > 32 * 1024 * 1024 || frames.Peek().Time < time.AddSeconds(-60)))
            size -= frames.Dequeue().Bytes.Length;
        if (trigger.HasValue && time <= trigger.Value.AddSeconds(5))
        {
            clip.Enqueue(item);
            while (clip.Sum(c => c.Bytes.Length) > 32 * 1024 * 1024) clip.Dequeue();
        }
    }
    internal Recorded[] Snapshot(bool alarm = false) => (alarm ? clip : frames).ToArray();

    internal static void Gif(string path, IEnumerable<Recorded> sequence)
    {
        var encoder = new GifBitmapEncoder();
        DateTimeOffset? last = null;
        foreach (var item in sequence)
        {
            using var stream = new MemoryStream(item.Bytes);
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var meta = new BitmapMetadata("gif");
            meta.SetQuery("/grctlext/Delay", (ushort)(last == null ? 12 : Math.Clamp((item.Time - last.Value).TotalMilliseconds / 10, 1, 1000)));
            encoder.Frames.Add(BitmapFrame.Create(frame, null, meta, null));
            last = item.Time;
        }
        using var output = File.Create(path);
        encoder.Save(output);
    }
}

internal sealed class Replay : Bench
{
    readonly Recorded[] frames;
    readonly TrackBar time;
    readonly PictureBox image;
    readonly ComboBox partner;
    readonly CheckBox diff;
    readonly Recorded[][] others;
    internal Replay(Tile owner, Tile[] siblings, bool clip) : base("Black Box   ·   " + owner.Node.Name)
    {
        frames = owner.Recorder?.Snapshot(clip) ?? [];
        if (frames.Length == 0) throw new InvalidOperationException("Inga bildrutor ännu.");
        others = siblings.Select(s => s.Recorder!.Snapshot()).ToArray();
        partner = Choices(["Enkel vy", .. siblings.Select(s => s.Node.Name)], 160);
        diff = Tool(new CheckBox { Text = "Ändringar", AutoSize = true });
        bool play = false;
        ActionButton("◀", () => time!.Value = Math.Max(0, time.Value - 1));
        ActionButton("Spela / paus", () => { play = !play; if (time!.Value == time.Maximum) time.Value = 0; }, true);
        ActionButton("▶", () => time!.Value = Math.Min(time.Maximum, time.Value + 1));
        var search = Field("", 108);
        search.PlaceholderText = "Sök OCR";
        ActionButton("Hitta", () =>
        {
            for (int i = 1; i <= frames.Length; i++)
            {
                int n = (time!.Value + i) % frames.Length;
                if (frames[n].Text.Contains(search.Text, StringComparison.OrdinalIgnoreCase)) { time.Value = n; return; }
            }
            Status.Text = "Inga träffar i den samplade texten.";
        });
        ActionButton("GIF", () =>
        {
            using var d = new SaveFileDialog { Filter = "GIF|*.gif", FileName = "BlackBox" };
            if (d.ShowDialog() != DialogResult.OK) return;
            int first = Math.Max(0, time!.Value - 79);
            Recorder.Gif(d.FileName, frames[first..(time.Value + 1)]);
            Status.Text = "Sparade upp till 80 bildrutor fram till markören.";
        });
        ActionButton("OCR-logg", () =>
        {
            using var d = new SaveFileDialog { Filter = "Text|*.txt", FileName = "BlackBox" };
            if (d.ShowDialog() == DialogResult.OK) File.WriteAllLines(d.FileName, frames.Select(f => $"{f.Time:O}  {f.Text}"));
        });
        time = new TrackBar { Dock = DockStyle.Bottom, Minimum = 0, Maximum = frames.Length - 1, Value = frames.Length - 1, TickStyle = TickStyle.None };
        Controls.Add(time); time.BringToFront();
        image = Body(new PictureBox { SizeMode = PictureBoxSizeMode.Zoom });
        time.ValueChanged += (_, _) => Render();
        partner.SelectedIndexChanged += (_, _) => Render();
        diff.CheckedChanged += (_, _) => Render();
        Every(115, () => { if (play && time.Value < time.Maximum) time.Value++; else play = false; });
        Disposed += (_, _) => image.Image?.Dispose();
        Render();
    }
    void Render()
    {
        int i = time.Value;
        var item = frames[i];
        using var first = item.Decode();
        var second = partner.SelectedIndex == 0 ? frames[Math.Max(0, i - 1)] :
            others[partner.SelectedIndex - 1].MinBy(f => Math.Abs((f.Time - item.Time).TotalSeconds));
        bool pair = partner.SelectedIndex > 0;
        var delta = second == null ? double.PositiveInfinity : Math.Abs((second.Time - item.Time).TotalSeconds);
        Bitmap next;
        if ((pair || diff.Checked) && second != null && delta < .5)
        {
            using var b = second.Decode();
            if (diff.Checked) next = Difference.Compare(first, b, 0, 18, -1).Image;
            else
            {
                next = new Bitmap(first.Width + b.Width, Math.Max(first.Height, b.Height));
                using var g = Graphics.FromImage(next);
                g.DrawImageUnscaled(first, 0, 0);
                g.DrawImageUnscaled(b, first.Width, 0);
            }
        }
        else next = new Bitmap(first);
        image.Image?.Dispose(); image.Image = next;
        Status.Text = $"{item.Time:HH:mm:ss.fff}   ·   {i + 1}/{frames.Length}    {(pair && delta >= .5 ? "Ingen synkad bild" : item.Text)}";
    }
}
