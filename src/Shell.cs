// Everything that talks to Windows: the real taskbar, open windows, app ids and icons.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;

static class Sys
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public class MEMORY { public uint Length = 64; public uint Load; public ulong Total, Avail, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }
    [StructLayout(LayoutKind.Sequential)] public struct APPBAR { public int Size; public IntPtr Hwnd; public uint Msg, Edge; public RECT Rc; public IntPtr Param; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);

    [DllImport("kernel32.dll")] public static extern bool GlobalMemoryStatusEx([In, Out] MEMORY m);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern int GetWindowRgnBox(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(uint msg, ref APPBAR d);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetLong(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetLong(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, ref BMI bi, uint usage);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BITMAP b);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(IntPtr dc, int m);
    [DllImport("gdi32.dll")] public static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, int op);
    [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr dc, int i);
    [StructLayout(LayoutKind.Sequential)] public struct TRACK { public int Size; public uint Flags; public IntPtr Hwnd; public uint Time; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr Hwnd; public uint Msg; public IntPtr W, L; public uint Time; public POINT Pt; public uint X; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITOR { public int Size; public RECT All, Work; public uint Flags; }
    public delegate bool MonitorProc(IntPtr m, IntPtr dc, IntPtr r, IntPtr l);
    public delegate void WinEvent(IntPtr hook, uint e, IntPtr h, int o, int c, uint t, uint time);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmGetWindowRect(IntPtr h, int a, out RECT r, int s);
    [DllImport("user32.dll")] public static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACK t);
    [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] public static extern void PostQuitMessage(int c);
    [DllImport("user32.dll")] public static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr p);
    [DllImport("user32.dll")] public static extern bool KillTimer(IntPtr h, IntPtr id);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITOR i);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr mod, WinEvent f, uint pid, uint tid, uint flags);
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, Stride; public ushort Planes, Bpp; public IntPtr Bits; }
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bpp; public int Comp, Img, X, Y, Used, Imp; public int C0, C1, C2, C3; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr bmp); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct VERSION { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Pack; }
    [DllImport("ntdll.dll", CharSet = CharSet.Unicode)] static extern int RtlGetVersion(ref VERSION v);
    static int Build() { VERSION v = new VERSION { Size = Marshal.SizeOf(typeof(VERSION)) }; RtlGetVersion(ref v); return v.Build; }
#if TEST
    public static readonly bool Win11 = Build() >= 22000 && !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-win10.txt"));
#else
    public static readonly bool Win11 = Build() >= 22000;
#endif
    [StructLayout(LayoutKind.Sequential)] struct CURSOR { public int Size, Flags; public IntPtr H; public POINT At; }
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSOR c);
    public static bool CursorShown() { CURSOR c = new CURSOR { Size = Marshal.SizeOf(typeof(CURSOR)) }; return GetCursorInfo(ref c) && (c.Flags & 1) != 0; }   // games hide it

    public static MEMORY Memory() { MEMORY m = new MEMORY(); GlobalMemoryStatusEx(m); return m; }

    // An app that runs as administrator, like Task Manager: Windows lets no other app press keys into it or move its window.
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int kind, out int value, int size, out int got);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    static readonly Dictionary<uint, bool> admins = new Dictionary<uint, bool>();
    static bool Raised(IntPtr process)
    {
        IntPtr t; if (!OpenProcessToken(process, 0x8, out t)) return true; int v = 0, got; bool ok = GetTokenInformation(t, 20, out v, 4, out got); CloseHandle(t); return ok && v != 0;
    }
    public static bool Admin(IntPtr window)
    {
        uint pid; if (window == IntPtr.Zero) return false; GetWindowThreadProcessId(window, out pid); bool a;
        lock (admins)
        {
            if (admins.TryGetValue(pid, out a)) return a; IntPtr h = OpenProcess(0x1000, false, (int)pid); if (h == IntPtr.Zero) return false;
            using (Process me = Process.GetCurrentProcess()) a = !Raised(me.Handle) && Raised(h); CloseHandle(h); if (admins.Count > 300) admins.Clear(); admins[pid] = a; return a;
        }
    }

    // Presses keys together, for example Win+Shift+S.
    public static void Keys(params byte[] k)
    {
        // With an administrator app in front the keys would be thrown away, so the desktop takes the front first.
        if (Admin(GetForegroundWindow())) { SetForegroundWindow(GetShellWindow()); System.Threading.Thread.Sleep(70); }
        foreach (byte b in k) keybd_event(b, 0, Far(b), IntPtr.Zero);
        for (int i = k.Length - 1; i >= 0; i--) keybd_event(k[i], 0, 2 | Far(k[i]), IntPtr.Zero);
    }

    static uint Far(byte b) { return b >= 0x21 && b <= 0x2E || b == 0x5B ? 1u : 0u; }   // arrows and the like
    public static string FrontApp()
    {
        try
        {
            uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName;
        }
        catch { return ""; }
    }

    public static object ShellItem(string path, Guid iid)
    {
        object o;
        return SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out o) == 0 ? o : null;
    }

    // An app's own icon as premultiplied BGRA, or null.
    public static byte[] IconPixels(string path, int size, out int w, out int h)
    {
        w = h = 0;
        IImageFactory f = ShellItem(path, new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")) as IImageFactory;
        if (f == null) return null;
        IntPtr bmp;
        if (f.GetImage(new SIZE { W = size, H = size }, 0x4 | 0x1, out bmp) != 0 || bmp == IntPtr.Zero) return null;
        BITMAP b; GetObject(bmp, Marshal.SizeOf(typeof(BITMAP)), out b);
        w = b.W; h = Math.Abs(b.H);
        byte[] px = new byte[w * h * 4];
        BMI bi = new BMI { Size = 40, W = w, H = -h, Planes = 1, Bpp = 32 };
        IntPtr dc = GetDC(IntPtr.Zero);
        GetDIBits(dc, bmp, 0, (uint)h, px, ref bi, 0);
        ReleaseDC(IntPtr.Zero, dc); DeleteObject(bmp);
        return px;
    }
}

