// Drawing and animation. Everything on screen is a visual owned by the Windows compositor, so all
// movement runs on the GPU and never waits for this program.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using D = System.Drawing;

[ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopInterop { void CreateDesktopWindowTarget(IntPtr hwnd, bool topmost, out ICompositionTarget target); }
[ComImport, Guid("A1BEA8BA-D726-4663-8129-6B5E7927FFA6"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
interface ICompositionTarget { Visual Root { get; set; } }
[ComImport, Guid("25297D5C-3AD4-4C9C-B5CF-E36A38512330"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICompositorInterop
{
    ICompositionSurface ForHandle(IntPtr h);
    ICompositionSurface ForSwapChain(IntPtr s);
    CompositionGraphicsDevice CreateGraphicsDevice(IntPtr device);
}
[ComImport, Guid("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISurfaceInterop { void BeginDraw(IntPtr rect, [In] ref Guid iid, out IntPtr obj, out Sys.POINT offset); void EndDraw(); }

static class Gfx
{
    [StructLayout(LayoutKind.Sequential)] struct DQ { public int Size, Thread, Apartment; }
    [StructLayout(LayoutKind.Sequential)] struct BOX { public int L, T, F, R, B, K; }
    [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(DQ o, out IntPtr c);
    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr a, int type, IntPtr sw, uint flags, IntPtr lv, uint n, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void UpdateSub(IntPtr self, IntPtr res, uint sub, ref BOX box, IntPtr data, uint pitch, uint depth);

    public static Compositor C; static CompositionGraphicsDevice device; static IntPtr queue, context; static UpdateSub update;
    static CompositionEasingFunction ease;
    public static float Scale = 1;
    public static int Px(double v) { return (int)Math.Round(v * Scale); }

    public static void Init()
    {
        CreateDispatcherQueueController(new DQ { Size = 12, Thread = 2, Apartment = 0 }, out queue);
        IntPtr d3d; int level;
        if (D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out d3d, out level, out context) != 0)
            Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out d3d, out level, out context));
        update = (UpdateSub)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(context), 48 * IntPtr.Size), typeof(UpdateSub));
        C = new Compositor(); object o = C;
        device = ((ICompositorInterop)o).CreateGraphicsDevice(d3d);
        ease = C.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0.85f), new Vector2(0.25f, 1f));
    }
    public static ContainerVisual Root(IntPtr hwnd, out ICompositionTarget target)
    {
        object o = C; ((IDesktopInterop)o).CreateDesktopWindowTarget(hwnd, true, out target);
        ContainerVisual r = C.CreateContainerVisual(); target.Root = r; return r;
    }
    // Copies a bitmap to the GPU once. The bitmap is disposed.
    public static CompositionSurfaceBrush Brush(D.Bitmap b)
    {
        using (b)
        {
            CompositionDrawingSurface s = device.CreateDrawingSurface(new Windows.Foundation.Size(b.Width, b.Height), Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized, Windows.Graphics.DirectX.DirectXAlphaMode.Premultiplied);
            object o = s; ISurfaceInterop io = (ISurfaceInterop)o;
            Guid iid = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); IntPtr tex; Sys.POINT at;
            D.Imaging.BitmapData p = b.LockBits(new D.Rectangle(0, 0, b.Width, b.Height), D.Imaging.ImageLockMode.ReadOnly, D.Imaging.PixelFormat.Format32bppPArgb);
            io.BeginDraw(IntPtr.Zero, ref iid, out tex, out at);
            BOX box = new BOX { L = at.X, T = at.Y, F = 0, R = at.X + b.Width, B = at.Y + b.Height, K = 1 };
            update(context, tex, 0, ref box, p.Scan0, (uint)p.Stride, 0);
            io.EndDraw(); Marshal.Release(tex); b.UnlockBits(p);
            CompositionSurfaceBrush r = C.CreateSurfaceBrush(s); r.Stretch = CompositionStretch.Fill; return r;
        }
    }
    public static SpriteVisual Sprite(CompositionBrush b, float x, float y, float w, float h)
    {
        SpriteVisual v = C.CreateSpriteVisual(); v.Brush = b; v.Size = new Vector2(w, h); v.Offset = new Vector3(x, y, 0); return v;
    }
    public static void To(CompositionObject v, string prop, float value, int ms)
    {
        ScalarKeyFrameAnimation a = C.CreateScalarKeyFrameAnimation(); a.InsertKeyFrame(1, value, ease); a.Duration = TimeSpan.FromMilliseconds(ms); v.StartAnimation(prop, a);
    }
    public static void Keys(CompositionObject v, string prop, int ms, params float[] kv)
    {
        ScalarKeyFrameAnimation a = C.CreateScalarKeyFrameAnimation(); a.Duration = TimeSpan.FromMilliseconds(ms);
        for (int i = 0; i < kv.Length; i += 2) a.InsertKeyFrame(kv[i], kv[i + 1], ease);
        v.StartAnimation(prop, a);
    }
    public static void Spring(Visual v, float scale)
    {
        SpringVector3NaturalMotionAnimation a = C.CreateSpringVector3Animation(); a.FinalValue = new Vector3(scale, scale, 1); a.DampingRatio = 0.55f; a.Period = TimeSpan.FromMilliseconds(45); v.StartAnimation("Scale", a);
    }
    public static string F(double v) { return v < 0 ? "(0-" + (-v).ToString("0.####", CultureInfo.InvariantCulture) + ")" : v.ToString("0.####", CultureInfo.InvariantCulture); }
    public static void Express(CompositionObject v, string prop, string text, CompositionPropertySet p)
    {
        ExpressionAnimation e = C.CreateExpressionAnimation(text); e.SetReferenceParameter("P", p); v.StartAnimation(prop, e);
    }
}

