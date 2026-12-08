# S자 길 배경(35번)의 나무 색 변주 (2026-12-08). 큰 명암 다음 단계, AI 티 줄이기:
#   같은 나무 그림이 같은 색으로 반복되던 것을, 크고 밝은 둥근 나무(수관)마다 세 가지 색 중 하나로 나눠 "여러 종류 나무"로 보이게 한다.
#     짙은 초록 = 색상 +12도(초록 쪽), 채도 1.06배, 명도 0.90배 / 누런 연두 = 색상 -6도(노랑 쪽), 명도 1.04배 / 그대로
#   색은 큰 노이즈 구역(160px)으로 정해서 이웃 나무끼리 무리 짓는다 (한 그루씩 무작위면 얼룩덜룩해짐).
#   잎(초록이 빨강보다 큰 픽셀)만 바꾸고 줄기·가지 갈색은 그대로. 어두운 덤불은 원래 다른 색이라 건드리지 않는다.
# 나무 찾기: 길에서 퍼져 나간 들판(밝기 62 미만 외곽선, 2px 두껍게)이 닿지 않는 곳을, 밝기 50 미만 외곽선으로 나눈 조각 중
#   평균이 초록이고 평균 밝기 90 이상, 300px 이상인 것 = 밝은 수관. 조각 경계 = 나무 외곽선이라 한 나무 안에서 색이 갈리지 않는다.
# 입력은 큰 명암 결과(value_shade.ps1의 -out)여야 한다 (밝기 90 기준이 명암 넣은 숲에 맞춰져 있음). 이미 변주한 그림에 또 돌리면 색이 두 번 바뀐다.
# 사용 (새 PowerShell 창에서): .\tree_tint.ps1 -src 명암결과.png -out 결과.png [-previewDir 폴더]
# 결과는 같은 입력이면 항상 같다 (노이즈 씨앗 고정). 좌표는 1920x1080 S자 길 배경 기준.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out,
  [string]$previewDir = ''
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if ('Img' -as [type]) { throw '이 창에 이미 Img 타입이 올라와 있습니다. 새 PowerShell 창에서 실행하세요.' }
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Road.cs'), (Join-Path $dir 'Clone.cs'), (Join-Path $dir 'Tint.cs'))
$base = [Img]::Load((Resolve-Path $src).Path)
$W = $base.W; $H = $base.H
$road = [Road]::Mask($base, 400, 280)                     # (400,280) = 왼쪽 위 길 위의 한 점
$field = [Tint]::Field($base, $road, 62, 2)               # 열린 들판
$canopy = New-Object 'System.Collections.Generic.List[int]'
$stats = New-Object 'System.Collections.Generic.List[double[]]'
$lab = [Tint]::Pieces($base, ([Road]::Invert($field)), 50, 300, $canopy, $stats)
# 구역: 노이즈(크기 160, 씨앗 11) 0.42 아래 = 짙은 초록, 0.58 위 = 누런 연두, 사이 = 그대로 (조각 안 다수결)
$zone = [Tint]::Zones($lab, $canopy, $stats, $W, 160, 0.42, 0.58, 11)
$c0 = 0; $c2 = 0; foreach ($k in $canopy) { if ($zone[$k] -eq 0) { $c0++ } elseif ($zone[$k] -eq 2) { $c2++ } }
"수관 $($canopy.Count)개: 짙은 초록 $c0, 누런 연두 $c2, 그대로 $($canopy.Count - $c0 - $c2)"
$img = $base.Clone()
$n = [Tint]::Apply($img, $lab, $zone, @(12.0, 1.06, 0.90), @(-6.0, 1.0, 1.04))
"바꾼 픽셀: $n"
$img.Save([System.IO.Path]::GetFullPath($out))

if ($previewDir -ne '') {
  $pd = [System.IO.Path]::GetFullPath($previewDir)
  if (-not (Test-Path $pd)) { New-Item -ItemType Directory -Path $pd | Out-Null }
  $half = New-Object Img 960, 1080
  $half.Paste($base.Resize(960, 540), 0, 0); $half.Paste($img.Resize(960, 540), 0, 540)
  $half.Save((Join-Path $pd '나무색_전후_전체.png'))
  $o = New-Object Img 1460, 1640
  $i = 0
  foreach ($c in @(@(0, 500, 360, 200), @(380, 400, 360, 200), @(0, 900, 360, 180), @(1140, 0, 360, 200))) {
    $o.Paste($base.Crop($c[0], $c[1], $c[2], $c[3]).Zoom(2), 0, $i * 410); $o.Paste($img.Crop($c[0], $c[1], $c[2], $c[3]).Zoom(2), 740, $i * 410); $i++
  }
  $o.Save((Join-Path $pd '나무색_전후_확대.png'))
}
