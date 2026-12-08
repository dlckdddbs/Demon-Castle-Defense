using System;
using System.Collections.Generic;

// Composition pass helpers (C# 5): flower recolour and tone-matched clone fill.
public static class Comp {
    static double Lum(int c) { return 0.299 * Img.R(c) + 0.587 * Img.G(c) + 0.114 * Img.B(c); }

    public static void Hsv(int c, out double h, out double s, out double v) {
        double r = Img.R(c) / 255.0, g = Img.G(c) / 255.0, b = Img.B(c) / 255.0;
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
        v = mx; s = mx > 0 ? d / mx : 0; h = 0;
        if (d > 1e-6) {
            if (mx == r) h = 60 * (((g - b) / d) % 6); else if (mx == g) h = 60 * ((b - r) / d + 2); else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }
    }

    static int Mix(int a, int b, double t) {
        if (t <= 0) return a; if (t >= 1) return b;
        return Img.Rgb((int)Math.Round(Img.R(a) + (Img.R(b) - Img.R(a)) * t),
                       (int)Math.Round(Img.G(a) + (Img.G(b) - Img.G(a)) * t),
                       (int)Math.Round(Img.B(a) + (Img.B(b) - Img.B(a)) * t));
    }

    // Petals in 'area' whose hue is in [hLo,hHi] (wraps when hLo > hHi) become the target colour, keeping their
    // value steps (brightest petal = target). Dark petal lines lean toward the outline colour. Returns pixels changed.
    public static int Recolor(Img im, bool[] area, double hLo, double hHi, double sMin, int target, int outline) {
        double vRef = 0; var sel = new List<int>();
        for (int i = 0; i < im.P.Length; i++) {
            if (!area[i]) continue; double h, s, v; Hsv(im.P[i], out h, out s, out v);
            bool inH = hLo <= hHi ? (h >= hLo && h <= hHi) : (h >= hLo || h <= hHi);
            if (s < sMin || !inH) continue;
            sel.Add(i); if (v > vRef) vRef = v;
        }
        foreach (int i in sel) {
            double h, s, v; Hsv(im.P[i], out h, out s, out v);
            double k = v / vRef;
            int c = Img.Rgb((int)Math.Round(Img.R(target) * k), (int)Math.Round(Img.G(target) * k), (int)Math.Round(Img.B(target) * k));
            if (k < 0.6) c = Mix(c, outline, (0.6 - k) / 0.6);
            im.P[i] = c;
        }
        return sel.Count;
    }

    // Grass that may be copied, looser than Clone.PlainGrass so shaded grass near the forest counts too.
    public static bool[] LooseGrass(Img im, float[] dOut, int darkDil) {
        int N = im.P.Length; var dark = new bool[N]; var v = new bool[N];
        for (int i = 0; i < N; i++) {
            int c = im.P[i]; double l = Lum(c);
            dark[i] = l < 38 || Img.R(c) >= Img.G(c);
            v[i] = l >= 40 && l <= 165 && Img.G(c) > Img.R(c) + 5 && Img.G(c) > Img.B(c) + 35 && dOut[i] > 8;
        }
        dark = Clone.Dilate(dark, im.W, im.H, darkDil);
        for (int i = 0; i < N; i++) if (dark[i]) v[i] = false;
        return v;
    }

    // Clone with tone correction: inside the mask = source (offset dx,dy) + a smooth offset that matches the
    // surroundings at the mask border (membrane solved by Jacobi iterations). No feather needed.
    public static void CloneSeamless(Img im, Img orig, bool[] mask, int dx, int dy, int iters) {
        int W = im.W, H = im.H, N = W * H;
        var list = new List<int>();
        for (int i = 0; i < N; i++) if (mask[i]) list.Add(i);
        int n = list.Count; if (n == 0) return;
        var fr = new double[N]; var fg = new double[N]; var fb = new double[N]; var fixd = new bool[N];
        double mr = 0, mg = 0, mb = 0; int nb = 0;
        foreach (int i in list) {
            int x = i % W, y = i / W;
            int[] nb4 = { x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1, y > 0 ? i - W : -1, y < H - 1 ? i + W : -1 };
            foreach (int j in nb4) {
                if (j < 0 || mask[j] || fixd[j]) continue;
                int sx = j % W + dx, sy = j / W + dy; if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
                int a = orig.P[j], b = orig.P[sy * W + sx];
                fr[j] = Img.R(a) - Img.R(b); fg[j] = Img.G(a) - Img.G(b); fb[j] = Img.B(a) - Img.B(b); fixd[j] = true;
                mr += fr[j]; mg += fg[j]; mb += fb[j]; nb++;
            }
        }
        if (nb > 0) { mr /= nb; mg /= nb; mb /= nb; }
        foreach (int i in list) { fr[i] = mr; fg[i] = mg; fb[i] = mb; }
        var tr = new double[n]; var tg = new double[n]; var tb = new double[n];
        for (int it = 0; it < iters; it++) {
            for (int k = 0; k < n; k++) {
                int i = list[k]; int x = i % W, y = i / W; double sr = 0, sg = 0, sb = 0; int c = 0;
                int[] nb4 = { x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1, y > 0 ? i - W : -1, y < H - 1 ? i + W : -1 };
                foreach (int j in nb4) { if (j < 0 || (!mask[j] && !fixd[j])) continue; sr += fr[j]; sg += fg[j]; sb += fb[j]; c++; }
                if (c > 0) { tr[k] = sr / c; tg[k] = sg / c; tb[k] = sb / c; } else { tr[k] = fr[i]; tg[k] = fg[i]; tb[k] = fb[i]; }
            }
            for (int k = 0; k < n; k++) { int i = list[k]; fr[i] = tr[k]; fg[i] = tg[k]; fb[i] = tb[k]; }
        }
        foreach (int i in list) {
            int sx = i % W + dx, sy = i / W + dy; if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue; int s = orig.P[sy * W + sx];
            im.P[i] = Img.Rgb(Math.Max(0, Math.Min(255, (int)Math.Round(Img.R(s) + fr[i]))),
                              Math.Max(0, Math.Min(255, (int)Math.Round(Img.G(s) + fg[i]))),
                              Math.Max(0, Math.Min(255, (int)Math.Round(Img.B(s) + fb[i]))));
        }
    }
}
