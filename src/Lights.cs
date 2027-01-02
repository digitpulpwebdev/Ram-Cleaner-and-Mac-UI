// Mac window buttons for every app: red, yellow and green at the left, with the Windows buttons at the right covered.
// Nothing is changed inside the apps; these are small sheets that follow their windows and vanish with the dock.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using D = System.Drawing;
using System.Drawing.Drawing2D;

// A plain picture on screen. Takes no memory to speak of and never takes focus.
class Sheet_
{
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Sys.POINT at, ref Sys.POINT size, IntPtr src, ref Sys.POINT from, uint key, ref int blend, uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    public readonly IntPtr Hwnd; public int X, Y, W, H; public bool Shown; public string Key = "";
    public Sheet_(bool mouse, Handler f) { Hwnd = Host.Create("RAM Cleaner", 0x00080000 | 0x80 | 0x08000000 | (mouse ? 0 : 0x20), f); }
    public void Paint(int w, int h, Action<D.Graphics> draw)
    {
        using (D.Bitmap b = new D.Bitmap(w, h, D.Imaging.PixelFormat.Format32bppPArgb))
        {
            using (D.Graphics g = D.Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = D.Text.TextRenderingHint.AntiAliasGridFit; draw(g); }
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero), bmp = b.GetHbitmap(D.Color.FromArgb(0)), old = SelectObject(dc, bmp);
            Sys.POINT at = new Sys.POINT { X = X, Y = Y }, size = new Sys.POINT { X = w, Y = h }, zero = new Sys.POINT(); int blend = 0x01FF0000;
            UpdateLayeredWindow(Hwnd, IntPtr.Zero, ref at, ref size, dc, ref zero, 0, ref blend, 2); SelectObject(dc, old); Sys.DeleteObject(bmp); DeleteDC(dc);
        }
        W = w; H = h;
    }
    public void MoveTo(int x, int y) { if (x == X && y == Y) return; X = x; Y = y; Sys.SetWindowPos(Hwnd, IntPtr.Zero, x, y, 0, 0, 0x4015); }
    public void Show(bool on) { if (on == Shown) return; Shown = on; Sys.ShowWindow(Hwnd, on ? 8 : 0); }
    public void Close() { Host.Destroy(Hwnd); }
}

class Lights
{
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Sys.POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    static readonly string OffFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mac-buttons-off.txt"); static volatile bool on = !File.Exists(OffFile);
    public static bool On { get { return on; } set { on = value; try { if (value) File.Delete(OffFile); else File.WriteAllText(OffFile, "off"); } catch { } } }
    public static int Bar { get { return Gfx.Px(28); } }   // the menu bar

    // What an app's title strip looks like. Free: nothing but the title at the left, so the buttons can sit inside it.
    public class Shape { public int W; public bool Zoomed, Ok, Free; public int Right, High, Cap, Tries; public DateTime At; }
    public class Info { public IntPtr Hwnd; public string Title; public D.Rectangle Rect; public bool Zoomed, Min, Max; public Shape S; public int[] Col; }
    class Deck { public Info I; public Sheet_ Back, Dots, Patch; public char Kind; public bool Hover; public IntPtr Hook; public D.Rectangle Seen, Screen; public int Press = -1; bool track; public bool Track { get { return track; } set { track = value; } } }

