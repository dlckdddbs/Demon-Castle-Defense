# 슬라임 초록 바꾸기: 연두(색상 64~160°)만 옮긴다. 노란 눈·해골(색상 58° 아래), 회갈색 돌, 흰 배경은 그대로.
#   12/14 새 슬라임 둥지(하얀 바탕의 작은 슬라임 둥지.png)의 몸이 게임 풀색(165,188,31)과 같은 연두라 풀에 묻혀서,
#   더 푸른 쪽으로 돌리고 어둡게 해 풀과 떨어뜨릴 때 썼다.
#   -hueShift: 색상을 몇 도 옮길지 (기본 +22 = 연두 → 초록), -satK: 채도 배율 (0.9), -valK: 밝기 배율 (0.82)
# 실행: powershell -ExecutionPolicy Bypass -File Tools\recolor_slime.ps1 -src <흰 배경 png> -out <저장 png>
#   → 그 다음 Tools\cut_tower.ps1 -src <저장 png> -name Tower_SlimeNest ...
param([string]$src, [string]$out, [double]$hueShift = 22, [double]$satK = 0.9, [double]$valK = 0.82)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class SlimeRecolor {
  static double Smooth(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
  public static string Run(Bitmap bm, double shift, double satK, double valK) {
    int W = bm.Width, H = bm.Height; var d = bm.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
    int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length); int n = 0;
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      int i = y * S + x * 4; double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0;
      double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), c = mx - mn;
      double v = mx, s = mx > 0 ? c / mx : 0; if (s < 0.12) continue;   // 회색 돌, 흰 광택, 흰 배경은 그대로
      double h; if (mx == r) h = 60 * (((g - b) / c) % 6); else if (mx == g) h = 60 * ((b - r) / c + 2); else h = 60 * ((r - g) / c + 4);
      if (h < 0) h += 360;
      double w = Smooth(58, 66, h) * (1 - Smooth(160, 175, h)) * Smooth(0.12, 0.25, s); if (w <= 0) continue;
      double h2 = h + w * shift, s2 = Math.Min(1, s * (1 + w * (satK - 1))), v2 = Math.Min(1, v * (1 + w * (valK - 1)));
      double c2 = v2 * s2, hp = (h2 % 360) / 60, xx = c2 * (1 - Math.Abs(hp % 2 - 1)), m = v2 - c2; double r2 = 0, g2 = 0, b2 = 0;
      if (hp < 1) { r2 = c2; g2 = xx; } else if (hp < 2) { r2 = xx; g2 = c2; } else if (hp < 3) { g2 = c2; b2 = xx; } else if (hp < 4) { g2 = xx; b2 = c2; } else if (hp < 5) { r2 = xx; b2 = c2; } else { r2 = c2; b2 = xx; }
      p[i] = (byte)Math.Round((b2 + m) * 255); p[i + 1] = (byte)Math.Round((g2 + m) * 255); p[i + 2] = (byte)Math.Round((r2 + m) * 255); n++;
    }
    Marshal.Copy(p, 0, d.Scan0, p.Length); bm.UnlockBits(d); return "recoloured " + n + " px";
  }
}
"@
$b = [System.Drawing.Bitmap]::new($src); $bm = $b.Clone([System.Drawing.Rectangle]::new(0, 0, $b.Width, $b.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb); $b.Dispose()
[SlimeRecolor]::Run($bm, $hueShift, $satK, $valK)
$bm.Save($out, [System.Drawing.Imaging.ImageFormat]::Png); $bm.Dispose()
