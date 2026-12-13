# 강·나무다리 배경 넣기 (2026-12-13).
#   원본: 사용자 다운로드 폴더의 "두 초원 사이 목조 다리 지도.png" (1670x941, 로고 없음, 12/10 제작).
#   왼쪽 위 나무 문으로 들어온 흙길이 굽이쳐 나무다리로 강을 건너고, 오른쪽 아래 화면 밖(성)으로 나간다.
# 하는 일: 1920x1080으로 늘리기만 한다 (고품질 바이큐빅, 가장자리 거울 반복이라 테두리가 어두워지지 않음).
#   원본 가로세로비(1.775)와 16:9(1.778)의 차이 0.2%는 눈에 안 보여서 자르지 않는다.
# 결과: Assets/_Project/Art/Maps/StageRiver_Background.png → Unity "Tools/배경 맵 적용 (강 다리)".
# 사용 (새 PowerShell 창에서): .\river_background.ps1 -src 원본.png -out 결과.png
# 결과는 같은 입력이면 항상 같다.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if ('Img' -as [type]) { throw '이 창에 이미 Img 타입이 올라와 있습니다. 새 PowerShell 창에서 실행하세요.' }
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Logo.cs'))
$im = [Img]::Load((Resolve-Path $src).Path)
if ($im.W -ne 1670 -or $im.H -ne 941) { throw "원본 크기가 1670x941이 아닙니다 ($($im.W)x$($im.H)). 다른 그림이면 경로·탑 자리 좌표를 다시 따야 합니다." }
$big = [Logo]::Resize($im, 1920, 1080)
$big.Save($out)
"저장: $out (1920x1080)"
