# Sheet cutter for the 4 enemy humans (walk + attack). Prints pivots to paste into HumanBuilder.
# Run with PowerShell 5.1; keep this file UTF-8 *with BOM* because of the Korean file names.
. "$PSScriptRoot\sheet_lib.ps1"
$h = "$dl\인간(적)"

# walk sheets repeat one 6-frame step cycle, so take the first 12 frames in a row (2 steps)
$walk = @(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11)
# attacks: wind-up → hit (cell 15 for club/sword, 11 for the shield bash, 19 for the bow) → recover
$swing = @(0, 3, 5, 7, 9, 11, 13, 14, 15, 16, 17, 19, 21, 24, 27, 31)
$bash  = @(0, 2, 4, 6, 7, 8, 9, 10, 11, 12, 13, 14, 16, 19, 23, 28)
$bow   = @(0, 3, 5, 7, 9, 11, 13, 15, 17, 18, 19, 20, 22, 25, 29, 33)

# scale: each soldier's walk frame 0 = target height at 2x (about 34 px on screen)
# last value: remove detached pieces from the attack (the archer's arrow already flying away — the game fires its own arrow)
foreach ($u in @(
    @('Clubman',   "$h\뭉둥이병 걷기.png", "$h\뭉둥이병 공격.png", 66, $swing, 0),
    @('Swordsman', "$h\검병 걷기.png",     "$h\검병 공격.png",     70, $swing, 0),
    @('Shieldman', "$h\방패병 걷기.png",   "$h\방패병공격.png",    70, $bash, 0),
    @('Archer',    "$h\궁수 걷기.png",     "$h\궁수 공격.png",     70, $bow, 0.1))) {
  $s = Get-Scale $u[1] 0 $u[3]
  [void](Cut-Anim $u[1] $walk $s ("Humans\" + $u[0]) ($u[0] + '_Walk_'))
  [void](Cut-Anim $u[2] $u[4] $s ("Humans\" + $u[0]) ($u[0] + '_Attack_') $u[5])
}
