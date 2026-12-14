# 새 화풍(카툰) 인간 시트 자르기.
#   에테르 6x6 시트(1280x720 칸, 투명)를 잘라 게임 크기로 줄이고 외곽선 1px을 덧그린다
#   (줄이면 원래 선이 1px보다 얇아져 배경보다 흐려 보이므로). 외곽선 색은 기준표의 #35220F.
#   크기: 옆모습 0번 프레임 키 56px (PPU 128) = 1080p 화면에서 42px (Docs/ArtStyleGuide.md 3장).
#   앞·뒤·공격은 옆모습과 같은 배율을 쓴다 (네 시트 모두 투구 폭이 약 260~290px로 같아서, 같은 배율이면 같은 크기의 사람).
# 실행: powershell -ExecutionPolicy Bypass -File Tools\cut_newstyle.ps1  → 그다음 Unity: Tools > 인간 그림 적용
#   -artOut <폴더> : 프로젝트 대신 그 폴더에 자른다 (미리 보기용)
#   -only <병종,...> : 그 병종만 자른다 (예: -only Swordsman,Spearman,Gunman). 비우면 전부.
# 앞·뒤 걷기는 옆모습 색에 맞춘다 (12/14, sheet_lib.ps1의 DirColor). 묶음 라벨은 아래 칸 목록·설정과 짝이라 칸을 바꾸면 라벨도 다시 봐야 한다.
param([string]$artOut = '', [string]$only = '')
. "$PSScriptRoot\sheet_lib.ps1"
if ($artOut) { $art = $artOut }
function Want([string]$unit) { -not $only -or (($only -split ',') -contains $unit) }

if (Want 'Shieldman') {
# 방패 주황 → 빨강 (인간군 진영 색 = 빨강 하나). 옷 빨강보다 살짝 어둡게 해서 치마와 섞이지 않게 한다.
$redShield = { param($c) [Recolor]::HueSwap($c, 12, 35, 0.85, 0.70, 3, 5, 45, 0.2, 357, 0.84, 0.80) }

# ---------- 방향별 색 맞추기 (기준 = 옆 걷기) ----------
# 방패병: 앞모습은 투구·어깨 갑옷이 밝은 은색, 방패 테두리가 주황빛 → 옆의 짙은 회색·갈색으로.
# 투구는 평균을 맞춰도 옆모습의 넓은 그늘 때문에 앞·뒤가 밝아 보여서 dL -8~-9 더 (게임 크기로 보고 맞춤).
$shRef = @(0, 18, 22, 26, 30, 33)
$shRefLab = 'helmet,armor,cloth,rim,helmetHi,helmet,shieldFace,skin,helmet,helmet,rim,hi,cloth,shieldFace,skin,helmet'
$mShF = New-DirMatch (Join-Path $dl '방패병 걷기.png') $shRef (Join-Path $dl '방패병 앞모습 걷기.png') @(13, 16, 19, 22, 25) `
  'cloth,helmet,shieldFace,armor,rim,skin,helmet,rim,helmetHi,cloth,helmet,skin,hi,cloth,rim,rim' $shRefLab 'helmet:-8:0:0;helmetHi:-5:0:0'
$mShB = New-DirMatch (Join-Path $dl '방패병 걷기.png') $shRef (Join-Path $dl '방패병 뒷모습 걷기.png') @(0, 18, 22, 26, 30) `
  'rim,helmet,cloth,helmet,rim,skin,helmetHi,cloth,helmet,helmet,helmet,rim,helmet,cloth,hi,rim' $shRefLab 'helmet:-9:0:0;helmetHi:-5:0:0'
$shFront = { param($c) $t = $mShF.Apply($c); $r = & $redShield $t; $t.Dispose(); $r }
$shBack = { param($c) $t = $mShB.Apply($c); $r = & $redShield $t; $t.Dispose(); $r }
}
if (Want 'Clubman') {
# 몽둥이병: 앞·뒤는 옷이 밝은 황토색, 머리·피부가 밝고, 머리띠가 더 선명한 빨강 → 옆의 짙은 갈색 옷, 주황빛 피부로.
# 옷은 옆모습이 얼룩이 더 빽빽해서 평균만 맞추면 덜 어두워 보이므로 dL -12 더.
$clRef = @(0, 21, 24, 27, 30, 33)
$clRefLab = 'hair,skinD,lower,club,hairH,hairD,red,red,redD,skinD,tunic,skin,skin,tunic,skin,skinD'
$mClF = New-DirMatch (Join-Path $dl '몽둥이병 걷기.png') $clRef (Join-Path $dl '몽둥이병 앞모습 걷기.png') @(10, 13, 16, 19, 22) `
  'tunic,club,hair,red,tunic,skin,hair,skin,hairH,redD,skinD,skinD,club,lower,hairD,lower' $clRefLab 'tunic:-12:0:-2'
$mClB = New-DirMatch (Join-Path $dl '몽둥이병 걷기.png') $clRef (Join-Path $dl '몽둥이병 뒷모습 걷기.png') @(13, 15, 18, 21, 24, 27) `
  'hair,red,lower,lower,hairD,hairH,club,skinD,redD,red,skin,tunic,tunic,hairD,red,hair' $clRefLab 'tunic:-12:0:-2'
}
if (Want 'Archer') {
# 궁수: 앞·뒤는 두건·망토·바지가 더 빨간 자주색 → 옆의 보랏빛 자주색으로. 활은 거의 같아서 뒤만 살짝.
$arRef = @(0, 15, 18, 21, 24, 27)
$arRefLab = 'hood,skin,leather,hoodIn,hairD,hood,metal,metal,hairD,skinD,maroonD,tunic,skin,tunic,-,metalD'
$mArF = New-DirMatch (Join-Path $dl '궁수 걷기.png') $arRef (Join-Path $dl '궁수 앞모습 걷기.png') @(18, 20, 22, 26, 28, 30) `
  'hoodIn,skinD,hood,tunic,metal,skin,-,maroonD,hood,hairD,leather,skin,leather,metalD,hoodIn,maroonD' $arRefLab
$mArB = New-DirMatch (Join-Path $dl '궁수 걷기.png') $arRef (Join-Path $dl '궁수 뒷모습 걷기.png') @(4, 6, 8, 11, 13, 15) `
  'hood,skin,bow,tunic,metal,-,metalD,tunic,hood,-,leather,tunic,hood,bow,tunic,tunic' $arRefLab 'bow:-2:-3:-3;hood:-2:-3:0'
}

