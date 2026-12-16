using System.Drawing.Drawing2D;

namespace Symbiote;

internal static class Design
{
    internal static readonly Color Ink = Color.FromArgb(12, 16, 25), Panel = Color.FromArgb(22, 29, 43),
        Line = Color.FromArgb(45, 56, 76), White = Color.FromArgb(243, 247, 254),
        Muted = Color.FromArgb(170, 184, 206), Mint = Color.FromArgb(82, 232, 198),
        Lilac = Color.FromArgb(184, 158, 255), Gold = Color.FromArgb(255, 192, 113);

    internal static void Text(Graphics g, string s, Rectangle box, Color color, float size = 9,
        bool bold = false, TextFormatFlags align = TextFormatFlags.Left)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        Canvas.Write(g, s, box, color, size * g.DpiY / 72, bold, align.HasFlag(TextFormatFlags.Right) ? StringAlignment.Far :
            align.HasFlag(TextFormatFlags.HorizontalCenter) ? StringAlignment.Center : StringAlignment.Near);
    }

    internal static void Eye(Graphics g, Rectangle r, Color color, Point cursor, bool blink = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float unit = r.Width / 24f, x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f;
        using var pen = new Pen(color, 2 * unit) { LineJoin = LineJoin.Round };
        using var b = new SolidBrush(color);
        float h = (blink ? 1 : 10) * unit;
        using var shape = new GraphicsPath();
        shape.AddBezier(x - 11 * unit, y, x - 5 * unit, y - h, x + 5 * unit, y - h, x + 11 * unit, y);
        shape.AddBezier(x + 11 * unit, y, x + 5 * unit, y + h, x - 5 * unit, y + h, x - 11 * unit, y);
        shape.CloseFigure();
        g.DrawPath(pen, shape);
        if (blink) return;
        var dx = Math.Clamp((cursor.X - x) / 80, -1, 1) * 2 * unit;
        var dy = Math.Clamp((cursor.Y - y) / 80, -1, 1) * unit;
        g.FillEllipse(b, x + dx - 4 * unit, y + dy - 4 * unit, 8 * unit, 8 * unit);
    }

    internal static Icon MakeIcon()
    {
        using var bitmap = new Bitmap(64, 64);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(Ink);
        Canvas.Prepare(g, 1); Canvas.Brand(g, 3, 3, 58);
        var h = bitmap.GetHicon();
        try { return (Icon)Icon.FromHandle(h).Clone(); }
        finally { DestroyIcon(h); }
    }

    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);

    internal static ContextMenuStrip Menu() => new()
    {
        BackColor = Panel,
        ForeColor = White,
        Font = new Font("Segoe UI", 10),
        Renderer = new DarkRenderer(),
        Padding = new Padding(3)
    };

    sealed class DarkRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var brush = new SolidBrush(e.Item.Selected ? Line : Panel);
            e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            using var brush = new SolidBrush(Mint);
            e.Graphics.FillEllipse(brush, Rectangle.Inflate(e.ImageRectangle, -4, -4));
        }
    }

    internal static ToolStripMenuItem Add(this ContextMenuStrip menu, string label, Action click, bool check = false)
    {
        var item = new ToolStripMenuItem(label.Replace("&", "&&")) { Checked = check, Padding = new Padding(3, 5, 6, 5) };
        item.Click += (_, _) => click();
        menu.Items.Add(item);
        return item;
    }
}

internal sealed class Studio : Shell
{
    int y = 16;
    readonly System.Windows.Forms.Panel content;
    public Studio(string title) : base(false)
    {
        Text = "Symbiote   /   " + title;
        TopMost = true;
        content = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, AutoScroll = true };
        Controls.Add(content); content.BringToFront();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
    }
    T Put<T>(T c, int height) where T : Control
    {
        c.SetBounds(24, y, 412, height);
        content.Controls.Add(c);
        y += height + 10;
        ClientSize = new Size(468, y + 72);
        return c;
    }
    public Label Caption(string text, int h = 44, Color? color = null) =>
        Put(new Label { Text = text, ForeColor = color ?? Design.Muted, UseMnemonic = false }, h);
    public TextBox Field(string text)
    {
        var box = Put(new InputFrame(text, 412, height: 38), 38);
        box.Edit.MaxLength = 300;
        return box.Edit;
    }
    public ComboBox Pick(string[] options, int index = 0) => Put(new Choice(options, 412, index), 36);
    public CheckedListBox Items(string[] choices)
    {
        var list = Put(new CheckedListBox { BackColor = Design.Panel, ForeColor = Design.White, CheckOnClick = true, BorderStyle = BorderStyle.None }, choices.Length == 0 ? 0 : Math.Clamp(choices.Length * 24 + 6, 48, 160));
        list.Items.AddRange(choices);
        return list;
    }
    public Button Button(string label, Action action, bool primary = false)
    {
        var b = Put(PaintedButton.ActionKey(label, () => { Close(); action(); }, primary), 40);
        if (primary) AcceptButton = b;
        return b;
    }
}

internal sealed class Selector : Form
{
    Point? start;
    public Rectangle Selection { get; private set; }
    public Selector()
    {
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        DoubleBuffered = TopMost = true;
        BackColor = Design.Ink;
        Opacity = 0.48;
        Cursor = Cursors.Cross;
        Bounds = SystemInformation.VirtualScreen;
        Shown += (_, _) => { Bounds = SystemInformation.VirtualScreen; Activate(); };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) { Close(); return; }
            start = e.Location;
            Capture = true;
        };
        MouseMove += (_, _) => Invalidate();
        MouseUp += (_, e) =>
        {
            if (start == null) return;
            Selection = RectangleToScreen(Area(e.Location));
            DialogResult = Selection.Width >= 8 && Selection.Height >= 8 ? DialogResult.OK : DialogResult.Cancel;
        };
    }

    Rectangle Area(Point p)
    {
        var a = start ?? p;
        return new Rectangle(Math.Min(a.X, p.X), Math.Min(a.Y, p.Y), Math.Abs(a.X - p.X), Math.Abs(a.Y - p.Y));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = PointToClient(Cursor.Position);
        var r = Area(p);
        using var pen = new Pen(Design.Mint, 3);
        e.Graphics.DrawRectangle(pen, r);
        string label = start == null ? "Dra över ett fönster   /   Esc avbryter" : $"{r.Width} × {r.Height}";
        Design.Text(e.Graphics, label, new(p.X + 12, p.Y + 12, 400, 32), Color.White, 12, true);
    }
}
