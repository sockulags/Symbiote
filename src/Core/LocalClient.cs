using System.Diagnostics;
using System.Text;

namespace Symbiote;

public static class LocalClient
{
    public static ProcessStartInfo Configure(int role, string exe, string directory)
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
            0 => ["exec", "--ephemeral", "--ignore-user-config", "--disable", "shell_tool", "--skip-git-repo-check", "--sandbox", "read-only", "-"],
            1 => ["-p", "--tools", "", "--disable-slash-commands", "--strict-mcp-config", "--mcp-config", "{\"mcpServers\":{}}", "--no-session-persistence"],
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        };
        foreach (var a in args) info.ArgumentList.Add(a);
        return info;
    }
    public static async Task<string> Ask(int role, string exe, string prompt, CancellationToken token)
    {
        var dir = Directory.CreateTempSubdirectory("Symbiote-Council");
        try
        {
            using var p = Process.Start(Configure(role, exe, dir.FullName)) ?? throw new InvalidOperationException("Klienten kunde inte starta.");
            void Stop()
            {
                try { if (!p.HasExited) p.Kill(true); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
            using var cancel = token.Register(Stop);
            try
            {
                var drain = p.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
                var output = ReadReply(p.StandardOutput, token);
                await p.StandardInput.WriteLineAsync(prompt.AsMemory(), token);
                p.StandardInput.Close();
                var reply = await output;
                await p.WaitForExitAsync(token);
                await drain;
                token.ThrowIfCancellationRequested();
                if (p.ExitCode != 0 || reply.Length == 0) throw new InvalidOperationException($"Klienten gav inget användbart svar (kod {p.ExitCode}). Kontrollera version och inloggning eller kopiera uppdraget.");
                return reply;
            }
            catch (IOException) when (token.IsCancellationRequested) { throw new OperationCanceledException(token); }
            finally { Stop(); }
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
