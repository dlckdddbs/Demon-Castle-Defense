# S자 길 배경(35번)의 구도 정리 (2026-12-08). 나무 색 변주 다음 단계, AI 티 줄이기:
#   1) 돌 정원 꽃: 하늘색·노랑·주황·보라 네 색이 한 무더기에 섞인 "색종이" 느낌 → 하늘색·보라를 크림색 흰 꽃으로 (노랑·주황·흰색 세 색)
#      꽃잎 밝기 단계는 그대로 두고 색만 바꾼다. 가장 밝은 꽃잎 = #F2E6C4, 어두운 꽃잎 선은 외곽선색 #35220F 쪽으로.
#   2) 벌목장: 크기만 다른 그루터기 4개가 통나무 더미 둘레에 고르게 놓인 것 → 2개만 남김
#      지움: 왼쪽 그루터기, 작은 그루터기, 판자 옆 나무 조각 (그루터기 둘레 흐린 그림자까지)
#      남김: 뿌리 있는 큰 그루터기, 통나무 더미 옆 그루터기, 판자, 돌
#   지우는 방법: 근처 풀밭을 복사해 덮고(자리 찾기는 Clone.Fill과 같음), 둘레 색에 맞게 밝기를 부드럽게 보정한다(경계에서 이어지는 막).
#   숲 그늘 근처라 Clone.PlainGrass로는 복사해 올 풀밭이 없어서, 그늘진 풀도 받는 Comp.LooseGrass를 쓴다.
# 해보고 뺀 것: 길에서 캠프 모닥불로 가는 오솔길 (사용자 결정으로 뺌, 12/8).
# 입력은 나무 색 변주 결과(tree_tint.ps1의 -out)여야 한다. 이미 정리한 그림에 또 돌리면 다른 풀이 덮인다.
# 사용 (새 PowerShell 창에서): .\composition.ps1 -src 나무색결과.png -out 결과.png [-previewDir 폴더]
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
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Road.cs'), (Join-Path $dir 'Clone.cs'), (Join-Path $dir 'Comp.cs'))
$base = [Img]::Load((Resolve-Path $src).Path)
$img = $base.Clone()
$W = $img.W; $H = $img.H
$road = [Road]::Mask($base, 400, 280)                        # (400,280) = 왼쪽 위 길 위의 한 점
$dOut = [Road]::Edt(([Road]::Invert($road)), $W, $H)          # 길 바깥 픽셀의 길까지 거리
function E($cx, $cy, $rx, $ry) { return ,[Clone]::Ellipse($W, $H, $cx, $cy, $rx, $ry) }
function Box($x0, $y0, $x1, $y1) { return ,[Clone]::Rect($W, $H, $x0, $y0, $x1, $y1) }   # (R은 PowerShell 별칭이라 못 씀)
function U { $o = $args[0]; for ($i = 1; $i -lt $args.Count; $i++) { $o = [Clone]::Or($o, $args[$i]) }; return ,$o }
function Hex($h) { return [Img]::Rgb([Convert]::ToInt32($h.Substring(0, 2), 16), [Convert]::ToInt32($h.Substring(2, 2), 16), [Convert]::ToInt32($h.Substring(4, 2), 16)) }

# 1) 꽃: 왼쪽 무더기 = 색상 115~200도(연한 민트·하늘색) 채도 0.1 이상, 오른쪽 한 송이 = 290~25도(연보라·분홍) 채도 0.12 이상
$n1 = [Comp]::Recolor($img, (E 801 734 30 22), 115, 200, 0.1, (Hex 'F2E6C4'), (Hex '35220F'))
$n2 = [Comp]::Recolor($img, (E 920 740 14 12), 290, 25, 0.12, (Hex 'F2E6C4'), (Hex '35220F'))
"꽃 색 바꾼 픽셀: 하늘색 $n1, 보라 $n2"

# 2) 벌목장. 덮지 않고 원래대로 둘 것: 통나무 더미 왼쪽 끝
$keep = U (Box 274 778 305 815)
# 이름 = 지울 영역, 가장자리 섞는 폭, 맞춰 볼 둘레 띠 폭, 안쪽 밝기 차이 벌점, 찾는 거리 최대(px)
$targets = [ordered]@{
  'stump_left'  = @(([Clone]::AndNot((E 219 770 56 37), $keep)), 4, 3, 0.5, 150)
  'stump_small' = @((E 249 838 38 25), 4, 3, 0.5, 300)          # 둘레가 소품투성이라 멀리서 찾음
  'chip'        = @((E 436 877 17 11), 3, 2, 0.5, 150)
}
$all = New-Object bool[] ($W * $H)
foreach ($k in $targets.Keys) { $all = [Clone]::Or($all, $targets[$k][0]) }
# 복사해 와도 되는 풀밭: 밝기 40~165 초록, 길에서 8px 밖, 어두운 선·나무색에서 3px 밖, 다른 지울 자리에서 6px 밖
$valid = [Clone]::AndNot(([Comp]::LooseGrass($base, $dOut, 3)), ([Clone]::Dilate($all, $W, $H, 6)))
foreach ($k in $targets.Keys) {
  $t = $targets[$k]
  $scratch = $base.Clone()                                     # Fill은 자리만 찾는 데 씀
  $r = [Clone]::Fill($scratch, $t[0], $valid, 18, $t[4], 2, $t[1], $t[2], $t[3])
  if ($r -eq $null) { throw "${k}: 복사해 올 풀밭을 못 찾음" }
  "{0}: 복사 위치 {1},{2} 점수 {3:F1}" -f $k, $r[0], $r[1], $r[2]
  [Comp]::CloneSeamless($img, $base, $t[0], [int]$r[0], [int]$r[1], 600)
}
[Clone]::Restore($img, $base, $keep)
$img.Save([System.IO.Path]::GetFullPath($out))

if ($previewDir -ne '') {
  $pd = [System.IO.Path]::GetFullPath($previewDir)
  if (-not (Test-Path $pd)) { New-Item -ItemType Directory -Path $pd | Out-Null }
  $half = New-Object Img 960, 1080
  $half.Paste($base.Resize(960, 540), 0, 0); $half.Paste($img.Resize(960, 540), 0, 540)
  $half.Save((Join-Path $pd '구도정리_전후_전체.png'))
  foreach ($c in @(@('벌목장', 150, 630, 360, 300, 2), @('돌정원', 760, 640, 240, 130, 3))) {
    $a = $base.Crop($c[1], $c[2], $c[3], $c[4]).Zoom($c[5]); $b = $img.Crop($c[1], $c[2], $c[3], $c[4]).Zoom($c[5])
    $p = New-Object Img ($a.W * 2 + 8), $a.H
    $p.Paste($a, 0, 0); $p.Paste($b, $a.W + 8, 0)
    $p.Save((Join-Path $pd "구도정리_전후_$($c[0]).png"))
  }
}
