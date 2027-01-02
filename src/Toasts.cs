// Notifications the Mac way: a glass card at the top right. The Windows notification lies underneath, invisible, at the
// same place. The glass lets the mouse through, so clicks, buttons and typing a reply all go to Windows itself.
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Windows.Automation;
using Windows.UI.Composition;
using D = System.Drawing;

// What is on a notification. Places are measured from the corner of its card.
class Note
{
    public class Part { public string Text; public D.Rectangle R; }
    public string App = "", Title = "", Body = ""; public D.Rectangle Card, Close, More; public List<Part> Buttons = new List<Part>(), Extra = new List<Part>(); public Part Field; public D.Bitmap Face; public bool Still;   // Still: the Windows card has stopped moving
    public string Key { get { string k = App + "\n" + Title + "\n" + Body + "\n" + Card + Still; foreach (Part p in Buttons) k += p.Text + p.R; return k; } }
}

class Banner : GlassBar
{
    readonly Label app = new Label(11.5, false, false), title = new Label(13.5, true, false), body = new Label(12.5, false, false), typed = new Label(13, false, false), shut = new Label(11, false, true), more = new Label(13, false, true);
    readonly SpriteVisual icon, glow; readonly ContainerVisual lower; readonly List<Label> texts = new List<Label>(); Note n; public bool Full; string typing = "\0"; int hot = -1;
    public Banner() : base(20, false)
    {
        int z = Gfx.Px(50); icon = Gfx.Sprite(null, 0, 0, z, z); lower = Gfx.C.CreateContainerVisual(); glow = Gfx.Sprite(null, 0, 0, 1, 1);
        foreach (Visual v in new Visual[] { lower, icon, app.V, title.V, body.V }) Content.Children.InsertAtTop(v);
    }
    public void Set(Note note, CompositionBrush pic, bool full)
    {
        bool grow = Shown && full != Full; int was = H; n = note; Full = full; icon.Brush = pic; hot = -1; typing = "\0";
        int h = full ? note.Card.Height : Gfx.Px(84); Place(note.Card.X, note.Card.Y, note.Card.Width, h); Build(); Themed();
        if (!grow) return; Gfx.Keys(Shape, "Size.Y", 230, 0, was, 1, h); foreach (Visual v in new Visual[] { icon, app.V, title.V, body.V }) Gfx.Keys(v, "Opacity", 200, 0, 0.2f, 1, 1); Gfx.Keys(lower, "Opacity", 260, 0, 0, 0.35f, 0, 1, 1);
    }
    // The same message, now with its buttons known: nothing to redraw while small.
    public void Quiet(Note note, CompositionBrush pic) { n = note; icon.Brush = pic; }
    SpriteVisual Pill(D.Rectangle r, int alpha) { return Gfx.Sprite(Gfx.Brush(Art.Fill(r.Width, r.Height, Gfx.Px(16), D.Color.FromArgb(alpha, 255, 255, 255))), r.X, r.Y, r.Width, r.Height); }
    void Build()
    {
        lower.Children.RemoveAll(); texts.Clear(); if (!Full) return;
        if (n.Field != null) { lower.Children.InsertAtTop(Pill(n.Field.R, 64)); lower.Children.InsertAtTop(typed.V); }
        foreach (Note.Part p in n.Buttons) lower.Children.InsertAtTop(Pill(p.R, 72)); glow.Opacity = 0; lower.Children.InsertAtTop(glow);
        foreach (Note.Part p in n.Buttons) { Label l = new Label(12.5, true, false); texts.Add(l); lower.Children.InsertAtTop(l.V); }
        foreach (Note.Part p in n.Extra) { Label l = new Label(11.5, false, false); texts.Add(l); lower.Children.InsertAtTop(l.V); }
        lower.Children.InsertAtTop(shut.V); lower.Children.InsertAtTop(more.V);
    }
    protected override void Themed()
    {
        if (n == null || W < 10) return; int x = Gfx.Px(74), top = Full ? Gfx.Px(26) : 0, w = W - x - Gfx.Px(16), z = Gfx.Px(50); D.Color dim = D.Color.FromArgb(190, Ink);
        icon.Offset = new Vector3(Gfx.Px(12), Gfx.Px(17) + top, 0); icon.Size = new Vector2(z, z);
        if (Full) app.Set(n.App + "  \u00B7  now", dim, W - Gfx.Px(120)).Left(Gfx.Px(16), Gfx.Px(22)); else app.Set(n.App + "  \u00B7  now", dim, w).Left(x, Gfx.Px(20));
        title.Set(n.Title, Ink, w).Left(x, Gfx.Px(Full ? 33 : 40) + top); body.Set(n.Body.Length == 0 ? " " : n.Body, D.Color.FromArgb(225, Ink), w).Left(x, Gfx.Px(Full ? 54 : 61) + top);
        if (!Full) return; int i = 0;
        foreach (Note.Part p in n.Buttons) texts[i++].Set(p.Text, Ink, p.R.Width - Gfx.Px(6)).At(p.R.X + p.R.Width / 2.0, p.R.Y + p.R.Height / 2.0);
        foreach (Note.Part p in n.Extra) texts[i++].Set(p.Text, dim, W - Gfx.Px(24)).At(p.R.X + p.R.Width / 2.0, p.R.Y + p.R.Height / 2.0);
        shut.Set("\uE711", Ink, 0).At(n.Close.X + n.Close.Width / 2.0, n.Close.Y + n.Close.Height / 2.0); more.Set("\uE712", dim, 0).At(n.More.X + n.More.Width / 2.0, n.More.Y + n.More.Height / 2.0);
        string t = typing; typing = "\0"; Typed(t == "\0" ? "" : t, false);
    }
    // Shows what is being typed into the reply box underneath.
    public void Typed(string s, bool focus)
    {
        string k = s + (focus ? "\u2502" : ""); if (n == null || n.Field == null || !Full || k == typing) return; typing = k; string show = s.Length > 30 ? "\u2026" + s.Substring(s.Length - 29) : s;
        bool empty = s.Length == 0 && !focus; typed.Set(empty ? n.Field.Text : show + (focus ? "\u2502" : ""), empty ? D.Color.FromArgb(160, Ink) : Ink, n.Field.R.Width - Gfx.Px(24)).Left(n.Field.R.X + Gfx.Px(12), n.Field.R.Y + n.Field.R.Height / 2.0);
    }
    // Lights up the button under the mouse.
    public void Point(int x, int y)
    {
        int at = -1; if (Full && n != null) { for (int i = 0; i < n.Buttons.Count; i++) if (n.Buttons[i].R.Contains(x - X, y - Y)) at = i; if (n.Close.Contains(x - X, y - Y)) at = 99; }
        if (at == hot) return; hot = at; if (at < 0) { Gfx.To(glow, "Opacity", 0, 120); return; }
        D.Rectangle r = at == 99 ? D.Rectangle.Inflate(n.Close, -Gfx.Px(6), -Gfx.Px(6)) : n.Buttons[at].R; glow.Brush = Gfx.Brush(Art.Fill(r.Width, r.Height, Gfx.Px(16), D.Color.FromArgb(80, 255, 255, 255))); glow.Offset = new Vector3(r.X, r.Y, 0); glow.Size = new Vector2(r.Width, r.Height); Gfx.To(glow, "Opacity", 1, 100);
    }
}

