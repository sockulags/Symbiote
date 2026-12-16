using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using static Symbiote.Design;

namespace Symbiote;

internal sealed class RemoteFeed(Receiver receiver) : IDisposable
{
    bool disposed, reading;
    Sensor? sample;
    public Reading? Poll(DateTimeOffset now)
    {
        if (!reading && !disposed) Fetch();
        return sample?.Fresh(now).Value is double value ? Reading.Numeric(now, value) : null;
    }
    async void Fetch()
    {
        reading = true;
        try { sample = await receiver.Read(); }
        catch (Exception) { sample = null; }
        finally { reading = false; }
    }
    public void Dispose() { disposed = true; receiver.Dispose(); sample = null; }
}

internal sealed class Publisher
{
    internal SensorServer? Server;
    internal bool Starting;
    internal readonly Dictionary<Guid, string> Names = [];
    internal void Revoke(Guid id)
    {
        if (Names.Remove(id, out var alias)) Server?.Revoke(alias);
    }
    internal void Update(Tile tile)
    {
        if (Names.TryGetValue(tile.Node.Id, out var alias))
            Server?.Publish(alias, tile.Node.Paused ? null : tile.State.Current);
    }
    internal async Task Stop()
    {
        var old = Server;
        Names.Clear();
        Server = null;
        if (old != null) await old.DisposeAsync().ConfigureAwait(false);
    }
}

internal sealed partial class Host
{
    readonly Publisher local = new(), hive = new();
    readonly Dictionary<Guid, RemoteFeed> peers = [];
    internal Tile[] All => tiles.Values.ToArray();
    internal Publisher Publisher(bool network) => network ? hive : local;
    internal void Connect(Pairing p)
    {
        if (peers.Count >= 24) throw new InvalidOperationException("Högst 24 samtidiga fjärrkällor.");
        var start = Screen.FromPoint(Cursor.Position).WorkingArea;
        var tile = Add(new Snip { Name = "Hive · " + p.Name, View = ViewMode.Chart, X = start.Left + 60 + peers.Count * 24, Y = start.Top + 80 + peers.Count * 24 });
        tile.Transient = true;
        peers[tile.Node.Id] = new(new Receiver(p));
    }
    void Unpublish(Tile t)
    {
        local.Revoke(t.Node.Id);
        hive.Revoke(t.Node.Id);
        t.Broadcast = false;
    }
    void UpdateNetwork(Tile t)
    {
        local.Update(t); hive.Update(t);
        t.Broadcast = local.Names.ContainsKey(t.Node.Id) || hive.Names.ContainsKey(t.Node.Id);
    }
}

internal sealed class Sharing : Bench
{
    readonly Host host;
    readonly Tile[] tiles;
    readonly ComboBox select, addresses;
    readonly TextBox alias, unit;
    readonly DataGridView table;
    readonly Label state;
    readonly bool network;
    readonly Publisher channel;
    Tile? Current => select.SelectedIndex < 0 ? null : tiles[select.SelectedIndex];
    public Sharing(Host host, Tile? initial, bool network) : base(network ? "Hive Mind   /   Parkoppling" : "Invisible API   /   Lokala sensorer", 980, 540)
    {
        this.host = host;
        this.network = network;
        channel = host.Publisher(network);
        tiles = host.All;
        var addrs = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
            .Where(ip => SensorServer.Private(ip) && !ip.Equals(IPAddress.Loopback)).Distinct().Select(a => a.ToString()).ToArray();
        addresses = Choices(addrs, 154);
        addresses.Visible = network;
        ActionButton(network ? "Starta TLS" : "Starta lokalt", Start, true);
        ActionButton("Stoppa och återkalla", () => Stop());
        if (network)
        {
            ActionButton("Kopiera parkod", () =>
            {
                if (Current == null || !channel.Names.TryGetValue(Current.Node.Id, out var name)) throw new InvalidOperationException("Dela vald sensor först.");
                Clipboard.SetText(channel.Server!.Invite(name).Encode());
                Status.Text = "Privat kod i urklipp. Dela den säkert. Återkalla för att avsluta åtkomst.";
            });
            ActionButton("Anslut via kod", () =>
            {
                var p = Pairing.Parse(Clipboard.GetText().Trim());
                if (MessageBox.Show(this, $"Hämta {p.Name} från {p.Address}:{p.Port}?\n\nCertifikat SHA-256\n{p.Certificate}\n\nKontrollera avsändaren innan du ansluter.", "Hive", MessageBoxButtons.YesNo) == DialogResult.Yes)
                { host.Connect(p); Status.Text = "Ny ruta skapad. Ta bort rutan för att koppla från."; }
            });
        }
        else
        {
            ActionButton("Kopiera API-nyckel", () =>
            {
                Clipboard.SetText(channel.Server?.Secret ?? throw new InvalidOperationException("Starta lokalt först."));
                Status.Text = "Nyckel i urklipp. Använd Authorize i Swagger eller miljövariabeln SYMBIOTE_TOKEN. Stoppa för att återkalla.";
            });
            ActionButton("Swagger UI", () =>
            {
                string url = channel.Server?.Url ?? throw new InvalidOperationException("Starta lokalt först.");
                Process.Start(new ProcessStartInfo(url + "/swagger/index.html") { UseShellExecute = true });
            });
            ActionButton("Skapa SDK", () =>
            {
                using var d = new FolderBrowserDialog { Description = "Välj överordnad mapp" };
                if (d.ShowDialog() != DialogResult.OK) return;
                string path = Path.Combine(d.SelectedPath, "Symbiote-SDK");
                Clients.Generate(path); Status.Text = "Skapad utan nycklar   ·   " + path;
            });
        }
        Tools.SetFlowBreak(Tools.Controls[^1], true);
        select = Choices(tiles.Select(t => t.Node.Name).ToArray(), 210);
        if (initial != null) select.SelectedIndex = Array.IndexOf(tiles, initial);
        alias = Field("sensor-" + (select.SelectedIndex + 1), 150);
        unit = Field("", 80); unit.PlaceholderText = "Enhet"; unit.MaxLength = 20;
        select.SelectedIndexChanged += (_, _) => alias.Text = "sensor-" + (select.SelectedIndex + 1);
        ActionButton("Dela tal", Share, true);
        ActionButton("Återkalla vald", () =>
        {
            if (Current != null) channel.Revoke(Current.Node.Id);
            RefreshData();
        });
        state = new Label { Dock = DockStyle.Top, Height = 88, Padding = new Padding(16, 12, 16, 6), ForeColor = Lilac };
        Controls.Add(state); state.BringToFront();
        table = Body(Table());
        Status.Text = network ? "Välj en privat IPv4-adress. Använd endast godkända nät. Anslutning kräver ingen egen server." : "Endast 127.0.0.1. Kopiera nyckeln till en betrodd klient. MCP-delning hanteras separat.";
        RefreshData();
        Every(1200, RefreshData);
    }

