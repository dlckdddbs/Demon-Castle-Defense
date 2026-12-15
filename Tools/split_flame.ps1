# 언데드 묘지 그림에서 하늘색 유령불만 따로 떼어 낸다 (12/15 유령불 방식: 평소엔 색 없는 회색 불, 인간이 오면 하늘색으로 켜짐).
#   <name>_Body.png  = 불을 뺀 묘지 (불 자리는 빈칸)
#   <name>_Flame.png = 하늘색 불만 (같은 캔버스 크기 = 같은 자리에 겹치면 원래 그림)
#   <name>_FlameOff.png = 같은 불을 회색으로 (밝기만 남기고 조금 어둡게) = 꺼진 불
#   통째 그림(<name>.png)은 덱·상점 아이콘으로 그대로 쓴다.
# 불 = 색상 175~240°(하늘~파랑) 중에서 채도가 높거나(불 몸통·짙은 파란 테두리) 아주 밝은(불 속 흰 심) 픽셀, 그림 위쪽 yMax 비율까지만.
#   묘비 돌은 같은 푸른 회색이라도 채도가 낮아(0.25 아래) 돌로 남는다.
# 실행: powershell -ExecutionPolicy Bypass -File Tools\split_flame.ps1 [-name Tower_UndeadCrypt] [-yMax 0.62]
param([string]$name = 'Tower_UndeadCrypt', [double]$yMax = 0.62, [double]$satMin = 0.38, [double]$coreV = 0.82, [double]$coreSat = 0.1, [double]$offDim = 0.78)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing;
public static class FlameSplit {
  static void Hsv(Color c, out double h, out double s, out double v) {
    double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
    s = mx > 0 ? d / mx : 0; v = mx; h = 0;
    if (d > 0) { if (mx == r) h = 60 * (((g - b) / d) % 6); else if (mx == g) h = 60 * ((b - r) / d + 2); else h = 60 * ((r - g) / d + 4); if (h < 0) h += 360; }
  }
  public static int Run(Bitmap src, Bitmap body, Bitmap flame, Bitmap off, double yMax, double satMin, double coreV, double coreSat, double offDim) {
    int n = 0, W = src.Width, H = src.Height, yLim = (int)(H * yMax);
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      Color c = src.GetPixel(x, y);
      body.SetPixel(x, y, c); flame.SetPixel(x, y, Color.Transparent); off.SetPixel(x, y, Color.Transparent);
      if (c.A < 8 || y >= yLim) continue;
      double h, s, v; Hsv(c, out h, out s, out v);
      bool blue = h >= 175 && h <= 240;
      bool white = v >= 0.93 && s < coreSat;     // 불 속 하얀 심 (꺼졌을 때 흰 점으로 남지 않게)
      if (!white && (!blue || !(s >= satMin || (v >= coreV && s >= coreSat)))) continue;
      n++;
      body.SetPixel(x, y, Color.Transparent);
      flame.SetPixel(x, y, c);
      double l = (0.3 * c.R + 0.59 * c.G + 0.11 * c.B) * offDim;
      int gv = (int)Math.Max(0, Math.Min(255, l));
      off.SetPixel(x, y, Color.FromArgb(c.A, gv, gv, (int)Math.Min(255, gv * 1.04)));
    }
    return n;
  }
}
"@
$dir = Join-Path $PSScriptRoot '..\Assets\_Project\Art\Sprites'
$src = [System.Drawing.Bitmap]::FromFile((Join-Path $dir "$name.png"))
$W = $src.Width; $H = $src.Height
$body = [System.Drawing.Bitmap]::new($W, $H); $flame = [System.Drawing.Bitmap]::new($W, $H); $off = [System.Drawing.Bitmap]::new($W, $H)
$n = [FlameSplit]::Run($src, $body, $flame, $off, $yMax, $satMin, $coreV, $coreSat, $offDim)
$src.Dispose()
$body.Save((Join-Path $dir "${name}_Body.png")); $flame.Save((Join-Path $dir "${name}_Flame.png")); $off.Save((Join-Path $dir "${name}_FlameOff.png"))
# 불 아래 끝(가운데 기준점으로 쓸 곳)과 범위
$minY = $H; $maxY = 0; $minX = $W; $maxX = 0
for ($y = 0; $y -lt $H; $y++) { for ($x = 0; $x -lt $W; $x++) { if ($flame.GetPixel($x, $y).A -gt 100) { if ($y -lt $minY) { $minY = $y }; if ($y -gt $maxY) { $maxY = $y }; if ($x -lt $minX) { $minX = $x }; if ($x -gt $maxX) { $maxX = $x } } } }
"flame px $n, box x $minX..$maxX y $minY..$maxY of ${W}x$H; centre from bottom-centre ({0:N3}, {1:N3}) units, bottom {2:N3}" -f ((($minX + $maxX) / 2.0 - $W / 2.0) / 128), (($H - ($minY + $maxY) / 2.0) / 128), (($H - $maxY) / 128)
$body.Dispose(); $flame.Dispose(); $off.Dispose()
