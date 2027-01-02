// Frosted glass without a live blur: a small blurred picture of what lies behind, made once. Bars that rest on the
// desktop use the wallpaper; menus use the screen as it was when they opened. Nothing is redrawn while a video plays.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using D = System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class Pic
{
    public D.Rectangle Area; public CompositionSurfaceBrush Brush; public string Key; D.Bitmap small; readonly byte[] lum; readonly int w, h;
    public const int K = 8;   // the picture is this many times smaller than the screen
    public Pic(D.Bitmap b, D.Rectangle area)
    {
        Area = area; small = b; w = b.Width; h = b.Height; lum = new byte[w * h]; BitmapData d = b.LockBits(new D.Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); byte[] p = new byte[d.Stride * h]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * d.Stride + x * 4; lum[y * w + x] = (byte)((p[i] * 11 + p[i + 1] * 59 + p[i + 2] * 30) / 100); }
    }
    public CompositionSurfaceBrush Get() { if (Brush == null) { Brush = Gfx.Brush(small); small = null; } return Brush; }   // main thread only
    // Average brightness behind a part of the screen, 0 to 1.
    public double Light(D.Rectangle r)
    {
        int x0 = Math.Max(0, (r.X - Area.X) / K), y0 = Math.Max(0, (r.Y - Area.Y) / K), x1 = Math.Min(w, (r.Right - Area.X) / K + 1), y1 = Math.Min(h, (r.Bottom - Area.Y) / K + 1); long t = 0, n = 0;
        for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { t += lum[y * w + x]; n++; } return n == 0 ? 0.3 : t / (255.0 * n);
    }
    // Three quick box blurs are as smooth as a real one. Colours come out a little stronger, as behind real frosted glass.
    static void Box(int[] a, int[] o, int w, int h, int r)
    {
        for (int y = 0; y < h; y++) { int s = 0, i = y * w; for (int x = -r; x <= r; x++) s += a[i + Math.Max(0, Math.Min(w - 1, x))]; for (int x = 0; x < w; x++) { o[i + x] = s / (2 * r + 1); s += a[i + Math.Min(w - 1, x + r + 1)] - a[i + Math.Max(0, x - r)]; } }
        for (int x = 0; x < w; x++) { int s = 0; for (int y = -r; y <= r; y++) s += o[Math.Max(0, Math.Min(h - 1, y)) * w + x]; for (int y = 0; y < h; y++) { a[y * w + x] = s / (2 * r + 1); s += o[Math.Min(h - 1, y + r + 1) * w + x] - o[Math.Max(0, y - r) * w + x]; } }
    }
    public static D.Bitmap Blur(D.Bitmap b, int r)
    {
        int w = b.Width, h = b.Height; BitmapData d = b.LockBits(new D.Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb); byte[] p = new byte[d.Stride * h]; Marshal.Copy(d.Scan0, p, 0, p.Length); int[][] c = new int[3][]; int[] t = new int[w * h];
        for (int k = 0; k < 3; k++) { c[k] = new int[w * h]; for (int i = 0; i < w * h; i++) c[k][i] = p[i * 4 + k] << 6; for (int n = 0; n < 3; n++) Box(c[k], t, w, h, r); }
        for (int i = 0; i < w * h; i++) { double B = c[0][i] / 64.0, G = c[1][i] / 64.0, R = c[2][i] / 64.0, m = R * .3 + G * .59 + B * .11; p[i * 4] = Byte(m + (B - m) * 1.3); p[i * 4 + 1] = Byte(m + (G - m) * 1.3); p[i * 4 + 2] = Byte(m + (R - m) * 1.3); p[i * 4 + 3] = 255; }
        Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d); return b;
    }
    static byte Byte(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
    // The screen as it is right now.
    public static Pic Snap(D.Rectangle r)
    {
        D.Bitmap b = new D.Bitmap(Math.Max(2, r.Width / K), Math.Max(2, r.Height / K), PixelFormat.Format32bppPArgb);
        using (D.Graphics g = D.Graphics.FromImage(b)) { IntPtr d = g.GetHdc(), s = Sys.GetDC(IntPtr.Zero); Sys.SetStretchBltMode(d, 4); Sys.StretchBlt(d, 0, 0, b.Width, b.Height, s, r.X, r.Y, r.Width, r.Height, 0x00CC0020); Sys.ReleaseDC(IntPtr.Zero, s); g.ReleaseHdc(d); }
        return new Pic(Blur(b, 3), r);
    }
}

