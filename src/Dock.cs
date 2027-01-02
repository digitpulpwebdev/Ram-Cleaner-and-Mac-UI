// Glassvo UI - a glass dock and menu bar for Windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Windows.UI.Composition;
using D = System.Drawing;

[assembly: AssemblyTitle("Glassvo UI")]
[assembly: AssemblyDescription("A glass dock, menu bar and Launchpad for Windows")]
[assembly: AssemblyProduct("Glassvo UI")]
[assembly: AssemblyCompany("Digitpulp")]
[assembly: AssemblyCopyright("Developed by Fizz. In collaboration with and authorised by Digitpulp.")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]   // Windows parts are loaded from Windows only, never from this folder

// Text that is redrawn only when it changes.
class Label
{
    public readonly SpriteVisual V = Gfx.C.CreateSpriteVisual(); string key; public int W, H;
    readonly float size; readonly bool bold, symbol;
    public Label(double size, bool bold, bool symbol) { this.size = (float)(size * Gfx.Scale); this.bold = bold; this.symbol = symbol; }
    public Label Set(string s, D.Color c, int maxW)
    {
        string k = s + c.ToArgb(); if (k == key) return this; key = k;
        D.Bitmap b = symbol ? Art.Symbol(s, size, c) : Art.Text(s, size, bold, c, maxW); W = b.Width; H = b.Height;
        V.Brush = Gfx.Brush(b); V.Size = new Vector2(W, H); V.CenterPoint = new Vector3(W / 2f, H / 2f, 0); return this;
    }
    public Label At(double cx, double cy) { V.Offset = new Vector3((float)Math.Round(cx - W / 2.0), (float)Math.Round(cy - H / 2.0), 0); return this; }
    public Label Left(double x, double cy) { V.Offset = new Vector3((float)Math.Round(x), (float)Math.Round(cy - H / 2.0), 0); return this; }
}

class Dock : GlassBar
{
    class Item { public App App; public ContainerVisual Box; public SpriteVisual Icon, Dot; public double Mid; public SpriteVisual Name; public string Text; public string State = ""; }
    const double A = 0.52, R = 150;   // how much icons grow, and how far from the mouse
    readonly int cell = Gfx.Px(56), icon = Gfx.Px(48), bar = Gfx.Px(64), pad = Gfx.Px(8);
    readonly List<Item> items = new List<Item>(); string key; int hover = -1, press = -1; float mouse;
    static readonly Dictionary<string, CompositionSurfaceBrush> icons = new Dictionary<string, CompositionSurfaceBrush>(StringComparer.OrdinalIgnoreCase);
    static CompositionSurfaceBrush start, dot, dotDark;
    public static CompositionSurfaceBrush IconOf(string id) { CompositionSurfaceBrush b; return icons.TryGetValue(id, out b) ? b : null; }
    public static int Reserve { get { return Gfx.Px(72); } }   // height kept free at the bottom of the screen
    public Dock() : base(20, true) { OnWall = true; P.InsertScalar("mx", 0); P.InsertScalar("hv", 0); }
    protected override int Grow { get { return (int)(A * R * Gfx.Scale / 2) + 2; } }

    // Where a point of the resting dock sits while icons near the mouse are enlarged.
    string Moved(double b)
    {
        string r = Gfx.F(R * Gfx.Scale), d = "Clamp(" + Gfx.F(b) + " - P.mx, 0 - " + r + ", " + r + ")";
        return "(" + Gfx.F(b) + " + P.hv * " + Gfx.F(A / 2) + " * (" + d + " + " + Gfx.F(R * Gfx.Scale / Math.PI) + " * Sin(" + d + " * " + Gfx.F(Math.PI / (R * Gfx.Scale)) + ")))";
    }
    double MovedNow(double b)
    {
        double r = R * Gfx.Scale, d = Math.Max(-r, Math.Min(r, b - mouse));
        return b + (Over ? A / 2 * (d + r / Math.PI * Math.Sin(Math.PI * d / r)) : 0);
    }
    int At(int x)
    {
        for (int i = 0; i < items.Count; i++) if (x >= MovedNow(items[i].Mid - cell / 2.0) && x < MovedNow(items[i].Mid + cell / 2.0)) return i;
        return -1;
    }
    void Add(App a, CompositionBrush b, string name)
    {
        Item it = new Item { App = a, Text = name, Mid = pad + cell * (items.Count + 0.5) }; string m = Moved(it.Mid), r = Gfx.F(R * Gfx.Scale);
        it.Box = Gfx.C.CreateContainerVisual(); it.Box.Size = new Vector2(icon, icon); it.Box.CenterPoint = new Vector3(icon / 2f, icon, 0); it.Box.Offset = new Vector3(0, bar - icon - Gfx.Px(9), 0);
        Gfx.Express(it.Box, "Offset.X", m + " - " + Gfx.F(icon / 2.0), P);
        string s = "1 + P.hv * " + Gfx.F(A / 2) + " * (1 + Cos(Clamp(" + Gfx.F(it.Mid) + " - P.mx, 0 - " + r + ", " + r + ") * " + Gfx.F(Math.PI / (R * Gfx.Scale)) + "))";
        Gfx.Express(it.Box, "Scale.X", s, P); Gfx.Express(it.Box, "Scale.Y", s, P);
        it.Icon = Gfx.Sprite(b, 0, 0, icon, icon); it.Icon.CenterPoint = new Vector3(icon / 2f, icon / 2f, 0); it.Box.Children.InsertAtTop(it.Icon);
        int q = Gfx.Px(5); it.Dot = Gfx.Sprite(dot, 0, bar - Gfx.Px(8), q, q); it.Dot.Opacity = 0; Gfx.Express(it.Dot, "Offset.X", m + " - " + Gfx.F(q / 2.0), P);
        Content.Children.InsertAtTop(it.Dot); Content.Children.InsertAtTop(it.Box); items.Add(it);
    }
    public void Update(D.Rectangle s, State st)
    {
        string k = ""; foreach (App a in st.Apps) k += a.Id + "|" + a.Name + "\n";
        if (k != key)
        {
            List<string> had = items.ConvertAll<string>(delegate(Item i) { return i.App == null ? "" : i.App.Id; });
            key = k; items.Clear(); Content.Children.RemoveAll(); hover = press = -1;
            if (start == null) { start = Gfx.Brush(Art.Tile(D.Color.FromArgb(250, 252, 255), D.Color.FromArgb(205, 214, 230), "pad", "", 0)); dot = Gfx.Brush(Art.Fill(16, 16, 16, D.Color.White)); dotDark = Gfx.Brush(Art.Fill(16, 16, 16, D.Color.FromArgb(40, 44, 56))); }
            Add(null, start, "Launchpad"); if (File.Exists(Program.Files) && !icons.ContainsKey(Program.FilesId)) icons[Program.FilesId] = Gfx.Brush(Art.Tile(D.Color.FromArgb(140, 214, 255), D.Color.FromArgb(24, 118, 242), "\uE8B7", "Segoe Fluent Icons", 64));
            foreach (App a in st.Apps)
            {
                CompositionSurfaceBrush b; D.Bitmap m;
                if (!icons.TryGetValue(a.Id, out b)) { if (!st.Icons.TryGetValue(a.Id, out m)) continue; b = Gfx.Brush(m); icons[a.Id] = b; }
                Add(a, b, a.Name);
                if (had.Count > 0 && !had.Contains(a.Id)) { SpriteVisual v = items[items.Count - 1].Icon; v.Scale = new Vector3(0.1f, 0.1f, 1); Gfx.Spring(v, 1); }   // a newly opened app pops in
            }
            Stretch(Moved(0), Moved(2 * pad + cell * items.Count));
        }
        int w = 2 * pad + cell * items.Count;
        Place(s.Left + (s.Width - w) / 2, s.Bottom - bar - Gfx.Px(4), w, bar);
        Stretch(Moved(0), Moved(w));
        foreach (Item it in items)
        {
            if (it.App == null) continue;
            bool run = false, front = false;
            foreach (Win v in st.Windows) if (Same(v.AppId, it.App.Id)) { run = true; if (v.Hwnd == st.Front) front = true; }
            string z = run ? front ? "front" : "run" : "off"; it.Dot.Brush = Dark ? dot : dotDark;
            if (z == it.State) continue;
            it.State = z; Gfx.To(it.Dot, "Opacity", run ? front ? 1 : 0.5f : 0, 180);
        }
    }
    protected override void Move(int x, int y, bool enter)
    {
        mouse = x; P.InsertScalar("mx", x);
        if (enter) Gfx.To(P, "hv", 1, 170);
        int i = At(x); if (i != hover) { Name(hover, false); hover = i; Name(i, true); }
    }
    protected override void Leave() { Gfx.To(P, "hv", 0, 230); Name(hover, false); hover = press = -1; }
    void Name(int i, bool on)
    {
        if (i < 0 || i >= items.Count) return; Item it = items[i];
        if (it.Name == null)
        {
            if (!on) return;
            D.Bitmap b = Art.Bubble(it.Text, Gfx.Scale); float w = b.Width, h = b.Height;
            it.Name = Gfx.Sprite(Gfx.Brush(b), 0, -Gfx.Px(24) - h, w, h); it.Name.Opacity = 0; it.Name.CenterPoint = new Vector3(w / 2, h, 0);
            Gfx.Express(it.Name, "Offset.X", Moved(it.Mid) + " - " + Gfx.F(Math.Round(w / 2)), P); Content.Children.InsertAtTop(it.Name);
        }
        Gfx.To(it.Name, "Opacity", on ? 1 : 0, on ? 120 : 90); if (on) { it.Name.Scale = new Vector3(0.8f, 0.8f, 1); Gfx.Spring(it.Name, 1); }
    }
    protected override void Down(int x, int y) { press = At(x); if (press >= 0) Gfx.Spring(items[press].Icon, 0.88f); }
    protected override void Up(int x, int y)
    {
        int i = At(x), p = press; press = -1; if (p >= 0 && p < items.Count) Gfx.Spring(items[p].Icon, 1);
        if (i < 0 || i != p) return;
        Item it = items[i]; if (it.App == null) { Program.Main_.Pad(X); return; }
        if (Program.Main_.Click(it.App)) { float up = -Gfx.Px(20); Gfx.Keys(it.Icon, "Offset.Y", 820, 0, 0, 0.22f, up, 0.45f, 0, 0.66f, up * 0.55f, 0.86f, 0, 1, 0); }   // launch bounce
    }
    protected override void Right(int x, int y) { int i = At(x); if (i == 0) WinKey.Real(); else if (i > 0) Program.Main_.AppMenu(items[i].App, X + (int)MovedNow(items[i].Mid)); }
    // Where an app's icon is on this dock, for windows flying in and out.
    public int IconX(string id) { foreach (Item i in items) if (i.App != null && Same(i.App.Id, id)) return X + (int)MovedNow(i.Mid); return -1; }
    public bool Busy { get { return Over; } }
    public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
}

