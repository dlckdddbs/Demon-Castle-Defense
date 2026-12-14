# Shared helpers for the sheet cutters (cut_sheets.ps1, cut_humans.ps1). Dot-source it: . "$PSScriptRoot\sheet_lib.ps1"
# Ether AI sheets are 6x6 cells of 1280x720 (transparent). Cut-Anim crops the listed cells to one shared rectangle,
# scales them (2x on-screen size, PPU 128 in Unity) and prints the pivot = feet centre of that sheet's frame 0.
Add-Type -AssemblyName System.Drawing
if (-not ('Cutter' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Cutter {
    public static Rectangle Bounds(Bitmap b) {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int s = d.Stride; var px = new byte[s * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d);
        int minX = b.Width, minY = b.Height, maxX = -1, maxY = -1;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            if (px[y * s + x * 4 + 3] > 24) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
        return maxX < 0 ? Rectangle.Empty : new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }
    public static Bitmap Cell(Bitmap sheet, int index) {
        int cw = sheet.Width / 6, ch = sheet.Height / 6;
        return sheet.Clone(new Rectangle((index % 6) * cw, (index / 6) * ch, cw, ch), PixelFormat.Format32bppArgb);
    }
    public static Bitmap CropScale(Bitmap src, Rectangle r, int w, int h) {
        var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(dst)) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImage(src, new Rectangle(0, 0, w, h), r, GraphicsUnit.Pixel);
        }
        return dst;
    }
}
"@
}

$dl = 'C:\Users\fddt\Downloads'
$art = Join-Path $PSScriptRoot '..\Assets\_Project\Art\Anims'

# scale of a character = target 2x height / content height of its reference cell
function Get-Scale([string]$sheetPath, [int]$refCell, [double]$height2x) {
  $sheet = New-Object System.Drawing.Bitmap($sheetPath)
  $cell = [Cutter]::Cell($sheet, $refCell); $b = [Cutter]::Bounds($cell)
  $cell.Dispose(); $sheet.Dispose()
  return $height2x / $b.Height
}

# Removes pieces that are not attached to the character (e.g. an arrow already flying away), keeping
# every connected piece whose area is at least $minFraction of the biggest one (plus its soft edge).
if (-not ('Cleaner' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Cleaner {
    public static Bitmap KeepMain(Bitmap cell, double minFraction) {
        var d = cell.LockBits(new Rectangle(0, 0, cell.Width, cell.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int s = d.Stride, w = cell.Width, h = cell.Height; var px = new byte[s * h]; Marshal.Copy(d.Scan0, px, 0, px.Length); cell.UnlockBits(d);
        var label = new int[w * h]; var areas = new List<int> { 0 }; var stack = new Stack<int>();
        for (int i = 0; i < w * h; i++) {
            if (label[i] != 0 || px[(i / w) * s + (i % w) * 4 + 3] <= 40) continue;
            int id = areas.Count, n = 0; label[i] = id; stack.Push(i);
            while (stack.Count > 0) {
                int p = stack.Pop(); n++; int x = p % w, y = p / w;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int q = ny * w + nx; if (label[q] != 0 || px[ny * s + nx * 4 + 3] <= 40) continue;
                    label[q] = id; stack.Push(q);
                }
            }
            areas.Add(n);
        }
        int big = 0; foreach (int a in areas) big = Math.Max(big, a);
        var outPx = new byte[px.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * s + x * 4; if (px[i + 3] == 0) continue;
            int found = 0;
            for (int r = 0; r <= 2 && found == 0; r++)
                for (int dy = -r; dy <= r && found == 0; dy++) for (int dx = -r; dx <= r && found == 0; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    found = label[ny * w + nx];
                }
            if (found != 0 && areas[found] >= big * minFraction) Array.Copy(px, i, outPx, i, 4);
        }
        var o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var od = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(outPx, 0, od.Scan0, outPx.Length); o.UnlockBits(od);
        return o;
    }
}
"@
}

# New cartoon style: after shrinking, the drawn outline is thinner than 1 px, so add a 1 px ink ring around the
# silhouette (drawn behind the sprite) to match the background's line weight.
if (-not ('Outliner' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Outliner {
    public static Bitmap Add(Bitmap b, Color ink) {
        int w = b.Width, h = b.Height;
        var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int s = d.Stride; var p = new byte[s * h]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d);
        var o = (byte[])p.Clone();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * s + x * 4, maxA = 0;
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                int xx = x + dx, yy = y + dy;
                if (xx >= 0 && yy >= 0 && xx < w && yy < h) maxA = Math.Max(maxA, p[yy * s + xx * 4 + 3]);
            }
            int a0 = p[i + 3]; if (maxA <= a0) continue;
            double ia = maxA / 255.0, sa = a0 / 255.0, outA = sa + ia * (1 - sa);   // sprite pixel over the ink ring
            o[i + 2] = (byte)Math.Round((p[i + 2] * sa + ink.R * ia * (1 - sa)) / outA);
            o[i + 1] = (byte)Math.Round((p[i + 1] * sa + ink.G * ia * (1 - sa)) / outA);
            o[i]     = (byte)Math.Round((p[i]     * sa + ink.B * ia * (1 - sa)) / outA);
            o[i + 3] = (byte)Math.Round(outA * 255);
        }
        var r = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rd = r.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(o, 0, rd.Scan0, o.Length); r.UnlockBits(rd);
        return r;
    }
}
"@
}

