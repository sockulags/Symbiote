using static Symbiote.Design;

namespace Symbiote;

internal sealed partial class Host
{
    internal Tile[] EvolutionDemo()
    {
        var existing = new[] { 3, 4, 5 }.Select(id => All.FirstOrDefault(t => t.Node.Demo == id)).ToArray();
        if (existing.All(t => t != null)) return existing.OfType<Tile>().ToArray();
        var result = new List<Tile>();
        var now = DateTimeOffset.Now;
        string[] names = ["Inkommande", "Bearbetade", "Kötryck"];
        for (int i = 0; i < 3; i++)
        {
            var n = new Snip { Name = names[i] + "  ·  demo", Demo = 3 + i, View = ViewMode.Chart, X = 60 + i * 352, Y = 68, Height = 212, Pinned = false };
            var tile = Add(n);
            for (int j = 360; j >= 0; j--)
                tile.State.Update(n, Reading.Numeric(now.AddSeconds(-j), Demonstration.Value(n.Demo, (now - started).TotalSeconds - j)));
            result.Add(tile);
        }
        return result.ToArray();
    }
}

internal sealed class EvolutionWindow : Bench
{
    readonly Host host;
    readonly ComboBox target;
    readonly TextBox limit, lead;
    readonly CheckedListBox inputs;
    readonly Label summary, headline;
    readonly Scorecard scorecard = new();
    readonly Button apply, run, consult;
    readonly CheckBox idle;
    Tile[] options = [];
    Tile[] selected = [];
    Discovery? result;
    CancellationTokenSource? active;
    long nextIdle;
    int revision;
    int generation;
    string report = "";
    [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);

