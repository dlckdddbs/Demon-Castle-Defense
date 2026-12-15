param([string]$smokeSrc, [string]$flameSrc, [string]$outDir, [string]$previewDir)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class FxCut
{
    static byte[] Read(Bitmap b, out int stride)
    {
        var r = new Rectangle(0, 0, b.Width, b.Height);
        var d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = d.Stride;
        var px = new byte[stride * b.Height];
        Marshal.Copy(d.Scan0, px, 0, px.Length);
        b.UnlockBits(d);
        return px;
    }

    static Bitmap Make(int w, int h, byte[] px)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(px, 0, d.Scan0, px.Length);
        b.UnlockBits(d);
        return b;
    }

    // Light grey puffs on black -> grey sprites with alpha. Lit grey becomes white so a tint colour shows as-is.
    public static List<Bitmap> CutSmoke(string path, int maxY, int outMax)
    {
        var src = new Bitmap(path);
        int w = src.Width, h = src.Height, stride;
        byte[] px = Read(src, out stride);
        src.Dispose();
        var L = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                L[y * w + x] = (0.114f * px[i] + 0.587f * px[i + 1] + 0.299f * px[i + 2]) / 255f;
            }
        // lit reference = 92th percentile of core pixels
        var core = new List<float>();
        for (int k = 0; k < L.Length; k += 7) if (L[k] > 0.45f) core.Add(L[k]);
        core.Sort();
        float lit = core[(int)(core.Count * 0.92f)];
        // split puffs by empty columns
        var cols = new int[w];
        for (int y = 0; y < Math.Min(h, maxY); y++)
            for (int x = 0; x < w; x++) if (L[y * w + x] > 0.35f) cols[x]++;
        var result = new List<Bitmap>();
        int xs = -1;
        for (int x = 0; x <= w; x++)
        {
            bool on = x < w && cols[x] > 0;
            if (on && xs < 0) xs = x;
            if (!on && xs >= 0)
            {
                int xe = x - 1;
                if (xe - xs > 60) result.Add(Puff(L, w, h, xs, xe, maxY, lit, outMax));
                xs = -1;
            }
        }
        return result;
    }

    static Bitmap Puff(float[] L, int w, int h, int xs, int xe, int maxY, float lit, int outMax)
    {
        int ys = h, ye = 0;
        for (int y = 0; y < Math.Min(h, maxY); y++)
            for (int x = xs; x <= xe; x++) if (L[y * w + x] > 0.35f) { if (y < ys) ys = y; if (y > ye) ye = y; }
        int pad = 6;
        int x0 = Math.Max(0, xs - pad), x1 = Math.Min(w - 1, xe + pad), y0 = Math.Max(0, ys - pad), y1 = Math.Min(h - 1, ye + pad);
        int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
        var outPx = new byte[bw * bh * 4];
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float l = L[y * w + x], a, g;
                if (l > 0.45f) { a = 1f; g = l; }
                else if (l > 0.02f)
                {
                    float c = 0f;
                    for (int dy = -5; dy <= 5; dy++)
                        for (int dx = -5; dx <= 5; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                            float v = L[yy * w + xx];
                            if (v > 0.45f && v > c) c = v;
                        }
                    if (c <= 0f) c = lit;
                    a = Math.Min(1f, l / c); g = c;
                }
                else { a = 0f; g = 0f; }
                byte gv = (byte)Math.Round(Math.Min(1f, g / lit) * 255f);
                int o = ((y - y0) * bw + (x - x0)) * 4;
                outPx[o] = gv; outPx[o + 1] = gv; outPx[o + 2] = gv; outPx[o + 3] = (byte)Math.Round(a * 255f);
            }
        var full = Make(bw, bh, outPx);
        float s = Math.Min(1f, (float)outMax / Math.Max(bw, bh));
        int ow = Math.Max(1, (int)Math.Round(bw * s)), oh = Math.Max(1, (int)Math.Round(bh * s));
        var small = new Bitmap(ow, oh, PixelFormat.Format32bppPArgb);
        using (var gr = Graphics.FromImage(small))
        {
            gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            gr.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            gr.DrawImage(full, new Rectangle(0, 0, ow, oh), 0, 0, bw, bh, GraphicsUnit.Pixel);
        }
        full.Dispose();
        var res = small.Clone(new Rectangle(0, 0, ow, oh), PixelFormat.Format32bppArgb);
        small.Dispose();
        return res;
    }

    // Crop a rect of the crypt flame and fade its bottom rows to transparent
    public static Bitmap CropFade(string path, int x0, int y0, int x1, int y1, int fadeFrom)
    {
        var src = new Bitmap(path);
        int stride;
        byte[] px = Read(src, out stride);
        int bw = x1 - x0 + 1, bh = y1 - y0 + 1;
        var o = new byte[bw * bh * 4];
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int i = y * stride + x * 4, k = ((y - y0) * bw + (x - x0)) * 4;
                float f = y < fadeFrom ? 1f : Math.Max(0f, 1f - (float)(y - fadeFrom) / (y1 - fadeFrom + 1));
                o[k] = px[i]; o[k + 1] = px[i + 1]; o[k + 2] = px[i + 2]; o[k + 3] = (byte)Math.Round(px[i + 3] * f);
            }
        src.Dispose();
        return Make(bw, bh, o);
    }
}
'@

