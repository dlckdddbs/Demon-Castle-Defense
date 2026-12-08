# OLD pixel-art skeleton archer (do not run for the current art: it would overwrite the 12/8 new-style archer and tower).
#   New style: Tools\cut_skeleton_archer.ps1 (archer) + Tools\cut_tower.ps1 (tower).
# Sheet cutter for the skeleton archer tower (step 0 + 1).
# - Cuts 6x6 Aether sheets into frames, keeps the main body (removes detached pieces such as the flying arrow),
#   aligns every frame on one shared canvas (feet on the bottom), shrinks to 2x on-screen size (PPU 128 in Unity).
# - Pulls the flying arrow out of a release frame as the projectile sprite.
# - Makes the archer tower building and golem altar sprites (132 px tall = 66 px on screen).
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class SheetTool {
    public static byte[] Read(Bitmap b, out int stride) {
        var d = b.LockBits(new Rectangle(0,0,b.Width,b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = d.Stride; var px = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); return px;
    }
    public static Bitmap Write(byte[] px, int w, int h) {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(px, 0, d.Scan0, Math.Min(px.Length, d.Stride * h)); b.UnlockBits(d); return b;
    }
    public static Bitmap[] Cells(string path, int cols, int rows) {
        using (var sheet = new Bitmap(path)) {
            int cw = sheet.Width / cols, ch = sheet.Height / rows;
            var cells = new Bitmap[cols * rows];
            for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++)
                cells[r * cols + c] = sheet.Clone(new Rectangle(c * cw, r * ch, cw, ch), PixelFormat.Format32bppArgb);
            return cells;
        }
    }
    // Keep connected pieces whose area is at least minFraction of the biggest piece (plus their soft edge).
    // removed = the biggest dropped piece, cropped (used for the arrow).
    public static Bitmap Clean(Bitmap cell, double minFraction, out Bitmap removed) {
        int s; var px = Read(cell, out s); int w = cell.Width, h = cell.Height;
        var label = new int[w * h]; var areas = new List<int>(); areas.Add(0);
        var boxes = new List<Rectangle>(); boxes.Add(Rectangle.Empty);
        var queue = new int[w * h];
        for (int i = 0; i < w * h; i++) {
            if (label[i] != 0 || px[(i / w) * s + (i % w) * 4 + 3] <= 40) continue;
            int id = areas.Count, head = 0, tail = 0, area = 0, minX = w, minY = h, maxX = 0, maxY = 0;
            queue[tail++] = i; label[i] = id;
            while (head < tail) {
                int p = queue[head++]; int x = p % w, y = p / w; area++;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int q = ny * w + nx; if (label[q] != 0 || px[ny * s + nx * 4 + 3] <= 40) continue;
                    label[q] = id; queue[tail++] = q;
                }
            }
            areas.Add(area); boxes.Add(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1));
        }
        int biggest = 0; for (int k = 1; k < areas.Count; k++) biggest = Math.Max(biggest, areas[k]);
        var keep = new bool[areas.Count]; int dropBest = 0, dropArea = 0;
        for (int k = 1; k < areas.Count; k++) {
            keep[k] = areas[k] >= biggest * minFraction;
            if (!keep[k] && areas[k] > dropArea) { dropArea = areas[k]; dropBest = k; }
        }
        var outPx = new byte[px.Length];
        var dropPx = new byte[px.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * s + x * 4; if (px[i + 3] == 0) continue;
            // nearest labelled piece within 2 px decides (keeps the soft edge with its piece)
            int found = 0;
            for (int r = 0; r <= 2 && found == 0; r++)
                for (int dy = -r; dy <= r && found == 0; dy++) for (int dx = -r; dx <= r && found == 0; dx++) {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    found = label[ny * w + nx];
                }
            if (found == 0) continue;
            if (keep[found]) Array.Copy(px, i, outPx, i, 4);
            else if (found == dropBest) Array.Copy(px, i, dropPx, i, 4);
        }
        removed = null;
        if (dropBest > 0) {
            var full = Write(dropPx, w, h);
            var box = boxes[dropBest]; box.Inflate(3, 3); box.Intersect(new Rectangle(0, 0, w, h));
            removed = full.Clone(box, PixelFormat.Format32bppArgb); full.Dispose();
        }
        return Write(outPx, w, h);
    }
    public static Rectangle Bounds(Bitmap b) {
        int s; var px = Read(b, out s); int minX = b.Width, minY = b.Height, maxX = -1, maxY = -1;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++)
            if (px[y * s + x * 4 + 3] > 24) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
        return maxX < 0 ? Rectangle.Empty : new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }
    public static int RightmostY(Bitmap b, out int rx) {
        int s; var px = Read(b, out s); rx = -1; int ry = 0;
        for (int y = 0; y < b.Height; y++) for (int x = b.Width - 1; x > rx; x--)
            if (px[y * s + x * 4 + 3] > 120) { rx = x; ry = y; break; }
        return ry;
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

$proj = 'C:\Users\fddt\Desktop\Demon_Castle_Defense\Demon-Castle-Defense\Assets\_Project\Art'
$animDir = Join-Path $proj 'Anims\SkeletonArcher'
$spriteDir = Join-Path $proj 'Sprites'
New-Item -ItemType Directory -Force $animDir | Out-Null
Get-ChildItem $animDir -Filter *.png -ErrorAction SilentlyContinue | Remove-Item
$dl = 'C:\Users\fddt\Downloads'

$idle = [SheetTool]::Cells((Join-Path $dl '해골 궁수\해골 궁수 대기.png'), 6, 6)
$atk  = [SheetTool]::Cells((Join-Path $dl '해골 궁수\해골 궁수 공격.png'), 6, 6)
$idleSel = @(0, 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33)
$atkSel  = @(6, 8, 10, 12, 14, 16, 18, 19, 21, 24, 28, 32)   # 19 = release

$clean = @{}
$removed = $null
foreach ($i in $idleSel) { $junk = $null; $clean["i$i"] = [SheetTool]::Clean($idle[$i], 0.10, [ref]$junk) }
foreach ($i in $atkSel)  { $junk = $null; $clean["a$i"] = [SheetTool]::Clean($atk[$i], 0.10, [ref]$junk) }
$arrowSrc = $null; [void][SheetTool]::Clean($atk[20], 0.10, [ref]$arrowSrc)

# one shared canvas for idle + attack so switching animations does not jump
$union = [System.Drawing.Rectangle]::Empty
foreach ($bmp in $clean.Values) { $b = [SheetTool]::Bounds($bmp); if ($union.IsEmpty) { $union = $b } else { $union = [System.Drawing.Rectangle]::Union($union, $b) } }
$union.Inflate(4, 4)
$ref = [SheetTool]::Bounds($clean['i0'])
$scale = 60.0 / $ref.Height                     # archer = 30 px on screen (60 px at 2x)
$W = [int][Math]::Ceiling($union.Width * $scale); $H = [int][Math]::Ceiling($union.Height * $scale)
$pivotX = (($ref.X + $ref.Width / 2.0) - $union.X) / $union.Width
$pivotY = ($union.Bottom - $ref.Bottom) / [double]$union.Height

$n = 0; foreach ($i in $idleSel) { $o = [SheetTool]::CropScale($clean["i$i"], $union, $W, $H); $o.Save((Join-Path $animDir ('Archer_Idle_{0:00}.png' -f $n)), [System.Drawing.Imaging.ImageFormat]::Png); $n++ }
$n = 0; foreach ($i in $atkSel)  { $o = [SheetTool]::CropScale($clean["a$i"], $union, $W, $H); $o.Save((Join-Path $animDir ('Archer_Attack_{0:00}.png' -f $n)), [System.Drawing.Imaging.ImageFormat]::Png); $n++ }

# muzzle = tip of the nocked arrow at full draw (frame 18), in Unity units from the pivot (PPU 128)
$rx = 0; $ry = [SheetTool]::RightmostY($clean['a18'], [ref]$rx)
$anchorX = $ref.X + $ref.Width / 2.0
$muzzleX = ($rx - $anchorX) * $scale / 128.0; $muzzleY = ($ref.Bottom - $ry) * $scale / 128.0

# arrow projectile, a bit larger than true scale so it reads on screen
if ($arrowSrc) {
  $aw = [int][Math]::Max(4, [Math]::Round($arrowSrc.Width * $scale * 1.0)); $ah = [int][Math]::Max(2, [Math]::Round($arrowSrc.Height * $scale * 1.0))
  $arrow = [SheetTool]::CropScale($arrowSrc, (New-Object System.Drawing.Rectangle(0, 0, $arrowSrc.Width, $arrowSrc.Height)), $aw, $ah)
  $arrow.Save((Join-Path $spriteDir 'Projectile_Arrow.png'), [System.Drawing.Imaging.ImageFormat]::Png)
  "arrow: ${aw}x${ah}"
}

function Make-Single([string]$src, [string]$name, [int]$h) {
  $bmp = New-Object System.Drawing.Bitmap($src)
  $b = [SheetTool]::Bounds($bmp)
  $w = [int][Math]::Round($b.Width * $h / [double]$b.Height)
  $o = [SheetTool]::CropScale($bmp, $b, $w, $h)
  $o.Save((Join-Path $spriteDir ($name + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
  "{0}: {1}x{2}" -f $name, $w, $h
  $bmp.Dispose()
}
Make-Single (Join-Path $dl '해골 궁수\해골 문양 픽셀 궁수 망루.png') 'Tower_ArcherTower' 132
Make-Single (Join-Path $dl '골렘\청록 수정의 고대 소환 제단.png') 'Tower_GolemAltar' 132

"archer frames: {0}x{1} (idle {2}, attack {3}, release index 7)" -f $W, $H, $idleSel.Count, $atkSel.Count
"pivot: x={0:F3} y={1:F3}" -f $pivotX, $pivotY
"muzzle (units from pivot): x={0:F3} y={1:F3}" -f $muzzleX, $muzzleY
