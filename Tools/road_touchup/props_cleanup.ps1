# S자 길 배경(35번)의 소품 정리 (2026-12-08). 길 손질 다음 단계, AI 티 줄이기:
#   1) 맵에 6번 찍혀 있던 같은 네모 바위 중 4개(위, 왼쪽, 캠프, 오른쪽 아래)를 지움 → 오른쪽 숲가, 왼쪽 아래 통나무 옆 2개만 남김
#   2) 위쪽 노란 꽃무더기(여러 번 찍힌 것) 1개를 그림자까지 지움
#   3) 캠프의 알아보기 힘든 삼각 틀 + 흰 돌 덩어리를 지움 (텐트 말뚝, 통나무 옆 막대기는 그대로)
#   4) 건초더미: 형광 레몬색 → 나무 상자와 같은 따뜻한 금빛
# 지우는 방법: 근처의 맨 풀밭을 복사해 덮는다 (클론 도장). 둘레 4px 띠의 색과 안쪽 평균 밝기가 가장 비슷한 자리를 찾아 가장자리를 부드럽게 섞는다.
# 일부러 안 한 것: 오른쪽 나무 옆 꽃무더기(빛·그림자 경계라 메우면 구멍 자국), 바위 좌우 뒤집기(빛 방향이 반대가 됨). 오른쪽 출구(성 자리)는 건드리지 않음.
# 입력은 길 손질 결과(road_touchup.ps1의 -out)여야 한다. 이미 정리한 그림에 또 돌리면 건초 색이 한 번 더 바뀐다.
# 사용 (새 PowerShell 창에서, road_touchup.ps1과 같은 창에서 이어 돌리지 말 것):
#   .\props_cleanup.ps1 -src 길손질결과.png -out 결과.png [-previewDir 폴더]
# 결과는 같은 입력이면 항상 같다. 좌표는 1920x1080 S자 길 배경 기준.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out,
  [string]$previewDir = ''
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if ('Img' -as [type]) { throw '이 창에 이미 Img 타입이 올라와 있습니다. 새 PowerShell 창에서 실행하세요.' }
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Road.cs'), (Join-Path $dir 'Clone.cs'))
$base = [Img]::Load((Resolve-Path $src).Path)
$img = $base.Clone()
$W = $img.W; $H = $img.H
$road = [Road]::Mask($base, 400, 280)                        # (400,280) = 왼쪽 위 길 위의 한 점
$dOut = [Road]::Edt(([Road]::Invert($road)), $W, $H)          # 길 바깥 픽셀의 길까지 거리
$valid = [Clone]::PlainGrass($base, $dOut)                    # 복사해 와도 되는 맨 풀밭

# 바위: 상자 안에서 가장 큰 바위 조각 + 오른쪽 아래로 밀린 그림자 자리
function StoneMask($cx, $cy, $cw, $ch) {
  $p = [Clone]::Piece($base, 0, $cx, $cy, $cw, $ch)
  return ,[Clone]::Or(([Clone]::Dilate($p, $W, $H, 3)), ([Clone]::Dilate(([Clone]::Shift($p, $W, $H, 3, 5)), $W, $H, 3)))
}
function E($cx, $cy, $rx, $ry) { return ,[Clone]::Ellipse($W, $H, $cx, $cy, $rx, $ry) }
function Box($x0, $y0, $x1, $y1) { return ,[Clone]::Rect($W, $H, $x0, $y0, $x1, $y1) }   # (R은 PowerShell 별칭이라 못 씀)
function U { $o = $args[0]; for ($i = 1; $i -lt $args.Count; $i++) { $o = [Clone]::Or($o, $args[$i]) }; return ,$o }

# 덮지 않고 원래대로 둘 것: 통나무 옆 막대기, 텐트 말뚝, 오른쪽 아래 바위 위 풀 포기
$keep = U ([Clone]::Capsule($W, $H, 1609.5, 343, 1632, 350.5, 2.4)) (Box 1627 309 1642 322) (Box 1752 915 1782 936)

# 이름 = 지울 영역, 가장자리 섞는 폭(px), 맞춰 볼 둘레 띠 폭(px), 안쪽 밝기 차이 벌점
$targets = [ordered]@{
  'rock_top'    = @((U (StoneMask 640 55 125 60) (E 699 86 56 20) (E 645 93 6 5)), 5, 4, 0.5)
  'rock_left'   = @((StoneMask 395 550 80 50), 4, 1, 0)
  'rock_camp'   = @((StoneMask 1638 203 70 42), 4, 1, 0)
  'rock_br'     = @((E 1733 957 48 22), 5, 4, 0.5)
  'flowers_top' = @((U (E 1037 64 27 16) (E 1037 77 33 8)), 5, 4, 0.5)
  'camp_frame'  = @(([Clone]::AndNot((U (E 1605 305 9 6) (Box 1603 309 1624 341) (Box 1601 326 1633 341) (E 1596 351 22 12)), $keep)), 4, 3, 0.5)
}
# 다른 지울 자리 근처(6px)에서는 복사해 오지 않는다
$all = New-Object bool[] ($W * $H)
foreach ($k in $targets.Keys) { $all = [Clone]::Or($all, $targets[$k][0]) }
$valid = [Clone]::AndNot($valid, ([Clone]::Dilate($all, $W, $H, 6)))
foreach ($k in $targets.Keys) {
  $t = $targets[$k]
  # 18~150px 떨어진 곳에서 2px 간격으로 찾음
  $r = [Clone]::Fill($img, $t[0], $valid, 18, 150, 2, $t[1], $t[2], $t[3])
  if ($r -eq $null) { "$k : 복사해 올 풀밭을 못 찾음" } else { "{0}: 복사 위치 {1},{2} 점수 {3:F1}" -f $k, $r[0], $r[1], $r[2] }
}
[Clone]::Restore($img, $base, $keep)

# 건초: (1430,380)에서 이어진 건초 픽셀만. 빨강 0.98, 초록 0.90, 파랑 0.78배 후 채도 0.9배
"건초 픽셀: " + [Clone]::Hay($img, 1430, 380, 1352, 318, 1512, 422, 0.98, 0.90, 0.78, 0.90)

$img.Save([System.IO.Path]::GetFullPath($out))

if ($previewDir -ne '') {
  $pd = [System.IO.Path]::GetFullPath($previewDir)
  if (-not (Test-Path $pd)) { New-Item -ItemType Directory -Path $pd | Out-Null }
  $half = New-Object Img 960, 1080
  $half.Paste($base.Resize(960, 540), 0, 0); $half.Paste($img.Resize(960, 540), 0, 540)
  $half.Save((Join-Path $pd '소품정리_전후_전체.png'))
  foreach ($c in @(@('위쪽', 560, 20, 540, 140), @('캠프', 1340, 180, 580, 260), @('오른쪽아래', 1640, 890, 260, 120))) {
    $pair = New-Object Img ($c[3] * 2), ($c[4] * 4 + 8)
    $pair.Paste($base.Crop($c[1], $c[2], $c[3], $c[4]).Zoom(2), 0, 0)
    $pair.Paste($img.Crop($c[1], $c[2], $c[3], $c[4]).Zoom(2), 0, $c[4] * 2 + 8)
    $pair.Save((Join-Path $pd "소품정리_전후_$($c[0]).png"))
  }
}