// Hides the Windows taskbar without closing it, so it can be read and given back at any time.
static class Taskbar
{
    public static List<IntPtr> Bars()
    {
        List<IntPtr> l = new List<IntPtr>();
        IntPtr h = Sys.FindWindow("Shell_TrayWnd", null);
        if (h != IntPtr.Zero) l.Add(h);
        h = IntPtr.Zero;
        while ((h = Sys.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) l.Add(h);
        return l;
    }
    static Sys.APPBAR Data() { return new Sys.APPBAR { Size = Marshal.SizeOf(typeof(Sys.APPBAR)), Hwnd = Sys.FindWindow("Shell_TrayWnd", null) }; }
    public static bool AutoHide
    {
        get { Sys.APPBAR d = Data(); return ((int)Sys.SHAppBarMessage(4, ref d) & 1) != 0; }
        set { Sys.APPBAR d = Data(); d.Param = new IntPtr(value ? 1 : 0); Sys.SHAppBarMessage(10, ref d); }
    }
    static int asked;
    public static void Hide()
    {
        if (asked++ % 8 == 0 && !AutoHide) AutoHide = true;   // lets apps use the whole screen
        foreach (IntPtr h in Bars())
        {
            Sys.RECT r;
            if (Sys.GetWindowRgnBox(h, out r) != 1) Sys.SetWindowRgn(h, Sys.CreateRectRgn(0, 0, 0, 0), true);
        }
    }
    public static void Restore(bool autoHide)
    {
        foreach (IntPtr h in Bars())
        {
            Sys.RECT b;
            if (Sys.GetWindowRect(h, out b)) Sys.SetWindowRgn(h, Sys.CreateRectRgn(0, 0, b.R - b.L, b.B - b.T), true);
        }
        AutoHide = autoHide; Toasts.GiveBack();
    }

    static AutomationElementCollection Buttons()
    {
        CacheRequest c = new CacheRequest();
        c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.AutomationIdProperty); c.Add(AutomationElement.ClassNameProperty);
        using (c.Activate())
            return AutomationElement.FromHandle(Tasks()).FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
    }

    // Windows 10 keeps its app buttons in a list of their own; Windows 11 draws them on the taskbar itself.
    static IntPtr Tasks()
    {
        IntPtr tray = Sys.FindWindow("Shell_TrayWnd", null); if (Sys.Win11) return tray;
        IntPtr h = tray; foreach (string c in new string[] { "ReBarWindow32", "MSTaskSwWClass", "MSTaskListWClass" }) { h = Sys.FindWindowEx(h, IntPtr.Zero, c, null); if (h == IntPtr.Zero) return tray; }
        return h;
    }

