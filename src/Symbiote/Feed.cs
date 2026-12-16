namespace Symbiote;

// All fields except the capture pool's mailbox are owned by the UI thread.
internal sealed class Feed(Snip node, nint hwnd) : IDisposable
{
    Capture? capture;
    RegionSpec? attached;
    public nint Window { get; private set; } = hwnd;
    public Bitmap? Image { get; private set; }
    public string? Status { get; private set; } = "Ansluter…";
    public string? Warning { get; private set; }
    public Scan? Scan { get; private set; }
    public Rectangle Area
    {
        get
        {
            if (attached == null || Window == 0) return Rectangle.Empty;
            var b = Desktop.Bounds(Window);
            if (b.Width <= 0 || b.Height <= 0) return Rectangle.Empty;
            var (x, y, w, h) = attached.Pixels(b.Width, b.Height);
            return new(b.X + x, b.Y + y, w, h);
        }
    }
    readonly OcrCache cache = new();
    int generation;
    int waiting;
    bool sampling;

    public void Stop(string reason)
    {
        generation++;
        Scan = null; cache.Clear();
        capture?.Dispose();
        capture = null;
        Image?.Dispose();
        Image = null;
        Status = reason;
        Warning = null;
        waiting = 0;
    }

    public void Replace(nint window)
    {
        Stop("Ansluter…");
        Window = window;
    }

    public bool Refresh()
    {
        if (capture?.Take() is not Bitmap next) return false;
        Image?.Dispose();
        Image = next;
        waiting = 0;
        Status = null;
        return true;
    }

    public async Task<Reading?> Sample(DateTimeOffset now)
    {
        if (sampling) return null;
        sampling = true;
        int token = generation;
        try
        {
            var source = node.Source!;
            if (Window == 0 || Desktop.App(Window) != source.Process)
            {
                Stop("Väntar på fönstret");
                token = generation;
                Window = Desktop.Find(source);
                if (Window == 0) return null;
            }
            if (Desktop.IsIconic(Window) || !Desktop.IsWindowVisible(Window))
            {
                Stop("Återställ källfönstret");
                return null;
            }
            var region = source.Region;
            if (source.Anchor is Anchor anchor)
            {
                nint target = Window;
                var located = await Task.Run(() => Desktop.Locate(target, anchor)).WaitAsync(TimeSpan.FromSeconds(2));
                if (generation != token) return null;
                if (located == null)
                {
                    Stop("Kontrollen saknas");
                    return null;
                }
                region = located;
            }
            if (capture?.Failed == true || (capture != null && attached != region))
            {
                Stop("Återansluter…");
                token = generation;
            }
            if (capture == null)
            {
                Status = "Ansluter…";
                capture = new Capture(Window, region);
                attached = region;
            }
            Refresh();
            if (Image == null)
            {
                if (++waiting > 6) Stop("Ingen bild från källan");
                return null;
            }
            var (color, hash) = Vision.Analyze(Image);
            string text = "";
            Warning = null;
            Scan? scan = null;
            if (node.Ocr)
            {
                using var snapshot = (Bitmap)Image.Clone();
                try { scan = await Task.Run(() => cache.Read(snapshot)); text = scan.Text; }
                catch { if (token == generation) Warning = "OCR saknas"; }
            }
            if (generation != token) return null;
            Scan = scan;
            var value = node.Sensor is Calibration sensor && Image != null ? Instruments.Measure(Image, sensor) : Numbers.Extract(text);
            if (node.Sensor != null) text = value?.ToString("0.##") ?? "";
            return new(now, value, text, color, hash);
        }
        catch (Exception ex)
        {
            if (generation == token)
                Stop(ex is TimeoutException ? "Kontrollen svarar inte" : $"Källfel 0x{ex.HResult:X}");
            return null;
        }
        finally { sampling = false; }
    }

    public void Dispose() => Stop("Stängd");
}
// OCR processes immutable copies on a worker thread. Cache only the latest result and digest,
// never the raw screenshot. A generation prevents an in-flight read from repopulating a cleared cache.
internal sealed class OcrCache
{
    readonly object gate = new();
    int revision;
    byte[]? digest;
    Scan? saved;
    public void Clear()
    {
        lock (gate) { revision++; digest = null; saved = null; }
    }
    public async Task<Scan> Read(Bitmap image)
    {
        int start;
        lock (gate) start = revision;
        var hash = Hash(image);
        lock (gate)
        {
            if (saved != null && hash.AsSpan().SequenceEqual(digest)) return saved;
        }
        var result = await Vision.Scan(image);
        lock (gate)
        {
            if (revision == start) { digest = hash; saved = result; }
        }
        return result;
    }
    static byte[] Hash(Bitmap image)
    {
        using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        sha.AppendData(BitConverter.GetBytes(image.Width));
        var data = image.LockBits(new Rectangle(Point.Empty, image.Size), System.Drawing.Imaging.ImageLockMode.ReadOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        try
        {
            var row = new byte[image.Width * 4];
            for (int y = 0; y < image.Height; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                sha.AppendData(row);
            }
            return sha.GetHashAndReset();
        }
        finally { image.UnlockBits(data); }
    }
}
