# 새 화풍(카툰) 인간 시트 자르기.
#   에테르 6x6 시트(1280x720 칸, 투명)를 잘라 게임 크기로 줄이고 외곽선 1px을 덧그린다
#   (줄이면 원래 선이 1px보다 얇아져 배경보다 흐려 보이므로). 외곽선 색은 기준표의 #35220F.
#   크기: 옆모습 0번 프레임 키 56px (PPU 128) = 1080p 화면에서 42px (Docs/ArtStyleGuide.md 3장).
#   앞·뒤·공격은 옆모습과 같은 배율을 쓴다 (네 시트 모두 투구 폭이 약 260~290px로 같아서, 같은 배율이면 같은 크기의 사람).
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_newstyle.ps1  → 그다음 Unity: Tools > 인간 그림 적용
. "$PSScriptRoot\sheet_lib.ps1"

# 방패 주황 → 빨강 (인간군 진영 색 = 빨강 하나). 옷 빨강보다 살짝 어둡게 해서 치마와 섞이지 않게 한다.
$redShield = { param($c) [Recolor]::HueSwap($c, 12, 35, 0.85, 0.70, 3, 5, 45, 0.2, 357, 0.84, 0.80) }

# ---------- 방패병 옆모습 걷기 (2026-12-05 v2 시트) ----------
# 0번 = 걷기 시작 자세, 18~33번 = 한 바퀴(16프레임, 34번이 18번과 같다). 앞쪽 0~17번은 걷기 시작 구간이라 쓰지 않는다.
# (이전 시트 30ed6b8c-….png는 12/5 Downloads 정리 때 휴지통으로 보냄)
$walk = Join-Path $dl '방패병 걷기.png'
$k = Get-Scale $walk 0 56
# 기준점 x = 588: 디딘 발이 앞(약 665)에서 뒤(약 511)까지 가는 구간의 가운데 = 엉덩이 아래
$null = Cut-Anim $walk (@(0) + (18..33)) $k 'Humans\Shieldman' 'Shieldman_NewWalk_' 0 -outline -pivotX 588 -prepare $redShield

# 발 미끄러짐 방지: 디딘 발을 따라가면 18→27번에 150px(앞발), 27→34번에 약 130px(뒷발) = 16프레임에 280px
# → 프레임당 17.5px. HumanBuilder.NewWalkStride에 이 값을 넣는다.
$stride = 17.5 * $k / 128
"scale {0:N4}  foot travel per frame = {1:N5} units  → walk fps for speed 0.45 = {2:N1}" -f $k, $stride, (0.45 / $stride)

# ---------- 방패병 앞모습 걷기 (화면 아래로 걸어올 때) ----------
# 12/5 새 시트 (다리 모은 정면 기준 그림에서 뽑음). 투구 폭이 옆모습과 같아서 같은 배율.
# 13~26번 = 한 바퀴(14프레임, 27번이 13번과 같다). 기준점 x = 613: 한 바퀴 동안 땅에 닿은 발 위치의 평균.
# 땅선은 26번 프레임 (앞발이 내려오는 높이가 프레임마다 달라서 가운데 값인 프레임).
$front = Join-Path $dl '방패병 앞모습 걷기.png'
$null = Cut-Anim $front (13..26) $k 'Humans\Shieldman' 'Shieldman_FrontWalk_' 0 -outline -pivotX 613 -prepare $redShield -anchorCell 26

# ---------- 방패병 뒷모습 걷기 (화면 위로 걸어갈 때) ----------
# 18~33번 = 한 바퀴(16프레임). 기준점 x = 633: 한 바퀴 동안 발 위치의 평균
$back = Join-Path $dl '방패병 뒷모습 걷기.png'
$null = Cut-Anim $back (@(0) + (18..33)) $k 'Humans\Shieldman' 'Shieldman_BackWalk_' 0 -outline -pivotX 633 -prepare $redShield

# ---------- 방패병 공격 (방패 든 손으로 밀치기) ----------
# 0번은 걷기 0번과 같은 자세지만 1번부터 땅선이 12px 아래(633)라서, 0번은 쓰지 않고 1번을 기준(서 있는 자세 = 대기)으로 삼는다.
# 1~7번 = 몸을 뒤로 당기는 준비, 8~10번 = 방패로 밀기(10번이 가장 멀리), 11~13번 = 버티기. 14번부터는 13번과 같은 그림.
# 돌아오는 동작은 시트에 없어서 HumanBuilder에서 8 → 7 → 2 → 1 순서로 거꾸로 돌린다.
# 기준점 x = 588: 1번 프레임 두 발(524, 653)의 가운데 = 걷기 기준점과 같다
$attack = Join-Path $dl '방패병 공격.png'
$null = Cut-Anim $attack (1..13) $k 'Humans\Shieldman' 'Shieldman_NewAttack_' 0 -outline -pivotX 588 -prepare $redShield -anchorCell 1

