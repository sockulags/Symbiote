using System.Drawing.Drawing2D;
using static Symbiote.Design;

namespace Symbiote;

internal sealed class Tile : Form
{
    readonly Host host;
    public readonly Snip Node;
    public readonly Feed? Feed;
    internal Tile? Mirror;
    internal Bitmap? Picture => Node.Paused ? null : Feed?.Image ?? Mirror?.Picture;
    public readonly MonitorState State = new();
    internal Recorder? Recorder;
    internal bool Anomaly;
    internal void RememberTrend() => host.Save();
    public bool Transient, Broadcast;
    public Queue<Finding> Alerts { get; } = new();
    public void LogAlert(DateTimeOffset now, string message)
    {
        if (!Node.Track) return;
        Alerts.Enqueue(new Finding(now, Node.Id, Node.Name, "Larm", message));
        while (Alerts.Count > 128 || Alerts.Peek().Time < now.AddHours(-1)) Alerts.Dequeue();
    }
    public bool Shared;
    public bool Passes;
    public string? Status;
    public DateTimeOffset Flash;
    Point? moving;
    Wire? wire;
    int S(int size) => (int)Math.Round(size * DeviceDpi / 96d);
    int TopBar => S(36);
    int BottomBar => S(34);
    Rectangle Port => new(Width - S(94), Height - BottomBar, S(76), BottomBar);
    Rectangle Watch => new(S(8), Height - BottomBar, S(74), BottomBar);
    public Tile(Host host, Snip node, nint hwnd)
    {
        this.host = host;
        Node = node;
        if (node.Source != null) Feed = new Feed(node, hwnd);
        Text = node.Name;
        TopMost = node.Pinned;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = Ink;
        Opacity = Math.Clamp(node.Opacity, .25, 1);
        MinimumSize = new(238, 132);
        Bounds = new Rectangle(node.X, node.Y, Math.Clamp(node.Width, 238, 6000), Math.Clamp(node.Height, 132, 4000));
        Rescue();
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { wire?.Dispose(); wire = null; moving = null; }
            if (e.Control && e.KeyCode == Keys.C) host.Copy(this);
        };
        Shown += (_, _) => MinimumSize = new(S(238), S(132));
        FormClosing += (_, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            BeginInvoke(() => host.Remove(this));
        };
    }

    public void Rescue()
    {
        var b = Screen.FromRectangle(Bounds).WorkingArea;
        Width = Math.Min(Width, b.Width);
        Height = Math.Min(Height, b.Height);
        Left = Math.Clamp(Left, b.Left, Math.Max(b.Left, b.Right - Width));
        Top = Math.Clamp(Top, b.Top, Math.Max(b.Top, b.Bottom - Height));
    }

    public void Remember()
    {
        Node.X = Left; Node.Y = Top; Node.Width = Width; Node.Height = Height;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { wire?.Dispose(); Feed?.Dispose(); }
        base.Dispose(disposing);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x84 || Passes) return;
        var p = PointToClient(Cursor.Position);
        if (p.X >= Width - S(17) && p.Y >= Height - S(17)) m.Result = 17;
    }

    protected override void OnResizeEnd(EventArgs e) { base.OnResizeEnd(e); host.Save(); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right || e.Y < TopBar && e.X >= Width - S(40))
        { host.MenuFor(this); return; }
        if (e.Button != MouseButtons.Left) return;
        if (Port.Contains(e.Location))
        {
            wire = new Wire(Cursor.Position);
            wire.Show();
            Capture = true;
        }
        else if (Watch.Contains(e.Location)) host.Instruct(this);
        else { moving = e.Location; Capture = true; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (wire != null) wire.UpdateEnd(Cursor.Position);
        else if (moving is Point p && e.Button == MouseButtons.Left)
            Location = new Point(Cursor.Position.X - p.X, Cursor.Position.Y - p.Y);
        Cursor = Port.Contains(e.Location) ? Cursors.Cross : Watch.Contains(e.Location) || e.Y < TopBar && e.X >= Width - S(40)
            ? Cursors.Hand : Cursors.SizeAll;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        Capture = false;
        if (moving != null) { moving = null; host.Save(); }
        if (wire == null) return;
        wire.Dispose();
        wire = null;
        host.Link(this, Cursor.Position);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var factor = e.Delta > 0 ? 1.1 : 1 / 1.1;
        Size = new Size(Math.Min(6000, (int)(Width * factor)), Math.Min(4000, (int)(Height * factor)));
        host.Save();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var p = PointToClient(Cursor.Position);
        var status = Node.Paused ? "Pausad" : Feed?.Status ?? Status;
        var accent = status != null || Flash > DateTimeOffset.Now ? Gold : Node.Link != null ? Lilac : Mint;
        using var panel = new SolidBrush(Design.Panel);
        using var border = new Pen(Flash > DateTimeOffset.Now ? Gold : Line, S(1));
        g.FillRectangle(panel, 0, 0, Width, TopBar);
        Eye(g, new(S(11), S(6), S(24), S(24)), accent, p, Environment.TickCount64 % 5100 < 145);
        Design.Text(g, Node.Name, new(S(44), 0, Width - S(148), TopBar), White, 9.5f, true);
        Design.Text(g, Recorder != null ? (Shared ? "REC+" : "REC") : Broadcast ? "UT" : Shared ? "MCP" : Node.Demo != 0 ? "DEMO" : status == null ? "LIVE" : "VILA",
            new(Width - S(96), 0, S(52), TopBar), accent, 8, true, TextFormatFlags.Right);
        Design.Text(g, "•••", new(Width - S(32), 0, S(30), TopBar), White, 10, true);

        var box = new Rectangle(1, TopBar, Width - 2, Height - TopBar - BottomBar);
        if (status != null) Design.Text(g, status, box, Gold, 11, false, TextFormatFlags.HorizontalCenter);
        else if (Node.View == ViewMode.Image && Picture is Bitmap b)
        {
            var scale = Math.Min((double)box.Width / b.Width, (double)box.Height / b.Height);
            int w = (int)(b.Width * scale), h = (int)(b.Height * scale);
            g.DrawImage(b, (Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }
        else DrawData(g, Rectangle.Inflate(box, -S(14), -S(5)), accent);

        using var line = new Pen(Line);
        g.DrawLine(line, 0, Height - BottomBar, Width, Height - BottomBar);
        Design.Text(g, Node.Rule == null ? "＋ Regel" : "● Larm", Watch, Watch.Contains(p) ? White : accent, 9, true);
        var info = Feed?.Warning ?? Node.Rule?.Summary ?? (Node.View == ViewMode.Image ? State.Current?.Text : host.Describe(Node)) ?? "";
        Design.Text(g, info, new(Watch.Right, Watch.Top, Port.Left - Watch.Right, BottomBar), Muted, 8.5f);
        Design.Text(g, "Koppla  ◉", Port, Port.Contains(p) ? White : Lilac, 9, true, TextFormatFlags.Right);
        g.DrawLine(line, Width - S(10), Height - 4, Width - 4, Height - S(10));
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    void DrawData(Graphics g, Rectangle r, Color accent)
    {
        var sample = State.Current;
        bool chart = Node.View == ViewMode.Chart, gauge = Node.View == ViewMode.Gauge;
        var label = sample?.Number?.ToString("N2") ?? sample?.Text;
        int labelHeight = chart ? Math.Min(S(44), r.Height / 2) : r.Height - (gauge ? S(14) : 0);
        Design.Text(g, string.IsNullOrEmpty(label) ? "—" : label,
            new(r.X, r.Y, r.Width, labelHeight), White, Math.Clamp(labelHeight * .45f * 96 / DeviceDpi, 10, 28), true);
        if (gauge && sample?.Number is double percent)
        {
            using var brush = new SolidBrush(accent);
            using var bg = new SolidBrush(Line);
            g.FillRectangle(bg, r.X, r.Bottom - S(9), r.Width, S(7));
            g.FillRectangle(brush, r.X, r.Bottom - S(9), (int)(Math.Clamp(percent, 0, 100) * r.Width / 100), S(7));
        }
        if (!chart) return;
        var data = State.History.Where(x => x.Number.HasValue).TakeLast(180).ToArray();
        if (data.Length < 2)
        {
            Design.Text(g, Node.Track ? "Väntar på mätvärden" : "Historik av", new(r.X, r.Y + labelHeight, r.Width, r.Height - labelHeight), Muted);
            return;
        }
        int height = r.Height - labelHeight - S(7);
        double min = data.Min(n => n.Number!.Value), max = data.Max(n => n.Number!.Value);
        var points = data.Select((n, i) => new PointF(r.Left + r.Width * i / (data.Length - 1f),
            r.Bottom - S(4) - height * (max == min ? .5f : (float)((n.Number!.Value - min) / (max - min))))).ToArray();
        using var stroke = new Pen(accent, S(2));
        using var fill = new LinearGradientBrush(r, Color.FromArgb(68, accent), Color.Transparent, 90f);
        g.FillPolygon(fill, [.. points, new PointF(r.Right, r.Bottom), new PointF(r.Left, r.Bottom)]);
        g.DrawLines(stroke, points);
        var mouse = PointToClient(Cursor.Position);
        if (r.Contains(mouse) && mouse.Y > r.Y + labelHeight)
        {
            int i = Math.Clamp((int)Math.Round((mouse.X - r.X) * (data.Length - 1d) / r.Width), 0, data.Length - 1);
            g.DrawLine(stroke, points[i].X, r.Y + labelHeight, points[i].X, r.Bottom);
            Design.Text(g, $"{data[i].Time:HH:mm:ss}   {data[i].Number:N2}", new(r.X, r.Y, r.Width, labelHeight),
                accent, 9, false, TextFormatFlags.Right);
        }
    }
}

internal sealed class Wire : Form
{
    readonly Point start;
    Point end;
    protected override bool ShowWithoutActivation => true;
    public Wire(Point point)
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = TransparencyKey = Color.Fuchsia;
        ShowInTaskbar = false;
        DoubleBuffered = TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = SystemInformation.VirtualScreen;
        start = end = new Point(point.X - Left, point.Y - Top);
    }
    public void UpdateEnd(Point point) { end = PointToClient(point); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        using var pen = new Pen(Lilac, 4);
        var dx = (end.X - start.X) / 2;
        e.Graphics.DrawBezier(pen, start, new Point(start.X + dx, start.Y), new Point(end.X - dx, end.Y), end);
        e.Graphics.DrawEllipse(pen, end.X - 6, end.Y - 6, 12, 12);
    }
}
