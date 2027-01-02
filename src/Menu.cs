// The menu bar at the top of every screen: the app in front with its menus at the left, the state of the PC at the
// right. The menus press the same keys a person would, so they work in every app and nothing is changed inside it.
using System;
using System.Collections.Generic;
using System.Numerics;
using Windows.UI.Composition;
using D = System.Drawing;

class MenuBar : ButtonBar
{
    readonly Dictionary<string, Label> labels = new Dictionary<string, Label>(); string key = "", app = "Desktop"; string[] titles = new string[0]; public D.Rectangle Screen; Lights.Info big;
    static CompositionSurfaceBrush[] dots; SpriteVisual[] dot; bool signs; static readonly Dictionary<bool, CompositionSurfaceBrush> marks = new Dictionary<bool, CompositionSurfaceBrush>();
    readonly ShapeVisual ring; readonly CompositionEllipseGeometry arc; readonly CompositionSpriteShape track, stroke; int ramX, ramW; bool turning; public string Open = "";
    public MenuBar() : base(0, 6, true)
    {
        OnWall = true; Compositor c = Gfx.C; int d = Gfx.Px(14); float t = 2.3f * Gfx.Scale; ring = c.CreateShapeVisual(); ring.Size = new Vector2(d, d); ring.CenterPoint = new Vector3(d / 2f, d / 2f, 0);
        arc = c.CreateEllipseGeometry(); arc.Center = new Vector2(d / 2f); arc.Radius = new Vector2(d / 2f - t / 2); CompositionEllipseGeometry full = c.CreateEllipseGeometry(); full.Center = arc.Center; full.Radius = arc.Radius;
        track = c.CreateSpriteShape(full); track.StrokeThickness = t; track.StrokeBrush = c.CreateColorBrush(Windows.UI.Color.FromArgb(90, 140, 150, 170)); stroke = c.CreateSpriteShape(arc); stroke.StrokeThickness = t; stroke.StrokeStartCap = stroke.StrokeEndCap = CompositionStrokeCap.Round; stroke.CenterPoint = arc.Center; stroke.RotationAngleInDegrees = -90;
        ring.Shapes.Add(track); ring.Shapes.Add(stroke);
    }
    Label L(string slot, double size, bool bold, bool symbol) { Label l; if (!labels.TryGetValue(slot, out l)) labels[slot] = l = new Label(size, bold, symbol); return l; }
    // big: a window filling the screen whose own title line has no room for the three buttons; they are shown here then.
    public void Update(D.Rectangle s, string app, string[] titles, Lights.Info big)
    {
        Screen = s; this.app = app; this.titles = titles; this.big = big; Place(s.Left, s.Top, s.Width, Lights.Bar); Draw(); Show(true);
    }
    protected override void Themed() { key = ""; if (W > 0) Draw(); }
    static string Time { get { return DateTime.Now.ToString("ddd MMM d   h:mm tt", System.Globalization.CultureInfo.InvariantCulture); } }
    public void Draw()
    {
        string full; string battery = Power.Glyph(out full), now = Time, k = app + string.Join(",", titles) + (big == null ? "" : big.Hwnd + "" + big.Min + big.Max) + battery + full + now + Net.Glyph + Sound.Glyph + W + Dark; if (k == key || W == 0) return; key = k; Clear(); double mid = H / 2.0; int x = Gfx.Px(10), pad = Gfx.Px(9), h = H - Gfx.Px(4), y = Gfx.Px(2); D.Color ink = Ink;
        dot = null; if (big != null)
        {
            int z = Gfx.Px(13); if (dots == null) { dots = new CompositionSurfaceBrush[7]; for (int i = 0; i < 3; i++) { dots[i] = Gfx.Brush(Art.Dot(i, z, false, true)); dots[i + 3] = Gfx.Brush(Art.Dot(i, z, true, true)); } dots[6] = Gfx.Brush(Art.Dot(0, z, false, false)); }
            dot = new SpriteVisual[3]; Lights.Info w = big; signs = false;
            for (int i = 0; i < 3; i++) { int n = i; bool able = i == 0 || (i == 1 ? w.Min : w.Max); SpriteVisual v = dot[i] = Gfx.Sprite(dots[able ? i : 6], x + Gfx.Px(4), (H - z) / 2, z, z); v.CenterPoint = new Vector3(z / 2f, z / 2f, 0); Put(v); Button(x, y, Gfx.Px(20), h, v, delegate { Program.Main_.WindowButton(w, n); }, delegate { Signs(true); }, false, false); x += Gfx.Px(20); } x += Gfx.Px(8);
        }
        CompositionSurfaceBrush m; if (!marks.TryGetValue(Dark, out m)) marks[Dark] = m = Gfx.Brush(Art.Mark(Gfx.Px(15), ink)); int q = Gfx.Px(15); Put(Gfx.Sprite(m, x + Gfx.Px(8), (H - q) / 2, q, q)); Title("*", x, Gfx.Px(31), y, h); x += Gfx.Px(31);
        // Right end first, so that the menus know how much room is left.
        int r = W - Gfx.Px(8); Label t = L("time", 14, true, false).Set(now, ink, 0); r -= t.W + 2 * pad; Put(t.Left(r + pad, mid).V); Button(r, y, t.W + 2 * pad, h, null, delegate { Program.Main_.Notices(); }, null, false, true);
        r = Icon("cc", "\uE9E9", 14, r, y, h, ink, "+control"); r = Icon("find", "\uE721", 13, r, y, h, ink, "+find"); if (Net.Glyph != "") r = Icon("net", Net.Glyph, 14, r, y, h, ink, "+net"); r = Icon("sound", Sound.Glyph, 15, r, y, h, ink, "+sound");
        if (battery != "") { Label g = L("bat", 17, false, true).Set(battery, ink, 0), p = L("bat%", 13, true, false).Set(full, ink, 0); int w = g.W + p.W + Gfx.Px(20); r -= w; Put(p.Left(r + Gfx.Px(7), mid).V); Put(g.Left(r + p.W + Gfx.Px(12), mid).V); Button(r, y, w, h, null, delegate { Program.Main_.Settings("ms-settings:powersleep"); }, null, false, true); }
        ramW = Gfx.Px(66); r -= ramW; ramX = r; ring.Offset = new Vector3(r + Gfx.Px(9), (int)((H - ring.Size.Y) / 2), 0); Put(ring); Put(L("ram", 13, true, false).V); Button(r, y, ramW, h, null, delegate { Ram.Clean(false); }, null, false, true); Memory();
        Label a = L("app", 14, true, false).Set(app, ink, Gfx.Px(220)); if (x + a.W + 2 * pad < r) { Put(a.Left(x + pad, mid).V); Title("@", x, a.W + 2 * pad, y, h); x += a.W + 2 * pad; }
        for (int i = 0; i < titles.Length; i++) { Label l = L("m" + i, 14, false, false).Set(titles[i], ink, 0); int w = l.W + 2 * pad; if (x + w > r - Gfx.Px(10)) break; Put(l.Left(x + pad, mid).V); Title(titles[i], x, w, y, h); x += w; }
    }
    int Icon(string slot, string glyph, double size, int r, int y, int h, D.Color ink, string menu)
    {
        int w = Gfx.Px(32); r -= w; Label l = L(slot, size + 1, false, true).Set(glyph, ink, 0); Put(l.At(r + w / 2.0, H / 2.0).V); Title(menu, r, w, y, h); return r;
    }
    // A menu opens when the mouse goes down on it, and the next one when the mouse moves along, as people expect.
#if TEST
    readonly Dictionary<string, int> places = new Dictionary<string, int>(); public void Press(string n) { int x; if (places.TryGetValue(n, out x)) Down(x + 5, H / 2); }
#endif
    void Title(string name, int x, int w, int y, int h)
    {
#if TEST
        places[name] = x;
#endif
        Button(x, y, w, h, null, delegate { Program.Main_.OpenMenu(this, name, Screen.Left + x, w); }, delegate { if (Open != "" && Open != name && name != "+find") Program.Main_.OpenMenu(this, name, Screen.Left + x, w); }, true, true);
    }
    void Signs(bool on) { if (dot == null || big == null || on == signs) return; signs = on; for (int i = 0; i < 3; i++) if (i == 0 || (i == 1 ? big.Min : big.Max)) dot[i].Brush = dots[on ? i + 3 : i]; }
    protected override void Move(int x, int y, bool enter) { base.Move(x, y, enter); if (dot != null && x > Gfx.Px(74)) Signs(false); }
    protected override void Leave() { base.Leave(); Signs(false); }
    protected override void Missed() { Program.Main_.CloseMenus(); }
    public void Memory()
    {
        if (ramW == 0) return; L("ram", 13, true, false).Set(Ram.Text == "" ? "\u2026" : Ram.Text, Ink, 0).Left(ramX + Gfx.Px(28), H / 2.0); uint p = Ram.Load;
        stroke.StrokeBrush = Gfx.C.CreateColorBrush(p >= 90 ? Windows.UI.Color.FromArgb(255, 255, 86, 80) : p >= 80 ? Windows.UI.Color.FromArgb(255, 255, 170, 50) : Windows.UI.Color.FromArgb(255, 48, 190, 255)); Gfx.To(arc, "TrimEnd", Ram.Busy ? 0.28f : p / 100f, 400);
        if (Ram.Busy == turning) return; turning = Ram.Busy; if (!turning) { ring.StopAnimation("RotationAngleInDegrees"); ring.RotationAngleInDegrees = 0; return; }
        ScalarKeyFrameAnimation a = Gfx.C.CreateScalarKeyFrameAnimation(); a.InsertKeyFrame(0, 0); a.InsertKeyFrame(1, 360, Gfx.C.CreateLinearEasingFunction()); a.Duration = TimeSpan.FromMilliseconds(750); a.IterationBehavior = AnimationIterationBehavior.Forever; ring.StartAnimation("RotationAngleInDegrees", a);
    }
}

