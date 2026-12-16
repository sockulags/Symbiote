using static Symbiote.Design;
using static Symbiote.Canvas;

namespace Symbiote;

internal sealed class CouncilWindow : Bench
{
    readonly Host host;
    readonly TextBox question;
    readonly PromptBox packet, response, preview;
    readonly List<PaintedButton> tabs = [];
    int role;
    readonly Label caption;
    readonly Button send, stop, compare, choose, original, copy;
    readonly string[] answers = ["", "", ""];
    readonly string?[] paths = new string?[2];
    CancellationTokenSource? active;
    int current;
    bool switching;
    string legend = "";
    internal CouncilWindow(Host host, Tile? tile, string? report = null) : base("The Council    /    Fallgranskning", 1050, 674)
    {
        this.host = host;
        MinimumSize = new(800, 540);
        question = Field("Vad kan förklara förloppet och hur testar jag det?", 462);
        question.MaxLength = 1000;
        question.AccessibleName = "Fråga till rådet";
        choose = ActionButton("Välj underlag…", SelectEvidence);
        compare = ActionButton("Jämför svar", Compare, true);
        Tools.SetFlowBreak(ActionButton("Nytt fall", ClearCase), true);
        ActionButton("Kopiera uppdrag", () => { Clipboard.SetText(Prompt()); Status.Text = "Uppdraget finns i urklipp. Klistra in det i klienten och lägg svaret i fältet till höger."; });
        send = ActionButton("Kör med klient…", Send);
        stop = ActionButton("Avbryt körning", () => active?.Cancel());
        original = ActionButton("Visa svar", () => ShowRole(role));
        copy = ActionButton("Kopiera vy", () => { if (response!.TextLength != 0) Clipboard.SetText(response.Text); });
        var body = Body(new TableLayoutPanel { ColumnCount = 2, RowCount = 5, Padding = new(12, 14, 12, 12) });
        body.ColumnStyles.Add(new(SizeType.Percent, 50)); body.ColumnStyles.Add(new(SizeType.Percent, 50));
        body.RowStyles.Add(new(SizeType.Absolute, 72));
        body.RowStyles.Add(new(SizeType.Absolute, 39)); body.RowStyles.Add(new(SizeType.Percent, 36));
        body.RowStyles.Add(new(SizeType.Absolute, 39)); body.RowStyles.Add(new(SizeType.Percent, 64));
        var clients = new TableLayoutPanel { ColumnCount = 3, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
        string[] roles = ["Analys", "Motbevis", "Experiment"];
        string[] icons = ["code", "search", "trend"];
        Color[] colors = [Mint, Peach, Lilac];
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            clients.ColumnStyles.Add(new(SizeType.Percent, 100f / 3));
            var tab = new PaintedButton(Council.Names[i], () => ShowRole(k), (g, w, h, hot) =>
            {
                bool on = role == k && current >= 0;
                Color color = colors[k];
                Plate(g, new(.5f, .5f, w - 1, h - 1), on ? Fade(color, 24) : hot ? Soft : Design.Panel, 10, on ? Fade(color, 162) : Line);
                Plate(g, new(14, (h - 34) / 2, 34, 34), Fade(color, 30), 9);
                Glyph(g, icons[k], 20, (h - 22) / 2, 22, color);
                Write(g, Council.Names[k], new(60, 9, w - 138, 24), White, 15, true);
                Write(g, roles[k], new(60, 32, w - 110, 20), Muted, 12.5f);
                bool hasAnswer = !string.IsNullOrWhiteSpace(answers[k]);
                Write(g, active != null && k == role ? "Körs" : hasAnswer ? "Svar finns" : "Inget svar", new(w - 95, 0, 80, h), hasAnswer ? Mint : Quiet, 12.5f, true, StringAlignment.Far);
            })
            { Dock = DockStyle.Fill, Margin = new(7, 0, 7, 8), AccessibleDescription = roles[k] };
            tabs.Add(tab); clients.Controls.Add(tab);
        }
        body.Controls.Add(clients, 0, 0); body.SetColumnSpan(clients, 2);
        Label LabelFor(string label) => new() { Dock = DockStyle.Fill, ForeColor = Muted, Text = label, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Margin = new(7, 0, 7, 0), Font = new Font("Segoe UI Semibold", 10) };
        PromptBox Area(string name, int col, int row, int span = 1)
        {
            var frame = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, Margin = new Padding(7, 0, 7, 4), Padding = new Padding(13, 11, 8, 11), BackColor = Design.Panel };
            var box = new PromptBox
            {
                Multiline = true,
                Dock = DockStyle.Fill,
                BackColor = Design.Panel,
                ForeColor = White,
                ScrollBars = ScrollBars.Vertical,
                MaxLength = 1000000,
                BorderStyle = BorderStyle.None,
                AccessibleName = name,
                Font = new Font("Segoe UI", 10.5f),
                AcceptsReturn = true
            };
            frame.Controls.Add(box);
            body.Controls.Add(frame, col, row); body.SetRowSpan(frame, span);
            return box;
        }
        body.Controls.Add(LabelFor("Underlag    ·    Ta bort känsliga uppgifter"), 0, 1);
        caption = LabelFor(""); body.Controls.Add(caption, 1, 1);
        packet = Area("Underlag", 0, 2);
        packet.Hint = "Välj underlag eller klistra in en egen beskrivning.";
        body.Controls.Add(LabelFor("Förhandsvisning    ·    Hela uppdraget till vald klient"), 0, 3);
        preview = Area("Uppdrag till vald klient", 0, 4); preview.ReadOnly = true;
        response = Area("Svar", 1, 2, 3);
        response.TextChanged += (_, _) =>
        {
            if (switching || current < 0) return;
            answers[current] = response.Text;
            LockCase();
        };
        packet.TextChanged += (_, _) => Preview(); question.TextChanged += (_, _) => Preview();
        if (report != null) packet.Text = report;
        else if (tile != null && !tile.IsDisposed) CaptureTiles([tile], false);
        ShowRole(0);
        Shown += (_, _) => tabs[0].Focus();
        FormClosed += (_, _) => active?.Cancel();
    }
    void CaptureTiles(Tile[] tiles, bool includeText)
    {
        legend = string.Join("   ·   ", tiles.Select((t, i) => $"S{i + 1} = {t.Node.Name}"));
        packet.Text = Council.Brief(tiles.Select(t => new Evidence(t.Node.Name, t.Node.Track ? t.State.History.TakeLast(60).ToArray() : [],
            t.Node.Track ? t.Alerts.TakeLast(6).ToArray() : [])), includeText);
    }
    void SelectEvidence()
    {
        if (packet.ReadOnly) throw new InvalidOperationException("Välj Nytt fall för att byta underlag efter ett svar.");
        var tiles = host.All;
        using var form = new Studio("Rådets underlag");
        form.Caption("Välj 1–8 rutor. Som standard ingår tal, tider och larmtider från historiken. Du kan granska allt innan du delar det.", 68);
        var list = form.Items(tiles.Select(t => t.Node.Name).ToArray());
        var mode = form.Pick(["Anonyma sensor-ID och tal", "Inkludera även namn och avläst text"]);
        form.Button("Förhandsgranska", () => Guard(() =>
        {
            var selected = list.CheckedIndices.Cast<int>().Select(i => tiles[i]).ToArray();
            if (selected.Length is < 1 or > 8 || selected.Any(t => t.IsDisposed)) throw new InvalidOperationException("Välj 1–8 aktiva rutor.");
            CaptureTiles(selected, mode.SelectedIndex == 1); ShowRole(role);
        }), true);
        form.ShowDialog(this);
    }
    void LockCase()
    {
        question.ReadOnly = packet.ReadOnly = active != null || answers.Any(a => a.Trim() != "");
        foreach (var tab in tabs) { tab.Enabled = active == null; tab.Invalidate(); }
        choose.Enabled = !packet.ReadOnly;
        compare.Enabled = active == null && answers.Any(a => !string.IsNullOrWhiteSpace(a));
        stop.Enabled = active != null;
        original.Enabled = current < 0;
        copy.Enabled = response.TextLength > 0;
        send.Enabled = active == null && role < 2;
    }
    void Preview() => preview.Text = Council.Ask(role, question.Text, packet.Text).ReplaceLineEndings("\r\n");
    internal string Prompt()
    {
        if (string.IsNullOrWhiteSpace(question.Text) || string.IsNullOrWhiteSpace(packet.Text)) throw new InvalidOperationException("Ange en fråga och ett underlag.");
        return preview.Text;
    }
    internal void ShowRole(int index)
    {
        if (active != null) return;
        switching = true;
        role = current = index;
        response.ReadOnly = false; response.Text = answers[index];
        response.Hint = "Klistra in svaret från " + Council.Names[index] + " här.";
        response.Invalidate();
        caption.Text = "Svar från " + Council.Names[index];
        switching = false;
        Preview(); LockCase();
        Status.Text = (legend == "" ? "" : legend + "    /    ") + (index == 2 ? "Antigravity använder kopiera och klistra in." : "Inget skickas automatiskt. Uppdrag och svar finns i minnet medan fönstret är öppet.");
    }
    void Compare()
    {
        if (active != null) return;
        current = -1;
        caption.Text = "Jämförelse    ·    Kategorier och motbevis";
        response.ReadOnly = true; response.Text = Council.Summarize(answers).ReplaceLineEndings("\r\n");
        LockCase();
        Status.Text = "Jämförelsen görs lokalt. Välj Visa svar för att återgå till originaltexten.";
    }
    void ClearCase()
    {
        if (active != null) return;
        if ((answers.Any(a => a != "") || packet.Text != "") &&
            MessageBox.Show(this, "Rensa underlag och samtliga svar?", "Nytt fall", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Array.Fill(answers, ""); packet.Clear(); legend = ""; ShowRole(role);
    }
    async void Send()
    {
        if (active != null || role > 1) return;
        int index = role;
        try
        {
            var prompt = Prompt();
            if (paths[index] == null)
            {
                string exe = index == 0 ? "codex.exe" : "claude.exe";
                using var pick = new OpenFileDialog { Filter = $"{exe}|{exe}", Title = "Välj en betrodd installation av " + exe };
                if (pick.ShowDialog(this) != DialogResult.OK) return;
                if (!Path.GetFileName(pick.FileName).Equals(exe, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Fel klientfil.");
                paths[index] = pick.FileName;
            }
            if (MessageBox.Show(this, $"Skicka hela det förhandsvisade uppdraget ({prompt.Length:N0} tecken) till {Council.Names[index]}?\n\n{paths[index]}\n\n" +
                "Klienten kan använda ditt konto, din kvot och en extern modell. Kontrollera företagets regler. Ett befintligt svar ersätts.",
                "Bekräfta delning", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            ShowRole(index);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            active = timeout; LockCase(); response.ReadOnly = true;
            Status.Text = "Inväntar " + Council.Names[index] + " …";
            var answer = await LocalClient.Ask(index, paths[index]!, prompt, timeout.Token);
            if (!IsDisposed) { response.Text = answer; Status.Text = "Svar mottaget. Granska innan du går vidare."; }
        }
        catch (Exception ex)
        {
            paths[index] = null;
            if (!IsDisposed) Status.Text = ex is OperationCanceledException ? "Körningen avbröts eller tog för lång tid." : ex.Message;
        }
        finally
        {
            active = null;
            if (!IsDisposed) { response.ReadOnly = current < 0; LockCase(); }
        }
    }
}