if (Want 'Shieldman') {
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
$null = Cut-Anim $front (13..26) $k 'Humans\Shieldman' 'Shieldman_FrontWalk_' 0 -outline -pivotX 613 -prepare $shFront -anchorCell 26

# ---------- 방패병 뒷모습 걷기 (화면 위로 걸어갈 때) ----------
# 18~33번 = 한 바퀴(16프레임). 기준점 x = 633: 한 바퀴 동안 발 위치의 평균
$back = Join-Path $dl '방패병 뒷모습 걷기.png'
$null = Cut-Anim $back (@(0) + (18..33)) $k 'Humans\Shieldman' 'Shieldman_BackWalk_' 0 -outline -pivotX 633 -prepare $shBack

# ---------- 방패병 공격 (방패 든 손으로 밀치기) ----------
# 0번은 걷기 0번과 같은 자세지만 1번부터 땅선이 12px 아래(633)라서, 0번은 쓰지 않고 1번을 기준(서 있는 자세 = 대기)으로 삼는다.
# 1~7번 = 몸을 뒤로 당기는 준비, 8~10번 = 방패로 밀기(10번이 가장 멀리), 11~13번 = 버티기. 14번부터는 13번과 같은 그림.
# 돌아오는 동작은 시트에 없어서 HumanBuilder에서 8 → 7 → 2 → 1 순서로 거꾸로 돌린다.
# 기준점 x = 588: 1번 프레임 두 발(524, 653)의 가운데 = 걷기 기준점과 같다
$attack = Join-Path $dl '방패병 공격.png'
$null = Cut-Anim $attack (1..13) $k 'Humans\Shieldman' 'Shieldman_NewAttack_' 0 -outline -pivotX 588 -prepare $redShield -anchorCell 1
}