    // ---- background thread: looks at the windows ----
    readonly Dictionary<IntPtr, Shape> shapes = new Dictionary<IntPtr, Shape>(); readonly Dictionary<IntPtr, int[]> cols = new Dictionary<IntPtr, int[]>();
    static bool lost;   // the app was too busy to answer
    static int Hit(IntPtr h, int x, int y) { IntPtr r; if (lost) return -1; if (SendMessageTimeout(h, 0x84, IntPtr.Zero, new IntPtr((y << 16) | (x & 0xFFFF)), 2, 60, out r) != IntPtr.Zero) return (int)r; lost = true; return -1; }
    public bool Soon;   // a window was not ready yet: look again shortly
    static bool Btn(int q) { return q == 20 || q == 9 || q == 8 || q == 21; }
    static Shape Measure(IntPtr h, D.Rectangle v, bool zoomed)
    {
        lost = false; Shape s = new Shape { W = v.Width, Zoomed = zoomed, At = DateTime.Now }; DateTime start = DateTime.Now; int y = v.Top + 12, x = v.Right - 14, q = Hit(h, x, y);
        if (q != 20 || v.Width < 200) return s;
        for (int i = x - 4, miss = 0; i > v.Right - 260 && miss < 4 && !lost; i -= 4) if (Btn(Hit(h, i, y))) { x = i; miss = 0; } else miss++;   // some apps leave gaps between the buttons
        for (int i = 0; i < 6 && Btn(Hit(h, x - 1, y)); i++) x--;
        s.Right = v.Right - x; Sys.RECT n, o;   // plain title bars draw their buttons wider than they report
        if (Sys.DwmGetWindowRect(h, 5, out n, 16) == 0 && n.R > n.L && Sys.GetWindowRect(h, out o)) { int k = v.Right - (o.L + n.L); if (k > s.Right && k < Gfx.Px(200)) s.Right = k; }
        int b = 12; while (b < 60 && Hit(h, v.Right - 20, v.Top + b + 2) == 20) b += 2; s.High = b + 2;
        // Finer steps found a real one-off (the Microsoft Store's search box), but each step is a cross-process
        // SendMessageTimeout that can cost up to its own timeout against a busy window; measured on a real PC, a
        // slow window could make one Measure() run for seconds. Back to the wider, cheaper step.
        s.Free = true; for (int i = 12; i < v.Width - s.Right - 4 && !lost; i += 24) { q = Hit(h, v.Left + i, y); if (q != 2 && q != 3) { s.Free = false; break; } if ((DateTime.Now - start).TotalMilliseconds > 150) { s.Free = false; break; } }   // a slow window stops this early rather than running away with the main thread's time
        int c = 12; while (c < 50 && Hit(h, v.Left + v.Width / 2, v.Top + c + 2) == 2) c += 2; s.Cap = Math.Max(c + 1, s.High); s.Ok = !lost && Visible(h) == v; return s;
    }
    static D.Rectangle Visible(IntPtr h) { Sys.RECT r; if (Sys.DwmGetWindowRect(h, 9, out r, 16) != 0) Sys.GetWindowRect(h, out r); return D.Rectangle.FromLTRB(r.L, r.T, r.R, r.B); }
    // One column of pixels just left of the Windows buttons: the colour the title strip has right now.
    static int[] Column(IntPtr h, D.Rectangle v, Shape s)
    {
        Sys.POINT p = new Sys.POINT { X = v.Right - s.Right - 2, Y = v.Top + s.High / 2 }; if (GetAncestor(WindowFromPoint(p), 2) != h) return null;
        using (D.Bitmap b = new D.Bitmap(1, s.Cap)) { using (D.Graphics g = D.Graphics.FromImage(b)) g.CopyFromScreen(p.X, v.Top, 0, 0, b.Size); int[] c = new int[s.Cap]; for (int i = 0; i < c.Length; i++) c[i] = b.GetPixel(0, i).ToArgb(); c[0] = c[1]; return c; }
    }
    // Looking at the screen makes the graphics chip wait, so a strip is read again only when its colour may have changed.
    class Seen { public string What; public DateTime At; public int Left; } readonly Dictionary<IntPtr, Seen> seen = new Dictionary<IntPtr, Seen>();
    bool Stale(Win w, D.Rectangle v, IntPtr front)
    {
        string k = w.Title + "|" + (w.Hwnd == front) + v.Size + w.Zoomed; Seen s; if (Call.Meeting && cols.ContainsKey(w.Hwnd) && seen.TryGetValue(w.Hwnd, out s) && s.What == k) return false; DateTime n = DateTime.Now; if (!seen.TryGetValue(w.Hwnd, out s)) seen[w.Hwnd] = s = new Seen(); if (s.What != k) { s.What = k; s.Left = 2; }
        if (s.Left > 0) s.Left--; else if (cols.ContainsKey(w.Hwnd) && (n - s.At).TotalSeconds < (Call.On ? 300 : 60)) return false; s.At = n; return true;
    }
    public List<Info> Read(List<Win> windows, IntPtr front)
    {
        List<Info> l = new List<Info>(); Soon = false; if (!on) return l; List<D.Rectangle> above = new List<D.Rectangle>(); HashSet<IntPtr> open = new HashSet<IntPtr>();
        foreach (Win w in windows)
        {
            open.Add(w.Hwnd); if (w.Minimized || Sys.Admin(w.Hwnd)) continue; D.Rectangle v = Visible(w.Hwnd);
            if (above.Exists(delegate(D.Rectangle a) { return a.Contains(v); })) continue; if (w.Zoomed) above.Add(v);
            Shape s; if (!shapes.TryGetValue(w.Hwnd, out s) || s.W != v.Width || s.Zoomed != w.Zoomed || (DateTime.Now - s.At).TotalSeconds > (s.Ok ? 300 : s.Tries < 8 ? 0.15 : 60)) { if (IsHungAppWindow(w.Hwnd)) continue; int n = s != null && !s.Ok && s.W == v.Width && s.Zoomed == w.Zoomed ? s.Tries + 1 : 0; shapes[w.Hwnd] = s = Measure(w.Hwnd, v, w.Zoomed); s.Tries = n; }
            if (!s.Ok) { if (s.Tries < 8) Soon = true; continue; } int[] c = Stale(w, v, front) ? Column(w.Hwnd, v, s) : null; if (c != null) cols[w.Hwnd] = c; else if (!cols.TryGetValue(w.Hwnd, out c) || c.Length != s.Cap) continue;
            long st = (long)Sys.GetLong(w.Hwnd, -16); l.Add(new Info { Hwnd = w.Hwnd, Title = w.Title, Rect = v, Zoomed = w.Zoomed, Min = (st & 0x20000) != 0, Max = (st & 0x10000) != 0, S = s, Col = c });
        }
        foreach (IntPtr h in new List<IntPtr>(shapes.Keys)) if (!open.Contains(h)) { shapes.Remove(h); cols.Remove(h); seen.Remove(h); }
        return l;
    }

