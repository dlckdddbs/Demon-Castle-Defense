# 골렘·슬라임 에테르 시트 자르기 (12/16). 6x6 시트(1280x720 칸, 투명) → 게임 크기 프레임 + 게임 색.
#   일반 골렘 대기 / 거대 골렘 3장(이동·공격·제물 소환)은 분홍빛 살구색 돌 → 제단 돌 색 (Tools/recolor_stone.ps1과 같은 식).
#   일반 골렘 공격은 게임 골렘(회갈색)으로 뽑아서 색은 그대로, 내려찍을 때 먼지만 지운다.
#   슬라임 2장은 둥지 몸 색으로 (Tools/recolor_slime.ps1 -hueShift 22 -satK 0.96 -valK 0.75와 같은 식).
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_summons.ps1  → 그다음 Unity: Tools > 그림 적용 (에테르 AI)
#   -artOut <폴더> : 프로젝트 대신 그 폴더에 자른다 (미리 보기용)
# 출력 줄의 pivot 값은 ArtBuilder.SummonFrameSets에 적는다 (칸을 바꾸면 다시 확인).
param([string]$artOut = '', [string[]]$part = @())   # -part giantwalk,minion : 그 부분만 (golem, rise, giantwalk, giantattack, slime, minion)
. "$PSScriptRoot\sheet_lib.ps1"
if ($artOut) { $art = $artOut }
function Want([string]$n) { $part.Count -eq 0 -or $part -contains $n }