// Plain windows: one class, one message procedure, handlers by window.
delegate bool Handler(uint msg, IntPtr w, IntPtr l, out IntPtr result);
static class Host
{
    delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct CLASS { public int Size, Style; public Proc Proc; public int X1, X2; public IntPtr Inst, Icon, Cursor, Back; public string Menu, Name; public IntPtr Small; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref CLASS c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr p);
    [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr LoadCursor(IntPtr i, IntPtr n);
    static readonly Dictionary<IntPtr, Handler> map = new Dictionary<IntPtr, Handler>(); static Proc keep;

    public static IntPtr Create(string name, int ex, Handler f)
    {
        if (keep == null)
        {
            keep = Run;
            CLASS c = new CLASS { Size = Marshal.SizeOf(typeof(CLASS)), Proc = keep, Cursor = LoadCursor(IntPtr.Zero, new IntPtr(32512)), Name = "RamCleanerDock" };
            RegisterClassEx(ref c);
        }
        IntPtr h = CreateWindowEx(ex, "RamCleanerDock", name, 0x80000000, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (f != null) map[h] = f;
        return h;
    }
    public static void Destroy(IntPtr h) { map.Remove(h); Sys.DestroyWindow(h); }
    static IntPtr Run(IntPtr h, uint m, IntPtr w, IntPtr l)
    {
        Handler f; IntPtr r;
        try { if (map.TryGetValue(h, out f) && f(m, w, l, out r)) return r; } catch (Exception e) { Program.Log(e); }
        return DefWindowProc(h, m, w, l);
    }
}

// A floating sheet of real glass. The visible window lets clicks through; an invisible one on top takes the mouse.
class GlassBar
{
    readonly bool flat; int M { get { return flat ? 0 : Gfx.Px(90); } } int Top { get { return flat ? 0 : Gfx.Px(70); } } int Under { get { return flat ? 0 : Gfx.Px(26); } }   // room for the shadow, labels and icons that grow. A flat bar has none.
    readonly IntPtr view, input; ICompositionTarget target; readonly float radius;
    protected readonly ContainerVisual Root, Content; readonly ContainerVisual glass; readonly SpriteVisual back, tint, sheen, shadow; readonly ShapeVisual rim;
    protected readonly CompositionRoundedRectangleGeometry Shape; protected readonly CompositionPropertySet P;
    static CompositionSurfaceBrush sheenBrush; static readonly Dictionary<int, CompositionNineGridBrush> shadows = new Dictionary<int, CompositionNineGridBrush>();
    protected int X, Y, W, H; int vx, vy, vw, vh; protected bool Over; public bool Shown; bool tracking; int hideId;
    public bool Dark;   // dark things behind the glass: use white text
    public static IntPtr Below;   // a screenshot tool or the like is up: the bars stay just below it
    static IntPtr Front { get { return Below == IntPtr.Zero ? new IntPtr(-1) : Below; } }

    public GlassBar(double radius, bool mouse, bool flat = false)
    {
        this.radius = Gfx.Px(radius); this.flat = flat;
        view = Host.Create("RAM Cleaner", 0x00200000 | 0x00080000 | 0x20 | 0x80 | 0x8 | 0x08000000, null);
        Sys.SetLayeredWindowAttributes(view, 0, 255, 2);
        if (mouse) { input = Host.Create("RAM Cleaner", 0x00080000 | 0x80 | 0x8 | 0x08000000, Input); Sys.SetLayeredWindowAttributes(input, 0, 1, 2); }
        Compositor c = Gfx.C;
        Root = Gfx.Root(view, out target);
        P = c.CreatePropertySet(); P.InsertScalar("mx", 0); P.InsertScalar("hv", 0);
        int key = (int)this.radius; CompositionNineGridBrush sb;
        if (!shadows.TryGetValue(key, out sb))
        {
            sb = c.CreateNineGridBrush(); int m = Gfx.Px(18); sb.Source = Gfx.Brush(Art.Shadow(key, m)); sb.SetInsets(key + m + 1); shadows[key] = sb;
        }
        shadow = Gfx.Sprite(sb, 0, 0, 1, 1);
        glass = c.CreateContainerVisual(); Shape = c.CreateRoundedRectangleGeometry(); Shape.CornerRadius = new Vector2(this.radius); glass.Clip = c.CreateGeometricClip(Shape);
        back = c.CreateSpriteVisual(); back.Brush = c.CreateColorBrush(Windows.UI.Color.FromArgb(150, 60, 66, 84));
        tint = c.CreateSpriteVisual(); tint.Brush = c.CreateColorBrush(Windows.UI.Color.FromArgb(70, 255, 255, 255));
        if (sheenBrush == null) sheenBrush = Gfx.Brush(Art.Sheen());
        sheen = c.CreateSpriteVisual(); sheen.Brush = sheenBrush;
        glass.Children.InsertAtTop(back); glass.Children.InsertAtTop(tint); glass.Children.InsertAtTop(sheen);
        rim = c.CreateShapeVisual(); CompositionSpriteShape line = c.CreateSpriteShape(Shape); line.StrokeThickness = Math.Max(1, 1.2f * Gfx.Scale);
        CompositionLinearGradientBrush g = c.CreateLinearGradientBrush(); g.StartPoint = new Vector2(0, 0); g.EndPoint = new Vector2(0.15f, 1);
        g.ColorStops.Add(c.CreateColorGradientStop(0, Windows.UI.Color.FromArgb(235, 255, 255, 255))); g.ColorStops.Add(c.CreateColorGradientStop(0.45f, Windows.UI.Color.FromArgb(70, 255, 255, 255))); g.ColorStops.Add(c.CreateColorGradientStop(1, Windows.UI.Color.FromArgb(150, 255, 255, 255)));
        line.StrokeBrush = g; rim.Shapes.Add(line);
        Content = c.CreateContainerVisual();
        if (flat) { sheen.Opacity = 0; Root.Children.InsertAtTop(glass); Root.Children.InsertAtTop(Content); return; }
        Root.Children.InsertAtTop(shadow); Root.Children.InsertAtTop(glass); Root.Children.InsertAtTop(rim); Root.Children.InsertAtTop(Content);
    }
    // The blurred picture behind the glass, laid exactly over the part of the screen it was made from.
    Pic pic; public bool OnWall;
    public void Back(Pic p) { if (p != null && p != pic) { pic = p; back.Brush = p.Get(); } Lay(); }
    void Lay() { if (pic == null) return; back.Offset = new Vector3(pic.Area.X - vx, pic.Area.Y - vy, 0); back.Size = new Vector2(pic.Area.Width, pic.Area.Height); }
    // For bars that rest on the desktop: the wallpaper, and text in black or white to go with it.
    public void Settle(bool now) { if (!OnWall || W == 0) return; Pic p = Wall.For(Rect); if (p == null) return; Back(p); double l = p.Light(Rect); SetDark(Dark ? l < 0.62 : l < 0.52, now); }
    // Places the glass, in screen pixels. Returns true when something changed.
    public bool Place(int x, int y, int w, int h)
    {
        if (x == X && y == Y && w == W && h == H) return false;
        X = x; Y = y; W = w; H = h;
        vx = x - M; vy = y - Top; vw = w + 2 * M; vh = h + Top + Under;
        Vector2 all = new Vector2(vw, vh); int m = Gfx.Px(18);
        Root.Size = all; glass.Size = all; tint.Size = all; rim.Size = all; Content.Offset = new Vector3(M, Top, 0); Content.Size = new Vector2(w, h);
        sheen.Offset = new Vector3(0, Top, 0); sheen.Size = new Vector2(vw, h);
        Shape.Offset = new Vector2(M, Top); Shape.Size = new Vector2(w, h);
        shadow.Offset = new Vector3(M - m, Top - m + Gfx.Px(4), 0); shadow.Size = new Vector2(w + 2 * m, h + 2 * m);
        Root.CenterPoint = new Vector3(vw / 2f, Top + h, 0);
        Sys.SetWindowPos(view, Front, vx, vy, vw, vh, 0x10);
        PlaceInput(); if (pic == null) back.Size = all; if (OnWall) Settle(true); else Lay(); return true;
    }
    // Makes the glass follow the edges a and b, given as expressions in bar coordinates.
    protected void Stretch(string a, string b)
    {
        int m = Gfx.Px(18); string width = "(" + b + ") - (" + a + ")";
        Gfx.Express(Shape, "Offset.X", Gfx.F(M) + " + " + a, P); Gfx.Express(Shape, "Size.X", width, P);
        Gfx.Express(shadow, "Offset.X", Gfx.F(M - m) + " + " + a, P); Gfx.Express(shadow, "Size.X", width + " + " + Gfx.F(2 * m), P);
    }
    protected virtual int Grow { get { return 0; } }     // extra input area while the mouse is over the bar
    void PlaceInput()
    {
        if (input == IntPtr.Zero) return;
        int g = Over ? Grow : 0, up = Over && Grow > 0 ? Gfx.Px(18) : 0;
        Sys.SetWindowPos(input, Front, X - g, Y - up, W + 2 * g, H + up, 0x10);
    }
    bool Input(uint msg, IntPtr w, IntPtr l, out IntPtr r)
    {
        r = IntPtr.Zero; int g = Over ? Grow : 0, up = Over && Grow > 0 ? Gfx.Px(18) : 0;
        int x = (short)((long)l & 0xFFFF) - g, y = (short)(((long)l >> 16) & 0xFFFF) - up;
        switch (msg)
        {
            case 0x21: r = new IntPtr(3); return true;                       // never take focus
            case 0x200:
                Sys.POINT at; Sys.GetCursorPos(out at); if (!tracking && at.X >= X - g - 1 && at.X <= X + W + g && at.Y >= Y - up - 1 && at.Y <= Y + H) { Sys.TRACK t = new Sys.TRACK { Size = Marshal.SizeOf(typeof(Sys.TRACK)), Flags = 2, Hwnd = input }; Sys.TrackMouseEvent(ref t); tracking = true; }
                bool enter = !Over; Over = true; Move(x, y, enter); if (enter && Grow > 0) PlaceInput(); return true;
            case 0x2A3: tracking = false; Over = false; PlaceInput(); Leave(); return true;
            case 0x201: Down(x, y); return true;
            case 0x202: Up(x, y); return true;
            case 0x205: Right(x, y); return true;
        }
        return false;
    }
    protected virtual void Move(int x, int y, bool enter) { }
    protected virtual void Leave() { }
    protected virtual void Down(int x, int y) { }
    protected virtual void Up(int x, int y) { }
    protected virtual void Right(int x, int y) { }
    protected virtual void Themed() { }

    public D.Rectangle Rect { get { return new D.Rectangle(X, Y, W, H); } }
    public bool Contains(int x, int y) { return Shown && Rect.Contains(x, y); }
    public void SetDark(bool d, bool force)
    {
        if (d == Dark && !force) return;
        Dark = d;
        ColorKeyFrameAnimation a = Gfx.C.CreateColorKeyFrameAnimation(); a.InsertKeyFrame(1, d ? OnWall ? Windows.UI.Color.FromArgb(flat ? (byte)20 : (byte)44, 235, 242, 255) : Windows.UI.Color.FromArgb(105, 34, 37, 48) : Windows.UI.Color.FromArgb(flat ? (byte)88 : (byte)104, 255, 255, 255)); a.Duration = TimeSpan.FromMilliseconds(250);
        tint.Brush.StartAnimation("Color", a);
        Themed();
    }
    public D.Color Ink { get { return Dark ? D.Color.White : D.Color.FromArgb(30, 32, 40); } }
    // Is another program's window lying over this bar?
    static readonly uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    bool Covered()
    {
        D.Rectangle r = Rect;
        for (IntPtr h = Sys.GetWindow(view, 3); h != IntPtr.Zero; h = Sys.GetWindow(h, 3))
        {
            if (!Sys.IsWindowVisible(h)) continue; uint pid; Sys.GetWindowThreadProcessId(h, out pid); if (pid == me) continue; Sys.RECT q; int cloak; if (!Sys.GetWindowRect(h, out q) || !r.IntersectsWith(D.Rectangle.FromLTRB(q.L, q.T, q.R, q.B))) continue;
            Sys.DwmGetWindowAttribute(h, 14, out cloak, 4); if (cloak == 0) return true;
        }
        return false;
    }
    // Moving windows about makes Windows redraw, so only when it is needed.
    public void Raise(bool always = true)
    {
        if (!Shown || (!always && !Covered())) return;
        Sys.SetWindowPos(view, Front, 0, 0, 0, 0, 0x413);
        if (input != IntPtr.Zero) Sys.SetWindowPos(input, Front, 0, 0, 0, 0, 0x413);
    }
    public void Show(bool pop)
    {
        if (Shown) return;
        Shown = true; hideId++;
        Sys.ShowWindow(view, 4); if (input != IntPtr.Zero) Sys.ShowWindow(input, 4);
        Gfx.Keys(Root, "Opacity", 160, 0, 0, 1, 1);
        if (flat) { Raise(); return; }
        if (pop) { Root.Scale = new Vector3(0.9f, 0.9f, 1); Root.Offset = new Vector3(); Gfx.Spring(Root, 1); }
        else { SpringScalarNaturalMotionAnimation a = Gfx.C.CreateSpringScalarAnimation(); a.InitialValue = H + Gfx.Px(20); a.FinalValue = 0; a.DampingRatio = 0.72f; a.Period = TimeSpan.FromMilliseconds(55); Root.StartAnimation("Offset.Y", a); }
        Raise();
    }
    public void Hide(bool pop)
    {
        if (!Shown) return;
        Shown = false; Over = false; tracking = false; int id = ++hideId;
        if (input != IntPtr.Zero) Sys.ShowWindow(input, 0);
        Gfx.To(Root, "Opacity", 0, 140); if (!pop) Gfx.To(Root, "Offset.Y", H + Gfx.Px(20), 180); else { Gfx.To(Root, "Scale.X", 0.93f, 150); Gfx.To(Root, "Scale.Y", 0.93f, 150); }
        Loop.After(200, delegate { if (id == hideId) Sys.ShowWindow(view, 0); });
    }
    public IntPtr View { get { return view; } }
    // In from the right edge and out again, like a Mac notification.
    public void ShowSide()
    {
        Shown = true; hideId++; Sys.ShowWindow(view, 4); Gfx.Keys(Root, "Opacity", 200, 0, 0, 1, 1); Root.Offset = new Vector3();
        SpringScalarNaturalMotionAnimation a = Gfx.C.CreateSpringScalarAnimation(); a.InitialValue = W + Gfx.Px(30); a.FinalValue = 0; a.DampingRatio = 0.82f; a.Period = TimeSpan.FromMilliseconds(60); Root.StartAnimation("Offset.X", a);
    }
    public void HideSide(bool slide)
    {
        if (!Shown) return; Shown = false; int id = ++hideId; Gfx.To(Root, "Opacity", 0, slide ? 220 : 130); if (slide) Gfx.To(Root, "Offset.X", W + Gfx.Px(30), 260);
        Loop.After(280, delegate { if (id == hideId) Sys.ShowWindow(view, 0); });
    }
    public virtual void Close() { hideId++; Shown = false; if (input != IntPtr.Zero) Host.Destroy(input); Host.Destroy(view); }
}

// Message loop, timers and work posted from other threads.
static class Loop
{
    static IntPtr hwnd; static readonly Queue<Action> queue = new Queue<Action>(); static readonly Dictionary<int, Action> timers = new Dictionary<int, Action>(); static readonly HashSet<int> once = new HashSet<int>(); static int next = 1;
    public static Action DisplayChanged; public static Action<IntPtr> Minimise;
    public static Action SettingsChanged; static uint shell; public static Action<int, IntPtr> Shell;   // 1: an app window opened, 2: one closed
    public static void Init() { hwnd = Host.Create("RAM Cleaner Loop", 0x80, On); shell = Sys.RegisterWindowMessage("SHELLHOOK"); Sys.RegisterShellHookWindow(hwnd); }
    static bool On(uint m, IntPtr w, IntPtr l, out IntPtr r)
    {
        r = IntPtr.Zero;
        if (m == 0x8001) { while (true) { Action a; lock (queue) { if (queue.Count == 0) break; a = queue.Dequeue(); } a(); } return true; }
        if (m == 0x113) { int id = (int)w; Action a; if (timers.TryGetValue(id, out a)) { if (once.Remove(id)) { timers.Remove(id); Sys.KillTimer(hwnd, w); } a(); } return true; }
        if (m == 0x8002 && Minimise != null) { Minimise(w); return true; }   // sent by the Files window
        if (m == 0x8008) { Folders.Pass(); return true; }   // Files is about to open a Windows window
        if (m == 0x8009) { Update.Check(false, true); return true; }   // look for a signed update now
#if TEST
        if (m == 0x8006) { Program.Main_.Click(new App { Id = "Test.Genie", Name = "" }); return true; }
        if (m == 0x8005) { Toasts.Fake = (int)l; return true; }
        if (m == 0x8007) { Program.Main_.TestMenu((int)w, (int)l); return true; }
#endif
        if (m == shell && Shell != null) { Shell((int)w & 0x7FFF, l); return true; }
        if (m == 0x1A && SettingsChanged != null) SettingsChanged();
        if (m == 0x7E && DisplayChanged != null) DisplayChanged();
        if (m == 0x10) { Quit(); return true; }
        return false;
    }
    public static void Post(Action a) { lock (queue) queue.Enqueue(a); Sys.PostMessage(hwnd, 0x8001, IntPtr.Zero, IntPtr.Zero); }
    public static void Every(int ms, Action a) { timers[next] = a; Sys.SetTimer(hwnd, new IntPtr(next++), (uint)ms, IntPtr.Zero); }
    public static void After(int ms, Action a) { once.Add(next); Every(ms, a); }
    public static void Quit() { Sys.PostQuitMessage(0); }
    public static void Run() { Sys.MSG m; while (Sys.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { Sys.TranslateMessage(ref m); Sys.DispatchMessage(ref m); } }
}