// A bar or sheet with buttons that light up and grow a little under the mouse.
class ButtonBar : GlassBar
{
    class Hot { public D.Rectangle R; public Visual V; public Action Do, Over; public bool Quick, Glow; }
    readonly List<Hot> hots = new List<Hot>(); SpriteVisual glow; int hover = -1, press = -1; readonly CompositionNineGridBrush glowBrush;
    public ButtonBar(double r, double lit = 12, bool flat = false) : base(r, true, flat) { glowBrush = Gfx.C.CreateNineGridBrush(); int d = Gfx.Px(lit); glowBrush.Source = Gfx.Brush(Art.Fill(2 * d + 2, 2 * d + 2, 2 * d, D.Color.FromArgb(80, 255, 255, 255))); glowBrush.SetInsets(d); Clear(); }
    protected void Clear() { hots.Clear(); hover = press = -1; Content.Children.RemoveAll(); glow = Gfx.Sprite(glowBrush, 0, 0, 1, 1); glow.Opacity = 0; Content.Children.InsertAtBottom(glow); }
    // quick: acts when the mouse goes down, not when it is let go.
    protected void Button(int x, int y, int w, int h, Visual v, Action a, Action over = null, bool quick = false, bool lit = true) { hots.Add(new Hot { R = new D.Rectangle(x, y, w, h), V = v, Do = a, Over = over, Quick = quick, Glow = lit }); }
    protected virtual void Missed() { }
    protected Visual Put(Visual v) { Content.Children.InsertAtTop(v); return v; }
    int At(int x, int y) { for (int i = 0; i < hots.Count; i++) if (hots[i].R.Contains(x, y)) return i; return -1; }
    protected override void Move(int x, int y, bool enter)
    {
        int i = At(x, y); if (i == hover) return;
        if (hover >= 0 && hots[hover].V != null) Gfx.Spring(hots[hover].V, 1);
        if (i >= 0)
        {
            D.Rectangle r = hots[i].R;
            if (hover < 0) { glow.Offset = new Vector3(r.X, r.Y, 0); glow.Size = new Vector2(r.Width, r.Height); }
            else { Gfx.To(glow, "Offset.X", r.X, 150); Gfx.To(glow, "Offset.Y", r.Y, 150); Gfx.To(glow, "Size.X", r.Width, 150); Gfx.To(glow, "Size.Y", r.Height, 150); }
            if (hots[i].V != null) Gfx.Spring(hots[i].V, 1.13f);
        }
        Gfx.To(glow, "Opacity", i >= 0 && hots[i].Glow ? 1 : 0, 130); hover = i; if (i >= 0 && hots[i].Over != null) hots[i].Over();
    }
    protected override void Leave() { Move(-9999, -9999, false); press = -1; }
    protected override void Down(int x, int y) { press = At(x, y); if (press < 0) { Missed(); return; } if (hots[press].V != null) Gfx.Spring(hots[press].V, 0.9f); if (hots[press].Quick) { Action a = hots[press].Do; press = -1; a(); } }
    protected override void Up(int x, int y) { int i = At(x, y), p = press; press = -1; if (p >= 0 && p < hots.Count && hots[p].V != null) Gfx.Spring(hots[p].V, i == p ? 1.13f : 1); if (i >= 0 && i == p) hots[i].Do(); }
}

// Snapshot and the arrow for all tools, at the bottom right.
class ToolBar : ButtonBar
{
    readonly SpriteVisual cam, line; readonly Label arrow = new Label(14, false, true);
    public ToolBar() : base(20)
    {
        OnWall = true; int z = Gfx.Px(40); cam = Gfx.Sprite(Gfx.Brush(Art.Tile(D.Color.FromArgb(255, 150, 190), D.Color.FromArgb(240, 60, 110), "\uE722", "Segoe Fluent Icons", 62)), Gfx.Px(11), Gfx.Px(11), z, z); cam.CenterPoint = new Vector3(z / 2f, z / 2f, 0);
        line = Gfx.Sprite(Gfx.C.CreateColorBrush(Windows.UI.Color.FromArgb(70, 140, 150, 170)), Gfx.Px(61), Gfx.Px(17), 1, Gfx.Px(28)); Put(line); Put(cam); Put(arrow.V); int y = Gfx.Px(7), h = Gfx.Px(48);
        Button(Gfx.Px(7), y, Gfx.Px(49), h, cam, delegate { Program.Main_.Snapshot(); }); Button(Gfx.Px(65), y, Gfx.Px(36), h, null, delegate { Program.Main_.ToggleTools(); });
    }
    public bool Open { set { Gfx.To(arrow.V, "RotationAngleInDegrees", value ? 180 : 0, 220); } }
    public void Update(D.Rectangle s) { int w = Gfx.Px(107), h = Gfx.Px(64); if (Place(s.Right - w - Gfx.Px(16), s.Bottom - h - Gfx.Px(4), w, h)) Themed(); }
    protected override void Themed() { arrow.Set("\uE70E", Ink, 0).At(Gfx.Px(83), Gfx.Px(31)); }
}

