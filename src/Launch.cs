// Launchpad: every app on one sheet of glass, with search. Built once in the background, so it opens at once.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.UI.Composition;
using D = System.Drawing;

class Launchpad
{
    class Cell { public App App; public ContainerVisual Box; public SpriteVisual Icon; public bool On, Low; public int X, Y; }
    class Act { public D.Rectangle R; public Label L, G; public string Text, Glyph; public Action Do; public bool Ask; }
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(IntPtr h, string name, IntPtr v);
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    int Cols = 7, Rows = 5; static readonly Regex Extras = new Regex(@"uninstall|read ?me|\bhelp\b|\bmanual\b|documentation|website|web site|release notes|licen[sc]e|\bfaq\b|on the web|what's new", RegexOptions.IgnoreCase);
    static readonly Regex Papers = new Regex(@"\.(txt|html?|pdf|url|chm|rtf|ini|md|log|xml)$", RegexOptions.IgnoreCase);
    // Tools few people open: found by searching, not shown on the pages.
    static readonly Regex Rare = new Regex(@"\.msc$|odbc|iscsi|defragment|component services|computer management|event viewer|registry editor|resource monitor|performance monitor|system configuration|system information|memory diagnostic|recovery drive|command prompt for|native tools|developer (command|powershell)|\(x86\)|\bISE\b|print management|character map|steps recorder|fax and scan|math input|local security|task scheduler|disk clean|dev-cpp|administrative|windows tools|debuggable|global flags|skinned|kernel", RegexOptions.IgnoreCase);
    readonly IntPtr hwnd; readonly ICompositionTarget target; readonly ContainerVisual root, grid, pages, dots; readonly SpriteVisual back, tint, pill, mark; readonly ImplicitAnimationCollection glide;
    readonly Label find = new Label(14, false, false), lens = new Label(14, false, true), none = new Label(16, false, false); readonly List<Cell> cells = new List<Cell>(); List<Cell> seen = new List<Cell>(); readonly List<Act> acts = new List<Act>();
    string typed = ""; int page, hover = -1, pick = -1, press = -1, hotAct = -1, sure = -1, cw, ch, gx, gy, wheel, hideId; D.Rectangle screen; public bool Shown; DateTime opened, loaded; volatile bool loading;
    public Action<App> Go; readonly Action raise;

