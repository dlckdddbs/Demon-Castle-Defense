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

# $keepMain > 0: drop detached pieces smaller than that share of the biggest piece (e.g. 0.1 removes a flying arrow)
# $outline: add the 1 px ink ring (new cartoon style). $pivotX >= 0: pivot x in cell pixels (default = centre of frame 0's box)
# $prepare: optional { param($cellBitmap) ... return $newBitmap } run on every full-size cell before cutting (e.g. a recolour)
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
    if ($prepare) { $raw = $c; $c = & $prepare $raw; $raw.Dispose() }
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
