# 마법사 마법탄 (사용자 그림 "검은 배경의 보랏빛 꼬리 불꽃", 1254x1254, 검은 배경) → Resources/Fx/MageBolt.png
#   1) 검은 배경 빼기: 빛나는 그림이라 밝기 = 투명도로 본다 (a = 가장 밝은 채널, 색 = 원래 색 / a). 검정 위에 그린 빛이 그대로 남는다
#   2) 그림만 남게 잘라 가로 -width px로 줄인다. 공이 오른쪽(나는 방향), 꼬리가 왼쪽
#   3) 공 가운데를 기준점으로 출력한다 (공 지름 = 그림 높이, 공 오른쪽 끝 = 그림 오른쪽 끝) → FxArt.MageBoltPivot
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_bolt.ps1 [-src <png>] [-width 256]
param([string]$src = "$env:USERPROFILE\Downloads\검은 배경의 보랏빛 꼬리 불꽃.png",
      [int]$width = 256,
      [string]$out = '',
      [int]$floor = 10)
Add-Type -AssemblyName System.Drawing
if ($out -eq '') { $out = Join-Path $PSScriptRoot '..\Assets\_Project\Resources\Fx\MageBolt.png' }
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class BoltCut {
    // 검정 빼기: floor 이하 밝기는 완전 투명 (JPEG 잡티), 그 위는 밝기만큼 불투명
    public static Bitmap Unblack(Bitmap src, int floor) {
        int W = src.Width, H = src.Height;
        var b = src.Clone(new Rectangle(0, 0, W, H), PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        var p = new byte[d.Stride * H]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            int i = y * d.Stride + x * 4;
            int m = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2]));
            if (m <= floor) { p[i] = p[i + 1] = p[i + 2] = 0; p[i + 3] = 0; continue; }
            double a = Math.Min(1.0, (m - floor) / (255.0 - floor) * 1.15);
            for (int c = 0; c < 3; c++) p[i + c] = (byte)Math.Min(255, Math.Round(p[i + c] / Math.Max(a, m / 255.0)));
            p[i + 3] = (byte)Math.Round(a * 255);
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d);
        return b;
    }
    public static Rectangle Bounds(Bitmap b, int minA) {
        int x0 = b.Width, y0 = b.Height, x1 = -1, y1 = -1;
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var p = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            if (p[y * d.Stride + x * 4 + 3] > minA) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1);
    }
}
"@
$sheet = [System.Drawing.Bitmap]::FromFile($src)
$cut = [BoltCut]::Unblack($sheet, $floor)
$bb = [BoltCut]::Bounds($cut, 6)
$pad = 6
$box = New-Object System.Drawing.Rectangle(($bb.X - $pad), ($bb.Y - $pad), ($bb.Width + 2 * $pad), ($bb.Height + 2 * $pad))
$k = $width / [double]$box.Width
$h = [int][Math]::Round($box.Height * $k)
$final = New-Object System.Drawing.Bitmap($width, $h, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($final); $g.Clear([System.Drawing.Color]::Transparent)
$g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingMode = 'SourceCopy'
$g.DrawImage($cut, (New-Object System.Drawing.Rectangle(0, 0, $width, $h)), $box, [System.Drawing.GraphicsUnit]::Pixel); $g.Dispose()
# 공: 지름 = 잘린 높이(꼬리는 공보다 위아래가 좁다), 오른쪽 끝 = 그림 오른쪽 끝
$D = $bb.Height
$cx = ($bb.Right - $D / 2.0 - $box.X) * $k; $cy = ($bb.Y + $D / 2.0 - $box.Y) * $k
$final.Save((Resolve-Path (Split-Path $out)).Path + '\' + (Split-Path $out -Leaf), [System.Drawing.Imaging.ImageFormat]::Png)
"{0}  {1}x{2}  ball {3:0}px  pivot new Vector2({4:0.000}f, {5:0.000}f)  ballFrac {6:0.000}" -f (Split-Path $out -Leaf), $width, $h, ($D * $k), ($cx / $width), (1 - $cy / $h), ($D * $k / $width)
$sheet.Dispose(); $cut.Dispose(); $final.Dispose()
