# 새 화풍 타워 건물 그림 (GPT, 흰 배경) → Art/Sprites/<이름>.png
#   1) 테두리에서 이어진 흰 배경만 지우고, 외곽선 가장자리의 흰색을 빼서(un-mix) 흰 테두리가 남지 않게 한다
#   2) 탑만 잘라 게임 크기의 4/3배(PPU 128, 1080p에서 1칸 = 96px)로 줄인다. 기본 폭 120px = 화면 90px
#   3) 꼭대기 나무 바닥(주황 나무색)의 범위를 재서, 궁수 발 위치를 정할 숫자(탑 바닥에서의 높이, 칸)를 출력한다
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_tower.ps1 [-src <png>] [-name Tower_ArcherTower] [-width 120]
param([string]$src = "$env:USERPROFILE\Downloads\해골 궁수\해골 궁수 망루 (새 화풍).png",
      [string]$name = 'Tower_ArcherTower',
      [int]$width = 120)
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
}
"@
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Assets\_Project\Art\Sprites'

$srcBmp = New-Object System.Drawing.Bitmap $src
$cut = [TowerCut]::Cut($srcBmp, 40)
$r = [TowerCut]::Bounds($cut)
"source $($srcBmp.Width)x$($srcBmp.Height), tower box: $r"

$k = $width / $r.Width
$h = [int][Math]::Round($r.Height * $k)
$W = $width + 2; $H = $h + 2
$small = [System.Drawing.Bitmap]::new($W, $H, [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
$g = [System.Drawing.Graphics]::FromImage($small)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
$g.DrawImage($cut, [System.Drawing.RectangleF]::new(1, 1, [float]$width, [float]$h), [System.Drawing.RectangleF]::new($r.X, $r.Y, $r.Width, $r.Height), [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$final = $small.Clone([System.Drawing.Rectangle]::new(0, 0, $W, $H), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$out = Join-Path $outDir ($name + '.png')
$final.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $out  ($W x $H px = {0:N0} x {1:N0} px on a 1080p screen)" -f ($W * 0.75), ($H * 0.75)

$wood = [TowerCut]::Wood($final)
if ($wood) {
  $ppu = 128.0
  "deck (wood) x {0:N3}..{1:N3}, y from tower bottom {2:N3}..{3:N3}, centre ({4:N3}, {5:N3}) units" -f (($wood[0] - $W / 2) / $ppu), (($wood[1] - $W / 2) / $ppu), (($H - $wood[3]) / $ppu), (($H - $wood[2]) / $ppu), (($wood[4] - $W / 2) / $ppu), (($H - $wood[5]) / $ppu)
}
$srcBmp.Dispose(); $cut.Dispose(); $small.Dispose(); $final.Dispose()