    public EvolutionWindow(Host host, Tile? initial) : base("Evolution Engine", 984, 568)
    {
        this.host = host;
        MinimumSize = new(850, 525);
        target = Choices([], 180);
        target.AccessibleName = "Mål";
        Tool(new Label { Text = "över", AutoSize = true, Padding = new(2, 4, 2, 0) });
        limit = Field("20", 74);
        Tool(new Label { Text = "om", AutoSize = true, Padding = new(2, 4, 2, 0) });
        lead = Field("6", 52);
        Tool(new Label { Text = "s", AutoSize = true, Padding = new(0, 4, 2, 0) });
        limit.AccessibleName = "Övre gräns"; lead.AccessibleName = "Försprång i sekunder";
        run = ActionButton("Sök regler", () => Analyze(), true);
        ActionButton("Prova demo", Demo);
        ActionButton("Läs in rutor", () => LoadTiles(host.All, Current));
        Tools.SetFlowBreak(Tools.Controls[^1], true);
        idle = Tool(new CheckBox { Text = "Sök vid vila", AutoSize = true });
        idle.CheckedChanged += (_, _) => { nextIdle = 0; Status.Text = idle.Checked ? "Söker efter 3 minuters inaktivitet, högst var tionde minut medan fönstret är öppet." : "Viloläge av."; };
        ActionButton("Avbryt", () => { idle.Checked = false; active?.Cancel(); });
        ActionButton("Larmmönster", Patterns);
        apply = ActionButton("Granska larm…", Approve);
        consult = ActionButton("Ta till rådet", () =>
        {
            Verify();
            new CouncilWindow(host, null, report).Show();
        });
        var main = Body(new TableLayoutPanel { ColumnCount = 2, RowCount = 2, Padding = new(18) });
        main.ColumnStyles.Add(new(SizeType.Percent, 31)); main.ColumnStyles.Add(new(SizeType.Percent, 69));
        main.RowStyles.Add(new(SizeType.Absolute, 60)); main.RowStyles.Add(new(SizeType.Percent, 100));
        Label LabelFor(string caption, Color color, int size) => new()
        {
            Text = caption,
            ForeColor = color,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            Padding = new(10, 4, 6, 4),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI Semibold", size)
        };
        main.Controls.Add(LabelFor("Välj 1–8 ingångar", Muted, 10));
        headline = LabelFor("", Mint, 15);
        main.Controls.Add(headline);
        inputs = new CheckedListBox { Dock = DockStyle.Fill, BackColor = Design.Panel, ForeColor = White, CheckOnClick = true, BorderStyle = BorderStyle.None, IntegralHeight = false };
        var listFrame = new System.Windows.Forms.Panel { BackColor = Design.Panel, Dock = DockStyle.Fill, Padding = new Padding(11, 14, 9, 10) };
        inputs.Font = new Font("Segoe UI", 11);
        listFrame.Controls.Add(inputs);
        main.Controls.Add(listFrame);
        var scroll = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0), AutoScroll = true };
        main.Controls.Add(scroll);
        summary = new Label { ForeColor = White, AutoSize = true, UseMnemonic = false, Padding = new(10), Font = new Font("Segoe UI", 11) };
        scroll.Controls.Add(summary); scroll.Controls.Add(scorecard);
        scroll.Resize += (_, _) => summary.MaximumSize = new(Math.Max(280, scroll.ClientSize.Width - 24), 0);
        target.SelectedIndexChanged += (_, _) => Reset();
        limit.TextChanged += (_, _) => Reset();
        lead.TextChanged += (_, _) => Reset();
        inputs.ItemCheck += (_, _) => Reset();
        LoadTiles(host.All, initial);
        Every(5000, () =>
        {
            if (result != null && revision != host.Revision) Reset();
            LastInput info = new() { Size = (uint)Marshal.SizeOf<LastInput>() };
            if (idle.Checked && active == null && Environment.TickCount64 >= nextIdle && GetLastInputInfo(ref info) &&
                unchecked((uint)Environment.TickCount - info.Tick) >= 180000) Analyze();
        });
        FormClosed += (_, _) => active?.Cancel();
    }
    Tile? Current => target.SelectedIndex >= 0 ? options[target.SelectedIndex] : null;
    void LoadTiles(Tile[] tiles, Tile? initial)
    {
        options = tiles;
        target.Items.Clear(); inputs.Items.Clear();
        foreach (var t in tiles)
        {
            target.Items.Add(t.Node.Name);
            inputs.Items.Add(t.Node.Name);
        }
        if (tiles.Length > 0) target.SelectedIndex = Math.Max(0, Array.IndexOf(tiles, initial));
        Reset();
    }
    void Reset()
    {
        generation++;
        active?.Cancel();
        if (host.Bulletin?.Reason == report) host.Bulletin = null;
        result = null; apply.Enabled = consult.Enabled = scorecard.Visible = false;
        summary.Visible = true;
        idle.Checked = false;
        headline.Text = "Vad föregår en hög nivå?";
        summary.Text = "Välj målet i menyn överst. Ange gränsen och hur många sekunder i förväg du vill veta. Kryssa i andra rutor som möjliga ingångar.\n\n" +
            "Sökningen kombinerar tal med +, −, × och ÷. Den äldre delen används för att hitta en regel. Den senaste tredjedelen hålls undan för kontroll.\n\n" +
            "Prova demo för ett färdigt fall med tre simulerade mätserier. Du får se regeln innan du bestämmer om den ska användas.";
        Status.Text = "Bara lokal talhistorik. Sökning vid vila kräver tre minuters inaktivitet. Inga larm skapas automatiskt.";
    }
    internal void Demo()
    {
        var tiles = host.EvolutionDemo();
        LoadTiles(tiles, tiles[^1]); limit.Text = "20"; lead.Text = "6";
        inputs.SetItemChecked(0, true); inputs.SetItemChecked(1, true);
        Activate(); Analyze();
    }
    void Patterns()
    {
        if (active != null) return;
        var chosen = inputs.CheckedIndices.Cast<int>().Select(i => options[i]).Append(Current)
            .OfType<Tile>().Distinct().Where(t => !t.IsDisposed && t.Node.Track).ToArray();
        if (chosen.Length is < 1 or > 9) throw new InvalidOperationException("Välj ett mål och högst åtta andra rutor med historik.");
        Reset();
        var since = DateTimeOffset.UtcNow.AddHours(-1);
        var logs = chosen.Select(t => new AlarmHistory(t.Node.Name, t.Alerts.Where(a => a.Time >= since)
            .Select(a => a.Time.ToUnixTimeSeconds()).ToArray())).ToArray();
        var patterns = AlertPatterns.Find(logs);
        headline.Text = $"Larmmönster    /    {patterns.Length} observationer";
        summary.Text = $"{logs.Sum(l => l.Seconds.Length)} larm på {logs.Length} rutor under den senaste timmen.\n\n" +
            (patterns.Length == 0 ? "Inga tydliga återkommande eller överlappande larm." : string.Join("\n\n", patterns));
        Status.Text = "Minst fem samtidiga larm för överlapp och sju larm för återkommande intervall. Inga regler ändras.";
        if (patterns.Length != 0 && Current is Tile targetTile)
            host.Bulletin = new(targetTile.Node.Id, "Larmmönster", patterns[0], 4);
    }
    internal Discovery? Result => result;
    async void Analyze()
    {
        if (active != null) return;
        if (host.Bulletin?.Reason == report) host.Bulletin = null;
        nextIdle = Environment.TickCount64 + 600000;
        int ticket = generation;
        revision = host.Revision;
        using var lifetime = new CancellationTokenSource();
        active = lifetime;
        run.Enabled = apply.Enabled = consult.Enabled = scorecard.Visible = false;
        summary.Visible = true;
        result = null;
        try
        {
            var goal = Current ?? throw new InvalidOperationException("Välj ett mål eller prova demon.");
            selected = inputs.CheckedIndices.Cast<int>().Select(i => options[i]).ToArray();
            if (selected.Length is < 1 or > 8 || selected.Contains(goal))
                throw new InvalidOperationException("Kryssa i 1–8 andra rutor än målet.");
            foreach (var tile in selected.Append(goal))
                if (tile.IsDisposed || !tile.Node.Track || tile.Node.Paused)
                    throw new InvalidOperationException("Välj aktiva rutor med historik. Läs in rutor igen om du har bytt källor.");
            foreach (var tile in selected)
                if (Package.Select(host.All.Select(t => t.Node), [tile.Node.Id]).Contains(goal.Node))
                    throw new InvalidOperationException("En ingång får inte vara beräknad från målet.");
            if (!int.TryParse(lead.Text, out int seconds) || !double.TryParse(limit.Text.Replace(',', '.'),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double threshold))
                throw new FormatException("Ange en numerisk gräns och hela sekunder.");
            Series Snapshot(Tile t) => Series.Read(t.Node, t.State.History);
            var outcome = Snapshot(goal);
            var series = selected.Select(Snapshot).ToArray();
            headline.Text = "Prövar kombinationer …"; summary.Text = "";
            var found = await Task.Run(() => Evolution.Search(outcome, threshold, seconds, series, lifetime.Token));
            if (IsDisposed || ticket != generation) return;
            lifetime.Token.ThrowIfCancellationRequested();
            if (revision != host.Revision) { Reset(); return; }
            result = found;
            var winner = found.Winner;
            string expression = winner.Formula.Describe(id => series.First(s => s.Id == id).Name);
            report = $"{outcome.Name} > {threshold} om {seconds} s\r\n" +
                $"Signal  {expression}\r\nRegel  {winner.Rule.Summary}\r\n\r\n" +
                $"TRÄNING    /    {winner.Training.Count} mätpunkter\r\n{winner.Training.Summary}\r\n\r\n" +
                $"KONTROLL    /    {winner.Validation.Count} mätpunkter från {DateTimeOffset.FromUnixTimeSeconds(found.Split).ToLocalTime():HH:mm:ss}\r\n{winner.Validation.Summary}\r\n\r\n" +
                $"{found.Tested:N0} gränsvillkor i {found.Formulas} uttryck. Siffrorna gäller mätpunkter, inte separata incidenter.";
            headline.Text = found.Recommended ? "Ett förslag att granska" : "Svagt stöd i historiken";
            summary.Visible = false;
            scorecard.Present(found, $"{outcome.Name} > {threshold} om {seconds} s", expression, report);
            consult.Enabled = true;
            apply.Enabled = found.Recommended;
            Status.Text = "Minst 70 % balanserad träffsäkerhet i båda delarna för att gå vidare. Upprepade försök på samma historik ökar risken för slumpträffar.";
            if (found.Recommended) host.Bulletin = new(goal.Node.Id, "Evolution", report, 4);
        }
        catch (Exception ex)
        {
            if (!IsDisposed && generation == ticket)
            {
                headline.Text = "Inget förslag"; summary.Text = ex is OperationCanceledException ? "Sökningen avbröts." : ex.Message;
            }
        }
        finally { active = null; if (!IsDisposed) run.Enabled = true; }
    }
    void Verify()
    {
        if (result == null || revision != host.Revision || selected.Any(t => t.IsDisposed) || Current is not { IsDisposed: false })
            throw new InvalidOperationException("Kör en ny sökning först.");
    }
    void Approve()
    {
        Verify();
        if (result is not { Recommended: true } found) return;
        var nodes = found.Winner.Formula.Build(found.Winner.Rule);
        if (MessageBox.Show(this, report + $"\n\nSkapa {nodes.Length} nya rutor och aktivera ett tyst larm på signalen? Befintliga regler bevaras.",
            "Godkänn förslaget", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        Verify();
        if (result != found) return;
        host.ImportRecipe(nodes.ToList());
        apply.Enabled = false;
        Status.Text = "Nya rutor skapade. Högerklicka för att ändra eller ta bort larmet.";
    }
}
