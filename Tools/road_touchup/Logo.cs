using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Gemini background intake (C# 5): removes the semi-transparent white sparkle logo and resizes to 1920x1080.
public static class Logo {
    public static double A0; public static int Count;

    // The area under the logo is dark green / brown with almost no blue, so the blue channel shows the logo opacity:
    //   seen = (1 - a) * under + a * 255   ->   a = (B_seen - B_under) / (255 - B_under)
    // B_under is filled in (Laplace) from the pixels around the logo. Inside the logo the opacity is one constant
    // (a0 = the median); only the anti-aliased rim keeps its per-pixel value. Then every channel is un-blended.
    public static void RemoveByBlue(Img im, int cx, int cy, int half, int blueThr) {
        int x0 = cx - half, y0 = cy - half, w = 2 * half, h = 2 * half, N = w * h;
        var m = new bool[N];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) m[y * w + x] = Img.B(im.P[(y0 + y) * im.W + x0 + x]) > blueThr;
        var md = new bool[N];   // grown by 2 px to take in the soft rim
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            if (!m[y * w + x]) continue;
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) {
                int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue; md[yy * w + xx] = true;
            }
        }
        var bu = new double[N]; double mean = 0; int nb = 0;
        for (int i = 0; i < N; i++) { int x = i % w, y = i / w; double b = Img.B(im.P[(y0 + y) * im.W + x0 + x]); bu[i] = b; if (!md[i]) { mean += b; nb++; } }
        mean /= Math.Max(1, nb);
        for (int i = 0; i < N; i++) if (md[i]) bu[i] = mean;
        var nxt = (double[])bu.Clone();
        for (int it = 0; it < 800; it++) {
            for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) {
                int i = y * w + x; if (!md[i]) continue;
                nxt[i] = 0.25 * (bu[i - 1] + bu[i + 1] + bu[i - w] + bu[i + w]);
            }
            var t = bu; bu = nxt; nxt = t;
            for (int i = 0; i < N; i++) if (!md[i]) nxt[i] = bu[i];
        }
        var araw = new double[N]; var inner = new List<double>();
        for (int i = 0; i < N; i++) {
            if (!md[i]) continue; int x = i % w, y = i / w; double b = Img.B(im.P[(y0 + y) * im.W + x0 + x]);
            double a = (b - bu[i]) / (255 - bu[i]); araw[i] = a < 0 ? 0 : (a > 1 ? 1 : a);
            if (b > blueThr + 20) inner.Add(araw[i]);
        }
        inner.Sort(); double a0 = inner.Count > 0 ? inner[inner.Count / 2] : 0; A0 = a0; Count = 0;
        for (int i = 0; i < N; i++) {
            double a = araw[i];
            if (a > 0.85 * a0) a = a0; else if (a < 0.015) a = 0;
            if (a <= 0) continue; Count++;
            int x = i % w, y = i / w; int pi = (y0 + y) * im.W + x0 + x; int c = im.P[pi]; double ia = 1.0 / (1 - a);
            im.P[pi] = Img.Rgb((int)Math.Round((Img.R(c) - a * 255) * ia), (int)Math.Round((Img.G(c) - a * 255) * ia), (int)Math.Round((Img.B(c) - a * 255) * ia));
        }
    }

    // High-quality downscale without the dark/transparent border GDI+ adds by default (edge pixels are mirrored).
    public static Img Resize(Img im, int w, int h) {
        using (var src = im.ToBitmap()) using (var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb)) {
            using (var g = Graphics.FromImage(dst)) using (var ia = new ImageAttributes()) {
                ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, im.W, im.H, GraphicsUnit.Pixel, ia);
            }
            var c = new Img(w, h);
            var d = dst.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, c.P, 0, c.P.Length);
            dst.UnlockBits(d);
            for (int i = 0; i < c.P.Length; i++) c.P[i] |= unchecked((int)0xFF000000);
            return c;
        }
    }
}
