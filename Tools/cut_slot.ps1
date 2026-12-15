# 타워 설치 자리 그림 (흙 원 + 보라 깃발, 흰 배경 시트) → Art/Maps/Slot_FlagPad.png
#   시트는 맵과 같은 크기(1672px = 20칸)로 그려져 있어서 크기를 바꾸지 않고 한 개만 잘라 쓴다 (PPU 1672/20 = 맵·예전 돌 원과 같음).
#   1) -rect 안에서 테두리와 이어진 흰 배경을 지우고, 가장자리(풀잎 끝)의 흰색을 빼서(un-mix) 흰 테두리가 남지 않게 한다
#   2) 그림만 남게 자르고, 흙 원(타원)의 가운데를 기준점(pivot)으로 출력한다 → MapBuilder.SlotMarkerPivot
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_slot.ps1 [-src <png>] [-rect x,y,w,h]
param([string]$src = "$env:USERPROFILE\Downloads\흰 바탕의 열 개 보라 깃발.png",
      [int[]]$rect = @(515, 222, 135, 108),
      [string]$out = '',
      [int]$thresh = 30)
Add-Type -AssemblyName System.Drawing
if ($out -eq '') { $out = Join-Path $PSScriptRoot '..\Assets\_Project\Art\Maps\Slot_FlagPad.png' }
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class SlotCut {
    static int Dist(byte[] p, int i) { return 255 - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); }
    // 흰 배경 지우기 (cut_tower.ps1 TowerCut.Cut과 같은 방법)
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
    // 흙 원(타원)의 위·아래·왼쪽·오른쪽: 줄마다 불투명 폭을 재서 가장 넓은 줄의 45% 이상인 줄만 타원으로 본다 (깃대·깃발은 좁아서 빠진다)
    public static int[] Ellipse(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var p = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        int H = b.Height, W = b.Width; var w = new int[H]; var l = new int[H]; var r = new int[H]; int max = 0;
        for (int y = 0; y < H; y++) { l[y] = W; r[y] = -1;
            for (int x = 0; x < W; x++) if (p[y * d.Stride + x * 4 + 3] > 128) { l[y] = Math.Min(l[y], x); r[y] = Math.Max(r[y], x); }
            w[y] = r[y] >= l[y] ? r[y] - l[y] + 1 : 0; max = Math.Max(max, w[y]); }
        int top = -1, bot = -1, left = W, right = -1;
        for (int y = 0; y < H; y++) if (w[y] >= max * 0.45) { if (top < 0) top = y; bot = y; left = Math.Min(left, l[y]); right = Math.Max(right, r[y]); }
        return new[] { left, top, right, bot };
    }
}
"@
$sheet = [System.Drawing.Bitmap]::FromFile($src)
$crop = $sheet.Clone((New-Object System.Drawing.Rectangle($rect[0], $rect[1], $rect[2], $rect[3])), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$cut = [SlotCut]::Cut($crop, $thresh)
$bb = [SlotCut]::Bounds($cut)
$pad = 2
$box = New-Object System.Drawing.Rectangle(($bb.X - $pad), ($bb.Y - $pad), ($bb.Width + 2 * $pad), ($bb.Height + 2 * $pad))
$final = New-Object System.Drawing.Bitmap($box.Width, $box.Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($final); $g.Clear([System.Drawing.Color]::Transparent)
$g.DrawImage($cut, (New-Object System.Drawing.Rectangle(0, 0, $box.Width, $box.Height)), $box, [System.Drawing.GraphicsUnit]::Pixel); $g.Dispose()
$e = [SlotCut]::Ellipse($final)
$cx = ($e[0] + $e[2] + 1) / 2.0; $cy = ($e[1] + $e[3] + 1) / 2.0
$pivX = $cx / $final.Width; $pivY = 1 - $cy / $final.Height
$final.Save((Resolve-Path (Split-Path $out)).Path + '\' + (Split-Path $out -Leaf), [System.Drawing.Imaging.ImageFormat]::Png)
"{0}  {1}x{2}  ellipse {3}x{4}  pivot new Vector2({5:0.000}f, {6:0.000}f)" -f (Split-Path $out -Leaf), $final.Width, $final.Height, ($e[2] - $e[0] + 1), ($e[3] - $e[1] + 1), $pivX, $pivY
$sheet.Dispose(); $crop.Dispose(); $cut.Dispose(); $final.Dispose()