if (-not ('SummonFx' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class SummonFx {
  static double Smooth(double a, double b, double x) { double t = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t); }
  static byte[] Read(Bitmap bm, out BitmapData d) { d = bm.LockBits(new Rectangle(0, 0, bm.Width, bm.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); var p = new byte[d.Stride * bm.Height]; Marshal.Copy(d.Scan0, p, 0, p.Length); return p; }
  static void Write(Bitmap bm, BitmapData d, byte[] p) { Marshal.Copy(p, 0, d.Scan0, p.Length); bm.UnlockBits(d); }
  static void Hsv(double h2, double s2, double v2, byte[] p, int i) {
    double c2 = v2 * s2, hp = (((h2 % 360) + 360) % 360) / 60, xx = c2 * (1 - Math.Abs(hp % 2 - 1)), m = v2 - c2; double r2 = 0, g2 = 0, b2 = 0;
    if (hp < 1) { r2 = c2; g2 = xx; } else if (hp < 2) { r2 = xx; g2 = c2; } else if (hp < 3) { g2 = c2; b2 = xx; } else if (hp < 4) { g2 = xx; b2 = c2; } else if (hp < 5) { r2 = xx; b2 = c2; } else { r2 = c2; b2 = xx; }
    p[i] = (byte)Math.Round((b2 + m) * 255); p[i + 1] = (byte)Math.Round((g2 + m) * 255); p[i + 2] = (byte)Math.Round((r2 + m) * 255);
  }
  // 분홍 돌 → 색상 hueT (recolor_stone.ps1). hueHi까지 전부, hueHi~hueHi+fade는 점점 덜 (제물 소환은 제단 돌(30~45°)을 건드리지 않게 27°까지)
  public static void Stone(Bitmap bm, double hueT, double satK, double valK, double hueHi, double fade) {
    BitmapData d; var p = Read(bm, out d); int S = d.Stride;
    for (int y = 0; y < bm.Height; y++) for (int x = 0; x < bm.Width; x++) {
      int i = y * S + x * 4; if (p[i + 3] == 0) continue; double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0;
      double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), c = mx - mn, v = mx, s = mx > 0 ? c / mx : 0; if (s < 0.04) continue;
      double h; if (mx == r) h = 60 * (((g - b) / c) % 6); else if (mx == g) h = 60 * ((b - r) / c + 2); else h = 60 * ((r - g) / c + 4);
      if (h < 0) h += 360; if (h > 300) h -= 360;
      double wHue = h >= -20 && h <= hueHi ? 1 : (h > hueHi && h < hueHi + fade ? 1 - Smooth(hueHi, hueHi + fade, h) : (h < -20 && h > -30 ? Smooth(-30, -20, h) : 0));
      double w = wHue * Smooth(0.28, 0.42, v); if (w <= 0) continue;
      Hsv(h + w * (hueT - h), s * (1 - w * (1 - satK)), Math.Min(1, v * (1 + w * (valK - 1))), p, i);
    }
    Write(bm, d, p);
  }
  // 연두 → 초록 (recolor_slime.ps1)
  public static void Slime(Bitmap bm, double shift, double satK, double valK) {
    BitmapData d; var p = Read(bm, out d); int S = d.Stride;
    for (int y = 0; y < bm.Height; y++) for (int x = 0; x < bm.Width; x++) {
      int i = y * S + x * 4; if (p[i + 3] == 0) continue; double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0;
      double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), c = mx - mn, v = mx, s = mx > 0 ? c / mx : 0; if (s < 0.12) continue;
      double h; if (mx == r) h = 60 * (((g - b) / c) % 6); else if (mx == g) h = 60 * ((b - r) / c + 2); else h = 60 * ((r - g) / c + 4);
      if (h < 0) h += 360;
      double w = Smooth(58, 66, h) * (1 - Smooth(160, 175, h)) * Smooth(0.12, 0.25, s); if (w <= 0) continue;
      Hsv(h + w * shift, Math.Min(1, s * (1 + w * (satK - 1))), Math.Min(1, v * (1 + w * (valK - 1))), p, i);
    }
    Write(bm, d, p);
  }
  // 내려찍을 때 먼지: yFrom 아래의 반투명하고 밝은 픽셀을 지운다 (몸과 외곽선은 불투명이라 남는다)
  public static int Dust(Bitmap bm, int yFrom, int alphaMax, int lumMin) {
    BitmapData d; var p = Read(bm, out d); int S = d.Stride, n = 0;
    for (int y = Math.Max(0, yFrom); y < bm.Height; y++) for (int x = 0; x < bm.Width; x++) {
      int i = y * S + x * 4; int a = p[i + 3]; if (a == 0 || a > alphaMax) continue;
      int lum = (p[i] * 11 + p[i + 1] * 59 + p[i + 2] * 30) / 100; if (lum < lumMin) continue;
      p[i + 3] = 0; n++;
    }
    Write(bm, d, p); return n;
  }
  // 칸 가장자리에서 잘린 그림(빛, 돌 조각, 점액)이 곧은 선으로 보이지 않게 가장자리 쪽을 흐린다
  public static void EdgeFade(Bitmap bm, int top, int bottom, int left, int right) {
    BitmapData d; var p = Read(bm, out d); int S = d.Stride, W = bm.Width, H = bm.Height;
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      int i = y * S + x * 4; if (p[i + 3] == 0) continue; double k = 1;
      if (top > 0) k *= Smooth(0, top, y); if (bottom > 0) k *= Smooth(0, bottom, H - 1 - y);
      if (left > 0) k *= Smooth(0, left, x); if (right > 0) k *= Smooth(0, right, W - 1 - x);
      p[i + 3] = (byte)Math.Round(p[i + 3] * k);
    }
    Write(bm, d, p);
  }
  // 둥근 테두리로 흐리기: 타원 (cx, cy, rx, ry) 안 r0까지는 그대로, 바깥 테두리(1)로 갈수록 투명
  public static void Ellipse(Bitmap bm, double cx, double cy, double rx, double ry, double r0) {
    BitmapData d; var p = Read(bm, out d); int S = d.Stride;
    for (int y = 0; y < bm.Height; y++) for (int x = 0; x < bm.Width; x++) {
      int i = y * S + x * 4; if (p[i + 3] == 0) continue;
      double dx = (x - cx) / rx, dy = (y - cy) / ry, r = Math.Sqrt(dx * dx + dy * dy);
      p[i + 3] = (byte)Math.Round(p[i + 3] * (1 - Smooth(r0, 1, r)));
    }
    Write(bm, d, p);
  }
}
"@
}

