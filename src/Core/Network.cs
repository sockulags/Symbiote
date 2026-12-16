using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Symbiote;

// No pixels, OCR text, original window name, simulation or persisted credentials in this contract.
public record Sensor(string Name, double? Value, string Unit, string Status, DateTimeOffset? Timestamp)
{
    public Sensor Fresh(DateTimeOffset now) => Timestamp is not DateTimeOffset t || (now - t).Duration().TotalSeconds > 6
        ? this with { Value = null, Status = "stale" } : this;
}
public record Pairing(string Address, int Port, string Name, string Certificate, string Key)
{
    public string Encode() => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(this));
    public static Pairing Parse(string data)
    {
        if (data.Length > 1400) throw new FormatException("För lång kod.");
        var p = JsonSerializer.Deserialize<Pairing>(Convert.FromBase64String(data));
        if (p == null || !IPAddress.TryParse(p.Address, out var ip) || !SensorServer.Private(ip) ||
            p.Port is < 1024 or > 65535 || !SensorServer.Valid(p.Name) || !Regex.IsMatch(p.Certificate, "^[A-F0-9]{64}$")
            || !Regex.IsMatch(p.Key, "^[A-F0-9]{64}$")) throw new FormatException("Ogiltig parkoppling.");
        return p;
    }
}

public sealed class Receiver : IDisposable
{
    readonly HttpClient http;
    readonly Pairing pair;
    public Receiver(Pairing pairing)
    {
        pair = Pairing.Parse(pairing.Encode());
        var handler = new HttpClientHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            UseCookies = false,
            ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert != null &&
                cert.GetCertHashString(HashAlgorithmName.SHA256) == pair.Certificate &&
                DateTime.UtcNow <= cert.NotAfter.ToUniversalTime() && DateTime.UtcNow >= cert.NotBefore.ToUniversalTime()
        };
        http = new(handler) { BaseAddress = new Uri($"https://{pair.Address}:{pair.Port}/"), Timeout = TimeSpan.FromSeconds(3), MaxResponseContentBufferSize = 4096 };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.Key);
    }
    public async Task<Sensor?> Read(CancellationToken token = default)
    {
        using var r = await http.GetAsync("api/sensors/" + pair.Name, token);
        if (!r.IsSuccessStatusCode) return null;
        var s = await r.Content.ReadFromJsonAsync<Sensor>(token);
        if (s == null || s.Name != pair.Name || s.Status != "live" || s.Value is not double v || !double.IsFinite(v)) return null;
        return s.Fresh(DateTimeOffset.UtcNow);
    }
    public void Dispose() => http.Dispose();
}

public sealed class SensorServer : IAsyncDisposable
{
    sealed record Grant(string Key, Sensor Reading);
    readonly ConcurrentDictionary<string, Grant> grants = new();
    readonly WebApplication app;
    readonly CancellationTokenSource ending = new();
    readonly X509Certificate2? certificate;
    readonly IPAddress address;
    public string Secret { get; } = RandomKey();
    public bool Hive => certificate != null;
    public int Port { get; private set; }
    public string Url => $"{(Hive ? "https" : "http")}://{address}:{Port}";
    static string RandomKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public static bool Valid(string? name) => name != null && Regex.IsMatch(name, @"\A[a-z][a-z0-9_-]{0,47}\z");
    public static bool Private(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return b.Length == 4 && (ip.Equals(IPAddress.Loopback) || b[0] == 10 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 192 && b[1] == 168);
    }

