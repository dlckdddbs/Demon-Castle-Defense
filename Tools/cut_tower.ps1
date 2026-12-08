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
param([string]$src = "$env:USERPROFILE\Downloads\해골 궁수\해골 궁수 망루 (새 화풍).png",
      [string]$name = 'Tower_ArcherTower',
      [int]$width = 120,
      [switch]$centerBase,
      [switch]$purple,
      [switch]$front,
      [switch]$warm,
      [double]$warmLift = 0.075,
      [double]$warmGain = 1.0)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class TowerCut {
    static int Dist(byte[] p, int i) { return 255 - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); }

    public static Bitmap Cut(Bitmap src, int thresh) {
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
    public static Bitmap Front(Bitmap b, double topFrac, out double[] stats) {
        int W = b.Width, H = b.Height;
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        var wood = new bool[W * H]; int yMax = (int)(H * topFrac);
        for (int y = 0; y < yMax; y++) for (int x = 0; x < W; x++) {
            int i = y * S + x * 4; if (p[i + 3] < 200) continue;
            int bl = p[i], g = p[i + 1], r = p[i + 2];
            int mx = Math.Max(r, Math.Max(g, bl)), mn = Math.Min(r, Math.Min(g, bl)); if (mx < 50 || mx - mn < 0.25 * mx || r != mx || g < bl) continue;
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
}
"@
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Assets\_Project\Art\Sprites'

$srcBmp = New-Object System.Drawing.Bitmap $src
$cut = [TowerCut]::Cut($srcBmp, 40)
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
$h = [int][Math]::Round($r.Height * $k)
$W = $width + 2; $H = $h + 2
$small = [System.Drawing.Bitmap]::new($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
$g = [System.Drawing.Graphics]::FromImage($small)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
$g.DrawImage($cut, [System.Drawing.RectangleF]::new(1, 1, [float]$width, [float]$h), [System.Drawing.RectangleF]::new($r.X, $r.Y, $r.Width, $r.Height), [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$final = $small.Clone([System.Drawing.Rectangle]::new(0, 0, $W, $H), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
if ($purple) {
  . "$PSScriptRoot\sheet_lib.ps1"
  $plain = $final; $final = [Recolor]::HueSwap($plain, 260, 320, 0.3, 0.25, 2, 250, 325, 0.15, 277, 1.45, 0.95); $plain.Dispose()
}
if ($warm) { [TowerCut]::Warm($final, 35, 0.20, 0.08, $warmLift, $warmGain) }
$out = Join-Path $outDir ($name + '.png')
$final.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $out  ($W x $H px = {0:N0} x {1:N0} px on a 1080p screen)" -f ($W * 0.75), ($H * 0.75)
if ($front) {
  $fs = $null; $fb = [TowerCut]::Front($final, 0.45, [ref]$fs)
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
