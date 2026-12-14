# 강 배경 나무다리에 그림자와 판자 색 넣기 (2026-12-14). 자세한 내용은 Bridge.cs 맨 위.
#   다리가 강 위에 붙인 스티커처럼 떠 보이고, 판자가 똑같이 복사한 것처럼 보여서 손봤다.
# 입력은 river_background.ps1 결과(손보기 전 1920x1080)여야 한다. 이미 손본 그림에 또 돌리면 그림자가 두 번 진해진다.
# 사용 (새 PowerShell 창에서): .\bridge_touchup.ps1 -src 손보기전.png -out Assets\_Project\Art\Maps\StageRiver_Background.png
# 결과는 같은 입력이면 항상 같다.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if ('Img' -as [type]) { throw '이 창에 이미 Img 타입이 올라와 있습니다. 새 PowerShell 창에서 실행하세요.' }
Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Bridge.cs'))
$im = [Img]::Load((Resolve-Path $src).Path)
if ($im.W -ne 1920 -or $im.H -ne 1080) { throw "1920x1080이 아닙니다 ($($im.W)x$($im.H)). river_background.ps1 결과를 넣으세요." }
[Bridge]::Fix($im)
[Bridge]::Log
$im.Save($out)
"저장: $out"
