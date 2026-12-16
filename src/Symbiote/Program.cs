using Windows.Graphics.Capture;

namespace Symbiote;

internal static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--mcp"))
        {
            Bridge.Run().GetAwaiter().GetResult();
            return 0;
        }
        ApplicationConfiguration.Initialize();
        if (args.Contains("--smoke"))
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            return Smoke();
        }
        using var mutex = new Mutex(true, @"Local\Symbiote.Desktop", out var first);
        if (!first)
        {
            MessageBox.Show("Symbiote körs redan. Dubbelklicka på ögat i systemfältet.", "Symbiote");
            return 0;
        }
        using var host = new Host();
        Application.Run(host);
        return 0;
    }

    // Exercise the actual interop and message pump on an interactive Windows runner.
    static int Smoke()
    {
        const string log = "smoke.log";
        File.WriteAllText(log, "Starting UI check\n");
        int result = 1;
        using var target = new Form
        {
            Size = new Size(480, 300),
            Text = "Symbiote test",
            BackColor = Color.Lime,
            StartPosition = FormStartPosition.CenterScreen
        };
        target.Shown += async (_, _) =>
        {
            try
            {
                using var studio = new Studio("Test");
                studio.Caption("Test");
                studio.Field("Test");
                studio.Button("OK", () => { });
                studio.Show();
                studio.Close();
                using var b = new Bitmap(50, 50);
                using (var g = Graphics.FromImage(b)) g.Clear(Color.Lime);
                if (Vision.Analyze(b).Color != 0xff00) throw new Exception("Vision");
                File.AppendAllText(log, "UI and pixel analysis OK\n");
                if (!GraphicsCaptureSession.IsSupported() || !Environment.UserInteractive)
                    File.AppendAllText(log, "SKIP: no interactive graphics capture session\n");
                else
                {
                    await Task.Delay(400);
                    using var capture = new Capture(target.Handle, new(.3, .3, .4, .4));
                    foreach (var color in new[] { Color.Lime, Color.Red })
                    {
                        target.BackColor = color;
                        bool found = false;
                        for (int i = 0; i < 50 && !found && !capture.Failed; i++)
                        {
                            target.Refresh();
                            await Task.Delay(120);
                            using var frame = capture.Take();
                            if (frame == null) continue;
                            var rgb = Vision.Analyze(frame).Color;
                            found = rgb == (color.ToArgb() & 0xFFFFFF);
                        }
                        if (!found) throw new Exception("Capture did not deliver " + color);
                        File.AppendAllText(log, $"Captured {color.Name}\n");
                    }
                }
                using var control = new Button { Name = "testButton", Text = "Symbiote", Bounds = new(80, 60, 180, 90) };
                target.Controls.Add(control);
                target.Activate();
                var hwnd = target.Handle;
                await Task.Delay(150);
                var rect = Desktop.Bounds(hwnd);
                var point = control.PointToScreen(new Point(30, 20));
                var area = new RegionSpec((point.X - rect.Left) / (double)rect.Width,
                    (point.Y - rect.Top) / (double)rect.Height, 40d / rect.Width, 30d / rect.Height);
                var anchor = await Task.Run(() => Desktop.Detect(hwnd, area));
                if (anchor == null) throw new Exception("UIA anchor missing");
                control.Left += 60;
                var updated = await Task.Run(() => Desktop.Locate(hwnd, anchor));
                if (updated == null || updated.X <= area.X) throw new Exception("UIA tracking failed");
                File.AppendAllText(log, "UIA tracked moved button OK\n");
                if (Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages() == null)
                    File.AppendAllText(log, "SKIP: no OCR language installed\n");
                else
                {
                    using var digits = new Bitmap(320, 100);
                    using var font = new Font("Arial", 44, FontStyle.Bold);
                    using (var g = Graphics.FromImage(digits))
                    {
                        g.Clear(Color.White);
                        g.DrawString("12345", font, Brushes.Black, 18, 12);
                    }
                    var text = await Vision.Read(digits);
                    if (Numbers.Extract(text) != 12345) throw new Exception("OCR received: " + text);
                    File.AppendAllText(log, "OCR number OK\n");
                }
                await Host.TestWorkspace(log);
                result = 0;
            }
            catch (Exception ex) { File.AppendAllText(log, ex.ToString()); }
            finally { target.Close(); }
        };
        Application.Run(target);
        return result;
    }
}
