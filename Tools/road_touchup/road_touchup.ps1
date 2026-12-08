# S자 길 배경(35번)의 길 손질 (2026-12-08). AI로 뽑은 길의 티를 줄인다:
#   1) 길 위에 고르게 찍힌 작은 점(돌멩이, 붓 자국)을 주변 모래색으로 지움
#   2) 끊어졌다 이어지는 바퀴 자국 두 줄 (진한 홈 + 아래 밝은 턱, 셀 명암)
#   3) 빛 받는 쪽(길 안쪽 방향이 왼쪽 위를 보는 가장자리)에서만 검은 가장자리 선을 군데군데 끊음
#   4) 맵에 있던 풀 포기·작은 돌을 오려서 굽은 곳, 표지판, 울타리 옆 가장자리에만 모아 놓음
# 원본(손질 전)에 돌려야 한다. 이미 손질한 그림에 또 돌리면 자국이 겹친다.
#   원본 꺼내기: git show d8262b6:Assets/_Project/Art/Maps/StageSRoad_Background.png > 원본.png
#   (PowerShell의 > 는 바이너리를 깨뜨리므로 Git Bash에서 실행)
# 사용: .\road_touchup.ps1 -src 원본.png -out 결과.png [-previewDir 폴더]
# 결과는 같은 원본이면 항상 같다 (노이즈 씨앗 고정). 좌표는 1920x1080 S자 길 배경 기준.
param(
  [Parameter(Mandatory = $true)][string]$src,
  [Parameter(Mandatory = $true)][string]$out,
  [string]$previewDir = '',
  [switch]$noProps, [switch]$noBreak
)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot
Add-Type -AssemblyName System.Drawing
if (-not ('Road' -as [type])) {
  Add-Type -ReferencedAssemblies System.Drawing -Path @((Join-Path $dir 'Img.cs'), (Join-Path $dir 'Road.cs'), (Join-Path $dir 'Props.cs'))
}
$orig = [Img]::Load((Resolve-Path $src).Path)
$W = $orig.W; $H = $orig.H
$road = [Road]::Mask($orig, 400, 280)            # (400,280) = 왼쪽 위 길 위의 한 점
$d = [Road]::Edt($road, $W, $H)                  # 길 안쪽 픽셀의 가장자리까지 거리
$hw = [Road]::HalfWidth($d, $road, $W, $H, 90)   # 그 자리의 길 반폭
$img = $orig.Clone()

# 1) 점 지우기: 가장자리에서 11px 이상 안쪽, 주변보다 밝기 14 이상 다른 작은 덩어리
$marked = New-Object bool[] ($W * $H)
$n = [Road]::RemoveSpecks($img, $road, $d, 14.0, 120, 11.0, $marked)
"점 지움: $n"

# 2) 바퀴 자국: 가장자리에서 반폭의 55% 지점, 흔들림 4px, 선 반폭 1.4px, 진하기 0.89, 턱 밝기 0.25, 보이는 비율(노이즈 0.40 위), 끊김 크기 150px
[Road]::Ruts($img, $road, $d, $hw, 0.55, 4, 1.4, 0.89, 0.25, 0.40, 150, 8, 11)

# 3) 가장자리 선 끊기: 바깥 3.5px까지, 왼쪽 위를 보는 정도 0.25 이상, 노이즈 0.58 위, 8px 바깥 풀을 복사
if (-not $noBreak) {
  $dOut = [Road]::Edt(([Road]::Invert($road)), $W, $H)
  $nb = [Road]::BreakLines($img, $road, $dOut, 3.5, 0.25, 70, 0.58, 8, 21, $null)
  "선 끊은 픽셀: $nb"
}

