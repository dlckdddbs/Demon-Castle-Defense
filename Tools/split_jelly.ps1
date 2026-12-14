# 슬라임 둥지 그림에서 그릇 위로 솟은 슬라임 몸(+그릇 안 웅덩이)만 오려 따로 저장한다 → 코드가 이것만 늘이고 눌러 움직인다.
#   통째 그림(Tower_SlimeNest.png)은 그대로 아래에 깔고, 오린 몸을 같은 자리에 겹친다. 몸은 원래 크기보다 작아지지 않게만
#   움직이므로(SlimeNestTower.AnimateJelly) 아래 그림이 삐져나오거나 빈틈이 생기지 않는다.
#   오리는 곳 = 반 타원(가운데 cx, 반폭 a, 맨 위 0, 아래 끝 yb) + yb~seam 줄은 x0~x1 (그릇 안 웅덩이),
#   그 안에서도 돌(회갈색·회색)은 빼서 그릇 돌은 절대 움직이지 않게.
# 실행: powershell -ExecutionPolicy Bypass -File Tools\split_jelly.ps1 -src Tower_SlimeNest.png -out Tower_SlimeNest_Jelly.png
param([string]$src, [string]$out, [string]$preview = "", [int]$cx = 92, [int]$a = 66, [int]$yb = 72, [int]$seam = 86, [int]$x0 = 28, [int]$x1 = 154, [int]$half = 72)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging;
public static class JellySplit {
  public static bool Stone(Color c) {
    double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
    double s = mx > 0 ? d / mx : 0, v = mx, h = 0;
    if (d > 0) { if (mx == r) h = 60 * (((g - b) / d) % 6); else if (mx == g) h = 60 * ((b - r) / d + 2); else h = 60 * ((r - g) / d + 4); if (h < 0) h += 360; }
    if (v < 0.3) return false;                         // 짙은 외곽선은 몸과 같이 움직인다
    if (s < 0.06) return v < 0.86;                     // 회색 돌 면 (아주 밝은 흰 광택은 몸)
    return h <= 48 && s <= 0.45;                       // 회갈색 돌 (노란 눈·해골은 색상 50° 이상)
  }
  // 0 = 빈칸, 1 = 짙은 선, 2 = 돌, 3 = 슬라임(초록·눈·해골·광택)
  static int Kind(Color c) {
    if (c.A < 128) return 0;
    if (Math.Max(c.R, Math.Max(c.G, c.B)) < 0.3 * 255) return 1;
    return Stone(c) ? 2 : 3;
  }
  // 반 타원(+2칸) 안에서 돌은 빼고, 짙은 선은 2칸 안에 슬라임이 있을 때만 넣는다:
  //   몸 외곽선·눈 테두리·해골 구멍은 슬라임 바로 옆이라 들어가고, 몸에 붙은 그릇 테두리 선(돌 위 선)은 빠진다
  //   (12/14 처음엔 테두리 선 조각이 몸과 같이 솟아 양옆에 수염처럼 보였다).
  public static string Run(Bitmap bm, Bitmap outBm, Bitmap prev, int cx, int a, int yb, int seam, int x0, int x1, int half) {
    int moved = 0, kept = 0, W = bm.Width, H = bm.Height; var kind = new int[W, H];
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) kind[x, y] = Kind(bm.GetPixel(x, y));
    for (int y = 0; y <= seam; y++) for (int x = cx - half; x < cx + half; x++) {
      if (x < 0 || x >= W || kind[x, y] == 0) continue;
      bool inside;
      if (y <= yb) { double t = (double)(yb - y) / yb; double w = a * Math.Sqrt(Math.Max(0, 1 - t * t)); inside = Math.Abs(x - cx) <= w + 2; }
      else inside = x >= x0 && x <= x1;
      if (!inside) continue;
      bool take = kind[x, y] == 3;
      if (kind[x, y] == 1) {
        bool nearSlime = false, onStone = false;
        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) {
          int nx = x + dx, ny = y + dy; if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
          if (kind[nx, ny] == 3) nearSlime = true;
          if (kind[nx, ny] == 2 && Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1) onStone = true;   // 돌에 바로 붙은 선 = 그릇 테두리
        }
        bool core = y > yb || Math.Abs(x - cx) <= a * Math.Sqrt(Math.Max(0, 1 - Math.Pow((double)(yb - y) / yb, 2)));   // 짙은 선은 타원 바깥 여유 칸에선 빼기
        take = nearSlime && !onStone && core;
      }
      if (!take) { kept++; if (prev != null) prev.SetPixel(x, y, Color.FromArgb(255, 255, 0, 255)); continue; }
      Put(bm, outBm, prev, x, y, cx, half); moved++;
    }
    return "jelly " + moved + " px, left in the bowl " + kept + " px";
  }
  static void Put(Bitmap bm, Bitmap outBm, Bitmap prev, int x, int y, int cx, int half) {
    int ox = x - (cx - half); if (ox < 0 || ox >= outBm.Width) return;
    Color c = bm.GetPixel(x, y); outBm.SetPixel(ox, y, c);
    if (prev != null) prev.SetPixel(x, y, Color.FromArgb(255, Math.Min(255, c.R / 2 + 100), c.G / 2, c.B / 2 + 60));
  }
}
"@
$b = [System.Drawing.Bitmap]::new($src); $bm = $b.Clone([System.Drawing.Rectangle]::new(0, 0, $b.Width, $b.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb); $b.Dispose()
$o = [System.Drawing.Bitmap]::new(2 * $half, $seam + 1, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$pv = if ($preview -ne "") { $bm.Clone() } else { $null }
[JellySplit]::Run($bm, $o, $pv, $cx, $a, $yb, $seam, $x0, $x1, $half)
$o.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
"jelly {0}x{1}: bottom-centre at x={2} px from left, {3} px above the bottom of {4}x{5} (offset from nest bottom-centre = ({6:N4}, {7:N4}) units)" -f $o.Width, $o.Height, $cx, ($bm.Height - $seam - 1), $bm.Width, $bm.Height, (($cx - $bm.Width / 2.0) / 128), (($bm.Height - $seam - 1) / 128)
if ($pv) { $pv.Save($preview, [System.Drawing.Imaging.ImageFormat]::Png); $pv.Dispose() }
$o.Dispose(); $bm.Dispose()
