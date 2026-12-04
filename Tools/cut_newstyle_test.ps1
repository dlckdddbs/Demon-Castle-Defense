# 새 화풍(카툰) 크기 테스트용 방패병 정지 그림.
#   원본: 다운로드의 Gemini 방패병 (2048x2048, 흰 배경)
#   1) 테두리에서 이어진 흰 배경만 지운다 (갑옷의 흰 하이라이트는 외곽선 안이라 남는다)
#   2) 가장자리 반투명 픽셀은 흰색을 빼서(un-mix) 흰 테두리가 남지 않게 한다
#   3) 캐릭터만 잘라 지금 방패병과 같은 키(0.555칸 = 71px, PPU 128)로 줄이고, 발 가운데 기준점을 출력한다
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_newstyle_test.ps1 [-src <png>]
param([string]$src = "$env:USERPROFILE\Downloads\Gemini_Generated_Image_xdhrdxdhrdxdhrdx.png",
      [int]$height = 71)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class WhiteCut {
    // distance from white = how far the darkest channel is below 255
    static int Dist(byte[] p, int i) { return 255 - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); }

    public static Bitmap Cut(Bitmap src, int thresh, out string report) {
        int W = src.Width, H = src.Height;
        var b32 = src.Clone(new Rectangle(0, 0, W, H), PixelFormat.Format32bppArgb);
        var d = b32.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);

        // 1) flood fill from the border over near-white pixels
        var bg = new bool[W * H]; var q = new Queue<int>();
        Action<int, int> push = (x, y) => { int k = y * W + x; if (!bg[k] && Dist(p, y * S + x * 4) <= thresh) { bg[k] = true; q.Enqueue(k); } };
        for (int x = 0; x < W; x++) { push(x, 0); push(x, H - 1); }
        for (int y = 0; y < H; y++) { push(0, y); push(W - 1, y); }
        while (q.Count > 0) {
            int k = q.Dequeue(), x = k % W, y = k / W;
            if (x > 0) push(x - 1, y); if (x < W - 1) push(x + 1, y);
            if (y > 0) push(x, y - 1); if (y < H - 1) push(x, y + 1);
        }

        // report enclosed near-white pockets (could be background trapped between arm and body)
        var seen = new bool[W * H]; var pockets = new List<string>();
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int k = y * W + x;
            if (bg[k] || seen[k] || Dist(p, y * S + x * 4) > 6) continue;
            int area = 0, x0 = x, x1 = x, y0 = y, y1 = y; var qq = new Queue<int>(); qq.Enqueue(k); seen[k] = true;
            var members = new List<int>();
            while (qq.Count > 0) {
                int c = qq.Dequeue(), cx = c % W, cy = c / W; area++; members.Add(c);
                x0 = Math.Min(x0, cx); x1 = Math.Max(x1, cx); y0 = Math.Min(y0, cy); y1 = Math.Max(y1, cy);
                int[] nx = { cx - 1, cx + 1, cx, cx }, ny = { cy, cy, cy - 1, cy + 1 };
                for (int j = 0; j < 4; j++) {
                    if (nx[j] < 0 || ny[j] < 0 || nx[j] >= W || ny[j] >= H) continue;
                    int n = ny[j] * W + nx[j];
                    if (!seen[n] && !bg[n] && Dist(p, ny[j] * S + nx[j] * 4) <= 6) { seen[n] = true; qq.Enqueue(n); }
                }
            }
            // a big pure-white hole (e.g. the gap between arm and body) is background too; small ones are highlights
            if (area >= 1500) {
                pockets.Add(string.Format("pocket removed: area={0} box=({1},{2})-({3},{4})", area, x0, y0, x1, y1));
                foreach (int m in members) bg[m] = true;
            }
        }
        report = pockets.Count == 0 ? "no enclosed white pockets" : string.Join("\n", pockets);

        // 2) alpha: background = 0; foreground pixels next to the background get un-mixed from white
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int k = y * W + x, i = y * S + x * 4;
            if (bg[k]) { p[i + 3] = 0; continue; }
            bool edge = false;
            for (int dy = -2; dy <= 2 && !edge; dy++) for (int dx = -2; dx <= 2; dx++) {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < W && yy < H && bg[yy * W + xx]) { edge = true; break; }
            }
            if (!edge) continue;
            // outline ink is about (60,40,50); a = how much ink is mixed into white
            double a = Math.Max((255 - p[i + 2]) / 195.0, Math.Max((255 - p[i + 1]) / 215.0, (255 - p[i]) / 205.0));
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

    // opaque x-runs in one row (to find the feet)
    public static string Runs(Bitmap b, int y) {
        var sb = new System.Text.StringBuilder(); int start = -1;
        for (int x = 0; x <= b.Width; x++) {
            bool on = x < b.Width && b.GetPixel(x, y).A > 128;
            if (on && start < 0) start = x;
            if (!on && start >= 0) { sb.AppendFormat("[{0}-{1}] ", start, x - 1); start = -1; }
        }
        return sb.ToString();
    }
}
"@
$root = Split-Path $PSScriptRoot -Parent
$outDir = Join-Path $root 'Assets\_Project\Art\Test'
New-Item -ItemType Directory -Force $outDir | Out-Null

$srcBmp = New-Object System.Drawing.Bitmap $src
$report = ''
$cut = [WhiteCut]::Cut($srcBmp, 40, [ref]$report)
$report
$r = [WhiteCut]::Bounds($cut)
"content box: $r"

# feet rows: opaque runs a little above the bottom of the content
foreach ($dy in @(8, 30, 60)) { "row bottom-{0}: {1}" -f $dy, [WhiteCut]::Runs($cut, $r.Bottom - $dy) }

# scale to the target height (2x on-screen size, PPU 128)
$k = $height / $r.Height
$w = [int][Math]::Ceiling($r.Width * $k) + 2; $h = $height + 2
$small = [System.Drawing.Bitmap]::new($w, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
$g = [System.Drawing.Graphics]::FromImage($small)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
$g.DrawImage($cut, [System.Drawing.RectangleF]::new(1, 1, [float]($r.Width * $k), [float]$height), [System.Drawing.RectangleF]::new($r.X, $r.Y, $r.Width, $r.Height), [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$final = $small.Clone([System.Drawing.Rectangle]::new(0, 0, $w, $h), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$out = Join-Path $outDir 'Shieldman_NewStyle.png'
$final.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $out  ($w x $h, scale {0:N4})" -f $k

# large version for checking the cut-out (character only, 512 tall)
$k2 = 512 / $r.Height
$big = [System.Drawing.Bitmap]::new([int]($r.Width * $k2) + 2, 514, [System.Drawing.Imaging.PixelFormat]::Format32bppPArgb)
$g = [System.Drawing.Graphics]::FromImage($big); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
$g.DrawImage($cut, [System.Drawing.RectangleF]::new(1, 1, [float]($r.Width * $k2), 512), [System.Drawing.RectangleF]::new($r.X, $r.Y, $r.Width, $r.Height), [System.Drawing.GraphicsUnit]::Pixel)
$g.Dispose()
$check = Join-Path $env:TEMP 'claude_shieldman_check.png'
$big.Save($check, [System.Drawing.Imaging.ImageFormat]::Png)
"check image: $check"
"feet pixel scale: source x -> output x = (x - {0}) * {1:N5} + 1" -f $r.X, $k
$srcBmp.Dispose(); $cut.Dispose(); $small.Dispose(); $final.Dispose(); $big.Dispose()