function Copy-Bmp($c) { $c.Clone([System.Drawing.Rectangle]::new(0, 0, $c.Width, $c.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb) }
$stone = { param($c, $i) $b = Copy-Bmp $c; [SummonFx]::Stone($b, 40, 0.72, 1.04, 40, 8); $b }
$slime = { param($c, $i) $b = Copy-Bmp $c; [SummonFx]::Slime($b, 22, 0.96, 0.75); $b }

# ---------- 크기 ----------
# 일반 골렘 = 지금 게임 그림 Summon_Golem.png 키 108px (PPU 128 = 1080p에서 81px)
# 제물 소환 = 시트의 제단(1번 칸 646x530)이 게임 제단 그림(Tower_GolemAltar.png 안의 178x142)과 같은 크기 → 0.2717
# 거대 골렘 = 일반 골렘 키의 1.6배 (173px). 제물 소환 끝 그림(같은 거대 골렘)은 1.4배라 소환 도중 코드가 1.1배 키운다 (GolemSacrifice)
# 슬라임 = 지금 게임 그림 Summon_Slime.png 폭 60px. 터짐은 1.3배 (점액 지름 ≈ 터짐 반경 0.8칸의 지름), 거대 슬라임은 몸 2.6배
$kRise = (178 / 646 + 142 / 530) / 2
$kGiant = 1.6 * 108 / 578
$kSlime = 60 / 584


# ---------- 일반 골렘 ----------
if (Want golem) {
# 대기: 36장 한 바퀴 (숨 쉬듯 들썩이고 14~23번에 가슴 수정이 빛난다. 35번 → 0번이 이어진다)
$idle = Join-Path $dl '일반 골렘 대기.png'
$null = Cut-Anim $idle (0..35) (Get-Scale $idle 0 108) 'Golem' 'GolemNew_Idle_' -prepare $stone
# 공격: 두 팔을 벌려 머리 위로 들고(0~8) 내려(16) 땅을 찍는다(17). 9~15번은 주먹이 칸 위로 잘려서 뺀다.
#   18~23번 발밑 먼지는 지우고(반투명), 떨어져 나간 돌 조각은 KeepMain으로 지운다.
$attack = Join-Path $dl '일반 골렘 공격.png'
$dust = { param($c, $i) $b = Copy-Bmp $c; if ($i -ge 17 -and $i -le 26) { $null = [SummonFx]::Dust($b, 520, 236, 60) }; $b }
$null = Cut-Anim $attack (@(0, 2, 4, 6, 7, 8, 16, 17, 18, 20, 22, 24, 26, 28, 30, 32, 34)) (Get-Scale $attack 0 108) 'Golem' 'GolemNew_Attack_' 0.02 -prepare $dust
}

# ---------- 거대 골렘 (제물) ----------
if (Want rise) {
# 제물 소환: 1~35번 (0번은 제단이 더 크게 그려져 있어 뺀다). 기준점 = 1번 칸 제단 바닥 가운데.
#   거대 골렘 돌만 바꾸고 제단 돌(30~45°)은 그대로. 빛·돌 조각이 칸 위아래로 잘린 11~25번은 위아래 가장자리를 흐린다.
$rise = Join-Path $dl '제물 소환.png'
$riseFix = { param($c, $i) $b = Copy-Bmp $c; [SummonFx]::Stone($b, 40, 0.72, 1.04, 26, 5); if ($i -ge 10 -and $i -le 26) { [SummonFx]::EdgeFade($b, 60, 40, 30, 30) }; $b }
$null = Cut-Anim $rise (1..35) $kRise 'GiantGolem' 'Giant_Rise_' -prepare $riseFix -anchorCell 1
}
if (Want giantwalk) {
# 걷기 (12/16 새 시트 "거대 골렘 걷기"): 0번 칸 키를 공격 그림과 같은 173px(일반 골렘의 1.6배)로 맞춘다
$walk = Join-Path $dl '거대 골렘 걷기.png'
$null = Cut-Anim $walk (0..35) (Get-Scale $walk 0 (1.6 * 108)) 'GiantGolem' 'Giant_Walk_' -prepare $stone
}
if (Want giantattack) {
# 공격: 두 주먹을 모아 들고(0~10) 내려(15) 찍는다(16). 11~14번은 주먹이 칸 위로 잘려서 뺀다. 30~35번은 대기(앞뒤로 오감)에도 쓴다.
$gattack = Join-Path $dl '거대 골렘공격.png'
$null = Cut-Anim $gattack (@(0..10) + @(15..35)) $kGiant 'GiantGolem' 'Giant_Attack_' -prepare $stone
}

# ---------- 슬라임 ----------
if (Want slime) {
# 이동: 36장 = 두 번 뛴다 (0~5 웅크림, 6~13 길게 늘어남 = 공중, 14~17 착지, 18~25 공중, 26~29 착지, 30~35 제 모양)
$move = Join-Path $dl '슬라임 이동.png'
$null = Cut-Anim $move (0..35) $kSlime 'Slime' 'SlimeNew_Move_' -prepare $slime
# 터짐: 부풀기 3장(15, 18, 20, 몸 크기) + 터짐 21~35번 (1.3배). 점액이 칸 밖으로 잘린 23번부터는 둥글게 흐린다.
$burst = Join-Path $dl '슬라임 자폭.png'
$null = Cut-Anim $burst (@(15, 18, 20)) $kSlime 'Slime' 'SlimeNew_Swell_' -prepare $slime
$splat = { param($c, $i) $b = Copy-Bmp $c; [SummonFx]::Slime($b, 22, 0.96, 0.75); [SummonFx]::Ellipse($b, 645, 390, 640, 340, 0.72); $b }
$null = Cut-Anim $burst (21..35) ($kSlime * 1.3) 'Slime' 'SlimeNew_Burst_' -prepare $splat
# 거대 슬라임 (제물): 같은 그림을 크게 (몸 2.6배, 터짐은 몸의 1.1배 비율 = 지름 약 3.5칸)
$null = Cut-Anim $move (@(0..17)) ($kSlime * 2.6) 'Slime' 'GiantSlime_Move_' -prepare $slime
$null = Cut-Anim $burst (21..35) ($kSlime * 2.6 * 1.1) 'Slime' 'GiantSlime_Burst_' -prepare $splat
}

# ---------- 언데드 하수인 (묘지, 12/16 해골 병사) ----------
# 인간 유닛과 같은 크기: 걷기 0번 칸 키 56px (HumanUnit.ArtScale을 곱해 쓴다). 공격도 같은 배율.
# 공격: 0~5 서 있음, 6~12 칼을 머리 위로, 13~14 내려치는 잔상(흰 호)이 있어 빼고, 15번 = 칼이 앞으로 뻗음(맞음), 24~29 돌아옴, 30 서 있음.
if (Want minion) {
$mwalk = Join-Path $dl '언데드 걷기.png'
$kMinion = Get-Scale $mwalk 0 56
$null = Cut-Anim $mwalk (0..35) $kMinion 'Minion' 'Minion_Walk_' 0.02 -outline
$mattack = Join-Path $dl '언데드 공ㅇ격.png'
$null = Cut-Anim $mattack (@(0, 2, 4, 6, 7, 8, 9, 10, 11, 12, 15, 16, 18, 20, 22, 24, 25, 26, 27, 28, 29, 30)) $kMinion 'Minion' 'Minion_Attack_' 0.02 -outline
}
