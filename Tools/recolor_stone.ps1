# 돌 색 바꾸기: 분홍빛 살구색 돌(색상 340~40°)만 다른 색 돌로 옮긴다. 이끼(노란 초록), 청록, 짙은 외곽선, 흰 배경은 그대로.
#   12/14 새 화풍 골렘(GPT "두 발로 선 돌 골렘.png")의 돌을 골렘 제단 돌 색(회갈색, 평균 RGB 170,154,128)에 맞출 때 썼다.
#   -hueT: 바꿀 색상 (기본 40° = 제단 돌), -satK: 채도 배율 (0.72), -valK: 밝기 배율 (1.04)
# 실행: powershell -ExecutionPolicy Bypass -File Tools\recolor_stone.ps1 -src <흰 배경 png> -out <저장 png>
#   → 그 다음 Tools\cut_tower.ps1 -src <저장 png> -name Summon_Golem -width 124 -centerBase -holes 400
param([string]$src, [string]$out, [double]$hueT = 40, [double]$satK = 0.72, [double]$valK = 1.04)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class StoneRecolor {
  static double Smooth(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
  public static string Run(Bitmap bm, double hueT, double satK, double valK) {
    int W = bm.Width, H = bm.Height; var d = bm.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
    int S = d.Stride; var p = new byte[S * H]; Marshal.Copy(d.Scan0, p, 0, p.Length); int n = 0;
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      int i = y * S + x * 4; double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0;
      double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), c = mx - mn;
      double v = mx, s = mx > 0 ? c / mx : 0; if (s < 0.04) continue;
      double h; if (c == 0) h = 0; else if (mx == r) h = 60 * (((g - b) / c) % 6); else if (mx == g) h = 60 * ((b - r) / c + 2); else h = 60 * ((r - g) / c + 4);
      if (h < 0) h += 360; if (h > 300) h -= 360;   // 340~360 = -20~0
      double wHue = h >= -20 && h <= 40 ? 1 : (h > 40 && h < 48 ? 1 - Smooth(40, 48, h) : (h < -20 && h > -30 ? Smooth(-30, -20, h) : 0));
      double w = wHue * Smooth(0.28, 0.42, v); if (w <= 0) continue;
      double h2 = h + w * (hueT - h); if (h2 < 0) h2 += 360; double s2 = s * (1 - w * (1 - satK)); double v2 = Math.Min(1, v * (1 + w * (valK - 1)));
      double c2 = v2 * s2, hp = h2 / 60, xx = c2 * (1 - Math.Abs(hp % 2 - 1)), m = v2 - c2; double r2 = 0, g2 = 0, b2 = 0;
      if (hp < 1) { r2 = c2; g2 = xx; } else if (hp < 2) { r2 = xx; g2 = c2; } else if (hp < 3) { g2 = c2; b2 = xx; } else if (hp < 4) { g2 = xx; b2 = c2; } else if (hp < 5) { r2 = xx; b2 = c2; } else { r2 = c2; b2 = xx; }
      p[i] = (byte)Math.Round((b2 + m) * 255); p[i + 1] = (byte)Math.Round((g2 + m) * 255); p[i + 2] = (byte)Math.Round((r2 + m) * 255); n++;
    }
    Marshal.Copy(p, 0, d.Scan0, p.Length); bm.UnlockBits(d); return "recoloured " + n + " px";
  }
}
"@
$b = [System.Drawing.Bitmap]::new($src); $bm = $b.Clone([System.Drawing.Rectangle]::new(0, 0, $b.Width, $b.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb); $b.Dispose()
[StoneRecolor]::Run($bm, $hueT, $satK, $valK)
$bm.Save($out, [System.Drawing.Imaging.ImageFormat]::Png); $bm.Dispose()