// A glass sheet above a bar. Closes on a click elsewhere.
class Sheet : ButtonBar
{
    static readonly Dictionary<string, CompositionSurfaceBrush> tiles = new Dictionary<string, CompositionSurfaceBrush>();
    int w, y; public Action Closed; readonly List<Action> paint = new List<Action>();
    public Sheet(double round, double lit) : base(round, lit) { }
    int edge; public void Begin(int width, int pad = 12) { Clear(); paint.Clear(); slide = null; w = Gfx.Px(width); y = edge = Gfx.Px(pad); }
    // A line of a menu, with its keys at the right. Without an action it is only shown.
    public void Item(string text, string keys, Action a)
    {
        int h = Gfx.Px(26), ry = y; Label l = new Label(13, false, false), k = new Label(12, false, false); Put(l.V); Put(k.V); D.Color dim; y += h;
        paint.Add(delegate { dim = D.Color.FromArgb(150, Ink); int n = 0; if (keys != "") { k.Set(keys, dim, 0); n = k.W + Gfx.Px(14); k.Left(w - Gfx.Px(18) - k.W, ry + h / 2.0); } l.Set(text, a == null ? dim : Ink, w - Gfx.Px(36) - n).Left(Gfx.Px(18), ry + h / 2.0); });
        if (a != null) Button(Gfx.Px(6), ry, w - Gfx.Px(12), h, null, delegate { CloseSheet(); a(); });
    }
#if TEST
    public void TestClick(int x, int y) { Down(x, y); Up(x, y); }
#endif
    // A level that can be dragged, for the sound.
    class Slide { public D.Rectangle R; public Action<float> Set; public SpriteVisual Fill, Knob; public float V; } Slide slide; bool dragging;
    public void Level(string glyph, float value, Action<float> set)
    {
        int h = Gfx.Px(40), ry = y, x = Gfx.Px(52), sw = w - x - Gfx.Px(26), t = Gfx.Px(6); Label g = new Label(15, false, true); Put(g.V); paint.Add(delegate { g.Set(glyph, Ink, 0).At(Gfx.Px(32), ry + h / 2.0); });
        Put(Gfx.Sprite(Gfx.Brush(Art.Fill(sw, t, t, D.Color.FromArgb(90, 140, 150, 170))), x, ry + (h - t) / 2, sw, t)); int k = Gfx.Px(16); slide = new Slide { R = new D.Rectangle(x, ry, sw, h), Set = set, Fill = Gfx.Sprite(Gfx.Brush(Art.Fill(sw, t, t, D.Color.FromArgb(255, 40, 140, 255))), x, ry + (h - t) / 2, sw, t), Knob = Gfx.Sprite(Gfx.Brush(Art.Knob(k)), 0, ry + (h - k) / 2, k, k) }; Put(slide.Fill); Put(slide.Knob); Slid(value); y += h;
    }
    void Slid(float v) { v = Math.Max(0, Math.Min(1, v)); slide.V = v; float k = slide.Knob.Size.X; slide.Fill.Size = new Vector2(Math.Max(1, slide.R.Width * v), slide.Fill.Size.Y); slide.Knob.Offset = new Vector3(slide.R.X + slide.R.Width * v - k / 2, slide.Knob.Offset.Y, 0); }
    bool Drag(int x, int y, bool down) { if (slide == null || !(dragging || (down && D.Rectangle.Inflate(slide.R, Gfx.Px(10), 0).Contains(x, y)))) return false; dragging = true; Slid((x - slide.R.X) / (float)slide.R.Width); slide.Set(slide.V); return true; }
    protected override void Down(int x, int y) { if (!Drag(x, y, true)) base.Down(x, y); }
    protected override void Move(int x, int y, bool enter) { if (dragging && (Sys.GetAsyncKeyState(1) & 0x8000) == 0) dragging = false; if (!Drag(x, y, false)) base.Move(x, y, enter); }
    protected override void Up(int x, int y) { if (dragging) { dragging = false; return; } base.Up(x, y); }
    public void Tool(int i, string glyph, string text, D.Color c1, D.Color c2, Action a)
    {
        int cw = (w - Gfx.Px(20)) / 4, ch = Gfx.Px(88), x = Gfx.Px(10) + (i % 4) * cw, ty = y + (i / 4) * ch, z = Gfx.Px(52); CompositionSurfaceBrush b;
        if (!tiles.TryGetValue(glyph, out b)) tiles[glyph] = b = Gfx.Brush(Art.Tile(c1, c2, glyph, "Segoe Fluent Icons", 60));
        SpriteVisual v = Gfx.Sprite(b, x + (cw - z) / 2, ty + Gfx.Px(8), z, z); v.CenterPoint = new Vector3(z / 2f, z / 2f, 0); Put(v);
        Label l = new Label(11.5, false, false); Put(l.V); paint.Add(delegate { l.Set(text, Ink, cw).At(x + cw / 2.0, ty + Gfx.Px(72)); });
        Button(x, ty, cw, ch, v, delegate { CloseSheet(); a(); });
    }
    public void EndTools(int rows) { y += rows * Gfx.Px(88); }
    public void Line() { Put(Gfx.Sprite(Gfx.C.CreateColorBrush(Windows.UI.Color.FromArgb(60, 130, 140, 160)), Gfx.Px(18), y + Gfx.Px(5), w - Gfx.Px(36), 1)); y += Gfx.Px(11); }
    public void Row(string glyph, string text, Action a)
    {
        int h = Gfx.Px(36), ry = y; Label g = new Label(15, false, true), l = new Label(13, false, false); Put(g.V); Put(l.V);
        paint.Add(delegate { g.Set(glyph, Ink, 0).At(Gfx.Px(32), ry + h / 2.0); l.Set(text, Ink, w - Gfx.Px(72)).Left(Gfx.Px(54), ry + h / 2.0); });
        Button(Gfx.Px(10), y, w - Gfx.Px(20), h, null, delegate { CloseSheet(); a(); }); y += h;
    }
    protected override void Themed() { foreach (Action a in paint) a(); }
    // again: another menu was open a moment ago, so the picture of the screen taken for that one is still right.
    static Pic behind;
    public void Open(double cx, int bottom, D.Rectangle s, bool again = false)
    {
        int h = y + edge, x = (int)Math.Max(s.Left + Gfx.Px(6), Math.Min(cx - w / 2.0, s.Right - w - Gfx.Px(edge < Gfx.Px(10) ? 6 : 16))); D.Rectangle r = new D.Rectangle(x, bottom - h, w, h);
        if (!again || behind == null || behind.Area != s) behind = Pic.Snap(s); Place(r.X, r.Y, w, h); Back(behind); SetDark(behind.Light(r) < 0.6, true); Show(true);
    }
    public void OpenBelow(int left, int top, D.Rectangle s, bool again) { Open(left + w / 2.0, top + y + edge, s, again); }
    public void CloseSheet() { if (!Shown) return; Hide(true); if (Closed != null) Closed(); }
}

