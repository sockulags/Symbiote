namespace Symbiote;

internal sealed class Trends : Bench
{
    readonly Tile[] tiles;
    readonly ComboBox chosen;
    readonly TextBox goal;
    readonly Label trend;
    readonly DataGridView table;
    public Trends(Tile[] tiles, Tile initial) : base("Precognition   ·   Causality")
    {
        this.tiles = tiles;
        chosen = Choices(tiles.Select(t => t.Node.Name).ToArray(), 200);
        chosen.SelectedIndex = Array.IndexOf(tiles, initial);
        goal = Field("", 130);
        goal.PlaceholderText = "Målvärde";
        var learn = Tool(new CheckBox { Text = "Larma vid avvikelse", Checked = initial.Node.DetectAnomaly, AutoSize = true });
        chosen.SelectedIndexChanged += (_, _) => { learn.Checked = Current.Node.DetectAnomaly; UpdateReport(); };
        learn.CheckedChanged += (_, _) =>
        {
            if (learn.Checked) Current.Node.Track = true;
            Current.Node.DetectAnomaly = learn.Checked;
            Current.RememberTrend();
            UpdateReport();
        };
        trend = new Label { Dock = DockStyle.Top, Height = 118, Padding = new Padding(18, 16, 18, 8), ForeColor = Design.Mint, Font = new Font("Segoe UI", 12) };
        Controls.Add(trend); trend.BringToFront();
        table = Body(Table());
        Status.Text = "Positiv tid betyder att B följer A. Största absoluta Pearson-korrelationen inom ±30 s. Statistiska samband bevisar inte orsak.";
        Every(3000, UpdateReport);
        Shown += (_, _) => UpdateReport();
    }
    Tile Current => tiles[chosen.SelectedIndex];
    void UpdateReport()
    {
        if (Current.IsDisposed) { Close(); return; }
        var p = Insights.Predict(Current.State.History, Numbers.Extract(goal.Text));
        trend.Text = !Current.Node.Track ? "Aktivera historik för att lära in en baslinje." :
            p == null ? "Lär in normalvärden … minst 13 mätningar behövs." :
            $"Medel    {p.Mean:N2}      Trend    {p.SlopePerMinute:+0.00;-0.00;0}/min      Baslinje    {p.Count} mätningar\n" +
            (p.Unusual ? "Avvikelse    " : "Inom normalområdet    ") + $"{p.Deviation:N2} σ       " +
            (p.MinutesToTarget is double eta ? $"Linjär prognos till målet    {eta:N1} min" : "Inget mål inom 24 h i nuvarande takt");
        List<(string A, string B, Association R)> rows = [];
        for (int i = 0; i < tiles.Length; i++)
            for (int j = i + 1; j < tiles.Length; j++)
            {
                if (tiles[i].IsDisposed || tiles[j].IsDisposed) continue;
                var r = Insights.Compare(tiles[i].State.History, tiles[j].State.History);
                if (r != null) rows.Add((tiles[i].Node.Name, tiles[j].Node.Name, r));
            }
        var values = rows.OrderByDescending(row => Math.Abs(row.R.Correlation)).Select(row => new[]{row.A,row.B,
            row.R.LagSeconds.ToString("+0;-0;0"),row.R.Correlation.ToString("F3"),row.R.Pairs.ToString()}).ToArray();
        Fill(table, new(["A", "B", "Förskjutning (s)", "Korrelation", "Par"], values));
        if (rows.Count == 0) table.Rows.Add("Väntar på 20 samtidiga mätningar");
    }
}
