using System.Windows.Automation;
using static Symbiote.Design;

namespace Symbiote;

// Bind one explicitly selected UIA Edit control. Never replay global input or submit forms.
internal static partial class Desktop
{
    internal static string Edit(nint hwnd, Anchor anchor, string? replacement = null, string? expected = null)
    {
        var e = FindElement(hwnd, anchor) ?? throw new InvalidOperationException("Fältet kunde inte identifieras entydigt.");
        var info = e.Current;
        if (info.ControlType != ControlType.Edit || info.IsOffscreen || info.IsPassword || !info.IsEnabled ||
            !e.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern) || pattern is not ValuePattern edit || edit.Current.IsReadOnly)
            throw new InvalidOperationException("Markera ett vanligt, synligt och redigerbart sökfält med stöd för UI Automation.");
        var value = edit.Current.Value;
        if (replacement != null)
        {
            if (value != expected) throw new InvalidOperationException("Innehållet ändrades. Läs målet igen.");
            edit.SetValue(replacement);
        }
        return value;
    }
}

internal sealed class Reflex : Bench
{
    readonly Tile tile;
    readonly TextBox current;
    readonly Label output;
    readonly Button send;
    Transform? learned;
    Anchor? anchor;
    nint window;
    string title = "", process = "", last = "";
    bool active;
    public Reflex(Tile t) : base("Reflex   ·   " + t.Node.Name, 740, 360)
    {
        tile = t;
        current = Field(tile.State.Current?.Text ?? "", 260);
        ActionButton("Läs källa", () => current.Text = tile.State.Current?.Text ?? "");
        ActionButton("Lär från fält", () => Learn(), true);
        send = ActionButton("Granska och fyll", () => Write());
        send.Enabled = false;
        output = Body(new Label
        {
            ForeColor = Mint,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(28),
            UseMnemonic = false,
            Text = "1   Kontrollera källans exempelvärde ovan.\n\n2   Fyll i värdet i ett sökfält i målprogrammet, med valfritt prefix eller suffix.\n\n3   Välj Lär från fält och markera inuti det redan ifyllda fältet."
        });
        Status.Text = "Inget skrivs utan bekräftelse. Reflex skickar aldrig Enter.";
        Every(500, RefreshValue);
    }
    void RefreshValue()
    {
        if (tile.IsDisposed) { Close(); return; }
        if (active || learned == null) return;
        var input = tile.State.Current?.Text ?? "";
        var next = learned.Apply(input);
        send.Enabled = next != null;
        output.Text = $"{tile.Node.Name}    →    {process}  /  {anchor?.AutomationId}\n\n{learned.Prefix}  [{learned.Mode}]  {learned.Suffix}\n\nFörslag    {next ?? "Väntar på källa"}";
        if (next != last) { last = next ?? ""; if (next != null) Status.Text = "Nytt förslag. Kontrollera OCR-värdet innan du fyller i fältet."; }
    }
    async void Learn()
    {
        if (active) return;
        active = true;
        try
        {
            Hide();
            await Task.Delay(250);
            using var selector = new Selector();
            if (selector.ShowDialog() != DialogResult.OK) return;
            selector.Hide();
            await Task.Delay(150);
            var (source, hwnd) = Desktop.Select(selector.Selection);
            var found = await Task.Run(() => Desktop.Detect(hwnd, source.Region)).WaitAsync(TimeSpan.FromSeconds(4))
                ?? throw new InvalidOperationException("Inget unikt fält. Markera en mindre del inuti textfältet.");
            var value = await Task.Run(() => Desktop.Edit(hwnd, found)).WaitAsync(TimeSpan.FromSeconds(3));
            var transform = Transform.Learn(current.Text, value) ?? throw new InvalidOperationException("Exemplet matchar inte. Prova originalet, siffror eller byte av skiftläge.");
            learned = transform; anchor = found; window = hwnd; title = source.Title; process = source.Process;
        }
        catch (Exception ex) { if (!IsDisposed) Status.Text = ex.Message; }
        finally { active = false; if (!IsDisposed) { Show(); RefreshValue(); } }
    }
    async void Write()
    {
        if (active || anchor == null || learned == null) return;
        active = true;
        try
        {
            string? next = learned.Apply(tile.State.Current?.Text ?? "");
            if (next == null || Desktop.App(window) != process || Desktop.Title(window) != title)
                throw new InvalidOperationException("Källan eller målfönstret ändrades. Kontrollera kopplingen.");
            string old = await Task.Run(() => Desktop.Edit(window, anchor)).WaitAsync(TimeSpan.FromSeconds(3));
            if (MessageBox.Show(this, $"Ersätt innehållet i {process} / {title}?\n\n{old}\n→ {next}\n\nVissa fält söker direkt.", "Reflex", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (Desktop.App(window) != process || Desktop.Title(window) != title || tile.IsDisposed || learned.Apply(tile.State.Current?.Text ?? "") != next)
                throw new InvalidOperationException("Innehållet ändrades. Granska igen.");
            await Task.Run(() => Desktop.Edit(window, anchor, next, old));
            Status.Text = "Fältet är ifyllt. Svaret kan följas i ett separat utsnitt.";
        }
        catch (Exception ex) { if (!IsDisposed) Status.Text = ex.Message; }
        finally { active = false; }
    }
}