if (Want 'Clubman') {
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
$null = Cut-Anim (Join-Path $dl '몽둥이병 앞모습 걷기.png') (10..22) $kcFB 'Humans\Clubman' 'Clubman_FrontWalk_' 0 -outline -pivotX 632 -anchorCell 12 -prepare { param($c) $mClF.Apply($c) }
# 뒤: 13~27번에서 16번(15번과 거의 같음)을 뺀 14프레임. 땅선 = 19번.
$null = Cut-Anim (Join-Path $dl '몽둥이병 뒷모습 걷기.png') (@(13, 14, 15) + (17..27)) $kcFB 'Humans\Clubman' 'Clubman_BackWalk_' 0 -outline -pivotX 641 -anchorCell 19 -prepare { param($c) $mClB.Apply($c) }

# 공격: 0 서기 → 3~11 몽둥이를 머리 뒤로 → 14 내려침 → 15 맞는 순간 → 16~21 버팀 → 23~27 돌아옴 → 30 서기.
# 12~16번에는 Ether가 그린 올리브색 잔상이 있다. 14~16번은 색으로 지우고(잔상 없는 프레임은 옷 픽셀 130~230개만 걸리므로 400개 넘을 때만),
# 지워도 머리 위에 흔적이 남는 12~13번은 쓰지 않는다 (11 → 14로 바로 내려침).
$desmear = { param($c) $n = 0; $r = [Smear]::Remove($c, [ref]$n)
  if ($n -gt 400) { $kept = [Cleaner]::KeepMain($r, 0.05); $r.Dispose(); return $kept }
  $r.Dispose(); return $c.Clone() }
$null = Cut-Anim (Join-Path $dl '몽둥이병 공격.png') @(0, 3, 5, 7, 9, 11, 14, 15, 16, 17, 19, 21, 23, 25, 27, 30) $kc 'Humans\Clubman' 'Clubman_NewAttack_' 0 -outline -pivotX 635 -prepare $desmear
}

if (Want 'Archer') {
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
$null = Cut-Anim (Join-Path $dl '궁수 앞모습 걷기.png') (@(18..23) + (25..30)) $ka 'Humans\Archer' 'Archer_FrontWalk_' 0 -outline -pivotX 626 -anchorCell 27 -prepare { param($c) $mArF.Apply($c) }
# 뒤: 4~17번에서 10·17번(바로 앞 프레임과 거의 같음)을 뺀 12프레임. 땅선 = 11번.
$null = Cut-Anim (Join-Path $dl '궁수 뒷모습 걷기.png') (@(4..9) + (11..16)) $ka 'Humans\Archer' 'Archer_BackWalk_' 0 -outline -pivotX 643 -anchorCell 11 -prepare { param($c) $mArB.Apply($c) }

# 공격: 0 서기 → 3~6 화살통에서 화살 꺼내기 → 8~10 시위에 걸기 → 12~16 당기기 → 20·23 겨누기 → 25 쏨 → 27~34 서기로.
# 24번은 놓은 화살이 아직 활에 붙어 있어서 빼고, 25·26번의 날아가는 화살은 지운다(게임이 화살을 따로 쏜다; keepMain 0.1).
$null = Cut-Anim (Join-Path $dl '궁수 공격.png') @(0, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 23, 25, 27, 30, 34) $ka 'Humans\Archer' 'Archer_NewAttack_' 0.1 -outline -pivotX 622
}

