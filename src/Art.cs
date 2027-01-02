// Bitmaps: glossy glass icons, text, shadow and sheen. Each is drawn once and then lives on the GPU.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

static class Art
{
    public const int N = 144;   // icon bitmap size; large enough for the biggest hover size
    static Bitmap New(int w, int h) { return new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb); }
    static Graphics On(Bitmap b)
    {
        Graphics g = Graphics.FromImage(b); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.TextContrast = 2; return g;
    }
    static Color A(int a, Color c) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c); }
    static Color Mix(Color a, Color b, double t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    // The macOS icon outline.
    static GraphicsPath Squircle(float x, float y, float s)
    {
        PointF[] p = new PointF[160]; double r = s / 2, n = 2 / 5.0;
        for (int i = 0; i < p.Length; i++)
        {
            double t = 2 * Math.PI * i / p.Length, c = Math.Cos(t), d = Math.Sin(t);
            p[i] = new PointF((float)(x + r + r * Math.Sign(c) * Math.Pow(Math.Abs(c), n)), (float)(y + r + r * Math.Sign(d) * Math.Pow(Math.Abs(d), n)));
        }
        GraphicsPath g = new GraphicsPath(); g.AddPolygon(p); return g;
    }
    public static GraphicsPath Round(RectangleF r, float d)
    {
        GraphicsPath p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    // Icons are drawn large, then reduced once with a good filter so the GPU keeps their edges smooth.
    static Bitmap Fine(Bitmap b)
    {
        using (b) { Bitmap o = New(96, 96); using (Graphics g = On(o)) using (ImageAttributes a = new ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(b, new Rectangle(0, 0, 96, 96), 0, 0, N, N, GraphicsUnit.Pixel, a); } return o; }
    }
    static readonly RectangleF Box = new RectangleF(9, 6, N - 18, N - 18);
    static void SoftShadow(Graphics g)
    {
        for (int i = 5; i >= 1; i--) using (GraphicsPath p = Squircle(Box.X - i, Box.Y - i + 4, Box.Width + 2 * i)) using (SolidBrush b = new SolidBrush(Color.FromArgb(9, 0, 0, 20))) g.FillPath(b, p);
    }
    // Light on the glass: bright top, clear middle, a little glow at the bottom, and a lit edge.
    static void Gloss(Graphics g)
    {
        using (GraphicsPath p = Squircle(Box.X, Box.Y, Box.Width))
        {
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, Box.Y - 1, N, Box.Height + 2), Color.White, Color.White, 90f))
            {
                b.InterpolationColors = new ColorBlend { Colors = new Color[] { Color.FromArgb(70, 255, 255, 255), Color.FromArgb(24, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(46, 255, 255, 255) }, Positions = new float[] { 0, 0.3f, 0.52f, 0.75f, 1 } };
                g.FillPath(b, p);
            }
            using (GraphicsPath e = Squircle(Box.X + 1.5f, Box.Y + 1.5f, Box.Width - 3))
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, Box.Y - 1, N, Box.Height + 2), Color.FromArgb(235, 255, 255, 255), Color.FromArgb(70, 255, 255, 255), 90f))
            using (Pen n = new Pen(b, 2.6f)) g.DrawPath(n, e);
        }
    }
    public static Bitmap Tile(Color top, Color bottom, string glyph, string font, float size)
    {
        Bitmap b = New(N, N);
        using (Graphics g = On(b))
        {
            SoftShadow(g);
            using (GraphicsPath p = Squircle(Box.X, Box.Y, Box.Width)) using (LinearGradientBrush f = new LinearGradientBrush(new RectangleF(0, Box.Y - 1, N, Box.Height + 2), A(225, top), A(235, bottom), 90f)) g.FillPath(f, p);
            Gloss(g);
            if (glyph == "pad")
            {
                Color[] c = { Color.FromArgb(255, 95, 87), Color.FromArgb(255, 170, 50), Color.FromArgb(255, 214, 60), Color.FromArgb(60, 210, 110), Color.FromArgb(50, 200, 220), Color.FromArgb(70, 140, 255), Color.FromArgb(150, 110, 255), Color.FromArgb(255, 110, 190), Color.FromArgb(150, 165, 190) };
                for (int i = 0; i < 9; i++) using (SolidBrush w = new SolidBrush(c[i])) using (GraphicsPath q = Round(new RectangleF(Box.X + 25 + (i % 3) * 28, Box.Y + 25 + (i / 3) * 28, 23, 23), 13)) g.FillPath(w, q);
            }
            else if (glyph == "start") using (SolidBrush w = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
                    for (int i = 0; i < 4; i++) using (GraphicsPath q = Round(new RectangleF(Box.X + 32 + (i % 2) * 33, Box.Y + 32 + (i / 2) * 33, 29, 29), 13)) g.FillPath(w, q);
            else Glyph(g, glyph, font, size, Color.FromArgb(250, 255, 255, 255), Box.X + Box.Width / 2, Box.Y + Box.Height / 2);
        }
        return Fine(b);
    }
    static void Glyph(Graphics g, string s, string font, float size, Color c, float cx, float cy)
    {
        using (GraphicsPath p = new GraphicsPath()) using (FontFamily f = Family(font)) using (SolidBrush b = new SolidBrush(c))
        {
            p.AddString(s, f, (int)FontStyle.Regular, size, PointF.Empty, StringFormat.GenericTypographic); RectangleF r = p.GetBounds();
            using (Matrix m = new Matrix()) { m.Translate(cx - r.X - r.Width / 2, cy - r.Y - r.Height / 2); p.Transform(m); }
            g.FillPath(b, p);
        }
    }
    static FontFamily Family(string n) { try { return new FontFamily(n); } catch { return new FontFamily(n.Contains("Icons") ? "Segoe MDL2 Assets" : "Segoe UI"); } }

    // Any app icon as a coloured glass tile. Square icons fill the tile, others sit on frosted glass in their own colour.
    public static Bitmap AppIcon(string id, string shortcut, string name, bool fill = true)
    {
        int w = 0, h = 0; byte[] p = shortcut != null ? Sys.IconPixels(shortcut, 256, out w, out h) : null;
        if (p == null) p = Sys.IconPixels("shell:AppsFolder\\" + id, 256, out w, out h);
        if (p == null) return Tile(Color.FromArgb(120, 170, 255), Color.FromArgb(70, 100, 230), name.Length > 0 ? name.Substring(0, 1).ToUpper() : "?", "Segoe UI Semibold", 66);
        int l = w, t = h, r = -1, b = -1; double cr = 0, cg = 0, cb = 0, sum = 0; long solid = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4; int a = p[i + 3]; if (a < 110) continue;
                if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y; solid++;
                double k = 255.0 / a, B = Math.Min(255, p[i] * k), G = Math.Min(255, p[i + 1] * k), R = Math.Min(255, p[i + 2] * k), s = Math.Max(R, Math.Max(G, B)) - Math.Min(R, Math.Min(G, B));
                cr += R * s; cg += G * s; cb += B * s; sum += s;
            }
        if (r < l) return Tile(Color.Silver, Color.Gray, "?", "Segoe UI Semibold", 66);
        Color main = sum > solid * 14 ? Color.FromArgb((int)(cr / sum), (int)(cg / sum), (int)(cb / sum)) : Color.FromArgb(150, 165, 190);
        int bw = r - l + 1, bh = b - t + 1; bool tile = fill && solid > 0.86 * bw * bh && Math.Abs(bw - bh) < 0.12 * bw;
        Bitmap o = New(N, N); GCHandle pin = GCHandle.Alloc(p, GCHandleType.Pinned);
        try
        {
            using (Bitmap src = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject())) using (Graphics g = On(o)) using (GraphicsPath sq = Squircle(Box.X, Box.Y, Box.Width))
            {
                SoftShadow(g);
                if (tile)
                {
                    using (Bitmap full = New(N, N))
                    {
                        using (Graphics q = On(full)) { q.Clear(A(235, Mix(main, Color.Black, 0.1))); float s = Box.Width * 1.09f, d = (Box.Width - s) / 2; q.DrawImage(src, new RectangleF(Box.X + d, Box.Y + d, s, s), new RectangleF(l, t, bw, bh), GraphicsUnit.Pixel); }
                        using (TextureBrush f = new TextureBrush(full)) g.FillPath(f, sq);
                    }
                    Gloss(g);
                }
                else
                {
                    using (LinearGradientBrush f = new LinearGradientBrush(new RectangleF(0, Box.Y - 1, N, Box.Height + 2), A(252, Mix(Color.White, main, 0.04)), A(245, Mix(Color.White, main, 0.20)), 90f)) g.FillPath(f, sq);
                    Gloss(g);
                    float s = Box.Width * 0.77f / Math.Max(bw, bh);
                    g.DrawImage(src, new RectangleF(Box.X + (Box.Width - bw * s) / 2, Box.Y + (Box.Height - bh * s) / 2, bw * s, bh * s), new RectangleF(l, t, bw, bh), GraphicsUnit.Pixel);
                }
            }
        }
        finally { pin.Free(); }
        return Fine(o);
    }
    // The same tile with nothing shining through, to lie over a Windows icon.
    public static Bitmap Solid(Bitmap b)
    {
        using (b) { Bitmap o = New(b.Width, b.Height); float k = b.Width / (float)N; using (Graphics g = On(o)) { using (GraphicsPath p = Squircle((Box.X + 0.7f) * k, (Box.Y + 0.7f) * k, (Box.Width - 1.4f) * k)) using (LinearGradientBrush f = new LinearGradientBrush(new RectangleF(0, 0, b.Width, b.Height), Color.FromArgb(246, 248, 252), Color.FromArgb(196, 204, 220), 90f)) g.FillPath(f, p); g.DrawImage(b, 0, 0, b.Width, b.Height); } return o; }
    }
    public static Bitmap Text(string s, float px, bool bold, Color c, int maxW)
    {
        using (FontFamily f = Family(bold ? "Segoe UI Semibold" : "Segoe UI")) using (Font n = new Font(f, px, FontStyle.Regular, GraphicsUnit.Pixel)) return Draw(s, n, c, maxW);
    }
    public static Bitmap Symbol(string s, float px, Color c) { using (FontFamily f = Family("Segoe Fluent Icons")) using (Font n = new Font(f, px, FontStyle.Regular, GraphicsUnit.Pixel)) return Draw(s, n, c, 0); }
    static Bitmap Draw(string s, Font n, Color c, int maxW)
    {
        SizeF z; using (Bitmap t = New(1, 1)) using (Graphics g = On(t)) z = g.MeasureString(s, n, 4000, StringFormat.GenericTypographic);
        int w = (int)Math.Ceiling(z.Width) + 2; if (maxW > 0 && w > maxW) w = maxW;
        Bitmap b = New(w, (int)Math.Ceiling(z.Height));
        using (Graphics g = On(b)) using (SolidBrush f = new SolidBrush(c)) using (StringFormat o = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(s, n, f, new RectangleF(1, 0, w, b.Height), o);
        return b;
    }
    public static Bitmap Bubble(string s, float k)
    {
        using (Bitmap t = Text(s, 12.5f * k, true, Color.White, (int)(260 * k)))
        {
            int px = (int)(12 * k), py = (int)(6 * k); Bitmap b = New(t.Width + 2 * px, t.Height + 2 * py);
            using (Graphics g = On(b)) using (GraphicsPath p = Round(new RectangleF(0.5f, 0.5f, b.Width - 1, b.Height - 1), b.Height * 0.72f)) using (SolidBrush f = new SolidBrush(Color.FromArgb(215, 38, 41, 52))) using (Pen e = new Pen(Color.FromArgb(90, 255, 255, 255))) { g.FillPath(f, p); g.DrawPath(e, p); g.DrawImageUnscaled(t, px, py); }
            return b;
        }
    }
    public static Bitmap Shadow(int radius, int m)
    {
        int s = 2 * (radius + m) + 4; Bitmap b = New(s, s);
        for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                double c = radius + m, dx = Math.Max(0, Math.Max(c - x, x - (s - 1 - c))), dy = Math.Max(0, Math.Max(c - y, y - (s - 1 - c))), d = Math.Sqrt(dx * dx + dy * dy) - radius;
                double a = d < -2 ? 0 : Math.Pow(Math.Max(0, 1 - Math.Max(0, d) / m), 2.4) * 62;   // hollow, so the glass stays clear
                b.SetPixel(x, y, Color.FromArgb((int)a, 8, 12, 30));
            }
        return b;
    }
    public static Bitmap Sheen()
    {
        Bitmap b = New(4, 64);
        for (int y = 0; y < 64; y++) { double t = y / 63.0, a = 78 * Math.Pow(1 - Math.Min(1, t / 0.62), 1.6) + 26 * Math.Pow(Math.Max(0, (t - 0.7) / 0.3), 2); for (int x = 0; x < 4; x++) b.SetPixel(x, y, Color.FromArgb((int)a, 255, 255, 255)); }
        return b;
    }
    public static Bitmap Fill(int w, int h, float d, Color c) { Bitmap b = New(w, h); using (Graphics g = On(b)) using (GraphicsPath p = Round(new RectangleF(0, 0, w, h), d)) using (SolidBrush f = new SolidBrush(c)) g.FillPath(f, p); return b; }
    public static Bitmap Knob(int z) { Bitmap b = New(z, z); using (Graphics g = On(b)) { using (SolidBrush f = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(f, 0, 0, z - .5f, z - .5f); g.FillEllipse(Brushes.White, 1, 1, z - 2.5f, z - 2.5f); } return b; }
    // The mark of the app: a pane of glass with light falling across it.
    public static Bitmap Mark(int z, Color c)
    {
        int k = 4, n = z * k; using (Bitmap b = New(n, n))
        {
            using (Graphics g = On(b)) using (GraphicsPath p = Squircle(n * .04f, n * .04f, n * .92f)) using (SolidBrush f = new SolidBrush(c))
            {
                g.FillPath(f, p); g.CompositingMode = CompositingMode.SourceCopy; using (Pen q = new Pen(Color.Transparent, n * .105f)) g.DrawLine(q, n * .02f, n * .72f, n * .72f, n * .02f); using (Pen q = new Pen(Color.Transparent, n * .05f)) g.DrawLine(q, n * .18f, n * .86f, n * .86f, n * .18f);
            }
            Bitmap o = New(z, z); using (Graphics g = On(o)) g.DrawImage(b, 0, 0, z, z); return o;
        }
    }
    static readonly int[] Colours = { 0xFF5F57, 0xFEBC2E, 0x28C840 };
    // A red, yellow or green window button.
    public static Bitmap Dot(int i, int z, bool sign, bool able)
    {
        Bitmap b = New(z, z); using (Graphics g = On(b))
        {
            Color c = able ? Color.FromArgb(255, Color.FromArgb(Colours[i])) : Color.FromArgb(120, 150, 150, 155); using (SolidBrush f = new SolidBrush(c)) g.FillEllipse(f, .5f, .5f, z - 1, z - 1); using (Pen p = new Pen(Color.FromArgb(45, 0, 0, 0), 1)) g.DrawEllipse(p, 1, 1, z - 2, z - 2);
            if (sign && able) using (Pen p = new Pen(Color.FromArgb(165, 40, 15, 0), z * .115f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { float m = z / 2f, a = z * .2f; if (i == 0) { g.DrawLine(p, m - a, m - a, m + a, m + a); g.DrawLine(p, m - a, m + a, m + a, m - a); } else { a = z * .24f; g.DrawLine(p, m - a, m, m + a, m); if (i == 2) g.DrawLine(p, m, m - a, m, m + a); } }
        }
        return b;
    }
}