    // ---- main thread: shows the buttons ----
    readonly Dictionary<IntPtr, Deck> decks = new Dictionary<IntPtr, Deck>(); public Action<IntPtr> Minimise; public Action Wake; Sys.WinEvent keep, front; IntPtr frontHook;
    public void Apply(List<Info> l, List<D.Rectangle> screens, List<D.Rectangle> full)
    {
        if (keep == null) { keep = Moved; front = delegate(IntPtr k, uint e, IntPtr h, int o, int c, uint t, uint time) { Deck d; if (decks.TryGetValue(h, out d)) Order(d); }; frontHook = Sys.SetWinEventHook(3, 3, IntPtr.Zero, front, 0, 0, 0); }
        HashSet<IntPtr> now = new HashSet<IntPtr>(); l.Reverse();   // back to front
        foreach (Info i in l)
        {
            if (Fly.Flying(i.Hwnd) || Sys.IsIconic(i.Hwnd)) continue; D.Rectangle s = screens[0]; int best = -1;
            foreach (D.Rectangle x in screens) { D.Rectangle c = D.Rectangle.Intersect(x, i.Rect); if (c.Width * c.Height > best) { best = c.Width * c.Height; s = x; } }
            if (full.Contains(s)) continue; char kind = i.S.Free ? 'F' : i.Zoomed ? 'Z' : 'T'; if (kind == 'T' && i.Rect.Top - Gfx.Px(26) < s.Top + Bar) { MakeRoom(i, s); continue; }
            moved.Remove(i.Hwnd); Deck d; now.Add(i.Hwnd);
            if (decks.TryGetValue(i.Hwnd, out d) && d.Kind != kind) { Remove(d); d = null; }
            if (d == null)
            {
                d = new Deck { Kind = kind }; Deck me = d; if (kind == 'F') d.Back = new Sheet_(false, null);
                d.Patch = new Sheet_(true, Still); if (kind != 'Z') d.Dots = new Sheet_(true, delegate(uint m, IntPtr w, IntPtr p, out IntPtr r) { return Mouse(me, m, p, out r); });
                uint pid, tid = Sys.GetWindowThreadProcessId(i.Hwnd, out pid); d.Hook = Sys.SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, keep, pid, tid, 0); decks[i.Hwnd] = d;
            }
            d.I = i; d.Screen = s; Place(d, Visible(i.Hwnd)); foreach (Sheet_ x in Parts(d)) x.Show(true); Order(d);
        }
        foreach (Deck d in new List<Deck>(decks.Values)) if (!now.Contains(d.I.Hwnd)) Remove(d);
    }
    // A window made smaller often lands right under the menu bar, with no room for its buttons above it. Move it down a little, once the mouse lets go.
    class Tried { public D.Rectangle Rect; public DateTime At; public int Tries; }
    readonly Dictionary<IntPtr, Tried> moved = new Dictionary<IntPtr, Tried>(); bool waiting;
    void MakeRoom(Info i, D.Rectangle screen)
    {
        if ((Sys.GetAsyncKeyState(1) & 0x8000) != 0) { if (!waiting) { waiting = true; Loop.After(250, delegate { waiting = false; Wake(); }); } return; }
        // A snapped window can take a moment to actually move (the position change is posted, not immediate), so one
        // quiet try is not enough to call it stuck; but an app that truly will not move must stop being nudged every
        // few seconds forever, or moving it becomes its own small stutter every time.
        Tried was; if (moved.TryGetValue(i.Hwnd, out was) && was.Rect == i.Rect) { if (was.Tries >= 6 || (DateTime.Now - was.At).TotalSeconds < 4) return; was.At = DateTime.Now; was.Tries++; }
        else moved[i.Hwnd] = was = new Tried { Rect = i.Rect, At = DateTime.Now, Tries = 1 };
        Sys.RECT r; if (!Sys.GetWindowRect(i.Hwnd, out r)) return; int down = screen.Top + Bar + Gfx.Px(26) - i.Rect.Top, top = r.T + down, floor = screen.Bottom - Dock.Reserve, high = r.B - r.T;
        if (top + high > floor) high = Math.Max(Gfx.Px(240), floor - top);
        Sys.SetWindowPos(i.Hwnd, IntPtr.Zero, r.L, top, r.R - r.L, high, 0x4014); Loop.After(200, Wake);
    }
    static IEnumerable<Sheet_> Parts(Deck d) { if (d.Back != null) yield return d.Back; yield return d.Patch; if (d.Dots != null) yield return d.Dots; }
    static bool Still(uint m, IntPtr w, IntPtr l, out IntPtr r) { r = new IntPtr(3); return m == 0x21; }   // takes clicks, does nothing
    void Remove(Deck d) { Sys.UnhookWinEvent(d.Hook); foreach (Sheet_ s in Parts(d)) s.Close(); decks.Remove(d.I.Hwnd); }
    public void Drop(IntPtr h) { Deck d; if (decks.TryGetValue(h, out d)) Remove(d); }
    public void Clear() { foreach (Deck d in new List<Deck>(decks.Values)) Remove(d); }
    void Moved(IntPtr k, uint e, IntPtr h, int o, int c, uint t, uint time)
    {
        Deck d; if (o != 0 || !decks.TryGetValue(h, out d)) return; if (Sys.IsIconic(h)) { Remove(d); return; }
        D.Rectangle v = Visible(h); if (v == d.Seen) return; if (Sys.IsZoomed(h) != d.I.Zoomed) { Remove(d); Wake(); return; }
        if (v.Size != d.Seen.Size) Wake(); Place(d, v);
    }
    // Keeps the sheets directly above their window, below anything that lies over it.
    static void Order(Deck d)
    {
        int n = 0, all = d.Kind == 'F' ? 3 : d.Kind == 'T' ? 2 : 1; IntPtr p = d.I.Hwnd; while (true) { p = Sys.GetWindow(p, 3); if (p == d.Patch.Hwnd || (d.Dots != null && p == d.Dots.Hwnd) || (d.Back != null && p == d.Back.Hwnd)) n++; else break; }
        if (n == all) return; bool top = ((long)Sys.GetLong(d.I.Hwnd, -20) & 8) != 0; IntPtr after = top ? new IntPtr(-1) : p != IntPtr.Zero && ((long)Sys.GetLong(p, -20) & 8) == 0 ? p : IntPtr.Zero;
        foreach (Sheet_ s in Parts(d)) Sys.SetWindowPos(s.Hwnd, after, 0, 0, 0, 0, 0x4013);
    }
    static bool IsDark(int c) { D.Color x = D.Color.FromArgb(c); return x.R * 0.3 + x.G * 0.59 + x.B * 0.11 < 140; }
    static GraphicsPath Round(float x, float y, float w, float h, float left, float right)
    {
        GraphicsPath p = new GraphicsPath(); if (left > 0) p.AddArc(x, y, left * 2, left * 2, 180, 90); else p.AddLine(x, y, x, y);
        if (right > 0) p.AddArc(x + w - right * 2, y, right * 2, right * 2, 270, 90); else p.AddLine(x + w, y, x + w, y); p.AddLine(x + w, y + h, x, y + h); p.CloseFigure(); return p;
    }
    static void Fill(D.Graphics g, int[] col, int w, float left, float right)
    {
        using (D.Bitmap b = new D.Bitmap(1, col.Length)) { for (int i = 0; i < col.Length; i++) b.SetPixel(0, i, D.Color.FromArgb(col[i])); using (D.TextureBrush t = new D.TextureBrush(b, WrapMode.Tile)) using (GraphicsPath p = Round(0, 0, w, col.Length, left, right)) g.FillPath(t, p); }
    }
    static void Title(D.Graphics g, string s, int w, int h, int c, int side)
    {
        using (D.Font f = new D.Font("Segoe UI Semibold", Gfx.Px(12), D.GraphicsUnit.Pixel)) using (D.SolidBrush b = new D.SolidBrush(IsDark(c) ? D.Color.FromArgb(215, 255, 255, 255) : D.Color.FromArgb(200, 25, 27, 34)))
        using (D.StringFormat sf = new D.StringFormat(D.StringFormatFlags.NoWrap) { Alignment = D.StringAlignment.Center, LineAlignment = D.StringAlignment.Center, Trimming = D.StringTrimming.EllipsisCharacter }) if (w > side * 2 + 40) g.DrawString(s, f, b, new D.RectangleF(side, 0, w - side * 2, h), sf);
    }
    void Place(Deck d, D.Rectangle v)
    {
        Info i = d.I; Shape s = i.S; d.Seen = v; int hash = 17; foreach (int c in i.Col) hash = hash * 31 + c; int edge = i.Zoomed ? 0 : 1, round = i.Zoomed || !Sys.Win11 ? 0 : Gfx.Px(7), line = Gfx.Px(26), col = i.Col[Math.Min(3, i.Col.Length - 1)]; string look = hash + "|" + i.Title;
        int[] part = new int[Math.Min(s.High, i.Col.Length) - edge]; Array.Copy(i.Col, edge, part, 0, part.Length); int pw = s.Right - edge;
        d.Patch.MoveTo(v.Right - s.Right, v.Top + edge); if (d.Patch.Key != hash + "," + pw) { d.Patch.Key = hash + "," + pw; d.Patch.Paint(pw, part.Length, delegate(D.Graphics g) { Fill(g, part, pw, 0, round); }); }
        int dx, dy; if (d.Kind == 'Z') return;   // its buttons are at the left of the menu bar
        if (d.Kind == 'F')
        {
            int w = Math.Max(20, v.Width - s.Right - 4), h = i.Col.Length - edge; int[] bar = new int[h]; Array.Copy(i.Col, edge, bar, 0, h); d.Back.MoveTo(v.Left + edge, v.Top + edge); dx = v.Left + Gfx.Px(6); dy = v.Top + (s.High - line) / 2 + 1;
            if (d.Back.Key != look + w) { d.Back.Key = look + w; d.Back.Paint(w, h, delegate(D.Graphics g) { Fill(g, bar, w, round, 0); Title(g, i.Title, w, s.High, col, Gfx.Px(84)); }); }
        }
        else { dx = v.Left + Gfx.Px(8); dy = v.Top - line; }
        d.Dots.MoveTo(dx, dy); Dots(d, d.Kind == 'T' ? col : 0);
    }
    static readonly int[] Colours = { 0xFF5F57, 0xFEBC2E, 0x28C840 };
    static void Dots(Deck d, int back)
    {
        string k = d.Hover + "|" + back + "|" + d.Press + d.I.Min + d.I.Max; if (d.Dots.Key == k) return; d.Dots.Key = k; int w = Gfx.Px(78), h = Gfx.Px(26);
        d.Dots.Paint(w, h, delegate(D.Graphics g)
        {
            if (back == 0) g.Clear(D.Color.FromArgb(1, 128, 128, 128)); else using (GraphicsPath p = Round(0, 0, w, h, Gfx.Px(9), Gfx.Px(9))) using (D.SolidBrush b = new D.SolidBrush(D.Color.FromArgb(back))) g.FillPath(b, p);
            for (int i = 0; i < 3; i++)
            {
                float r = Gfx.Px(15) / 2f, x = Gfx.Px(18 + i * 21), y = h / 2f, a = Gfx.Px(3); bool able = i == 0 || (i == 1 ? d.I.Min : d.I.Max); D.Color c = able ? D.Color.FromArgb(255, D.Color.FromArgb(Colours[i])) : D.Color.FromArgb(120, 150, 150, 155);
                if (d.Press == i) c = D.Color.FromArgb(255, c.R * 3 / 4, c.G * 3 / 4, c.B * 3 / 4); D.RectangleF o = new D.RectangleF(x - r, y - r, r * 2, r * 2);
                using (GraphicsPath glass = new GraphicsPath()) { glass.AddEllipse(o); using (PathGradientBrush b = new PathGradientBrush(glass)) { b.CenterPoint = new D.PointF(x - r * .32f, y - r * .4f); b.CenterColor = D.Color.FromArgb(c.A, Math.Min(255, c.R + 70), Math.Min(255, c.G + 70), Math.Min(255, c.B + 70)); b.SurroundColors = new[] { c }; g.FillPath(b, glass); } }
                using (D.Pen p = new D.Pen(D.Color.FromArgb(45, 0, 0, 0), 1)) g.DrawEllipse(p, o.X + .5f, o.Y + .5f, o.Width - 1, o.Height - 1);
                if (!d.Hover || !able) continue;
                using (D.Pen p = new D.Pen(D.Color.FromArgb(165, 40, 15, 0), 1.5f * Gfx.Scale) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    if (i == 0) { g.DrawLine(p, x - a + .5f, y - a + .5f, x + a - .5f, y + a - .5f); g.DrawLine(p, x - a + .5f, y + a - .5f, x + a - .5f, y - a + .5f); } else { g.DrawLine(p, x - a, y, x + a, y); if (i == 2) g.DrawLine(p, x, y - a, x, y + a); }
            }
        });
    }
    public void Do(Info i, int at)
    {
        IntPtr h = i.Hwnd; if (at == 0) { Drop(h); Pop.Close(h); } else if (at == 1 && i.Min) { Drop(h); Minimise(h); } else if (at == 2 && i.Max) { Sys.SetForegroundWindow(h); Sys.ShowWindowAsync(h, i.Zoomed ? 9 : 3); }
    }
    bool Mouse(Deck d, uint m, IntPtr l, out IntPtr r)
    {
        r = IntPtr.Zero; if (m == 0x21) { r = new IntPtr(3); return true; } if (m != 0x200 && m != 0x201 && m != 0x202 && m != 0x2A3) return false;
        int x = (short)((long)l & 0xFFFF), y = (short)(((long)l >> 16) & 0xFFFF), at = x < 0 || x >= d.Dots.W || y < 0 || y >= d.Dots.H ? -1 : Math.Max(0, Math.Min(2, (x - Gfx.Px(7)) / Gfx.Px(20))), back = d.Kind == 'T' ? d.I.Col[Math.Min(3, d.I.Col.Length - 1)] : 0;
        if (m == 0x2A3) { d.Hover = d.Track = false; d.Press = -1; }
        else if (m == 0x200) { d.Hover = true; Sys.POINT p; Sys.GetCursorPos(out p); if (!d.Track && p.X >= d.Dots.X && p.X < d.Dots.X + d.Dots.W && p.Y >= d.Dots.Y && p.Y < d.Dots.Y + d.Dots.H) { Sys.TRACK t = new Sys.TRACK { Size = Marshal.SizeOf(typeof(Sys.TRACK)), Flags = 2, Hwnd = d.Dots.Hwnd }; Sys.TrackMouseEvent(ref t); d.Track = true; } }
        else if (m == 0x201) d.Press = at;
        else
        {
            int was = d.Press; d.Press = -1; Dots(d, back); if (was != -1 && was == at) Do(d.I, at); return true;
        }
        Dots(d, back); return true;
    }
}