// Which menus an app has, and the keys behind each line.
static class Menus
{
    static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "chrome", "msedge", "brave", "firefox", "opera", "vivaldi" };
    public static string Kind(string process, bool desktop) { return desktop ? "desktop" : Browsers.Contains(process) ? "browser" : process.Equals("explorer", StringComparison.OrdinalIgnoreCase) || process.Equals("Files", StringComparison.OrdinalIgnoreCase) ? "files" : "app"; }
    static readonly string[] B = { "File", "Edit", "View", "History", "Bookmarks", "Tab", "Window", "Help" }, F = { "File", "Edit", "View", "Go", "Window", "Help" }, A = { "File", "Edit", "View", "Window", "Help" };
    public static string[] Titles(string kind) { return kind == "browser" ? B : kind == "app" ? A : F; }
    const string Edit = "Undo|Ctrl+Z;Redo|Ctrl+Y;-;Cut|Ctrl+X;Copy|Ctrl+C;Paste|Ctrl+V;Select All|Ctrl+A;-;Find...|Ctrl+F;Emoji & Symbols|Win+.;Clipboard History|Win+V";
    public static string Lines(string kind, string title)
    {
        switch (kind + "/" + title)
        {
            case "browser/File": return "New Tab|Ctrl+T;New Window|Ctrl+N;New Private Window|Ctrl+Shift+N;Open File...|Ctrl+O;-;Close Tab|Ctrl+W;Save Page As...|Ctrl+S;Print...|Ctrl+P";
            case "browser/View": return "Reload|Ctrl+R;-;Zoom In|Ctrl+Plus;Zoom Out|Ctrl+Minus;Actual Size|Ctrl+0;-;Full Screen|F11";
            case "browser/History": return "Back|Alt+Left;Forward|Alt+Right;Home|Alt+Home;-;Reopen Closed Tab|Ctrl+Shift+T;Downloads|Ctrl+J;Show All History|Ctrl+H";
            case "browser/Bookmarks": return "Bookmark This Tab...|Ctrl+D;Bookmarks Bar|Ctrl+Shift+B;Bookmark Manager|Ctrl+Shift+O";
            case "browser/Tab": return "Next Tab|Ctrl+Tab;Previous Tab|Ctrl+Shift+Tab;-;First Tab|Ctrl+1;Last Tab|Ctrl+9";
            case "files/File": return "New Window|Ctrl+N;New Folder|Ctrl+Shift+N;Get Info|Alt+Enter;-;Rename|F2;Close Window|Ctrl+W";
            case "files/View": return "Refresh|F5";
            case "files/Go": return "Back|Alt+Left;Forward|Alt+Right;Enclosing Folder|Alt+Up";
            case "desktop/View": return "Refresh|F5";
            case "app/File": return "New|Ctrl+N;Open...|Ctrl+O;-;Save|Ctrl+S;Print...|Ctrl+P";
            case "app/View": return "Zoom In|Ctrl+Plus;Zoom Out|Ctrl+Minus;Actual Size|Ctrl+0;-;Full Screen|F11";
        }
        return title == "Edit" ? Edit : "";
    }
    public static byte[] Keys(string s)
    {
        List<byte> l = new List<byte>(); foreach (string p in s.Split('+')) l.Add(Key(p)); return l.ToArray();
    }
    static byte Key(string p)
    {
        switch (p) { case "Ctrl": return 0x11; case "Shift": return 0x10; case "Alt": return 0x12; case "Win": return 0x5B; case "Tab": return 0x09; case "Enter": return 0x0D; case "Left": return 0x25; case "Up": return 0x26; case "Right": return 0x27; case "Home": return 0x24; case "Plus": return 0xBB; case "Minus": return 0xBD; case ".": return 0xBE; }
        int n; return p.Length > 1 && p[0] == 'F' && int.TryParse(p.Substring(1), out n) ? (byte)(0x6F + n) : (byte)p[0];
    }
}