class State
{
    public List<App> Apps = new List<App>(); public List<Win> Windows = new List<Win>(); public IntPtr Front; public string Process = "";
    public Dictionary<string, D.Bitmap> Icons = new Dictionary<string, D.Bitmap>(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Shortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

class Controller
{
    class Set { public D.Rectangle Screen; public bool Primary, Tuck, Full, Out; public DateTime Left; public Dock Dock; public MenuBar Bar; public Strip Top, Low; public IntPtr Monitor; }
    readonly Lights lights = new Lights(); Launchpad pad; Desk desk;
    // Opens Launchpad on the screen of the dock that was clicked, or where the mouse is.
    public void Pad(int x) { tools.CloseSheet(); menu.CloseSheet(); Sys.POINT p; Sys.GetCursorPos(out p); if (x == int.MinValue) x = p.X; D.Rectangle s = sets[0].Screen; foreach (Set q in sets) if (x >= q.Screen.Left && x < q.Screen.Right) s = q.Screen; pad.Toggle(s); }
    readonly Toasts toasts = new Toasts(); readonly List<Set> sets = new List<Set>(); readonly ToolBar bar = new ToolBar(); readonly Sheet tools = new Sheet(26, 12), menu = new Sheet(12, 6); MenuBar menuOf; volatile D.Rectangle[] screens = new D.Rectangle[0]; IntPtr lastFront; readonly HashSet<IntPtr> fitted = new HashSet<IntPtr>();
    State state = new State(); volatile bool quit; Thread worker; readonly AutoResetEvent wake = new AutoResetEvent(false); Sys.WinEvent hook; 

    public void Start()
    {
        desk = new Desk(delegate { wake.Set(); }); Build(); Ram.Changed = delegate { foreach (Set x in sets) x.Bar.Memory(); }; Ram.Tick(); tools.Closed = menu.Closed = delegate { bar.Open = false; if (menuOf != null) menuOf.Open = ""; menuOf = null; };
        Loop.Shell = delegate(int what, IntPtr h) { if (what == 1) Folders.Opened(h); if (what == 2) lights.Drop(h); if (what != 6) wake.Set(); }; Loop.SettingsChanged = delegate { Wall.Dirty = true; }; if (!Lite.On) Pop.Start(Target, RaiseAll);
        Loop.Every(2000, delegate { Ram.Tick(); foreach (Set x in sets) if (x.Bar.Shown) x.Bar.Draw(); }); Loop.Every(90, Watch); toasts.Start(delegate(string n) { return state.Apps.Find(delegate(App a) { return Dock.Same(a.Name, n); }) ?? state.Apps.Find(delegate(App a) { return n.Length > 3 && a.Name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0; }); });
        pad = new Launchpad(RaiseAll); pad.Go = delegate(App a) { List<Win> l = Of(a); if (l.Count > 0) Focus(l[0].Hwnd); else Launch(a); }; if (!Lite.On) Loop.After(2500, pad.Load); WinKey.Start(delegate { Pad(int.MinValue); });
        lights.Minimise = Minimise; lights.Wake = delegate { wake.Set(); }; Loop.Minimise = Minimise; Loop.DisplayChanged = delegate { Loop.After(600, Build); };
        Update.Start();
        // Files is opened on demand from Explorer redirects; start it once, quietly, so that moment is never the slow first time.
        Loop.After(6000, delegate { try { bool have = false; foreach (Process p in Process.GetProcessesByName("Files")) try { if (string.Equals(p.MainModule.FileName, Program.Files, StringComparison.OrdinalIgnoreCase)) { have = true; break; } } catch { } if (!have) Process.Start(new ProcessStartInfo(Program.Files, "--warm") { UseShellExecute = false }); } catch (Exception e) { Program.Log(e); } });
        hook = delegate { desk.Order(); wake.Set(); Cover(); Loop.After(250, Cover); Loop.After(900, Cover); };
        Sys.SetWinEventHook(3, 3, IntPtr.Zero, hook, 0, 0, 0); Sys.SetWinEventHook(0x16, 0x17, IntPtr.Zero, hook, 0, 0, 0);
        worker = new Thread(Read) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; worker.SetApartmentState(ApartmentState.MTA); worker.Start();
    }
    void Build()
    {
        foreach (Set s in sets) { s.Dock.Close(); s.Bar.Close(); s.Top.Close(); s.Low.Close(); } sets.Clear(); lights.Clear();
        Sys.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate(IntPtr m, IntPtr a, IntPtr b, IntPtr c)
        {
            Sys.MONITOR i = new Sys.MONITOR { Size = 40 }; Sys.GetMonitorInfo(m, ref i);
            D.Rectangle s = D.Rectangle.FromLTRB(i.All.L, i.All.T, i.All.R, i.All.B); sets.Add(new Set { Monitor = m, Top = new Strip(s, true, Lights.Bar), Low = new Strip(s, false, Dock.Reserve), Screen = s, Primary = (i.Flags & 1) != 0, Dock = new Dock(), Bar = new MenuBar() }); return true;
        }, IntPtr.Zero);
        screens = sets.ConvertAll<D.Rectangle>(delegate(Set x) { return x.Screen; }).ToArray(); Wall.Dirty = true; wake.Set();
    }
    // Reads Windows in the background, so a slow Explorer never holds up the dock.
    void Read()
    {
        int n = 0; State old = state; IntPtr tray = IntPtr.Zero; DateTime hidAt = DateTime.MinValue;
        while (!quit)
        {
            try
            {
                // Explorer itself occasionally restarts on its own (a crash, waking from sleep); if its taskbar window
                // is a new one, Windows gave it back its usual place, so catch up at once instead of on the next slow look.
                IntPtr nowTray = Sys.FindWindow("Shell_TrayWnd", null); if (tray != IntPtr.Zero && nowTray != IntPtr.Zero && nowTray != tray) { Loop.Post(Build); desk.Resync(); } tray = nowTray;
                State s = new State { Icons = old.Icons, Shortcuts = old.Shortcuts, Front = Sys.GetForegroundWindow(), Apps = Pins.Get() }; Call.Look(); Net.Look(); List<Pic> wall = Call.Meeting ? null : Wall.Read(screens); s.Process = s.Front == old.Front && old.Process != "" ? old.Process : Sys.FrontApp();
                // While a window is still settling this loop can run every 160ms; asking Explorer about its taskbar
                // that often adds its own small cost for no benefit, and once in a while it is genuinely slow to
                // answer (measured 300-600ms, right as another window takes the foreground) and the next ordinary
                // look is soon enough.
                if ((DateTime.Now - hidAt).TotalMilliseconds > (Lite.On || Power.OnBattery ? 900 : 600)) { hidAt = DateTime.Now; Taskbar.Hide(); }
                s.Windows = Windows_.List(); int pinned = s.Apps.Count; State was = old;
                for (int i = s.Windows.Count - 1; i >= 0; i--)   // running apps that are not pinned, after the pinned ones
                {
                    Win w = s.Windows[i];
                    if (w.AppId == "" || s.Apps.Exists(delegate(App a) { return Dock.Same(a.Id, w.AppId); })) continue;
                    App known = old.Apps.Find(delegate(App a) { return Dock.Same(a.Id, w.AppId); });
                    // The very first window seen under an id (a fresh Chrome profile, say) can still be on its blank
                    // new-tab title; its name stuck empty forever otherwise, with nothing to show on hover.
                    if (known != null && string.IsNullOrEmpty(known.Name) && !string.IsNullOrEmpty(w.Title)) known.Name = App.NameOf(w.AppId, w.Title);
                    s.Apps.Add(known ?? new App { Id = w.AppId, Name = App.NameOf(w.AppId, w.Title) });
                }
                List<App> extra = s.Apps.GetRange(pinned, s.Apps.Count - pinned); s.Apps.RemoveRange(pinned, extra.Count);   // icons keep their places when focus changes
                foreach (App a in was.Apps) { int at = extra.IndexOf(a); if (at >= 0) { s.Apps.Add(a); extra.RemoveAt(at); } } s.Apps.AddRange(extra);
                Call.Titles(s.Windows.ConvertAll<string>(delegate(Win w) { return w.Title; })); bool quiet = Call.Meeting;
                if (n % 60 == 0) s.Shortcuts = Windows_.Shortcuts();
                foreach (App x in s.Apps)
                    if (!s.Icons.ContainsKey(x.Id))
                    {
                        string l; s.Shortcuts.TryGetValue(x.Id, out l); Dictionary<string, D.Bitmap> d = new Dictionary<string, D.Bitmap>(s.Icons, StringComparer.OrdinalIgnoreCase);
                        d[x.Id] = Art.AppIcon(x.Id, l, x.Name); s.Icons = d;
                    }
                List<Lights.Info> marks = lights.Read(s.Windows, s.Front); Desk.View table = quiet ? null : desk.Read();
                old = s; n++; Loop.Post(delegate { if (!quit) { if (wall != null) { Wall.Use(wall); foreach (Set x in sets) { x.Dock.Settle(false); x.Bar.Settle(false); } bar.Settle(false); } Apply(s, marks); Marks(marks); desk.Apply(table); } });
            }
            catch (Exception e) { Program.Log(e); }
            wake.WaitOne(Call.Meeting ? (lights.Soon ? 400 : 4000) : lights.Soon ? 160 : Call.On || Lite.On ? 3000 : 1500); if (!quit) Thread.Sleep(60);
        }
    }
    // Window buttons on the left, and the slim line they sit in when a window fills the screen.
    void Marks(List<Lights.Info> l)
    {
        List<D.Rectangle> all = new List<D.Rectangle>(), full = new List<D.Rectangle>();
        foreach (Set x in sets)
        {
            all.Add(x.Screen); if (x.Full) full.Add(x.Screen);
            Sys.MONITOR i = new Sys.MONITOR { Size = 40 }; if (Sys.GetMonitorInfo(x.Monitor, ref i)) { x.Top.Keep(true, i.Work); x.Low.Keep(!Tucked, i.Work); }
        }
        lights.Apply(Lights.On ? l : new List<Lights.Info>(), all, full);
    }
    void Apply(State s, List<Lights.Info> marks)
    {
        state = s; bool moved = s.Front != lastFront; lastFront = s.Front; Fly.Forget(delegate(IntPtr h) { return s.Windows.Exists(delegate(Win w) { return w.Hwnd == h; }); }); bool desktop; string app = FrontName(s, out desktop); string[] titles = Menus.Titles(Menus.Kind(s.Process, desktop));
        foreach (Set x in sets)
        {
            bool full = false; Lights.Info big = null;
            foreach (Win w in s.Windows)   // the front-most large window on this screen decides
            {
                D.Rectangle r = D.Rectangle.FromLTRB(w.Rect.L, w.Rect.T, w.Rect.R, w.Rect.B), i = D.Rectangle.Intersect(r, x.Screen);
                if (w.Minimized || (long)i.Width * i.Height * 2 < (long)x.Screen.Width * x.Screen.Height) continue;
                full = !w.Zoomed && r.Contains(x.Screen); if (w.Zoomed) big = marks.Find(delegate(Lights.Info m) { return m.Hwnd == w.Hwnd && !m.S.Free; }); break;
            }
            x.Full = full; x.Tuck = Tucked; if (x.Primary) toasts.Screen = x.Screen;
            if (full && !x.Out) { x.Dock.Hide(false); x.Bar.Hide(true); if (x.Primary) bar.Hide(false); continue; }   // a film, a game or a slide show has the screen to itself
            if (!full) x.Bar.Update(x.Screen, app, titles, big); Bars(x);
        }
        Fit(s); foreach (Set x in sets) { x.Dock.Raise(moved); x.Bar.Raise(moved); } bar.Raise(moved); if (moved) { tools.Raise(); menu.Raise(); }
    }
    // A window that would lie under the dock is moved up once, when it is first seen. After that it stays where people put it.
    void Fit(State s)
    {
        fitted.RemoveWhere(delegate(IntPtr h) { return !s.Windows.Exists(delegate(Win w) { return w.Hwnd == h; }); }); if (Tucked) return;
        foreach (Win w in s.Windows)
        {
            if (w.Minimized || Fly.Flying(w.Hwnd) || !fitted.Add(w.Hwnd) || w.Zoomed || ((long)Sys.GetLong(w.Hwnd, -16) & 0x40000) == 0) continue;
            foreach (Set x in sets)
            {
                D.Rectangle r = D.Rectangle.FromLTRB(w.Rect.L, w.Rect.T, w.Rect.R, w.Rect.B); int low = x.Screen.Bottom - Dock.Reserve + Gfx.Px(8), top = x.Screen.Top + Lights.Bar; if (!x.Screen.Contains(r.X + r.Width / 2, r.Y + Gfx.Px(20)) || r.Contains(x.Screen) || r.Bottom <= low) continue;
                int y = Math.Max(top, r.Y - (r.Bottom - low)), h = Math.Min(r.Height, low - y); Sys.SetWindowPos(w.Hwnd, IntPtr.Zero, r.X, y, r.Width, h, 0x4014); break;
            }
        }
    }
    void Bars(Set x)
    {
        if ((x.Tuck || x.Full) && !x.Out) { x.Dock.Hide(false); if (x.Primary && !tools.Shown) bar.Hide(false); return; }
        x.Dock.Update(x.Screen, state); x.Dock.Show(false); if (x.Primary) { bar.Update(x.Screen); bar.Show(false); }
    }
    // Brings a waiting dock up at the bottom edge, and closes sheets on a click outside.
    void Watch()
    {
        // Measured on a real PC: SetWindowRgn on the real taskbar, called every 90ms forever, sometimes took
        // 50-400ms of the main thread by itself and made the whole dock feel stuck. Only pay for it when the
        // bottom edge is actually in play (Auto-hide Dock, a full-screen app, or an open sheet, same as below).
        bool open = tools.Shown || menu.Shown, any = open; foreach (Set x in sets) any |= x.Tuck || x.Full || x.Out; if (!any) return;
        Taskbar.Hide();
        Sys.POINT p; Sys.GetCursorPos(out p);
#if TEST
        if (Toasts.Fake != 0) { p.X = (short)(Toasts.Fake & 0xFFFF); p.Y = Toasts.Fake >> 16; }
#endif
        if (open)
        {
            bool down = (Sys.GetAsyncKeyState(1) & 0x8001) != 0 | (Sys.GetAsyncKeyState(2) & 0x8001) != 0, top = sets.Exists(delegate(Set x) { return x.Bar.Contains(p.X, p.Y); });
            if (down && !tools.Contains(p.X, p.Y) && !bar.Contains(p.X, p.Y) && !top) tools.CloseSheet(); if (down && !menu.Contains(p.X, p.Y) && !top) menu.CloseSheet(); if ((Sys.GetAsyncKeyState(27) & 0x8001) != 0) CloseMenus();
        }
        foreach (Set x in sets)
        {
            if (!x.Tuck && !x.Full) { x.Out = false; continue; }
            bool here = x.Screen.Contains(p.X, p.Y);
            if (!x.Out)
            {
                if (!here || p.Y < x.Screen.Bottom - 3 || (x.Full && !Sys.CursorShown())) { x.Left = DateTime.MinValue; continue; }
                if (x.Left == DateTime.MinValue) x.Left = DateTime.Now; if (x.Full && (DateTime.Now - x.Left).TotalMilliseconds < 250) continue; x.Out = true; x.Left = DateTime.Now; Bars(x); x.Dock.Raise(); continue;
            }
            if ((here && p.Y >= x.Screen.Bottom - Gfx.Px(100)) || open) x.Left = DateTime.Now;
            else if ((DateTime.Now - x.Left).TotalMilliseconds > 350) { x.Out = false; x.Left = DateTime.MinValue; Bars(x); }
        }
    }
    static readonly string TuckFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dock-autohide.txt"); static bool Tucked = File.Exists(TuckFile);
    void ToggleTuck() { Tucked = !Tucked; try { if (Tucked) File.WriteAllText(TuckFile, "on"); else File.Delete(TuckFile); } catch { } Taskbar.Hide(); wake.Set(); }
    List<Win> Of(App a) { List<Win> l = new List<Win>(); foreach (Win w in state.Windows) if (Dock.Same(w.AppId, a.Id)) l.Add(w); return l; }
    void Focus(IntPtr h) { if (Sys.IsIconic(h)) { if (Fly.Up(h, Target(h), RaiseAll)) return; Sys.ShowWindowAsync(h, 9); } Sys.SetForegroundWindow(h); }
    void Minimise(IntPtr h) { lights.Drop(h); if (Call.Meeting || Lite.On) Sys.ShowWindowAsync(h, 6); else Fly.Down(h, Target(h), RaiseAll); }
    // The app in front, by the name on its dock icon.
    static string FrontName(State s, out bool desktop)
    {
        Win w = s.Windows.Find(delegate(Win a) { return a.Hwnd == s.Front; });
        // An "Open" or "Save" box, or any other dialog, belongs to the app that raised it, even when that dialog's
        // own window is not one we track: look at who owns it before giving up and calling it the desktop.
        if (w == null) { IntPtr owner = Sys.GetWindow(s.Front, 4); if (owner != IntPtr.Zero) w = s.Windows.Find(delegate(Win a) { return a.Hwnd == owner; }); }
        desktop = w == null || w.Minimized; if (desktop) return "Desktop"; App p = s.Apps.Find(delegate(App a) { return Dock.Same(a.Id, w.AppId); }); string n = p == null ? w.Title : p.Name; return n == "File Explorer" ? "Files" : n.EndsWith(" - Chrome") ? "Google Chrome" : n;
    }
    public void CloseMenus() { tools.CloseSheet(); menu.CloseSheet(); }
    public void Settings(string page) { CloseMenus(); Run(page); }
    public void Notices() { CloseMenus(); Loop.After(60, delegate { Sys.Keys(0x5B, (byte)(Sys.Win11 ? 0x4E : 0x41)); }); }
    public void WindowButton(Lights.Info i, int at) { CloseMenus(); lights.Do(i, at); Loop.After(120, delegate { wake.Set(); }); }
    // Presses keys for the app that was in front when the menu opened.
    void Press(IntPtr to, string keys) { byte[] k = Menus.Keys(keys); if (Sys.GetForegroundWindow() != to) { WinKey.Nudge(); Sys.SetForegroundWindow(to); } Loop.After(90, delegate { if (Sys.GetForegroundWindow() == to) Sys.Keys(k); }); }
    // name: "*" the PC, "@" the app, "+..." one of the signs at the right, else a menu of the app.
    public void OpenMenu(MenuBar b, string name, int x, int w)
    {
        bool same = menuOf == b && b.Open == name, again = menuOf == b && (menu.Shown || tools.Shown); CloseMenus(); if (same) return;
        Set at = sets.Find(delegate(Set q) { return q.Bar == b; }); if (at == null) return; int top = at.Screen.Top + Lights.Bar + Gfx.Px(4);
        if (name == "+find") { Pad(at.Screen.Left + 1); return; }
        if (name == "+control") { Tools(at.Screen, x + w / 2.0, top, true, again); menuOf = b; b.Open = name; return; }
        bool desktop; string app = FrontName(state, out desktop), kind = Menus.Kind(state.Process, desktop); IntPtr front = state.Front; Win win = state.Windows.Find(delegate(Win a) { return a.Hwnd == front; }); App me = win == null ? null : state.Apps.Find(delegate(App a) { return Dock.Same(a.Id, win.AppId); }); List<Win> mine = me == null ? win == null ? new List<Win>() : new List<Win> { win } : Of(me);
        if (name == "*") PcMenu(at);
        else if (name == "+sound") { menu.Begin(270, 6); menu.Item("Sound", "", null); if (Sound.Level >= 0) menu.Level(Sound.Glyph, Sound.Mute ? 0 : Sound.Level, delegate(float v) { Sound.Set(v); }); menu.Line(); menu.Item(Sound.Mute ? "Turn Sound On" : "Mute", "", delegate { Sound.Quiet(!Sound.Mute); }); menu.Item("Sound Settings...", "", delegate { Run("ms-settings:sound"); }); }
        else if (name == "+net") { menu.Begin(240, 6); menu.Item(Net.Wireless ? "Wi-Fi: Connected" : Net.Glyph == "\uE839" ? "Ethernet: Connected" : "Not Connected", "", null); menu.Line(); menu.Item("Show Networks", "", delegate { Run("ms-availablenetworks:"); }); menu.Item("Network Settings...", "", delegate { Run("ms-settings:network"); }); }
        else if (name == "@")
        {
            menu.Begin(240, 6); if (desktop) { menu.Item("Tidy Up Desktop", "", delegate { Desk.TidyUp(); wake.Set(); }); menu.Item("Change Wallpaper...", "", delegate { Run("ms-settings:personalization-background"); }); Wallpapers(); }
            else { menu.Item("Hide " + Short(app), "", delegate { foreach (Win v in mine) if (!v.Minimized) Minimise(v.Hwnd); }); menu.Item("Hide Others", "", delegate { foreach (Win v in state.Windows) if (!mine.Contains(v) && !v.Minimized) Sys.ShowWindowAsync(v.Hwnd, 6); }); menu.Line(); menu.Item("Quit " + Short(app), "", delegate { foreach (Win v in mine) { lights.Drop(v.Hwnd); Pop.Close(v.Hwnd); } }); }
        }
        else
        {
            menu.Begin(name == "Window" ? 320 : 280, 6); bool locked = kind != "desktop" && Sys.Admin(front) && Menus.Lines(kind, name) != ""; if (locked) menu.Item("Windows locks administrator apps", "", null); if (!locked) foreach (string line in Menus.Lines(kind, name).Split(';')) { if (line == "") continue; if (line == "-") { menu.Line(); continue; } string[] p = line.Split('|'); string keys = p[1]; if (p[0].StartsWith("New Private") && state.Process.Equals("firefox", StringComparison.OrdinalIgnoreCase)) keys = "Ctrl+Shift+P"; menu.Item(p[0], keys.Replace("Plus", "+").Replace("Minus", "\u2212"), delegate { Press(front, keys); }); }
            if (name == "File" && kind == "desktop") { menu.Item("New Files Window", "", delegate { Launch(new App { Id = Program.FilesId }); }); menu.Item("Take a Screenshot", "Win+Shift+S", Snapshot); }
            if (name == "File" && kind == "app") { menu.Line(); menu.Item("Close Window", "Alt+F4", delegate { lights.Drop(front); Pop.Close(front); }); }
            if (name == "View" && kind == "desktop") menu.Item("Tidy Up Desktop", "", delegate { Desk.TidyUp(); wake.Set(); });
            if (name == "Go") { if (kind != "desktop") menu.Line(); foreach (KeyValuePair<string, string> f in Places) { string to = f.Value; menu.Item(f.Key, "", delegate { Show(to); }); } }
            if (name == "Window")
            {
                if (win != null && !win.Minimized) { menu.Item("Minimize", "", delegate { Minimise(front); }); menu.Item("Zoom", "", delegate { Sys.ShowWindowAsync(front, Sys.IsZoomed(front) ? 9 : 3); }); menu.Item("Left Half", "Win+Left", delegate { Press(front, "Win+Left"); }); menu.Item("Right Half", "Win+Right", delegate { Press(front, "Win+Right"); }); if (sets.Count > 1) menu.Item("Move to Other Screen", "Win+Shift+Right", delegate { Press(front, "Win+Shift+Right"); }); menu.Line(); }
                menu.Item("Show Desktop", "Win+D", delegate { Sys.Keys(0x5B, 0x44); }); menu.Item("All Windows", "Win+Tab", delegate { Sys.Keys(0x5B, 0x09); }); List<Win> l = mine.Count > 0 ? mine : state.Windows; if (l.Count > 0) menu.Line(); for (int i = 0; i < l.Count && i < 12; i++) { Win v = l[i]; menu.Item((v.Hwnd == front ? "\u2713  " : "") + v.Title, "", delegate { Focus(v.Hwnd); }); }
            }
            if (name == "Help") { menu.Item("Search Apps", "Win", delegate { Pad(at.Screen.Left + 1); }); if (kind != "desktop") menu.Item(Short(app) + " Help", "F1", delegate { Press(front, "F1"); }); menu.Line(); menu.Item("Glassvo UI on GitHub", "", delegate { Run(Program.Home); }); }
        }
        Forget(); menu.OpenBelow(name[0] == '+' ? x + w - Gfx.Px(name == "+sound" ? 270 : 240) : x, top, at.Screen, again); menuOf = b; b.Open = name;
    }
#if TEST
    static readonly string[] names = { "*", "@", "+control", "+sound", "+net", "File", "Edit", "View", "History", "Window", "Help", "Go", "Bookmarks" };
    public void TestMenu(int screen, int which) { if (which < 0) { CloseMenus(); return; } if (which >= 1000) { (tools.Shown ? tools : menu).TestClick(which / 10000, which % 10000); return; } MenuBar b = sets[screen].Bar; b.Press(names[which]); }
#endif
    static string Short(string s) { return s.Length > 24 ? s.Substring(0, 23) + "\u2026" : s; }
    static readonly Dictionary<string, string> Places = new Dictionary<string, string> { { "Home", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }, { "Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }, { "Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) }, { "Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads") }, { "Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }, { "Videos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) } };
    static void Show(string folder) { ThreadPool.QueueUserWorkItem(delegate { try { Sys.AllowSetForegroundWindow(-1); Process.Start(File.Exists(Program.Files) ? Program.Files : "explorer.exe", Folders.Quote(folder)); } catch (Exception e) { Program.Log(e); } }); }
    // A handful of our own wallpapers in the box, neither macOS's nor Windows' own look.
    static readonly string WallDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wallpapers");
    void Wallpapers()
    {
        if (!Directory.Exists(WallDir)) return; string[] files = Directory.GetFiles(WallDir, "*.jpg"); Array.Sort(files); if (files.Length == 0) return;
        menu.Line(); foreach (string f in files) { string path = f, name = Path.GetFileNameWithoutExtension(f); menu.Item("Wallpaper: " + char.ToUpper(name[0]) + name.Substring(1), "", delegate { Wall.Set(path); }); }
    }
    // The same handful of wallpapers, opened as their own small list from the control centre.
    void OpenWallpapers(D.Rectangle s, double cx, int y, bool below, bool again)
    {
        if (!Directory.Exists(WallDir)) return; string[] files = Directory.GetFiles(WallDir, "*.jpg"); Array.Sort(files); if (files.Length == 0) return;
        tools.CloseSheet(); menu.Begin(220, 6); foreach (string f in files) { string path = f, name = Path.GetFileNameWithoutExtension(f); menu.Item(char.ToUpper(name[0]) + name.Substring(1), "", delegate { Wall.Set(path); }); }
        Forget(); if (below) menu.OpenBelow((int)cx - Gfx.Px(110), y, s, again); else menu.Open(cx, y, s);
    }
    void PcMenu(Set x)
    {
        menu.Begin(250, 6);
        menu.Item("About This PC", "", delegate { Run("ms-settings:about"); }); menu.Item("System Settings...", "", delegate { Run("ms-settings:"); }); menu.Item("App Store...", "", delegate { Run("ms-windows-store:"); }); menu.Line();
        menu.Item("Clean Memory", "", delegate { Ram.Clean(false); }); menu.Item("Force Quit...", "", delegate { Run("taskmgr.exe"); }); menu.Line();
        menu.Item("Sleep", "", delegate { Launchpad.Sleep(); }); menu.Item("Restart...", "", delegate { Loop.After(220, delegate { Sure(x, "Restart Now", "/r"); }); }); menu.Item("Shut Down...", "", delegate { Loop.After(220, delegate { Sure(x, "Shut Down Now", "/s"); }); }); menu.Line();
        menu.Item("Lock Screen", "Win+L", delegate { Launchpad.Lock(); });
    }
    void Sure(Set x, string text, string how)
    {
        menu.Begin(230, 6); menu.Item(text, "", delegate { Launchpad.Power(how); }); menu.Item("Cancel", "", delegate { }); Forget(); menu.OpenBelow(x.Screen.Left + Gfx.Px(8), x.Screen.Top + Lights.Bar + Gfx.Px(4), x.Screen, false);
    }
    static readonly uint own = (uint)Process.GetCurrentProcess().Id;
    public bool FullScreen { get { return sets.Exists(delegate(Set x) { return x.Full; }); } }
    // The window in front takes a whole screen and stays on top: the screenshot tool, for one. Its buttons are at the very top, so the bars go below it.
    void Cover()
    {
        IntPtr f = Sys.GetForegroundWindow(), under = IntPtr.Zero; uint pid, other;
        if (Covers(f, out pid) && pid != own) { under = f; for (IntPtr n = Sys.GetWindow(f, 2); n != IntPtr.Zero; n = Sys.GetWindow(n, 2)) if (Covers(n, out other) && other == pid) under = n; }
        if (under == GlassBar.Below) return; GlassBar.Below = under; RaiseAll(); tools.Raise(); menu.Raise();
    }
    bool Covers(IntPtr h, out uint pid)
    {
        pid = 0; Sys.RECT r; if (h == IntPtr.Zero || !Sys.IsWindowVisible(h) || ((long)Sys.GetLong(h, -20) & 8) == 0 || !Sys.GetWindowRect(h, out r)) return false; Sys.GetWindowThreadProcessId(h, out pid);
        D.Rectangle a = D.Rectangle.FromLTRB(r.L, r.T, r.R, r.B); return Array.Exists(screens, delegate(D.Rectangle s) { return a.Contains(s); });
    }
    void RaiseAll() { foreach (Set x in sets) { x.Dock.Raise(); x.Bar.Raise(); } bar.Raise(); }
    public void Refresh() { wake.Set(); }
    // The point a window flies to: its icon on the dock of the screen it is on.
    D.Point Target(IntPtr h)
    {
        Win w = state.Windows.Find(delegate(Win a) { return a.Hwnd == h; }); Sys.RECT r; Sys.GetWindowRect(h, out r); Set at = sets[0]; int cx = (r.L + r.R) / 2;
        foreach (Set s in sets) if (r.L < -20000 ? s.Primary : cx >= s.Screen.Left && cx < s.Screen.Right) at = s;
        Sys.POINT p; Sys.GetCursorPos(out p); if (r.L < -20000) foreach (Set s in sets) if (s.Screen.Contains(p.X, p.Y)) at = s;
        int x = w == null ? -1 : at.Dock.IconX(w.AppId); return new D.Point(x == -1 ? at.Screen.Left + at.Screen.Width / 2 : x, at.Screen.Bottom - Gfx.Px(36));
    }
    // Brings the app forward, steps through its windows, or minimises it. True when it had to be started.
    public bool Click(App a)
    {
        List<Win> l = Of(a); if (l.Count == 0) { Launch(a); return true; }
        foreach (Win w in l) if (Fly.Flying(w.Hwnd)) { Fly.Turn(w.Hwnd); return false; }
        IntPtr front = Sys.GetForegroundWindow();
#if TEST
        if (l[0].Title == "genie-test" && !Sys.IsIconic(l[0].Hwnd)) front = l[0].Hwnd;   // posted clicks may not take focus as real ones do
#endif
        if (l[0].Hwnd != front) Focus(l[0].Hwnd); else if (l.Count > 1) Focus(l[l.Count - 1].Hwnd); else Minimise(l[0].Hwnd);
        return false;
    }
    void Launch(App a)
    {
        string l; state.Shortcuts.TryGetValue(a.Id, out l);
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                if (Dock.Same(a.Id, Program.FilesId) && File.Exists(Program.Files)) { Sys.AllowSetForegroundWindow(-1); if (!Folders.Send("", "")) Process.Start(Program.Files); }   // Files is probably already open (it is pre-warmed); no need to pay for a whole new process just to tell it so
                else if (l != null) Process.Start(l);
                else if (a.Id.StartsWith("Chrome.UserData.Profile")) Process.Start("chrome.exe", "--profile-directory=\"Profile " + a.Id.Substring(23) + "\"");
                else try { Process.Start(new ProcessStartInfo("shell:AppsFolder\\" + a.Id) { UseShellExecute = true }); } catch { Process.Start("explorer.exe", "shell:AppsFolder\\" + a.Id); }
            }
            catch (Exception e) { Program.Log(e); }
        });
    }
    public void AppMenu(App a, int x)
    {
        Set at = sets[0]; foreach (Set s in sets) if (x >= s.Screen.Left && x < s.Screen.Right) at = s;
        tools.CloseSheet(); menu.CloseSheet(); menu.Begin(250, 8); List<Win> l = Of(a);
        foreach (Win w in l) { Win v = w; menu.Row("\uE737", v.Title, delegate { Focus(v.Hwnd); }); }
        if (l.Count > 0) menu.Line();
        menu.Row(l.Count > 0 ? "\uE710" : "\uE8A7", l.Count > 0 ? "New Window" : "Open", delegate { Launch(a); });
        menu.Row(Pins.Has(a.Id) ? "\uE77A" : "\uE718", Pins.Has(a.Id) ? "Remove from Dock" : "Keep in Dock", delegate { Pins.Toggle(a); wake.Set(); });
        if (l.Count > 0) menu.Row("\uE711", "Quit", delegate { foreach (Win w in l) { lights.Drop(w.Hwnd); Pop.Close(w.Hwnd); } });
        Forget(); menu.Open(x, at.Dock.Rect.Y - Gfx.Px(26), at.Screen);
    }
    static void Forget() { Sys.GetAsyncKeyState(1); Sys.GetAsyncKeyState(2); }
    public void Snapshot() { tools.CloseSheet(); Loop.After(220, delegate { try { Process.Start("ms-screenclip:"); } catch { Sys.Keys(0x5B, 0x10, 0x53); } }); }
    static void Run(string f) { ThreadPool.QueueUserWorkItem(delegate { try { Process.Start(f); } catch (Exception e) { Program.Log(e); } }); }
    static D.Color Rgb(int v) { return D.Color.FromArgb(255, D.Color.FromArgb(v)); }
    public void ToggleTools()
    {
        if (tools.Shown) { CloseMenus(); return; } menu.CloseSheet(); D.Rectangle s = new D.Rectangle(); foreach (Set x in sets) if (x.Primary) s = x.Screen;
        Tools(s, bar.Rect.X + bar.Rect.Width / 2.0, bar.Rect.Y - Gfx.Px(10), false, false); bar.Open = true;
    }
    // The control centre: from the bar at the bottom right, or from the menu bar.
    void Tools(D.Rectangle s, double cx, int y, bool below, bool again)
    {
        tools.Begin(348);
        tools.Tool(0, "\uE722", "Screenshot", Rgb(0xFF96BE), Rgb(0xF03C6E), Snapshot);
        tools.Tool(1, "\uE714", "Record", Rgb(0xFF9A8A), Rgb(0xE8353B), delegate { Loop.After(220, delegate { if (Sys.Win11) Sys.Keys(0x5B, 0x10, 0x52); else Sys.Keys(0x5B, 0x47); }); });
        tools.Tool(2, "\uE767", "Sound & Wi-Fi", Rgb(0x8ADCFF), Rgb(0x1E82F0), delegate { Sys.Keys(0x5B, 0x41); });
        tools.Tool(3, "\uEA8F", "Notifications", Rgb(0xFFD67A), Rgb(0xFF8A1E), Notices);
        tools.Tool(4, "\uE8B7", "Files", Rgb(0x8FC4FF), Rgb(0x3C64F0), delegate { Launch(new App { Id = Program.FilesId }); });
        tools.Tool(5, "\uE9D9", "Task Manager", Rgb(0x8CF0B4), Rgb(0x14A86E), delegate { Run("taskmgr.exe"); });
        tools.Tool(6, "\uE8EF", "Calculator", Rgb(0xD2B4FF), Rgb(0x7D46E6), delegate { Run("calc.exe"); });
        tools.Tool(7, "\uE713", "Settings", Rgb(0xC3CDDC), Rgb(0x64728C), delegate { Run("ms-settings:"); });
        tools.EndTools(2); tools.Line(); if (Sound.Level >= 0) { tools.Level(Sound.Glyph, Sound.Mute ? 0 : Sound.Level, delegate(float v) { Sound.Set(v); }); tools.Line(); }
        tools.Row("\uEB9F", "Wallpapers", delegate { OpenWallpapers(s, cx, y, below, again); });
        tools.Row("\uE71D", "Hidden Icons", delegate { Loop.After(200, delegate { Sys.Keys(0x5B, 0x42); Loop.After(350, delegate { Sys.Keys(0x0D); Loop.After(250, LiftTray); Loop.After(600, LiftTray); }); }); });
        tools.Row(Ram.Auto ? "\uE73D" : "\uE739", "Auto-clean RAM", delegate { Ram.Auto = !Ram.Auto; });
        tools.Row(Lights.On ? "\uE73D" : "\uE739", "Window Buttons on the Left", delegate { Lights.On = !Lights.On; wake.Set(); });
        tools.Row(Desk.On ? "\uE73D" : "\uE739", "Glass Desktop Icons", delegate { Desk.On = !Desk.On; wake.Set(); });
        tools.Row(Folders.On ? "\uE73D" : "\uE739", "Open Folders in Files", delegate { Folders.On = !Folders.On; });
        tools.Row(WinKey.On ? "\uE73D" : "\uE739", "Windows Key Opens Launchpad", delegate { WinKey.On = !WinKey.On; });
        tools.Row(Tucked ? "\uE73D" : "\uE739", "Auto-hide Dock", ToggleTuck);
        if (!Lite.On) tools.Row(Pop.On_ ? "\uE73D" : "\uE739", "Window Open Animation", delegate { Pop.On_ = !Pop.On_; });
        tools.Row(Program.AutoStart ? "\uE73D" : "\uE739", "Start with Windows", delegate { Program.AutoStart = !Program.AutoStart; });
        tools.Row(Update.On ? "\uE73D" : "\uE739", "Automatic Updates", delegate { Update.On = !Update.On; });
        tools.Row("\uE895", "Check for Updates", delegate { Update.Check(true, false); });
        tools.Row("\uE7E8", "Quit Glassvo UI", Loop.Quit); Forget(); if (below) tools.OpenBelow((int)cx - Gfx.Px(174), y, s, again); else tools.Open(cx, y, s);
    }
    // Windows opens its box of hidden icons where its own taskbar would be; move it above the RAM bar.
    void LiftTray()
    {
        IntPtr h = Sys.FindWindow(Sys.Win11 ? "TopLevelWindowForOverflowXamlIsland" : "NotifyIconOverflowWindow", null); Sys.RECT r;
        if (h == IntPtr.Zero || !Sys.IsWindowVisible(h) || !Sys.GetWindowRect(h, out r)) return;
        int y = bar.Rect.Y - Gfx.Px(8) - (r.B - r.T); if (r.T > y) Sys.SetWindowPos(h, IntPtr.Zero, r.L, y, 0, 0, 0x1 | 0x4 | 0x10);
    }
    public void Stop() { quit = true; WinKey.End(); wake.Set(); if (worker != null) worker.Join(2000); lights.Clear(); desk.Close(); foreach (Set x in sets) { x.Top.Remove(); x.Low.Remove(); } }
}

