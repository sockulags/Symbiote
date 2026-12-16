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
            Size = new Size(480, 300), Text = "Symbiote test", BackColor = Color.Lime,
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
                result = 0;
            }
            catch (Exception ex) { File.AppendAllText(log, ex.ToString()); }
            finally { target.Close(); }
        };
        Application.Run(target);
        return result;
    }
}