# Recolour one part of a character (e.g. the orange shield face -> red), keeping its shading.
#   seeds = pixels with hue in [h0,h1], sat >= seedS, val >= seedV (the solid colour of the part);
#   area  = seeds grown by `grow` px (to reach the anti-aliased edge);
#   inside the area every pixel with hue in [b0,b1] and sat >= minS gets hue `to`, sat x sK, val x vK
#   (edge pixels mixed with the rim/outline get proportionally less change, so no dark fringe).
if (-not ('Recolor' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Recolor {
    static void ToHsv(int r, int g, int b, out double h, out double s, out double v) {
        int max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)); double c = max - min;
        v = max / 255.0; s = max == 0 ? 0 : c / max;
        if (c == 0) h = 0;
        else if (max == r) h = 60 * (((g - b) / c) % 6);
        else if (max == g) h = 60 * ((b - r) / c + 2);
        else h = 60 * ((r - g) / c + 4);
        if (h < 0) h += 360;
    }
    static void FromHsv(double h, double s, double v, out int r, out int g, out int b) {
        double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c, rr, gg, bb;
        if (h < 60) { rr = c; gg = x; bb = 0; } else if (h < 120) { rr = x; gg = c; bb = 0; }
        else if (h < 180) { rr = 0; gg = c; bb = x; } else if (h < 240) { rr = 0; gg = x; bb = c; }
        else if (h < 300) { rr = x; gg = 0; bb = c; } else { rr = c; gg = 0; bb = x; }
        r = (int)Math.Round((rr + m) * 255); g = (int)Math.Round((gg + m) * 255); b = (int)Math.Round((bb + m) * 255);
    }
    public static Bitmap HueSwap(Bitmap src, double h0, double h1, double seedS, double seedV, int grow,
                                 double b0, double b1, double minS, double to, double sK, double vK) {
        int w = src.Width, hgt = src.Height;
        var o = src.Clone(new Rectangle(0, 0, w, hgt), PixelFormat.Format32bppArgb);
        var d = o.LockBits(new Rectangle(0, 0, w, hgt), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int st = d.Stride; var p = new byte[st * hgt]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        var seed = new bool[w * hgt];
        for (int y = 0; y < hgt; y++) for (int x = 0; x < w; x++) {
            int i = y * st + x * 4; if (p[i + 3] <= 128) continue;
            double h, s, v; ToHsv(p[i + 2], p[i + 1], p[i], out h, out s, out v);
            seed[y * w + x] = h >= h0 && h <= h1 && s >= seedS && v >= seedV;
        }
        // square dilation by `grow` (horizontal pass, then vertical pass)
        var tmp = new bool[w * hgt]; var area = new bool[w * hgt];
        for (int y = 0; y < hgt; y++) for (int x = 0; x < w; x++) {
            bool on = false; for (int dx = -grow; dx <= grow && !on; dx++) { int xx = x + dx; on = xx >= 0 && xx < w && seed[y * w + xx]; }
            tmp[y * w + x] = on;
        }
        for (int y = 0; y < hgt; y++) for (int x = 0; x < w; x++) {
            bool on = false; for (int dy = -grow; dy <= grow && !on; dy++) { int yy = y + dy; on = yy >= 0 && yy < hgt && tmp[yy * w + x]; }
            area[y * w + x] = on;
        }
        for (int y = 0; y < hgt; y++) for (int x = 0; x < w; x++) {
            if (!area[y * w + x]) continue;
            int i = y * st + x * 4; if (p[i + 3] == 0) continue;
            double h, s, v; ToHsv(p[i + 2], p[i + 1], p[i], out h, out s, out v);
            if (h < b0 || h > b1 || s < minS) continue;
            double f = Math.Min(1, s / seedS);
            double s2 = s * (1 - (1 - sK) * f), v2 = v * (1 - (1 - vK) * f);
            int r, g, b; FromHsv(to, Math.Min(1, s2), Math.Min(1, v2), out r, out g, out b);
            p[i + 2] = (byte)r; p[i + 1] = (byte)g; p[i] = (byte)b;
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); o.UnlockBits(d);
        return o;
    }
}
"@
}

