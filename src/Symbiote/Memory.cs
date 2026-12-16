using System.Text.Json;
using System.Text.RegularExpressions;
using System.Drawing.Imaging;
using static Symbiote.Design;

namespace Symbiote;

internal sealed partial class Host
{
    internal string ContextFile => file + ".contexts.json";
    internal string CurrentQuery => data is { IsDisposed: false } ? data.Draft : "";
    internal void ImportRecipe(List<Snip> nodes)
    {
        foreach (var n in nodes) Add(n);
    }
    internal void SetQuery(string sql)
    {
        if (sql.Length > 0 || data is { IsDisposed: false }) Tables().Draft = sql;
    }
}

internal sealed class Memory : Bench
{
    readonly Host host;
    readonly Tile tracker;
    readonly ContextBook book;
    readonly TextBox prefix, notes, files, sql;
    readonly CheckBox automatic;
    readonly ComboBox entries;
    string active = "";
    bool pending;
    DateTimeOffset previous;
    public Memory(Host host, Tile tracker) : base("Muscle Memory   /   " + tracker.Node.Name, 850, 560)
    {
        this.host = host;
        this.tracker = tracker;
        book = File.Exists(host.ContextFile) ? JsonSerializer.Deserialize<ContextBook>(File.ReadAllText(host.ContextFile)) ?? new() : new();
        prefix = Field("PROJ", 98);
        automatic = Tool(new CheckBox { AutoSize = true, Text = "Följ ID" });
        entries = Choices(book.Entries.Keys.ToArray());
        entries.DropDownStyle = ComboBoxStyle.DropDown;
        entries.MaxLength = 48;
        ActionButton("Öppna", () =>
        {
            automatic.Checked = false;
            var id = entries.Text.Trim().ToUpperInvariant();
            if (!Regex.IsMatch(id, @"^[A-Z][A-Z0-9]{0,20}-\d{1,12}$")) throw new InvalidOperationException("Skriv ett ID, exempelvis PROJ-42.");
            Switch(id);
        });
        ActionButton("Välj rutor", Choose);
        ActionButton("Spara vy", SaveCurrent, true);
        ActionButton("Hämta SQL", () => sql!.Text = host.CurrentQuery);
        ActionButton("Glöm", Forget);
        var body = Body(new TableLayoutPanel { ColumnCount = 1, RowCount = 6, Padding = new Padding(14) });
        TextBox PanelField(string label)
        {
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
            body.Controls.Add(new Label { Text = label, ForeColor = Lilac, Dock = DockStyle.Fill });
            var field = new TextBox
            {
                Multiline = true,
                MaxLength = 15000,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                BackColor = Design.Panel,
                ForeColor = White,
                BorderStyle = BorderStyle.FixedSingle
            };
            field.TextChanged += (_, _) => pending = true;
            body.Controls.Add(field); return field;
        }
        notes = PanelField("Anteckningar");
        files = PanelField("Filreferenser och dokument   /   Öppnas aldrig automatiskt");
        sql = PanelField("SQL-utkast   /   Tryck Kör SQL i tabellvyn för att köra");
        Status.Text = "Ange prefixet före bindestrecket, t.ex. PROJ för PROJ-42. Följ ID växlar efter två lika mätningar. Sparas lokalt i klartext.";
        Every(450, Track);
        FormClosing += (_, e) => { if (active != "" && pending) Guard(SaveCurrent); };
    }
    void Choose()
    {
        if (active == "") throw new InvalidOperationException("Öppna ett ärende först.");
        var tiles = host.All.Where(t => !t.Transient).ToArray();
        using var form = new Studio("Synliga rutor");
        form.Caption("Dolda rutor fortsätter mäta. Inspelade och delade rutor behålls synliga.", 54);
        var items = form.Items(tiles.Select(t => t.Node.Name).ToArray());
        for (int i = 0; i < tiles.Length; i++) items.SetItemChecked(i, tiles[i].Visible);
        form.Button("Spara vy", () =>
        {
            for (int i = 0; i < tiles.Length; i++)
                if (!tiles[i].IsDisposed) tiles[i].Visible = items.GetItemChecked(i) || AlwaysVisible(tiles[i]);
            Guard(SaveCurrent);
        }, true);
        form.ShowDialog(this);
    }
    static bool AlwaysVisible(Tile t) => t.Shared || t.Broadcast || t.Recorder != null;
    void Track()
    {
        if (tracker.IsDisposed) { Close(); return; }
        if (!automatic.Checked) return;
        var reading = tracker.State.Current;
        if (reading == null) { book.Observe(null, ""); return; }
        if (reading.Time == previous) return;
        previous = reading.Time;
        if (!Regex.IsMatch(prefix.Text, @"^[A-Za-z][A-Za-z0-9]{0,20}$")) { Status.Text = "Ange ett kort ärendeprefix."; return; }
        string? key = book.Observe(reading.Text, prefix.Text);
        if (key != null && key != active) Switch(key);
    }
    void Write()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(host.ContextFile)!);
        File.WriteAllText(host.ContextFile + ".tmp", JsonSerializer.Serialize(book));
        File.Move(host.ContextFile + ".tmp", host.ContextFile, true);
    }
    void SaveCurrent()
    {
        if (active == "") throw new InvalidOperationException("Vänta på ett ID eller öppna en sparad vy.");
        var layout = host.All.Where(t => !t.Transient).Select(t => new Placement(t.Node.Id, t.Left, t.Top, t.Width, t.Height, t.Visible)).ToArray();
        book.Entries[active] = new(notes.Text, files.Text, sql.Text, layout);
        Write();
        pending = false;
        if (!entries.Items.Contains(active)) entries.Items.Add(active);
        entries.SelectedItem = active;
        Status.Text = "Sparad vy   ·   " + active;
    }
    void Switch(string key)
    {
        if (string.IsNullOrEmpty(key) || key == active) return;
        if (active != "") SaveCurrent();
        active = key;
        if (!entries.Items.Contains(key)) entries.Items.Add(key);
        entries.SelectedItem = key;
        if (book.Entries.TryGetValue(key, out var context))
        {
            notes.Text = context.Notes; files.Text = context.References; sql.Text = context.Sql;
            foreach (var pos in context.Layout)
            {
                var t = host.All.FirstOrDefault(t => t.Node.Id == pos.Id);
                if (t == null) continue;
                t.Bounds = new Rectangle(pos.X, pos.Y, pos.Width, pos.Height);
                t.Rescue(); t.Visible = pos.Visible || AlwaysVisible(t);
            }
            host.Save();
            host.SetQuery(sql.Text);
        }
        else { notes.Clear(); files.Clear(); sql.Clear(); }
        pending = false;
        Status.Text = "Aktivt ärende   ·   " + active + "    /    Vyn sparas när du växlar ärende.";
    }
    void Forget()
    {
        if (active == "") return;
        automatic.Checked = false;
        book.Entries.Remove(active); entries.Items.Remove(active); active = "";
        notes.Clear(); files.Clear(); sql.Clear(); Write(); Status.Text = "Vyn borttagen.";
    }
}

