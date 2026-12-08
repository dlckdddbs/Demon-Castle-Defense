using System;
using System.Collections.Generic;

// Prop cleanup for the S-road background (C# 5): removes props by copying a nearby patch of plain grass
// over them (clone-stamp) with a feathered edge, and recolours the haystack.
public static class Clone {
    static double Lum(int c) { return 0.299 * Img.R(c) + 0.587 * Img.G(c) + 0.114 * Img.B(c); }

    public static bool[] Ellipse(int W, int H, double cx, double cy, double rx, double ry) {
        var m = new bool[W * H];
        for (int y = (int)(cy - ry - 1); y <= (int)(cy + ry + 1); y++) for (int x = (int)(cx - rx - 1); x <= (int)(cx + rx + 1); x++) {
            if (x < 0 || y < 0 || x >= W || y >= H) continue;
            double nx = (x + 0.5 - cx) / rx, ny = (y + 0.5 - cy) / ry;
            if (nx * nx + ny * ny <= 1) m[y * W + x] = true;
        }
        return m;
    }

    public static bool[] Rect(int W, int H, int x0, int y0, int x1, int y1) {
        var m = new bool[W * H];
        for (int y = Math.Max(0, y0); y <= Math.Min(H - 1, y1); y++) for (int x = Math.Max(0, x0); x <= Math.Min(W - 1, x1); x++) m[y * W + x] = true;
        return m;
    }