    async void Start()
    {
        if (channel.Starting || channel.Server != null) return;
        channel.Starting = true;
        try
        {
            IPAddress? bind = null;
            if (network)
            {
                if (!IPAddress.TryParse(addresses.Text, out bind)) throw new InvalidOperationException("Ingen privat IPv4-adress tillgänglig.");
                if (MessageBox.Show(this, $"Öppna en TLS-lyssnare på {bind}:47392 tills du stoppar eller avslutar? Bara uttryckligen delade tal är tillgängliga med parkod.", "Hive Mind", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            }
            var server = await SensorServer.Start(network ? 47392 : 47391, bind);
            if (IsDisposed) { await server.DisposeAsync(); return; }
            channel.Server = server;
            RefreshData();
        }
        catch (Exception ex) { if (!IsDisposed) Status.Text = ex.Message; }
        finally { channel.Starting = false; }
    }
    async void Stop()
    {
        try { await channel.Stop(); if (!IsDisposed) RefreshData(); }
        catch (Exception e) { if (!IsDisposed) Status.Text = e.Message; }
    }
    void Share()
    {
        var t = Current;
        if (t == null || t.IsDisposed) throw new InvalidOperationException("Öppna panelen igen med en aktiv ruta.");
        if (channel.Server == null) throw new InvalidOperationException("Starta servern först.");
        if (channel.Names.ContainsKey(t.Node.Id)) throw new InvalidOperationException("Återkalla föregående delning först.");
        string name = alias.Text.Trim();
        if (MessageBox.Show(this, $"Dela mätvärde, enhet, tid och status för {t.Node.Name} som {name} via {(network ? "Hive" : "lokalt API")}?", "Numerisk delning", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        channel.Server.Share(name, unit.Text);
        channel.Names.Add(t.Node.Id, name);
        channel.Update(t); t.Broadcast = true; t.Show();
        RefreshData();
    }
    void RefreshData()
    {
        state.Text = channel.Server == null ? "AV    ·    Inga mätvärden delas i den här kanalen." :
            $"PÅ    ·    {channel.Server.Url}     /     {channel.Names.Count} sensorer    ·    Aktiv tills du stoppar eller avslutar appen.\n" +
            (network ? "Separat parkod per sensor. Certifikatet gäller i 72 timmar. Båda klockorna måste stämma." : "/api/sensors/{alias}      /ws      /metrics      /openapi.json      ·      Authorization: Bearer <nyckel>");
        Fill(table, new(["Utsnitt", "Alias", "Värde"], host.All.Where(t => channel.Names.ContainsKey(t.Node.Id))
            .Select(t => new[] { t.Node.Name, channel.Names[t.Node.Id], t.State.Current?.Number?.ToString() ?? "—" }).ToArray()));
    }
}