# ======================================================================================
# 몽둥이병 (2026-12-05 시트 4장). 배율 = 옆 걷기 0번 키 56px.
# 기준점 x는 모두 "한 바퀴 동안 땅에 닿은 발 위치의 평균". 공격 0번 = 걷기 0번과 같은 그림이라 공격도 걷기와 같은 x를 쓴다
# (걷다가 멈춰 때릴 때 몸이 옆으로 튀지 않게).
# ======================================================================================
$club = Join-Path $dl '몽둥이병 걷기.png'
$kc = Get-Scale $club 0 56
# 옆 걷기: 19~34번 = 한 바퀴(16프레임, 35번이 19번과 같다). 땅선 = 21번(가운데 높이).
$null = Cut-Anim $club (@(0) + (19..34)) $kc 'Humans\Clubman' 'Clubman_NewWalk_' 0 -outline -pivotX 635 -anchorCell 21
# 디딘 발: 20→28번에 170px, 28→20번(한 바퀴 넘어)에 170px = 16프레임에 340px → 프레임당 21.3px
"club   scale {0:N4}  stride {1:N5} units/frame" -f $kc, (21.3 * $kc / 128)

# 앞·뒤 걷기는 옆모습보다 약 10% 작게 그려져 있다 (키 약 460px vs 515px) → 1.1배로 키워서 방향이 바뀌어도 같은 크기로.
$kcFB = $kc * 1.1
# 앞: 10~22번(13프레임). 9번과 23번이 22번과 거의 같아서(멈칫) 뺀다. 땅선 = 12번.
$null = Cut-Anim (Join-Path $dl '몽둥이병 앞모습 걷기.png') (10..22) $kcFB 'Humans\Clubman' 'Clubman_FrontWalk_' 0 -outline -pivotX 632 -anchorCell 12
# 뒤: 13~27번에서 16번(15번과 거의 같음)을 뺀 14프레임. 땅선 = 19번.
$null = Cut-Anim (Join-Path $dl '몽둥이병 뒷모습 걷기.png') (@(13, 14, 15) + (17..27)) $kcFB 'Humans\Clubman' 'Clubman_BackWalk_' 0 -outline -pivotX 641 -anchorCell 19

# 공격: 0 서기 → 3~11 몽둥이를 머리 뒤로 → 14 내려침 → 15 맞는 순간 → 16~21 버팀 → 23~27 돌아옴 → 30 서기.
# 12~16번에는 Ether가 그린 올리브색 잔상이 있다. 14~16번은 색으로 지우고(잔상 없는 프레임은 옷 픽셀 130~230개만 걸리므로 400개 넘을 때만),
# 지워도 머리 위에 흔적이 남는 12~13번은 쓰지 않는다 (11 → 14로 바로 내려침).
$desmear = { param($c) $n = 0; $r = [Smear]::Remove($c, [ref]$n)
  if ($n -gt 400) { $kept = [Cleaner]::KeepMain($r, 0.05); $r.Dispose(); return $kept }
  $r.Dispose(); return $c.Clone() }
$null = Cut-Anim (Join-Path $dl '몽둥이병 공격.png') @(0, 3, 5, 7, 9, 11, 14, 15, 16, 17, 19, 21, 23, 25, 27, 30) $kc 'Humans\Clubman' 'Clubman_NewAttack_' 0 -outline -pivotX 635 -prepare $desmear

# ======================================================================================
# 궁수 (2026-12-05 시트 4장). 배율 = 옆 걷기 0번 키 56px. 세 방향 크기가 3% 안으로 같아서 한 배율.
# ======================================================================================
$arch = Join-Path $dl '궁수 걷기.png'
$ka = Get-Scale $arch 0 56
# 옆 걷기: 13~27번 = 한 바퀴(15프레임, 28번이 13번과 같다). 땅선 = 0번(공격 0번과 같은 그림).
$null = Cut-Anim $arch (@(0) + (13..27)) $ka 'Humans\Archer' 'Archer_NewWalk_' 0 -outline -pivotX 622
# 디딘 발: 24→17번(한 바퀴 넘어)에 136px, 17→24번에 150px = 15프레임에 286px → 프레임당 19.1px
"archer scale {0:N4}  stride {1:N5} units/frame" -f $ka, (19.1 * $ka / 128)
# 앞: 17~30번에서 17·24번(바로 앞 프레임과 거의 같음)을 뺀 12프레임. 땅선 = 27번.
$null = Cut-Anim (Join-Path $dl '궁수 앞모습 걷기.png') (@(18..23) + (25..30)) $ka 'Humans\Archer' 'Archer_FrontWalk_' 0 -outline -pivotX 626 -anchorCell 27
# 뒤: 4~17번에서 10·17번(바로 앞 프레임과 거의 같음)을 뺀 12프레임. 땅선 = 11번.
$null = Cut-Anim (Join-Path $dl '궁수 뒷모습 걷기.png') (@(4..9) + (11..16)) $ka 'Humans\Archer' 'Archer_BackWalk_' 0 -outline -pivotX 643 -anchorCell 11

# 공격: 0 서기 → 3~6 화살통에서 화살 꺼내기 → 8~10 시위에 걸기 → 12~16 당기기 → 20·23 겨누기 → 25 쏨 → 27~34 서기로.
# 24번은 놓은 화살이 아직 활에 붙어 있어서 빼고, 25·26번의 날아가는 화살은 지운다(게임이 화살을 따로 쏜다; keepMain 0.1).
$null = Cut-Anim (Join-Path $dl '궁수 공격.png') @(0, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 23, 25, 27, 30, 34) $ka 'Humans\Archer' 'Archer_NewAttack_' 0.1 -outline -pivotX 622
