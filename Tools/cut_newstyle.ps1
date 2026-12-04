# 새 화풍(카툰) 인간 시트 자르기.
#   에테르 6x6 시트(1280x720 칸, 투명)를 잘라 게임 크기(지금 방패병과 같은 키 0.555칸 = 71px, PPU 128)로 줄이고
#   외곽선 1px을 덧그린다 (줄이면 원래 선이 1px보다 얇아져 배경보다 흐려 보이므로).
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_newstyle.ps1  → 그다음 Unity: Tools > 인간 그림 적용
. "$PSScriptRoot\sheet_lib.ps1"

# ---------- 방패병 걷기 (2026-12-05 새 디자인: 45° 몸, 큰 방패) ----------
# 0번 = 서 있는 자세(대기), 3~15번 = 한 바퀴(13프레임, 16번이 3번과 같다). 20~21번은 눈 깜빡임이라 쓰지 않는다.
# 방패 주황 → 빨강 (인간군 진영 색 = 빨강 하나). 옷 빨강보다 살짝 어둡게 해서 치마와 섞이지 않게 한다.
# (예전 디자인 걷기: 82a2234b-e3a5-4eff-8f2a-42457e6a77b0.png, 0~16번, pivotX 600, 디딘 발 32.6px/프레임)
$walk = Join-Path $dl '30ed6b8c-6bae-4420-939d-38671196560d.png'
$k = Get-Scale $walk 0 71
$redShield = { param($c) [Recolor]::HueSwap($c, 12, 35, 0.85, 0.70, 3, 5, 45, 0.2, 357, 0.84, 0.80) }
# 기준점 x = 628: 디딘 발이 앞(692)에서 뒤(562)까지 가는 구간의 가운데 = 엉덩이 아래
$r = Cut-Anim $walk (@(0) + (3..15)) $k 'Humans\Shieldman' 'Shieldman_NewWalk_' 0 -outline -pivotX 628 -prepare $redShield

# 발 미끄러짐 방지: 한 바퀴(13프레임)에 두 걸음, 한 걸음 = 두 발이 모두 땅에 닿았을 때 발 사이 거리
# (5번 130px, 18번 140px → 135px) → 프레임당 2 x 135 / 13 = 20.8px. 걸음이 고르지 않아 20.5px로 잡는다.
$stride = 20.5 * $k / 128
"scale {0:N4}  foot travel per frame = {1:N4} units  → walk fps for speed 0.65 = {2:N1}" -f $k, $stride, (0.65 / $stride)

# ---------- 방패병 앞모습 걷기 (화면 아래로 걸어올 때) ----------
# 0번 = 서 있는 자세, 9~24번 = 한 바퀴(16프레임, 25번이 9번과 같다). 0~8번은 걷기 시작하는 구간.
# 기준점 x = 639: 0번 프레임 두 발의 가운데
$front = Join-Path $dl '8fddc923-019e-4c1e-aedf-76b94237b38f.png'
$kf = Get-Scale $front 0 71
$null = Cut-Anim $front (@(0) + (9..24)) $kf 'Humans\Shieldman' 'Shieldman_FrontWalk_' 0 -outline -pivotX 639 -prepare $redShield

# ---------- 방패병 뒷모습 걷기 (화면 위로 걸어갈 때) ----------
# 0번 = 서 있는 자세, 11~22번 = 한 바퀴(12프레임, 23번이 11번과 같다).
$back = Join-Path $dl '66b4ea98-3ff5-4ef5-b9b9-b9a8fb8511c5.png'
$kb = Get-Scale $back 0 71
$null = Cut-Anim $back (@(0) + (11..22)) $kb 'Humans\Shieldman' 'Shieldman_BackWalk_' 0 -outline -pivotX 639 -prepare $redShield

# ---------- 방패병 공격 (방패로 밀치기, 다시 뽑은 시트: 방패가 돌지 않는다) ----------
# 준비 0,3,5,7,8 → 밀기 9,11,12(맞는 순간) → 멈춤 14,16 → 복귀 19,21,23,25 → 서기 27,30  (16프레임, 16fps = 1초)
# 0번이 걷기 시트 0번과 같은 자세라 기준점도 걷기와 같은 628
$attack = Join-Path $dl 'c6b59def-68ea-4836-b101-41a6bbbffff3.png'
$ka = Get-Scale $attack 0 71
$null = Cut-Anim $attack @(0, 3, 5, 7, 8, 9, 11, 12, 14, 16, 19, 21, 23, 25, 27, 30) $ka 'Humans\Shieldman' 'Shieldman_NewAttack_' 0 -outline -pivotX 628 -prepare $redShield
