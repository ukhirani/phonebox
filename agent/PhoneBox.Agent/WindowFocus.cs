using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace PhoneBox.Agent;

/// <summary>Brings the window of the app that owns the current media session to the front (Spotify, VLC, the browser tab playing YouTube).</summary>
internal static class WindowFocus
{
    /// <summary>"Spotify.exe", "chrome", "C:\x\vlc.exe!App", Firefox's hashed id: the process name to look for, or "" when unknown (UWP ids).</summary>
    internal static string ProcessName(string appId)
    {
        var id = appId.Split('!')[0];
        if (id.Contains("308046b0af4a39cb", StringComparison.OrdinalIgnoreCase)) return "firefox";
        if (id.Contains('_')) return ""; // UWP package family name: no process name in it
        var name = Path.GetFileNameWithoutExtension(id);
        return name.Equals("MSEdge", StringComparison.OrdinalIgnoreCase) ? "msedge" : name;
    }

    public static bool Raise(string appId, string? title)
    {
        var want = ProcessName(appId);
        nint byProcess = 0, byTitle = 0;
        var names = new Dictionary<uint, string>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            var text = new StringBuilder(512); GetWindowText(h, text, 512);
            if (text.Length == 0) return true;
            var matchesTitle = !string.IsNullOrEmpty(title) && text.ToString().Contains(title, StringComparison.OrdinalIgnoreCase);
            if (want.Length > 0)
            {
                GetWindowThreadProcessId(h, out var pid);
                if (!names.TryGetValue(pid, out var name)) { try { name = Process.GetProcessById((int)pid).ProcessName; } catch { name = ""; } names[pid] = name; }
                if (!name.Equals(want, StringComparison.OrdinalIgnoreCase)) return true;
                if (matchesTitle) { byTitle = h; return false; }
                if (byProcess == 0) byProcess = h; // EnumWindows runs front to back: the most recently used window wins
            }
            else if (matchesTitle) { byTitle = h; return false; }
            return true;
        }, 0);
        var target = byTitle != 0 ? byTitle : byProcess;
        if (target == 0) return false;
        if (IsIconic(target)) ShowWindow(target, 9);
        Keys.Tap(0x12); // an Alt tap lets a background process take the foreground
        return SetForegroundWindow(target);
    }

    private delegate bool EnumProc(nint hwnd, nint param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint param);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint h, int mode);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint h, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint h, out uint pid);
}
