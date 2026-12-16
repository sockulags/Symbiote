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
    int generation;
    int waiting;
    bool sampling;

    public void Stop(string reason)
    {
        generation++;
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
            if (node.Ocr)
            {
                using var snapshot = (Bitmap)Image.Clone();
                try { text = await Task.Run(() => Vision.Read(snapshot)); }
                catch { if (token == generation) Warning = "OCR saknas"; }
            }
            if (generation != token) return null;
            return new(now, Numbers.Extract(text), text, color, hash);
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