# ======================================================================================
# 2026-12-15 검병·창병·총병 (각 Ether 시트 4장). 배율 = 옆 걷기 0번 키 56px (위 병종과 같은 규칙).
# 앞·뒤가 옆보다 크게 그려진 시트는 "머리 꼭대기~발" 키(무기 빼고)를 옆에 맞춰 줄인다.
# 기준점 x = 한 바퀴 동안 땅에 닿은 발 가운데의 평균. 공격 0번 = 걷기 0번과 같은 그림이라 공격도 걷기와 같은 x.
# 보폭 = 디딘 발이 내려앉은 곳에서 다른 발이 내려앉을 때까지 뒤로 간 거리 (한 바퀴 합 / 프레임 수).
# ======================================================================================
if (Want 'Swordsman') {
# ---------- 검병 (옛 픽셀 검병 Swordsman_Walk_/Attack_을 바꾼다) ----------
# 세 방향 키가 499~503px로 같아서 한 배율.
$sw = Join-Path $dl '검병 걷기.png'
$ks = Get-Scale $sw 0 56
# 옆 걷기: 19~31번 = 한 바퀴(13프레임, 32번이 19번과 같다). 땅선 = 0번.
$null = Cut-Anim $sw (@(0) + (19..31)) $ks 'Humans\Swordsman' 'Swordsman_NewWalk_' 0 -outline -pivotX 601
# 디딘 발: 18→25번에 150px, 25→31번에 146px = 13프레임에 296px → 프레임당 22.8px
"sword  scale {0:N4}  stride {1:N5} units/frame" -f $ks, (22.8 * $ks / 128)
# 앞: 17~30번에서 24번(23번과 거의 같음)을 뺀 13프레임. 땅선 = 19번.
$null = Cut-Anim (Join-Path $dl '검병 앞으로 걷기.png') (@(17..23) + (25..30)) $ks 'Humans\Swordsman' 'Swordsman_FrontWalk_' 0 -outline -pivotX 628 -anchorCell 19
# 뒤: 18~29번(한 바퀴 12프레임)에서 21·27번(바로 앞 프레임과 거의 같음)을 뺀 10프레임. 땅선 = 18번.
$null = Cut-Anim (Join-Path $dl '검병 뒤로 걷기.png') @(18, 19, 20, 22, 23, 24, 25, 26, 28, 29) $ks 'Humans\Swordsman' 'Swordsman_BackWalk_' 0 -outline -pivotX 635 -anchorCell 18
# 공격: 0 서기 → 3·5 칼 들기 → 7~11 머리 뒤로 → 12·13 뒤로 젖힘 → 16 내려벰(맞는 순간) → 18·20 버팀 → 22~26 돌아옴 → 28 서기.
# 13~17번에는 Ether가 그린 흰 잔상이 있다. 14·15·17번은 잔상이 투구·칼날 선 위에 겹쳐서 지우면 그림까지 먹히므로 쓰지 않고
# (13 → 16으로 한 번에 내려벤다), 잔상이 몸과 떨어진 13·16번만 지운다 (sheet_lib.ps1의 Trail, 남은 부스러기는 KeepMain).
$swTrail = { param($c, $i)
  if ($i -ne 13 -and $i -ne 16) { return $c.Clone() }
  $n = 0; $t = [Trail]::Remove($c, [ref]$n); $kept = [Cleaner]::KeepMain($t, 0.05); $t.Dispose(); return $kept }
$null = Cut-Anim (Join-Path $dl '검병 공격.png') @(0, 3, 5, 7, 9, 11, 12, 13, 16, 18, 20, 22, 24, 26, 28) $ks 'Humans\Swordsman' 'Swordsman_NewAttack_' 0 -outline -pivotX 601 -prepare $swTrail
}

