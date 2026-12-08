using System;
using System.Collections.Generic;

// Tree tint variation for the S-road background (C# 5): canopy pieces (areas closed by dark outlines) get one of a few
// hue/value shifts, chosen by large zones so neighbouring trees form groups. Edges follow the trees' own outlines.
public static class Tint {
    static double Lum(int c) { return 0.299 * Img.R(c) + 0.587 * Img.G(c) + 0.114 * Img.B(c); }

    // Open field: flood from the road through pixels that are not dark outlines (lum < barrier, thickened by thick px).
    public static bool[] Field(Img im, bool[] road, double barrier, int thick) {
        int W = im.W, H = im.H;
        var bar = new bool[W * H];
        for (int i = 0; i < bar.Length; i++) bar[i] = !road[i] && Lum(im.P[i]) < barrier;
        if (thick > 0) { bar = Clone.Dilate(bar, W, H, thick); for (int i = 0; i < bar.Length; i++) if (road[i]) bar[i] = false; }
        var field = new bool[W * H]; var st = new Stack<int>();
        for (int i = 0; i < road.Length; i++) if (road[i]) { field[i] = true; st.Push(i); }
        while (st.Count > 0) {
            int i = st.Pop(); int px = i % W, py = i / W;
            if (px > 0 && !field[i - 1] && !bar[i - 1]) { field[i - 1] = true; st.Push(i - 1); }
            if (px < W - 1 && !field[i + 1] && !bar[i + 1]) { field[i + 1] = true; st.Push(i + 1); }
            if (py > 0 && !field[i - W] && !bar[i - W]) { field[i - W] = true; st.Push(i - W); }
            if (py < H - 1 && !field[i + W] && !bar[i + W]) { field[i + W] = true; st.Push(i + W); }
        }
        return field;
    }

    // Pieces inside 'zone' split by outline pixels (lum < barrier). Returns label per pixel (-1 = none) and fills 'canopy'
    // with the labels that look like canopy: green on average, mean brightness >= 90 (the big lit tree tops; dark bushes
    // and shaded forest floor stay out), area >= minArea.
    public static int[] Pieces(Img im, bool[] zone, double barrier, int minArea, List<int> canopy, List<double[]> stats) {
        int W = im.W, H = im.H;
        var lab = new int[W * H]; for (int i = 0; i < lab.Length; i++) lab[i] = -1;
        var st = new Stack<int>(); var cur = new List<int>(); int n = 0;
        for (int i0 = 0; i0 < lab.Length; i0++) {
            if (!zone[i0] || lab[i0] >= 0 || Lum(im.P[i0]) < barrier) continue;
            cur.Clear(); st.Push(i0); lab[i0] = n;
            while (st.Count > 0) {
                int i = st.Pop(); cur.Add(i); int px = i % W, py = i / W;
                int[] nb = { px > 0 ? i - 1 : -1, px < W - 1 ? i + 1 : -1, py > 0 ? i - W : -1, py < H - 1 ? i + W : -1 };
                foreach (int j in nb) {
                    if (j < 0 || lab[j] >= 0 || !zone[j] || Lum(im.P[j]) < barrier) continue;
                    lab[j] = n; st.Push(j);
                }
            }
            double r = 0, g = 0, b = 0, bright = 0, cx = 0, cy = 0;
            foreach (int i in cur) { int c = im.P[i]; r += Img.R(c); g += Img.G(c); b += Img.B(c); if (Lum(c) > 125) bright++; cx += i % W; cy += i / W; }
            int m = cur.Count; r /= m; g /= m; b /= m; bright /= m; cx /= m; cy /= m;
            stats.Add(new double[] { m, r, g, b, bright, cx, cy });
            if (m >= minArea && g > r + 6 && g > b + 40 && 0.299 * r + 0.587 * g + 0.114 * b >= 90) canopy.Add(n);
            n++;
        }
        return lab;
    }

    // RGB <-> HSV (h in degrees)
    static void ToHsv(double r, double g, double b, out double h, out double s, out double v) {
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
        v = mx; s = mx <= 0 ? 0 : d / mx;
        if (d <= 0) { h = 0; return; }
        if (mx == r) h = 60 * (((g - b) / d) % 6); else if (mx == g) h = 60 * ((b - r) / d + 2); else h = 60 * ((r - g) / d + 4);
        if (h < 0) h += 360;
    }
    static void ToRgb(double h, double s, double v, out double r, out double g, out double b) {
        double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
        double r1, g1, b1;
        if (h < 60) { r1 = c; g1 = x; b1 = 0; } else if (h < 120) { r1 = x; g1 = c; b1 = 0; } else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
        else if (h < 240) { r1 = 0; g1 = x; b1 = c; } else if (h < 300) { r1 = x; g1 = 0; b1 = c; } else { r1 = c; g1 = 0; b1 = x; }
        r = r1 + m; g = g1 + m; b = b1 + m;
    }

    // Shift one pixel: hue +dh degrees, saturation x sk, value x vk.
    public static int Shift(int c, double dh, double sk, double vk) {
        double h, s, v; ToHsv(Img.R(c), Img.G(c), Img.B(c), out h, out s, out v);
        h = (h + dh + 360) % 360; s = Math.Min(1, s * sk); v = Math.Min(255, v * vk);
        double r, g, b; ToRgb(h, s, v, out r, out g, out b);
        return Img.Rgb((int)Math.Round(r), (int)Math.Round(g), (int)Math.Round(b));
    }

    // Zone per canopy piece from a large noise field (majority over the piece): 0 = first look, 1 = unchanged, 2 = second look.
    public static int[] Zones(int[] lab, List<int> canopy, List<double[]> stats, int W, double scale, double lo, double hi, int seed) {
        var zone = new int[stats.Count]; for (int k = 0; k < zone.Length; k++) zone[k] = 1;
        var cnt = new int[stats.Count, 3];
        var isC = new bool[stats.Count]; foreach (int k in canopy) isC[k] = true;
        for (int i = 0; i < lab.Length; i++) {
            int k = lab[i]; if (k < 0 || !isC[k]) continue;
            double n = Road.Fbm(i % W, i / W, scale, seed);
            cnt[k, n < lo ? 0 : n > hi ? 2 : 1]++;
        }
        foreach (int k in canopy) { int best = 1; for (int z = 0; z < 3; z++) if (cnt[k, z] > cnt[k, best]) best = z; zone[k] = best; }
        return zone;
    }

    public static int Apply(Img im, int[] lab, int[] zone, double[] z0, double[] z2) {
        int n = 0;
        for (int i = 0; i < lab.Length; i++) {
            int k = lab[i]; if (k < 0) continue; int z = zone[k]; if (z == 1) continue;
            double[] t = z == 0 ? z0 : z2;
            int c = im.P[i]; if (Img.G(c) < Img.R(c)) continue;   // leaves only: trunks and branches keep their brown
            im.P[i] = Shift(c, t[0], t[1], t[2]); n++;
        }
        return n;
    }
}
