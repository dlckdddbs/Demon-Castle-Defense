// 강 배경 나무다리 손보기 (2026-12-14): 그림자 + 판자 색만. 좌표는 river_background.ps1 결과(1920x1080) 전용.
//   1) 판자마다 밝기·채도를 조금씩 다르게 (똑같이 복사한 판자처럼 보이던 것). 테두리·이음매·밧줄은 그대로.
//   2) 그림자: 다리 바닥이 앞쪽 물·풀에, 앞(아래)·오른쪽 기둥이 풀에 드리운다 (빛은 왼쪽 위).
//      진하기는 지도의 나무 문 그림자와 같은 ×0.70, 가장자리가 딱 끊어지는 그림자.
// 밧줄 처짐·받침 통나무·장식 끈 지우기도 해 봤지만 사용자가 "세세한 건 말고 그림자랑 판자색만"이라 뺐다.
using System;
using System.Collections.Generic;

public static class Bridge {
    public static double ShadowMul = 0.70;
    public static string Log = "";

    // 판자 길이 방향(왼쪽 위 → 오른쪽 아래)의 수직: 이 좌표가 같으면 같은 판자
    static readonly double NX = 0.595, NY = -0.804;

    static int W, H;
    static double[] R0, G0, B0, R, G, B;

    static double Lum(double r, double g, double b) { return 0.30 * r + 0.59 * g + 0.11 * b; }
    static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

