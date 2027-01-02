// Files - a Finder-style window around the real Windows folder view, so copying, renaming, dragging,
// undo and right-click menus are all done by Windows itself.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Glassvo UI Files")]
[assembly: AssemblyProduct("Glassvo UI")]
[assembly: AssemblyCompany("Digitpulp")]
[assembly: AssemblyCopyright("Developed by Fizz. In collaboration with and authorised by Digitpulp.")]
[assembly: AssemblyVersion("0.1.0.0")]

[StructLayout(LayoutKind.Sequential)] struct RC { public int L, T, R, B; }
[StructLayout(LayoutKind.Sequential)] struct KEY { public Guid Id; public int Pid; }
[StructLayout(LayoutKind.Sequential)] struct SORT { public KEY Key; public int Dir; }
[StructLayout(LayoutKind.Sequential)] struct NMSG { public IntPtr Hwnd; public int Msg; public IntPtr W, L; public int Time, X, Y; }

[ComImport, Guid("dfd3b6b5-c10c-4be9-85f6-a66969f402f6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IExplorerBrowser
{
    void Initialize(IntPtr parent, [In] ref RC r, [In] uint[] settings);
    void Destroy();
    void SetRect(IntPtr dwp, RC r);
    void SetPropertyBag([MarshalAs(UnmanagedType.LPWStr)] string name);
    void SetEmptyText([MarshalAs(UnmanagedType.LPWStr)] string text);
    void SetFolderSettings([In] uint[] settings);
    void Advise([MarshalAs(UnmanagedType.Interface)] IExplorerBrowserEvents e, out uint cookie);
    void Unadvise(uint cookie);
    void SetOptions(uint o);
    void GetOptions(out uint o);
    [PreserveSig] int BrowseToIDList(IntPtr pidl, uint flags);
    [PreserveSig] int BrowseToObject([MarshalAs(UnmanagedType.IUnknown)] object o, uint flags);
    void FillFromObject([MarshalAs(UnmanagedType.IUnknown)] object o, uint flags);
    void RemoveAll();
    [PreserveSig] int GetCurrentView(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object view);
}
[ComImport, Guid("361bbdc7-e6ee-4e13-be58-58e2240c810f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IExplorerBrowserEvents
{
    [PreserveSig] int OnNavigationPending(IntPtr pidl);
    [PreserveSig] int OnViewCreated([MarshalAs(UnmanagedType.IUnknown)] object view);
    [PreserveSig] int OnNavigationComplete(IntPtr pidl);
    [PreserveSig] int OnNavigationFailed(IntPtr pidl);
}
[ComImport, Guid("68284faa-6a48-11d0-8c78-00c04fd918b4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IInputObject { [PreserveSig] int UIActivateIO(bool on, IntPtr msg); [PreserveSig] int HasFocusIO(); [PreserveSig] int TranslateAcceleratorIO(ref NMSG m); }
[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IItem { void Bind(IntPtr a, IntPtr b, IntPtr c, out IntPtr d); void Parent(out IntPtr p); [PreserveSig] int DisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
[ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IImageFactory { [PreserveSig] int GetImage(Size s, int flags, out IntPtr bmp); }
[ComImport, Guid("1af3a467-214f-4298-908e-06b03e0b39f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFolderView2
{
    [PreserveSig] int GetCurrentViewMode(out uint m); [PreserveSig] int SetCurrentViewMode(uint m);
    [PreserveSig] int GetFolder(ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int Item(int i, out IntPtr pidl);
    [PreserveSig] int ItemCount(uint flags, out int n); [PreserveSig] int Items(uint flags, ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int GetSelectionMarkedItem(out int i); [PreserveSig] int GetFocusedItem(out int i);
    [PreserveSig] int GetItemPosition(IntPtr pidl, out Point p); [PreserveSig] int GetSpacing(IntPtr p); [PreserveSig] int GetDefaultSpacing(out Point p); [PreserveSig] int GetAutoArrange();
    [PreserveSig] int SelectItem(int i, uint flags); [PreserveSig] int SelectAndPositionItems(uint n, IntPtr a, IntPtr b, uint f);
    [PreserveSig] int SetGroupBy(ref KEY k, bool up); [PreserveSig] int GetGroupBy(out KEY k, out bool up);
    [PreserveSig] int SetViewProperty(IntPtr p, IntPtr k, IntPtr v); [PreserveSig] int GetViewProperty(IntPtr p, IntPtr k, IntPtr v);
    [PreserveSig] int SetTileViewProperties(IntPtr p, IntPtr s); [PreserveSig] int SetExtendedTileViewProperties(IntPtr p, IntPtr s);
    [PreserveSig] int SetText(int t, [MarshalAs(UnmanagedType.LPWStr)] string s);
    [PreserveSig] int SetCurrentFolderFlags(uint mask, uint flags); [PreserveSig] int GetCurrentFolderFlags(out uint flags);
    [PreserveSig] int GetSortColumnCount(out int n); [PreserveSig] int SetSortColumns([In] SORT[] s, int n); [PreserveSig] int GetSortColumns([Out] SORT[] s, int n);
    [PreserveSig] int GetItem(int i, ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int GetVisibleItem(int start, bool prev, out int i); [PreserveSig] int GetSelectedItem(int start, out int i);
    [PreserveSig] int GetSelection(bool folder, out IntPtr a); [PreserveSig] int GetSelectionState(IntPtr p, out uint f);
    [PreserveSig] int InvokeVerbOnSelection([MarshalAs(UnmanagedType.LPStr)] string verb);
    [PreserveSig] int SetViewModeAndIconSize(int mode, int size); [PreserveSig] int GetViewModeAndIconSize(out int mode, out int size);
}

[ComImport, Guid("a0ffbc28-5482-4366-be27-3e81e78e06c2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISearchFactory
{
    void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string s); void SetFolderTypeID(ref Guid g); void SetViewMode(int m); void SetIconSize(int s); void SetVisibleColumns(uint n, IntPtr k); void SetSortColumns(uint n, IntPtr k); void SetGroupColumn(IntPtr k); void SetStacks(uint n, IntPtr k);
    void SetScope(IntPtr items); void SetCondition(IntPtr c); void GetShellItem(ref Guid g, [MarshalAs(UnmanagedType.IUnknown)] out object o); void GetIDList(out IntPtr pidl);
}
[ComImport, Guid("A5EFE073-B16F-474f-9F3E-9F8B497A3E08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IConditionFactory
{
    void MakeNot(IntPtr a, bool b, out IntPtr c); void MakeAndOr(int t, IntPtr e, bool s, out IntPtr c);
    void MakeLeaf([MarshalAs(UnmanagedType.LPWStr)] string prop, int op, [MarshalAs(UnmanagedType.LPWStr)] string type, IntPtr value, IntPtr a, IntPtr b, IntPtr c, bool expand, out IntPtr o);
}

static class N
{
    [DllImport("shell32.dll")] public static extern int SHCreateShellItemArrayFromShellItem(IntPtr item, [In] ref Guid iid, out IntPtr a);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHCreateItemFromParsingName")] public static extern int ItemPointer(string path, IntPtr bc, [In] ref Guid iid, out IntPtr o);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHParseDisplayName(string s, IntPtr bc, out IntPtr pidl, uint a, out uint b);
    [DllImport("shell32.dll")] public static extern int SHGetNameFromIDList(IntPtr pidl, uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string s);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHCreateItemFromParsingName(string path, IntPtr bc, [In] ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [DllImport("shell32.dll")] public static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string id);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref RC m);
    [DllImport("uxtheme.dll", EntryPoint = "#135")] public static extern int SetPreferredAppMode(int m);
    [DllImport("uxtheme.dll", EntryPoint = "#133")] public static extern bool AllowDarkModeForWindow(IntPtr h, bool on);
    [DllImport("uxtheme.dll", EntryPoint = "#136")] public static extern void FlushMenuThemes();
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string id);
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int QueryDosDevice(string d, StringBuilder s, int n);
    [DllImport("psapi.dll")] public static extern bool EmptyWorkingSet(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetFocus();
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, [In] int[] bmi, uint usage, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
    [StructLayout(LayoutKind.Sequential)] public struct BITMAP { public int Type, W, H, Stride; public ushort Planes, Bpp; public IntPtr Bits; }
    [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int n, out BITMAP b);
    [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[] bits, [In, Out] int[] bi, uint usage);
    public static string Class(IntPtr h) { StringBuilder s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
}

// Colours for dark and light Windows.
class Look
{
    // Windows 11 can blur what is behind a window; on Windows 10 the side is a plain colour.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct VERSION { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Pack; }
    [DllImport("ntdll.dll", CharSet = CharSet.Unicode)] static extern int RtlGetVersion(ref VERSION v);
    static int Build() { VERSION v = new VERSION { Size = Marshal.SizeOf(typeof(VERSION)) }; RtlGetVersion(ref v); return v.Build; }
    public static readonly bool Glass = Build() >= 22621 && Environment.GetEnvironmentVariable("FILES_PLAIN") == null;
    public bool Dark; public Color Side, Bar, View, Line, Text, Dim, Accent, Pill, Hover, Field;
    public Look(bool dark)
    {
        Dark = dark; Accent = dark ? Color.FromArgb(74, 163, 255) : Color.FromArgb(10, 122, 255);
        if (dark) { Side = Glass ? Color.FromArgb(120, 28, 28, 34) : Color.FromArgb(34, 34, 40); Bar = Color.FromArgb(40, 40, 43); View = Color.FromArgb(25, 25, 25); Line = Color.FromArgb(18, 18, 20); Text = Color.FromArgb(240, 240, 245); Dim = Color.FromArgb(152, 152, 160); Pill = Color.FromArgb(46, 255, 255, 255); Hover = Color.FromArgb(24, 255, 255, 255); Field = Color.FromArgb(56, 56, 60); }
        else { Side = Glass ? Color.FromArgb(110, 240, 240, 246) : Color.FromArgb(236, 236, 242); Bar = Color.FromArgb(246, 246, 248); View = Color.White; Line = Color.FromArgb(218, 218, 222); Text = Color.FromArgb(28, 28, 32); Dim = Color.FromArgb(120, 120, 128); Pill = Color.FromArgb(32, 0, 0, 0); Hover = Color.FromArgb(16, 0, 0, 0); Field = Color.FromArgb(232, 232, 236); }
    }
    public static bool SystemDark { get { object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1); return v is int && (int)v == 0; } }
}

// The Windows folder view.
class Folder : Panel, IExplorerBrowserEvents
{
    IExplorerBrowser eb; uint cookie; readonly Look look; public string Path = "", Title = ""; public event Action Arrived; public int Mode = 1, IconSize = 96;
    static readonly Guid FV = new Guid("1af3a467-214f-4298-908e-06b03e0b39f9");
    public Folder(Look l) { look = l; BackColor = l.View; }
    public void Start()
    {
        eb = (IExplorerBrowser)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("71f96385-ddd6-48d3-a0c1-ae06e8b055fb")));
        RC r = Area(); eb.Advise(this, out cookie); eb.SetOptions(0x8 | 0x40 | 0x80);
        if (look.Dark) N.AllowDarkModeForWindow(Handle, true);
        eb.Initialize(Handle, ref r, new uint[] { 1, 0x1 | 0x200 | 0x200000 | 0x1000000 }); eb.SetEmptyText("This folder is empty");
    }
    RC Area() { return new RC { L = 0, T = 0, R = Math.Max(1, Width), B = Math.Max(1, Height) }; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (eb != null) eb.SetRect(IntPtr.Zero, Area()); }
    public bool Go(string name)
    {
        IntPtr p; uint a; if (eb == null || (N.SHParseDisplayName(name, IntPtr.Zero, out p, 0, out a) != 0 && N.SHParseDisplayName("shell:" + name, IntPtr.Zero, out p, 0, out a) != 0)) return false;
        int hr = eb.BrowseToIDList(p, 0); Marshal.FreeCoTaskMem(p); App.Trace("go " + hr.ToString("X8") + " " + name); return hr >= 0;
    }
    // Files under a folder whose names contain the words, including subfolders.
    public bool Find(string where, string words)
    {
        IntPtr item = IntPtr.Zero, scope = IntPtr.Zero, cond = IntPtr.Zero; Guid si = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), sa = new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"); IntPtr v = Marshal.AllocCoTaskMem(24), s = Marshal.StringToCoTaskMemUni(words), pidl;
        try
        {
            if (N.ItemPointer(where, IntPtr.Zero, ref si, out item) != 0 || N.SHCreateShellItemArrayFromShellItem(item, ref sa, out scope) != 0) return false;
            Marshal.WriteInt64(v, 31); Marshal.WriteIntPtr(v, 8, s); Marshal.WriteInt64(v, 16, 0);
            ((IConditionFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("E03E85B0-7BE3-4000-BA98-6C13DE9FA486")))).MakeLeaf("System.FileName", 9, null, v, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, false, out cond);
            ISearchFactory f = (ISearchFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("14010e02-bbbd-41f0-88e3-eda371216584"))); f.SetScope(scope); f.SetDisplayName(words); f.SetCondition(cond); f.GetIDList(out pidl);
            int hr = eb.BrowseToIDList(pidl, 0); Marshal.FreeCoTaskMem(pidl); App.Trace("find " + hr.ToString("X8")); return hr >= 0;
        }
        catch (Exception e) { App.Log(e); return false; }
        finally { foreach (IntPtr x in new IntPtr[] { item, scope, cond }) if (x != IntPtr.Zero) Marshal.Release(x); Marshal.FreeCoTaskMem(s); Marshal.FreeCoTaskMem(v); }
    }
    public IFolderView2 View { get { object o; Guid g = FV; return eb != null && eb.GetCurrentView(ref g, out o) == 0 ? o as IFolderView2 : null; } }
    public void SetMode(int mode, int size) { Mode = mode; if (mode == 1) IconSize = size; IFolderView2 v = View; if (v == null) return; v.SetCurrentFolderFlags(0x1800000, mode == 4 ? 0u : 0x1800000u); v.SetViewModeAndIconSize(mode, mode == 1 ? size : 24); }
    public void SortBy(string id, int pid, bool down) { IFolderView2 v = View; if (v != null) v.SetSortColumns(new SORT[] { new SORT { Key = new KEY { Id = new Guid(id), Pid = pid }, Dir = down ? -1 : 1 } }, 1); }
    public void Verb(string s) { IFolderView2 v = View; if (v != null) v.InvokeVerbOnSelection(s); }
    public int Count(bool selected) { IFolderView2 v = View; int n = 0; if (v != null) v.ItemCount(selected ? 1u : 2u, out n); return n; }
    public string Selected()
    {
        IFolderView2 v = View; int i; if (v == null || v.GetSelectedItem(-1, out i) != 0 || i < 0) return null;
        return NameAt(v, i, 0x80028000);
    }
    static string NameAt(IFolderView2 v, int i, uint kind) { object o; Guid g = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); string s = null; if (v.GetItem(i, ref g, out o) == 0) ((IItem)o).DisplayName(kind, out s); return s; }
    // Selects an item by its path and starts renaming it.
    public bool Rename(string path) { return Pick(path, 0x3 | 0x4 | 0x8 | 0x10); }
    public bool Select(string path) { return Pick(path, 0x1 | 0x4 | 0x8 | 0x10); }
    bool Pick(string path, uint flags)
    {
        IFolderView2 v = View; int n; if (v == null) return false; v.ItemCount(2, out n);
        for (int i = 0; i < n; i++) if (string.Equals(NameAt(v, i, 0x80028000), path, StringComparison.OrdinalIgnoreCase)) { FocusView(); int hr = v.SelectItem(i, flags); App.Trace("pick " + hr.ToString("X8")); return true; }
        return false;
    }
    public void FocusView() { IInputObject i = eb as IInputObject; if (i != null) i.UIActivateIO(true, IntPtr.Zero); }
    public bool Accelerate(ref Message m) { IInputObject i = eb as IInputObject; if (i == null) return false; NMSG n = new NMSG { Hwnd = m.HWnd, Msg = m.Msg, W = m.WParam, L = m.LParam }; return i.TranslateAcceleratorIO(ref n) == 0; }
    int IExplorerBrowserEvents.OnNavigationPending(IntPtr p) { return 0; }
    int IExplorerBrowserEvents.OnViewCreated(object v) { return 0; }
    int IExplorerBrowserEvents.OnNavigationFailed(IntPtr p) { App.Trace("failed"); return 0; }
    int IExplorerBrowserEvents.OnNavigationComplete(IntPtr p)
    {
        try
        {
            string a, b; N.SHGetNameFromIDList(p, 0x80028000, out a); N.SHGetNameFromIDList(p, 0, out b); Path = a ?? ""; Title = b ?? ""; if (Path.IndexOf("4564B25E", StringComparison.OrdinalIgnoreCase) >= 0) { Path = App.Recents; Title = "Recents"; }
            App.Trace("arrived " + a); SetMode(Mode, IconSize); if (Arrived != null) Arrived();
        }
        catch (Exception e) { App.Log(e); }
        return 0;
    }
    public void Stop() { if (eb == null) return; try { eb.Unadvise(cookie); eb.Destroy(); } catch { } Marshal.FinalReleaseComObject(eb); eb = null; }
}

class Hot { public string Key, Glyph, Text, Path; public Rectangle R; public Action Do; public double Used = -1; }

class Window_ : Form, IMessageFilter
{
    const int SW = 212, TH = 56, BH = 30;
    readonly Look look = new Look(Look.SystemDark); readonly Folder view; readonly TextBox find = new TextBox(); readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 12 }, info = new System.Windows.Forms.Timer { Interval = 700 };
    readonly List<Hot> hots = new List<Hot>(); readonly Dictionary<string, float> glow = new Dictionary<string, float>(); string hover = "", down = ""; bool sizing;
    readonly List<string> back = new List<string>(); int at = -1; bool travelling, searching; string status = ""; float seg = 0, segTo = 0, pillY = -1, pillTo = -1; string searchIn, home; Rectangle normal; bool zoomed; int sortPid = 10; bool sortDown; List<Hot> places;
    static readonly FontFamily Ui = Family("Segoe UI Variable Text", "Segoe UI"), UiBold = Family("Segoe UI Variable Text Semibold", "Segoe UI Semibold"), Icons = Family("Segoe Fluent Icons", "Segoe MDL2 Assets");
    static FontFamily Family(string a, string b) { try { return new FontFamily(a); } catch { return new FontFamily(b); } }
    readonly Font f12 = new Font(Ui, 12.5f, GraphicsUnit.Pixel), f11 = new Font(UiBold, 11f, GraphicsUnit.Pixel), f15 = new Font(UiBold, 15.5f, GraphicsUnit.Pixel), fi = new Font(Icons, 15f, GraphicsUnit.Pixel), fs = new Font(Icons, 13f, GraphicsUnit.Pixel);

    public string Show_;   // the file to point at once the folder is there

    public Window_(string path)
    {
        home = path; Text = "Files"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); StartPosition = FormStartPosition.Manual; MinimumSize = new Size(760, 420); BackColor = look.Bar; KeyPreview = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw, true);
        Rectangle s = Screen.FromPoint(Cursor.Position).WorkingArea; int w = Math.Min(1080, s.Width - 80), h = Math.Min(680, s.Height - 60), n = Application.OpenForms.Count * 26;
        Bounds = new Rectangle(s.X + (s.Width - w) / 2 + n, s.Y + (s.Height - h) / 2 - 24 + n, w, h);
        view = new Folder(look); Controls.Add(view); view.Arrived += Arrived;
        find.BorderStyle = BorderStyle.None; find.BackColor = look.Field; find.ForeColor = look.Text; find.Font = new Font("Segoe UI", 12.5f, GraphicsUnit.Pixel); Controls.Add(find);
        find.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(); } if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; find.Text = ""; if (searchIn != null) Go(searchIn); view.FocusView(); } };
        anim.Tick += Animate; info.Tick += delegate { Status(); }; places = Places();
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e); int on = look.Dark ? 1 : 0, acrylic = 3, round = 2; N.DwmSetWindowAttribute(Handle, 20, ref on, 4); if (Look.Glass) N.DwmSetWindowAttribute(Handle, 38, ref acrylic, 4); N.DwmSetWindowAttribute(Handle, 33, ref round, 4);
        RC m = new RC { L = Look.Glass ? SW : 0, B = Look.Glass ? 0 : 1 }; N.DwmExtendFrameIntoClientArea(Handle, ref m); N.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x27);
        N.SendMessage(find.Handle, 0x1501, new IntPtr(1), "Search");
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Arrange(); view.Start(); if (!view.Go(home)) view.Go(Env(Environment.SpecialFolder.UserProfile)); Application.AddMessageFilter(this); info.Start(); Activate(); }
    protected override void OnFormClosed(FormClosedEventArgs e) { Application.RemoveMessageFilter(this); anim.Stop(); info.Stop(); view.Stop(); base.OnFormClosed(e); App.Rest(); }

    static string Env(Environment.SpecialFolder f) { return Environment.GetFolderPath(f); }
    static string DisplayName(string path) { IntPtr p; uint a; string s = path; if (N.SHParseDisplayName(path, IntPtr.Zero, out p, 0, out a) == 0) { N.SHGetNameFromIDList(p, 0, out s); Marshal.FreeCoTaskMem(p); } return s; }
    // A drive letter that stands for a folder is shown by the folder's name, for example D:\E-Images as "Images (E:)".
    static string DriveName(string root)
    {
        StringBuilder s = new StringBuilder(300); string letter = root.Substring(0, 2);
        if (N.QueryDosDevice(letter, s, 300) != 0 && s.ToString().StartsWith(@"\??\")) { string n = Path.GetFileName(s.ToString().TrimEnd('\\')); if (n.StartsWith(letter[0] + "-", StringComparison.OrdinalIgnoreCase)) n = n.Substring(2); if (n != "") return n + " (" + letter + ")"; }
        return DisplayName(root);
    }
    List<Hot> Places()
    {
        List<Hot> l = new List<Hot>(); string user = Env(Environment.SpecialFolder.UserProfile);
        l.Add(new Hot { Text = "Favorites" });
        l.Add(new Hot { Glyph = "\uE823", Text = "Recents", Path = App.Recents });
        l.Add(new Hot { Glyph = "\uE80F", Text = "Home", Path = user });
        l.Add(new Hot { Glyph = "\uE977", Text = "Desktop", Path = Env(Environment.SpecialFolder.DesktopDirectory) });
        l.Add(new Hot { Glyph = "\uE896", Text = "Downloads", Path = Path.Combine(user, "Downloads") });
        l.Add(new Hot { Glyph = "\uE8A5", Text = "Documents", Path = Env(Environment.SpecialFolder.MyDocuments) });
        l.Add(new Hot { Glyph = "\uE91B", Text = "Pictures", Path = Env(Environment.SpecialFolder.MyPictures) });
        l.Add(new Hot { Glyph = "\uE714", Text = "Videos", Path = Env(Environment.SpecialFolder.MyVideos) });
        l.RemoveAll(delegate(Hot h) { return h.Path != null && h.Path[0] != ':' && !Directory.Exists(h.Path); });
        l.Add(new Hot { Text = "Locations" });
        foreach (DriveInfo d in DriveInfo.GetDrives())
            try { if (d.IsReady) l.Add(new Hot { Glyph = d.DriveType == DriveType.Removable ? "\uE88E" : "\uEDA2", Text = DriveName(d.Name), Path = d.Name, Used = 1 - (double)d.TotalFreeSpace / d.TotalSize }); } catch { }
        l.Add(new Hot { Glyph = "\uE74D", Text = "Recycle Bin", Path = "::{645FF040-5081-101B-9F08-00AA002F954E}" });
        foreach (Hot h in l) if (h.Path != null) { string p = h.Path; h.Key = "place:" + p; h.Do = delegate { Go(p); }; }
        return l;
    }

    // Navigation
    void Go(string p) { if (!view.Go(p)) System.Media.SystemSounds.Beep.Play(); }
    void Travel(int d) { if (searchIn != null && d < 0) { Go(searchIn); return; } if (at + d < 0 || at + d >= back.Count) return; at += d; travelling = true; Go(back[at]); }
    void Up() { string p = null; try { p = Path.GetDirectoryName(view.Path); } catch { } if (p != null) Go(p); }
    void Search() { string q = find.Text.Trim(); if (q == "") return; string where = searchIn ?? view.Path; if (!Directory.Exists(where)) return; searching = true; if (!view.Find(where, q)) { searching = false; System.Media.SystemSounds.Beep.Play(); return; } searchIn = where; }
    void Arrived()
    {
        bool found = searching; searching = false;
        if (!found && !travelling && (at < 0 || back[at] != view.Path)) { back.RemoveRange(at + 1, back.Count - at - 1); back.Add(view.Path); at = back.Count - 1; }
        travelling = false; if (!found) { searchIn = null; if (!find.Focused) find.Text = ""; }
        Text = view.Title == "" ? "Files" : view.Title; Arrange(); Status(); Invalidate();
        if (Show_ != null) { string p = Show_; Show_ = null; int tries = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 120 }; t.Tick += delegate { if (IsDisposed || view.Select(p) || ++tries > 25) t.Dispose(); }; t.Start(); }
    }
    void Status()
    {
        if (WindowState == FormWindowState.Minimized) return;
        int n = view.Count(false), k = view.Count(true); string s = k > 0 ? k + " of " + n + " selected" : n == 1 ? "1 item" : n + " items";
        try { if (view.Path.Length > 2 && view.Path[1] == ':' && view.Path[0] != ':') s += ",  " + (new DriveInfo(view.Path.Substring(0, 1)).AvailableFreeSpace / 1073741824.0).ToString("0.0") + " GB available"; } catch { }
        if (s != status) { status = s; Invalidate(new Rectangle(SW, ClientSize.Height - BH, ClientSize.Width - SW, BH)); }
    }
    void NewFolder()
    {
        string dir = view.Path; if (!Directory.Exists(dir)) { System.Media.SystemSounds.Beep.Play(); return; }
        string p = Path.Combine(dir, "New Folder"); for (int i = 2; Directory.Exists(p) || File.Exists(p); i++) p = Path.Combine(dir, "New Folder " + i);
        try { Directory.CreateDirectory(p); } catch (Exception e) { MessageBox.Show(this, e.Message, "Files"); return; }
        int tries = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 120 }; t.Tick += delegate { if (IsDisposed || view.Rename(p) || ++tries > 15) t.Dispose(); }; t.Start();
    }
    void Mode(int i) { segTo = i; view.SetMode(i == 1 ? 4 : 1, i == 2 ? 256 : 96); Kick(); }
    void Sort(int pid) { if (sortPid == pid) sortDown = !sortDown; else { sortPid = pid; sortDown = pid != 10; } view.SortBy(pid == 5 ? "B725F130-47EF-101A-A5F1-02608C9EEBAC" : "B725F130-47EF-101A-A5F1-02608C9EEBAC", pid, sortDown); }
    void More(Rectangle r)
    {
        ContextMenuStrip m = new ContextMenuStrip { Renderer = new MenuLook(look), ShowImageMargin = false, Font = new Font("Segoe UI", 12.5f, GraphicsUnit.Pixel), Padding = new Padding(4, 6, 4, 6) };
        Row(m, "New Window", "Ctrl+N", delegate { App.Open(view.Path); }); Row(m, "New Folder", "Ctrl+Shift+N", NewFolder); m.Items.Add(new ToolStripSeparator());
        Row(m, "Quick Look", "Space", Peek); Row(m, "Get Info", "Alt+Enter", delegate { view.Verb("properties"); }); m.Items.Add(new ToolStripSeparator());
        Row(m, "Sort by Name", sortPid == 10 ? sortDown ? "\u2193" : "\u2191" : "", delegate { Sort(10); }); Row(m, "Sort by Date", sortPid == 14 ? sortDown ? "\u2193" : "\u2191" : "", delegate { Sort(14); }); Row(m, "Sort by Size", sortPid == 12 ? sortDown ? "\u2193" : "\u2191" : "", delegate { Sort(12); }); Row(m, "Sort by Kind", sortPid == 4 ? sortDown ? "\u2193" : "\u2191" : "", delegate { Sort(4); }); m.Items.Add(new ToolStripSeparator());
        Row(m, "Open in Windows Explorer", "", delegate { IntPtr d = N.FindWindow("RamCleanerDock", "RAM Cleaner Loop"); if (d != IntPtr.Zero) N.PostMessage(d, 0x8008, IntPtr.Zero, IntPtr.Zero); Process.Start("explorer.exe", "\"" + view.Path + "\""); });
        int round = 2, on = look.Dark ? 1 : 0; m.HandleCreated += delegate { N.DwmSetWindowAttribute(m.Handle, 33, ref round, 4); N.DwmSetWindowAttribute(m.Handle, 20, ref on, 4); };
        m.Closed += delegate { BeginInvoke(new Action(m.Dispose)); }; m.Show(this, new Point(r.Right - 226, r.Bottom + 6));
    }
    void Row(ContextMenuStrip m, string text, string key, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text) { ShortcutKeyDisplayString = key, ForeColor = look.Text, AutoSize = false, Size = new Size(226, 28) }; i.Click += delegate { a(); }; m.Items.Add(i); }
    void Peek() { string p = view.Selected(); if (p != null) new Peek(p, look, this).Show(this); }

    // Layout: every clickable thing is a rectangle in one list.
    void Arrange()
    {
        int w = ClientSize.Width, h = ClientSize.Height; if (places == null || w < 10 || h < 10) return;
        view.Bounds = new Rectangle(SW, TH, w - SW, h - TH - BH); hots.Clear();
        Add("close", "", new Rectangle(14, 14, 20, 20), Close); Add("min", "", new Rectangle(34, 14, 20, 20), Minimise); Add("zoom", "", new Rectangle(54, 14, 20, 20), Zoom);
        int y = 48; float pill = -1;
        foreach (Hot p in places)
        {
            if (p.Path == null) { if (y > 60) y += 10; p.R = new Rectangle(18, y, SW - 30, 22); y += 24; continue; }
            int rh = p.Used >= 0 ? 38 : 30; p.R = new Rectangle(10, y, SW - 20, rh); y += rh + 2; if (p.R.Bottom < h - 6) hots.Add(p);
            if (Same(p.Path, view.Path)) pill = p.R.Y;
        }
        if (pill < 0) pillY = pillTo = -1; else { pillTo = pill; if (pillY < 0) pillY = pill; Kick(); }
        Add("back", "", new Rectangle(SW + 14, 13, 30, 30), delegate { Travel(-1); }); Add("next", "", new Rectangle(SW + 46, 13, 30, 30), delegate { Travel(1); });
        int fw = Math.Min(210, Math.Max(130, w / 6)), x = w - 14 - fw; find.Bounds = new Rectangle(x + 32, 20, fw - 44, 17); FieldRect = new Rectangle(x, 13, fw, 30);
        x -= 38; Rectangle mr = new Rectangle(x, 13, 30, 30); Add("more", "\uE712", mr, delegate { More(mr); }); x -= 34; Add("bin", "\uE74D", new Rectangle(x, 13, 30, 30), delegate { if (view.Count(true) > 0) view.Verb("delete"); }); x -= 34; Add("new", "\uE8F4", new Rectangle(x, 13, 30, 30), NewFolder);
        x -= 116; Seg = new Rectangle(x, 13, 102, 30); for (int i = 0; i < 3; i++) { int k = i; Add("mode" + i, i == 0 ? "\uF0E2" : i == 1 ? "\uE8FD" : "\uE8B9", new Rectangle(x + i * 34, 13, 34, 30), delegate { Mode(k); }); }
        TitleRight = x - 14;
        // path bar
        x = SW + 14; string path = view.Path; if (path.Length > 2 && path[1] == ':' && path[0] != ':')
        {
            string sofar = ""; string[] parts = path.TrimEnd('\\').Split('\\'); List<Hot> crumbs = new List<Hot>(); int room = w - 420 - x, used = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                sofar = i == 0 ? parts[0] + "\\" : Path.Combine(sofar, parts[i]); string go = sofar, text = i == 0 ? DriveName(sofar) : parts[i]; int tw = Math.Min(170, TextRenderer.MeasureText(text, f12).Width + 6);
                crumbs.Add(new Hot { Key = "crumb:" + go, Text = text, R = new Rectangle(0, h - BH + 4, tw, BH - 8), Do = delegate { Go(go); } }); used += tw + 14;
            }
            while (used > room && crumbs.Count > 1) { used -= crumbs[0].R.Width + 14; crumbs.RemoveAt(0); }
            foreach (Hot c in crumbs) { c.R.X = x; x += c.R.Width + 14; hots.Add(c); }
        }
    }
    Rectangle FieldRect, Seg; int TitleRight;
    static bool Same(string a, string b) { return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
    void Add(string key, string glyph, Rectangle r, Action a) { hots.Add(new Hot { Key = key, Glyph = glyph, R = r, Do = a }); }
    Hot HotAt(Point p) { foreach (Hot h in hots) if (h.R.Contains(p)) return h; return null; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Arrange(); }

    // Buttons fade in and out; the timer runs only while something moves.
    void Kick() { if (!anim.Enabled) anim.Start(); }
    void Animate(object o, EventArgs e)
    {
        bool busy = false;
        foreach (Hot h in hots)
        {
            float v; glow.TryGetValue(h.Key, out v); float to = h.Key == hover ? 1 : 0; if (Math.Abs(v - to) < 0.02f) { if (v != to) { glow[h.Key] = to; Invalidate(Rectangle.Inflate(h.R, 2, 2)); } continue; }
            glow[h.Key] = v + (to - v) * 0.32f; busy = true; Invalidate(Rectangle.Inflate(h.R, 2, 2));
        }
        if (Math.Abs(seg - segTo) > 0.01f) { seg += (segTo - seg) * 0.28f; busy = true; Invalidate(Rectangle.Inflate(Seg, 3, 3)); } else seg = segTo;
        if (Math.Abs(pillY - pillTo) > 0.4f) { pillY += (pillTo - pillY) * 0.3f; busy = true; Invalidate(new Rectangle(0, 40, SW, ClientSize.Height - 40)); } else if (pillY != pillTo) { pillY = pillTo; Invalidate(new Rectangle(0, 40, SW, ClientSize.Height - 40)); }
        if (!busy) anim.Stop();
    }
    void Hover(string k) { if (k == hover) return; hover = k; Kick(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (sizing) { Slide(e.X); return; }
        Hot h = HotAt(e.Location); Hover(h == null ? "" : h.Key); base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { Hover(""); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { if (view.Mode == 1 && Slider.Contains(e.Location)) { sizing = true; Slide(e.X); return; } Hot h = HotAt(e.Location); down = h == null ? "" : h.Key; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (sizing) { sizing = false; return; }
        if (e.Button == MouseButtons.XButton1) Travel(-1); if (e.Button == MouseButtons.XButton2) Travel(1);
        if (e.Button == MouseButtons.Left) { Hot h = HotAt(e.Location); string d = down; down = ""; Invalidate(); if (h != null && h.Key == d) h.Do(); }
    }
    Rectangle Slider { get { return new Rectangle(ClientSize.Width - 130, ClientSize.Height - BH, 116, BH); } }
    void Slide(int x) { double t = Math.Max(0, Math.Min(1, (x - Slider.X - 6) / (double)(Slider.Width - 12))); int s = 48 + (int)(t * 13) * 16; if (s != view.IconSize) { view.SetMode(1, s); segTo = s >= 200 ? 2 : 0; Kick(); Invalidate(Slider); } }

    // Window: no title bar, but still a normal Windows window with snapping, shadow and round corners.
    void Minimise() { IntPtr d = N.FindWindow("RamCleanerDock", "RAM Cleaner Loop"); if (d == IntPtr.Zero || !N.PostMessage(d, 0x8002, Handle, IntPtr.Zero)) WindowState = FormWindowState.Minimized; }
    void Zoom()   // fills the screen between the clock and the dock, as on a Mac
    {
        if (WindowState == FormWindowState.Maximized) { WindowState = FormWindowState.Normal; return; }
        if (zoomed) { zoomed = false; Glide(normal); return; }
        if (N.FindWindow("RamCleanerDock", "RAM Cleaner Loop") == IntPtr.Zero) { WindowState = FormWindowState.Maximized; return; }
        normal = Bounds; zoomed = true; Rectangle s = Screen.FromHandle(Handle).WorkingArea; Glide(new Rectangle(s.X + 4, s.Y + 4, s.Width - 8, s.Height - 8));
    }
    void Glide(Rectangle to)
    {
        Rectangle a = Bounds; Stopwatch t = Stopwatch.StartNew(); System.Windows.Forms.Timer m = new System.Windows.Forms.Timer { Interval = 10 };
        m.Tick += delegate { double k = Math.Min(1, t.ElapsedMilliseconds / 190.0), q = 1 - Math.Pow(1 - k, 3); Bounds = new Rectangle((int)(a.X + (to.X - a.X) * q), (int)(a.Y + (to.Y - a.Y) * q), (int)(a.Width + (to.Width - a.Width) * q), (int)(a.Height + (to.Height - a.Height) * q)); if (k >= 1) m.Dispose(); }; m.Start();
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)
        {
            int top = Marshal.ReadInt32(m.LParam, 4); base.WndProc(ref m); if (N.IsZoomed(Handle)) top += N.GetSystemMetrics(33) + N.GetSystemMetrics(92); Marshal.WriteInt32(m.LParam, 4, top); m.Result = IntPtr.Zero; return;
        }
        if (m.Msg == 0x84)
        {
            base.WndProc(ref m); if ((int)m.Result != 1 && (int)m.Result != 2) return;
            long l = m.LParam.ToInt64(); Point p = PointToClient(new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)));
            m.Result = new IntPtr(p.Y < 5 && !N.IsZoomed(Handle) ? 12 : HotAt(p) == null && (p.Y < TH || p.X < SW) && !FieldRect.Contains(p) ? 2 : 1); return;
        }
        if (m.Msg == 0x20B) { int b = (int)((long)m.WParam >> 16) & 3; Travel(b == 1 ? -1 : 1); return; }
        base.WndProc(ref m); if (m.Msg == 0x86) Invalidate();
    }
    public bool PreFilterMessage(ref Message m)
    {
        if (Form.ActiveForm != this) return false;
        if (m.Msg == 0x20B) { Travel(((int)((long)m.WParam >> 16) & 3) == 1 ? -1 : 1); return true; }
        if (m.Msg < 0x100 || m.Msg > 0x109 || find.Focused) return false;
        IntPtr f = N.GetFocus(); bool typing = N.Class(f).IndexOf("Edit", StringComparison.OrdinalIgnoreCase) >= 0; Keys k = (Keys)(int)m.WParam | ModifierKeys;
        if (!typing && (m.Msg == 0x100 || m.Msg == 0x104))
        {
            if (k == Keys.Space) { Peek(); return true; }
            if (k == (Keys.Control | Keys.F)) { find.Focus(); return true; }
            if (k == (Keys.Control | Keys.N)) { App.Open(view.Path); return true; }
            if (k == (Keys.Control | Keys.W)) { Close(); return true; }
            if (k == (Keys.Control | Keys.Shift | Keys.N)) { NewFolder(); return true; }
            if (k == Keys.Back || k == (Keys.Alt | Keys.Left)) { Travel(-1); return true; }
            if (k == (Keys.Alt | Keys.Right)) { Travel(1); return true; }
            if (k == (Keys.Alt | Keys.Up)) { Up(); return true; }
        }
        return view.Accelerate(ref m);
    }

    // Drawing
    static GraphicsPath Round(RectangleF r, float d) { GraphicsPath p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height)); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
    public static void Pill(Graphics g, RectangleF r, float radius, Color c) { if (c.A == 0 || r.Width < 1 || r.Height < 1) return; using (GraphicsPath p = Round(r, radius * 2)) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p); }
    static Color Fade(Color c, float k) { return Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, k))), c); }
    static void Words(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment a) { using (SolidBrush b = new SolidBrush(c)) using (StringFormat o = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Alignment = a, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter }) g.DrawString(s, f, b, r, o); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Rectangle c = Rectangle.Intersect(e.ClipRectangle, ClientRectangle); if (c.Width < 1 || c.Height < 1) return;
        IntPtr dc = e.Graphics.GetHdc(), mem = N.CreateCompatibleDC(dc), bits, dib = N.CreateDIBSection(dc, new int[] { 40, c.Width, -c.Height, 1 | (32 << 16), 0, 0, 0, 0, 0, 0 }, 0, out bits, IntPtr.Zero, 0), old = N.SelectObject(mem, dib);
        try
        {
            using (Bitmap b = new Bitmap(c.Width, c.Height, c.Width * 4, PixelFormat.Format32bppPArgb, bits)) using (Graphics g = Graphics.FromImage(b)) { g.TranslateTransform(-c.X, -c.Y); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; Draw(g, c); }
            N.BitBlt(dc, c.X, c.Y, c.Width, c.Height, mem, 0, 0, 0x00CC0020);
        }
        finally { N.SelectObject(mem, old); N.DeleteObject(dib); N.DeleteDC(mem); e.Graphics.ReleaseHdc(dc); }
    }
    float Glow(string k) { float v; return glow.TryGetValue(k, out v) ? v : 0; }
    void Draw(Graphics g, Rectangle clip)
    {
        int w = ClientSize.Width, h = ClientSize.Height;
        if (clip.X < SW)
        {
            g.CompositingMode = CompositingMode.SourceCopy; using (SolidBrush b = new SolidBrush(look.Side)) g.FillRectangle(b, 0, 0, SW, h); g.CompositingMode = CompositingMode.SourceOver;
            using (SolidBrush b = new SolidBrush(look.Dark ? Color.FromArgb(120, 0, 0, 0) : Color.FromArgb(40, 0, 0, 0))) g.FillRectangle(b, SW - 1, 0, 1, h);
            Lights(g);
            if (pillY >= 0) foreach (Hot p in places) if (p.Path != null && Same(p.Path, view.Path)) Pill(g, new RectangleF(p.R.X, pillY, p.R.Width, p.R.Height), 8, look.Pill);
            foreach (Hot p in places)
            {
                if (p.Path == null) { Words(g, p.Text, f11, look.Dim, p.R, StringAlignment.Near); continue; }
                if (p.R.Bottom >= h - 6) continue;
                float k = Glow(p.Key); Pill(g, p.R, 8, Fade(look.Hover, k)); int th = p.Used >= 0 ? 24 : p.R.Height;
                Words(g, p.Glyph, fi, look.Accent, new RectangleF(p.R.X + 4 + k * 1.5f, p.R.Y + (p.Used >= 0 ? 4 : 1), 30, p.R.Height - (p.Used >= 0 ? 8 : 0)), StringAlignment.Center);
                Words(g, p.Text, f12, look.Text, new RectangleF(p.R.X + 34 + k * 1.5f, p.R.Y + (p.Used >= 0 ? 2 : 0), p.R.Width - 40, th), StringAlignment.Near);
                if (p.Used >= 0) { RectangleF t = new RectangleF(p.R.X + 37, p.R.Bottom - 11, p.R.Width - 50, 4); Pill(g, t, 2, look.Pill); t.Width = Math.Max(4, (float)(t.Width * p.Used)); Pill(g, t, 2, p.Used > 0.9 ? Color.FromArgb(255, 90, 80) : p.Used > 0.8 ? Color.FromArgb(255, 170, 50) : look.Accent); }
            }
        }
        if (clip.Right <= SW) return;
        using (SolidBrush b = new SolidBrush(look.Bar)) { g.FillRectangle(b, SW, 0, w - SW, TH); g.FillRectangle(b, SW, h - BH, w - SW, BH); }
        using (SolidBrush b = new SolidBrush(look.Line)) { g.FillRectangle(b, SW, TH - 1, w - SW, 1); g.FillRectangle(b, SW, h - BH, w - SW, 1); }
        Words(g, searchIn != null && find.Text != "" ? "Results for \u201C" + find.Text + "\u201D" : view.Title, f15, look.Text, new RectangleF(SW + 88, 0, Math.Max(10, TitleRight - SW - 88), TH - 1), StringAlignment.Near);
        Pill(g, Seg, 9, look.Field); Pill(g, new RectangleF(Seg.X + 2 + seg * 34, Seg.Y + 2, 30, 26), 7, look.Dark ? Color.FromArgb(104, 104, 110) : Color.White);
        Pill(g, FieldRect, 9, look.Field); Words(g, "\uE721", fs, look.Dim, new RectangleF(FieldRect.X + 6, FieldRect.Y + 1, 24, FieldRect.Height), StringAlignment.Center);
        foreach (Hot i in hots)
        {
            if (i.R.X < SW) continue; float k = Glow(i.Key); bool press = down == i.Key;
            if (i.Key.StartsWith("crumb:")) { Pill(g, i.R, 6, Fade(look.Hover, k)); Words(g, i.Text, f12, k > 0.5f ? look.Text : look.Dim, i.R, StringAlignment.Center); if (!Same(i.Key.Substring(6), view.Path)) Chevron(g, i.R.Right + 7, i.R.Y + i.R.Height / 2f, 3, 1, look.Dim, 1.3f); continue; }
            if (i.Key == "back" || i.Key == "next") { bool can = i.Key == "back" ? at > 0 || searchIn != null : at < back.Count - 1; if (can) Pill(g, i.R, 8, Fade(look.Pill, press ? 1.4f : k)); Chevron(g, i.R.X + 15 + (i.Key == "back" ? -k : k) * (can ? 1.5f : 0), i.R.Y + 15, 5.5f, i.Key == "back" ? -1 : 1, can ? look.Text : Fade(look.Dim, 0.45f), 2f); continue; }
            if (!i.Key.StartsWith("mode")) Pill(g, i.R, 8, Fade(look.Pill, press ? 1.4f : k));
            bool live = i.Key != "bin" || !status.EndsWith("items"); Words(g, i.Glyph, fi, i.Key.StartsWith("mode") && Math.Abs(seg - (i.Key[4] - '0')) > 0.5 && k < 0.5 ? look.Dim : look.Text, new RectangleF(i.R.X, i.R.Y + 1, i.R.Width, i.R.Height), StringAlignment.Center);
        }
        Rectangle z = Slider; int right = view.Mode == 1 ? z.X - 12 : w - 14; Words(g, status, f12, look.Dim, new RectangleF(right - 250, h - BH, 250, BH), StringAlignment.Far);
        if (view.Mode == 1) { float mid = h - BH / 2f, x = z.X + 6 + (float)((view.IconSize - 48) / 208.0) * (z.Width - 12); Pill(g, new RectangleF(z.X + 6, mid - 1.5f, z.Width - 12, 3), 1.5f, look.Pill); Pill(g, new RectangleF(z.X + 6, mid - 1.5f, x - z.X - 6, 3), 1.5f, look.Accent); Pill(g, new RectangleF(x - 6, mid - 6, 12, 12), 6, look.Dark ? Color.FromArgb(225, 225, 230) : Color.White); if (!look.Dark) using (Pen n = new Pen(look.Line)) g.DrawEllipse(n, x - 6, mid - 6, 12, 12); }
    }
    static void Chevron(Graphics g, float x, float y, float s, int dir, Color c, float width) { using (Pen p = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, new PointF[] { new PointF(x - dir * s / 2, y - s), new PointF(x + dir * s / 2, y), new PointF(x - dir * s / 2, y + s) }); }
    void Lights(Graphics g)
    {
        Color[] c = { Color.FromArgb(255, 95, 87), Color.FromArgb(254, 188, 46), Color.FromArgb(40, 200, 64) }; float k = Math.Max(Glow("close"), Math.Max(Glow("min"), Glow("zoom"))); bool active = Form.ActiveForm == this || k > 0.1f;
        for (int i = 0; i < 3; i++)
        {
            float x = 24 + i * 20, y = 24; Pill(g, new RectangleF(x - 6.5f, y - 6.5f, 13, 13), 6.5f, active ? c[i] : look.Dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(200, 200, 206)); if (k < 0.05f) continue;
            using (Pen p = new Pen(Color.FromArgb((int)(170 * Math.Min(1, k)), 40, 20, 0), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { if (i == 0) { g.DrawLine(p, x - 2.6f, y - 2.6f, x + 2.6f, y + 2.6f); g.DrawLine(p, x + 2.6f, y - 2.6f, x - 2.6f, y + 2.6f); } else { g.DrawLine(p, x - 3.2f, y, x + 3.2f, y); if (i == 2) g.DrawLine(p, x, y - 3.2f, x, y + 3.2f); } }
        }
    }
}

class MenuLook : ToolStripProfessionalRenderer
{
    readonly Look k; public MenuLook(Look l) { k = l; }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (SolidBrush b = new SolidBrush(k.Dark ? Color.FromArgb(48, 48, 52) : Color.FromArgb(250, 250, 252))) e.Graphics.FillRectangle(b, e.AffectedBounds); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (!e.Item.Selected) return; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; Window_.Pill(e.Graphics, new RectangleF(4, 1, e.Item.Width - 8, e.Item.Height - 2), 6, k.Accent); }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (Pen p = new Pen(k.Pill)) e.Graphics.DrawLine(p, 12, e.Item.Height / 2, e.Item.Width - 12, e.Item.Height / 2); }
}

