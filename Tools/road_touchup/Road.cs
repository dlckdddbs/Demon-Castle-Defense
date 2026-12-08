using System;
using System.Collections.Generic;

// Road analysis + edits for the S-road background (C# 5).
public static class Road {
    public static bool[] Invert(bool[] m) { var r = new bool[m.Length]; for (int i = 0; i < m.Length; i++) r[i] = !m[i]; return r; }
    public static Img Overlay(Img im, bool[] m, int color) {
        var c = im.Clone();
        for (int i = 0; i < c.P.Length; i++) if (m[i]) c.P[i] = color;
        return c;
    }
    public static bool Roadish(int c) {
        int r = Img.R(c), g = Img.G(c), b = Img.B(c);
        return r >= 150 && r > g + 8 && g >= 100 && b < r - 60;
    }

    // Largest roadish component grown from a seed, with small enclosed holes filled.
    public static bool[] Mask(Img im, int sx, int sy) {
        int W = im.W, H = im.H, N = W * H;
        var ok = new bool[N];
        for (int i = 0; i < N; i++) ok[i] = Roadish(im.P[i]);
        var m = new bool[N];
        var st = new Stack<int>(); st.Push(sy * W + sx); m[sy * W + sx] = true;
        while (st.Count > 0) {
            int i = st.Pop(); int x = i % W, y = i / W;
            for (int k = 0; k < 4; k++) {
                int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                int j = ny * W + nx; if (m[j] || !ok[j]) continue; m[j] = true; st.Push(j);
            }
        }
        // fill holes: non-road components that do not touch the border and are small
        var seen = new bool[N];
        var comp = new List<int>();
        for (int i0 = 0; i0 < N; i0++) {
            if (m[i0] || seen[i0]) continue;
            comp.Clear(); bool border = false;
            st.Push(i0); seen[i0] = true;
            while (st.Count > 0) {
                int i = st.Pop(); comp.Add(i); int x = i % W, y = i / W;
                if (x == 0 || y == 0 || x == W - 1 || y == H - 1) border = true;
                for (int k = 0; k < 4; k++) {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int j = ny * W + nx; if (m[j] || seen[j]) continue; seen[j] = true; st.Push(j);
                }
            }
            if (!border && comp.Count < 600) foreach (int i in comp) m[i] = true;
        }
        return m;
    }

    // Exact Euclidean distance (px) from each road pixel to the nearest non-road pixel inside the image.
    // Outside the image counts as road (the road runs off screen).
    public static float[] Edt(bool[] road, int W, int H) {
        const double INF = 1e12;
        var f = new double[W * H];
        for (int i = 0; i < W * H; i++) f[i] = road[i] ? INF : 0;
        var tmp = new double[Math.Max(W, H)];
        var outv = new double[Math.Max(W, H)];
        // columns
        for (int x = 0; x < W; x++) {
            for (int y = 0; y < H; y++) tmp[y] = f[y * W + x];
            Dt1(tmp, H, outv);
            for (int y = 0; y < H; y++) f[y * W + x] = outv[y];
        }
        for (int y = 0; y < H; y++) {
            for (int x = 0; x < W; x++) tmp[x] = f[y * W + x];
            Dt1(tmp, W, outv);
            for (int x = 0; x < W; x++) f[y * W + x] = outv[x];
        }
        var d = new float[W * H];
        for (int i = 0; i < W * H; i++) d[i] = (float)Math.Sqrt(Math.Min(f[i], 1e8));
        return d;
    }