    // The apps pinned to the Windows taskbar, in its order. Only readable while the taskbar is showing.
    public static List<App> Pinned()
    {
        List<App> l = new List<App>();
        foreach (AutomationElement e in Buttons())
        {
            string id = e.Cached.AutomationId; if (id.StartsWith("Appid: ")) id = id.Substring(7); else if (Sys.Win11 || id == "") continue;
            // Windows 11 says "pinned". Windows 10 does not, so every button in its list of apps counts.
            if (Sys.Win11 && !e.Cached.Name.EndsWith(" pinned")) continue;
            string n = Regex.Replace(e.Cached.Name, @"( - \d+ running windows?)?( pinned)?$", "");
            // Windows 10 lists open apps here too: keep one that is open only if it has a pin of its own.
            if (!Sys.Win11 && e.Cached.Name.Contains(" running window") && !HasPin(id)) continue;
            id = Windows_.Canon(id); if (l.Exists(delegate(App a) { return string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase); })) continue;
            l.Add(new App { Id = id, Name = id == "Chrome" ? "Google Chrome" : n });
        }
        return l;
    }
    static bool HasPin(string id)
    {
        foreach (KeyValuePair<string, string> k in Windows_.Shortcuts()) if (string.Equals(k.Key, id, StringComparison.OrdinalIgnoreCase) && k.Value.IndexOf("\\TaskBar\\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }
}

class App
{
    public string Id, Name;
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItem { void Bind(IntPtr a, IntPtr b, IntPtr c, out IntPtr d); void Parent(out IntPtr p); [PreserveSig] int DisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
    // The name shown in the Start menu, or the window title.
    public static string NameOf(string id, string title)
    {
        try
        {
            IItem i = Sys.ShellItem("shell:AppsFolder\\" + id, new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")) as IItem; string s;
            if (i != null && i.DisplayName(0, out s) == 0 && !string.IsNullOrEmpty(s)) return s;
        }
        catch (Exception e) { Program.Log(e); }
        return title;
    }
}

// The dock's own list of pinned apps, one per line. Copied from the Windows taskbar the first time.
// PCs with little memory: less is kept ready, and less is done in the background.
static class Lite
{
    static bool Is(string f) { return File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, f)); }
    public static readonly bool On = Is("light-on.txt") || (!Is("light-off.txt") && (Sys.Memory().Total < 12000UL * 1024 * 1024 || Environment.ProcessorCount <= 4));
}
static class Pins
{
    static readonly string F = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dock-apps.txt");
    static List<App> list; static readonly object gate = new object();
    public static List<App> Get()
    {
        lock (gate)
        {
            if (list != null) return new List<App>(list);
            List<App> l = new List<App>();
            if (File.Exists(F))
            {
                foreach (string s in File.ReadAllLines(F))
                {
                    string[] p = s.Split('\t'); if (p.Length != 2) continue;
                    string id = Windows_.Canon(p[0]);   // was pinned once per Chrome profile: now one icon
                    if (l.Exists(delegate(App a) { return string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase); })) continue;
                    l.Add(new App { Id = id, Name = id == "Chrome" ? "Google Chrome" : p[1] });
                }
            }
            else
            {
                Taskbar.Restore(false);
                for (int i = 0; i < 10 && l.Count == 0; i++) { System.Threading.Thread.Sleep(500); try { l = Taskbar.Pinned(); } catch { } }
                if (l.Count == 0) foreach (KeyValuePair<string, string> k in Windows_.Shortcuts()) if (k.Value.IndexOf("\\TaskBar\\", StringComparison.OrdinalIgnoreCase) >= 0) l.Add(new App { Id = k.Key, Name = Path.GetFileNameWithoutExtension(k.Value) });   // a Windows in another language
                if (!l.Exists(delegate(App a) { return a.Id == Program.FilesId; })) l.Insert(0, new App { Id = Program.FilesId, Name = "File Explorer" });
            }
            list = l; if (l.Count > 0) Save();
            return new List<App>(l);
        }
    }
    static void Save() { File.WriteAllLines(F, list.ConvertAll<string>(delegate(App a) { return a.Id + "\t" + a.Name; }).ToArray()); }
    public static bool Has(string id) { lock (gate) return list != null && list.Exists(delegate(App a) { return string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase); }); }
    public static void Toggle(App x)
    {
        lock (gate) { if (list.RemoveAll(delegate(App a) { return string.Equals(a.Id, x.Id, StringComparison.OrdinalIgnoreCase); }) == 0) list.Add(x); Save(); }
    }
}
class Win { public IntPtr Hwnd; public string AppId, Title; public Sys.RECT Rect; public bool Zoomed, Minimized; }

