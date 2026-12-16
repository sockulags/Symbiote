using static Symbiote.Design;
using static Symbiote.Canvas;

namespace Symbiote;

// Common title strip for the editor, studio and modal dialogs.
internal class Shell : Form
{
    internal int Px(int units) => (int)Math.Round(units * DeviceDpi / 96d);
    internal int Units(int pixels) => (int)Math.Round(pixels * 96d / DeviceDpi);
    readonly bool resizable;
    internal readonly System.Windows.Forms.Panel TitleStrip;
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern nint SendMessage(nint hwnd, int message, nint wparam, nint lparam);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    protected Shell(bool resizable, bool studio = false)
    {
        this.resizable = resizable;
        BackColor = Ink; ForeColor = White;
        AutoScaleDimensions = new(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 10);
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = MinimizeBox = resizable;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
        DoubleBuffered = ResizeRedraw = true;
        Icon = MakeIcon();
        Padding = new(4);
        TitleStrip = new System.Windows.Forms.Panel { Height = studio ? 68 : 48, Dock = DockStyle.Top, BackColor = Ink };
        Controls.Add(TitleStrip);
        TitleStrip.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2 && resizable) { Zoom(); return; }
            ReleaseCapture(); SendMessage(Handle, 0xA1, 2, 0);
        };
        TitleStrip.Paint += (_, e) =>
        {
            var g = e.Graphics;
            Prepare(g, DeviceDpi / 96f);
            if (studio)
            {
                Brand(g, 19, 14, 39);
                Write(g, "Symbiote", new(67, 1, 150, 65), White, 22, true);
            }
            else
            {
                Brand(g, 15, 9, 29);
                string name = Text.Contains('/') ? Text[(Text.IndexOf('/') + 1)..].Trim() : Text;
                Write(g, name, new(55, 0, Units(TitleStrip.Width) - (resizable ? 202 : 110), 46), White, 16, true);
            }
            LineAt(g, Line, 0, Units(TitleStrip.Height) - 1, Units(TitleStrip.Width), Units(TitleStrip.Height) - 1);
        };
        TextChanged += (_, _) => TitleStrip.Invalidate();
        void Add(string glyph, string title, int pos, Action click)
        {
            var b = new PaintedButton(title, click, (g, w, h, hot) =>
            {
                if (hot) Plate(g, new(1, 1, w - 2, h - 2), glyph == "close" ? Color.FromArgb(195, 58, 77) : Soft, 6);
                Glyph(g, glyph == "max" && WindowState == FormWindowState.Maximized ? "restore" : glyph,
                    (w - 17) / 2f, (h - 17) / 2f, 17, hot ? White : Muted);
            })
            { TabStop = false };
            TitleStrip.Controls.Add(b);
            b.SetBounds(TitleStrip.Width - 8 - pos * 40, studio ? 15 : 5, 39, 36);
            b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        }
        Add("close", "Stäng", 1, Close);
        if (resizable)
        {
            Add("max", "Maximera eller återställ", 2, Zoom);
            Add("min", "Minimera", 3, () => WindowState = FormWindowState.Minimized);
        }
        void Zoom()
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else { MaximizedBounds = Screen.FromHandle(Handle).WorkingArea; WindowState = FormWindowState.Maximized; }
            TitleStrip.Invalidate(true);
        }
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int value = 2;
        DwmSetWindowAttribute(Handle, 33, ref value, sizeof(int));
    }
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;
        if (Height > area.Height || Width > area.Width)
        {
            MinimumSize = new(Math.Min(area.Width, MinimumSize.Width), Math.Min(area.Height, MinimumSize.Height));
            Size = new(Math.Min(area.Width, Width), Math.Min(area.Height, Height));
            CenterToScreen();
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var edge = new Pen(Line);
        e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
    }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x84 || !resizable || WindowState != FormWindowState.Normal) return;
        var p = PointToClient(Cursor.Position);
        bool l = p.X < Padding.Left, r = p.X >= ClientSize.Width - Padding.Right;
        bool t = p.Y < Padding.Top, b = p.Y >= ClientSize.Height - Padding.Bottom;
        if (l || r || t || b)
            m.Result = t ? l ? 13 : r ? 14 : 12 : b ? l ? 16 : r ? 17 : 15 : l ? 10 : 11;
    }
}