# Removes an olive motion trail (swoosh) that Ether sometimes paints behind a swing: R ~ G, B well below G.
# The clubman's tunic has a few pixels of that colour too (~130-230 per cell), so only call it on cells with a real trail
# (Remove reports the count; see $desmear in cut_newstyle.ps1, which keeps the original when the count is small).
if (-not ('Smear' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Smear {
    public static Bitmap Remove(Bitmap src, out int removed) {
        int w = src.Width, h = src.Height;
        var o = src.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format32bppArgb);
        var d = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int s = d.Stride; var p = new byte[s * h]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        removed = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * s + x * 4; if (p[i + 3] == 0) continue;
            int r = p[i + 2], g = p[i + 1], b = p[i];
            if (r >= 70 && r <= 190 && g >= 0.86 * r && g <= 1.15 * r && b <= 0.72 * g) { p[i] = p[i + 1] = p[i + 2] = p[i + 3] = 0; removed++; }
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); o.UnlockBits(d);
        return o;
    }
}
"@
}

# 2026-12-15 swordsman / spearman sheets.
#   Trail.Remove : a light grey swoosh (sword trail). Floods from the transparent background through light, grey pixels only,
#                  so it stops at the ink outline. Only for cells where the trail does not cross the outline: where it does
#                  (swordsman 14, 15, 17) the flood eats into the helmet and blade, so those cells are not used at all.
#                  Faint leftovers come off with Cleaner.KeepMain afterwards.
#   SpearTrim.Butt : a level spear sticks far out behind the back (longer than the spear the walk carries).
#                  Erases everything above yMax that lies more than `stub` px behind the body
#                  (body = first column from the left with more than 50 ink pixels above yMax; the shaft alone is ~25 px thick).
if (-not ('Trail' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class Trail {
    public static Bitmap Remove(Bitmap src, out int removed) {
        int w = src.Width, h = src.Height;
        var o = src.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format32bppArgb);
        var d = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int s = d.Stride; var p = new byte[s * h]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        var seen = new bool[w * h]; var q = new Queue<int>();
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (p[y * s + x * 4 + 3] <= 10) { seen[y * w + x] = true; q.Enqueue(y * w + x); }
        removed = 0;
        while (q.Count > 0) {
            int c = q.Dequeue(), cx = c % w, cy = c / w;
            for (int k = 0; k < 4; k++) {
                int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = cy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen[ny * w + nx]) continue;
                int i = ny * s + nx * 4, b = p[i], g = p[i + 1], r = p[i + 2];
                int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
                if ((r + g + b) < 390 || mx - mn > 40) continue;   // not light grey: outline or body
                seen[ny * w + nx] = true; q.Enqueue(ny * w + nx); p[i + 3] = 0; removed++;
            }
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); o.UnlockBits(d);
        return o;
    }
}
public static class SpearTrim {
    public static Bitmap Butt(Bitmap src, int stub, int yMax) {
        int w = src.Width, h = src.Height;
        var o = src.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format32bppArgb);
        var d = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int s = d.Stride; var p = new byte[s * h]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        int body = -1;
        for (int x = 0; x < w && body < 0; x++) { int n = 0; for (int y = 0; y < Math.Min(yMax, h); y++) if (p[y * s + x * 4 + 3] > 100) n++; if (n > 50) body = x; }
        int cut = body - stub;
        if (body > 0) for (int y = 0; y < Math.Min(yMax, h); y++) for (int x = 0; x < cut; x++) p[y * s + x * 4 + 3] = 0;
        Marshal.Copy(p, 0, d.Scan0, p.Length); o.UnlockBits(d);
        return o;
    }
}
"@
}