// Quick Look: a large preview of the selected file. Space or a click closes it.
class Peek : Form
{
    Image pic; readonly string path; readonly Look look; readonly Stopwatch t = Stopwatch.StartNew();
    public Peek(string p, Look l, Form owner)
    {
        path = p; look = l; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = l.Bar; DoubleBuffered = true; Opacity = 0; KeyPreview = true;
        Rectangle s = Screen.FromControl(owner).Bounds; int mw = s.Width * 6 / 10, mh = s.Height * 6 / 10; pic = Load_(p, Math.Max(mw, mh));
        double k = pic == null ? 1 : Math.Min(1, Math.Min(mw / (double)pic.Width, mh / (double)pic.Height)); int w = Math.Max(380, pic == null ? 380 : (int)(pic.Width * k)), h = pic == null ? 240 : (int)(pic.Height * k);
        Bounds = new Rectangle(s.X + (s.Width - w - 24) / 2, s.Y + (s.Height - h - 60) / 2 - 20, w + 24, h + 60);
        System.Windows.Forms.Timer a = new System.Windows.Forms.Timer { Interval = 10 }; a.Tick += delegate { double q = Math.Min(1, t.ElapsedMilliseconds / 140.0); Opacity = q; if (q >= 1) a.Dispose(); }; a.Start();
        KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Escape) Close(); if (e.KeyCode == Keys.Enter) { Close(); try { Process.Start(path); } catch { } } }; MouseDown += delegate { Close(); }; Deactivate += delegate { if (!IsDisposed) BeginInvoke(new Action(Close)); };
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int r = 2, on = look.Dark ? 1 : 0; N.DwmSetWindowAttribute(Handle, 33, ref r, 4); N.DwmSetWindowAttribute(Handle, 20, ref on, 4); }
    static Image Load_(string p, int size)
    {
        object o; Guid g = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"); IntPtr h; if (N.SHCreateItemFromParsingName(p, IntPtr.Zero, ref g, out o) != 0 || ((IImageFactory)o).GetImage(new Size(size, size), 0, out h) != 0) return null;
        try
        {
            N.BITMAP b; N.GetObject(h, Marshal.SizeOf(typeof(N.BITMAP)), out b); int w = b.W, hh = Math.Abs(b.H); byte[] px = new byte[w * hh * 4]; IntPtr dc = N.CreateCompatibleDC(IntPtr.Zero); N.GetDIBits(dc, h, 0, (uint)hh, px, new int[] { 40, w, -hh, 1 | (32 << 16), 0, 0, 0, 0, 0, 0, 0, 0, 0 }, 0); N.DeleteDC(dc);
            Bitmap r = new Bitmap(w, hh, PixelFormat.Format32bppPArgb); BitmapData d = r.LockBits(new Rectangle(0, 0, w, hh), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(px, 0, d.Scan0, px.Length); r.UnlockBits(d); return r;
        }
        finally { N.DeleteObject(h); }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; Rectangle r = new Rectangle(12, 46, ClientSize.Width - 24, ClientSize.Height - 58);
        using (Font f = new Font("Segoe UI Semibold", 13.5f, GraphicsUnit.Pixel)) TextRenderer.DrawText(g, Path.GetFileName(path.TrimEnd('\\')), f, new Rectangle(16, 0, ClientSize.Width - 32, 46), look.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (pic == null) return; double k = Math.Min(1, Math.Min(r.Width / (double)pic.Width, r.Height / (double)pic.Height)); int w = (int)(pic.Width * k), h = (int)(pic.Height * k); g.DrawImage(pic, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
    }
    protected override void Dispose(bool d) { if (d && pic != null) { pic.Dispose(); pic = null; } base.Dispose(d); }
}

static class App
{
    public const string Recents = "::{4564B25E-30CD-4787-82BA-39E73A750B14}"; static Control ui; static readonly HashSet<string> logged = new HashSet<string>();
    public static void Log(Exception e) { lock (logged) if (logged.Count < 20 && logged.Add(e.Message)) try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "files-errors.txt"), DateTime.Now + " " + e + "\r\n"); } catch { } }
    public static void Trace(string s) { if (Environment.GetEnvironmentVariable("FILES_TRACE") != null) File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trace.txt"), DateTime.Now.ToString("ss.fff ") + s + "\r\n"); }
    public static void Open(string path) { Open(path, null); }
    static void Open(string path, string pick) { new Window_(path == "" ? Recents : path) { Show_ = pick }.Show(); }
    [STAThread]
    static void Main(string[] args)
    {
        bool warm = args.Length == 1 && args[0] == "--warm";   // started early, quietly, so the first real folder opens at once
        string path = !warm && args.Length > 0 ? args[0].Trim('"') : "", pick = !warm && args.Length > 1 ? args[1].Trim('"') : null; bool first;
        using (Mutex m = new Mutex(true, "RamCleanerFiles" + Environment.GetEnvironmentVariable("FILES_PLAIN"), out first))
        {
            if (!first)   // one program, many windows
            {
                try { N.AllowSetForegroundWindow(-1); using (NamedPipeClientStream p = new NamedPipeClientStream(".", "RamCleanerFiles", PipeDirection.Out)) { p.Connect(1500); byte[] b = Encoding.UTF8.GetBytes(path + "|" + pick + "\n"); p.Write(b, 0, b.Length); } } catch (Exception e) { Log(e); }
                return;
            }
            N.SetProcessDPIAware(); N.SetCurrentProcessExplicitAppUserModelID("Microsoft.Windows.Explorer");
            if (Look.SystemDark) { N.SetPreferredAppMode(2); N.FlushMenuThemes(); }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Log(e.Exception); };
            ui = new Control(); IntPtr h = ui.Handle;
            Thread t = new Thread(Listen) { IsBackground = true }; t.Start(); if (!warm) Open(path, pick); Application.Run();
        }
    }
    static System.Windows.Forms.Timer rest;
    public static void Rest()
    {
        if (rest != null) rest.Dispose(); rest = new System.Windows.Forms.Timer { Interval = 180000 };
        rest.Tick += delegate { rest.Stop(); if (Application.OpenForms.Count == 0) Application.ExitThread(); }; rest.Start(); if (Application.OpenForms.Count == 0) { GC.Collect(); N.EmptyWorkingSet(Process.GetCurrentProcess().Handle); }
    }
    static void Listen()
    {
        while (true)
            try { using (NamedPipeServerStream s = new NamedPipeServerStream("RamCleanerFiles", PipeDirection.In, 1)) { s.WaitForConnection(); using (StreamReader r = new StreamReader(s, Encoding.UTF8)) { string p = r.ReadLine() ?? ""; string[] a = p.Split('|'); ui.BeginInvoke(new Action(delegate { Open(a[0], a.Length > 1 && a[1] != "" ? a[1] : null); })); } } }
            catch (Exception e) { Log(e); Thread.Sleep(300); }
    }
}
