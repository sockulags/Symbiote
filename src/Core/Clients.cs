namespace Symbiote;

public static class Clients
{
    public const string OpenApi = """
    {
      "openapi":"3.0.3",
      "info":{"title":"Symbiote Invisible API","version":"1.0.0","description":"Opt-in numeric readings. Use the current session key in Authorize. /ws streams JSON arrays using the same Authorization header."},
      "security":[{"session":[]}],
      "components":{
        "securitySchemes":{"session":{"type":"http","scheme":"bearer"}},
        "schemas":{"Sensor":{"type":"object","required":["name","status","unit"],"properties":{
          "name":{"type":"string"},"unit":{"type":"string"},"value":{"type":"number","nullable":true},
          "status":{"type":"string","enum":["live","stale"]},"timestamp":{"type":"string","format":"date-time","nullable":true}
        }}}
      },
      "paths":{
        "/api/sensors":{"get":{"operationId":"listSensors","responses":{"200":{"description":"Shared sensors","content":{"application/json":{"schema":{"type":"array","items":{"$ref":"#/components/schemas/Sensor"}}}}},"401":{"description":"Missing or invalid key"}}}},
        "/api/sensors/{name}":{"get":{"operationId":"getSensor","parameters":[{"in":"path","name":"name","required":true,"schema":{"type":"string"}}],"responses":{"200":{"description":"Reading","content":{"application/json":{"schema":{"$ref":"#/components/schemas/Sensor"}}}},"401":{"description":"Missing or invalid key"},"404":{"description":"Not shared"}}}},
        "/metrics":{"get":{"operationId":"metrics","responses":{"200":{"description":"Prometheus","content":{"text/plain":{"schema":{"type":"string"}}}}}}}
      }
    }
    """;

    public static void Generate(string directory)
    {
        if (Directory.Exists(directory)) throw new IOException("Välj en ny mapp.");
        Directory.CreateDirectory(directory);
        void Save(string file, string code) => File.WriteAllText(Path.Combine(directory, file), code + Environment.NewLine);
        Save("openapi.json", OpenApi);
        Save("symbiote.py", """
        import json, os, urllib.request, re
        def sensors(name=None):
            if name is not None and not re.fullmatch(r"[a-z][a-z0-9_-]{0,47}", name):
                raise ValueError("Invalid sensor alias")
            path = "http://127.0.0.1:47391/api/sensors" + ("/" + name if name else "")
            req = urllib.request.Request(path, headers={"Authorization":"Bearer " + os.environ["SYMBIOTE_TOKEN"]})
            with urllib.request.urlopen(req, timeout=4) as response:
                return json.load(response)
        """);
        Save("symbiote.ts", """
        export type Sensor = { name: string; value: number|null; unit: string; status: "live"|"stale"; timestamp: string|null };
        export async function sensors(token: string): Promise<Sensor[]> {
          const r = await fetch("http://127.0.0.1:47391/api/sensors", {headers: {Authorization: "Bearer " + token}, redirect: "error"});
          if (!r.ok) throw new Error(String(r.status));
          return r.json() as Promise<Sensor[]>;
        }
        """);
        Save("SymbioteClient.cs", """
        using System;
        using System.Net.Http;
        using System.Net.Http.Json;
        using System.Threading.Tasks;
        public record Sensor(string Name, double? Value, string Unit, string Status, DateTimeOffset? Timestamp);
        public static class SymbioteClient {
            public static async Task<Sensor[]> ListAsync(HttpClient client, string token) {
                using var req = new HttpRequestMessage(HttpMethod.Get,"http://127.0.0.1:47391/api/sensors");
                req.Headers.Authorization = new("Bearer", token);
                using var response = await client.SendAsync(req);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadFromJsonAsync<Sensor[]>() ?? [];
            }
        }
        """);
        Save("Get-Symbiote.ps1", """
        $headers = @{ Authorization = "Bearer $env:SYMBIOTE_TOKEN" }
        Invoke-RestMethod -Uri 'http://127.0.0.1:47391/api/sensors' -Headers $headers -MaximumRedirection 0 -TimeoutSec 4
        """);
    }
}