// Draw the hint on classic Windows themes too. Keep editing and IME native.
internal sealed class PromptBox : TextBox
{
    internal string Hint = "";
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg is not (0xf or 0x318 or 0x317) || IsDisposed || !IsHandleCreated ||
            Hint.Length == 0 || TextLength != 0 || Focused) return;
        using var g = m.Msg != 0xf && m.WParam != 0 ? Graphics.FromHdc(m.WParam) : Graphics.FromHwnd(Handle);
        float s = DeviceDpi / 96f;
        Prepare(g, s);
        Write(g, Hint, new(0, 0, Width / s, Height / s), Quiet, 13.5f, false, StringAlignment.Near, Multiline);
    }
}

internal sealed class InputFrame : System.Windows.Forms.Panel
{
    internal readonly TextBox Edit;
    readonly string icon;
    readonly string hint;
    internal InputFrame(string text, int width, string icon = "", string hint = "", int height = 35)
    {
        this.icon = icon; this.hint = hint;
        DoubleBuffered = ResizeRedraw = true;
        Edit = new PromptBox { Hint = icon == "search" ? "Sök verktyg" : "", Text = text, BorderStyle = BorderStyle.None, BackColor = Ink, ForeColor = White, Font = new Font("Segoe UI", 10) };
        Controls.Add(Edit);
        Edit.GotFocus += (_, _) => { Edit.Invalidate(); Invalidate(); };
        Edit.LostFocus += (_, _) => { Edit.Invalidate(); Invalidate(); };
        Edit.TextChanged += (_, _) => { if (hint.Length > 0) Invalidate(); };
        MouseDown += (_, _) => Edit.Focus();
        Cursor = Cursors.IBeam;
        Size = new(width, height);
    }
    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (Edit == null) return;
        int pad = (int)(DeviceDpi / 96f * (icon == "" ? 10 : 38));
        Edit.SetBounds(pad, (Height - Edit.PreferredHeight) / 2, Math.Max(10, Width - pad - (int)((hint == "" ? 10 : 71) * DeviceDpi / 96f)), Edit.PreferredHeight);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float scale = DeviceDpi / 96f, w = Width / scale, h = Height / scale;
        Prepare(g, scale);
        Plate(g, new(.5f, .5f, w - 1, h - 1), Ink, 8, Edit.Focused ? Mint : Line);
        if (icon != "") Glyph(g, icon, 11, (h - 18) / 2, 18, Quiet);
        if (hint.Length != 0)
        {
            Plate(g, new(w - 61, (h - 22) / 2, 51, 22), Soft, 5);
            Write(g, hint, new(w - 61, 0, 51, h), Muted, 11.5f, true, StringAlignment.Center);
        }
    }
}

internal sealed class Choice : ComboBox
{
    internal Choice(string[] options, int width, int index = 0)
    {
        Width = width; FlatStyle = FlatStyle.Flat; BackColor = Ink; ForeColor = White;
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed; ItemHeight = 28;
        Items.AddRange(options);
        if (options.Length != 0) SelectedIndex = index;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        var g = e.Graphics;
        var save = g.Save();
        bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
        using var bg = new SolidBrush(selected ? Soft : Ink);
        g.FillRectangle(bg, e.Bounds);
        float s = DeviceDpi / 96f;
        Prepare(g, s);
        if (e.Index >= 0 && e.Index < Items.Count)
            Write(g, GetItemText(Items[e.Index]), new(e.Bounds.X / s + 8, e.Bounds.Y / s, e.Bounds.Width / s - 12, e.Bounds.Height / s), selected ? Mint : White, 13.5f);
        g.Restore(save);
    }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg is not (0xf or 0x318 or 0x317) || IsDisposed || !IsHandleCreated || DropDownStyle != ComboBoxStyle.DropDownList) return;
        using var g = m.Msg != 0xf && m.WParam != 0 ? Graphics.FromHdc(m.WParam) : Graphics.FromHwnd(Handle);
        float s = DeviceDpi / 96f, w = Width / s, h = Height / s;
        Prepare(g, s);
        using var background = new SolidBrush(Parent?.BackColor ?? Ink);
        g.FillRectangle(background, -1, -1, w + 2, h + 2);
        Plate(g, new(.5f, .5f, w - 1, h - 1), Ink, 7, Focused ? Mint : Line);
        Write(g, Text, new(10, 0, w - 36, h), Enabled ? White : Quiet, 13.5f);
        Glyph(g, "chevron", w - 24, (h - 16) / 2, 16, Muted);
    }
}