    public Launchpad(Action raise)
    {
        this.raise = raise; Compositor c = Gfx.C; hwnd = Host.Create("Launchpad", 0x00200000 | 0x80 | 0x8, On); SetProp(hwnd, "NonRudeHWND", new IntPtr(1));   // not a full-screen app, so Windows keeps showing notifications
        int on = 1; Sys.DwmSetWindowAttribute(hwnd, 3, ref on, 4); root = Gfx.Root(hwnd, out target); root.Opacity = 0;
        back = c.CreateSpriteVisual(); tint = c.CreateSpriteVisual(); tint.Brush = c.CreateColorBrush(Windows.UI.Color.FromArgb(118, 14, 16, 28));
        grid = c.CreateContainerVisual(); pages = c.CreateContainerVisual(); dots = c.CreateContainerVisual(); int g = Gfx.Px(112); mark = Gfx.Sprite(Gfx.Brush(Art.Fill(g, g, Gfx.Px(44), D.Color.FromArgb(58, 255, 255, 255))), 0, 0, g, g); mark.Opacity = 0;
        int pw = Gfx.Px(270), ph = Gfx.Px(36); pill = Gfx.Sprite(Gfx.Brush(Art.Fill(pw, ph, Gfx.Px(24), D.Color.FromArgb(56, 255, 255, 255))), 0, 0, pw, ph);
        foreach (Visual v in new Visual[] { back, tint, grid, pill, lens.V, find.V, none.V, dots }) root.Children.InsertAtTop(v); grid.Children.InsertAtTop(pages); pages.Children.InsertAtBottom(mark);
        glide = c.CreateImplicitAnimationCollection(); Vector3KeyFrameAnimation a = c.CreateVector3KeyFrameAnimation(); a.Target = "Offset"; a.InsertExpressionKeyFrame(1, "this.FinalValue"); a.Duration = TimeSpan.FromMilliseconds(230); glide["Offset"] = a;
        Add("\uE72E", "Lock", false, delegate { LockWorkStation(); }); Add("\uE708", "Sleep", false, delegate { ThreadPool.QueueUserWorkItem(delegate { SetSuspendState(false, false, false); }); }); Add("\uE777", "Restart", true, delegate { Power("/r"); }); Add("\uE7E8", "Shut Down", true, delegate { Power("/s"); });
    }
    public static void Lock() { LockWorkStation(); }
    public static void Sleep() { ThreadPool.QueueUserWorkItem(delegate { SetSuspendState(false, false, false); }); }
    public static void Power(string how) { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), how + " /t 0") { UseShellExecute = false, CreateNoWindow = true }); }
    void Add(string glyph, string text, bool ask, Action a) { Act x = new Act { Glyph = glyph, Text = text, Ask = ask, Do = a, L = new Label(12, false, false), G = new Label(14, false, true) }; acts.Add(x); root.Children.InsertAtTop(x.L.V); root.Children.InsertAtTop(x.G.V); }

    // ---- the list of apps ----
    public void Load()
    {
        if (loading) return; loading = true; loaded = DateTime.Now; HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (Cell c in cells) have.Add(c.App.Id);
        Thread t = new Thread(delegate()
        {
            HashSet<string> now = new HashSet<string>(StringComparer.OrdinalIgnoreCase), names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); List<App> fresh = new List<App>();
            try
            {
                object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")), folder = Get(shell, "NameSpace", BindingFlags.InvokeMethod, "shell:AppsFolder");
                foreach (object i in (System.Collections.IEnumerable)Get(folder, "Items", BindingFlags.InvokeMethod))
                {
                    string n = (string)Get(i, "Name", BindingFlags.GetProperty), id = (string)Get(i, "Path", BindingFlags.GetProperty); Marshal.ReleaseComObject(i);
                    if (string.IsNullOrEmpty(n) || string.IsNullOrEmpty(id) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase) || Extras.IsMatch(n) || Papers.IsMatch(id) || Papers.IsMatch(n) || !names.Add(n)) continue;
                    now.Add(id); if (!have.Contains(id)) fresh.Add(new App { Id = id, Name = n });
                }
                fresh.Sort(delegate(App p, App q) { return string.Compare(p.Name, q.Name, StringComparison.CurrentCultureIgnoreCase); });
                foreach (App x in fresh) { App a = x; D.Bitmap icon; try { icon = Icon(a); } catch (Exception e) { Program.Log(e); continue; } Loop.Post(delegate { Put(a, icon); }); Thread.Sleep(have.Count == 0 && !Lite.On ? 6 : 1); }
            }
            catch (Exception e) { Program.Log(e); }
            Loop.Post(delegate
            {
                loading = false; if (now.Count > 0) foreach (Cell c in cells.FindAll(delegate(Cell x) { return !now.Contains(x.App.Id); })) { cells.Remove(c); pages.Children.Remove(c.Box); }
                cells.Sort(delegate(Cell a, Cell b) { return string.Compare(a.App.Name, b.App.Name, StringComparison.CurrentCultureIgnoreCase); }); if (Shown) Arrange(false); Fly.Calm();
            });
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    // Finished icons are kept in a small folder, because drawing them is the slowest part. Drawn again after a month.
    static readonly string Shelf = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icons");
    static D.Bitmap Icon(App a) { return Kept(a.Id, delegate { return Art.AppIcon(a.Id, null, a.Name); }); }
    public static D.Bitmap Kept(string key, Func<D.Bitmap> make)
    {
        ulong n = 14695981039346656037UL; foreach (char c in key.ToLowerInvariant()) n = unchecked((n ^ c) * 1099511628211UL); string f = Path.Combine(Shelf, n.ToString("x16") + ".png");
        try { if (File.Exists(f) && (DateTime.Now - File.GetLastWriteTime(f)).TotalDays < 30) using (MemoryStream m = new MemoryStream(File.ReadAllBytes(f))) using (D.Bitmap b = new D.Bitmap(m)) return b.Clone(new D.Rectangle(0, 0, b.Width, b.Height), D.Imaging.PixelFormat.Format32bppPArgb); } catch { }
        D.Bitmap i = make(); try { Directory.CreateDirectory(Shelf); i.Save(f, D.Imaging.ImageFormat.Png); } catch { } return i;
    }
    static object Get(object o, string name, BindingFlags f, params object[] a) { return o.GetType().InvokeMember(name, f, null, o, a); }
    void Put(App a, D.Bitmap icon)
    {
        int z = Gfx.Px(84); Cell c = new Cell { App = a, Low = Rare.IsMatch(a.Name) || Rare.IsMatch(a.Id), Box = Gfx.C.CreateContainerVisual(), Icon = Gfx.Sprite(Gfx.Brush(icon), 0, 0, z, z) }; c.Icon.CenterPoint = new Vector3(z / 2f, z / 2f, 0); c.Box.Size = new Vector2(z, z); c.Box.Children.InsertAtTop(c.Icon); c.Box.Opacity = 0;
        Label l = new Label(12.5, false, false); l.Set(a.Name, D.Color.FromArgb(240, 255, 255, 255), Gfx.Px(150)).At(z / 2.0, z + Gfx.Px(13)); c.Box.Children.InsertAtTop(l.V); pages.Children.InsertAtTop(c.Box); cells.Add(c); if (Shown) Arrange(false);
    }

    // ---- on screen ----
    public void Toggle(D.Rectangle s) { if (Shown) Close(); else Open(s); }
    void Open(D.Rectangle s)
    {
        if ((DateTime.Now - loaded).TotalMinutes > 3) Load(); Shown = true; hideId++; opened = DateTime.Now; typed = ""; page = 0; hover = pick = press = hotAct = sure = -1; mark.Opacity = 0;
        if (s != screen)
        {
            screen = s; Vector2 all = new Vector2(s.Width, s.Height); root.Size = back.Size = tint.Size = grid.Size = all; grid.CenterPoint = new Vector3(s.Width / 2f, s.Height / 2f, 0); Sys.SetWindowPos(hwnd, new IntPtr(-1), s.X, s.Y, s.Width, s.Height, 0x10);
            int top = Gfx.Px(142), bottom = Gfx.Px(132); Cols = Math.Max(3, Math.Min(7, (s.Width - Gfx.Px(80)) / Gfx.Px(150))); Rows = Math.Max(1, Math.Min(5, (s.Height - top - bottom) / Gfx.Px(122)));   // as many as fit
            cw = Math.Min(Gfx.Px(190), (s.Width - Gfx.Px(80)) / Cols); ch = Math.Min(Gfx.Px(170), (s.Height - top - bottom) / Rows); gx = (s.Width - cw * Cols) / 2; gy = top + (s.Height - top - bottom - ch * Rows) / 2;
            pill.Offset = new Vector3((s.Width - pill.Size.X) / 2, Gfx.Px(66), 0); lens.Set("\uE721", D.Color.FromArgb(200, 255, 255, 255), 0).At(pill.Offset.X + Gfx.Px(20), Gfx.Px(84)); int x = Gfx.Px(28); foreach (Act a in acts) { int w = Gfx.Px(a.Ask ? 112 : 84); a.R = new D.Rectangle(x, Gfx.Px(66), w, Gfx.Px(36)); x += w + Gfx.Px(4); }
        }
        back.Brush = Pic.Snap(s).Get(); foreach (Act a in acts) Draw(a, false); Typing(); foreach (Cell c in cells) c.Box.ImplicitAnimations = null; Arrange(true); foreach (Cell c in cells) c.Box.ImplicitAnimations = glide;
        Sys.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13); Sys.ShowWindow(hwnd, 5); WinKey.Nudge(); Sys.SetForegroundWindow(hwnd); raise();
        Gfx.To(root, "Opacity", 1, 170); Zoom(1.12f, 1, 260);
    }
    void Zoom(float a, float b, int ms) { Vector3KeyFrameAnimation k = Gfx.C.CreateVector3KeyFrameAnimation(); k.InsertKeyFrame(0, new Vector3(a, a, 1)); k.InsertKeyFrame(1, new Vector3(b, b, 1), Gfx.C.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.9f), new Vector2(0.3f, 1))); k.Duration = TimeSpan.FromMilliseconds(ms); grid.StartAnimation("Scale", k); }
    public void Close() { if (!Shown) return; Shown = false; int id = ++hideId; Gfx.To(root, "Opacity", 0, 150); Zoom(1, 1.08f, 170); Loop.After(165, delegate { if (id == hideId) Sys.ShowWindow(hwnd, 0); }); }
    // Puts the matching apps in rows, best matches first.
    void Arrange(bool first)
    {
        string q = typed.Trim(); seen = new List<Cell>(); List<Cell> second = new List<Cell>();
        foreach (Cell c in cells) { int at = q == "" ? 0 : c.App.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase); if (at < 0 || (q == "" && c.Low)) continue; if (at == 0 || c.App.Name[at - 1] == ' ') seen.Add(c); else second.Add(c); } seen.AddRange(second);
        HashSet<Cell> keep = new HashSet<Cell>(seen); foreach (Cell c in cells) { bool on = keep.Contains(c); if (c.On && !on) Gfx.To(c.Box, "Opacity", 0, 120); }
        int z = Gfx.Px(84);
        for (int i = 0; i < seen.Count; i++)
        {
            Cell c = seen[i]; int p = i / (Cols * Rows), k = i % (Cols * Rows); c.X = p * screen.Width + gx + (k % Cols) * cw + (cw - z) / 2; c.Y = gy + (k / Cols) * ch + (ch - z - Gfx.Px(26)) / 2; Vector3 o = new Vector3(c.X, c.Y, 0);
            if (!c.On) { c.Box.ImplicitAnimations = null; c.Box.Offset = o; c.Box.ImplicitAnimations = glide; if (first) c.Box.Opacity = 1; else Gfx.To(c.Box, "Opacity", 1, 160); } else if (c.Box.Offset != o) c.Box.Offset = o;
        }
        foreach (Cell c in cells) c.On = keep.Contains(c); none.Set(seen.Count == 0 && !loading ? "No apps found" : " ", D.Color.FromArgb(200, 255, 255, 255), 0).At(screen.Width / 2.0, screen.Height / 2.0);
        Pick(q != "" && seen.Count > 0 ? 0 : -1); Turn(first ? 0 : Math.Min(page, Count - 1), first);
    }
    int Count { get { return Math.Max(1, (seen.Count + Cols * Rows - 1) / (Cols * Rows)); } }
    void Turn(int p, bool now)
    {
        p = Math.Max(0, Math.Min(Count - 1, p)); page = p; float x = -p * screen.Width; if (now) { pages.StopAnimation("Offset.X"); pages.Offset = new Vector3(x, 0, 0); } else Gfx.To(pages, "Offset.X", x, 330);
        dots.Children.RemoveAll(); if (Count < 2) return; int d = Gfx.Px(7), gap = Gfx.Px(18); float left = screen.Width / 2f - (Count - 1) * gap / 2f; for (int i = 0; i < Count; i++) { SpriteVisual v = Gfx.Sprite(Gfx.Brush(Art.Fill(d * 2, d * 2, d * 2, D.Color.White)), left + i * gap - d / 2f, screen.Height - Gfx.Px(112), d, d); v.Opacity = i == p ? 1 : 0.35f; dots.Children.InsertAtTop(v); }
    }
    void Pick(int i)
    {
        pick = i; if (i < 0) { Gfx.To(mark, "Opacity", 0, 100); return; } int z = Gfx.Px(84), g = Gfx.Px(112); mark.Offset = new Vector3(seen[i].X + (z - g) / 2, seen[i].Y + (z - g) / 2 + Gfx.Px(6), 0); Gfx.To(mark, "Opacity", 1, 100); if (i / (Cols * Rows) != page) Turn(i / (Cols * Rows), false);
    }
    void Typing() { float x = pill.Offset.X + Gfx.Px(38); find.Set(typed == "" ? "Search" : typed + "\u2502", D.Color.FromArgb(typed == "" ? 150 : 250, 255, 255, 255), Gfx.Px(220)).Left(x, Gfx.Px(84)); }
    void Draw(Act a, bool hot) { int i = acts.IndexOf(a); D.Color c = sure == i ? D.Color.FromArgb(255, 255, 150, 130) : D.Color.FromArgb(hot ? 255 : 175, 255, 255, 255); a.G.Set(a.Glyph, c, 0).At(a.R.X + Gfx.Px(16), a.R.Y + a.R.Height / 2.0); a.L.Set(sure == i ? "Click again" : a.Text, c, 0).Left(a.R.X + Gfx.Px(30), a.R.Y + a.R.Height / 2.0); }
    int At(int x, int y)
    {
        x -= gx; y -= gy; if (x < 0 || y < 0 || x >= cw * Cols || y >= ch * Rows) return -1; int i = page * Cols * Rows + y / ch * Cols + x / cw; if (i >= seen.Count) return -1; int dx = x % cw - cw / 2, z = Gfx.Px(66); return Math.Abs(dx) <= z ? i : -1;
    }
    void Run(int i) { if (i < 0 || i >= seen.Count) return; App a = seen[i].App; Gfx.Spring(seen[i].Icon, 1.25f); Cell c = seen[i]; Loop.After(260, delegate { Gfx.Spring(c.Icon, 1); }); Close(); Go(a); }
    bool On(uint m, IntPtr w, IntPtr l, out IntPtr r)
    {
        r = IntPtr.Zero; int x = (short)((long)l & 0xFFFF), y = (short)(((long)l >> 16) & 0xFFFF);
        switch (m)
        {
            case 0x06: if (((long)w & 0xFFFF) == 0 && Shown && (DateTime.Now - opened).TotalMilliseconds > 250) Close(); return false;
            case 0x14: r = new IntPtr(1); return true;
            case 0x200:
                int i = At(x, y), k = acts.FindIndex(delegate(Act a) { return a.R.Contains(x, y); });
                if (i != hover) { if (hover >= 0 && hover < seen.Count) Gfx.Spring(seen[hover].Icon, 1); hover = i; if (i >= 0) Gfx.Spring(seen[i].Icon, 1.1f); }
                if (k != hotAct) { int was = hotAct; hotAct = k; if (sure >= 0 && sure != k) { int s = sure; sure = -1; Draw(acts[s], false); } if (was >= 0) Draw(acts[was], false); if (k >= 0) Draw(acts[k], true); } return true;
            case 0x201: press = At(x, y); if (press >= 0) Gfx.Spring(seen[press].Icon, 0.9f); return true;
            case 0x202:
                int u = At(x, y), p = press; press = -1; if (p >= 0 && p < seen.Count) Gfx.Spring(seen[p].Icon, 1); int q = acts.FindIndex(delegate(Act a) { return a.R.Contains(x, y); });
                if (q >= 0) { if (acts[q].Ask && sure != q) { sure = q; Draw(acts[q], true); } else { Close(); acts[q].Do(); } } else if (u >= 0 && u == p) Run(u); else if (u < 0 && p < 0 && !(y > Gfx.Px(60) && y < Gfx.Px(108) && Math.Abs(x - screen.Width / 2) < Gfx.Px(140))) Close(); return true;
            case 0x20A: wheel += (short)(((long)w >> 16) & 0xFFFF); if (Math.Abs(wheel) >= 100) { Turn(page + (wheel < 0 ? 1 : -1), false); wheel = 0; hover = -1; } return true;
            case 0x100: return Key((int)w);
            case 0x102: char c = (char)(int)w; if (c == 8) { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); } else if (c >= 32 && typed.Length < 40) typed += c; else return true; Typing(); page = 0; Arrange(false); return true;
        }
        return false;
    }
    bool Key(int k)
    {
        int n = Cols * Rows; if (k == 27) { if (typed != "") { typed = ""; Typing(); Arrange(false); } else Close(); return true; } if (k == 13) { Run(pick >= 0 ? pick : typed != "" ? 0 : -1); return true; }
        if (k == 0x22 || k == 0x21) { Turn(page + (k == 0x22 ? 1 : -1), false); return true; } int d = k == 0x27 ? 1 : k == 0x25 ? -1 : k == 0x28 ? Cols : k == 0x26 ? -Cols : 0; if (d == 0) return false;
        int t = pick < 0 ? page * n : pick + d; if (t >= 0 && t < seen.Count) Pick(t); return true;
    }
}

