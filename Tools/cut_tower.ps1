# 새 화풍 타워 건물 그림 (GPT, 흰 배경) → Art/Sprites/<이름>.png
#   1) 테두리에서 이어진 흰 배경만 지우고, 외곽선 가장자리의 흰색을 빼서(un-mix) 흰 테두리가 남지 않게 한다
#   2) 탑만 잘라 게임 크기의 4/3배(PPU 128, 1080p에서 1칸 = 96px)로 줄인다. 기본 폭 120px = 화면 90px
#   3) 꼭대기 나무 바닥(주황 나무색)의 범위를 재서, 궁수 발 위치를 정할 숫자(탑 바닥에서의 높이, 칸)를 출력한다
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_tower.ps1 [-src <png>] [-name Tower_ArcherTower] [-width 120]
#   -centerBase: 아래 돌 기초의 가운데가 그림 가운데에 오게 왼쪽이나 오른쪽에 빈칸을 붙인다
#     (깃발처럼 한쪽으로 튀어나온 것이 있어도 건물이 자리 가운데에 선다). 이때 -width는 빈칸까지 포함한 폭.
#   -purple: 깃발·천의 보라를 진영 보라 #5E1F85 쪽(색상 277°)으로 진하게 (해골 궁수 두건과 같은 보정)
#   -front: <이름>_Front.png도 만든다 = 꼭대기 나무 바닥보다 앞(아래)에 있는 탑 부분. ArtBuilder가 궁수 앞에 그린다.
#   -warm: 차가운 회색 돌과 검은 선을 맵(빈 자리 돌 원, 외곽선 #3A362E)처럼 따뜻한 회갈색으로 옮기고 중간 밝기를 조금 밝힌다.
#     (12/8 제미나이 망루가 맵에서 혼자 청회색·검은 선이라 떠 보여서)
#     -warmLift: 중간 밝기를 밝히는 양 (기본 0.075), -warmGain: 돌·선 밝기 배율 (1보다 작으면 어둡게. 밝은 베이지 돌을 8장 "어두운 회갈색" 쪽으로)
#   -tall: 폭은 -width 그대로 두고 높이만 이 배율로 늘린다 (기본 1 = 원래 비율). 넓적한 그림을 조금 세울 때.
#   -outline: 바깥 외곽선을 이만큼(그림 px, 화면에서는 0.75배) 두껍게 한다 (기본 0 = 그대로).
#     원본을 9분의 1쯤으로 줄이면 굵은 외곽선이 1px로 얇아져서 맵의 바위·그루터기(2~3px 선)보다 연해 보이기 때문 (12/14).
#   -deckFrac/-deckSat/-deckMin: -front에서 나무 바닥을 찾을 범위(위에서 이 비율까지, 기본 0.45)와 나무 색 기준(최소 채도 0.25, 최소 밝기 50).
#     깃발이 높아 바닥이 그림 절반보다 아래에 있거나 돌이 베이지색이면 0.6 / 0.45 / 90 처럼 올린다.
#   -noDirt: 그림 아래쪽(-dirtFrom, 위에서 0.75부터)의 갈색 흙과 흙 둘레 짙은 선을 지운다. 돌, 이끼·풀, 해골, 벽 외곽선은 남긴다.
#     맵 안에 지은 탑을 흰 배경으로 지우면 흙 둘레가 짙은 선으로 딱 끊겨 풀 위에 접시를 깐 것처럼 보여서 (12/14).
#     흙 대신 땅 그림자는 게임 코드(TowerBase 그림자)가 깐다.
#   -holes: 테두리와 이어지지 않은 흰 배경 덩어리(팔과 몸 사이 등)도 이 px(원본 기준) 이상이면 지운다 (기본 0 = 안 함).
#     12/14 새 화풍 골렘 겨드랑이 사이 흰 배경이 남아서 (-holes 400).
param([string]$src = "$env:USERPROFILE\Downloads\해골 궁수\해골 궁수 망루 (새 화풍).png",
      [string]$name = 'Tower_ArcherTower',
      [int]$width = 120,
      [switch]$centerBase,
      [switch]$purple,
      [switch]$front,
      [switch]$warm,
      [double]$warmLift = 0.075,
      [double]$warmGain = 1.0,
      [double]$tall = 1.0,
      [double]$outline = 0,
      [double]$deckFrac = 0.45,
      [double]$deckSat = 0.25,
      [int]$deckMin = 50,
      [switch]$noDirt,
      [double]$dirtFrom = 0.75,
      [int]$holes = 0)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class TowerCut {
    static int Dist(byte[] p, int i) { return 255 - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); }

    public static Bitmap Cut(Bitmap src, int thresh) { return Cut(src, thresh, 0); }

    public static Bitmap Cut(Bitmap src, int thresh, int holeMin) {
        int W = src.Width, H = src.Height;
        var b32 = src.Clone(new Rectangle(0, 0, W, H), PixelFormat.Format32bppArgb);
        var d = b32.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        var bg = new bool[W * H]; var q = new Queue<int>();
        Action<int, int> push = (x, y) => { int k = y * W + x; if (!bg[k] && Dist(p, y * S + x * 4) <= thresh) { bg[k] = true; q.Enqueue(k); } };
        for (int x = 0; x < W; x++) { push(x, 0); push(x, H - 1); }
        for (int y = 0; y < H; y++) { push(0, y); push(W - 1, y); }
        while (q.Count > 0) {
            int k = q.Dequeue(), x = k % W, y = k / W;
            if (x > 0) push(x - 1, y); if (x < W - 1) push(x + 1, y);
            if (y > 0) push(x, y - 1); if (y < H - 1) push(x, y + 1);
        }
        // 닫힌 흰 구멍: 팔과 몸 사이처럼 테두리와 이어지지 않은 흰 배경 덩어리가 holeMin px 이상이면 배경으로 (작은 흰 반짝임은 남긴다)
        if (holeMin > 0) {
            var seen = new bool[W * H]; var comp = new List<int>(); var st = new Stack<int>();
            for (int k0 = 0; k0 < W * H; k0++) {
                if (bg[k0] || seen[k0] || Dist(p, (k0 / W) * S + (k0 % W) * 4) > thresh) continue;
                comp.Clear(); st.Push(k0); seen[k0] = true;
                while (st.Count > 0) {
                    int k = st.Pop(), x = k % W, y = k / W; comp.Add(k);
                    for (int n = 0; n < 4; n++) {
                        int xx = x + (n == 0 ? -1 : n == 1 ? 1 : 0), yy = y + (n == 2 ? -1 : n == 3 ? 1 : 0);
                        if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                        int kk = yy * W + xx;
                        if (!bg[kk] && !seen[kk] && Dist(p, yy * S + xx * 4) <= thresh) { seen[kk] = true; st.Push(kk); }
                    }
                }
                if (comp.Count >= holeMin) foreach (int k in comp) bg[k] = true;
            }
        }
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int k = y * W + x, i = y * S + x * 4;
            if (bg[k]) { p[i + 3] = 0; continue; }
            bool edge = false;
            for (int dy = -2; dy <= 2 && !edge; dy++) for (int dx = -2; dx <= 2; dx++) {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < W && yy < H && bg[yy * W + xx]) { edge = true; break; }
            }
            if (!edge) continue;
            // 외곽선 잉크는 약 (60,40,35): 흰색에 잉크가 얼마나 섞였는지(a)로 투명도를 정하고 흰색을 뺀다
            double a = Math.Max((255 - p[i + 2]) / 195.0, Math.Max((255 - p[i + 1]) / 215.0, (255 - p[i]) / 220.0));
            a = Math.Min(1, Math.Max(0, a));
            if (a < 0.02) { p[i + 3] = 0; continue; }
            for (int c = 0; c < 3; c++) p[i + c] = (byte)Math.Max(0, Math.Min(255, Math.Round((p[i + c] - (1 - a) * 255) / a)));
            p[i + 3] = (byte)Math.Round(a * 255);
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); b32.UnlockBits(d);
        return b32;
    }

    public static Rectangle Bounds(Bitmap b) {
        int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var p = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            if (p[y * d.Stride + x * 4 + 3] > 40) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
    }

    // 앞 난간 층: 꼭대기 나무 바닥(위쪽 topFrac 안에서 가장 큰 나무색 덩어리 = 깃대·사다리 제외)의
    // 각 세로줄 가장 아래 픽셀보다 아래에 있는 탑 픽셀만 남긴다 → 바닥 위에 선 궁수 앞에 그리면 톱니 난간이 다리를 가린다.
    // 바닥이 없는 세로줄은 가장 가까운 바닥 세로줄의 높이를 쓴다. stats = 바닥 x0,x1,y0,y1,무게중심 cx,cy (픽셀)
    // minSat·minMax: 나무로 볼 최소 채도·최소 밝기(0~255). 기본 0.25·50. 돌이 베이지(채도 0.25~0.3)이거나 짙은 갈색 외곽선이
    // 바닥과 이어지는 그림은 0.45·90으로 올려서 바닥 나무만 잡는다 (12/14 이끼 망루).
    public static Bitmap Front(Bitmap b, double topFrac, double minSat, int minMax, out double[] stats) {
        int W = b.Width, H = b.Height;
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        var wood = new bool[W * H]; int yMax = (int)(H * topFrac);
        for (int y = 0; y < yMax; y++) for (int x = 0; x < W; x++) {
            int i = y * S + x * 4; if (p[i + 3] < 200) continue;
            int bl = p[i], g = p[i + 1], r = p[i + 2];
            int mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl)); if (mx < minMax || mx - mn < minSat * mx || r != mx || g < bl) continue;
            double h = 60.0 * (g - bl) / (mx - mn); if (h < 12 || h > 50) continue;
            wood[y * W + x] = true;
        }
        var label = new int[W * H]; int best = 0, bestN = 0, id = 0; var st = new Stack<int>();
        for (int k = 0; k < W * H; k++) {
            if (!wood[k] || label[k] != 0) continue;
            id++; int n = 0; label[k] = id; st.Push(k);
            while (st.Count > 0) { int q = st.Pop(); n++; int x = q % W, y = q / W;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int xx = x + dx, yy = y + dy;
                    if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue; int z = yy * W + xx;
                    if (wood[z] && label[z] == 0) { label[z] = id; st.Push(z); } } }
            if (n > bestN) { bestN = n; best = id; }
        }
        var low = new int[W]; for (int x = 0; x < W; x++) low[x] = -1;
        int x0 = W, x1 = -1, y0 = H, y1 = -1; double sx = 0, sy = 0;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (label[y * W + x] == best && best > 0) {
            if (y > low[x]) low[x] = y; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); sx += x; sy += y; }
        stats = new double[] { x0, x1, y0, y1, bestN == 0 ? 0 : sx / bestN, bestN == 0 ? 0 : sy / bestN, bestN };
        // 바닥 안쪽인데 나무가 안 잡힌 세로줄(짙은 판자 틈)은 양옆 가장 가까운 바닥 세로줄 중 더 낮은 쪽을 쓴다
        for (int x = x0 + 1; x < x1; x++) if (low[x] < 0) {
            int l = x - 1; while (l > x0 && low[l] < 0) l--;
            int r2 = x + 1; while (r2 < x1 && low[r2] < 0) r2++;
            low[x] = Math.Max(low[l], low[r2]);
        }
        // 판자 틈 세로줄은 가장 아래 나무 픽셀이 조금 높게 잡혀서 앞 층 위로 점이 튀어나온다 → 바닥 안쪽은 양옆 2칸 중 가장 낮은 값
        if (x1 > x0) { var lw = (int[])low.Clone(); for (int x = x0; x <= x1; x++) for (int k = Math.Max(x0, x - 2); k <= Math.Min(x1, x + 2); k++) low[x] = Math.Max(low[x], lw[k]); }
        // 바닥 앞 끝의 그늘진 나무(밝기·채도가 낮아 나무로 안 잡힌 1~3px)가 앞 층 톱니 위에 남지 않게, 바로 아래가 진한 갈색이면 3px까지 더 내린다
        for (int x = x0; x <= x1; x++) for (int t = 0; t < 3 && low[x] >= 0 && low[x] + 1 < H; t++) {
            int i = (low[x] + 1) * S + x * 4; int bl = p[i], g = p[i + 1], r = p[i + 2]; int mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl));
            if (p[i + 3] < 128 || mx < 70 || mx == mn || r != mx || mx - mn < 0.5 * mx) break;   // 70 미만 = 톱니 돌의 짙은 외곽선은 남긴다
            double hh = 60.0 * (g - bl) / (mx - mn); if (hh < 15 || hh > 45) break;
            low[x]++;
        }
        for (int x = 0; x < W; x++) if (low[x] < 0) low[x] = x < x0 ? low[x0] : low[x1];
        var o = new byte[p.Length];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (y > low[x]) Array.Copy(p, y * S + x * 4, o, y * S + x * 4, 4);
        var ob = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        var od = ob.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(o, 0, od.Scan0, o.Length); ob.UnlockBits(od);
        return ob;
    }

    // 위쪽 절반의 주황 나무색 픽셀: 범위와 무게중심 (x0,x1,y0,y1,cx,cy)
    public static double[] Wood(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var p = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        double sx = 0, sy = 0; int n = 0, x0 = 9999, x1 = -1, y0 = 9999, y1 = -1;
        for (int y = 0; y < b.Height / 2; y++) for (int x = 0; x < b.Width; x++) {
            int i = y * d.Stride + x * 4; int bl = p[i], g = p[i + 1], r = p[i + 2];
            if (p[i + 3] < 200) continue;
            int mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl));
            if (mx < 110 || mx - mn < 60 || r != mx || g <= bl) continue;
            double h = 60.0 * (g - bl) / (mx - mn);
            if (h < 20 || h > 48) continue;
            sx += x; sy += y; n++; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
        }
        return n == 0 ? null : new double[] { x0, x1, y0, y1, sx / n, sy / n, n };
    }

    // 돌·선을 맵처럼 따뜻한 회갈색으로: 채도 낮은 픽셀(돌, 외곽선, 돌 틈)의 색상을 hue로 옮기고,
    // 어두울수록 채도를 높게 준다(satDark → satLight). 중간 밝기는 lift만큼 밝힌다(가장 어두운 선은 그대로).
    // 채도 0.18 이하는 다 바꾸고 0.30 이상(나무, 깃발)은 그대로, 사이는 섞는다. 원래 채도가 더 높으면(뼈) 그 채도를 둔다.
    public static void Warm(Bitmap b, double hue, double satDark, double satLight, double lift, double gain) {
        int W = b.Width, H = b.Height;
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * S + x * 4; if (p[i + 3] == 0) continue;
            double bl = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0;
            double mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl));
            double v = mx, s = mx > 0 ? (mx - mn) / mx : 0;
            double w = s <= 0.18 ? 1 : s >= 0.30 ? 0 : (0.30 - s) / 0.12;
            if (w <= 0) continue;
            double t = Math.Max(0, Math.Min(1, (v - 0.2) / 0.15)); t = t * t * (3 - 2 * t);
            double v2 = Math.Min(1, (v + lift * 4 * v * (1 - v) * t) * gain);
            double k = Math.Max(0, Math.Min(1, (v2 - 0.2) / 0.5));
            double s2 = Math.Max(satDark + (satLight - satDark) * k, s);
            double nr, ng, nb; Hsv(hue, s2, v2, out nr, out ng, out nb);
            p[i + 2] = (byte)Math.Round(255 * (r + (nr - r) * w));
            p[i + 1] = (byte)Math.Round(255 * (g + (ng - g) * w));
            p[i] = (byte)Math.Round(255 * (bl + (nb - bl) * w));
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d);
    }

    static void Hsv(double h, double s, double v, out double r, out double g, out double b) {
        double c = v * s, hp = (h % 360) / 60.0, xx = c * (1 - Math.Abs(hp % 2 - 1)), m = v - c;
        double r1 = 0, g1 = 0, b1 = 0;
        if (hp < 1) { r1 = c; g1 = xx; } else if (hp < 2) { r1 = xx; g1 = c; } else if (hp < 3) { g1 = c; b1 = xx; }
        else if (hp < 4) { g1 = xx; b1 = c; } else if (hp < 5) { r1 = xx; b1 = c; } else { r1 = c; b1 = xx; }
        r = r1 + m; g = g1 + m; b = b1 + m;
    }

    // 바깥 외곽선 두껍게: 불투명 픽셀(알파 128 이상)에서 radius px 밖까지 외곽선 색을 깔고 그 위에 탑을 다시 얹는다.
    // 외곽선 색 = 빈 곳과 닿은 가장자리 픽셀 중 어두운 것들의 평균 = 그림의 원래 선 색. 돌 틈 같은 안쪽 선은 건드리지 않는다.
    public static string Outline(Bitmap b, double radius) {
        int W = b.Width, H = b.Height;
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        var solid = new bool[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) solid[y * W + x] = p[y * S + x * 4 + 3] >= 128;
        double sr = 0, sg = 0, sb = 0; int n = 0;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            if (!solid[y * W + x]) continue;
            bool edge = x == 0 || y == 0 || x == W - 1 || y == H - 1 || !solid[y * W + x - 1] || !solid[y * W + x + 1] || !solid[(y - 1) * W + x] || !solid[(y + 1) * W + x];
            if (!edge) continue;
            int i = y * S + x * 4; double lum = 0.299 * p[i + 2] + 0.587 * p[i + 1] + 0.114 * p[i];
            if (lum >= 90) continue;
            sr += p[i + 2]; sg += p[i + 1]; sb += p[i]; n++;
        }
        double cr = n > 0 ? sr / n : 0x3A, cg = n > 0 ? sg / n : 0x2C, cb = n > 0 ? sb / n : 0x22;
        int R = (int)Math.Ceiling(radius) + 1;
        var o = new byte[p.Length];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * S + x * 4;
            double best = 1e9;
            for (int dy = -R; dy <= R; dy++) for (int dx = -R; dx <= R; dx++) {
                int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= W || yy >= H || !solid[yy * W + xx]) continue;
                double dd = Math.Sqrt(dx * dx + dy * dy); if (dd < best) best = dd;
            }
            double a = Math.Max(0, Math.Min(1, radius + 1 - best));
            double sa = p[i + 3] / 255.0, oa = sa + a * (1 - sa);
            if (oa <= 0) continue;
            o[i + 2] = (byte)Math.Round((p[i + 2] * sa + cr * a * (1 - sa)) / oa);
            o[i + 1] = (byte)Math.Round((p[i + 1] * sa + cg * a * (1 - sa)) / oa);
            o[i] = (byte)Math.Round((p[i] * sa + cb * a * (1 - sa)) / oa);
            o[i + 3] = (byte)Math.Round(oa * 255);
        }
        Marshal.Copy(o, 0, d.Scan0, o.Length); b.UnlockBits(d);
        return string.Format("outline +{0} px, colour #{1:X2}{2:X2}{3:X2} from {4} edge px", radius, (int)cr, (int)cg, (int)cb, n);
    }

    // 흙 지우기: 아래쪽 띠(y >= fromFrac*H)에서 바깥 빈 곳부터 "흙 갈색" 또는 "남길 색과 닿지 않은 짙은 선"을 따라 번지며 지운다.
    // 남길 색 = 회색 돌(채도 낮음), 초록 이끼·풀, 밝은 색(해골). 짙은 선이라도 남길 색과 2px 안에 닿아 있으면 그 물체의 외곽선이라 남긴다.
    // 해골 안의 갈색 음영은 해골 외곽선에 막혀 바깥에서 닿지 않으므로 남는다. 지운 뒤 남은 6px 미만 부스러기도 지운다.
    // 흙 = 진한 갈색(채도 0.55 이상, 색상 15~46°, 밝기 0.72 미만). 이 그림들의 돌·바위는 베이지·올리브라 채도 0.22~0.46, 해골 음영 0.37,
    // 흙은 채도 0.6~0.9 (12/14 두 망루 그림에서 잰 값. 높은 탑 그림의 흙은 노란 갈색 45°, 밝은 주황 0.65까지 있어 범위를 넓혔다).
    static int Kind(byte[] p, int i) {   // 0 = 빈 곳, 1 = 남김, 2 = 흙, 3 = 짙은 선
        if (p[i + 3] < 40) return 0;
        double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0;
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), s = mx > 0 ? (mx - mn) / mx : 0, v = mx;
        double h = 0; if (mx > mn) { if (mx == r) h = 60 * (g - b) / (mx - mn); else if (mx == g) h = 120 + 60 * (b - r) / (mx - mn); else h = 240 + 60 * (r - g) / (mx - mn); if (h < 0) h += 360; }
        double lum = 0.299 * r + 0.587 * g + 0.114 * b;
        if (lum < 0.30) return 3;
        if (s >= 0.55 && h >= 15 && h <= 46 && v < 0.72) return 2;
        return 1;
    }

    public static string NoDirt(Bitmap bm, double fromFrac) {
        int W = bm.Width, H = bm.Height, y0 = (int)(H * fromFrac);
        var d = bm.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        var kind = new int[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) kind[y * W + x] = Kind(p, y * S + x * 4);
        var nearKeep = new bool[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            if (kind[y * W + x] != 1) continue;
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { int xx = x + dx, yy = y + dy; if (xx >= 0 && yy >= 0 && xx < W && yy < H) nearKeep[yy * W + xx] = true; }
        }
        var gone = new bool[W * H]; var q = new Queue<int>();
        for (int y = y0; y < H; y++) for (int x = 0; x < W; x++) if (kind[y * W + x] == 0) { gone[y * W + x] = true; q.Enqueue(y * W + x); }
        int removed = 0;
        while (q.Count > 0) {
            int c = q.Dequeue(), cx = c % W, cy = c / W;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                int xx = cx + dx, yy = cy + dy; if (xx < 0 || yy < y0 || xx >= W || yy >= H) continue;
                int z = yy * W + xx; if (gone[z]) continue;
                int k = kind[z];
                if (k == 2 || (k == 3 && !nearKeep[z])) { gone[z] = true; removed++; q.Enqueue(z); }
            }
        }
        for (int z = 0; z < W * H; z++) if (gone[z]) p[(z / W) * S + (z % W) * 4 + 3] = 0;
        // 부스러기: 아래쪽 띠 안에서 6px 미만으로 떨어져 남은 불투명 덩어리
        var seen = new bool[W * H]; int crumbs = 0; var st = new Stack<int>(); var comp = new List<int>();
        for (int y = y0; y < H; y++) for (int x = 0; x < W; x++) {
            int z = y * W + x; if (seen[z] || p[y * S + x * 4 + 3] < 40) continue;
            comp.Clear(); st.Push(z); seen[z] = true; bool touchesTop = false;
            while (st.Count > 0) { int c = st.Pop(); comp.Add(c); int cx = c % W, cy = c / W; if (cy <= y0) touchesTop = true;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int xx = cx + dx, yy = cy + dy;
                    if (xx < 0 || yy < y0 || xx >= W || yy >= H) continue; int zz = yy * W + xx;
                    if (!seen[zz] && p[yy * S + xx * 4 + 3] >= 40) { seen[zz] = true; st.Push(zz); } } }
            if (!touchesTop && comp.Count < 6) { foreach (int c in comp) p[(c / W) * S + (c % W) * 4 + 3] = 0; crumbs += comp.Count; }
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); bm.UnlockBits(d);
        return string.Format("noDirt: removed {0} dirt/edge px and {1} crumb px below y {2}", removed, crumbs, y0);
    }
}
"@
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Assets\_Project\Art\Sprites'

