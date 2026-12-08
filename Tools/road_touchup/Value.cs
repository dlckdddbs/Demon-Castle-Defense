using System;
using System.Collections.Generic;

// Large-scale value pass for the S-road background (C# 5): the frame forest gets one hard-edged cel step darker
// (multiply), and throws one step of shadow toward the lower right. No gradients.
public static class Value {
    static double Lum(int c) { return 0.299 * Img.R(c) + 0.587 * Img.G(c) + 0.114 * Img.B(c); }

    // Two grass tones (dark blotch, light blotch) by 2-means on luminance: {dr,dg,db, lr,lg,lb, nDark, nLight}
    public static double[] GrassTones(Img im, bool[] valid) {
        double t = 115;
        double[] s = new double[8];
        for (int it = 0; it < 12; it++) {
            Array.Clear(s, 0, 8); double ld = 0, ll = 0;
            for (int i = 0; i < valid.Length; i += 3) {
                if (!valid[i]) continue; int c = im.P[i]; double l = Lum(c);
                if (l < t) { s[0] += Img.R(c); s[1] += Img.G(c); s[2] += Img.B(c); s[6]++; ld += l; }
                else { s[3] += Img.R(c); s[4] += Img.G(c); s[5] += Img.B(c); s[7]++; ll += l; }
            }
            t = (ld / Math.Max(1, s[6]) + ll / Math.Max(1, s[7])) / 2;
        }
        for (int k = 0; k < 3; k++) { s[k] /= Math.Max(1, s[6]); s[k + 3] /= Math.Max(1, s[7]); }
        return s;
    }

    // Forest by outlines: flood the open field from the road through everything except dark pixels (lum < barrier,
    // thickened by 'thick' px so the flood can't slip through small gaps into a tree). What the flood can't reach,
    // touches the image border and has at least minArea px is forest. Its edge is the trees' own outline.
    public static bool[] ForestByOutline(Img im, bool[] road, double barrier, int minArea, int thick) {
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
        var keep = new bool[W * H]; var seen = new bool[W * H]; var cur = new List<int>();
        for (int i0 = 0; i0 < field.Length; i0++) {
            if (field[i0] || seen[i0]) continue; cur.Clear(); st.Push(i0); seen[i0] = true; bool border = false;
            while (st.Count > 0) {
                int i = st.Pop(); cur.Add(i); int px = i % W, py = i / W;
                if (px == 0 || py == 0 || px == W - 1 || py == H - 1) border = true;
                if (px > 0 && !field[i - 1] && !seen[i - 1]) { seen[i - 1] = true; st.Push(i - 1); }
                if (px < W - 1 && !field[i + 1] && !seen[i + 1]) { seen[i + 1] = true; st.Push(i + 1); }
                if (py > 0 && !field[i - W] && !seen[i - W]) { seen[i - W] = true; st.Push(i - W); }
                if (py < H - 1 && !field[i + W] && !seen[i + W]) { seen[i + W] = true; st.Push(i + W); }
            }
            if (border && cur.Count >= minArea) foreach (int i in cur) keep[i] = true;
        }
        return keep;
    }

    // 3x3 box coverage of a mask (anti-aliased edge, 0..1).
    public static float[] Cover(bool[] m, int W, int H) {
        var cv = new float[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int n = 0, s = 0;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue; n++; if (m[ny * W + nx]) s++;
            }
            cv[y * W + x] = (float)s / n;
        }
        return cv;
    }

    // One cel step everywhere in the forest or its cast shadow.
    public static float[] OneStep(bool[] forest, bool[] cast, int W, int H) {
        var a = Cover(forest, W, H); var b = Cover(cast, W, H);
        for (int i = 0; i < a.Length; i++) a[i] = Math.Max(a[i], b[i]);
        return a;
    }

    // Multiply by k1 (one step) / k1*k2 (two steps); fractional levels blend (anti-aliased edges only).
    public static void Apply(Img im, float[] L, double[] k1, double[] k2) {
        var a = new double[3];
        for (int i = 0; i < L.Length; i++) {
            double l = L[i]; if (l <= 0) continue;
            for (int ch = 0; ch < 3; ch++) {
                double one = k1[ch], two = k1[ch] * k2[ch];
                a[ch] = l <= 1 ? 1 + (one - 1) * l : one + (two - one) * (l - 1);
            }
            int c = im.P[i];
            im.P[i] = Img.Rgb((int)Math.Round(Img.R(c) * a[0]), (int)Math.Round(Img.G(c) * a[1]), (int)Math.Round(Img.B(c) * a[2]));
        }
    }
}
