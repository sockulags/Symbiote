using System.Text.Json;
using System.Text.Json.Serialization;

namespace Symbiote;

internal sealed partial class Host : ApplicationContext
{
    readonly Dictionary<Guid, Tile> tiles = [];
    readonly System.Windows.Forms.Timer clock = new() { Interval = 115 };
    readonly NotifyIcon tray;
    readonly KeysWindow keys;
    string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Symbiote", "workspace.json");
    readonly JsonSerializerOptions json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    readonly DateTimeOffset started = DateTimeOffset.Now;
    readonly CancellationTokenSource stop = new();
    readonly Queue<Proposal> proposals = new();
    bool busy, selecting, quitting, dirty, serving;
    long next;
    int sourceRevision;
    internal int Revision => sourceRevision;
    internal Observer Attention { get; } = new();
    internal Notice? Bulletin { get; set; }
    void InvalidateInsights()
    {
        sourceRevision++;
        Bulletin = null;
        Attention.Forget();
    }

    // A replacement may change sensitivity as well as units. Invalidate the whole downstream chain.
    void ResetSource(Tile changed)
    {
        InvalidateInsights();
        ForgetExtras(changed);
        var affected = new HashSet<Guid> { changed.Node.Id };
        foreach (var t in tiles.Values)
        {
            if (t.Node.Link is Link link && (affected.Contains(link.Left) || affected.Contains(link.Right)))
                affected.Add(t.Node.Id);
            if (!affected.Contains(t.Node.Id)) continue;
            t.State.Clear(); t.Alerts.Clear(); Unpublish(t);
            t.Shared = false;
            t.Node.CopyOnAlert = false;
        }
        proposals.Clear();
    }

    internal Host(string? testFile = null, string? portable = null)
    {
        if (testFile != null) file = testFile;
        if (portable != null) file = portable;
        keys = new KeysWindow(() => Select(), Freeze);
        tray = new NotifyIcon
        {
            Icon = Design.MakeIcon(),
            Visible = true,
            Text = "Symbiote  ·  Nytt utsnitt",
            ContextMenuStrip = Design.Menu()
        };
        tray.DoubleClick += (_, _) => Select();
        tray.ContextMenuStrip.Opening += (_, _) => BuildTray();
        tray.BalloonTipClicked += (_, _) => { if (proposals.Count > 0) Review(); };
        Restore();
        LoadBoards();
        clock.Tick += (_, _) => Tick();
        clock.Start();
        if (testFile != null) return;
        if (tiles.Count == 0) keys.BeginInvoke(() => Center());
        else if (!keys.Active) Notify("Genvägen används redan", "Dubbelklicka i systemfältet för ett nytt utsnitt.");
    }