New-Item -ItemType Directory -Force $outDir, $previewDir | Out-Null
$puffs = [FxCut]::CutSmoke($smokeSrc, 950, 256)
"puffs: $($puffs.Count)"
for ($i = 0; $i -lt $puffs.Count; $i++) { $p = $puffs[$i]; $p.Save((Join-Path $outDir "Smoke$($i + 1).png"), [System.Drawing.Imaging.ImageFormat]::Png); "Smoke$($i + 1) $($p.Width)x$($p.Height)" }
$crown = [FxCut]::CropFade($flameSrc, 58, 0, 152, 50, 30)
$crown.Save((Join-Path $outDir "GhostFlame.png"), [System.Drawing.Imaging.ImageFormat]::Png); "GhostFlame $($crown.Width)x$($crown.Height)"
$tongue = [FxCut]::CropFade($flameSrc, 88, 0, 128, 44, 26)
$tongue.Save((Join-Path $outDir "GhostTongue.png"), [System.Drawing.Imaging.ImageFormat]::Png); "GhostTongue $($tongue.Width)x$($tongue.Height)"

# preview: each sprite tinted on the road colour, at game-ish sizes
$sheet = New-Object System.Drawing.Bitmap 900, 420
$g = [System.Drawing.Graphics]::FromImage($sheet); $g.Clear([System.Drawing.Color]::FromArgb(255, 224, 184, 99)); $g.InterpolationMode = 'HighQualityBicubic'
$tints = @(@(0.8, 0.6, 1.0), @(0.78, 0.66, 0.5), @(0.62, 0.8, 1.0))
$x = 10
for ($i = 0; $i -lt $puffs.Count; $i++) {
  foreach ($t in $tints) {
    $cm = New-Object System.Drawing.Imaging.ColorMatrix; $cm.Matrix00 = $t[0]; $cm.Matrix11 = $t[1]; $cm.Matrix22 = $t[2]; $cm.Matrix33 = 0.7
    $ia = New-Object System.Drawing.Imaging.ImageAttributes; $ia.SetColorMatrix($cm)
    $p = $puffs[$i]; $s = 90.0 / $p.Width
    $g.DrawImage($p, ([System.Drawing.Rectangle]::new([int]$x, [int](20 + [array]::IndexOf($tints, $t) * 110), 90, [int]($p.Height * $s))), 0, 0, $p.Width, $p.Height, 'Pixel', $ia)
  }
  $x += 110
}
$g.DrawImage($crown, 360, 40, $crown.Width * 2, $crown.Height * 2)
$g.DrawImage($tongue, 580, 40, $tongue.Width * 2, $tongue.Height * 2)
$g.Dispose(); $sheet.Save((Join-Path $previewDir "fx_cut_preview.png")); $sheet.Dispose()