static class Program
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string Dir = AppDomain.CurrentDomain.BaseDirectory, Exe = Assembly.GetExecutingAssembly().Location; public static readonly string Me = Path.GetFileNameWithoutExtension(Exe);   // the name it was installed under
    static readonly HashSet<string> logged = new HashSet<string>(); public static Controller Main_;
    public const string Home = "https://github.com/digitpulpwebdev/Ram-Cleaner-and-Mac-UI"; public const string FilesId = "Microsoft.Windows.Explorer"; public static readonly string Files = Path.Combine(Dir, "Files.exe");
    public static void Log(Exception e)   // each different error once
    {
        lock (logged) if (logged.Count < 30 && logged.Add(e.Message)) try { File.AppendAllText(Path.Combine(Dir, "errors.txt"), DateTime.Now + " " + e + "\r\n"); } catch { }
    }
    // This install belongs to this PC: a folder copied to another one does not run.
    public static string Seal()
    {
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
        using (System.Security.Cryptography.SHA256 h = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes("Glassvo UI|" + (k == null ? "" : Convert.ToString(k.GetValue("MachineGuid")))))).Replace("-", "");
    }
#if !TEST
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr owner, string text, string title, uint kind);
    static bool Sealed() { try { return File.ReadAllText(Path.Combine(Dir, "seal.dat")).Trim() == Seal(); } catch { return false; } }
