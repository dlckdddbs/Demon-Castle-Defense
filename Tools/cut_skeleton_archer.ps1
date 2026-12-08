# 새 화풍 해골 궁수 (2026-12-08, GPT 기준 그림 → 에테르 시트 2장) → Art/Anims/SkeletonArcher
#   서 있기(숨쉬기)와 쏘기를 한 캔버스에 맞춰 자른다: ArtBuilder가 두 동작에 같은 기준점(ArcherPivot)을 쓰고,
#   동작을 바꿀 때 몸이 튀지 않게 하기 위해서다. 두 시트 모두 땅선 y = 643, 발 위치가 같다.
#   크기: 쏘기 0번 키 56px (PPU 128) = 1080p 화면 42px (인간형 몬스터, Docs/ArtStyleGuide.md 3장).
#   두건 보라(색상 약 300°)는 진영 보라 #5E1F85 쪽(277°)으로 진하게 바꾼다. 화살 깃, 눈빛도 같이 바뀐다.
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_skeleton_archer.ps1  → 그다음 Unity: Tools > 그림 적용 (에테르 AI)
#   (옛 도트 해골 궁수는 cut_archer.ps1)
. "$PSScriptRoot\sheet_lib.ps1"
$atkSheet  = Join-Path $dl '38ed66d7-652b-462c-a037-097d79e8c7fd.png'   # 쏘기
$idleSheet = Join-Path $dl '1ab9a0ef-48c8-4903-8a0b-6895dd3a679e.png'   # 서 있기 (숨쉬기)
$dir = Join-Path $art 'SkeletonArcher'

# 쏘기: 0 서기 → 3·6 화살통으로 손 → 7 화살 꺼냄 → 8 시위에 → 9·11 걸고 겨눔 → 14·16·18 당김
#       → 20 놓음 (날아가는 화살 조각은 keepMain으로 지움, 게임이 화살을 따로 쏜다) → 22~28 서기로. 29~35는 28과 같다.
#   19번은 놓은 화살이 아직 활에 붙어 있어서 뺀다. 15프레임 × 16fps = 0.94초 (쏘는 간격 1.2초보다 짧게), 놓는 순간 = 10번째(0.63초).
$atkCells = @(0, 3, 6, 7, 8, 9, 11, 14, 16, 18, 20, 22, 24, 26, 28)
# 서 있기: 0~27번 = 숨 한 번 (28번이 0번과 가장 가깝고, 29번부터 다시 들이쉰다). 0번 = 쏘기 0번과 같은 자세.
$idleCells = 0..27

$hood = { param($c) [Recolor]::HueSwap($c, 280, 320, 0.35, 0.25, 3, 255, 325, 0.2, 277, 1.45, 0.95) }
$ink = [System.Drawing.Color]::FromArgb(53, 34, 15)

$k = Get-Scale $atkSheet 0 56
$jobs = @()
foreach ($s in @(@{ path = $idleSheet; cells = $idleCells; prefix = 'Archer_Idle_'; keep = 0 },
                 @{ path = $atkSheet;  cells = $atkCells;  prefix = 'Archer_Attack_'; keep = 0.1 })) {
  $sheet = New-Object System.Drawing.Bitmap($s.path)
  $n = 0
  foreach ($i in $s.cells) {
    $c = [Cutter]::Cell($sheet, $i)
    if ($s.keep -gt 0) { $raw = $c; $c = [Cleaner]::KeepMain($raw, $s.keep); $raw.Dispose() }
    $raw = $c; $c = & $hood $raw; $raw.Dispose()
    $jobs += @{ bmp = $c; name = ('{0}{1:00}.png' -f $s.prefix, $n) }
    if ($s.keep -gt 0 -and $i -eq 0) { $ref = $c }       # 기준점을 잴 쏘기 0번
    if ($s.keep -gt 0 -and $i -eq 18) { $tipBmp = $c }   # 화살촉을 잴 쏘기 18번
    $n++
  }
  $sheet.Dispose()
}

