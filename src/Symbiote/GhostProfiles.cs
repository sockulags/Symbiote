using System.Runtime.InteropServices.ComTypes;
using System.Text.Json;

namespace Symbiote;

internal record GhostProfile(Guid Id, string Name, Guid[] Tiles, int Columns);

internal sealed partial class Host
{
    readonly Dictionary<Guid, GhostProfile> boards = [];
    readonly Dictionary<Guid, EventWaitHandle> requests = [];
    string BoardFile => file + ".ghost.json";
    internal GhostProfile[] Boards => boards.Values.ToArray();
    internal static string EventName(Guid id) => @"Local\Symbiote.Ghost." + id.ToString("N");
    void LoadBoards()
    {
        if (!File.Exists(BoardFile)) return;
        try
        {
            foreach (var b in JsonSerializer.Deserialize<GhostProfile[]>(File.ReadAllText(BoardFile)) ?? [])
            {
                if (b is not { Id: var id, Name.Length: > 0 and <= 72, Tiles.Length: > 0 and <= 48, Columns: >= 0 and <= 4 }
                    || id == Guid.Empty || boards.ContainsKey(id) || boards.Count >= 48) continue;
                boards[id] = b;
                requests[id] = new EventWaitHandle(false, EventResetMode.AutoReset, EventName(id));
            }
        }
        catch (Exception e) { Notify("Ghost Windows", e.Message); }
    }
    internal void UpdateBoard(GhostProfile profile, bool delete = false)
    {
        if (!delete && boards.Count >= 48 && !boards.ContainsKey(profile.Id)) throw new InvalidOperationException("Du har redan 48 sparade vyer.");
        var list = Boards.Where(b => b.Id != profile.Id).ToList();
        if (!delete) list.Add(profile);
        Flush();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(BoardFile + ".tmp", JsonSerializer.Serialize(list, json));
        File.Move(BoardFile + ".tmp", BoardFile, true);
        if (delete)
        {
            boards.Remove(profile.Id);
            if (requests.Remove(profile.Id, out var item)) item.Dispose();
        }
        else
        {
            boards[profile.Id] = profile;
            if (!requests.ContainsKey(profile.Id)) requests[profile.Id] = new EventWaitHandle(false, EventResetMode.AutoReset, EventName(profile.Id));
        }
    }
    void GhostMenu(ContextMenuStrip m)
    {
        foreach (var b in Boards) m.Add("Ghost   ·   " + b.Name, () => OpenGhost(b.Id));
    }
    internal void OpenGhost(Guid id)
    {
        if (boards.TryGetValue(id, out var b)) new GhostWindow(this, b).Show();
        else Notify("Ghost Windows", "Den sparade vyn finns inte längre.");
    }
    void PumpGhosts()
    {
        foreach (var (id, gate) in requests)
            if (gate.WaitOne(0)) OpenGhost(id);
    }
    internal void Ghosts(Tile? initial)
    {
        var ids = All.OrderByDescending(t => t == initial).Where(t => t.Visible || t == initial).Take(12).Select(t => t.Node.Id).ToArray();
        new GhostWindow(this, new(Guid.NewGuid(), "Min arbetsyta", ids, 0)).Show();
    }
    internal void Reveal(Tile t)
    {
        if (t.IsDisposed) return;
        Pass(t, false); t.Rescue(); t.Show(); t.Activate();
    }
}

// Use the native Shell Link interface. Arguments are a fixed switch and the local profile ID.
internal static class GhostShortcut
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath(); void GetIDList(); void SetIDList(); void GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory(); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments(); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(); void SetHotkey(); void GetShowCmd(); void SetShowCmd(int mode);
        void GetIconLocation(); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath(); void Resolve(); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
    internal static void Save(GhostProfile profile, string path)
    {
        if (File.Exists(path)) throw new IOException("Genvägen finns redan. Välj ett nytt namn.");
        var shell = new ShellLink();
        try
        {
            var link = (IShellLinkW)shell;
            string exe = Environment.ProcessPath!;
            link.SetPath(exe);
            link.SetWorkingDirectory(Path.GetDirectoryName(exe)!);
            link.SetArguments("--ghost " + profile.Id.ToString("N"));
            link.SetDescription(profile.Name);
            link.SetIconLocation(exe, 0);
            ((IPersistFile)shell).Save(path, true);
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