    static void Dt1(double[] f, int n, double[] d) {
        var v = new int[n]; var z = new double[n + 1];
        int k = 0; v[0] = 0; z[0] = double.NegativeInfinity; z[1] = double.PositiveInfinity;
        for (int q = 1; q < n; q++) {
            double s = ((f[q] + (double)q * q) - (f[v[k]] + (double)v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
            while (s <= z[k]) {
                k--;
                s = ((f[q] + (double)q * q) - (f[v[k]] + (double)v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
            }
            k++; v[k] = q; z[k] = s; z[k + 1] = double.PositiveInfinity;
        }
        k = 0;
        for (int q = 0; q < n; q++) {
            while (z[k + 1] < q) k++;
            double dq = q - v[k];
            d[q] = dq * dq + f[v[k]];
        }
    }

    static double Lum(int c) { return 0.299 * Img.R(c) + 0.587 * Img.G(c) + 0.114 * Img.B(c); }

    // Finds small specks (pebble dots) inside the road and paints them over with the surrounding road colour.
    // Returns the number of specks removed; 'marked' receives the painted pixels.
    public static int RemoveSpecks(Img im, bool[] road, float[] d, double thr, int maxArea, double minD, bool[] marked) {
        int W = im.W, H = im.H, N = W * H;
        // integral of luminance over road pixels with d > 3
        var sum = new double[(W + 1) * (H + 1)]; var cnt = new double[(W + 1) * (H + 1)];
        for (int y = 0; y < H; y++) {
            double rs = 0, rc = 0;
            for (int x = 0; x < W; x++) {
                int i = y * W + x;
                if (road[i] && d[i] > 3) { rs += Lum(im.P[i]); rc += 1; }
                sum[(y + 1) * (W + 1) + x + 1] = sum[y * (W + 1) + x + 1] + rs;
                cnt[(y + 1) * (W + 1) + x + 1] = cnt[y * (W + 1) + x + 1] + rc;
            }
        }
        int R = 9;
        var dev = new bool[N];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * W + x; if (!road[i] || d[i] <= minD) continue;
            int x0 = Math.Max(0, x - R), y0 = Math.Max(0, y - R), x1 = Math.Min(W, x + R + 1), y1 = Math.Min(H, y + R + 1);
            double s = sum[y1 * (W + 1) + x1] - sum[y0 * (W + 1) + x1] - sum[y1 * (W + 1) + x0] + sum[y0 * (W + 1) + x0];
            double c = cnt[y1 * (W + 1) + x1] - cnt[y0 * (W + 1) + x1] - cnt[y1 * (W + 1) + x0] + cnt[y0 * (W + 1) + x0];
            if (c < 10) continue;
            if (Math.Abs(Lum(im.P[i]) - s / c) > thr) dev[i] = true;
        }
        // components
        var seen = new bool[N]; var st = new Stack<int>(); var comp = new List<int>(); int found = 0;
        for (int i0 = 0; i0 < N; i0++) {
            if (!dev[i0] || seen[i0]) continue;
            comp.Clear(); st.Push(i0); seen[i0] = true;
            int minx = W, miny = H, maxx = 0, maxy = 0;
            while (st.Count > 0) {
                int i = st.Pop(); comp.Add(i); int x = i % W, y = i / W;
                if (x < minx) minx = x; if (x > maxx) maxx = x; if (y < miny) miny = y; if (y > maxy) maxy = y;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int j = ny * W + nx; if (!dev[j] || seen[j]) continue; seen[j] = true; st.Push(j);
                }
            }
            if (comp.Count > maxArea || maxx - minx > 16 || maxy - miny > 16) continue;
            found++;
            // mark the bbox grown by 2 px where the pixel is road
            for (int y = miny - 2; y <= maxy + 2; y++) for (int x = minx - 2; x <= maxx + 2; x++) {
                if (x < 0 || y < 0 || x >= W || y >= H) continue;
                int j = y * W + x; if (road[j]) marked[j] = true;
            }
        }
        Inpaint(im, road, marked);
        return found;
    }

    // Onion-peel fill: each marked pixel becomes the mean of its known road neighbours, outside in.
    public static void Inpaint(Img im, bool[] road, bool[] marked) {
        int W = im.W, H = im.H, N = W * H;
        var unk = new bool[N]; int left = 0;
        for (int i = 0; i < N; i++) if (marked[i]) { unk[i] = true; left++; }
        var next = new List<int>();
        while (left > 0) {
            next.Clear();
            for (int i = 0; i < N; i++) {
                if (!unk[i]) continue; int x = i % W, y = i / W;
                double r = 0, g = 0, b = 0, n = 0;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int j = ny * W + nx; if (unk[j] || !road[j]) continue;
                    double w = 1.0 / (dx * dx + dy * dy);
                    int c = im.P[j]; r += w * Img.R(c); g += w * Img.G(c); b += w * Img.B(c); n += w;
                }
                if (n > 0) { im.P[i] = Img.Rgb((int)Math.Round(r / n), (int)Math.Round(g / n), (int)Math.Round(b / n)); next.Add(i); }
            }
            if (next.Count == 0) break;
            foreach (int i in next) { unk[i] = false; left--; }
        }
    }

    // --- noise ---
    static double Hash(int x, int y, int seed) {
        unchecked {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / (double)0x1000000;
        }
    }
    public static double Noise(double x, double y, double scale, int seed) {
        x /= scale; y /= scale;
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
        double fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        double a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), e = Hash(xi + 1, yi + 1, seed);
        return (a + (b - a) * fx) + ((c + (e - c) * fx) - (a + (b - a) * fx)) * fy;
    }
    public static double Fbm(double x, double y, double scale, int seed) {
        return 0.6 * Noise(x, y, scale, seed) + 0.3 * Noise(x, y, scale / 2.1, seed + 7) + 0.1 * Noise(x, y, scale / 4.3, seed + 13);
    }

    static int Mix(int a, int b, double t) {
        if (t <= 0) return a; if (t >= 1) return b;
        return Img.Rgb((int)Math.Round(Img.R(a) + (Img.R(b) - Img.R(a)) * t),
                       (int)Math.Round(Img.G(a) + (Img.G(b) - Img.G(a)) * t),
                       (int)Math.Round(Img.B(a) + (Img.B(b) - Img.B(a)) * t));
    }
    // multiply-darken a colour (k<1 darker), with a small warm shift
    static int Shade(int c, double k, int warm) {
        return Img.Rgb((int)(Img.R(c) * k) + warm / 3, (int)(Img.G(c) * k), (int)(Img.B(c) * k) - warm);
    }