if (Want 'Spearman') {
# ---------- 창병 (새 병종) ----------
$spw = Join-Path $dl '창병 걷기.png'
$kp = Get-Scale $spw 0 56
# 옆 걷기: 17~30번 = 한 바퀴(14프레임, 31번이 17번과 같다). 땅선 = 0번.
$null = Cut-Anim $spw (@(0) + (17..30)) $kp 'Humans\Spearman' 'Spearman_NewWalk_' 0 -outline -pivotX 584
# 디딘 발: 18→25번에 128px, 25→32번에 130px = 14프레임에 258px → 프레임당 18.4px
"spear  scale {0:N4}  stride {1:N5} units/frame" -f $kp, (18.4 * $kp / 128)
# 앞·뒤는 옆보다 크게 그려져 있다 (머리 꼭대기~발: 옆 501px, 앞 591px, 뒤 547px) → 그만큼 줄여서 방향이 바뀌어도 같은 키로.
# 앞: 19~34번 = 한 바퀴(16프레임). 땅선 = 20번.
$null = Cut-Anim (Join-Path $dl '창병 앞으로 걷기.png') (19..34) ($kp * 501 / 591) 'Humans\Spearman' 'Spearman_FrontWalk_' 0 -outline -pivotX 638 -anchorCell 20
# 뒤: 2~17번에서 11번(10번과 거의 같음)을 뺀 15프레임. 땅선 = 8번.
$null = Cut-Anim (Join-Path $dl '창병 뒤로 걷기.png') (@(2..10) + (12..17)) ($kp * 501 / 547) 'Humans\Spearman' 'Spearman_BackWalk_' 0 -outline -pivotX 642 -anchorCell 8
# 공격(찌르기): 0 서기 → 1·2 창 내리기 → 3·5 겨누며 한 발 → 6 뒤로 당김 → 7·8 내지름 → 9 다 뻗음(맞는 순간) → 12·15 버팀
#   → 17~20 거둠 → 22 서기. 9~16번은 같은 그림이라 12·15만.
# 창을 눕힌 3~17번은 창 뒤끝이 등 뒤로 길게 나온다(걸을 때 든 창보다 길어 보임) → 몸 뒤 40px만 남기고 자른다 (sheet_lib.ps1의 SpearTrim).
$spButt = { param($c, $i)
  if ($i -lt 3 -or $i -gt 17) { return $c.Clone() }
  return [SpearTrim]::Butt($c, 40, 560) }
$null = Cut-Anim (Join-Path $dl '창병 공격.png') @(0, 1, 2, 3, 5, 6, 7, 8, 9, 12, 15, 17, 18, 19, 20, 22) $kp 'Humans\Spearman' 'Spearman_NewAttack_' 0 -outline -pivotX 584 -prepare $spButt
}

if (Want 'Gunman') {
# ---------- 총병 (궁수 그림을 칠해 쓰던 것을 바꾼다) ----------
$gw = Join-Path $dl '총병 걷기.png'
$kg = Get-Scale $gw 0 56
# 옆 걷기: 16~30번 = 한 바퀴(15프레임, 31번이 16번과 같다). 33·34번은 눈을 감은 프레임이라 이 구간을 쓴다. 땅선 = 0번.
$null = Cut-Anim $gw (@(0) + (16..30)) $kg 'Humans\Gunman' 'Gunman_NewWalk_' 0 -outline -pivotX 592
# 디딘 발: 10→17번에 121px, 17→25번에 128px = 15프레임에 249px → 프레임당 16.6px
"gun    scale {0:N4}  stride {1:N5} units/frame" -f $kg, (16.6 * $kg / 128)
# 앞·뒤는 옆보다 약 3% 크게 그려져 있다 (머리 꼭대기~발: 옆 505px, 앞·뒤 519px).
$kgFB = $kg * 505 / 519
# 앞: 18~33번 = 한 바퀴(16프레임). 눈 감은 14·15번은 이 구간 밖. 땅선 = 21번.
$null = Cut-Anim (Join-Path $dl '총병 앞으로 걷기.png') (18..33) $kgFB 'Humans\Gunman' 'Gunman_FrontWalk_' 0 -outline -pivotX 635 -anchorCell 21
# 뒤: 18~30번(한 바퀴 13프레임)에서 28번(27번과 거의 같음)을 뺀 12프레임. 땅선 = 24번.
$null = Cut-Anim (Join-Path $dl '총병 뒤로 걷기.png') (@(18..27) + (29, 30)) $kgFB 'Humans\Gunman' 'Gunman_BackWalk_' 0 -outline -pivotX 640 -anchorCell 24
# 공격(사격): 0 서기 → 2~6 총을 들어 겨눔 → 7·10·13 조준 → 16 쏨(맞는 순간) → 18 반동 → 20·22 버팀 → 24·26 내림 → 28 서기.
# 17번은 16번에 총구 섬광만 더한 그림이라 16번을 쏘는 프레임으로 쓴다 (섬광·총알은 게임이 그린다: Projectile.straight).
# 18번 총구 앞의 작은 연기 점은 keepMain 0.05로 지운다.
$null = Cut-Anim (Join-Path $dl '총병 공격.png') @(0, 2, 3, 4, 5, 6, 7, 10, 13, 16, 18, 20, 22, 24, 26, 28) $kg 'Humans\Gunman' 'Gunman_NewAttack_' 0.05 -outline -pivotX 592
}
