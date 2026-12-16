using System.Drawing.Drawing2D;

namespace Symbiote;

internal static class Design
{
    internal static readonly Color Ink = Color.FromArgb(17, 20, 27), Panel = Color.FromArgb(26, 31, 41),
        Line = Color.FromArgb(52, 60, 74), White = Color.FromArgb(240, 244, 250),
        Muted = Color.FromArgb(166, 178, 197), Mint = Color.FromArgb(97, 235, 190),
        Lilac = Color.FromArgb(181, 159, 255), Gold = Color.FromArgb(255, 195, 110);

    internal static void Text(Graphics g, string s, Rectangle box, Color color, float size = 9,
        bool bold = false, TextFormatFlags align = TextFormatFlags.Left)
    {
        if (box.Width <= 0 || box.Height <= 0) return;
        using var font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(g, s, font, box, color, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
            TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | align);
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
        Eye(g, new Rectangle(4, 4, 56, 56), Mint, new Point(32, 32));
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

internal sealed class Studio : Form
{
    int y = 22;
    static readonly Font Body = new("Segoe UI", 10);
    public Studio(string title)
    {
        Text = "Symbiote   /   " + title;
        BackColor = Design.Ink;
        ForeColor = Design.White;
        Font = Body;
        Icon = Design.MakeIcon();
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        TopMost = true;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Caption("S Y M B I O T E     /     " + title.ToUpperInvariant(), 28, Design.Mint);
    }

    T Put<T>(T c, int height) where T : Control
    {
        c.SetBounds(24, y, 400, height);
        Controls.Add(c);
        y += height + 10;
        ClientSize = new Size(448, y + 14);
        return c;
    }

    public Label Caption(string text, int h = 44, Color? color = null) =>
        Put(new Label { Text = text, ForeColor = color ?? Design.Muted, UseMnemonic = false }, h);
    public TextBox Field(string text) => Put(new TextBox
    {
        Text = text,
        BackColor = Design.Panel,
        ForeColor = Design.White,
        BorderStyle = BorderStyle.FixedSingle,
        Font = new Font("Segoe UI", 12),
        MaxLength = 300
    }, 30);
    public ComboBox Pick(string[] options, int index = 0)
    {
        var box = Put(new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            BackColor = Design.Panel,
            ForeColor = Design.White
        }, 30);
        box.Items.AddRange(options);
        box.SelectedIndex = index;
        return box;
    }
    public CheckedListBox Items(string[] choices)
    {
        var list = Put(new CheckedListBox { BackColor = Design.Panel, ForeColor = Design.White, CheckOnClick = true, BorderStyle = BorderStyle.None }, 160);
        list.Items.AddRange(choices);
        return list;
    }
    public Button Button(string label, Action action, bool primary = false)
    {
        var b = Put(new Button
        {
            Text = label,
            BackColor = primary ? Design.Mint : Design.Panel,
            ForeColor = primary ? Design.Ink : Design.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        }, 40);
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => { Close(); action(); };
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