internal sealed class Dna : Bench
{
    readonly Host host;
    readonly Tile[] sources;
    readonly CheckedListBox selection;
    internal Dna(Host host, Tile? tile) : base("DNA   /   Recept", 760, 480)
    {
        this.host = host; sources = host.All;
        ActionButton("JSON", () => Save(false), true);
        ActionButton("QR som PNG", () => Save(true));
        ActionButton("Importera och bind…", LoadRecipe);
        selection = Body(new CheckedListBox { CheckOnClick = true, BackColor = Ink, ForeColor = White, BorderStyle = BorderStyle.None });
        foreach (var t in sources) selection.Items.Add(t.Node.Name, tile == null || tile == t);
        Status.Text = "Exporterar namn, beräkningar, vyer, larm och placeringar. Kontrollera namn och regeltext före delning.";
    }
    void Save(bool qr)
    {
        var ids = selection.CheckedIndices.Cast<int>().Select(i => sources[i].Node.Id).ToArray();
        var recipe = Recipe.Create(Package.Select(sources.Select(t => t.Node), ids));
        using var pick = new SaveFileDialog { Filter = qr ? "QR|*.png" : "Symbiote DNA|*.json", FileName = "Recept" };
        if (pick.ShowDialog() != DialogResult.OK) return;
        if (qr) File.WriteAllBytes(pick.FileName, recipe.Png()); else File.WriteAllText(pick.FileName, recipe.Json());
        Status.Text = "Recept sparat. Inga bilder, mätvärden, fönstertitlar eller nycklar exporterades.";
    }
    internal static Recipe ReadPng(string path)
    {
        using var image = Image.FromFile(path);
        if (image.Width > 3000 || image.Height > 3000) throw new InvalidDataException("För stor QR-bild.");
        using var bitmap = new Bitmap(image);
        byte[] rgb = new byte[bitmap.Width * bitmap.Height * 4];
        var pixels = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(pixels.Scan0, rgb, 0, rgb.Length); }
        finally { bitmap.UnlockBits(pixels); }
        return Recipe.ReadQr(rgb, bitmap.Width, bitmap.Height);
    }
    void LoadRecipe()
    {
        using var pick = new OpenFileDialog { Filter = "Recept|*.json;*.png" };
        if (pick.ShowDialog() != DialogResult.OK) return;
        if (new FileInfo(pick.FileName).Length > 2000000) throw new InvalidDataException("För stor fil.");
        var recipe = Path.GetExtension(pick.FileName).Equals(".png", StringComparison.OrdinalIgnoreCase) ?
            ReadPng(pick.FileName) : Recipe.Parse(File.ReadAllText(pick.FileName));
        var active = host.All;
        if (active.Length == 0) throw new InvalidOperationException("Skapa lokala källor innan du importerar.");
        Dictionary<int, Guid> map = [];
        for (int i = 0; i < recipe.Items.Length; i++)
        {
            var n = recipe.Items[i];
            if (n.Left != null) continue;
            using var d = new Studio("Bind lokal källa");
            d.Caption($"Välj en befintlig ruta som ger värdet för {n.Name}.", 50);
            var choice = d.Pick(active.Select(t => t.Node.Name).ToArray());
            d.Button("Använd", () => map[i] = active[choice.SelectedIndex].Node.Id, true);
            d.ShowDialog(this);
            if (!map.ContainsKey(i)) return;
        }
        if (map.Values.Any(id => host.All.All(t => t.Node.Id != id))) throw new InvalidOperationException("Källan stängdes.");
        var summary = string.Join("\n", recipe.Items.Take(12).Select(i => $"{i.Name}  ·  {i.View}  {i.Rule?.Summary}"));
        if (MessageBox.Show(this, $"Skapa {recipe.Items.Length} nya rutor? Visa upp till 12 nedan.\n\n{summary}", "DNA", MessageBoxButtons.YesNo) == DialogResult.Yes)
            host.ImportRecipe(recipe.Bind(map));
    }
}