    // kind 0 = stone (tan: R >= G), 1 = yellow flowers. Largest piece inside the crop, as a full-size mask.
    public static bool[] Piece(Img im, int kind, int x0, int y0, int w, int h) {
        int W = im.W, H = im.H;
        var ok = new bool[W * H];
        for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) {
            int c = im.P[y * W + x]; int r = Img.R(c), g = Img.G(c), b = Img.B(c);
            bool yellow = r > 150 && g > 140 && b < 120 && r + g > 330;
            bool v = kind == 0 ? ((r - g) > -6 && !yellow) : yellow;
            ok[y * W + x] = v;
        }
        var lab = new bool[W * H]; var best = new List<int>(); var cur = new List<int>(); var st = new Stack<int>();
        var seen = new bool[W * H];
        for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) {
            int i0 = y * W + x; if (!ok[i0] || seen[i0]) continue;
            cur.Clear(); st.Push(i0); seen[i0] = true;
            while (st.Count > 0) {
                int i = st.Pop(); cur.Add(i); int px = i % W, py = i / W;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                    int nx = px + dx, ny = py + dy; if (nx < x0 || ny < y0 || nx >= x0 + w || ny >= y0 + h) continue;
                    int j = ny * W + nx; if (!ok[j] || seen[j]) continue; seen[j] = true; st.Push(j);
                }
            }
            if (kind == 1) { foreach (int i in cur) lab[i] = true; }   // flowers: every yellow piece in the box
            else if (cur.Count > best.Count) best = new List<int>(cur);
        }
        if (kind == 0) foreach (int i in best) lab[i] = true;
        return lab;
    }

    public static bool[] Dilate(bool[] m, int W, int H, int r) {
        var o = new bool[m.Length];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            if (!m[y * W + x]) continue;
            for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) {
                if (dx * dx + dy * dy > r * r) continue;
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                o[ny * W + nx] = true;
            }
        }
        return o;
    }

    public static bool[] Shift(bool[] m, int W, int H, int sx, int sy) {
        var o = new bool[m.Length];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            if (!m[y * W + x]) continue; int nx = x + sx, ny = y + sy;
            if (nx >= 0 && ny >= 0 && nx < W && ny < H) o[ny * W + nx] = true;
        }
        return o;
    }

    public static bool[] Or(bool[] a, bool[] b) { var o = new bool[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = a[i] || b[i]; return o; }
    public static bool[] AndNot(bool[] a, bool[] b) { var o = new bool[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = a[i] && !b[i]; return o; }

    // Plain grass that may be copied: grass colours, no outlines or highlights, not near the road, not already a target.
    public static bool[] PlainGrass(Img im, float[] dOut) {
        var v = new bool[im.P.Length];
        for (int i = 0; i < v.Length; i++) {
            int c = im.P[i]; int r = Img.R(c), g = Img.G(c), b = Img.B(c); double l = Lum(c);
            v[i] = l >= 82 && l <= 152 && g > r + 6 && g > b + 45 && dOut[i] > 8;
        }
        return v;
    }

    // Finds the best offset (target + off = source) and copies grass over the mask, feathered over 'feather' px.
    // Returns {dx, dy, score} or null.
    public static double[] Fill(Img im, bool[] mask, bool[] valid, int rMin, int rMax, int step, int feather) { return Fill(im, mask, valid, rMin, rMax, step, feather, 1, 0); }

    // ringW: width of the matched band around the patch; meanK: penalty for the copied inside being lighter/darker than that band.
    public static double[] Fill(Img im, bool[] mask, bool[] valid, int rMin, int rMax, int step, int feather, int ringW, double meanK) {
        int W = im.W, H = im.H;
        int minx = W, miny = H, maxx = -1, maxy = -1;
        for (int i = 0; i < mask.Length; i++) if (mask[i]) { int x = i % W, y = i / W; if (x < minx) minx = x; if (x > maxx) maxx = x; if (y < miny) miny = y; if (y > maxy) maxy = y; }
        if (maxx < 0) return null;
        // feather distance outside the mask (chamfer, small window)
        int pad = feather + ringW + 1;
        int bx0 = Math.Max(0, minx - pad), by0 = Math.Max(0, miny - pad), bx1 = Math.Min(W - 1, maxx + pad), by1 = Math.Min(H - 1, maxy + pad);
        int bw = bx1 - bx0 + 1, bh = by1 - by0 + 1;
        var dist = new double[bw * bh];
        for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) {
            int gx = bx0 + x, gy = by0 + y;
            if (mask[gy * W + gx]) { dist[y * bw + x] = 0; continue; }
            double best = 1e9;
            for (int dy = -pad; dy <= pad; dy++) for (int dx = -pad; dx <= pad; dx++) {
                int nx = gx + dx, ny = gy + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                if (mask[ny * W + nx]) { double d = Math.Sqrt(dx * dx + dy * dy); if (d < best) best = d; }
            }
            dist[y * bw + x] = best;
        }
        // ring just outside the feather, used to match the surroundings
        var region = new List<int>(); var ring = new List<int>();
        for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) {
            double d = dist[y * bw + x]; int gi = (by0 + y) * W + bx0 + x;
            if (d <= feather) region.Add(gi); else if (d <= feather + ringW + 0.01) ring.Add(gi);
        }
        double bestScore = double.MaxValue; int bdx = 0, bdy = 0;
        for (int dy = -rMax; dy <= rMax; dy += step) for (int dx = -rMax; dx <= rMax; dx += step) {
            double r2 = dx * dx + dy * dy; if (r2 < rMin * rMin || r2 > rMax * rMax) continue;
            if (bx0 + dx < 0 || by0 + dy < 0 || bx1 + dx >= W || by1 + dy >= H) continue;
            int bad = 0; bool fail = false;
            foreach (int gi in region) {
                int si = gi + dy * W + dx; if (!valid[si] || mask[si]) { bad++; if (bad > region.Count / 50) { fail = true; break; } }
            }
            if (fail) continue;
            double s = 0;
            foreach (int gi in ring) {
                int a = im.P[gi], b = im.P[gi + dy * W + dx];
                s += Math.Abs(Img.R(a) - Img.R(b)) + Math.Abs(Img.G(a) - Img.G(b)) + Math.Abs(Img.B(a) - Img.B(b));
            }
            s /= Math.Max(1, ring.Count);
            if (meanK > 0) {
                double tr = 0, tg = 0, tb = 0, sr = 0, sg = 0, sb = 0;
                foreach (int gi in ring) { int a = im.P[gi]; tr += Img.R(a); tg += Img.G(a); tb += Img.B(a); }
                foreach (int gi in region) { int b = im.P[gi + dy * W + dx]; sr += Img.R(b); sg += Img.G(b); sb += Img.B(b); }
                double nr = Math.Max(1, ring.Count), ns = Math.Max(1, region.Count);
                s += meanK * (Math.Abs(tr / nr - sr / ns) + Math.Abs(tg / nr - sg / ns) + Math.Abs(tb / nr - sb / ns));
            }
            s += 0.02 * Math.Sqrt(r2);   // prefer near sources (same light)
            if (s < bestScore) { bestScore = s; bdx = dx; bdy = dy; }
        }
        if (bestScore == double.MaxValue) return null;
        var src = (int[])im.P.Clone();
        for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++) {
            double d = dist[y * bw + x]; if (d > feather) continue;
            double t = d <= 0 ? 1 : 1 - d / (feather + 1.0);
            int gi = (by0 + y) * W + bx0 + x, si = gi + bdy * W + bdx;
            int a = src[gi], b = src[si];
            im.P[gi] = Img.Rgb((int)Math.Round(Img.R(a) + (Img.R(b) - Img.R(a)) * t),
                               (int)Math.Round(Img.G(a) + (Img.G(b) - Img.G(a)) * t),
                               (int)Math.Round(Img.B(a) + (Img.B(b) - Img.B(a)) * t));
        }
        return new double[] { bdx, bdy, bestScore };
    }

    // Thick line segment (capsule) mask.
    public static bool[] Capsule(int W, int H, double x0, double y0, double x1, double y1, double r) {
        var m = new bool[W * H];
        double vx = x1 - x0, vy = y1 - y0, L2 = vx * vx + vy * vy;
        for (int y = (int)(Math.Min(y0, y1) - r - 1); y <= (int)(Math.Max(y0, y1) + r + 1); y++)
            for (int x = (int)(Math.Min(x0, x1) - r - 1); x <= (int)(Math.Max(x0, x1) + r + 1); x++) {
                if (x < 0 || y < 0 || x >= W || y >= H) continue;
                double px = x + 0.5 - x0, py = y + 0.5 - y0;
                double t = L2 > 0 ? Math.Max(0, Math.Min(1, (px * vx + py * vy) / L2)) : 0;
                double dx = px - t * vx, dy = py - t * vy;
                if (dx * dx + dy * dy <= r * r) m[y * W + x] = true;
            }
        return m;
    }

    // Put back the original pixels under 'keep' (things next to a removed prop that must stay sharp).
    public static void Restore(Img im, Img orig, bool[] keep) {
        for (int i = 0; i < keep.Length; i++) if (keep[i]) im.P[i] = orig.P[i];
    }

    // Haystack only (connected straw pixels from a seed, inside a box): warmer, slightly less saturated.
    public static int Hay(Img im, int sx, int sy, int x0, int y0, int x1, int y1, double rk, double gk, double bk, double satK) {
        int W = im.W;
        Func<int, bool> straw = c => { int r = Img.R(c), g = Img.G(c), b = Img.B(c); return r > 110 && r >= g - 4 && g > b + 25; };
        var seen = new bool[im.P.Length]; var st = new Stack<int>(); var list = new List<int>();
        int s0 = sy * W + sx; if (!straw(im.P[s0])) return -1;
        st.Push(s0); seen[s0] = true;
        while (st.Count > 0) {
            int i = st.Pop(); list.Add(i); int px = i % W, py = i / W;
            for (int k = 0; k < 4; k++) {
                int nx = px + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = py + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < x0 || ny < y0 || nx > x1 || ny > y1) continue;
                int j = ny * W + nx; if (seen[j] || !straw(im.P[j])) continue; seen[j] = true; st.Push(j);
            }
        }
        foreach (int i in list) {
            int c = im.P[i]; double r = Img.R(c) * rk, g = Img.G(c) * gk, b = Img.B(c) * bk;
            double l = 0.299 * r + 0.587 * g + 0.114 * b;
            r = l + (r - l) * satK; g = l + (g - l) * satK; b = l + (b - l) * satK;
            im.P[i] = Img.Rgb((int)Math.Round(Math.Max(0, Math.Min(255, r))), (int)Math.Round(Math.Max(0, Math.Min(255, g))), (int)Math.Round(Math.Max(0, Math.Min(255, b))));
        }
        return list.Count;
    }
}