    // Local road half-width: max of d in a (2r+1) square window (separable max filter), road pixels only.
    public static float[] HalfWidth(float[] d, bool[] road, int W, int H, int r) {
        var a = new float[W * H]; var b = new float[W * H];
        for (int i = 0; i < W * H; i++) a[i] = road[i] ? Math.Min(d[i], 500f) : 0f;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            float m = 0; int x0 = Math.Max(0, x - r), x1 = Math.Min(W - 1, x + r);
            for (int k = x0; k <= x1; k += 2) { float v = a[y * W + k]; if (v > m) m = v; }
            b[y * W + x] = m;
        }
        for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) {
            float m = 0; int y0 = Math.Max(0, y - r), y1 = Math.Min(H - 1, y + r);
            for (int k = y0; k <= y1; k += 2) { float v = b[k * W + x]; if (v > m) m = v; }
            a[y * W + x] = m;
        }
        return a;
    }

    // Two broken wheel ruts at relative depth s (0 = edge, 1 = centre line), with a light lip below each.
    public static void Ruts(Img im, bool[] road, float[] d, float[] hw, double s, double wobble, double halfW,
                            double darkK, double lightK, double onThr, double visScale, double minD, int seed) {
        int W = im.W, H = im.H, N = W * H;
        var cov = new float[N];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * W + x; if (!road[i] || d[i] < minD) continue;
            double k = s * hw[i] + (Noise(x, y, 120, seed) - 0.5) * 2 * wobble;
            double dd = d[i]; if (Math.Abs(dd - k) > halfW + 2) continue;
            double vis = Fbm(x, y, visScale, seed + 31);
            double w = halfW * Math.Max(0, Math.Min(1, (vis - onThr) / 0.08));
            if (w <= 0) continue;
            cov[i] = (float)Math.Max(0, Math.Min(1, w + 0.5 - Math.Abs(dd - k)));
        }
        var orig = (int[])im.P.Clone();
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * W + x; if (!road[i]) continue;
            float c = cov[i];
            // lip: rut shape shifted 1 right, 2 down, outside the rut itself
            float lip = 0;
            if (x >= 1 && y >= 2) lip = Math.Max(0f, cov[(y - 2) * W + x - 1] - c);
            if (c > 0) im.P[i] = Mix(orig[i], Shade(orig[i], darkK, 6), c);
            else if (lip > 0) im.P[i] = Mix(orig[i], Light(orig[i], lightK), lip);
        }
    }

    // Breaks the dark edge line in short stretches on the lit side (inward normal facing up-left), by copying
    // grass from a few px further out over the line. dOut = distance of non-road pixels to the road.
    public static int BreakLines(Img im, bool[] road, float[] dOut, double maxDist, double facing, double scale,
                                 double thr, double off, int seed, bool[] broke) {
        int W = im.W, H = im.H, n = 0;
        var src = (int[])im.P.Clone();
        for (int y = 3; y < H - 3; y++) for (int x = 3; x < W - 3; x++) {
            int i = y * W + x; if (road[i] || dOut[i] > maxDist) continue;
            double gx = 0, gy = 0;
            for (int yy = y - 2; yy <= y + 2; yy++) for (int xx = x - 2; xx <= x + 2; xx++) {
                int j = yy * W + xx; gx += dOut[j + 1] - dOut[j - 1]; gy += dOut[j + W] - dOut[j - W];
            }
            double len = Math.Sqrt(gx * gx + gy * gy); if (len < 1e-6) continue;
            gx /= len; gy /= len;                       // outward (away from road)
            double nin = (-gx * -0.7071) + (-gy * -0.7071); // inward normal . up-left
            if (nin < facing) continue;
            double v = Fbm(x, y, scale, seed);
            double t = (v - thr) / 0.03; if (t <= 0) continue; if (t > 1) t = 1;
            // also fade with the facing so the break grows in, not a hard cut
            double f = Math.Min(1, (nin - facing) / 0.15); t *= f;
            int sx = (int)Math.Round(x + gx * off), sy = (int)Math.Round(y + gy * off);
            if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
            int sj = sy * W + sx; if (road[sj]) continue;
            im.P[i] = Mix(src[i], src[sj], t);
            if (broke != null && t > 0.5) broke[i] = true;
            n++;
        }
        return n;
    }

    static int Light(int c, double k) {
        return Img.Rgb((int)(Img.R(c) + (255 - Img.R(c)) * k), (int)(Img.G(c) + (255 - Img.G(c)) * k), (int)(Img.B(c) + (255 - Img.B(c)) * k * 0.8));
    }

    // Darker worn patches (crisp-edged cel blobs) away from the edges.
    public static void Patches(Img im, bool[] road, float[] d, double scale, double thr, double darkK, double minD, int seed) {
        int W = im.W, H = im.H;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * W + x; if (!road[i] || d[i] < minD) continue;
            double n = Fbm(x, y, scale, seed);
            double edgeFade = Math.Min(1, (d[i] - minD) / 6.0);
            double cov = Math.Max(0, Math.Min(1, (n - thr) / 0.012)) * edgeFade;
            if (cov <= 0) continue;
            im.P[i] = Mix(im.P[i], Shade(im.P[i], darkK, 4), cov);
        }
    }
}
