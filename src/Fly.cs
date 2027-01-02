// The genie: a window pours into its dock icon, and back out. One picture of the window is cut into strips and
// the compositor bends them, so nothing here runs per frame.
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.UI.Composition;
using D = System.Drawing;

static class Fly
{
    class Shot { public D.Bitmap Pic; public D.Rectangle Rect; public DateTime At; }
    class Flight { public Stage S; public bool Down, Landing; public float From, To; public DateTime Began; public int Turn; }
    static readonly Dictionary<IntPtr, Flight> flights = new Dictionary<IntPtr, Flight>(); static int rest;
    static readonly Dictionary<IntPtr, Shot> shots = new Dictionary<IntPtr, Shot>(); static readonly List<IntPtr> order = new List<IntPtr>();
    const int Strips = 30;
    static D.Rectangle Visible(IntPtr h) { Sys.RECT r; if (Sys.DwmGetWindowRect(h, 9, out r, 16) != 0) Sys.GetWindowRect(h, out r); return D.Rectangle.FromLTRB(r.L, r.T, r.R, r.B); }
    public static D.Bitmap Take(IntPtr h, D.Rectangle v)
    {
        Sys.RECT w; Sys.GetWindowRect(h, out w);
        using (D.Bitmap all = new D.Bitmap(Math.Max(1, w.R - w.L), Math.Max(1, w.B - w.T), PixelFormat.Format32bppRgb))
        {
            bool ok; using (D.Graphics g = D.Graphics.FromImage(all)) { IntPtr dc = g.GetHdc(); ok = Sys.PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
            return ok ? all.Clone(D.Rectangle.Intersect(new D.Rectangle(v.X - w.L, v.Y - w.T, v.Width, v.Height), new D.Rectangle(0, 0, all.Width, all.Height)), PixelFormat.Format32bppRgb) : null;
        }
    }
    static D.Bitmap Smaller(D.Bitmap b)
    {
        D.Bitmap o = new D.Bitmap(Math.Max(1, b.Width * 5 / 8), Math.Max(1, b.Height * 5 / 8), PixelFormat.Format32bppRgb);
        using (D.Graphics g = D.Graphics.FromImage(o)) { g.InterpolationMode = D.Drawing2D.InterpolationMode.Bilinear; g.DrawImage(b, 0, 0, o.Width, o.Height); } return o;
    }
    public static void Forget(Predicate<IntPtr> alive)
    {
        for (int i = order.Count - 1; i >= 0; i--) if (!flights.ContainsKey(order[i]) && (!alive(order[i]) || order.Count > 6 && i == 0)) { shots[order[i]].Pic.Dispose(); shots.Remove(order[i]); order.RemoveAt(i); }
    }
    // Windows' own minimise animation is switched off for this one window while ours plays.
    static void Quiet(IntPtr h, int on) { Sys.DwmSetWindowAttribute(h, 3, ref on, 4); }

    // True while a window is on its way into the dock or already there.
    public static bool GoingDown(IntPtr h) { Flight f; return flights.TryGetValue(h, out f) ? f.Down : Sys.IsIconic(h); }
    public static bool Flying(IntPtr h) { return flights.ContainsKey(h) || Pop.Opening(h); }
    // Clicked again in the middle of the movement: carry on from here in the other direction.
    public static void Turn(IntPtr h)
    {
        Flight f; if (!flights.TryGetValue(h, out f)) return;
        if (f.S == null) return;   // the picture is still being taken
        if (f.Landing) { Sys.ShowWindowAsync(h, 6); f.Landing = false; f.S.Solid(); }
        f.Down = !f.Down; Move(h, f, f.Down ? 1 : 0);
    }
    static void Move(IntPtr h, Flight f, float to)
    {
        double span = Math.Abs(f.To - f.From) * 330, done = span < 1 ? 1 : Math.Min(1, (DateTime.Now - f.Began).TotalMilliseconds / span);
        f.From = (float)(f.From + (f.To - f.From) * done); f.To = to; f.Began = DateTime.Now; int ms = Math.Max(30, (int)(Math.Abs(f.To - f.From) * 330)), turn = ++f.Turn;
        f.S.Play(to, ms); Loop.After(ms + 15, delegate { if (f.Turn == turn) Land(h, f); });
    }
    static void Land(IntPtr h, Flight f)
    {
        int turn = f.Turn; if (f.Down) { End(h, f); return; }
        f.Landing = true; Sys.ShowWindowAsync(h, 9); Sys.SetForegroundWindow(h);
        Loop.After(90, delegate { if (f.Turn != turn) return; f.S.Fade(); Loop.After(120, delegate { if (f.Turn == turn) End(h, f); }); });
    }
    static void End(IntPtr h, Flight f)
    {
        if (f.S != null) f.S.Close(); flights.Remove(h); Quiet(h, 0);
        Calm();
    }
    // Gives the pictures back once things are calm.
    // Gives memory back once things are quiet, off the drawing thread so nothing ever waits for it.
    public static void Calm() { int r = ++rest; Loop.After(2500, delegate { if (r == rest) System.Threading.ThreadPool.QueueUserWorkItem(delegate { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }); }); }
    static void Start(IntPtr h, Flight f, D.Bitmap pic, D.Rectangle v, D.Point icon, Action raise)
    {
        Quiet(h, 1); f.S = new Stage(pic, v, icon, f.From); raise();
        if (f.Down) Loop.After(16, delegate { Sys.ShowWindowAsync(h, 6); Move(h, f, 1); }); else Move(h, f, 0);
    }
    public static void Down(IntPtr h, D.Point icon, Action raise)
    {
        if (Flying(h)) { Turn(h); return; } if (Sys.IsIconic(h)) return;
        Flight f = new Flight { Down = true, Began = DateTime.Now }; flights[h] = f; D.Rectangle v = Visible(h); Shot k;
        if (shots.TryGetValue(h, out k) && k.Rect == v && (DateTime.Now - k.At).TotalSeconds < 4) { Start(h, f, (D.Bitmap)k.Pic.Clone(), v, icon, raise); return; }
        bool late = false; Loop.After(300, delegate { if (f.S == null) { late = true; flights.Remove(h); Sys.ShowWindowAsync(h, 6); } });   // a frozen app must not hold up the dock
        ThreadPool.QueueUserWorkItem(delegate
        {
            D.Bitmap b = null, small = null; try { b = Take(h, v); if (b != null) small = Smaller(b); } catch (Exception e) { Program.Log(e); }
            Loop.Post(delegate
            {
                if (late || b == null) { if (b != null) { b.Dispose(); small.Dispose(); } if (!late) { late = true; f.S = null; flights.Remove(h); Sys.ShowWindowAsync(h, 6); } return; }
                Shot old; if (shots.TryGetValue(h, out old)) { old.Pic.Dispose(); order.Remove(h); } shots[h] = new Shot { Pic = small, Rect = v, At = DateTime.Now }; order.Add(h);
                Start(h, f, b, v, icon, raise);
            });
        });
    }
    // Returns false when there is no picture of the window, so the caller restores it the plain way.
    public static bool Up(IntPtr h, D.Point icon, Action raise)
    {
        if (Flying(h)) { Turn(h); return true; }
        Shot k; if (!shots.TryGetValue(h, out k)) return false; k.At = DateTime.Now;
        Flight f = new Flight { From = 1, To = 1, Began = DateTime.Now }; flights[h] = f; Start(h, f, (D.Bitmap)k.Pic.Clone(), k.Rect, icon, raise); return true;
    }

    class Stage
    {
        readonly IntPtr view; ICompositionTarget target; readonly ContainerVisual root; readonly CompositionPropertySet P;
        public Stage(D.Bitmap pic, D.Rectangle w, D.Point icon, float t)
        {
            Compositor c = Gfx.C; D.Rectangle all = D.Rectangle.Inflate(D.Rectangle.Union(w, new D.Rectangle(icon.X - 40, icon.Y - 10, 80, 20)), 4, 4);
            view = Host.Create("RAM Cleaner", 0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x8 | 0x08000000, null); Sys.SetLayeredWindowAttributes(view, 0, 255, 2);
            root = Gfx.Root(view, out target); root.Size = new Vector2(all.Width, all.Height); P = c.CreatePropertySet(); P.InsertScalar("t", t);
            float kx = (float)w.Width / pic.Width, ky = (float)w.Height / pic.Height; ICompositionSurface surface = Gfx.Brush(pic).Surface;
            string x0 = Gfx.F(w.X - all.X), x1 = Gfx.F(w.Right - all.X), y0 = Gfx.F(w.Y - all.Y), h = Gfx.F(w.Height), d = Gfx.F(Math.Max(20, icon.Y - w.Y)), a = Gfx.F(icon.X - all.X - Gfx.Px(20)), b = Gfx.F(icon.X - all.X + Gfx.Px(20));
            P.InsertScalar("s", t); P.InsertScalar("m", t);
            Gfx.Express(P, "s", "Clamp(P.t / 0.5, 0, 1) * Clamp(P.t / 0.5, 0, 1) * (3 - 2 * Clamp(P.t / 0.5, 0, 1))", P); Gfx.Express(P, "m", "Pow(Clamp((P.t - 0.2) / 0.8, 0, 1), 1.7)", P);
            CompositionPropertySet[] edge = new CompositionPropertySet[Strips + 1];
            for (int i = 0; i <= Strips; i++)
            {
                CompositionPropertySet e = edge[i] = c.CreatePropertySet(); e.InsertScalar("y", 0); e.InsertScalar("k", 0); e.InsertScalar("l", 0); e.InsertScalar("r", 1);
                string size = "(" + h + " + P.s * (" + d + " - " + h + "))";
                Gfx.Express(e, "y", y0 + " + Min(" + Gfx.F((double)i / Strips) + " * " + size + " + P.m * " + d + ", " + size + ")", P);
                string u = "Clamp((E.y - " + y0 + ") / " + d + ", 0, 1)"; Two(e, "k", "P.s * " + u + " * " + u + " * (3 - 2 * " + u + ")", e, null);
                Two(e, "l", x0 + " + E.k * (" + a + " - " + x0 + ")", e, null); Two(e, "r", x1 + " + E.k * (" + b + " - " + x1 + ")", e, null);
            }
            float sh = (float)w.Height / Strips;
            for (int i = 0; i < Strips; i++)
            {
                CompositionSurfaceBrush n = c.CreateSurfaceBrush(surface); n.Stretch = CompositionStretch.None; n.HorizontalAlignmentRatio = 0; n.VerticalAlignmentRatio = 0; n.Scale = new Vector2(kx, ky); n.Offset = new Vector2(0, -i * sh);
                SpriteVisual v = Gfx.Sprite(n, 0, 0, w.Width, i == Strips - 1 ? sh : sh + 1); string q = "((E.r - E.l) / (F.r - F.l))", z = Gfx.F(sh);
                // A rectangle mapped onto the trapezoid between edge E above and edge F below.
                Two(v, "TransformMatrix", "Matrix4x4((E.r - E.l) / " + Gfx.F(w.Width) + ", 0, 0, 0, (" + q + " * F.l - E.l) / " + z + ", (" + q + " * F.y - E.y) / " + z + ", 0, (" + q + " - 1) / " + z + ", 0, 0, 1, 0, E.l, E.y, 0, 1)", edge[i], edge[i + 1]);
                root.Children.InsertAtTop(v);
            }
            Gfx.Express(root, "Opacity", "Clamp((1 - P.t) / 0.07, 0, 1)", P);
            Sys.SetWindowPos(view, new IntPtr(-1), all.X, all.Y, all.Width, all.Height, 0x10); Sys.ShowWindow(view, 4);
        }
        void Two(CompositionObject o, string prop, string text, CompositionPropertySet e, CompositionPropertySet f)
        {
            ExpressionAnimation x = Gfx.C.CreateExpressionAnimation(text); x.SetReferenceParameter("P", P); x.SetReferenceParameter("E", e); if (f != null) x.SetReferenceParameter("F", f); o.StartAnimation(prop, x);
        }
        public void Play(float to, int ms) { ScalarKeyFrameAnimation a = Gfx.C.CreateScalarKeyFrameAnimation(); a.InsertKeyFrame(1, to, Gfx.C.CreateLinearEasingFunction()); a.Duration = TimeSpan.FromMilliseconds(ms); P.StartAnimation("t", a); }
        public void Solid() { root.StopAnimation("Opacity"); Gfx.Express(root, "Opacity", "Clamp((1 - P.t) / 0.07, 0, 1)", P); }
        public void Fade() { Gfx.To(root, "Opacity", 0, 110); }
        public void Close() { target.Root = null; Host.Destroy(view); }
    }
}

// Opening and closing: a new window grows out of its dock icon; a closed one shrinks and fades away.
static class Pop
{
    static readonly HashSet<IntPtr> opening = new HashSet<IntPtr>(), closing = new HashSet<IntPtr>();
    public static bool Opening(IntPtr h) { return opening.Contains(h); }
    static D.Rectangle Visible(IntPtr h) { Sys.RECT r; if (Sys.DwmGetWindowRect(h, 9, out r, 16) != 0) Sys.GetWindowRect(h, out r); return D.Rectangle.FromLTRB(r.L, r.T, r.R, r.B); }
    static void Quiet(IntPtr h, int on) { Sys.DwmSetWindowAttribute(h, 3, ref on, 4); }
    static long Ex(IntPtr h) { return (long)Sys.GetLong(h, -20); }
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f); [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; static Func<IntPtr, D.Point> place; static Action lift; static Sys.WinEvent keep;
    // Off unless chosen: it copies each new window's picture, which a slower PC feels, and meeting windows most of all. Turning it on cost one PC real stutters, so it waits to be asked for.
    static readonly string OnFile = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "window-animation-on.txt"); static IntPtr hook;
    public static bool On_ { get { return System.IO.File.Exists(OnFile); } set { try { if (value) System.IO.File.WriteAllText(OnFile, ""); else System.IO.File.Delete(OnFile); } catch (Exception e) { Program.Log(e); } Listen(); } }
    static void Listen()
    {
        if (On_ && hook == IntPtr.Zero) hook = Sys.SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, keep, 0, 0, 2);
        else if (!On_ && hook != IntPtr.Zero) { Sys.UnhookWinEvent(hook); hook = IntPtr.Zero; }
    }
    public static void Start(Func<IntPtr, D.Point> icon, Action raise) { place = icon; lift = raise; keep = On; Listen(); }
    static void On(IntPtr k, uint e, IntPtr h, int o, int c, uint t, uint time) { if (o == 0 && c == 0 && !Call.On && Wanted(h)) Open(h); }
    // Real app windows only: with a title bar, on their own, and of some size.
    static bool Wanted(IntPtr h)
    {
        if (((long)Sys.GetLong(h, -16) & 0x40C00000) != 0x00C00000 || (Ex(h) & 0x08080080) != 0 || !Sys.IsWindowVisible(h) || Sys.IsIconic(h) || Sys.GetWindow(h, 4) != IntPtr.Zero || GetAncestor(h, 1) != GetDesktopWindow()) return false;
        uint pid; Sys.GetWindowThreadProcessId(h, out pid); int cloak; Sys.DwmGetWindowAttribute(h, 14, out cloak, 4); D.Rectangle v = Visible(h); return pid != me && cloak == 0 && v.Width > 240 && v.Height > 160;
    }
    // What was on screen a moment ago covers the new window, and the window's picture grows out of its dock icon on top.
    // The window itself is never touched.
    static void Open(IntPtr h)
    {
        if (opening.Contains(h) || opening.Count > 1 || Fly.Flying(h)) return; D.Rectangle v = Visible(h); D.Rectangle s = System.Drawing.Rectangle.Inflate(v, Gfx.Px(26), Gfx.Px(26)); Quiet(h, 1);
        D.Bitmap under = new D.Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb); try { using (D.Graphics c = D.Graphics.FromImage(under)) c.CopyFromScreen(s.X, s.Y, 0, 0, s.Size); } catch { under.Dispose(); Quiet(h, 0); return; }
        opening.Add(h); D.Point at = place(h); bool done = false; Ghost g = new Ghost(null, v, at, true, Sys.IsZoomed(h)); g.Under(under, s); lift(); Action end = delegate { if (done) return; done = true; opening.Remove(h); Quiet(h, 0); g.Close(); Fly.Calm(); Program.Main_.Refresh(); };
        Loop.After(1200, end);
        ThreadPool.QueueUserWorkItem(delegate
        {
            D.Bitmap b = null; for (int i = 0; i < 6 && !done; i++) { Thread.Sleep(i == 0 ? 20 : 40); try { if (b != null) b.Dispose(); b = Fly.Take(h, v); if (b != null && !Blank(b)) break; } catch { b = null; } }
            Loop.Post(delegate
            {
                if (done || b == null || Sys.IsIconic(h)) { if (b != null) b.Dispose(); if (!done) end(); return; }
                g.Picture(b); g.Grow(300); Loop.After(315, delegate { if (done) return; g.Fade(110); Loop.After(130, end); });
            });
        });
    }
    static bool Blank(D.Bitmap b) { int c = b.GetPixel(b.Width / 2, b.Height / 2).ToArgb() & 0xFFFFFF; if (c != 0) return false; for (int i = 1; i < 8; i++) if ((b.GetPixel(b.Width * i / 8, b.Height * i / 8).ToArgb() & 0xFFFFFF) != 0 || (b.GetPixel(b.Width * i / 8, 12).ToArgb() & 0xFFFFFF) != 0) return false; return true; }
    // A picture waits right behind the window. When the window is really gone, the picture shrinks away.
    public static void Close(IntPtr h)
    {
        // Closing only shrinks the window's own picture into place: much cheaper than the open animation (no need to
        // copy what is behind it), so it stays on by default even while the open animation waits to be asked for.
        // (keep is null on a PC too light even for this: Pop.Start never ran there.)
        Action ask = delegate { Sys.PostMessage(h, 0x112, new IntPtr(0xF060), IntPtr.Zero); }; if (keep == null || closing.Contains(h) || Call.On || Sys.IsIconic(h)) { ask(); return; }
        closing.Add(h); D.Rectangle v = Visible(h); bool zoomed = Sys.IsZoomed(h), sent = false; Ghost g = null; Action over = delegate { closing.Remove(h); if (g != null) g.Close(); g = null; Fly.Calm(); if (Sys.IsWindowVisible(h)) Quiet(h, 0); };
        Loop.After(250, delegate { if (!sent) { sent = true; ask(); closing.Remove(h); } });
        ThreadPool.QueueUserWorkItem(delegate
        {
            D.Bitmap b = null; try { b = Fly.Take(h, v); } catch { }
            Loop.Post(delegate
            {
                if (sent || b == null) { if (b != null) b.Dispose(); if (!sent) { sent = true; ask(); closing.Remove(h); } return; }
                sent = true; g = new Ghost(b, v, new D.Point(v.X + v.Width / 2, v.Y + v.Height / 2), false, zoomed); Sys.SetWindowPos(g.View, h, 0, 0, 0, 0, 0x13); Quiet(h, 1); ask(); Wait(h, delegate { return g; }, over, DateTime.Now);
            });
        });
    }
    static void Wait(IntPtr h, Func<Ghost> g, Action over, DateTime began)
    {
        if (!Sys.IsWindowVisible(h) || Sys.IsIconic(h)) { Sys.SetWindowPos(g().View, new IntPtr(-1), 0, 0, 0, 0, 0x13); g().Shrink(210); Loop.After(230, over); return; }
        if ((DateTime.Now - began).TotalMilliseconds > 1500) { over(); return; }   // the app is asking something, for example whether to save
        Loop.After(10, delegate { Wait(h, g, over, began); });
    }
    class Ghost
    {
        public readonly IntPtr View; ICompositionTarget target; readonly ContainerVisual root; readonly SpriteVisual v; readonly float small; readonly D.Rectangle all;
        public Ghost(D.Bitmap pic, D.Rectangle w, D.Point about, bool top, bool zoomed)
        {
            Compositor c = Gfx.C; all = top ? D.Rectangle.Union(D.Rectangle.Inflate(w, Gfx.Px(26), Gfx.Px(26)), new D.Rectangle(about.X - 30, about.Y - 30, 60, 60)) : w; small = Math.Min(0.3f, Gfx.Px(44) / (float)w.Width);
            View = Host.Create("RAM Cleaner", 0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x08000000, null); Sys.SetLayeredWindowAttributes(View, 0, 255, 2); root = Gfx.Root(View, out target); root.Size = new Vector2(all.Width, all.Height);
            v = Gfx.Sprite(pic == null ? null : Gfx.Brush(pic), w.X - all.X, w.Y - all.Y, w.Width, w.Height); v.CenterPoint = new Vector3(about.X - w.X, about.Y - w.Y, 0);
            if (!zoomed) { CompositionRoundedRectangleGeometry r = c.CreateRoundedRectangleGeometry(); r.CornerRadius = new Vector2(Gfx.Px(Sys.Win11 ? 8 : 0)); r.Size = v.Size; v.Clip = c.CreateGeometricClip(r); }
            if (top) v.Opacity = 0; root.Children.InsertAtTop(v); Sys.SetWindowPos(View, top ? new IntPtr(-1) : IntPtr.Zero, all.X, all.Y, all.Width, all.Height, 0x10); if (!top) Sys.ShowWindow(View, 4);
        }
        public void Under(D.Bitmap b, D.Rectangle s) { root.Children.InsertAtBottom(Gfx.Sprite(Gfx.Brush(b), s.X - all.X, s.Y - all.Y, s.Width, s.Height)); Sys.ShowWindow(View, 4); }
        public void Picture(D.Bitmap b) { v.Brush = Gfx.Brush(b); }
        void Size(float a, float b, int ms, Vector2 p, Vector2 q) { Vector3KeyFrameAnimation k = Gfx.C.CreateVector3KeyFrameAnimation(); k.InsertKeyFrame(0, new Vector3(a, a, 1)); k.InsertKeyFrame(1, new Vector3(b, b, 1), Gfx.C.CreateCubicBezierEasingFunction(p, q)); k.Duration = TimeSpan.FromMilliseconds(ms); v.StartAnimation("Scale", k); }
        public void Grow(int ms) { Size(small, 1, ms, new Vector2(0.22f, 0.9f), new Vector2(0.3f, 1)); Gfx.Keys(v, "Opacity", ms, 0, 0, 0.3f, 1, 1, 1); }
        public void Shrink(int ms) { Size(1, 0.8f, ms, new Vector2(0.3f, 0), new Vector2(0.8f, 0.6f)); Gfx.Keys(v, "Opacity", ms, 0, 1, 0.35f, 0.8f, 1, 0); }
        public void Fade(int ms) { Gfx.To(root, "Opacity", 0, ms); }
        public void Close() { if (target == null) return; target.Root = null; target = null; Host.Destroy(View); }
    }
}