class Toasts
{
    const string Class = "Windows.UI.Core.CoreWindow", Name = "New notification";
    readonly Banner banner = new Banner(); Func<string, App> find; IntPtr toast, hook; uint pid; Sys.WinEvent keep; bool live, native, reading, asking, focus; int round; string shown = ""; DateTime began, read, near; Note note; CompositionSurfaceBrush picture;
    public D.Rectangle Screen; AutomationElement field;
    static readonly Dictionary<string, CompositionSurfaceBrush> letters = new Dictionary<string, CompositionSurfaceBrush>();

    public void Start(Func<string, App> f) { find = f; keep = On; Hook(); Loop.Every(4000, Hook); }
    // Listens to the one Windows process that shows notifications.
    void Hook()
    {
        IntPtr h = Sys.FindWindow(Class, Name); uint p = 0; if (h != IntPtr.Zero) Sys.GetWindowThreadProcessId(h, out p); toast = h;
        if (p == pid) return; if (hook != IntPtr.Zero) Sys.UnhookWinEvent(hook); pid = p; hook = p == 0 ? IntPtr.Zero : Sys.SetWinEventHook(0x8001, 0x8018, IntPtr.Zero, keep, p, 0, 0);
        if (p != 0) { Alpha(h, 1); ThreadPool.QueueUserWorkItem(delegate { AutomationElement x; try { Parse(h, "", out x); } catch { } }); }   // the first look is slow, so take it now
    }
    static void Alpha(IntPtr h, byte a) { long x = (long)Sys.GetLong(h, -20); if ((x & 0x80000) == 0) Sys.SetLong(h, -20, new IntPtr(x | 0x80000)); Sys.SetLayeredWindowAttributes(h, 0, a, 2); }
    // Called when the dock closes, and by the guard if it dies.
    public static void GiveBack()
    {
        IntPtr h = Sys.FindWindow(Class, Name); if (h == IntPtr.Zero) return; long x = (long)Sys.GetLong(h, -20); if ((x & 0x80000) == 0) return;
        Sys.SetLayeredWindowAttributes(h, 0, 255, 2); Sys.SetLong(h, -20, new IntPtr(x & ~0x80000L));
    }
    bool Open(out Sys.RECT r) { int cloak; r = new Sys.RECT(); if (toast == IntPtr.Zero || !Sys.IsWindowVisible(toast) || !Sys.GetWindowRect(toast, out r)) return false; Sys.DwmGetWindowAttribute(toast, 14, out cloak, 4); return r.B - r.T > 60 && (cloak == 0 || !live); }
    void On(IntPtr k, uint e, IntPtr h, int o, int c, uint th, uint time) { if (o == 0 && h == toast) Look(); }
    void Look()
    {
        Sys.RECT r; if (Screen.Width == 0 || !Open(out r)) return;
        int y = Screen.Top + Gfx.Px(18); if (r.T != y) Sys.SetWindowPos(toast, IntPtr.Zero, r.L, y, 0, 0, 0x4015);
        int cloak; Sys.DwmGetWindowAttribute(toast, 14, out cloak, 4); if (live || cloak != 0) return;
        live = true; native = focus = false; shown = ""; note = null; field = null; began = DateTime.Now; round++; Alpha(toast, 1); Read(); Quick();
    }
    // Follows the mouse closely, but only while a notification is up.
    void Quick() { int id = round; Loop.After(16, delegate { if (id != round || !live) return; Sys.POINT p; Sys.GetCursorPos(out p); Follow(p); if (live) Quick(); }); }
    public void Watch(Sys.POINT p) { }
    static string Line(string s) { return s.Replace('\r', ' ').Replace('\n', ' ').Trim(); }
    static AutomationElement rootOf; static IntPtr rootHwnd;
    static Note Parse(IntPtr h, string before, out AutomationElement edit)
    {
        edit = null; Note n = new Note(); CacheRequest c = new CacheRequest(); c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.AutomationIdProperty); c.Add(AutomationElement.ControlTypeProperty); c.Add(AutomationElement.BoundingRectangleProperty);
        AutomationElementCollection all; using (c.Activate()) { if (rootOf == null || rootHwnd != h) { rootOf = AutomationElement.FromHandle(h); rootHwnd = h; } all = rootOf.FindAll(TreeScope.Descendants, Condition.TrueCondition); } string whole = ""; D.Rectangle head = new D.Rectangle(); List<Note.Part> loose = new List<Note.Part>();
        foreach (AutomationElement e in all)
        {
            System.Windows.Rect q = e.Cached.BoundingRectangle; D.Rectangle r = q.IsEmpty || q.Width < 1 || q.Width > 4000 ? new D.Rectangle() : new D.Rectangle((int)q.X, (int)q.Y, (int)q.Width, (int)q.Height); string id = e.Cached.AutomationId, s = Line(e.Cached.Name); ControlType t = e.Cached.ControlType;
            if (id == "NormalToastView" || (t == ControlType.Window && whole == "")) { n.Card = r; whole = s; continue; }
            if (id == "SenderName") n.App = s; else if (id == "Title") n.Title = s; else if (id == "MessageText") n.Body = s; if (r.Width == 0) continue;
            r.Offset(-n.Card.X, -n.Card.Y);
            if (id == "Title") head = r; else if (id == "SenderName" || id == "MessageText") { } else if (id == "DismissButton") n.Close = r; else if (id == "SettingsButton") n.More = r;
            else if (t == ControlType.Edit) { if (n.Field == null) { n.Field = new Note.Part { Text = s, R = r }; edit = e; } } else if (t == ControlType.Button) n.Buttons.Add(new Note.Part { Text = s, R = r }); else if (t == ControlType.Text && s != "") loose.Add(new Note.Part { Text = s, R = r });
        }
        Sys.RECT w; Sys.GetWindowRect(h, out w); int side = Gfx.Px(16); D.Rectangle rest = new D.Rectangle(w.L + side, w.T + Gfx.Px(30), w.R - w.L - 2 * side, n.Card.Height); n.Still = n.Card.Width > 0 && Math.Abs(n.Card.X - rest.X) < 2;
        if (whole == "") return null; if (n.Title == "") n.Title = whole.Replace("New notification from ", ""); if (n.Title == "") return null; if (!n.Still) { n.Card = rest; n.Buttons.Clear(); n.Field = null; edit = null; return n; }
        foreach (Note.Part p in loose) if (!n.Buttons.Exists(delegate(Note.Part b) { return b.R.IntersectsWith(p.R); }) && p.R.Y > Gfx.Px(100)) n.Extra.Add(p);
        if (n.Key != before && head.X > Gfx.Px(70))   // there is a photo of the sender to the left of the name
        {
            int z = Gfx.Px(60), x = n.Card.X - w.L + Gfx.Px(16), y = n.Card.Y - w.T + head.Y - Gfx.Px(4);
            using (D.Bitmap b = new D.Bitmap(w.R - w.L, w.B - w.T, D.Imaging.PixelFormat.Format32bppRgb))
            {
                bool ok; using (D.Graphics g = D.Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); ok = Sys.PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
                if (ok && x + z <= b.Width && y + z <= b.Height) { n.Face = new D.Bitmap(z, z, D.Imaging.PixelFormat.Format32bppPArgb); using (D.Graphics g = D.Graphics.FromImage(n.Face)) using (D.TextureBrush t = new D.TextureBrush(b)) { g.SmoothingMode = D.Drawing2D.SmoothingMode.AntiAlias; t.TranslateTransform(-x, -y); g.FillEllipse(t, 1, 1, z - 2, z - 2); } }
            }
        }
        return n;
    }
    void Read()
    {
        if (reading) return; reading = true; int id = round; IntPtr h = toast; string before = shown;
        ThreadPool.QueueUserWorkItem(delegate
        {
            Note n = null; AutomationElement edit = null; for (int i = 0; i < 40 && n == null; i++) try { if (i > 0) Thread.Sleep(8); n = Parse(h, before, out edit); if (n == null) rootOf = null; } catch { rootOf = null; }
            Loop.Post(delegate { reading = false; read = DateTime.Now; if (id != round || !live) { if (live) Read(); return; } if (n != null) { field = edit; if (n.Still || note == null || !note.Still) Show(n); } });
        });
    }
    void Show(Note n)
    {
        if (native || n.Key == shown) return; bool first = shown == ""; Note note0 = note; shown = n.Key; note = n; App app = find(n.App); picture = n.Face != null ? Gfx.Brush(n.Face) : app == null ? null : Dock.IconOf(app.Id);
        if (picture == null && !letters.TryGetValue(n.App, out picture)) letters[n.App] = picture = Gfx.Brush(Art.Tile(D.Color.FromArgb(150, 190, 255), D.Color.FromArgb(80, 96, 235), n.App == "" ? "\u2022" : n.App.Substring(0, 1).ToUpper(), "Segoe UI Semibold", 66));
        bool dark = true;
        if (!first && n.Face == null && note0 != null && n.App == note0.App && n.Title == note0.Title && n.Body == note0.Body && !Ask(n) && !banner.Full) { banner.Quiet(n, picture); return; }
        if (first) { Pic p = Pic.Snap(new D.Rectangle(n.Card.X - Gfx.Px(12), Screen.Top, Math.Max(Gfx.Px(40), Screen.Right - n.Card.X + Gfx.Px(12)), Gfx.Px(560))); banner.Back(p); dark = p.Light(new D.Rectangle(n.Card.X, n.Card.Y, n.Card.Width, Gfx.Px(84))) < 0.55; }
        banner.Set(n, picture, Ask(n) || (!first && banner.Full)); if (first) { banner.SetDark(dark, true); banner.ShowSide(); }
        Sys.SetWindowPos(banner.View, toast, 0, 0, 0, 0, 0x13); if (first) Sys.SetWindowPos(banner.View, new IntPtr(-1), 0, 0, 0, 0, 0x13);
    }
    // Calls and questions show their buttons at once; a message shows them when the mouse comes near.
    static bool Ask(Note n) { return n.Buttons.Count > 0 && n.Field == null; }
    // Only when a notification cannot be read at all, so that no message is ever lost.
    void Native() { native = true; banner.HideSide(false); Alpha(toast, 255); }
    public static bool Near(D.Rectangle r, Sys.POINT p) { return D.Rectangle.Inflate(r, 4, 4).Contains(p.X, p.Y); }
