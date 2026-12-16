using System.Drawing.Drawing2D;
using static Symbiote.Design;

namespace Symbiote;

internal sealed partial class Host
{
    Workbench? bench;
    Memory? memory;
    internal void Center(Tile? t = null)
    {
        if (bench == null || bench.IsDisposed) bench = new Workbench(this);
        bench.RefreshList(t);
        bench.Show(); bench.WindowState = FormWindowState.Normal; bench.Activate();
    }
    internal void SwitchDesk(Tile t)
    {
        if (memory != null && !memory.IsDisposed) memory.Close();
        memory = new Memory(this, t);
        memory.Show();
    }
    internal void Pet(Tile t)
    {
        using var d = new Studio("Bläck");
        d.Caption("Bläck reagerar på värde, larm och text. Högerklicka för att stänga och dra för att flytta.", 54);
        var mode = d.Pick(["Larma över", "Larma under"]);
        var threshold = d.Field("80");
        d.Button("Visa på skrivbordet", () =>
        {
            if (Numbers.Extract(threshold.Text) is double n) new Creature(t, n, mode.SelectedIndex == 1).Show();
            else Notify("Bläck", "Ange ett numeriskt gränsvärde.");
        }, true);
        d.ShowDialog();
    }
    internal void QuickStart(bool demo)
    {
        if (demo) Demo();
        else Select();
    }
    void StopFeatures()
    {
        foreach (var layer in layers.ToArray()) layer.Close();
        foreach (var peer in peers.Values) peer.Dispose();
        local.Stop().GetAwaiter().GetResult();
        hive.Stop().GetAwaiter().GetResult();
    }
}