#endif
    public static bool AutoStart
    {
        get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Me) != null; }
        set { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if (value) k.SetValue(Me, "\"" + Exe + "\""); else k.DeleteValue(Me, false); }
    }
    [STAThread]
    static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs a) { Exception x = a.ExceptionObject as Exception; if (x != null) Log(x); };
        try { Begin(args); } catch (Exception e) { Failed(e); }   // even a part of Windows that is not there gets a message
    }
    static void Failed(Exception e)
    {
        Log(e);
#if !TEST
        MessageBox(IntPtr.Zero, "Glassvo UI could not start on this PC.\n\n" + e.GetType().Name + ": " + e.Message + "\n\nPlease send a picture of this message. The details are in errors.txt in\n" + Dir, "Glassvo UI", 0x10);
#endif
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Begin(string[] args)
    {
        Sys.SetProcessDPIAware();
        if (args.Length == 3 && args[0] == "--guard")   // gives the taskbar back if the dock ever dies
        {
            try { using (Process p = Process.GetProcessById(int.Parse(args[1]))) { Sys.EmptyWorkingSet(Process.GetCurrentProcess().Handle); p.WaitForExit(); } } catch { }
            Taskbar.Restore(args[2] == "1"); string back = Path.Combine(Dir, "last-restart.txt");
            // The dock removes this file when it is closed on purpose. Still there: it crashed, so start it again, but not over and over.
            if (File.Exists(Path.Combine(Dir, "taskbar-was-autohide.txt")) && (!File.Exists(back) || (DateTime.Now - File.GetLastWriteTime(back)).TotalSeconds > 60))
                try { File.WriteAllText(back, DateTime.Now.ToString()); Thread.Sleep(500); Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false }); } catch (Exception e) { Log(e); }
            return;
        }