    sealed class KeysWindow : Control
    {
        readonly Action select, freeze;
        internal readonly bool Active;
        public KeysWindow(Action select, Action freeze)
        {
            this.select = select;
            this.freeze = freeze;
            Desktop.RegisterHotKey(Handle, 2, 0x400E, (uint)Keys.F);
            Active = Desktop.RegisterHotKey(Handle, 1, 0x400C, (uint)Keys.X);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Desktop.Hotkey) BeginInvoke(m.WParam == 2 ? freeze : select);
            base.WndProc(ref m);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && IsHandleCreated) Desktop.UnregisterHotKey(Handle, 2);
            if (disposing && Active && IsHandleCreated) Desktop.UnregisterHotKey(Handle, 1);
            base.Dispose(disposing);
        }
    }

    public void Notify(string title, string text) => tray.ShowBalloonTip(4500, title, text, ToolTipIcon.Info);

    Tile Add(Snip node, nint hwnd = 0)
    {
        var tile = new Tile(this, node, hwnd);
        if (node.Link is Link link) tile.Transient = tiles[link.Left].Transient || tiles[link.Right].Transient;
        if (node.Link is { Op: Operation.Identity } id && node.MirrorInput)
        {
            tile.Mirror = tiles[id.Left];
            if (node.View == ViewMode.Image && tile.Mirror.Feed == null && tile.Mirror.Mirror == null) node.View = ViewMode.Value;
        }
        tiles.Add(node.Id, tile);
        tile.Show();
        Save();
        return tile;
    }

    void Restore()
    {
        if (!File.Exists(file)) return;
        try
        {
            var nodes = Graph.Order(JsonSerializer.Deserialize<List<Snip>>(File.ReadAllText(file), json) ?? []);
            foreach (var node in nodes) Add(node);
        }
        catch (Exception ex)
        {
            var backup = file + "." + DateTime.Now.Ticks + ".bak";
            try { File.Move(file, backup); }
            catch { file = Path.ChangeExtension(file, "recovery.json"); }
            Notify("Arbetsytan kunde inte läsas", ex.Message);
        }
    }

    public void Save() => dirty = true;

    void Flush()
    {
        if (!dirty) return;
        dirty = false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            foreach (var t in tiles.Values) t.Remember();
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(tiles.Values.Where(t => !t.Transient).Select(t => t.Node), json));
            File.Move(file + ".tmp", file, true);
        }
        catch (Exception e) { Notify("Kunde inte spara arbetsytan", e.Message); }
    }

    public void Remove(Tile t)
    {
        if (!tiles.ContainsKey(t.Node.Id)) return;
        if (tiles.Values.Any(other => other.Node.Link is Link l && (l.Left == t.Node.Id || l.Right == t.Node.Id)))
        {
            Notify("Utsnittet används", "Ta först bort rutorna som använder det i en beräkning.");
            return;
        }
        InvalidateInsights();
        ForgetExtras(t);
        if (peers.Remove(t.Node.Id, out var peer)) peer.Dispose();
        Unpublish(t);
        tiles.Remove(t.Node.Id);
        t.Dispose();
        Save();
    }

    void Tick()
    {
        bool editing = Form.ActiveForm is Shell;
        foreach (var t in tiles.Values)
        {
            // Let the foreground studio/editor take precedence over floating monitors.
            bool pin = t.Node.Pinned && !editing;
            if (t.TopMost != pin) t.TopMost = pin;
            bool fresh = t.Feed?.Refresh() == true;
            if (fresh && t.Recorder != null && t.Feed?.Image is Bitmap b)
            {
                try { t.Recorder.Push(b, DateTimeOffset.Now, t.State.Current?.Text ?? ""); }
                catch (Exception e) { t.Recorder = null; Notify("Black Box", e.Message); }
            }
            if (fresh || t.Visible) t.Invalidate();
        }
        if (Environment.TickCount64 < next) return;
        next = Environment.TickCount64 + 1000;
        Flush();
        PumpGhosts();
        if (!busy) Sample();
    }

    async void Sample()
    {
        busy = true;
        try
        {
            var now = DateTimeOffset.Now;
            var revision = sourceRevision;
            var list = tiles.Values.ToArray();
            var results = await Task.WhenAll(list.Select(async t =>
            {
                if (t.Node.Paused || t.IsDisposed || t.Feed == null) return null;
                return await t.Feed.Sample(now);
            }));
            if (quitting || revision != sourceRevision) return;
            for (int i = 0; i < list.Length; i++)
            {
                var t = list[i];
                if (t.IsDisposed) continue;
                var n = t.Node;
                var reading = results[i];
                t.Status = null;
                if (peers.TryGetValue(n.Id, out var peer) && !n.Paused)
                {
                    reading = peer.Poll(now);
                    if (reading == null) t.Status = "Hive · väntar på aktuellt värde";
                }
                if (n.Demo != 0)
                {
                    double time = (now - started).TotalSeconds;
                    double value = Demonstration.Value(n.Demo is >= 1 and <= 5 ? n.Demo : 2, time);
                    reading = Reading.Numeric(now, Math.Round(value, 1));
                }
                if (t.Mirror is Tile mirror)
                {
                    reading = mirror.State.Current;
                    if (reading == null) t.Status = "Väntar på lokal källa";
                }
                else if (n.Link is Link l)
                {
                    var value = l.Calculate(tiles[l.Left].State.Current?.Number, tiles[l.Right].State.Current?.Number);
                    if (value.HasValue) reading = Reading.Numeric(now, value);
                    else t.Status = "Väntar på två tal";
                }
                if (n.Paused || reading == null) t.State.Invalidate();
                else if (t.State.Update(n, reading))
                {
                    t.Recorder?.Alert(now);
                    t.Flash = now.AddSeconds(4);
                    t.LogAlert(now, n.Rule!.Summary);
                    Notify(n.Name, n.Rule!.Summary);
                    if (n.Sound) System.Media.SystemSounds.Exclamation.Play();
                    if (n.CopyOnAlert) Copy(t);
                }
                bool anomaly = n.DetectAnomaly && !n.Paused && reading?.Number != null && Insights.Predict(t.State.History)?.Unusual == true;
                if (anomaly && !t.Anomaly)
                {
                    t.LogAlert(now, "Avvikande värde");
                    Notify(n.Name, "Avviker minst tre standardavvikelser från tidigare mätningar.");
                    t.Recorder?.Alert(now);
                    t.Flash = now.AddSeconds(4);
                }
                t.Anomaly = anomaly;
                UpdateNetwork(t);
            }
        }
        finally { busy = false; }
    }

    void Quit(bool exit = true)
    {
        quitting = true;
        clock.Stop();
        Save();
        Flush();
        stop.Cancel();
        foreach (var gate in requests.Values) gate.Dispose();
        StopFeatures();
        foreach (var t in tiles.Values) t.Dispose();
        tray.Visible = false;
        tray.Dispose();
        keys.Dispose();
        if (exit) ExitThread();
    }

    void Share(Tile t)
    {
        if (t.Shared) { t.Shared = false; proposals.Clear(); return; }
        if (MessageBox.Show(t, "Tillåt lokala klienter med ditt Windows-konto att läsa namn, aktuell OCR-text, " +
            "färg och upp till 120 tal från denna ruta tills delningen stängs eller appen avslutas? " +
            "Din agent kan skicka data till sin modellleverantör.", "Dela via MCP",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        t.Shared = true;
        if (!serving) Serve();
    }

    async void Serve()
    {
        serving = true;
        try
        {
            await Task.Run(() => Bridge.Serve(req => keys.InvokeAsync(() => Bridge.Execute(req,
                tiles.Values.Where(t => t.Shared).Select(t => (t.Node, t.State)), p =>
                {
                    if (proposals.Count >= 12) throw new InvalidOperationException("Kön är full.");
                    proposals.Enqueue(p);
                    Notify("Förslag från agent", "Granska förslaget i systemfältet.");
                }), stop.Token), stop.Token));
        }
        catch (Exception e)
        {
            if (!quitting)
            {
                foreach (var tile in tiles.Values) tile.Shared = false;
                Notify("MCP stoppades", e.Message);
            }
        }
        finally { serving = false; }
    }

    void Accept(Tile t, Proposal p)
    {
        if (p.Formula == null) Apply(t, p.Instruction);
        else Add(new Snip
        {
            Name = p.Name,
            View = p.Instruction.View!.Value,
            Link = p.Formula,
            X = t.Left,
            Y = t.Bottom + 12,
            Width = t.Width,
            Height = 210
        });
    }

    void Review()
    {
        while (proposals.TryDequeue(out var p))
        {
            if (!tiles.TryGetValue(p.Id, out var t) || !t.Shared) continue;
            if (p.Formula != null && (!tiles.TryGetValue(p.Formula.Right, out var other) || !other.Shared)) continue;
            var question = p.Formula == null ? $"Byt larm för {t.Node.Name}?" :
                $"Skapa {p.Name} från {Describe(new Snip { Link = p.Formula })}?";
            if (MessageBox.Show(t, $"{question}\n\n{p.Instruction.Summary}",
                "Granska agentförslag", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                Accept(t, p);
            return;
        }
    }
}
