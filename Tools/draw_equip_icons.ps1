# 떨어지는 장비 아이콘 4장 (12/15): 인간이 들고 있는 무기를 그대로 본떠 그린다 → Art/Equipment/Equip_<이름>.png (128x128)
#   검 = 검병의 짧은 은검 (은색 날, 회색 손잡이 막이, 갈색 손잡이)
#   방패 = 방패병의 둥근 방패 (빨간 면, 갈색 나무 테, 테두리 징)
#   총 = 총병의 긴 머스킷 (갈색 나무 개머리·총대, 짙은 회색 총신, 놋쇠 띠)
#   활 = 궁수의 갈색 나무 활 (손잡이 감개, 흰 시위)
# 인간 그림과 같은 만화체: 짙은 갈색 바깥 외곽선 (게임 크기 48px에서 약 2px), 단색 면 + 밝은 면 하나.
# 실행: powershell -ExecutionPolicy Bypass -File Tools\draw_equip_icons.ps1
param([string]$outDir = (Join-Path $PSScriptRoot '..\Assets\_Project\Art\Equipment'))
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Drawing2D;
public static class EquipIcon {
  static readonly Color Ink = Color.FromArgb(46, 34, 38);
  const float Ow = 6f;   // 바깥 외곽선 굵기 (양쪽 합)
  static Color C(string hex) { return ColorTranslator.FromHtml(hex); }
  static GraphicsPath Poly(params float[] xy) { var p = new GraphicsPath(); var pts = new PointF[xy.Length / 2]; for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(xy[2 * i], xy[2 * i + 1]); p.AddPolygon(pts); return p; }
  static GraphicsPath Rect(float x0, float y0, float x1, float y1) { return Poly(x0, y0, x1, y0, x1, y1, x0, y1); }
  static GraphicsPath Circle(float cx, float cy, float r) { var p = new GraphicsPath(); p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r); return p; }
  static void Edge(Graphics g, GraphicsPath p) { using (var pen = new Pen(Ink, Ow) { LineJoin = LineJoin.Round }) g.DrawPath(pen, p); }
  static void Fill(Graphics g, GraphicsPath p, string hex) { using (var b = new SolidBrush(C(hex))) g.FillPath(b, p); }
  static void Line(Graphics g, string hex, float w, float x0, float y0, float x1, float y1) { using (var pen = new Pen(C(hex), w) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, x0, y0, x1, y1); }
  static Bitmap Canvas(out Graphics g, float angle) {
    var bm = new Bitmap(128, 128); g = Graphics.FromImage(bm);
    g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    g.TranslateTransform(64, 64); g.RotateTransform(angle); return bm;
  }

  public static Bitmap Sword() {
    Graphics g; var bm = Canvas(out g, 45f);
    var blade = Poly(-8, 22, -8, -40, 0, -56, 8, -40, 8, 22);
    var guard = Rect(-24, 18, 24, 29); var grip = Rect(-5, 29, 5, 48); var pommel = Circle(0, 52, 7.5f);
    foreach (var p in new[] { blade, guard, grip, pommel }) Edge(g, p);
    Fill(g, blade, "#C4CAD3"); Fill(g, Poly(-8, 22, -8, -40, 0, -56, 0, 22), "#E8ECF2"); Line(g, "#98A0AC", 2f, 0, -44, 0, 16);
    Fill(g, grip, "#7A4A2A"); Line(g, "#55331F", 2.5f, -5, 35, 5, 37); Line(g, "#55331F", 2.5f, -5, 42, 5, 44);
    Fill(g, guard, "#6E727B"); Fill(g, Rect(-24, 18, 24, 22), "#A2A6AE"); Fill(g, pommel, "#6E727B"); Fill(g, Circle(-2, 50, 3f), "#A2A6AE");
    g.Dispose(); return bm;
  }

  public static Bitmap Shield() {
    Graphics g; var bm = Canvas(out g, 0f);
    var rim = Circle(0, 0, 52); Edge(g, rim);
    Fill(g, rim, "#8A5634"); Fill(g, Circle(-3, -3, 46), "#A46A40");
    using (var pen = new Pen(Ink, 3f)) g.DrawEllipse(pen, -40, -40, 80, 80);
    Fill(g, Circle(0, 0, 38.5f), "#C42A3A");
    using (var pen = new Pen(C("#E05866"), 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, -29, -29, 58, 58, 195, 75);
    for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4 + Math.PI / 8; float x = (float)(Math.Cos(a) * 45.5), y = (float)(Math.Sin(a) * 45.5); Fill(g, Circle(x, y, 4.2f), "#2E2226"); Fill(g, Circle(x - 0.6f, y - 0.6f, 2.8f), "#E2D2A4"); }
    g.Dispose(); return bm;
  }

  public static Bitmap Gun() {
    // 총병의 머스킷처럼 길고 가늘게 (12/15 처음 것은 짧고 굵어 산탄총처럼 보였다)
    Graphics g; var bm = Canvas(out g, -40f);
    var butt = Poly(-74, -6, -74, 11, -40, 4, -30, 3, -30, -3, -42, -3);
    var fore = Rect(-32, -3, 44, 3); var barrel = Rect(-34, -7, 74, -2); var lockp = Rect(-37, -7, -28, 2);
    foreach (var p in new[] { butt, fore, barrel, lockp }) Edge(g, p);
    using (var pen = new Pen(Ink, 4.5f)) g.DrawArc(pen, -36, -1, 10, 10, 10, 160);
    Fill(g, butt, "#8B5A34"); Fill(g, fore, "#8B5A34"); Fill(g, Poly(-74, -6, -74, 1, -42, -1, -30, -1, -30, -3, -42, -3), "#AA733F");
    Fill(g, barrel, "#4B4F57"); Line(g, "#7C828C", 1.5f, -32, -6, 72, -6);
    Fill(g, Rect(8, -7, 11, 3), "#C9A24B"); Fill(g, Rect(30, -7, 33, 3), "#C9A24B");
    Fill(g, lockp, "#8A8F98"); Fill(g, Rect(-37, -7, -28, -5), "#B4B9C1");
    using (var pen = new Pen(C("#6E727B"), 2f)) g.DrawArc(pen, -36, -1, 10, 10, 10, 160);
    g.Dispose(); return bm;
  }

  public static Bitmap Bow() {
    Graphics g; var bm = Canvas(out g, 22f);
    var limb = new GraphicsPath(); limb.AddBezier(10, -56, -36, -32, -36, 32, 10, 56);
    using (var pen = new Pen(Ink, 4.5f)) g.DrawLine(pen, 10, -54, 10, 54);
    using (var pen = new Pen(Ink, 11f + Ow) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pen, limb);
    using (var pen = new Pen(C("#E9E1D0"), 2f)) g.DrawLine(pen, 10, -54, 10, 54);
    using (var pen = new Pen(C("#8B5A34"), 11f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pen, limb);
    var hi = new GraphicsPath(); hi.AddBezier(6, -52, -32, -30, -32, 30, 6, 52);
    using (var pen = new Pen(C("#B9824A"), 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawPath(pen, hi);
    var grip = Rect(-30, -9, -18, 9); Edge(g, grip); Fill(g, grip, "#5A3A22"); Line(g, "#7A5032", 2f, -30, -3, -18, -3); Line(g, "#7A5032", 2f, -30, 3, -18, 3);
    g.Dispose(); return bm;
  }
}
"@
New-Item -ItemType Directory -Force $outDir | Out-Null
foreach ($n in 'Sword', 'Shield', 'Gun', 'Bow') {
  $bm = [EquipIcon]::$n.Invoke(); $f = Join-Path $outDir "Equip_$n.png"; $bm.Save($f, [System.Drawing.Imaging.ImageFormat]::Png); $bm.Dispose(); "saved $f"
}