static class Windows_
{
    [ComImport, Guid("DE25675A-72DE-44b4-9373-05170450C140"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IResolver
    {
        [PreserveSig] int ForShortcut(IntPtr shellItem, out IntPtr id);
        [PreserveSig] int ForShortcutObject(IntPtr link, IntPtr item, out IntPtr id);
        [PreserveSig] int ForWindow(IntPtr hwnd, out IntPtr id, IntPtr a, IntPtr b, IntPtr c);
    }
    static IResolver resolver;
    static readonly Dictionary<IntPtr, KeyValuePair<string, int>> ids = new Dictionary<IntPtr, KeyValuePair<string, int>>();
    static int round;

    static void Init()
    {
        if (resolver == null) resolver = (IResolver)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("660b90c8-73a9-4b58-8cae-355b7f55341b")));
    }
    static string Take(int hr, IntPtr p)
    {
        if (hr != 0 || p == IntPtr.Zero) return "";
        string s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s;
    }
    [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
    static string IdOf(IntPtr h)
    {
        KeyValuePair<string, int> k;
        if (ids.TryGetValue(h, out k) && round - k.Value < 40) return k.Key;
        IntPtr p; string s = "";
        try { Init(); s = Take(resolver.ForWindow(h, out p, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero), p); } catch (Exception e) { Program.Log(e); }
        s = Canon(s);
        ids[h] = new KeyValuePair<string, int>(s, round);
        return s;
    }
    // Chrome gives each profile its own id so Windows can keep them apart on the taskbar; one Chrome icon, Mac-style, reads better here.
    public static string Canon(string id) { return id == "Chrome" || id.StartsWith("Chrome.UserData.Profile", StringComparison.OrdinalIgnoreCase) ? "Chrome" : id; }

    // Pinned shortcuts by app id. Needed for apps such as Chrome profiles.
    [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
    public static Dictionary<string, string> Shortcuts()
    {
        Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned");
        try
        {
            Init();
            foreach (string f in Directory.GetFiles(dir, "*.lnk", SearchOption.AllDirectories))
            {
                Guid iid = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe");   // IShellItem
                object item = Sys.ShellItem(f, iid);
                IntPtr p, unk, si;
                if (item == null) continue;
                unk = Marshal.GetIUnknownForObject(item);
                int hr = Marshal.QueryInterface(unk, ref iid, out si); Marshal.Release(unk);
                if (hr != 0) continue;
                string id = Take(resolver.ForShortcut(si, out p), p);
                Marshal.Release(si);
                if (id != "") d[id] = f;
            }
        }
        catch (Exception e) { Program.Log(e); }
        return d;
    }

    static readonly uint me = (uint)Process.GetCurrentProcess().Id;
    // Open app windows, front to back.
    public static List<Win> List()
    {
        round++;
        List<Win> l = new List<Win>();
        Sys.EnumWindows(delegate(IntPtr h, IntPtr x)
        {
            if (!Sys.IsWindowVisible(h)) return true;
            long ex = (long)Sys.GetLong(h, -20);
            if ((ex & 0x80) != 0 || ((ex & 0x40000) == 0 && Sys.GetWindow(h, 4) != IntPtr.Zero)) return true;
            int cloaked; Sys.DwmGetWindowAttribute(h, 14, out cloaked, 4);
            if (cloaked != 0) return true;
            uint pid; Sys.GetWindowThreadProcessId(h, out pid);
            StringBuilder t = new StringBuilder(200), c = new StringBuilder(80);
            Sys.GetWindowText(h, t, 200); Sys.GetClassName(h, c, 80);
            if (pid == me || t.Length == 0 || c.ToString() == "Progman") return true;
            Win w = new Win { Hwnd = h, Title = t.ToString(), Zoomed = Sys.IsZoomed(h), Minimized = Sys.IsIconic(h), AppId = IdOf(h) };
            Sys.GetWindowRect(h, out w.Rect);
            l.Add(w);
            return true;
        }, IntPtr.Zero);
        return l;
    }
}