// The Windows key on its own opens Launchpad; together with other keys it works as always. Looks at nothing but that key,
// and stores nothing. Runs on its own thread, so typing is never held up.
static class WinKey
{
    delegate IntPtr Proc(int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc f, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    static readonly IntPtr Mine = new IntPtr(0x52434C50); static readonly string OffFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "winkey-off.txt"); static Proc keep; static bool alone, held; static uint thread; static Action open;
    public static bool On { get { return thread != 0; } set { try { if (value) File.Delete(OffFile); else File.WriteAllText(OffFile, "off"); } catch { } if (value) Begin(); else End(); } }
    public static void Start(Action a) { open = a; if (!File.Exists(OffFile)) Begin(); }
    static void Begin()
    {
        if (thread != 0) return; ManualResetEvent up = new ManualResetEvent(false);
        Thread t = new Thread(delegate() { thread = GetCurrentThreadId(); keep = Seen; IntPtr h = SetWindowsHookEx(13, keep, IntPtr.Zero, 0); up.Set(); Sys.MSG m; while (Sys.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { } UnhookWindowsHookEx(h); }) { IsBackground = true, Priority = ThreadPriority.Highest }; t.Start(); up.WaitOne(1000);
    }
    public static void End() { if (thread == 0) return; PostThreadMessage(thread, 0x12, IntPtr.Zero, IntPtr.Zero); thread = 0; }
    // For the dock itself: the real Windows Start menu.
    public static void Real() { Sys.keybd_event(0x5B, 0, 0, Mine); Sys.keybd_event(0x5B, 0, 2, Mine); }
    // A key that means nothing to any app. Windows lets the program that sent the last key come to the front.
    public static void Nudge() { Sys.keybd_event(0xE8, 0, 0, Mine); Sys.keybd_event(0xE8, 0, 2, Mine); }
    static IntPtr Seen(int n, IntPtr w, IntPtr l)
    {
        if (n == 0 && Marshal.ReadIntPtr(l, 16) != Mine)
        {
            int k = Marshal.ReadInt32(l); bool down = (int)w == 0x100 || (int)w == 0x104;
            if (k == 0x5B || k == 0x5C)
            {
                if (down) { if (!held) { held = true; alone = true; } }
                else { held = false; if (alone) { alone = false; Sys.keybd_event(0xE8, 0, 0, Mine); Sys.keybd_event(0xE8, 0, 2, Mine); Sys.keybd_event((byte)k, 0, 3, Mine); Loop.Post(open); return new IntPtr(1); } }
            }
            else if (down) alone = false;
        }
        return CallNextHookEx(IntPtr.Zero, n, w, l);
    }
}
