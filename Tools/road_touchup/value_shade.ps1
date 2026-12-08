# S자 길 배경(35번)의 큰 명암 (2026-12-08). 소품 정리 다음 단계, AI 티 줄이기:
#   풀밭 전체가 같은 밝기라 깊이가 없던 것을, 화면 가장자리 숲을 셀 한 단계 어둡게 하고 숲 그림자를 오른쪽 아래(빛은 왼쪽 위)로 떨어뜨려
#   "밝은 숲속 공터 + 물러난 숲"으로 만든다. 길, 탑 자리, 들판 가운데 나무 무리는 그대로.
# 숲 찾기: 길에서 출발해 어두운 외곽선(밝기 62 미만, 2px 두껍게)을 넘지 않고 퍼져 나간다. 닿지 못하고 화면 가장자리에 붙은 큰 덩어리 = 숲.
#   그래서 어둡게 하는 경계가 나무 외곽선과 기존 나무 그림자를 따라간다 (풀밭을 가로지르는 선이 안 생김).
# 어둡게 하는 정도: 이 맵 풀밭의 어두운 얼룩 / 밝은 얼룩 색 비율의 85% (약 R 0.80, G 0.83, B 0.87배). 그라데이션 없이 한 단계.
# 일부러 안 한 것: 화면 테두리 네모 비네트(길·풀밭에 직선이 생김), 가운데 밝히기(스타일 가이드 "가운데 노란 빛 번짐" 금지).
# 알려진 흠: 왼쪽 길 입구 덤불 하나, 오른쪽 아래 구석 나무 하나는 숲으로 안 잡혀 밝게 남음 (성 자리 정할 때 같이 볼 것).
# 입력은 소품 정리 결과(props_cleanup.ps1의 -out)여야 한다. 이미 명암을 넣은 그림에 또 돌리면 숲이 한 단계 더 어두워진다.
# 사용 (새 PowerShell 창에서): .\value_shade.ps1 -src 소품정리결과.png -out 결과.png [-previewDir 폴더]
# 결과는 같은 입력이면 항상 같다. 좌표는 1920x1080 S자 길 배경 기준.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out,
  [string]$previewDir = '',
  [double]$strength = 0.85
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if ('Img' -as [type]) { throw '이 창에 이미 Img 타입이 올라와 있습니다. 새 PowerShell 창에서 실행하세요.' }
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Road.cs'), (Join-Path $dir 'Clone.cs'), (Join-Path $dir 'Value.cs'))
$base = [Img]::Load((Resolve-Path $src).Path)
$W = $base.W; $H = $base.H
$road = [Road]::Mask($base, 400, 280)                     # (400,280) = 왼쪽 위 길 위의 한 점
$dOut = [Road]::Edt(([Road]::Invert($road)), $W, $H)

# 한 단계 색 비율: 맨 풀밭의 어두운 얼룩 / 밝은 얼룩
$t = [Value]::GrassTones($base, ([Clone]::PlainGrass($base, $dOut)))
$k = @(0.0, 0.0, 0.0); for ($c = 0; $c -lt 3; $c++) { $k[$c] = 1 - (1 - ($t[$c] / $t[$c + 3])) * $strength }
"한 단계 = R {0:F3}, G {1:F3}, B {2:F3}배" -f $k[0], $k[1], $k[2]

# 숲: 외곽선 기준 (밝기 62 미만, 2px 두껍게, 가장자리에 붙은 4000px 이상)
$forest = [Value]::ForestByOutline($base, $road, 62, 4000, 2)
# 경계 다듬기: 2px 닫기 (늘렸다 줄이기)
$dl = [Clone]::Dilate($forest, $W, $H, 2)
$forest = [Clone]::AndNot(([Road]::Invert(([Clone]::Dilate(([Road]::Invert($dl)), $W, $H, 2)))), $road)
# 가는 띠 버리기 (화면 끝에 닿은 길 외곽선 등): 두께 13px 넘는 부분에서 8px 안쪽만 남김
$dIn = [Road]::Edt($forest, $W, $H)
$cm = New-Object bool[] ($W * $H); for ($i = 0; $i -lt $cm.Length; $i++) { $cm[$i] = $dIn[$i] -gt 6 }
$forest = [Clone]::AndNot($forest, ([Road]::Invert(([Clone]::Dilate($cm, $W, $H, 8)))))
# 그림자: 숲을 오른쪽 12, 아래 16px 민 자리 (숲과 길 제외)
$cast = [Clone]::AndNot(([Clone]::AndNot(([Clone]::Shift($forest, $W, $H, 12, 16)), $forest)), $road)

$L = [Value]::OneStep($forest, $cast, $W, $H)
$img = $base.Clone()
[Value]::Apply($img, $L, ([double[]]$k), ([double[]]$k))
$img.Save([System.IO.Path]::GetFullPath($out))

if ($previewDir -ne '') {
  $pd = [System.IO.Path]::GetFullPath($previewDir)
  if (-not (Test-Path $pd)) { New-Item -ItemType Directory -Path $pd | Out-Null }
  $half = New-Object Img 960, 1080
  $half.Paste($base.Resize(960, 540), 0, 0); $half.Paste($img.Resize(960, 540), 0, 540)
  $half.Save((Join-Path $pd '명암_전후_전체.png'))
  $o = New-Object Img 1460, 1640
  $i = 0
  foreach ($c in @(@(0, 780, 360, 200), @(1560, 880, 360, 200), @(60, 300, 360, 200), @(1500, 60, 360, 200))) {
    $o.Paste($base.Crop($c[0], $c[1], $c[2], $c[3]).Zoom(2), 0, $i * 410); $o.Paste($img.Crop($c[0], $c[1], $c[2], $c[3]).Zoom(2), 740, $i * 410); $i++
  }
  $o.Save((Join-Path $pd '명암_전후_확대.png'))
}