$srcBmp = New-Object System.Drawing.Bitmap $src
$cut = [TowerCut]::Cut($srcBmp, 40, $holes)
$r = [TowerCut]::Bounds($cut)
"source $($srcBmp.Width)x$($srcBmp.Height), tower box: $r"
if ($centerBase) {
  # 아래 8% 줄에서 불투명한 가장 왼쪽·오른쪽의 가운데 = 기초 가운데
  $bx0 = $cut.Width; $bx1 = -1
  for ($y = [int]($r.Bottom - $r.Height * 0.08); $y -lt $r.Bottom; $y++) {
    for ($x = $r.Left; $x -lt $r.Right; $x++) { if ($cut.GetPixel($x, $y).A -gt 128) { if ($x -lt $bx0) { $bx0 = $x }; if ($x -gt $bx1) { $bx1 = $x } } }
  }
  $bc = ($bx0 + $bx1 + 1) / 2.0
  $half = [Math]::Ceiling([Math]::Max($bc - $r.Left, $r.Right - $bc))
  $r = [System.Drawing.Rectangle]::new([int][Math]::Floor($bc - $half), $r.Y, [int](2 * $half), $r.Height)
  "base x {0}..{1}, centred box: {2}" -f $bx0, $bx1, $r
}

$k = $width / $r.Width
$h = [int][Math]::Round($r.Height * $k * $tall)
$pad = 1 + [int][Math]::Ceiling($outline)
$W = $width + 2 * $pad; $H = $h + 2 * $pad
$small = [System.Drawing.Bitmap]::new($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
$g = [System.Drawing.Graphics]::FromImage($small)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
$g.DrawImage($cut, [System.Drawing.RectangleF]::new($pad, $pad, [float]$width, [float]$h), [System.Drawing.RectangleF]::new($r.X, $r.Y, $r.Width, $r.Height), [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$final = $small.Clone([System.Drawing.Rectangle]::new(0, 0, $W, $H), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
# 흙은 보라 보정 전에 지운다 (흙 가장자리의 붉은 갈색이 보라로 물들면 흙 색 기준에 안 걸려 분홍 점으로 남는다)
if ($noDirt) { [TowerCut]::NoDirt($final, $dirtFrom) }
if ($purple) {
  . "$PSScriptRoot\sheet_lib.ps1"
  $plain = $final; $final = [Recolor]::HueSwap($plain, 260, 320, 0.3, 0.25, 2, 250, 325, 0.15, 277, 1.45, 0.95); $plain.Dispose()
}
if ($warm) { [TowerCut]::Warm($final, 35, 0.20, 0.08, $warmLift, $warmGain) }
if ($outline -gt 0) { [TowerCut]::Outline($final, $outline) }
$out = Join-Path $outDir ($name + '.png')
$final.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $out  ($W x $H px = {0:N0} x {1:N0} px on a 1080p screen)" -f ($W * 0.75), ($H * 0.75)
if ($front) {
  $fs = $null; $fb = [TowerCut]::Front($final, $deckFrac, $deckSat, $deckMin, [ref]$fs)
  $fout = Join-Path $outDir ($name + '_Front.png'); $fb.Save($fout, [System.Drawing.Imaging.ImageFormat]::Png); $fb.Dispose()
  $ppu = 128.0
  "saved $fout"
  "floor x {0:N3}..{1:N3}, y from tower bottom {2:N3}..{3:N3}, centre ({4:N3}, {5:N3}) units, {6} px" -f (($fs[0] - $W / 2) / $ppu), (($fs[1] + 1 - $W / 2) / $ppu), (($H - 1 - $fs[3]) / $ppu), (($H - $fs[2]) / $ppu), (($fs[4] - $W / 2) / $ppu), (($H - $fs[5]) / $ppu), $fs[6]
}

$wood = [TowerCut]::Wood($final)
if ($wood) {
  $ppu = 128.0
  "deck (wood) x {0:N3}..{1:N3}, y from tower bottom {2:N3}..{3:N3}, centre ({4:N3}, {5:N3}) units" -f (($wood[0] - $W / 2) / $ppu), (($wood[1] - $W / 2) / $ppu), (($H - $wood[3]) / $ppu), (($H - $wood[2]) / $ppu), (($wood[4] - $W / 2) / $ppu), (($H - $wood[5]) / $ppu)
}
$srcBmp.Dispose(); $cut.Dispose(); $small.Dispose(); $final.Dispose()
