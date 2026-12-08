using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Simple ARGB pixel buffer helpers (C# 5, for Windows PowerShell Add-Type).
public class Img {
    public int W, H;
    public int[] P; // ARGB

    public Img(int w, int h) { W = w; H = h; P = new int[w * h]; }

    public static Img Load(string path) {
        using (var b0 = new Bitmap(path)) {
            var b = new Bitmap(b0.Width, b0.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b)) g.DrawImage(b0, 0, 0, b0.Width, b0.Height);
            var img = new Img(b.Width, b.Height);
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, img.P, 0, img.P.Length);
            b.UnlockBits(d); b.Dispose();
            return img;
        }
    }

    public Bitmap ToBitmap() {
        var b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(P, 0, d.Scan0, P.Length);
        b.UnlockBits(d);
        return b;
    }

    public void Save(string path) { using (var b = ToBitmap()) b.Save(path, ImageFormat.Png); }

    public Img Clone() { var c = new Img(W, H); Array.Copy(P, c.P, P.Length); return c; }

    public Img Crop(int x0, int y0, int w, int h) {
        var c = new Img(w, h);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int sx = x0 + x, sy = y0 + y;
            c.P[y * w + x] = (sx >= 0 && sy >= 0 && sx < W && sy < H) ? P[sy * W + sx] : unchecked((int)0xFF000000);
        }
        return c;
    }

    public Img Zoom(int f) {
        var c = new Img(W * f, H * f);
        for (int y = 0; y < c.H; y++) for (int x = 0; x < c.W; x++) c.P[y * c.W + x] = P[(y / f) * W + x / f];
        return c;
    }

    public Img Resize(int w, int h) {
        using (var src = ToBitmap()) using (var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb)) {
            using (var g = Graphics.FromImage(dst)) {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(src, new Rectangle(0, 0, w, h));
            }
            var c = new Img(w, h);
            var d = dst.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, c.P, 0, c.P.Length);
            dst.UnlockBits(d);
            return c;
        }
    }

    // Place src into this at (x0,y0), no blending.
    public void Paste(Img s, int x0, int y0) {
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) {
            int dx = x0 + x, dy = y0 + y;
            if (dx >= 0 && dy >= 0 && dx < W && dy < H) P[dy * W + dx] = s.P[y * s.W + x];
        }
    }

    public static int R(int c) { return (c >> 16) & 255; }
    public static int G(int c) { return (c >> 8) & 255; }
    public static int B(int c) { return c & 255; }
    public static int A(int c) { return (c >> 24) & 255; }
    public static int Rgb(int r, int g, int b) {
        r = r < 0 ? 0 : (r > 255 ? 255 : r); g = g < 0 ? 0 : (g > 255 ? 255 : g); b = b < 0 ? 0 : (b > 255 ? 255 : b);
        return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
    }
    public static string Hex(int c) { return string.Format("#{0:X2}{1:X2}{2:X2}", R(c), G(c), B(c)); }
}
