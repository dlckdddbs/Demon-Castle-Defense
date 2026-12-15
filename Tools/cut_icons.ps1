# UI 아이콘 8개 (사용자 그림 "판타지 타워디펜스 아이콘 모음", 1774x887, 흰 배경, 4칸 x 2줄) → Resources/UI/Icon_<이름>.png
#   칸마다 테두리와 이어진 흰 배경을 지우고(외곽선 가장자리 흰색 빼기), 그림만 잘라 긴 변 -size px로 줄인다 (정사각형 캔버스 가운데).
#   게임 코드 UIIcons가 Resources에서 읽어 버튼·글자 옆에 붙인다.
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_icons.ps1 [-src <png>] [-size 128]
param([string]$src = "$env:USERPROFILE\Downloads\판타지 타워디펜스 아이콘 모음.png",
      [int]$size = 128,
      [int]$thresh = 30)
Add-Type -AssemblyName System.Drawing
$outDir = Join-Path $PSScriptRoot '..\Assets\_Project\Resources\UI'
New-Item -ItemType Directory -Force $outDir | Out-Null
$outDir = (Resolve-Path $outDir).Path
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class IconCut {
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
            if (p[y * d.Stride + x * 4 + 3] > 20) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
    }
}
"@
$names = @('Sword', 'Gold', 'Gem', 'Book', 'Cards', 'Unlock', 'Pause', 'Shop')
$sheet = [System.Drawing.Bitmap]::FromFile($src)
$cw = $sheet.Width / 4.0; $ch = $sheet.Height / 2.0
for ($n = 0; $n -lt 8; $n++) {
    $cx = $n % 4; $cy = [Math]::Floor($n / 4)
    $x0 = [int][Math]::Floor($cx * $cw); $y0 = [int][Math]::Floor($cy * $ch)
    $r = New-Object System.Drawing.Rectangle($x0, $y0, ([Math]::Min([int][Math]::Floor($cw), $sheet.Width - $x0)), ([Math]::Min([int][Math]::Floor($ch), $sheet.Height - $y0)))
    $cell = $sheet.Clone($r, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $cut = [IconCut]::Cut($cell, $thresh)
    $bb = [IconCut]::Bounds($cut)
    $side = [Math]::Max($bb.Width, $bb.Height)
    $k = ($size - 4) / [double]$side
    $w = [int][Math]::Round($bb.Width * $k); $h = [int][Math]::Round($bb.Height * $k)
    $final = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($final); $g.Clear([System.Drawing.Color]::Transparent)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingMode = 'SourceCopy'
    $g.DrawImage($cut, (New-Object System.Drawing.Rectangle([int](($size - $w) / 2), [int](($size - $h) / 2), $w, $h)), $bb, [System.Drawing.GraphicsUnit]::Pixel); $g.Dispose()
    $final.Save("$outDir\Icon_$($names[$n]).png", [System.Drawing.Imaging.ImageFormat]::Png)
    "Icon_{0}.png  from {1}x{2}" -f $names[$n], $bb.Width, $bb.Height
    $cell.Dispose(); $cut.Dispose(); $final.Dispose()
}
$sheet.Dispose()