// The wallpaper of each screen, blurred. Read again only when it changes.
static class Wall
{
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] string w); [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] out string w);
        [PreserveSig] int GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string m); [PreserveSig] int GetMonitorDevicePathCount(out uint n); [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string m, out Sys.RECT r);
        void SetBackgroundColor(uint c); [PreserveSig] int GetBackgroundColor(out uint c); void SetPosition(int p); [PreserveSig] int GetPosition(out int p);
    }
    static List<Pic> all = new List<Pic>(); static DateTime looked; public static volatile bool Dirty = true;
    // One of our own wallpapers, chosen from the desktop's menu; null for every monitor.
    public static void Set(string file)
    {
        try { IDesktopWallpaper w = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))); w.SetWallpaper(null, file); Marshal.ReleaseComObject(w); Dirty = true; }
        catch (Exception e) { Program.Log(e); }
    }
    public static Pic For(D.Rectangle r) { foreach (Pic p in all) if (p.Area.Contains(r.X + r.Width / 2, r.Y + Math.Max(0, r.Height / 2))) return p; return null; }
    public static void Use(List<Pic> l) { all = l; }
    static string Stamp(string f) { try { return f + File.GetLastWriteTimeUtc(f).Ticks; } catch { return f; } }
    // Background thread. Returns null when nothing changed.
    public static List<Pic> Read(D.Rectangle[] screens)
    {
        if (screens.Length == 0 || (!Dirty && (DateTime.Now - looked).TotalSeconds < 20)) return null; Dirty = false; looked = DateTime.Now;
        string kept = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"); int pos = 4; uint back = 0; Dictionary<D.Rectangle, string> files = new Dictionary<D.Rectangle, string>();
        try
        {
            IDesktopWallpaper w = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))); uint n; w.GetPosition(out pos); w.GetBackgroundColor(out back); w.GetMonitorDevicePathCount(out n);
            for (uint i = 0; i < n; i++) { string m, f; Sys.RECT r; if (w.GetMonitorDevicePathAt(i, out m) == 0 && w.GetMonitorRECT(m, out r) == 0 && w.GetWallpaper(m, out f) == 0) files[D.Rectangle.FromLTRB(r.L, r.T, r.R, r.B)] = f ?? ""; }
            Marshal.ReleaseComObject(w);
        }
        catch (Exception e) { Program.Log(e); }
#if TEST
        string pretend = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-wall.txt"); if (File.Exists(pretend)) foreach (D.Rectangle s in screens) files[s] = File.ReadAllText(pretend).Trim();
#endif
        List<Pic> l = new List<Pic>(); bool fresh = false; D.Rectangle whole = screens[0]; foreach (D.Rectangle s in screens) whole = D.Rectangle.Union(whole, s);
        foreach (D.Rectangle s in screens)
        {
            string f; if (!files.TryGetValue(s, out f)) f = kept; if (f != "" && !File.Exists(f)) f = kept; string key = Stamp(f) + "|" + pos + "|" + back + "|" + s + whole; Pic old = all.Find(delegate(Pic p) { return p.Key == key; });
            if (old != null) { l.Add(old); continue; } fresh = true; l.Add(new Pic(Draw(f, kept, s, whole, pos, back), s) { Key = key });
        }
        return fresh || l.Count != all.Count ? l : null;
    }
    static D.Bitmap Draw(string f, string kept, D.Rectangle s, D.Rectangle whole, int pos, uint back)
    {
        D.Bitmap b = new D.Bitmap(Math.Max(2, s.Width / Pic.K), Math.Max(2, s.Height / Pic.K), PixelFormat.Format32bppPArgb);
        using (D.Graphics g = D.Graphics.FromImage(b))
        {
            g.Clear(D.Color.FromArgb((int)(back & 255), (int)(back >> 8 & 255), (int)(back >> 16 & 255))); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half;
            foreach (string file in new string[] { f, kept })
                try
                {
                    if (file == "") break; using (FileStream z = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (D.Image i = D.Image.FromStream(z, false, false))
                    {
                        D.Rectangle a = pos == 5 ? whole : s; double kx = a.Width / (double)i.Width, ky = a.Height / (double)i.Height, k = pos == 4 || pos == 5 ? Math.Max(kx, ky) : pos == 3 ? Math.Min(kx, ky) : 1; if (pos != 2) kx = ky = k; double w = i.Width * kx, h = i.Height * ky;
                        g.DrawImage(i, new D.RectangleF((float)((a.X + (a.Width - w) / 2 - s.X) / Pic.K), (float)((a.Y + (a.Height - h) / 2 - s.Y) / Pic.K), (float)(w / Pic.K), (float)(h / Pic.K)));
                    }
                    break;
                }
                catch (Exception) { }   // a kind of picture that cannot be read here: use Windows' own copy, or the plain colour
        }
        return Pic.Blur(b, 3);
    }
}