# $keepMain > 0: drop detached pieces smaller than that share of the biggest piece (e.g. 0.1 removes a flying arrow)
# $outline: add the 1 px ink ring (new cartoon style). $pivotX >= 0: pivot x in cell pixels (default = centre of frame 0's box)
# $prepare: optional { param($cellBitmap, $cellIndex) ... return $newBitmap } run on every full-size cell before cutting (e.g. a recolour)
# $anchorCell: the cell whose feet set the pivot y (default 0; pick another when cell 0 stands on a different ground line)
# ink default = #35220F, the outline colour of the new-style art (Docs/ArtStyleGuide.md)
function Cut-Anim([string]$sheetPath, [int[]]$cells, [double]$scale, [string]$folder, [string]$prefix, [double]$keepMain = 0,
                  [switch]$outline, [double]$pivotX = -1, [System.Drawing.Color]$ink = [System.Drawing.Color]::FromArgb(53, 34, 15),
                  [scriptblock]$prepare = $null, [int]$anchorCell = 0) {
  $dir = Join-Path $art $folder
  New-Item -ItemType Directory -Force $dir | Out-Null
  Get-ChildItem $dir -Filter "$prefix*.png" -ErrorAction SilentlyContinue | Remove-Item
  $sheet = New-Object System.Drawing.Bitmap($sheetPath)
  $anchorBmp = [Cutter]::Cell($sheet, $anchorCell); $anchor = [Cutter]::Bounds($anchorBmp); $anchorBmp.Dispose()
  $bitmaps = @{}; $union = [System.Drawing.Rectangle]::Empty
  foreach ($i in ($cells | Sort-Object -Unique)) {
    $c = [Cutter]::Cell($sheet, $i)
    if ($keepMain -gt 0) { $raw = $c; $c = [Cleaner]::KeepMain($raw, $keepMain); $raw.Dispose() }
    if ($prepare) { $raw = $c; $c = & $prepare $raw $i; $raw.Dispose() }
    $bitmaps[$i] = $c
    $b = [Cutter]::Bounds($c)
    if ($b.IsEmpty) { continue }
    if ($union.IsEmpty) { $union = $b } else { $union = [System.Drawing.Rectangle]::Union($union, $b) }
  }
  $union = [System.Drawing.Rectangle]::Union($union, $anchor)
  $pad = 4; if ($outline) { $pad = [int][Math]::Ceiling(2 / $scale) }   # room for the 1 px ring after shrinking
  $union.Inflate($pad, $pad)
  $union.Intersect([System.Drawing.Rectangle]::new(0, 0, $sheet.Width / 6, $sheet.Height / 6))
  $W = [int][Math]::Ceiling($union.Width * $scale); $H = [int][Math]::Ceiling($union.Height * $scale)
  foreach ($i in $bitmaps.Keys) {
    $o = [Cutter]::CropScale($bitmaps[$i], $union, $W, $H)
    if ($outline) { $plain = $o; $o = [Outliner]::Add($plain, $ink); $plain.Dispose() }
    $o.Save((Join-Path $dir ('{0}{1:00}.png' -f $prefix, $i)), [System.Drawing.Imaging.ImageFormat]::Png)
    $o.Dispose(); $bitmaps[$i].Dispose()
  }
  $sheet.Dispose()
  $cx = if ($pivotX -ge 0) { $pivotX } else { $anchor.X + $anchor.Width / 2.0 }
  $px = ($cx - $union.X) / $union.Width
  $py = ($union.Bottom - $anchor.Bottom) / [double]$union.Height
  Write-Host ("{0,-16} {1}x{2}  cells {3}  pivot new Vector2({4:F3}f, {5:F3}f)" -f $prefix, $W, $H, $bitmaps.Count, $px, $py)
  return @{ union = $union; anchor = $anchor }
}