#if TEST
    public static int Fake;   // a pretend mouse position, so tests never move the real one
#endif
    void Follow(Sys.POINT p)
    {
#if TEST
        if (Fake != 0) { p.X = Fake & 0xFFFF; p.Y = Fake >> 16; }
#endif
        if (!live) return; Sys.RECT r;
        if (!Open(out r)) { live = false; round++; banner.HideSide(true); if (toast != IntPtr.Zero) Alpha(toast, 1); return; }
        if (native) return; if (note == null) { if (!reading) Read(); if ((DateTime.Now - began).TotalMilliseconds > 1500) Native(); return; }
        bool over = Near(banner.Rect, p); if (over || focus) near = DateTime.Now; banner.Point(p.X, p.Y);
        if (over && !banner.Full && note.Still) banner.Set(note, picture, true); else if (banner.Full && !Ask(note) && (DateTime.Now - near).TotalMilliseconds > 700) banner.Set(note, picture, false);
        if (banner.Full && field != null) Typing(); if (!reading && (DateTime.Now - read).TotalMilliseconds > (note != null && !note.Still ? 25 : banner.Full ? 1000 : 450)) Read();   // a newer message may have replaced this one
    }
    void Typing()
    {
        if (asking) return; asking = true; int id = round; AutomationElement e = field;
        ThreadPool.QueueUserWorkItem(delegate { string s = null; bool f = false; try { s = ((ValuePattern)e.GetCurrentPattern(ValuePattern.Pattern)).Current.Value; f = e.Current.HasKeyboardFocus; } catch { } Loop.Post(delegate { asking = false; if (id != round || !live || s == null) return; focus = f; banner.Typed(Line(s), f); }); });
    }
}
