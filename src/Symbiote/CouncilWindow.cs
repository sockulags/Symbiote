using System.Diagnostics;
using System.Text;
using static Symbiote.Design;

namespace Symbiote;

internal sealed class CouncilWindow : Bench
{
    readonly Host host;
    readonly TextBox question, packet, response, preview;
    readonly ComboBox role;
    readonly Label caption;
    readonly Button send;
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
        ActionButton("Välj underlag…", SelectEvidence);
        ActionButton("Jämför svar", Compare, true);
        Tools.SetFlowBreak(ActionButton("Nytt fall", ClearCase), true);
        role = Choices(["Codex   /   Analys", "Claude Code   /   Motbevis", "Antigravity   /   Experiment"], 226);
        ActionButton("Kopiera uppdrag", () => { Clipboard.SetText(Prompt()); Status.Text = "Uppdraget finns i urklipp. Klistra in det i klienten och lägg svaret i fältet till höger."; });
        send = ActionButton("Kör med klient…", Send);
        ActionButton("Avbryt körning", () => active?.Cancel());
        ActionButton("Visa svar", () => ShowRole(role.SelectedIndex));
        ActionButton("Kopiera vy", () => { if (response!.TextLength != 0) Clipboard.SetText(response.Text); });
        var body = Body(new TableLayoutPanel { ColumnCount = 2, RowCount = 4, Padding = new(12) });
        body.ColumnStyles.Add(new(SizeType.Percent, 50)); body.ColumnStyles.Add(new(SizeType.Percent, 50));
        body.RowStyles.Add(new(SizeType.Absolute, 34)); body.RowStyles.Add(new(SizeType.Percent, 36));
        body.RowStyles.Add(new(SizeType.Absolute, 34)); body.RowStyles.Add(new(SizeType.Percent, 64));
        Label LabelFor(string label) => new() { Dock = DockStyle.Fill, ForeColor = Lilac, Text = label, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        TextBox Area() => new()
        {
            Multiline = true,
            Dock = DockStyle.Fill,
            BackColor = Design.Panel,
            ForeColor = White,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = 1000000,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10),
            AcceptsReturn = true
        };
        body.Controls.Add(LabelFor("UNDERLAG    /    Redigera eller stryk känsliga uppgifter"), 0, 0);
        caption = LabelFor(""); body.Controls.Add(caption, 1, 0);
        packet = Area(); body.Controls.Add(packet, 0, 1);
        body.Controls.Add(LabelFor("FÖRHANDSVISNING    /    Hela uppdraget till vald klient"), 0, 2);
        preview = Area(); preview.ReadOnly = true; body.Controls.Add(preview, 0, 3);
        response = Area(); body.Controls.Add(response, 1, 1); body.SetRowSpan(response, 3);
        response.TextChanged += (_, _) =>
        {
            if (switching || current < 0) return;
            answers[current] = response.Text;
            LockCase();
        };
        role.SelectedIndexChanged += (_, _) => ShowRole(role.SelectedIndex);
        packet.TextChanged += (_, _) => Preview(); question.TextChanged += (_, _) => Preview();
        if (report != null) packet.Text = report;
        else if (tile != null && !tile.IsDisposed) CaptureTiles([tile], false);
        ShowRole(0);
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
            CaptureTiles(selected, mode.SelectedIndex == 1); ShowRole(role.SelectedIndex);
        }), true);
        form.ShowDialog(this);
    }
    void LockCase()
    {
        question.ReadOnly = packet.ReadOnly = active != null || answers.Any(a => a.Trim() != "");
        role.Enabled = active == null;
        send.Enabled = active == null && role.SelectedIndex < 2;
    }
    void Preview() => preview.Text = Council.Ask(role.SelectedIndex, question.Text, packet.Text).ReplaceLineEndings("\r\n");
    internal string Prompt()
    {
        if (string.IsNullOrWhiteSpace(question.Text) || string.IsNullOrWhiteSpace(packet.Text)) throw new InvalidOperationException("Ange en fråga och ett underlag.");
        return preview.Text;
    }
    internal void ShowRole(int index)
    {
        if (active != null) return;
        switching = true;
        current = index;
        response.ReadOnly = false; response.Text = answers[index];
        response.PlaceholderText = "Klistra in svaret från " + Council.Names[index] + ".";
        caption.Text = "SVAR    /    " + Council.Names[index];
        switching = false;
        Preview(); LockCase();
        Status.Text = (legend == "" ? "" : legend + "    /    ") + (index == 2 ? "Antigravity använder kopiera och klistra in." : "Inget skickas automatiskt. Uppdrag och svar finns i minnet medan fönstret är öppet.");
    }
    void Compare()
    {
        if (active != null) return;
        current = -1;
        caption.Text = "JÄMFÖRELSE    /    Kategorier och motbevis";
        response.ReadOnly = true; response.Text = Council.Summarize(answers).ReplaceLineEndings("\r\n");
        Status.Text = "Jämförelsen görs lokalt. Välj Visa svar för att återgå till originaltexten.";
    }
    void ClearCase()
    {
        if (active != null) return;
        if ((answers.Any(a => a != "") || packet.Text != "") &&
            MessageBox.Show(this, "Rensa underlag och samtliga svar?", "Nytt fall", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Array.Fill(answers, ""); packet.Clear(); legend = ""; ShowRole(role.SelectedIndex);
    }
    async void Send()
    {
        if (active != null || role.SelectedIndex > 1) return;
        int index = role.SelectedIndex;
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

internal static class LocalClient
{
    internal static ProcessStartInfo Configure(int role, string exe, string directory)
    {
        var utf8 = new UTF8Encoding(false);
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            StandardInputEncoding = utf8,
            RedirectStandardOutput = true,
            StandardOutputEncoding = utf8,
            RedirectStandardError = true
        };
        string[] args = role switch
        {
            0 => ["exec", "--ephemeral", "--ignore-user-config", "--skip-git-repo-check", "--sandbox", "read-only", "-"],
            1 => ["-p", "--tools", "", "--disable-slash-commands", "--strict-mcp-config", "--mcp-config", "{\"mcpServers\":{}}", "--no-session-persistence"],
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
        foreach (var a in args) info.ArgumentList.Add(a);
        return info;
    }
    internal static async Task<string> Ask(int role, string exe, string prompt, CancellationToken token)
    {
        var dir = Directory.CreateTempSubdirectory("Symbiote-Council");
        try
        {
            using var p = Process.Start(Configure(role, exe, dir.FullName)) ?? throw new InvalidOperationException("Klienten kunde inte starta.");
            try
            {
                var drain = p.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
                var output = ReadReply(p.StandardOutput, token);
                await p.StandardInput.WriteLineAsync(prompt.AsMemory(), token);
                p.StandardInput.Close();
                var reply = await output;
                await p.WaitForExitAsync(token);
                await drain;
                if (p.ExitCode != 0 || reply.Length == 0) throw new InvalidOperationException($"Klienten gav inget användbart svar (kod {p.ExitCode}). Kontrollera version och inloggning eller kopiera uppdraget.");
                return reply;
            }
            finally { if (!p.HasExited) { try { p.Kill(true); } catch (InvalidOperationException) { } } }
        }
        finally { try { dir.Delete(true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
    static async Task<string> ReadReply(StreamReader reader, CancellationToken token)
    {
        var buffer = new char[4096];
        var sb = new StringBuilder();
        while (await reader.ReadAsync(buffer.AsMemory(), token) is int n && n > 0)
        {
            if (sb.Length + n > 100000) throw new InvalidDataException("För långt svar. Använd manuell kopiering.");
            sb.Append(buffer, 0, n);
        }
        return sb.ToString().Trim().ReplaceLineEndings("\r\n");
    }
}
