// Trims the memory of idle background apps.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

static class Cleaner
{
    // Never touched: Windows itself, sound, and security.
    static readonly HashSet<string> Skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "Idle", "System", "Registry", "Memory Compression", "csrss", "wininit", "winlogon", "services", "lsass",
        "smss", "dwm", "explorer", "audiodg", "MsMpEng", "sihost", "ctfmon", "TextInputHost" };

    // Video editing and coding tools. Their memory is never taken, so nothing has to be read back while you work.
    static readonly HashSet<string> Heavy = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "Adobe Premiere Pro", "AfterFX", "Adobe Media Encoder", "Adobe Audition", "Photoshop", "Illustrator", "dynamiclinkmanager", "CEPHtmlEngine", "Resolve", "CapCut", "Wondershare Filmora", "obs64", "blender", "Figma",
        "Code", "Cursor", "Windsurf", "devenv", "idea64", "pycharm64", "webstorm64", "phpstorm64", "rider64", "studio64", "sublime_text", "claude", "node", "python", "pythonw", "java", "javaw", "dotnet", "MSBuild", "cargo", "rustc", "ffmpeg", "WindowsTerminal" };
    static bool Tool(string name) { return Heavy.Contains(name) || name.StartsWith("vegas", StringComparison.OrdinalIgnoreCase); }
    // One of them is in front: the app does not clean by itself then.
    public static bool Working()
    {
        try { uint pid; Sys.GetWindowThreadProcessId(Sys.GetForegroundWindow(), out pid); using (Process p = Process.GetProcessById((int)pid)) return Tool(p.ProcessName); } catch { return false; }
    }

    // In a call, and when the app cleans by itself, nothing that is on screen or may be part of the call is touched.
    static HashSet<string> OnScreen()
    {
        HashSet<string> l = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "msedge", "msedgewebview2", "firefox", "brave", "opera", "Zoom", "ms-teams", "Teams", "WhatsApp", "WhatsApp.Root", "Discord", "Telegram", "slack", "obs64" };
        Sys.EnumWindows(delegate(IntPtr h, IntPtr x) { if (Sys.IsWindowVisible(h) && !Sys.IsIconic(h)) try { uint pid; Sys.GetWindowThreadProcessId(h, out pid); using (Process p = Process.GetProcessById((int)pid)) l.Add(p.ProcessName); } catch { } return true; }, IntPtr.Zero); return l;
    }
    // Trims apps that are idle in the background. The app in use and busy apps keep their memory.
    public static long Run(string foreground, bool self)
    {
        ulong before = Sys.Memory().Avail;
        Dictionary<int, double> cpu = new Dictionary<int, double>(); HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); if (self || Call.On) seen = OnScreen();   // by itself it never touches a browser, a meeting app or anything on screen
        foreach (Process p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.Id == Process.GetCurrentProcess().Id || Skip.Contains(p.ProcessName) || p.ProcessName == Program.Me || Tool(p.ProcessName)) continue;
                    if (string.Equals(p.ProcessName, foreground, StringComparison.OrdinalIgnoreCase) || seen.Contains(p.ProcessName)) continue;
                    if (p.WorkingSet64 < 20L * 1024 * 1024) continue;
                    cpu[p.Id] = p.TotalProcessorTime.TotalMilliseconds;
                }
                catch { }
            }
        }
        Thread.Sleep(500);
        foreach (KeyValuePair<int, double> e in cpu)
        {
            try
            {
                using (Process p = Process.GetProcessById(e.Key))
                    if (p.TotalProcessorTime.TotalMilliseconds - e.Value > 25) continue;   // busy
                IntPtr h = Sys.OpenProcess(0x0500, false, e.Key);
                if (h == IntPtr.Zero) continue;
                Sys.EmptyWorkingSet(h);
                Sys.CloseHandle(h);
            }
            catch { }
        }
        Thread.Sleep(300);
        return (long)Sys.Memory().Avail - (long)before;
    }
}

