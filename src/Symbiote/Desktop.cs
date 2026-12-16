global using System.IO;
global using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text;
using System.Windows.Automation;

namespace Symbiote;

internal static partial class Desktop
{
    internal const int Hotkey = 0x0312;
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(nint window, int mode);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint window, uint flag);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint window, StringBuilder text, int max);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, nint arg);
    delegate bool EnumProc(nint window, nint arg);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint window, int attr, out RECT rect, int size);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out RECT rect);
    [DllImport("user32.dll")] static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] static extern nint SetWindowLongPtrW(nint window, int index, nint value);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    internal static void PassThrough(nint window, bool yes)
    {
        long style = GetWindowLongPtrW(window, -20);
        SetWindowLongPtrW(window, -20, (nint)(yes ? style | 0x80020 : style & ~0x20));
    }

    internal static string Title(nint window)
    {
        var sb = new StringBuilder(1024);
        GetWindowText(window, sb, sb.Capacity);
        return sb.ToString();
    }

    internal static string? App(nint window)
    {
        GetWindowThreadProcessId(window, out int pid);
        if (pid <= 0 || pid == Environment.ProcessId) return null;
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch { return null; }
    }

    internal static Rectangle Bounds(nint window)
    {
        if (DwmGetWindowAttribute(window, 9, out var r, 16) != 0 && !GetWindowRect(window, out r))
            return Rectangle.Empty;
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    internal static nint Find(Source source)
    {
        List<nint> matches = [];
        EnumWindows((window, _) =>
        {
            if (IsWindowVisible(window) && Title(window) == source.Title && App(window) == source.Process)
                matches.Add(window);
            return true;
        }, 0);
        return matches.Count == 1 ? matches[0] : 0;
    }

    static RegionSpec Relative(Rectangle rect, Rectangle root) =>
        new((rect.X - root.X) / (double)root.Width, (rect.Y - root.Y) / (double)root.Height,
            rect.Width / (double)root.Width, rect.Height / (double)root.Height);

    internal static (Source, nint) Select(Rectangle rect)
    {
        var center = new Point(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
        var hwnd = GetAncestor(WindowFromPoint(center), 2);
        var app = App(hwnd);
        var bounds = Bounds(hwnd);
        var area = Rectangle.Intersect(rect, bounds);
        if (app == null || area.Width < 8 || area.Height < 8 || Title(hwnd).Length == 0)
            throw new InvalidOperationException("Välj en del av ett namngivet programfönster.");
        return (new(app, Title(hwnd), Relative(area, bounds)), hwnd);
    }

    // Only opt into an anchor if UIA has a unique, named or identified control containing the crop.
    internal static Anchor? Detect(nint window, RegionSpec region)
    {
        var bounds = Bounds(window);
        var (x, y, w, h) = region.Pixels(bounds.Width, bounds.Height);
        var target = new Rectangle(bounds.Left + x, bounds.Top + y, w, h);
        var e = AutomationElement.FromPoint(new System.Windows.Point(target.Left + w / 2, target.Top + h / 2));
        for (int i = 0; i < 6 && e != null; i++, e = TreeWalker.ControlViewWalker.GetParent(e))
        {
            var info = e.Current;
            if (info.NativeWindowHandle == window || info.IsPassword) break;
            var rect = Rect(e);
            if (!rect.Contains(target) || rect == bounds) continue;
            if (string.IsNullOrEmpty(info.AutomationId) && string.IsNullOrEmpty(info.Name)) continue;
            var anchor = new Anchor(info.AutomationId, string.IsNullOrEmpty(info.AutomationId) ? info.Name : "",
                info.ControlType.Id, Relative(target, rect));
            if (FindElement(window, anchor) is AutomationElement match &&
                Automation.Compare(match, e)) return anchor;
        }
        return null;
    }

    private static Rectangle Rect(AutomationElement e)
    {
        var r = e.Current.BoundingRectangle;
        return r.IsEmpty ? Rectangle.Empty : new((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
    }

    private static AutomationElement? FindElement(nint window, Anchor anchor)
    {
        var match = anchor.AutomationId.Length > 0
            ? new PropertyCondition(AutomationElement.AutomationIdProperty, anchor.AutomationId)
            : new PropertyCondition(AutomationElement.NameProperty, anchor.Name);
        var results = AutomationElement.FromHandle(window).FindAll(TreeScope.Descendants,
            new AndCondition(match, new PropertyCondition(AutomationElement.ControlTypeProperty,
                ControlType.LookupById(anchor.ControlType))));
        return results.Count == 1 ? results[0] : null;
    }

    internal static RegionSpec? Locate(nint window, Anchor anchor)
    {
        var e = FindElement(window, anchor);
        if (e == null || e.Current.IsOffscreen || e.Current.IsPassword) return null;
        var rect = Rect(e);
        if (rect.Width < 1 || rect.Height < 1) return null;
        var (x, y, w, h) = anchor.Offset.Pixels(rect.Width, rect.Height);
        var crop = new Rectangle(rect.Left + x, rect.Top + y, w, h);
        var bounds = Bounds(window);
        return bounds.Contains(crop) ? Relative(crop, bounds) : null;
    }
}
