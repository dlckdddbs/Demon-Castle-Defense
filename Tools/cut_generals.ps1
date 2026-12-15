# 장군 아이콘 3개 (사용자 그림 "악마 눈알·사령술사·흑기사 원형 아이콘", 2172x724, 흰 배경, 원형 테두리 3칸) → Art/Generals/Icon_General_<id>.png
#   1) 원 바깥 흰 배경 = 투명 (테두리와 이어진 흰색만, 외곽선 가장자리 흰색 빼기)
#   2) 원 안 흰 바탕 = 짙은 보라 (가운데가 조금 밝은 원형 그라데이션). 원 안쪽 가장자리에서 이어진 흰색만 바꿔서 눈알 흰자·반짝임은 그대로
#   3) -zoom: 원 안 그림을 원 가운데 기준으로 키운다 (테두리는 그대로 위에). 악마 눈알(박쥐)이 원에 비해 작아서 1.15
#   4) 긴 변 -size px 정사각형으로 줄인다
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_generals.ps1
param([string]$src = "$env:USERPROFILE\Downloads\악마 눈알·사령술사·흑기사 원형 아이콘.png",
      [int]$size = 256,
      [int]$thresh = 30)
Add-Type -AssemblyName System.Drawing
$outDir = Join-Path $PSScriptRoot '..\Assets\_Project\Art\Generals'
New-Item -ItemType Directory -Force $outDir | Out-Null
$outDir = (Resolve-Path $outDir).Path
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class GenCut {
    static int Dist(byte[] p, int i) { return 255 - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); }
    static void Fill(byte[] p, int S, int W, int H, bool[] mark, Queue<int> q, int thresh) {
        while (q.Count > 0) {
            int k = q.Dequeue(), x = k % W, y = k / W;
            for (int n = 0; n < 4; n++) {
                int xx = x + (n == 0 ? -1 : n == 1 ? 1 : 0), yy = y + (n == 2 ? -1 : n == 3 ? 1 : 0);
                if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                int kk = yy * W + xx;
                if (!mark[kk] && Dist(p, yy * S + xx * 4) <= thresh) { mark[kk] = true; q.Enqueue(kk); }
            }
        }
    }
    static bool Near(bool[] m, int W, int H, int x, int y, int r) {
        for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) {
            int xx = x + dx, yy = y + dy;
            if (xx >= 0 && yy >= 0 && xx < W && yy < H && m[yy * W + xx]) return true;
        }
        return false;
    }
    // 반환: 처리한 그림. info = 원 가운데 x, y, 바깥 반지름
    public static Bitmap Process(Bitmap src, int thresh, double zoom, Color inner, Color outer, out double[] info) {
        int W = src.Width, H = src.Height;
        var b = src.Clone(new Rectangle(0, 0, W, H), PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        // 1) 바깥 흰 배경
        var bg = new bool[W * H]; var q = new Queue<int>();
        for (int x = 0; x < W; x++) foreach (int y in new[] { 0, H - 1 }) { int k = y * W + x; if (!bg[k] && Dist(p, y * S + x * 4) <= thresh) { bg[k] = true; q.Enqueue(k); } }
        for (int y = 0; y < H; y++) foreach (int x in new[] { 0, W - 1 }) { int k = y * W + x; if (!bg[k] && Dist(p, y * S + x * 4) <= thresh) { bg[k] = true; q.Enqueue(k); } }
        Fill(p, S, W, H, bg, q, thresh);
        int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (!bg[y * W + x]) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        double cx = (x0 + x1) / 2.0, cy = (y0 + y1) / 2.0, R = Math.Max(x1 - x0, y1 - y0) / 2.0;
        double ring = R * 0.06;   // 테두리 두께 (바깥 검은 선 + 금색 + 안쪽 검은 선)
        info = new[] { cx, cy, R };
        // 2) 원 안 흰 바탕: 테두리 바로 안쪽 원 위의 흰 점에서 채운다
        var inBg = new bool[W * H];
        for (int a = 0; a < 720; a++) {
            double t = a * Math.PI / 360.0;
            for (double rr = R - ring - 2; rr > R - ring - 30; rr -= 3) {
                int x = (int)Math.Round(cx + Math.Cos(t) * rr), y = (int)Math.Round(cy + Math.Sin(t) * rr);
                if (x < 0 || y < 0 || x >= W || y >= H) continue;
                int k = y * W + x;
                if (!bg[k] && !inBg[k] && Dist(p, y * S + x * 4) <= thresh) { inBg[k] = true; q.Enqueue(k); }
            }
        }
        Fill(p, S, W, H, inBg, q, thresh);
        var o = new byte[p.Length];
        Array.Copy(p, o, p.Length);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int k = y * W + x, i = y * S + x * 4;
            double r = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            double g = Math.Min(1, r / (R - ring));
            int pr = (int)(inner.R + (outer.R - inner.R) * g), pg = (int)(inner.G + (outer.G - inner.G) * g), pb = (int)(inner.B + (outer.B - inner.B) * g);
            if (bg[k]) { o[i + 3] = 0; continue; }
            if (inBg[k]) { o[i] = (byte)pb; o[i + 1] = (byte)pg; o[i + 2] = (byte)pr; o[i + 3] = 255; continue; }
            bool nearOut = Near(bg, W, H, x, y, 2), nearIn = Near(inBg, W, H, x, y, 2);
            if (!nearOut && !nearIn) continue;
            // 흰색이 섞인 만큼(a = 잉크 비율) 흰색을 빼고, 안쪽이면 보라를 그만큼 섞는다
            double al = Math.Max((255 - p[i + 2]) / 195.0, Math.Max((255 - p[i + 1]) / 215.0, (255 - p[i]) / 220.0));
            al = Math.Min(1, Math.Max(0, al));
            if (nearOut && !nearIn) {
                if (al < 0.02) { o[i + 3] = 0; continue; }
                for (int c = 0; c < 3; c++) o[i + c] = (byte)Math.Max(0, Math.Min(255, Math.Round((p[i + c] - (1 - al) * 255) / al)));
                o[i + 3] = (byte)Math.Round(al * 255);
            } else {
                int[] pc = { pb, pg, pr };
                for (int c = 0; c < 3; c++) o[i + c] = (byte)Math.Max(0, Math.Min(255, Math.Round(p[i + c] - (1 - al) * 255 + (1 - al) * pc[c])));
                o[i + 3] = 255;
            }
        }
        // 3) 확대: 테두리 안쪽(r < R - ring)은 가운데 기준으로 zoom배 한 그림을 가져온다
        if (zoom > 1.001) {
            var z = new byte[o.Length];
            Array.Copy(o, z, o.Length);
            double rin = R - ring;   // 12/16: 0.55면 금색 테 안쪽이 확대 그림에 덮여 악마 눈알만 금테가 사라졌다
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
                double dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy >= rin * rin) continue;
                double sx = cx + dx / zoom, sy = cy + dy / zoom;
                int ix = (int)Math.Floor(sx), iy = (int)Math.Floor(sy);
                double fx = sx - ix, fy = sy - iy;
                int i = y * S + x * 4;
                for (int c = 0; c < 4; c++) {
                    double v00 = o[iy * S + ix * 4 + c], v10 = o[iy * S + (ix + 1) * 4 + c], v01 = o[(iy + 1) * S + ix * 4 + c], v11 = o[(iy + 1) * S + (ix + 1) * 4 + c];
                    z[i + c] = (byte)Math.Round(v00 * (1 - fx) * (1 - fy) + v10 * fx * (1 - fy) + v01 * (1 - fx) * fy + v11 * fx * fy);
                }
            }
            o = z;
        }
        Marshal.Copy(o, 0, d.Scan0, o.Length); b.UnlockBits(d);
        return b;
    }
}
"@
$ids = @('demon_eye', 'necromancer', 'black_knight')
$zooms = @(1.15, 1.0, 1.0)
$inner = [System.Drawing.Color]::FromArgb(0x4A, 0x2F, 0x6B)   # 가운데 (밝은 보라)
$outer = [System.Drawing.Color]::FromArgb(0x22, 0x14, 0x36)   # 가장자리 (짙은 보라)
$sheet = [System.Drawing.Bitmap]::FromFile($src)
$cw = [int][Math]::Floor($sheet.Width / 3.0)
for ($n = 0; $n -lt 3; $n++) {
    $r = New-Object System.Drawing.Rectangle(($n * $cw), 0, ([Math]::Min($cw, $sheet.Width - $n * $cw)), $sheet.Height)
    $cell = $sheet.Clone($r, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $info = $null
    $done = [GenCut]::Process($cell, $thresh, $zooms[$n], $inner, $outer, [ref]$info)
    $R = $info[2]; $box = New-Object System.Drawing.Rectangle([int]($info[0] - $R - 2), [int]($info[1] - $R - 2), [int](2 * $R + 5), [int](2 * $R + 5))
    $final = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($final); $g.Clear([System.Drawing.Color]::Transparent)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingMode = 'SourceCopy'
    $g.DrawImage($done, (New-Object System.Drawing.Rectangle(0, 0, $size, $size)), $box, [System.Drawing.GraphicsUnit]::Pixel); $g.Dispose()
    $final.Save("$outDir\Icon_General_$($ids[$n]).png", [System.Drawing.Imaging.ImageFormat]::Png)
    "Icon_General_{0}.png  circle R={1:0} zoom {2}" -f $ids[$n], $R, $zooms[$n]
    $cell.Dispose(); $done.Dispose(); $final.Dispose()
}
$sheet.Dispose()