# 4) 풀 포기·돌: 맵에서 직접 오린다 (같은 그림체 유지)
$peb = [Props]::Rocks($orig, 790, 660, 190, 100, 25, 400, $null)   # 굽은 곳 안 바위 정원의 작은 돌 2개: [0] 25x17, [1] 14x10
$tuf = @([Props]::Tuft($orig, 725, 15, 80, 50, 0, 6), [Props]::Tuft($orig, 1106, 100, 70, 40, 0, 6))
# 자리: x,y = 가장자리 근처 한 점 / 항목: 종류(p 돌, t 풀), 번호, 크기, 좌우 뒤집기, 가장자리를 따라(px), 길 안쪽으로(px, -면 풀밭 쪽)
$sites = @(
  @{ name='표지판';   x=250;  y=212; items=@(@('t',0,0.9,1,-8,3), @('p',0,0.9,0,20,0), @('p',1,1.0,1,33,2)) },
  @{ name='위 굽이';  x=1140; y=400; items=@(@('p',0,1.0,0,0,-1), @('p',1,1.0,0,15,2), @('p',0,0.65,1,-13,2), @('t',1,1.0,0,34,-2)) },
  @{ name='위 굽이 안'; x=968; y=450; items=@(@('t',1,1.0,1,0,-2), @('t',0,0.7,0,20,-1)) },
  @{ name='아래 굽이'; x=580; y=745; items=@(@('p',0,0.9,1,0,-1), @('t',0,1.0,0,-24,-2)) },
  @{ name='아래 굽이 밑'; x=760; y=945; items=@(@('t',1,1.0,0,0,-4), @('t',0,0.7,1,-18,-3), @('p',1,1.0,0,22,2)) },
  @{ name='울타리';   x=1300; y=850; items=@(,@('t',0,0.95,1,10,-4)) },
  @{ name='오른쪽 끝'; x=1845; y=830; items=@(@('t',1,0.9,0,0,-4), @('p',0,0.8,1,18,1)) }
)
if (-not $noProps) {
  foreach ($s in $sites) {
    $e = [Props]::Edge($road, $d, $W, $H, $s.x, $s.y)
    if ($e -eq $null) { "가장자리를 못 찾음: $($s.name)"; continue }
    $ex = $e[0]; $ey = $e[1]; $nx = $e[2]; $ny = $e[3]; $tx = -$ny; $ty = $nx
    foreach ($pass in @('t','p')) {   # 풀 먼저, 돌은 그 위에
      foreach ($it in $s.items) {
        if ($it[0] -ne $pass) { continue }
        $px = $ex + $tx * $it[4] + $nx * $it[5]; $py = $ey + $ty * $it[4] + $ny * $it[5]
        if ($it[0] -eq 'p') { $sp = $peb[$it[1]] } else { $sp = $tuf[$it[1]] }
        $sp = [Props]::Scale($sp, $it[2]); if ($it[3] -eq 1) { $sp = [Props]::Flip($sp) }
        if ($it[0] -eq 'p') {
          [Props]::Shadow($img, $px + 1.5, $py + $sp.H * 0.38, $sp.W * 0.46, [Math]::Max(1.6, $sp.H * 0.22), 0.80)
          [Props]::Over($img, $sp, [int]($px - $sp.W / 2), [int]($py - $sp.H / 2))
        } else {
          [Props]::GrassShadow($img, $px + 1, $py - 2, $sp.W * 0.40, [Math]::Max(3.0, $sp.H * 0.14), 0.72)
          [Props]::Over($img, $sp, [int]($px - $sp.W / 2), [int]($py - $sp.H))
        }
      }
    }
  }
}
$img.Save([System.IO.Path]::GetFullPath($out))
"저장: $out"

# 미리보기: 손질 전(위) / 후(아래) 1:1 조각
if ($previewDir -ne '') {
  New-Item -ItemType Directory -Force $previewDir | Out-Null
  foreach ($c in @(@('left',0,120,700,330), @('bend1',820,170,420,460), @('low',520,560,900,420), @('right',1240,560,680,360))) {
    $pair = New-Object Img ($c[3]), ($c[4] * 2 + 6)
    $pair.Paste($orig.Crop($c[1], $c[2], $c[3], $c[4]), 0, 0)
    $pair.Paste($img.Crop($c[1], $c[2], $c[3], $c[4]), 0, $c[4] + 6)
    $pair.Save((Join-Path (Resolve-Path $previewDir).Path "road_$($c[0]).png"))
  }
}