    static bool InPoly(double[] p, double x, double y) {
        bool c = false; int n = p.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++) {
            double xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
            if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi) + xi)) c = !c;
        }
        return c;
    }
    static double Cover(double[] p, int x, int y, double ox, double oy) { // 4x4 슈퍼샘플 덮임 비율
        int n = 0; for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) if (InPoly(p, x + (i + 0.5) / 4 - ox, y + (j + 0.5) / 4 - oy)) n++;
        return n / 16.0;
    }

    // 다리 바닥 실루엣 (기둥 제외)
    static readonly double[] Deck = {
        781, 589,   1047, 486,   1128, 542,   1130, 588,   1052, 626,   1000, 655,   940, 686,   903, 694,
        862, 684,   775, 620,   779, 604 };
    // 기둥: 왼쪽, 앞(아래), 뒤(오른쪽 위), 오른쪽
    static readonly double[][] Posts = {
        new double[] { 748, 546, 781, 546, 781, 618, 765, 621, 748, 613 },
        new double[] { 870, 630, 901, 630, 901, 708, 886, 712, 870, 708 },
        new double[] { 1016, 442, 1048, 442, 1048, 488, 1033, 498, 1016, 488 },
        new double[] { 1129, 508, 1163, 508, 1163, 586, 1146, 591, 1129, 586 } };
    static bool InPost(double x, double y) { foreach (var p in Posts) if (InPoly(p, x, y)) return true; return false; }

    // ---------- 판자 위 밧줄 (색을 바꾸지 않게 빼 둔다) ----------
    static double RopeScore(int k) { double mx = Math.Max(R0[k], Math.Max(G0[k], B0[k])), mn = Math.Min(R0[k], Math.Min(G0[k], B0[k])); return Lum(R0[k], G0[k], B0[k]) - 0.5 * (mx - mn); }
    static bool[] rope;
    static void FindNearRope() {
        // 앞 기둥 → 오른쪽 기둥 밧줄: 세로 5px 합이 가장 밝은(옅은 베이지) 곳을 따라가고 2차식으로 다듬는다
        int x0 = 903, x1 = 1128; double ya = 648, yb = 547;
        var xs = new List<double>(); var ys = new List<double>();
        for (int x = x0 + 3; x <= x1 - 3; x++) {
            double g = ya + (yb - ya) * (x - x0) / (x1 - x0); double best = -1e9; int by = 0;
            for (int y = (int)g - 14; y <= (int)g + 14; y++) { double s = 0; for (int d = -2; d <= 2; d++) s += RopeScore((y + d) * W + x); if (s > best) { best = s; by = y; } }
            xs.Add(x - x0); ys.Add(by);
        }
        double a = 0, b = 0, c = 0; var keep = new bool[xs.Count]; for (int i = 0; i < keep.Length; i++) keep[i] = true;
        for (int it = 0; it < 4; it++) {
            double s0 = 0, s1 = 0, s2 = 0, s3 = 0, s4 = 0, t0 = 0, t1 = 0, t2 = 0;
            for (int i = 0; i < xs.Count; i++) if (keep[i]) { double t = xs[i], y = ys[i]; s0++; s1 += t; s2 += t * t; s3 += t * t * t; s4 += t * t * t * t; t0 += y; t1 += y * t; t2 += y * t * t; }
            double[,] m = { { s0, s1, s2, t0 }, { s1, s2, s3, t1 }, { s2, s3, s4, t2 } };
            for (int cc = 0; cc < 3; cc++) for (int r = cc + 1; r < 3; r++) { double f = m[r, cc] / m[cc, cc]; for (int k = cc; k < 4; k++) m[r, k] -= f * m[cc, k]; }
            c = m[2, 3] / m[2, 2]; b = (m[1, 3] - m[1, 2] * c) / m[1, 1]; a = (m[0, 3] - m[0, 1] * b - m[0, 2] * c) / m[0, 0];
            for (int i = 0; i < xs.Count; i++) keep[i] = Math.Abs(ys[i] - (a + b * xs[i] + c * xs[i] * xs[i])) <= 2.5;
        }
        rope = new bool[W * H];
        for (int x = x0; x <= x1; x++) {
            double t = x - x0, yc = a + b * t + c * t * t;
            for (int y = (int)yc - 8; y <= (int)yc + 8; y++) if (Math.Abs(y + 0.5 - yc) <= 6.5) rope[y * W + x] = true;
        }
        // 매듭과 늘어진 끈 (x 1019~1039)
        for (int x = 1016; x <= 1040; x++) for (int y = 588; y <= 624; y++) rope[y * W + x] = true;
        Log += string.Format("near rope y({0})={1:F1} y({2})={3:F1}\n", x0, a, x1, a + b * (x1 - x0) + c * (x1 - x0) * (x1 - x0));
    }

    // ---------- 판자 색 ----------
    static void PlankTint() {
        // 이음매 찾기: 바닥 픽셀을 판자 수직 좌표 u로 모아서 어두운 픽셀이 많은 곳
        var dark = new Dictionary<int, int>(); var cnt = new Dictionary<int, int>();
        for (int y = 440; y < 720; y++) for (int x = 770; x < 1140; x++) {
            if (!InPoly(Deck, x + 0.5, y + 0.5) || InPost(x + 0.5, y + 0.5) || rope[y * W + x]) continue;
            int k = y * W + x, u = (int)Math.Floor(x * NX + y * NY);
            if (!cnt.ContainsKey(u)) { cnt[u] = 0; dark[u] = 0; }
            cnt[u]++; if (Lum(R0[k], G0[k], B0[k]) < 80) dark[u]++;
        }
        var us = new List<int>(cnt.Keys); us.Sort();
        var seams = new List<double>(); int runStart = int.MinValue, last = int.MinValue;
        foreach (int u in us) {
            bool s = cnt[u] > 20 && dark[u] > 0.35 * cnt[u];
            if (s) { if (u - last > 6) { if (runStart != int.MinValue) seams.Add((runStart + last) / 2.0); runStart = u; } last = u; }
        }
        if (runStart != int.MinValue) seams.Add((runStart + last) / 2.0);
        Log += "seams u: " + string.Join(", ", seams) + "\n";
        // 판자 번호별 밝기·채도 (손으로 고름: 이웃 판자끼리 확실히 다르고, 한두 장은 바랜 회갈색)
        double[] lv = { 1.00, 0.93, 1.05, 0.96, 0.90, 1.04, 0.95, 1.06, 0.92, 1.00, 0.97, 1.03 };
        double[] sv = { 1.00, 0.92, 1.00, 0.80, 0.96, 1.00, 0.88, 1.00, 0.84, 0.95, 1.00, 0.92 };
        for (int y = 440; y < 720; y++) for (int x = 770; x < 1140; x++) {
            double cov = Cover(Deck, x, y, 0, 0); if (cov <= 0) continue;
            int k = y * W + x; if (InPost(x + 0.5, y + 0.5) || rope[k]) continue;
            double u = x * NX + y * NY; int idx = 0; foreach (double s in seams) if (u > s) idx++;
            double keep = Clamp01((Lum(R[k], G[k], B[k]) - 70) / 40.0) * cov; // 테두리·이음매(어두운 선)는 그대로
            double fl = 1 + (lv[idx % lv.Length] - 1) * keep, fs = 1 + (sv[idx % sv.Length] - 1) * keep;
            double r = R[k] * fl, g = G[k] * fl, b = B[k] * fl, m = Lum(r, g, b);
            R[k] = m + (r - m) * fs; G[k] = m + (g - m) * fs; B[k] = m + (b - m) * fs;
        }
    }

    // ---------- 그림자 ----------
    static void Shadows() {
        var sh = new double[W * H];
        double vx = 9, vy = 11; // 바닥 그림자 = 바닥 실루엣을 오른쪽 아래로 민 것
        for (int y = 440; y < 760; y++) for (int x = 740; x < 1220; x++) {
            double own = Cover(Deck, x, y, 0, 0); foreach (var p in Posts) own = Math.Max(own, Cover(p, x, y, 0, 0));
            if (own >= 1) continue;
            double s = Cover(Deck, x, y, vx, vy);
            // 기둥 그림자: 밑동 타원을 오른쪽 아래로 끌어 늘인다 (앞·오른쪽 기둥만. 왼쪽은 기둥 왼편으로 삐져나오고, 뒤쪽은 판자 위 얼룩처럼 보여서 뺌)
            for (int pi = 1; pi < Posts.Length; pi += 2) {
                var p = Posts[pi]; double cx = (p[0] + p[2]) / 2, by = p[7] - 5, rx = (p[2] - p[0]) / 2 * 0.95, ry = 5;
                for (double t = 0; t <= 1.0; t += 0.05) {
                    double ex = (x + 0.5 - (cx + 24 * t)) / rx, ey = (y + 0.5 - (by + 11 * t)) / ry;
                    if (ex * ex + ey * ey <= 1) { s = 1; break; }
                }
            }
            sh[y * W + x] = s * (1 - own);
        }
        for (int i = 0; i < sh.Length; i++) {
            if (sh[i] <= 0) continue; double m = 1 - (1 - ShadowMul) * sh[i];
            R[i] *= m * 1.01; G[i] *= m * 0.98; B[i] *= m * 0.99;
        }
    }

    public static void Fix(Img im) {
        W = im.W; H = im.H; Log = "";
        R0 = new double[W * H]; G0 = new double[W * H]; B0 = new double[W * H];
        for (int i = 0; i < W * H; i++) { R0[i] = Img.R(im.P[i]); G0[i] = Img.G(im.P[i]); B0[i] = Img.B(im.P[i]); }
        R = (double[])R0.Clone(); G = (double[])G0.Clone(); B = (double[])B0.Clone();
        FindNearRope();
        PlankTint();
        Shadows();
        for (int i = 0; i < W * H; i++)
            im.P[i] = Img.Rgb((int)Math.Round(Math.Max(0, Math.Min(255, R[i]))), (int)Math.Round(Math.Max(0, Math.Min(255, G[i]))), (int)Math.Round(Math.Max(0, Math.Min(255, B[i]))));
    }
}
