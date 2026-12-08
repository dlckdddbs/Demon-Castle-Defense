# S자 길 배경을 제미나이 그림으로 바꾸기 (2026-12-08).
#   예전 배경(1678x937 확대본)에 road_touchup → props_cleanup → value_shade → tree_tint → composition 다섯 단계를 거친 것을
#   제미나이가 다시 그린 그림으로 통째로 바꿨다. 길 가장자리(풀잎이 길 위로 넘어오고, 테두리 모래가 한 단 어두움)가
#   코드로 만든 풀 턱보다 자연스러워서다. 다섯 단계 스크립트는 예전 배경 기록용으로만 남는다.
#   원본: 사용자 다운로드 폴더의 "게임 배경.png" (제미나이 출력 2720x1530, 투명 없음).
#   길 위치 확인(12/8): 적 경로 328곳 모두 길 안, 길 가운데 차이 보통 3px·최대 12px(1920 기준), 폭 134.5px(예전 138.5px).
#   탑 자리 10곳 모두 풀밭.
# 하는 일 (그 밖에는 손대지 않음):
#   1) 오른쪽 아래 나무 위의 반투명 흰 별 로고를 지운다 (원본 기준 중심 2600,1410, 반지름 약 24px).
#      로고 밑이 파란색이 거의 없는 짙은 초록·갈색이라 파란 채널로 로고 진하기를 바로 잰다 (안쪽 약 0.30).
#      그 진하기로 섞인 흰색을 거꾸로 빼서 밑그림을 되살린다 (덮어 그리기 아님).
#   2) 1920x1080으로 줄인다 (고품질 바이큐빅, 가장자리 거울 반복이라 테두리가 어두워지지 않음).
# 사용 (새 PowerShell 창에서): .\gemini_background.ps1 -src 제미나이원본.png -out 결과.png
# 결과는 같은 입력이면 항상 같다.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out,
  [int]$logoX = 2600, [int]$logoY = 1410
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if ('Img' -as [type]) { throw '이 창에 이미 Img 타입이 올라와 있습니다. 새 PowerShell 창에서 실행하세요.' }
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Logo.cs'))
$im = [Img]::Load((Resolve-Path $src).Path)
if ($im.W -ne 2720 -or $im.H -ne 1530) { throw "원본 크기가 2720x1530이 아닙니다 ($($im.W)x$($im.H)). 로고 위치를 다시 재야 합니다." }
[Logo]::RemoveByBlue($im, $logoX, $logoY, 45, 40)   # 반경 45px 상자 안에서 파란값 40 넘는 곳 = 로고
"로고: 진하기 $([Logo]::A0.ToString('0.000')), 되살린 픽셀 $([Logo]::Count)"
if ([Logo]::Count -lt 600 -or [Logo]::A0 -lt 0.2) { throw '로고를 제대로 못 찾았습니다. 위치(-logoX, -logoY)를 확인하세요.' }
$small = [Logo]::Resize($im, 1920, 1080)
$small.Save($out)
"저장: $out (1920x1080)"