// Keeps a strip at the top or bottom of a screen for the menu bar or the dock, so that windows end there and never
// go under it. Windows gives the space back by itself if this program is gone.
class Strip
{
    readonly IntPtr hwnd = Host.Create("RAM Cleaner Strip", 0x80, null); readonly D.Rectangle screen; readonly bool top; readonly int size; DateTime tried; bool set; int asks;
    public Strip(D.Rectangle s, bool top, int size) { screen = s; this.top = top; this.size = size; }
    Sys.APPBAR Data() { return new Sys.APPBAR { Size = Marshal.SizeOf(typeof(Sys.APPBAR)), Hwnd = hwnd, Msg = 0x8010, Edge = top ? 1u : 3u, Rc = new Sys.RECT { L = screen.Left, T = top ? screen.Top : screen.Bottom - size, R = screen.Right, B = top ? screen.Top + size : screen.Bottom } }; }
    // work: the usable area as Windows sees it now. Asks again if Explorer was restarted.
    public void Keep(bool on, Sys.RECT work)
    {
        if (!on) { Remove(); return; } if (set && (top ? work.T >= screen.Top + size : work.B <= screen.Bottom - size)) { asks = 0; return; }
        // A PC that will not give the space is asked four times, further apart each time, then left alone.
        if (asks >= 4 || (DateTime.Now - tried).TotalSeconds < (5 << asks)) return; asks++; tried = DateTime.Now; Sys.APPBAR d = Data(); if (set) Sys.SHAppBarMessage(1, ref d); d = Data(); Sys.SHAppBarMessage(0, ref d); d = Data(); Sys.SHAppBarMessage(3, ref d); set = true;
    }
    public void Remove() { if (!set) return; set = false; asks = 0; tried = DateTime.MinValue; Sys.APPBAR d = Data(); Sys.SHAppBarMessage(1, ref d); }
    public void Close() { Remove(); Host.Destroy(hwnd); }
}
