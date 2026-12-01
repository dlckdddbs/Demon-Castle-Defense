# Sheet cutter for phase 2 (slime nest, slime, golem altar, golem). Prints pivots to paste into SummonBuilder.
# Run with PowerShell 5.1; keep this file UTF-8 *with BOM* because of the Korean file names.
. "$PSScriptRoot\sheet_lib.ps1"

# --- slime (reference: move sheet frame 0, 40 px tall at 2x = 20 px on screen) ---
$slimeMove = "$dl\슬라임\슬라임 이동.png"; $slimeAtk = "$dl\슬라임\슬라임 공격(자폭).png"
$s = Get-Scale $slimeMove 0 40
[void](Cut-Anim $slimeMove @(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 14, 16) $s 'Slime' 'Slime_Move_')
$atk = Cut-Anim $slimeAtk @(0, 2, 4, 6, 8, 10, 12, 14, 16, 17, 18, 20, 22, 24, 26, 28) $s 'Slime' 'Slime_Attack_'
# where the splat lands (frame 17), relative to the slime's feet, in Unity units (PPU 128)
$sheet = New-Object System.Drawing.Bitmap($slimeAtk); $c17 = [Cutter]::Cell($sheet, 17); $b17 = [Cutter]::Bounds($c17); $c17.Dispose(); $sheet.Dispose()
$a = $atk.anchor
# in-place burst (slime flies to the target in code, then this plays where it lands): squash 10-13, pop 14-17, drops, puddle
[void](Cut-Anim "$dl\슬라임\슬라임 자폭(제자리).png" @(10, 12, 13, 14, 15, 16, 17, 18, 20, 22, 24, 26, 28, 30, 32, 34, 35) $s 'Slime' 'Slime_Burst_')
"slime impact offset: new Vector2({0:F3}f, {1:F3}f)" -f ((($b17.X + $b17.Width / 2.0) - ($a.X + $a.Width / 2.0)) * $s / 128), (($a.Bottom - ($b17.Y + $b17.Height / 2.0)) * $s / 128)

# --- golem (reference: idle frame 0, 104 px at 2x) ---
$golemIdle = "$dl\골렘\골렘 대기.png"; $golemMove = "$dl\골렘\골렘 이동.png"
$s = Get-Scale $golemIdle 0 104
[void](Cut-Anim $golemIdle @(0, 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33) $s 'Golem' 'Golem_Idle_')
[void](Cut-Anim $golemMove @(6, 8, 10, 12, 14, 16, 18, 20, 22) $s 'Golem' 'Golem_Move_')
[void](Cut-Anim "$dl\골렘\골렘 공격.png" @(0, 3, 5, 7, 9, 11, 13, 14, 15, 16, 17, 19, 21, 24, 28, 32) $s 'Golem' 'Golem_Attack_')

# --- slime nest (reference: summon frame 0, 132 px at 2x = 66 px like the archer tower) ---
$nest = "$dl\슬라임\슬라임 소환.png"
$s = Get-Scale $nest 0 132
[void](Cut-Anim $nest @(0, 1, 2, 3, 4, 6, 8, 10, 12, 14, 16, 18, 20, 23, 27, 31) $s 'SlimeNest' 'Nest_')

# --- golem altar (reference: idle frame 0, 132 px at 2x) ---
$altarIdle = "$dl\골렘\골렘 제단(대기).png"; $altarSummon = "$dl\골렘\골렘 제단(소환).png"
$s = Get-Scale $altarIdle 0 132
[void](Cut-Anim $altarIdle @(0, 4, 9, 13, 18, 22, 27, 31) $s 'GolemAltar' 'Altar_Idle_')
[void](Cut-Anim $altarSummon @(0, 6, 10, 12, 13, 14, 15, 16, 17, 19, 22, 28) $s 'GolemAltar' 'Altar_Summon_')
