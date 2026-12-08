using System;
using System.Collections.Generic;

// Cuts small props (pebbles, grass tufts) out of the map itself and places them along the road edge.
public static class Props {
    static double Lum(int c) { return 0.299 * Img.R(c) + 0.587 * Img.G(c) + 0.114 * Img.B(c); }
    static int WithA(int c, int a) { return (a << 24) | (c & 0xFFFFFF); }

    // Rock pixels are tan/brown (R >= G) on green grass (G > R). Returns one sprite per connected piece.
    public static List<Img> Rocks(Img im, int x0, int y0, int w, int h, int minArea, int maxArea, List<string> info) {
        var res = new List<Img>();
        var a = new float[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int c = im.P[(y0 + y) * im.W + x0 + x];
            double s = Img.R(c) - Img.G(c);
            a[y * w + x] = (float)Math.Max(0, Math.Min(1, (s + 12) / 10.0));
        }
        var seen = new bool[w * h]; var st = new Stack<int>(); var comp = new List<int>();
        for (int i0 = 0; i0 < w * h; i0++) {
            if (a[i0] < 0.5f || seen[i0]) continue;
            comp.Clear(); st.Push(i0); seen[i0] = true;
            int minx = w, miny = h, maxx = 0, maxy = 0;
            while (st.Count > 0) {
                int i = st.Pop(); comp.Add(i); int x = i % w, y = i / w;
                if (x < minx) minx = x; if (x > maxx) maxx = x; if (y < miny) miny = y; if (y > maxy) maxy = y;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx; if (seen[j] || a[j] < 0.5f) continue; seen[j] = true; st.Push(j);
                }
            }
            if (comp.Count < minArea || comp.Count > maxArea) continue;
            if (minx == 0 || miny == 0 || maxx == w - 1 || maxy == h - 1) continue;
            // stones are greyish tan: skip saturated pieces (flowers, leaves)
            double satSum = 0, bgSum = 0; int nb = 0;
            foreach (int i in comp) {
                int c = im.P[(y0 + i / w) * im.W + x0 + i % w];
                if (Lum(c) < 130) continue; // outline / dark rim
                int mx = Math.Max(Img.R(c), Math.Max(Img.G(c), Img.B(c))), mn = Math.Min(Img.R(c), Math.Min(Img.G(c), Img.B(c)));
                satSum += mx == 0 ? 0 : (mx - mn) / (double)mx; bgSum += Img.B(c) - Img.G(c); nb++;
            }
            if (info != null) info.Add(string.Format("  cand {0},{1} area {2} nb {3} sat {4:F2} b-g {5:F1}", x0 + minx, y0 + miny, comp.Count, nb, nb > 0 ? satSum / nb : 0, nb > 0 ? bgSum / nb : 0));
            if (nb < 6 || satSum / nb > 0.55 || bgSum / nb > -20) continue;
            var inComp = new HashSet<int>(comp);
            int sx = minx - 1, sy = miny - 1, sw = maxx - minx + 3, sh = maxy - miny + 3;
            var spr = new Img(sw, sh);
            for (int y = 0; y < sh; y++) for (int x = 0; x < sw; x++) {
                int lx = sx + x, ly = sy + y; if (lx < 0 || ly < 0 || lx >= w || ly >= h) continue;
                int li = ly * w + lx;
                // keep the component plus its soft rim (neighbouring partial-alpha pixels)
                bool near = inComp.Contains(li);
                if (!near) for (int dy = -1; dy <= 1 && !near; dy++) for (int dx = -1; dx <= 1 && !near; dx++) {
                    int nx = lx + dx, ny = ly + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    if (inComp.Contains(ny * w + nx)) near = true;
                }
                if (!near) continue;
                int c = im.P[(y0 + ly) * im.W + x0 + lx];
                spr.P[y * sw + x] = WithA(c, (int)(a[li] * 255));
            }
            res.Add(spr);
            if (info != null) info.Add(string.Format("#{0} at {1},{2} size {3}x{4} area {5}", res.Count - 1, x0 + sx, y0 + sy, sw, sh, comp.Count));
        }
        return res;
    }

    // Grass tuft: blades are brighter and yellower than the grass around them.
    public static Img Tuft(Img im, int x0, int y0, int w, int h, double lift, double soft) {
        var lums = new List<double>();
        for (int x = 0; x < w; x++) { lums.Add(Lum(im.P[y0 * im.W + x0 + x])); lums.Add(Lum(im.P[(y0 + h - 1) * im.W + x0 + x])); }
        for (int y = 0; y < h; y++) { lums.Add(Lum(im.P[(y0 + y) * im.W + x0])); lums.Add(Lum(im.P[(y0 + y) * im.W + x0 + w - 1])); }
        lums.Sort(); double refL = lums[(int)(lums.Count * 0.75)];
        var spr = new Img(w, h);
        var al = new int[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int c = im.P[(y0 + y) * im.W + x0 + x];
            double t = (Lum(c) - refL - lift) / soft;
            al[y * w + x] = (int)(Math.Max(0, Math.Min(1, t)) * 255);
        }
        // keep only the big connected pieces (the blades), drop light grass blotches and pieces on the crop border
        var lab = new int[w * h]; var sizes = new List<int>(); var border = new List<bool>(); sizes.Add(0); border.Add(false);
        var st = new Stack<int>();
        for (int i0 = 0; i0 < w * h; i0++) {
            if (al[i0] < 60 || lab[i0] != 0) continue;
            int id = sizes.Count; int sz = 0; bool bd = false;
            st.Push(i0); lab[i0] = id;
            while (st.Count > 0) {
                int i = st.Pop(); sz++; int x = i % w, y = i / w;
                if (x == 0 || y == 0 || x == w - 1 || y == h - 1) bd = true;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int j = ny * w + nx; if (al[j] < 60 || lab[j] != 0) continue; lab[j] = id; st.Push(j);
                }
            }
            sizes.Add(sz); border.Add(bd);
        }
        int big = 0; for (int k = 1; k < sizes.Count; k++) if (sizes[k] > big) big = sizes[k];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * w + x;
            // a pixel survives if it (or a neighbour, for the soft rim) belongs to a kept piece
            bool keep = false;
            for (int dy = -1; dy <= 1 && !keep; dy++) for (int dx = -1; dx <= 1 && !keep; dx++) {
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int k = lab[ny * w + nx];
                if (k > 0 && sizes[k] >= big * 0.12 && (!border[k] || sizes[k] == big)) keep = true;
            }
            int c = im.P[(y0 + y) * im.W + x0 + x];
            spr.P[i] = WithA(c, keep ? al[i] : 0);
        }
        return Trim(spr);
    }

    public static Img Trim(Img s) {
        int minx = s.W, miny = s.H, maxx = -1, maxy = -1;
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) if (Img.A(s.P[y * s.W + x]) > 8) {
            if (x < minx) minx = x; if (x > maxx) maxx = x; if (y < miny) miny = y; if (y > maxy) maxy = y;
        }
        if (maxx < 0) return s;
        var t = new Img(maxx - minx + 1, maxy - miny + 1);
        for (int y = 0; y < t.H; y++) for (int x = 0; x < t.W; x++) t.P[y * t.W + x] = s.P[(miny + y) * s.W + minx + x];
        return t;
    }

    public static Img Flip(Img s) {
        var t = new Img(s.W, s.H);
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) t.P[y * s.W + x] = s.P[y * s.W + s.W - 1 - x];
        return t;
    }

    // Area-average downscale with premultiplied alpha (k <= 1).
    public static Img Scale(Img s, double k) {
        if (Math.Abs(k - 1) < 1e-3) return s;
        int w = Math.Max(1, (int)Math.Round(s.W * k)), h = Math.Max(1, (int)Math.Round(s.H * k));
        var t = new Img(w, h);
        double fx = s.W / (double)w, fy = s.H / (double)h;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            double sx0 = x * fx, sx1 = (x + 1) * fx, sy0 = y * fy, sy1 = (y + 1) * fy;
            double ar = 0, ag = 0, ab = 0, aa = 0, tot = 0;
            for (int yy = (int)sy0; yy < Math.Min(s.H, (int)Math.Ceiling(sy1)); yy++) {
                double wy = Math.Min(yy + 1, sy1) - Math.Max(yy, sy0); if (wy <= 0) continue;
                for (int xx = (int)sx0; xx < Math.Min(s.W, (int)Math.Ceiling(sx1)); xx++) {
                    double wx = Math.Min(xx + 1, sx1) - Math.Max(xx, sx0); if (wx <= 0) continue;
                    int c = s.P[yy * s.W + xx]; double a = Img.A(c) / 255.0, wt = wx * wy;
                    ar += Img.R(c) * a * wt; ag += Img.G(c) * a * wt; ab += Img.B(c) * a * wt; aa += a * wt; tot += wt;
                }
            }
            if (aa <= 1e-6) { t.P[y * w + x] = 0; continue; }
            int A = (int)Math.Round(255 * aa / tot);
            t.P[y * w + x] = (A << 24) | ((int)Math.Round(ar / aa) << 16) | ((int)Math.Round(ag / aa) << 8) | (int)Math.Round(ab / aa);
        }
        return t;
    }

    // Alpha-over at top-left (x0,y0).
    public static void Over(Img dst, Img s, int x0, int y0) {
        for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) {
            int dx = x0 + x, dy = y0 + y; if (dx < 0 || dy < 0 || dx >= dst.W || dy >= dst.H) continue;
            int c = s.P[y * s.W + x]; double a = Img.A(c) / 255.0; if (a <= 0) continue;
            int b = dst.P[dy * dst.W + dx];
            dst.P[dy * dst.W + dx] = Img.Rgb((int)Math.Round(Img.R(b) + (Img.R(c) - Img.R(b)) * a),
                                             (int)Math.Round(Img.G(b) + (Img.G(c) - Img.G(b)) * a),
                                             (int)Math.Round(Img.B(b) + (Img.B(c) - Img.B(b)) * a));
        }
    }

    // Tuft ground shadow: darker, a bit greener ellipse.
    public static void GrassShadow(Img dst, double cx, double cy, double rx, double ry, double k) {
        int x0 = (int)(cx - rx - 2), x1 = (int)(cx + rx + 2), y0 = (int)(cy - ry - 2), y1 = (int)(cy + ry + 2);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
            if (x < 0 || y < 0 || x >= dst.W || y >= dst.H) continue;
            double nx = (x + 0.5 - cx) / rx, ny = (y + 0.5 - cy) / ry;
            double r = Math.Sqrt(nx * nx + ny * ny);
            double cov = Math.Max(0, Math.Min(1, (1 - r) * Math.Min(rx, ry) + 0.5));
            if (cov <= 0) continue;
            int b = dst.P[y * dst.W + x];
            double m = 1 - (1 - k) * cov;
            dst.P[y * dst.W + x] = Img.Rgb((int)(Img.R(b) * m * 0.97), (int)(Img.G(b) * m), (int)(Img.B(b) * m * 0.9));
        }
    }

    // Hard-edged (1px AA) ellipse shadow: multiply darken.
    public static void Shadow(Img dst, double cx, double cy, double rx, double ry, double k) {
        int x0 = (int)(cx - rx - 2), x1 = (int)(cx + rx + 2), y0 = (int)(cy - ry - 2), y1 = (int)(cy + ry + 2);
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
            if (x < 0 || y < 0 || x >= dst.W || y >= dst.H) continue;
            double nx = (x + 0.5 - cx) / rx, ny = (y + 0.5 - cy) / ry;
            double r = Math.Sqrt(nx * nx + ny * ny);
            double cov = Math.Max(0, Math.Min(1, (1 - r) * Math.Min(rx, ry) + 0.5));
            if (cov <= 0) continue;
            int b = dst.P[y * dst.W + x];
            double m = 1 - (1 - k) * cov;
            dst.P[y * dst.W + x] = Img.Rgb((int)(Img.R(b) * m), (int)(Img.G(b) * m), (int)(Img.B(b) * m * 0.95));
        }
    }

    // Nearest road-edge pixel (inside the road, d <= 1.5) to (x,y), and the inward normal there.
    public static double[] Edge(bool[] road, float[] d, int W, int H, int x, int y) {
        int best = -1; double bd = 1e9;
        for (int yy = Math.Max(1, y - 80); yy <= Math.Min(H - 2, y + 80); yy++)
            for (int xx = Math.Max(1, x - 80); xx <= Math.Min(W - 2, x + 80); xx++) {
                int i = yy * W + xx; if (!road[i] || d[i] > 1.5f) continue;
                double q = (xx - x) * (xx - x) + (yy - y) * (yy - y); if (q < bd) { bd = q; best = i; }
            }
        if (best < 0) return null;
        int ex = best % W, ey = best / W;
        // normal from d gradient averaged over a small window a few px inside
        double gx = 0, gy = 0;
        for (int yy = ey - 6; yy <= ey + 6; yy++) for (int xx = ex - 6; xx <= ex + 6; xx++) {
            if (xx < 1 || yy < 1 || xx >= W - 1 || yy >= H - 1) continue;
            int i = yy * W + xx; if (!road[i]) continue;
            gx += d[i + 1] - d[i - 1]; gy += d[i + W] - d[i - W];
        }
        double len = Math.Sqrt(gx * gx + gy * gy); if (len < 1e-6) len = 1;
        return new double[] { ex, ey, gx / len, gy / len };
    }
}