internal sealed class Workbench : Bench
{
    readonly Host host;
    readonly ComboBox picker;
    Tile[] available = [];
    Tile? Current => picker.SelectedIndex >= 0 && picker.SelectedIndex < available.Length ? available[picker.SelectedIndex] : null;
    Tile Required => Current is Tile t && !t.IsDisposed ? t : throw new InvalidOperationException("Välj ett utsnitt eller starta demon.");
    public Workbench(Host host) : base("Studion    /    1.0", 890, 584)
    {
        this.host = host;
        MinimumSize = new Size(780, 530);
        Tool(new Label { Text = "S Y M B I O T E     /     1.0", ForeColor = Mint, TextAlign = ContentAlignment.MiddleLeft, Width = 178, Height = 30 });
        picker = Choices([], 238);
        ActionButton("Nytt utsnitt", () => host.QuickStart(false), true);
        ActionButton("Demo", () => { host.QuickStart(true); RefreshList(host.All.Last()); });
        ActionButton("Visual SQL", () => host.Tables());
        var panel = Body(new TableLayoutPanel { RowCount = 3, ColumnCount = 3, Padding = new Padding(14), BackColor = Ink });
        for (int i = 0; i < 3; i++) { panel.ColumnStyles.Add(new(SizeType.Percent, 100f / 3)); panel.RowStyles.Add(new(SizeType.Percent, 100f / 3)); }
        void Card(string title, string description, Action run)
        {
            int index = panel.Controls.Count;
            var button = new Button
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(6),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = Design.Panel,
                AccessibleName = title,
                AccessibleDescription = description
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Line;
            button.Click += (_, _) => Guard(run);
            button.Paint += (_, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                var accent = index % 3 == 0 ? Mint : index % 3 == 1 ? Lilac : Gold;
                using var pen = new Pen(accent, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.TranslateTransform(19, 15);
                switch (index)
                {
                    case 0: g.DrawRectangle(pen, 0, 0, 24, 17); g.DrawRectangle(pen, 10, 8, 18, 14); break;
                    case 1: g.DrawLine(pen, 0, 5, 26, 5); g.DrawLine(pen, 0, 17, 26, 17); g.DrawEllipse(pen, 4, 1, 7, 7); g.DrawEllipse(pen, 16, 13, 7, 7); break;
                    case 2: g.DrawEllipse(pen, 0, 0, 17, 17); g.DrawLine(pen, 16, 16, 24, 24); g.DrawLines(pen, [new Point(3, 10), new Point(7, 6), new Point(12, 11)]); break;
                    case 3: for (int j = 0; j < 3; j++) g.DrawArc(pen, 4 * j, 4 * j, 26 - 8 * j, 26 - 8 * j, 125, 267); break;
                    case 4: g.DrawLines(pen, [new Point(9, 3), new Point(0, 12), new Point(9, 21)]); g.DrawLines(pen, [new Point(19, 3), new Point(28, 12), new Point(19, 21)]); break;
                    case 5: Design.Eye(g, new(0, 0, 29, 29), accent, new(14, 14)); break;
                    case 6: g.DrawLine(pen, 8, 18, 24, 2); g.DrawLine(pen, 13, 21, 27, 7); g.DrawEllipse(pen, 0, 16, 10, 9); break;
                    case 7: g.DrawBezier(pen, 0, 0, 0, 14, 24, 10, 24, 24); g.DrawBezier(pen, 24, 0, 24, 14, 0, 10, 0, 24); g.DrawLine(pen, 4, 4, 20, 4); g.DrawLine(pen, 4, 20, 20, 20); break;
                    case 8: g.DrawEllipse(pen, 10, 0, 8, 8); g.DrawEllipse(pen, 0, 16, 8, 8); g.DrawEllipse(pen, 20, 16, 8, 8); g.DrawLine(pen, 13, 8, 7, 16); g.DrawLine(pen, 16, 8, 21, 16); break;
                }
                g.ResetTransform();
                int w = button.Width;
                Design.Text(g, $"0{index + 1}", new(w - 48, 12, 30, 23), Muted, 9, true, TextFormatFlags.Right);
                Design.Text(g, title, new(18, 46, w - 34, 34), White, 13, true);
                TextRenderer.DrawText(g, description, Font, new Rectangle(18, 82, w - 32, Math.Max(24, button.Height - 84)), Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            };
            panel.Controls.Add(button);
        }
        Card("Portals", "Spegla utsnittet inuti ett annat fönster.", () => host.Paint(PaintMode.Portal, Required, "", ""));
        Card("What If", "Simulera ett värde eller räkna baklänges från ett mål.", () => new Simulator(host.All, Required).Show());
        Card("Forensics", "Följ ett larm bakåt och spara en incidentrapport.", () => new CaseFile(host.All, Required).Show());
        Card("Muscle Memory", "Växla arbetsyta med ett ärende-ID.", () => host.SwitchDesk(Required));
        Card("Invisible API", "Anslut lokala klienter via REST och WebSocket.", () => new Sharing(host, Current, false).Show());
        Card("Bläck", "Låt en liten varelse hålla koll på ditt mätvärde.", () => host.Pet(Required));
        Card("Reality Brushes", "Markera ord, räkna om belopp eller lägg till en anteckning.", () => host.BrushesWindow(Current));
        Card("DNA", "Dela ett recept eller bind om källor från en QR-kod.", () => new Dna(host, Current).Show());
        Card("Hive Mind", "Dela ett mätvärde med en annan dator via TLS.", () => new Sharing(host, Current, true).Show());
        Every(1200, () => RefreshList(Current));
    }
    internal void RefreshList(Tile? initial)
    {
        var current = host.All;
        if (!available.SequenceEqual(current) || !picker.Items.Cast<string>().SequenceEqual(current.Select(t => t.Node.Name)))
        {
            available = current;
            picker.Items.Clear();
            picker.Items.AddRange(available.Select(t => t.Node.Name).ToArray());
        }
        if (available.Length > 0) picker.SelectedIndex = Math.Max(0, Array.IndexOf(available, initial));
        Status.Text = $"{available.Length} rutor     /     API {(host.Publisher(false).Server == null ? "av" : "på")}     /     Hive {(host.Publisher(true).Server == null ? "av" : "på")}     /     Välj en ruta i listan. Högerklicka på själva rutan för fler verktyg.";
    }
}
