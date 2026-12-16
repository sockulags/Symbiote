using static Symbiote.Design;

namespace Symbiote;

internal record Word(string Text, double X, double Y, double Width, double Height);
internal record Scan(string Text, Word[] Words)
{
    internal double[] Suggest()
    {
        if (Words.Length < 4) return [];
        var lines = Lines([]);
        if (lines.Length < 2) return [];
        var result = new List<double>();
        var spans = Words.OrderBy(w => w.X).ToArray();
        double edge = spans[0].X + spans[0].Width;
        foreach (var word in spans.Skip(1))
        {
            if (word.X - edge > .027) result.Add((edge + word.X) / 2);
            edge = Math.Max(edge, word.X + word.Width);
        }
        return result.Take(63).ToArray();
    }

    internal PageRow[] Lines(double[] cuts)
    {
        var rows = new List<List<Word>>();
        foreach (var w in Words.OrderBy(w => w.Y + w.Height / 2))
        {
            if (rows.Count == 0 || w.Y + w.Height / 2 > rows[^1].Average(v => v.Y + v.Height * 1.1))
                rows.Add([]);
            rows[^1].Add(w);
        }
        return rows.Select(row =>
        {
            var cells = Enumerable.Range(0, cuts.Length + 1).Select(i =>
                string.Join(" ", row.Where(w => cuts.Count(c => c < w.X + w.Width * .5) == i)
                    .OrderBy(w => w.X).Select(w => w.Text))).ToArray();
            double y = row.Min(w => w.Y);
            return new PageRow(cells, y, row.Max(w => w.Y + w.Height) - y);
        }).ToArray();
    }
}

internal class Bench : Shell
{
    internal readonly FlowLayoutPanel Tools = new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        Padding = new(13, 9, 13, 9),
        BackColor = Design.Panel
    };
    internal readonly Label Status = new()
    {
        Dock = DockStyle.Bottom,
        Height = 48,
        Padding = new(18, 4, 18, 4),
        ForeColor = Muted,
        BackColor = Design.Panel,
        TextAlign = ContentAlignment.MiddleLeft,
        UseMnemonic = false
    };
    public Bench(string name, int width = 930, int height = 580) : base(true)
    {
        Text = "Symbiote    /    " + name;
        ClientSize = new Size(width + 8, height + 80);
        MinimumSize = new Size(580, 420);
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };
        Controls.AddRange([Tools, Status]);
        TitleStrip.SendToBack();
    }
    protected T Body<T>(T c) where T : Control
    {
        c.Dock = DockStyle.Fill;
        Controls.Add(c);
        c.BringToFront();
        return c;
    }
    protected T Tool<T>(T c) where T : Control
    {
        c.Margin = new Padding(4, c is CheckBox ? 11 : 4, 4, 4);
        Tools.Controls.Add(c);
        return c;
    }
    protected Button ActionButton(string name, Action action, bool primary = false)
    {
        var b = Tool(PaintedButton.ActionKey(name, () => Guard(action), primary));
        void Fit()
        {
            using var font = new Font("Segoe UI Semibold", 10.25f);
            b.Width = Math.Max(Px(57), TextRenderer.MeasureText(b.Text, font).Width + Px(18));
            b.Height = Px(35);
            b.AccessibleName = b.Text;
        }
        Fit(); b.TextChanged += (_, _) => Fit();
        return b;
    }
    protected void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { Status.Text = ex.Message; }
    }
    protected TextBox Field(string text, int width = 132) => Tool(new InputFrame(text, width)).Edit;
    protected ComboBox Choices(string[] labels, int width = 140) => Tool(new Choice(labels, width));
    protected void Every(int ms, Action callback)
    {
        var timer = new System.Windows.Forms.Timer { Interval = ms };
        timer.Tick += (_, _) => Guard(callback);
        Shown += (_, _) => timer.Start();
        Disposed += (_, _) => timer.Dispose();
    }
    protected static DataGridView Table() => new()
    {
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        ColumnHeadersHeight = 42,
        CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        BorderStyle = BorderStyle.None,
        BackgroundColor = Ink,
        GridColor = Line,
        RowHeadersVisible = false,
        ReadOnly = true,
        EnableHeadersVisualStyles = false,
        RowTemplate = { Height = 42 },
        ColumnHeadersDefaultCellStyle = new() { ForeColor = Muted, BackColor = Canvas.Soft, Padding = new Padding(12, 0, 6, 0), WrapMode = DataGridViewTriState.False },
        DefaultCellStyle = new()
        {
            ForeColor = White,
            BackColor = Ink,
            SelectionBackColor = Color.FromArgb(29, 75, 79),
            SelectionForeColor = White,
            Padding = new Padding(12, 0, 6, 0)
        },
        AlternatingRowsDefaultCellStyle = new() { BackColor = Canvas.Rail }
    };
    protected static void Fill(DataGridView grid, GridData data)
    {
        grid.SuspendLayout();
        try
        {
            int scroll = Math.Max(0, grid.FirstDisplayedScrollingRowIndex);
            grid.Columns.Clear();
            for (int i = 0; i < data.Headers.Length; i++)
            {
                grid.Columns.Add("C" + i, data.Headers[i]);
                grid.Columns[i].MinimumWidth = Math.Clamp(42 + data.Headers[i].Length * 9, 118, 380);
                grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable;
            }
            if (data.Rows.Length > 0) grid.Rows.Add(data.Rows.Length);
            for (int i = 0; i < data.Rows.Length; i++) grid.Rows[i].SetValues(data.Rows[i].Cast<object>().ToArray());
            grid.ClearSelection();
            if (scroll < grid.RowCount && scroll > 0) grid.FirstDisplayedScrollingRowIndex = scroll;
        }
        finally { grid.ResumeLayout(); }
    }
    internal static void Export(GridData data)
    {
        using var pick = new SaveFileDialog { Filter = "CSV|*.csv|JSON|*.json|Excel XML|*.xml|SQLite|*.sqlite", FileName = "Symbiote" };
        if (pick.ShowDialog() == DialogResult.OK) VisualSql.Export(pick.FileName, data);
    }
}

internal sealed class Surface : Control
{
    public Surface()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Design.Ink;
        Cursor = Cursors.Cross;
    }
    public Rectangle Fit(Bitmap image)
    {
        double f = Math.Min(Width / (double)image.Width, Height / (double)image.Height);
        int w = Math.Max(1, (int)(image.Width * f)), h = Math.Max(1, (int)(image.Height * f));
        return new((Width - w) / 2, (Height - h) / 2, w, h);
    }
    public Point Pixel(Bitmap b, Point p)
    {
        var r = Fit(b);
        return new(Math.Clamp((int)((p.X - r.Left) * (double)b.Width / r.Width), 0, b.Width - 1),
            Math.Clamp((int)((p.Y - r.Top) * (double)b.Height / r.Height), 0, b.Height - 1));
    }
}
