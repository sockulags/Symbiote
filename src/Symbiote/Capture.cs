using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using WinRT;

namespace Symbiote;

internal sealed class Capture : IDisposable
{
    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter, int type, nint module, uint flags, nint levels,
        uint count, uint sdkVersion, out nint device, out int featureLevel, out nint context);
    [DllImport("d3d11.dll")]
    static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgi, out nint device);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)]
    static extern int WindowsCreateString(string str, int length, out nint value);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(nint value);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(nint name, in Guid iid, out nint result);

    [ComImport, Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItemFactory
    {
        [PreserveSig] int CreateForWindow(nint hwnd, in Guid iid, out nint item);
    }

    static GraphicsCaptureItem CreateItem(nint window)
    {
        const string name = "Windows.Graphics.Capture.GraphicsCaptureItem";
        Marshal.ThrowExceptionForHR(WindowsCreateString(name, name.Length, out nint h));
        nint factory = 0, item = 0;
        try
        {
            Marshal.ThrowExceptionForHR(RoGetActivationFactory(h, typeof(IItemFactory).GUID, out factory));
            var api = (IItemFactory)Marshal.GetObjectForIUnknown(factory);
            Marshal.ThrowExceptionForHR(api.CreateForWindow(window,
                new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760"), out item));
            return GraphicsCaptureItem.FromAbi(item);
        }
        finally
        {
            if (item != 0) Marshal.Release(item);
            if (factory != 0) Marshal.Release(factory);
            WindowsDeleteString(h);
        }
    }

    static IDirect3DDevice CreateDevice()
    {
        nint device = 0, dxgi = 0, winrt = 0, context = 0;
        try
        {
            if (D3D11CreateDevice(0, 1, 0, 32, 0, 0, 7, out device, out _, out context) < 0)
                Marshal.ThrowExceptionForHR(D3D11CreateDevice(0, 5, 0, 32, 0, 0, 7, out device, out _, out context));
            var iid = new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device, in iid, out dxgi));
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi, out winrt));
            return MarshalInterface<IDirect3DDevice>.FromAbi(winrt);
        }
        finally
        {
            foreach (var ptr in new[] { winrt, dxgi, context, device })
                if (ptr != 0) Marshal.Release(ptr);
        }
    }

    const DirectXPixelFormat Format = DirectXPixelFormat.B8G8R8A8UIntNormalized;
    readonly IDirect3DDevice device;
    readonly GraphicsCaptureItem item;
    readonly Direct3D11CaptureFramePool pool;
    readonly GraphicsCaptureSession session;
    Windows.Graphics.SizeInt32 size;
    byte[] buffer = [];
    readonly RegionSpec region;
    Direct3D11CaptureFrame? latest;
    int busy;
    volatile bool disposed;
    Bitmap? pending;
    public volatile bool Failed;

    public Capture(nint window, RegionSpec region)
    {
        if (!GraphicsCaptureSession.IsSupported()) throw new NotSupportedException("Windows Graphics Capture saknas.");
        this.region = region;
        item = CreateItem(window);
        size = item.Size;
        device = CreateDevice();
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(device, Format, 3, size);
        session = pool.CreateCaptureSession(item);
        try
        {
            session.IsCursorCaptureEnabled = false;
            item.Closed += Closed;
            pool.FrameArrived += Frame;
            session.StartCapture();
        }
        catch { Dispose(); throw; }
    }

    public Bitmap? Take()
    {
        if (!disposed) Pump();
        return Interlocked.Exchange(ref pending, null);
    }
    void Closed(GraphicsCaptureItem sender, object args) => Failed = true;

    // Keep the most recent surface even if the application stops painting immediately afterwards.
    void Frame(Direct3D11CaptureFramePool sender, object args)
    {
        try
        {
            var next = sender.TryGetNextFrame();
            if (next != null) Interlocked.Exchange(ref latest, next)?.Dispose();
            if (disposed) Interlocked.Exchange(ref latest, null)?.Dispose();
        }
        catch { Failed = true; }
    }

    async void Pump()
    {
        if (disposed || Interlocked.Exchange(ref busy, 1) != 0) return;
        try
        {
            using var frame = Interlocked.Exchange(ref latest, null);
            if (frame == null) return;
            var next = frame.ContentSize;
            if (next.Width < 1 || next.Height < 1) return;
            if (next.Width != size.Width || next.Height != size.Height)
            {
                size = next;
                frame.Dispose();
                pool.Recreate(device, Format, 3, size);
                return;
            }
            using var copy = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface);
            if (disposed) return;
            int width = copy.PixelWidth, height = copy.PixelHeight;
            if (buffer.Length != width * height * 4) buffer = new byte[width * height * 4];
            copy.CopyToBuffer(buffer.AsBuffer());
            var (x, y, w, h) = region.Pixels(width, height);
            var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            try
            {
                using var full = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, handle.AddrOfPinnedObject());
                var crop = full.Clone(new Rectangle(x, y, w, h), PixelFormat.Format32bppRgb);
                Interlocked.Exchange(ref pending, crop)?.Dispose();
                if (disposed) Take()?.Dispose();
            }
            finally { handle.Free(); }
        }
        catch { Failed = true; }
        finally { Volatile.Write(ref busy, 0); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        item.Closed -= Closed;
        pool.FrameArrived -= Frame;
        Interlocked.Exchange(ref latest, null)?.Dispose();
        session.Dispose();
        pool.Dispose();
        device.Dispose();
        Take()?.Dispose();
    }
}

internal static class Vision
{
    public static (int Color, ulong Hash) Analyze(Bitmap image)
    {
        using var sample = new Bitmap(image, 24, 16);
        ulong hash = 14695981039346656037;
        for (int y = 0; y < sample.Height; y++)
            for (int x = 0; x < sample.Width; x++)
                hash = (hash ^ ((uint)sample.GetPixel(x, y).ToArgb() & 0x00F8F8F8)) * 1099511628211;
        return (image.GetPixel(image.Width / 2, image.Height / 2).ToArgb() & 0xFFFFFF, hash);
    }

    public static async Task<string> Read(Bitmap image) => (await Scan(image)).Text;

    public static async Task<Scan> Scan(Bitmap image)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages()
            ?? throw new InvalidOperationException("Installera OCR för ditt Windows-språk.");
        double scale = Math.Min(image.Height < 60 ? 2 : 1,
            (double)OcrEngine.MaxImageDimension / Math.Max(image.Width, image.Height));
        int w = Math.Max(1, (int)(image.Width * scale)), h = Math.Max(1, (int)(image.Height * scale));
        using var bmp = new Bitmap(image, w, h);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] raw = new byte[w * h * 4];
        try { Marshal.Copy(data.Scan0, raw, 0, raw.Length); }
        finally { bmp.UnlockBits(data); }
        using var software = SoftwareBitmap.CreateCopyFromBuffer(raw.AsBuffer(), BitmapPixelFormat.Bgra8, w, h,
            BitmapAlphaMode.Ignore);
        var result = await engine.RecognizeAsync(software);
        return new(result.Text.Length > 2048 ? result.Text[..2048] : result.Text,
            result.Lines.SelectMany(l => l.Words).Select(word =>
            {
                var r = word.BoundingRect;
                return new Word(word.Text, r.Left / w, r.Top / h, r.Width / w, r.Height / h);
            }).ToArray());
    }
}