# 한 캔버스 = 모든 프레임의 합집합
$union = [System.Drawing.Rectangle]::Empty
foreach ($j in $jobs) { $b = [Cutter]::Bounds($j.bmp); if ($union.IsEmpty) { $union = $b } else { $union = [System.Drawing.Rectangle]::Union($union, $b) } }
$pad = [int][Math]::Ceiling(2 / $k); $union.Inflate($pad, $pad)
$union.Intersect([System.Drawing.Rectangle]::new(0, 0, 1280, 720))
$W = [int][Math]::Ceiling($union.Width * $k); $H = [int][Math]::Ceiling($union.Height * $k)

# 기준점 = 쏘기 0번의 두 발 가운데 (아래 40줄의 불투명 픽셀 x 평균), 땅선
$rb = [Cutter]::Bounds($ref)
$d = $ref.LockBits([System.Drawing.Rectangle]::new(0, 0, $ref.Width, $ref.Height), 'ReadOnly', 'Format32bppArgb')
$px = New-Object byte[] ($d.Stride * $ref.Height); [Runtime.InteropServices.Marshal]::Copy($d.Scan0, $px, 0, $px.Length); $stride = $d.Stride; $ref.UnlockBits($d)
$sx = 0.0; $cnt = 0
for ($y = $rb.Bottom - 40; $y -lt $rb.Bottom; $y++) { for ($x = $rb.Left; $x -lt $rb.Right; $x++) { if ($px[$y * $stride + $x * 4 + 3] -gt 128) { $sx += $x; $cnt++ } } }
$feetX = $sx / $cnt
$pivotX = ($feetX - $union.X) / $union.Width
$pivotY = ($union.Bottom - $rb.Bottom) / [double]$union.Height

# 화살이 나가는 곳 = 가장 당긴 18번의 화살촉 (가장 오른쪽 픽셀), 발 기준 칸
$tb = [Cutter]::Bounds($tipBmp)
$d = $tipBmp.LockBits([System.Drawing.Rectangle]::new(0, 0, $tipBmp.Width, $tipBmp.Height), 'ReadOnly', 'Format32bppArgb')
$px = New-Object byte[] ($d.Stride * $tipBmp.Height); [Runtime.InteropServices.Marshal]::Copy($d.Scan0, $px, 0, $px.Length); $stride = $d.Stride; $tipBmp.UnlockBits($d)
$tipX = $tb.Right - 1; $sy = 0.0; $cnt = 0
for ($y = $tb.Top; $y -lt $tb.Bottom; $y++) { if ($px[$y * $stride + $tipX * 4 + 3] -gt 128) { $sy += $y; $cnt++ } }
$tipY = $sy / $cnt
$muzzleX = ($tipX - $feetX) * $k / 128.0; $muzzleY = ($rb.Bottom - $tipY) * $k / 128.0

# 저장 (옛 프레임은 휴지통으로)
New-Item -ItemType Directory -Force $dir | Out-Null
Add-Type -AssemblyName Microsoft.VisualBasic
foreach ($f in Get-ChildItem $dir -File | Where-Object { $_.Name -like 'Archer_Idle_*' -or $_.Name -like 'Archer_Attack_*' }) {
  [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($f.FullName, 'OnlyErrorDialogs', 'SendToRecycleBin')
}
foreach ($j in $jobs) {
  $o = [Cutter]::CropScale($j.bmp, $union, $W, $H)
  $o2 = [Outliner]::Add($o, $ink); $o.Dispose()
  $o2.Save((Join-Path $dir $j.name), [System.Drawing.Imaging.ImageFormat]::Png); $o2.Dispose(); $j.bmp.Dispose()
}

"scale {0:N5}  canvas {1}x{2}  idle {3}  attack {4} (release index {5})" -f $k, $W, $H, $idleCells.Count, $atkCells.Count, [array]::IndexOf($atkCells, 20)
"ArcherPivot  = new Vector2({0:F3}f, {1:F3}f)" -f $pivotX, $pivotY
"ArcherMuzzle = new Vector2({0:F3}f, {1:F3}f)" -f $muzzleX, $muzzleY
