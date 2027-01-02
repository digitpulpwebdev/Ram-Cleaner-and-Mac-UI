// The desktop, Mac style. Windows keeps doing the work (open, drag, rename, right-click); this only lays a glass
// picture over each icon, in a sheet that lets every click through, and can line the icons up on the right.
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Windows.UI.Composition;
using D = System.Drawing;

[ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
interface IShellWindows_ { }
[ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IServices { [PreserveSig] int QueryService([In] ref Guid service, [In] ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IBrowser { void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); void a12(); [PreserveSig] int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object v); }
[ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFolderView2_
{
    void GetCurrentViewMode(out uint m); void SetCurrentViewMode(uint m); void GetFolder([In] ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int Item(int i, out IntPtr pidl); [PreserveSig] int ItemCount(uint flags, out int n); void Items(uint f, [In] ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    void GetSelectionMarkedItem(out int i); void GetFocusedItem(out int i); [PreserveSig] int GetItemPosition(IntPtr pidl, out Sys.POINT p); [PreserveSig] int GetSpacing(ref Sys.POINT p); void GetDefaultSpacing(out Sys.POINT p); [PreserveSig] int GetAutoArrange();
    void SelectItem(int i, uint f); [PreserveSig] int SelectAndPositionItems(uint n, [In, MarshalAs(UnmanagedType.LPArray)] IntPtr[] pidls, [In, MarshalAs(UnmanagedType.LPArray)] Sys.POINT[] at, uint f);
    void b1(); void b2(); void b3(); void b4(); void b5(); void b6(); void b7(); [PreserveSig] int SetCurrentFolderFlags(uint mask, uint flags); [PreserveSig] int GetCurrentFolderFlags(out uint flags);
    void c1(); void c2(); void c3(); void c4(); void c5(); void c6(); void c7(); void c8(); void c9(); void c10(); [PreserveSig] int GetViewModeAndIconSize(out uint mode, out int size);
}

class Desk
{
    [DllImport("shell32.dll")] static extern int SHGetNameFromIDList(IntPtr pidl, uint kind, out IntPtr name);
    [DllImport("shell32.dll")] static extern int SHCreateItemFromIDList(IntPtr pidl, [In] ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [StructLayout(LayoutKind.Sequential)] struct BIN { public int Size; public int Pad; public long Bytes, Count; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref BIN b);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string c, string t);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, out Sys.RECT r, uint c);
    // Explorer moves all icons along when the top line is reserved or given back, so places are kept relative to it.
    static int WorkTop() { Sys.RECT r; return SystemParametersInfo(0x30, 0, out r, 0) ? r.T : 0; }
    static string At(string f) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, f); }
    static readonly string OffFile = At("mac-desktop-off.txt"), Kept = At("desktop-layout.txt"); static volatile bool on = !File.Exists(OffFile); static volatile int want;   // 1 line up, 2 put back
    public static bool On { get { return on; } set { on = value; want = value ? 0 : 2; try { if (value) File.Delete(OffFile); else File.WriteAllText(OffFile, "off"); } catch { } } }
    public static void TidyUp() { want = 1; }
    const uint Auto = 1, Grid = 4;

    public class Thing { public string Path, Name; public int X, Y; public string Look; }
    public class View { public List<Thing> Things = new List<Thing>(); public int Icon; public D.Point Zero; public bool Hidden; public Dictionary<string, D.Bitmap> Fresh = new Dictionary<string, D.Bitmap>(); }

    // ---- background thread: asks Explorer ----
    IFolderView2_ view; IntPtr list; volatile bool dirty = true; DateTime asked; string last;
    public void Resync() { dirty = true; list = IntPtr.Zero; }   // Explorer was replaced: look everything up again, now
    readonly HashSet<string> drawn = new HashSet<string>(); readonly Dictionary<string, string> looks = new Dictionary<string, string>();
    static IntPtr List()
    {
        IntPtr p = Sys.FindWindow("Progman", null), v = FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null);
        for (IntPtr w = IntPtr.Zero; v == IntPtr.Zero && (w = FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero; ) v = FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
        return v == IntPtr.Zero ? v : FindWindowEx(v, IntPtr.Zero, "SysListView32", null);
    }
    static IFolderView2_ Connect()
    {
        object w = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); object[] a = { 0, null, 8, 0, 1 };
        System.Reflection.ParameterModifier m = new System.Reflection.ParameterModifier(5); m[3] = true;
        object d = w.GetType().InvokeMember("FindWindowSW", System.Reflection.BindingFlags.InvokeMethod, null, w, a, new[] { m }, null, null); if (d == null) return null;
        Guid s = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), i = typeof(IBrowser).GUID; object b, v; if (((IServices)d).QueryService(ref s, ref i, out b) != 0) return null; return ((IBrowser)b).QueryActiveShellView(out v) == 0 ? v as IFolderView2_ : null;
    }
    static string NameOf(IntPtr pidl, uint kind) { IntPtr s; if (SHGetNameFromIDList(pidl, kind, out s) != 0) return ""; string r = Marshal.PtrToStringUni(s); Marshal.FreeCoTaskMem(s); return r ?? ""; }
    static List<Thing> Ask(IFolderView2_ v)
    {
        int n; if (v.ItemCount(2, out n) != 0) throw new COMException(); List<Thing> l = new List<Thing>();
        for (int i = 0; i < n; i++) { IntPtr p; if (v.Item(i, out p) != 0) continue; try { Sys.POINT a; if (v.GetItemPosition(p, out a) == 0) l.Add(new Thing { Path = NameOf(p, 0x80028000), Name = NameOf(p, 0), X = a.X, Y = a.Y }); } finally { Marshal.FreeCoTaskMem(p); } }
        return l;
    }
    static void Put(IFolderView2_ v, Dictionary<string, D.Point> to)
    {
        int n; if (v.ItemCount(2, out n) != 0) return; List<IntPtr> ids = new List<IntPtr>(); List<Sys.POINT> at = new List<Sys.POINT>();
        for (int i = 0; i < n; i++) { IntPtr p; D.Point q; if (v.Item(i, out p) != 0) continue; if (to.TryGetValue(NameOf(p, 0x80028000), out q)) { ids.Add(p); at.Add(new Sys.POINT { X = q.X, Y = q.Y }); } else Marshal.FreeCoTaskMem(p); }
        try { if (ids.Count > 0) v.SelectAndPositionItems((uint)ids.Count, ids.ToArray(), at.ToArray(), 0x80); } finally { foreach (IntPtr p in ids) Marshal.FreeCoTaskMem(p); }
    }
    // Lines the icons up from the top right, like a Mac. The old places are written down first, so they can come back.
    static void LineUp(IFolderView2_ v, D.Rectangle s, D.Point zero, int icon)
    {
        List<Thing> l = Ask(v); if (l.Count == 0) return; uint f; if (v.GetCurrentFolderFlags(out f) != 0) return;
        if (!File.Exists(Kept)) { StringBuilder b = new StringBuilder((f & (Auto | Grid)) + "\r\n"); foreach (Thing t in l) b.Append(t.Path + "\t" + t.X + "\t" + (t.Y - WorkTop()) + "\r\n"); File.WriteAllText(Kept, b.ToString()); }
        v.SetCurrentFolderFlags(Auto | Grid, 0); Sys.POINT g = new Sys.POINT(); v.GetSpacing(ref g); int w = Math.Max(g.X, icon + Gfx.Px(48)), h = Math.Max(g.Y, icon + Gfx.Px(50)), top = s.Top + Gfx.Px(50), rows = Math.Max(1, (s.Bottom - Gfx.Px(110) - top) / h);
        // This PC and the Recycle Bin first, then folders, then apps, then files; by name.
        l.Sort(delegate(Thing a, Thing b) { int r = Rank(a).CompareTo(Rank(b)); return r != 0 ? r : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
        Dictionary<string, D.Point> to = new Dictionary<string, D.Point>(); for (int i = 0; i < l.Count; i++) to[l[i].Path] = new D.Point(s.Right - Gfx.Px(18) - w * (i / rows + 1) + (w - icon) / 2 - zero.X, WorkTop() + Gfx.Px(14) + (i % rows) * h - zero.Y);
        Put(v, to);
    }
    static int Rank(Thing t) { return t.Path.StartsWith("::") ? 0 : Directory.Exists(t.Path) ? 1 : t.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || t.Path.EndsWith(".url", StringComparison.OrdinalIgnoreCase) || t.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? 2 : 3; }
    static void Back(IFolderView2_ v)
    {
        if (!File.Exists(Kept)) return; string[] a = File.ReadAllLines(Kept); uint f; if (a.Length == 0 || !uint.TryParse(a[0], out f)) return; Dictionary<string, D.Point> to = new Dictionary<string, D.Point>(); int x, y;
        for (int i = 1; i < a.Length; i++) { string[] p = a[i].Split('\t'); if (p.Length == 3 && int.TryParse(p[1], out x) && int.TryParse(p[2], out y)) to[p[0]] = new D.Point(x, y + WorkTop()); }
        Put(v, to); v.SetCurrentFolderFlags(Auto | Grid, f); File.Delete(Kept);
    }
#if TEST
    public static void Say(string f) { StringBuilder b = new StringBuilder(); foreach (Thing t in Ask(Connect())) b.Append(t.Path + "\t" + t.X + "\t" + t.Y + "\r\n"); File.WriteAllText(f, b.ToString()); }
#endif
    public static void PutBack() { IFolderView2_ v = Connect(); if (v != null) Back(v); }   // for the uninstaller

    // The desktop as it is now, or null when nothing changed.
    public View Read()
    {
        D.Rectangle main = new D.Rectangle(0, 0, GetSystemMetrics(0), GetSystemMetrics(1));
        if (!on && want == 0) { last = null; return null; } double age = (DateTime.Now - asked).TotalSeconds; if (!dirty && want == 0 && age < (Lite.On || Power.OnBattery ? 8 : 6)) return null;
        dirty = false; asked = DateTime.Now;
        try
        {
            IntPtr now = List(); if (now == IntPtr.Zero) return null; if (now != list || view == null) { view = Connect(); list = now; last = null; if (view == null) return null; }
            Sys.RECT r; Sys.GetWindowRect(list, out r); uint mode; View o = new View { Zero = new D.Point(r.L, r.T) }; view.GetViewModeAndIconSize(out mode, out o.Icon); int job = want; want = 0;
            if (job == 2) { Back(view); last = null; if (!on) return null; }
            else if (job == 1 || !File.Exists(Kept)) LineUp(view, main, o.Zero, o.Icon);
            o.Things = Ask(view); o.Hidden = !IsWindowVisible(list) || mode != 1; StringBuilder k = new StringBuilder(o.Hidden + "|" + o.Icon + "|" + o.Zero); BIN bin = new BIN { Size = Marshal.SizeOf(typeof(BIN)) };
            foreach (Thing t in o.Things)
            {
                if (Picture(t.Path)) { t.Look = null; continue; } string stamp = ""; if (t.Path.IndexOf("645FF040", StringComparison.OrdinalIgnoreCase) >= 0) stamp = SHQueryRecycleBin(null, ref bin) == 0 && bin.Count > 0 ? "full" : "empty"; else if (!t.Path.StartsWith("::")) stamp = File.GetLastWriteTimeUtc(t.Path).Ticks.ToString();
                t.Look = t.Path + "|" + stamp; k.Append(t.Look).Append(t.X).Append(',').Append(t.Y);
                if (drawn.Add(t.Look)) { string path = t.Path, name = t.Name; o.Fresh[t.Look] = Launchpad.Kept("desk2|" + t.Look, delegate { return Art.Solid(Art.AppIcon("", path, name, !path.StartsWith("::"))); }); }
            }
            string key = k.ToString(); if (key == last) { return null; } last = key; return o;
        }
        catch (Exception e) { view = null; if (!(e is COMException) && !(e is InvalidCastException)) Program.Log(e); return null; }
    }
    static bool Picture(string p) { string e = p.StartsWith("::") ? "" : Path.GetExtension(p).ToLowerInvariant(); return e != "" && ".png.jpg.jpeg.webp.gif.bmp.heic.tif.tiff.svg.mp4.mov.mkv.avi.webm.wmv.".Contains(e + "."); }   // Windows shows a preview of these: better than any icon

    // ---- main thread: draws ----
    class Tile { public SpriteVisual V; public string Look; }
    readonly IntPtr hwnd; readonly ICompositionTarget target; readonly ContainerVisual root; readonly Dictionary<string, Tile> tiles = new Dictionary<string, Tile>(); readonly Dictionary<string, CompositionSurfaceBrush> brushes = new Dictionary<string, CompositionSurfaceBrush>();
    Sys.WinEvent keep; IntPtr hook, hooked; bool shown; readonly Action wake; int soon;
    public Desk(Action wake) { this.wake = wake; hwnd = Host.Create("RAM Cleaner Desktop", 0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x08000000, null); Sys.SetLayeredWindowAttributes(hwnd, 0, 255, 2); root = Gfx.Root(hwnd, out target); keep = Changed; }
    void Changed(IntPtr k, uint e, IntPtr h, int o, int c, uint t, uint time) { if (h != hooked) return; dirty = true; int s = ++soon; Loop.After(60, delegate { if (s == soon) wake(); }); }
    public void Apply(View v)
    {
        if (!on) { Hide(); return; } Order(); if (v == null) return;
        if (list != hooked) { if (hook != IntPtr.Zero) Sys.UnhookWinEvent(hook); uint pid, tid = Sys.GetWindowThreadProcessId(list, out pid); hook = Sys.SetWinEventHook(0x8000, 0x800C, IntPtr.Zero, keep, pid, tid, 0); hooked = list; }
        foreach (KeyValuePair<string, D.Bitmap> f in v.Fresh) brushes[f.Key] = Gfx.Brush(f.Value); if (v.Hidden) { Hide(); return; }
        int z = (int)Math.Round(v.Icon * Gfx.Scale * 1.46), left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue; HashSet<string> here = new HashSet<string>();
        foreach (Thing t in v.Things) { left = Math.Min(left, t.X); top = Math.Min(top, t.Y); right = Math.Max(right, t.X); bottom = Math.Max(bottom, t.Y); } if (v.Things.Count == 0) { Hide(); return; }
        int m = z; left -= m; top -= m; right += 2 * m; bottom += 2 * m; float half = v.Icon * Gfx.Scale / 2f;
        foreach (Thing t in v.Things)
        {
            CompositionSurfaceBrush b; if (t.Look == null || !brushes.TryGetValue(t.Look, out b)) continue; Tile q; here.Add(t.Path);
            if (!tiles.TryGetValue(t.Path, out q)) { tiles[t.Path] = q = new Tile { V = Gfx.Sprite(b, 0, 0, z, z), Look = t.Look }; root.Children.InsertAtTop(q.V); Gfx.Keys(q.V, "Opacity", 200, 0, 0, 1, 1); } else if (q.Look != t.Look) { q.V.Brush = b; q.Look = t.Look; }
            q.V.Size = new Vector2(z, z); q.V.Offset = new Vector3((float)Math.Round(t.X + half - z / 2f) - left, (float)Math.Round(t.Y + half - z * 0.5f + Gfx.Px(3)) - top, 0);
        }
        foreach (string p in new List<string>(tiles.Keys)) if (!here.Contains(p)) { root.Children.Remove(tiles[p].V); tiles.Remove(p); }
        root.Size = new Vector2(right - left, bottom - top); Sys.SetWindowPos(hwnd, IntPtr.Zero, v.Zero.X + left, v.Zero.Y + top, right - left, bottom - top, 0x14); if (!shown) { shown = true; Sys.ShowWindow(hwnd, 8); } Order();
    }
    void Hide() { if (!shown) return; shown = false; Sys.ShowWindow(hwnd, 0); last = null; dirty = true; }
    // Directly above the desktop, below every app, also when Windows brings the desktop to the front.
    public void Order()
    {
        if (!shown || list == IntPtr.Zero) return; IntPtr d = GetAncestor(list, 2), up = Sys.GetWindow(d, 3); if (up == hwnd) return;
        for (; up != IntPtr.Zero && !IsWindowVisible(up); up = Sys.GetWindow(up, 3)) if (up == hwnd) return; if (up == hwnd) return;
        bool top = up != IntPtr.Zero && ((long)Sys.GetLong(up, -20) & 8) != 0; Sys.SetWindowPos(hwnd, up == IntPtr.Zero || top ? IntPtr.Zero : up, 0, 0, 0, 0, 0x13);
    }
    public void Close() { if (hook != IntPtr.Zero) Sys.UnhookWinEvent(hook); Sys.ShowWindow(hwnd, 0); }
}