    SensorServer(IPAddress ip, bool hive, int port)
    {
        if (!Private(ip) || (!hive && !ip.Equals(IPAddress.Loopback))) throw new ArgumentException("Otillåten adress.");
        address = ip;
        if (hive)
        {
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request = new CertificateRequest("CN=Symbiote Hive", ec, HashAlgorithmName.SHA256);
            var names = new SubjectAlternativeNameBuilder(); names.AddIpAddress(ip);
            request.CertificateExtensions.Add(names.Build());
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-3), DateTimeOffset.UtcNow.AddDays(3));
            certificate = X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx), null, X509KeyStorageFlags.DefaultKeySet);
        }
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions { Args = [] });
        builder.Services.AddRouting();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrelCore().UseKestrelHttpsConfiguration().UseSockets().ConfigureKestrel(k =>
        {
            k.Limits.MaxRequestBodySize = 0;
            k.Limits.MaxConcurrentConnections = 48;
            k.Limits.MaxConcurrentUpgradedConnections = 16;
            k.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(5);
            k.Listen(ip, port, l => { if (certificate != null) l.UseHttps(certificate); });
        });
        app = builder.Build();
        app.UseWebSockets();
        app.Use(async (ctx, next) =>
        {
            var req = ctx.Request;
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.Headers["X-Frame-Options"] = "DENY";
            if (req.Method != "GET" || req.Host.Host != ip.ToString() || req.Host.Port != Port ||
                req.Headers.Origin.Count > 0 && req.Headers.Origin.ToString() != Url)
            { ctx.Response.StatusCode = 403; return; }
            if (!Hive && (req.Path.StartsWithSegments("/swagger") || req.Path == "/openapi.json"))
            { await next(); return; }
            var path = req.Path.Value ?? "";
            string? expected = Secret;
            if (Hive)
            {
                const string prefix = "/api/sensors/";
                expected = path.StartsWith(prefix, StringComparison.Ordinal) && grants.TryGetValue(path[prefix.Length..], out var grant) ? grant.Key : null;
            }
            var header = req.Headers.Authorization.ToString();
            if (expected == null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header), Encoding.ASCII.GetBytes("Bearer " + expected)))
            { ctx.Response.StatusCode = 401; return; }
            await next();
        });
        if (!Hive)
        {
            app.UseSwaggerUI(s => { s.RoutePrefix = "swagger"; s.SwaggerEndpoint("/openapi.json", "Symbiote 1.0"); s.ConfigObject.ValidatorUrl = null; });
            app.MapGet("/openapi.json", () => Results.Text(Clients.OpenApi, "application/json"));
            app.MapGet("/api/sensors", () => Results.Json(List()));
            app.MapGet("/metrics", () => Results.Text(Metrics(), "text/plain; version=0.0.4"));
            app.MapGet("/ws", Stream);
        }
        app.MapGet("/api/sensors/{name}", (string name) => grants.TryGetValue(name, out var g)
            ? Results.Json(g.Reading.Fresh(DateTimeOffset.UtcNow)) : Results.NotFound());
    }

    public static async Task<SensorServer> Start(int port = 47391, IPAddress? hiveAddress = null)
    {
        var server = new SensorServer(hiveAddress ?? IPAddress.Loopback, hiveAddress != null, port);
        try
        {
            await server.app.StartAsync();
            server.Port = new Uri(server.app.Urls.Single()).Port;
            return server;
        }
        catch { await server.DisposeAsync(); throw; }
    }

    public void Share(string alias, string unit)
    {
        if (!Valid(alias) || unit.Length > 20 || unit.Any(char.IsControl) ||
            !grants.TryAdd(alias, new(RandomKey(), new(alias, null, unit, "stale", null))))
            throw new InvalidOperationException("Välj ett ledigt alias med a–z, siffror, _ eller - och börja med bokstav.");
    }
    public void Revoke(string alias) => grants.TryRemove(alias, out _);
    public void Publish(string alias, Reading? value)
    {
        if (!grants.TryGetValue(alias, out var g)) return;
        var number = value?.Number;
        grants.TryUpdate(alias, g with { Reading = g.Reading with { Value = number, Timestamp = value?.Time, Status = number.HasValue ? "live" : "stale" } }, g);
    }
    public Pairing Invite(string alias)
    {
        if (!Hive) throw new InvalidOperationException();
        return new(address.ToString(), Port, alias, certificate!.GetCertHashString(HashAlgorithmName.SHA256), grants[alias].Key);
    }
    Sensor[] List() => grants.Values.Select(x => x.Reading.Fresh(DateTimeOffset.UtcNow)).OrderBy(v => v.Name).ToArray();
    string Metrics()
    {
        var sb = new StringBuilder("# TYPE symbiote_value gauge\n");
        foreach (var s in List())
        {
            var n = s.Value?.ToString("R", System.Globalization.CultureInfo.InvariantCulture) ?? "NaN";
            sb.Append($"symbiote_value{{sensor=\"{s.Name}\"}} {n}\n");
        }
        return sb.ToString();
    }
    async Task Stream(HttpContext ctx)
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
        using var socket = await ctx.WebSockets.AcceptWebSocketAsync();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted, ending.Token);
        var token = cancel.Token;
        try
        {
            string? prior = null;
            while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                var data = JsonSerializer.Serialize(List(), JsonSerializerOptions.Web);
                if (data != prior)
                {
                    await socket.SendAsync(Encoding.UTF8.GetBytes(data), WebSocketMessageType.Text, true, token);
                    prior = data;
                }
                await Task.Delay(350, token);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or IOException) { }
    }
    public async ValueTask DisposeAsync()
    {
        grants.Clear();
        ending.Cancel();
        await app.StopAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        await app.DisposeAsync().ConfigureAwait(false);
        ending.Dispose();
        certificate?.Dispose();
    }
}