#if TEST
        if (args.Length == 2 && args[0] == "--say") { Desk.Say(args[1]); return; }
#endif
        if (args.Length == 1 && args[0] == "--restore-desktop") { try { Desk.PutBack(); } catch (Exception e) { Log(e); } return; }
#if !TEST
        if (!Sealed()) { if (MessageBox(IntPtr.Zero, "This copy of Glassvo UI was not installed on this PC.\n\nPlease download it from GitHub and install it. Open the page now?", "Glassvo UI", 0x44) == 6) try { Process.Start(Home); } catch (Exception e) { Log(e); } return; }
#endif
        bool first;
        using (Mutex m = new Mutex(true, "RamCleanerWidget", out first))
        {
            if (!first) return;
            bool hidden = Taskbar.AutoHide; string flag = Path.Combine(Dir, "taskbar-was-autohide.txt");
            try { if (File.Exists(flag)) hidden = File.ReadAllText(flag) == "1"; else File.WriteAllText(flag, hidden ? "1" : "0"); } catch { }
            Process.Start(new ProcessStartInfo(Exe, "--guard " + Process.GetCurrentProcess().Id + " " + (hidden ? "1" : "0")) { UseShellExecute = false });
            bool running = false;
            try
            {
                IntPtr dc = Sys.GetDC(IntPtr.Zero); Gfx.Scale = Sys.GetDeviceCaps(dc, 88) / 96f;
#if TEST
                if (File.Exists(Path.Combine(Dir, "test-scale.txt"))) Gfx.Scale = float.Parse(File.ReadAllText(Path.Combine(Dir, "test-scale.txt")), System.Globalization.CultureInfo.InvariantCulture);
#endif
                Sys.ReleaseDC(IntPtr.Zero, dc);
                Gfx.Init(); Loop.Init(); Main_ = new Controller(); Main_.Start(); running = true; Loop.Run();
            }
            catch (Exception e) { if (running) Log(e); else { Taskbar.Restore(hidden); Failed(e); } }
            if (Main_ != null) try { Main_.Stop(); } catch (Exception e) { Log(e); }
            Taskbar.Restore(hidden); try { File.Delete(flag); } catch { }
            Process.GetCurrentProcess().Kill();   // everything is given back; skip the graphics teardown, which can fault
        }
    }
}