# 방향별 색 맞추기 (2026-12-14). Ether가 방향마다 따로 그린 시트는 같은 인물인데 색이 조금씩 다르다
# (몽둥이병 앞·뒤는 옷이 밝은 황토색, 방패병 앞은 투구가 밝은 은색, 궁수 앞·뒤는 두건이 더 빨갛다).
# 옆모습(걷기·공격·대기에 쓰여 화면에 가장 오래 보이는 쪽)을 기준으로 앞·뒤 시트의 재료별 평균색을 옮긴다. 명암은 그대로.
#   1) 두 시트를 각각 16묶음으로 나눈다 (Lab 색 + 몸 안 세로 위치, 외곽선 근처는 빼고)
#   2) 묶음마다 재료 이름을 사람이 붙인다 (머리, 피부, 옷...; 묶음 번호는 같은 칸·같은 설정이면 항상 같다)
#   3) 재료마다 (기준 평균 - 바꿀 평균)만큼 옮긴다. 픽셀은 가까운 묶음들의 이동량을 거리로 섞어서 받는다
# 묶음 번호를 다시 확인하려면 재료 그림을 보면 된다 (DirColor.Mask).
if (-not ('DirColor' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

public class DirColor {
    public int K; public double YW, Sigma;
    public double[][] Src, Ref;      // 재료 중심 (L, a, b, y*YW)
    public double[] SrcFrac, RefFrac;
    public int[] Pair;                // Src i → Ref Pair[i]
    public double[][] Delta;          // Lab 이동량
    public double Strength = 1.0;

    // ---------- 색 공간 ----------
    static double Lin(double c) { c /= 255.0; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
    static double Gam(double c) { double v = c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055; return Math.Max(0, Math.Min(255, v * 255)); }
    static double F(double t) { return t > 0.008856 ? Math.Pow(t, 1.0 / 3) : 7.787 * t + 16.0 / 116; }
    static double Fi(double t) { double t3 = t * t * t; return t3 > 0.008856 ? t3 : (t - 16.0 / 116) / 7.787; }
    public static void ToLab(int r, int g, int b, out double L, out double A, out double B) {
        double R = Lin(r), G = Lin(g), Bl = Lin(b);
        double X = (0.4124 * R + 0.3576 * G + 0.1805 * Bl) / 0.95047, Y = 0.2126 * R + 0.7152 * G + 0.0722 * Bl, Z = (0.0193 * R + 0.1192 * G + 0.9505 * Bl) / 1.08883;
        double fx = F(X), fy = F(Y), fz = F(Z);
        L = 116 * fy - 16; A = 500 * (fx - fy); B = 200 * (fy - fz);
    }
    public static void FromLab(double L, double A, double B, out int r, out int g, out int b) {
        double fy = (L + 16) / 116, fx = fy + A / 500, fz = fy - B / 200;
        double X = Fi(fx) * 0.95047, Y = Fi(fy), Z = Fi(fz) * 1.08883;
        double R = 3.2406 * X - 1.5372 * Y - 0.4986 * Z, G = -0.9689 * X + 1.8758 * Y + 0.0415 * Z, Bl = 0.0557 * X - 0.2040 * Y + 1.0570 * Z;
        r = (int)Math.Round(Gam(R)); g = (int)Math.Round(Gam(G)); b = (int)Math.Round(Gam(Bl));
    }
    public static string Hex(double[] c) { int r, g, b; FromLab(c[0], c[1], c[2], out r, out g, out b); return string.Format("#{0:X2}{1:X2}{2:X2}", r, g, b); }

    // ---------- 표본 ----------
    static byte[] Bytes(Bitmap bmp, out int stride) {
        var d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = d.Stride; var p = new byte[stride * bmp.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); bmp.UnlockBits(d); return p;
    }
    static void VBounds(byte[] p, int st, int w, int h, out int top, out int bottom) {
        top = h; bottom = -1;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (p[y * st + x * 4 + 3] > 128) { if (y < top) top = y; bottom = y; break; }
    }
    // 외곽선(아주 어두운 색)과 반투명 가장자리는 빼고 모은다
    static List<double[]> Samples(Bitmap[] cells, double yw, int step) {
        var list = new List<double[]>();
        foreach (var c in cells) {
            int st; var p = Bytes(c, out st); int top, bottom; VBounds(p, st, c.Width, c.Height, out top, out bottom);
            if (bottom < top) continue; double hh = Math.Max(1, bottom - top);
            // 외곽선·가장자리 근처(2칸 안에 아주 어두운 색이나 투명이 있는 곳)는 뺀다: 선과 섞인 색이 재료 평균을 끌어내리지 않게
            int w = c.Width, h = c.Height; var dark = new bool[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
                int i = y * st + x * 4; if (p[i + 3] < 128) { dark[y * w + x] = true; continue; }
                double L0, A0, B0; ToLab(p[i + 2], p[i + 1], p[i], out L0, out A0, out B0); dark[y * w + x] = L0 < 20;
            }
            for (int y = top; y <= bottom; y += step) for (int x = 0; x < c.Width; x += step) {
                int i = y * st + x * 4; if (p[i + 3] < 230) continue;
                bool near = false;
                for (int dy = -2; dy <= 2 && !near; dy++) for (int dx = -2; dx <= 2 && !near; dx++) {
                    int xx = x + dx, yy = y + dy; near = xx < 0 || yy < 0 || xx >= w || yy >= h || dark[yy * w + xx];
                }
                if (near) continue;
                double L, A, B; ToLab(p[i + 2], p[i + 1], p[i], out L, out A, out B);
                if (L < 22) continue;
                list.Add(new double[] { L, A, B, (y - top) / hh * yw });
            }
        }
        return list;
    }
    static double D2(double[] a, double[] b) { double s = 0; for (int i = 0; i < 4; i++) { double d = a[i] - b[i]; s += d * d; } return s; }

    static double[][] KMeans(List<double[]> pts, int k, out double[] frac) {
        var rnd = new Random(7); var cent = new double[k][];
        cent[0] = (double[])pts[rnd.Next(pts.Count)].Clone();
        var dist = new double[pts.Count];
        for (int c = 1; c < k; c++) {   // k-means++
            double sum = 0;
            for (int i = 0; i < pts.Count; i++) { double m = double.MaxValue; for (int j = 0; j < c; j++) m = Math.Min(m, D2(pts[i], cent[j])); dist[i] = m; sum += m; }
            double r = rnd.NextDouble() * sum; int pick = 0;
            for (int i = 0; i < pts.Count; i++) { r -= dist[i]; if (r <= 0) { pick = i; break; } }
            cent[c] = (double[])pts[pick].Clone();
        }
        var lab = new int[pts.Count];
        for (int it = 0; it < 25; it++) {
            var sums = new double[k][]; var cnt = new int[k]; for (int j = 0; j < k; j++) sums[j] = new double[4];
            for (int i = 0; i < pts.Count; i++) {
                int best = 0; double bd = double.MaxValue;
                for (int j = 0; j < k; j++) { double d = D2(pts[i], cent[j]); if (d < bd) { bd = d; best = j; } }
                lab[i] = best; cnt[best]++; for (int q = 0; q < 4; q++) sums[best][q] += pts[i][q];
            }
            for (int j = 0; j < k; j++) if (cnt[j] > 0) for (int q = 0; q < 4; q++) cent[j][q] = sums[j][q] / cnt[j];
        }
        frac = new double[k]; foreach (int l in lab) frac[l] += 1.0 / pts.Count;
        return cent;
    }

    // 헝가리안 (정사각 비용, 최소 합)
    static int[] Hungarian(double[,] a) {
        int n = a.GetLength(0); var u = new double[n + 1]; var v = new double[n + 1]; var p = new int[n + 1]; var way = new int[n + 1];
        for (int i = 1; i <= n; i++) {
            p[0] = i; int j0 = 0; var minv = new double[n + 1]; var used = new bool[n + 1];
            for (int j = 0; j <= n; j++) minv[j] = double.MaxValue;
            do {
                used[j0] = true; int i0 = p[j0], j1 = 0; double delta = double.MaxValue;
                for (int j = 1; j <= n; j++) if (!used[j]) {
                    double cur = a[i0 - 1, j - 1] - u[i0] - v[j];
                    if (cur < minv[j]) { minv[j] = cur; way[j] = j0; }
                    if (minv[j] < delta) { delta = minv[j]; j1 = j; }
                }
                for (int j = 0; j <= n; j++) if (used[j]) { u[p[j]] += delta; v[j] -= delta; } else minv[j] -= delta;
                j0 = j1;
            } while (p[j0] != 0);
            do { int j1 = way[j0]; p[j0] = p[j1]; j0 = j1; } while (j0 != 0);
        }
        var ans = new int[n]; for (int j = 1; j <= n; j++) ans[p[j] - 1] = j - 1; return ans;
    }

    public static DirColor Build(Bitmap[] refs, Bitmap[] srcs, int k, double yw, double sigma) {
        var dc = new DirColor { K = k, YW = yw, Sigma = sigma };
        dc.Ref = KMeans(Samples(refs, yw, 3), k, out dc.RefFrac);
        dc.Src = KMeans(Samples(srcs, yw, 3), k, out dc.SrcFrac);
        var cost = new double[k, k];
        for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) cost[i, j] = Math.Sqrt(D2(dc.Src[i], dc.Ref[j])) + 60 * Math.Abs(dc.SrcFrac[i] - dc.RefFrac[j]);
        dc.Pair = Hungarian(cost);
        dc.MakeDelta();
        return dc;
    }
    public void MakeDelta() {
        Delta = new double[K][];
        for (int i = 0; i < K; i++) { if (Pair[i] < 0) { Delta[i] = new double[3]; continue; } var r = Ref[Pair[i]]; Delta[i] = new double[] { r[0] - Src[i][0], r[1] - Src[i][1], r[2] - Src[i][2] }; }
    }

    // srcLab[i], refLab[j] = 재료 이름 ("" 또는 "-" = 그대로). 재료마다 평균(픽셀 수 가중) 차이를 그 재료 묶음 모두에 준다
    public string ApplyLabels(string[] srcLab, string[] refLab) {
        var sb = new StringBuilder(); Delta = new double[K][]; Pair = new int[K];
        for (int i = 0; i < K; i++) { Delta[i] = new double[3]; Pair[i] = -1; }
        var names = new List<string>(); foreach (var n in srcLab) if (n != "" && n != "-" && !names.Contains(n)) names.Add(n);
        foreach (var n in names) {
            double[] sm = new double[3], rm = new double[3]; double sw = 0, rw = 0;
            for (int i = 0; i < K; i++) if (srcLab[i] == n) { for (int q = 0; q < 3; q++) sm[q] += Src[i][q] * SrcFrac[i]; sw += SrcFrac[i]; }
            for (int j = 0; j < K; j++) if (refLab[j] == n) { for (int q = 0; q < 3; q++) rm[q] += Ref[j][q] * RefFrac[j]; rw += RefFrac[j]; }
            if (sw == 0 || rw == 0) { sb.AppendFormat("{0,-8} (missing {1})\n", n, sw == 0 ? "src" : "ref"); continue; }
            for (int q = 0; q < 3; q++) { sm[q] /= sw; rm[q] /= rw; }
            for (int i = 0; i < K; i++) if (srcLab[i] == n) for (int q = 0; q < 3; q++) Delta[i][q] = rm[q] - sm[q];
            sb.AppendFormat("{0,-8} {1} {2,4:P0} -> {3} {4,4:P0}  dL {5,5:F1} da {6,5:F1} db {7,5:F1}\n", n, Hex(sm), sw, Hex(rm), rw, rm[0] - sm[0], rm[1] - sm[1], rm[2] - sm[2]);
        }
        return sb.ToString();
    }

    public string Report() {
        var sb = new StringBuilder();
        for (int i = 0; i < K; i++) {
            var s = Src[i]; var r = Pair[i] < 0 ? s : Ref[Pair[i]];
            sb.AppendFormat("src{0} {1} {2,4:P0} y{3,4:F2} -> ref{4} {5} {6,4:P0} y{7,4:F2}  dL {8,5:F1} da {9,5:F1} db {10,5:F1}\n",
                i, Hex(s), SrcFrac[i], s[3] / YW, Pair[i], Hex(r), Pair[i] < 0 ? 0 : RefFrac[Pair[i]], r[3] / YW, Delta[i][0], Delta[i][1], Delta[i][2]);
        }
        return sb.ToString();
    }

    // 한 칸에 적용 (원본 크기 칸, 자르기 전)
    public Bitmap Apply(Bitmap src) {
        var o = src.Clone(new Rectangle(0, 0, src.Width, src.Height), PixelFormat.Format32bppArgb);
        var d = o.LockBits(new Rectangle(0, 0, o.Width, o.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
        int st = d.Stride; var p = new byte[st * o.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length);
        int top, bottom; VBounds(p, st, o.Width, o.Height, out top, out bottom);
        double hh = Math.Max(1, bottom - top), s2 = 2 * Sigma * Sigma;
        var w = new double[K]; var f = new double[4];
        for (int y = 0; y < o.Height; y++) for (int x = 0; x < o.Width; x++) {
            int i = y * st + x * 4; if (p[i + 3] == 0) continue;
            double L, A, B; ToLab(p[i + 2], p[i + 1], p[i], out L, out A, out B);
            f[0] = L; f[1] = A; f[2] = B; f[3] = (y - top) / hh * YW;
            double sum = 0, min = double.MaxValue;
            for (int j = 0; j < K; j++) { w[j] = D2(f, Src[j]); if (w[j] < min) min = w[j]; }
            for (int j = 0; j < K; j++) { w[j] = Math.Exp(-(w[j] - min) / s2); sum += w[j]; }
            double dl = 0, da = 0, db = 0;
            for (int j = 0; j < K; j++) { double ww = w[j] / sum; dl += ww * Delta[j][0]; da += ww * Delta[j][1]; db += ww * Delta[j][2]; }
            double keep = Math.Min(1, Math.Max(0, (L - 12) / 14)) * Strength;   // 외곽선(아주 어두운 색)은 거의 그대로
            int r, g, b; FromLab(L + dl * keep, A + da * keep, B + db * keep, out r, out g, out b);
            p[i + 2] = (byte)r; p[i + 1] = (byte)g; p[i] = (byte)b;
        }
        Marshal.Copy(p, 0, d.Scan0, p.Length); o.UnlockBits(d);
        return o;
    }

    // 확인용: 재료 j에 가장 가까운 픽셀만 칠한 그림
    public Bitmap Mask(Bitmap src, bool useRef, int j) {
        var cents = useRef ? Ref : Src;
        var o = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
        int st; var p = Bytes(src, out st);
        var od = o.LockBits(new Rectangle(0, 0, o.Width, o.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var q = new byte[od.Stride * o.Height];
        int top, bottom; VBounds(p, st, src.Width, src.Height, out top, out bottom); double hh = Math.Max(1, bottom - top);
        var f = new double[4]; int w = src.Width, h = src.Height; var dark = new bool[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * st + x * 4; if (p[i + 3] < 128) { dark[y * w + x] = true; continue; }
            double L0, A0, B0; ToLab(p[i + 2], p[i + 1], p[i], out L0, out A0, out B0); dark[y * w + x] = L0 < 20;
        }
        for (int y = 0; y < src.Height; y++) for (int x = 0; x < src.Width; x++) {
            int i = y * st + x * 4; if (p[i + 3] < 128) continue;
            bool near = false;
            for (int dy = -2; dy <= 2 && !near; dy++) for (int dx = -2; dx <= 2 && !near; dx++) {
                int xx = x + dx, yy = y + dy; near = xx < 0 || yy < 0 || xx >= w || yy >= h || dark[yy * w + xx];
            }
            if (near) { int k3 = y * src.Width * 4 + x * 4; continue; }
            double L, A, B; ToLab(p[i + 2], p[i + 1], p[i], out L, out A, out B);
            f[0] = L; f[1] = A; f[2] = B; f[3] = (y - top) / hh * YW;
            int best = 0; double bd = double.MaxValue; for (int c = 0; c < K; c++) { double dd = D2(f, cents[c]); if (dd < bd) { bd = dd; best = c; } }
            int k2 = y * od.Stride + x * 4;
            if (best == j) { q[k2] = p[i]; q[k2 + 1] = p[i + 1]; q[k2 + 2] = p[i + 2]; q[k2 + 3] = 255; }
            else { q[k2] = 60; q[k2 + 1] = 60; q[k2 + 2] = 60; q[k2 + 3] = 90; }
        }
        Marshal.Copy(q, 0, od.Scan0, q.Length); o.UnlockBits(od);
        return o;
    }
}
"@
}

# 기준 시트 칸들과 바꿀 시트 칸들로 색 맞추기를 만든다. 라벨은 묶음 순서대로 "재료" ("-" = 그대로), 조정은 "재료:dL:da:db;..."
function New-DirMatch([string]$refSheet, [int[]]$refCells, [string]$srcSheet, [int[]]$srcCells, [string]$srcLabels, [string]$refLabels,
                      [string]$adjust = '', [int]$k = 16, [double]$yw = 50, [double]$sigma = 9) {
  $refs = @(); $s = New-Object System.Drawing.Bitmap($refSheet); foreach ($i in $refCells) { $refs += [Cutter]::Cell($s, $i) }; $s.Dispose()
  $srcs = @(); $s = New-Object System.Drawing.Bitmap($srcSheet); foreach ($i in $srcCells) { $srcs += [Cutter]::Cell($s, $i) }; $s.Dispose()
  $m = [DirColor]::Build([System.Drawing.Bitmap[]]$refs, [System.Drawing.Bitmap[]]$srcs, $k, $yw, $sigma)
  $names = $srcLabels.Split(',')
  Write-Host ("색 맞추기 {0}`n{1}" -f (Split-Path $srcSheet -Leaf), $m.ApplyLabels($names, $refLabels.Split(',')))
  if ($adjust) {
    foreach ($a in $adjust.Split(';')) {
      $n, $l0, $a0, $b0 = $a.Split(':')
      for ($i = 0; $i -lt $k; $i++) { if ($names[$i] -eq $n) { $m.Delta[$i][0] += [double]$l0; $m.Delta[$i][1] += [double]$a0; $m.Delta[$i][2] += [double]$b0 } }
    }
  }
  foreach ($b in ($refs + $srcs)) { $b.Dispose() }
  return $m
}