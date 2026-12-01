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

# $keepMain > 0: drop detached pieces smaller than that share of the biggest piece (e.g. 0.1 removes a flying arrow)
function Cut-Anim([string]$sheetPath, [int[]]$cells, [double]$scale, [string]$folder, [string]$prefix, [double]$keepMain = 0) {
  $dir = Join-Path $art $folder
  New-Item -ItemType Directory -Force $dir | Out-Null
  Get-ChildItem $dir -Filter "$prefix*.png" -ErrorAction SilentlyContinue | Remove-Item
  $sheet = New-Object System.Drawing.Bitmap($sheetPath)
  $anchorCell = [Cutter]::Cell($sheet, 0); $anchor = [Cutter]::Bounds($anchorCell); $anchorCell.Dispose()
  $bitmaps = @{}; $union = [System.Drawing.Rectangle]::Empty
  foreach ($i in ($cells | Sort-Object -Unique)) {
    $c = [Cutter]::Cell($sheet, $i)
    if ($keepMain -gt 0) { $raw = $c; $c = [Cleaner]::KeepMain($raw, $keepMain); $raw.Dispose() }
    $bitmaps[$i] = $c
    $b = [Cutter]::Bounds($c)
    if ($b.IsEmpty) { continue }
    if ($union.IsEmpty) { $union = $b } else { $union = [System.Drawing.Rectangle]::Union($union, $b) }
  }
  $union = [System.Drawing.Rectangle]::Union($union, $anchor)
  $union.Inflate(4, 4)
  $union.Intersect([System.Drawing.Rectangle]::new(0, 0, $sheet.Width / 6, $sheet.Height / 6))
  $W = [int][Math]::Ceiling($union.Width * $scale); $H = [int][Math]::Ceiling($union.Height * $scale)
  foreach ($i in $bitmaps.Keys) {
    $o = [Cutter]::CropScale($bitmaps[$i], $union, $W, $H)
    $o.Save((Join-Path $dir ('{0}{1:00}.png' -f $prefix, $i)), [System.Drawing.Imaging.ImageFormat]::Png)
    $o.Dispose(); $bitmaps[$i].Dispose()
  }
  $sheet.Dispose()
  $px = (($anchor.X + $anchor.Width / 2.0) - $union.X) / $union.Width
  $py = ($union.Bottom - $anchor.Bottom) / [double]$union.Height
  Write-Host ("{0,-16} {1}x{2}  cells {3}  pivot new Vector2({4:F3}f, {5:F3}f)" -f $prefix, $W, $H, $bitmaps.Count, $px, $py)
  return @{ union = $union; anchor = $anchor }
}
