#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle
{
    // 12/16 sacrifice: 골렘·슬라임 새 움직임(에테르)과 제물(거대 골렘, 거대 슬라임) 확인 + 확대 연속 사진.
    //   일반 골렘 대기·공격 → 준비 시간엔 제물 불가 → 웨이브 중 제단 제물 (솟음 → 걷기 → 내려찍기)
    //   → 슬라임 이동·터짐 → 둥지 제물 (웅크림 → 무리로 뛰어듦 → 터짐 + 둔화 + 점액) → 웨이브 끝 정리
    public partial class PlaytestDriver
    {
        IEnumerator SacrificeLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            if (shot == "") { Log("sacrifice needs -playtestShot"); Log("done sacrifice"); yield break; }
            stage.AddGold(100000);
            TowerData altarD = LoadTower("golem_altar"), nestD = LoadTower("slime_nest"), archerD = LoadTower("skeleton_archer");
            stage.DevSetDeck(new[] { altarD, nestD, archerD });
            HumanData club = LoadHuman("clubman");
            HumanData tank = Clone(club, "tank", 3000);
            PathRoute route = stage.Map.routes[0];
            var near = stage.Map.slots.Where(s => s.IsEmpty && Along(route, s.transform.position) > 3f)
                .OrderBy(s => route.DistanceTo(s.transform.position)).ToList();
            BuildSlot A = near[0];
            BuildSlot B = near.Skip(1).First(s => Vector2.Distance(s.transform.position, A.transform.position) > 2.5f);
            float sA = Along(route, A.transform.position), sB = Along(route, B.transform.position);
            GameSpeed.SetSpeed(1f);

            // ---------- 일반 골렘 ----------
            var altar = (GolemAltarTower)BuildAt(stage, A, altarD);
            for (float t = 0f; t < 4f && altar.Golem == null; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.6f);
            Check("golem-new-idle", altar.Golem != null && altar.Golem.idle != null && altar.Golem.idle.frames.Length == 36, "frames=" + (altar.Golem != null ? altar.Golem.idle.frames.Length : 0));
            Vector2 rally = altar.RallyPoint;
            yield return ZoomBurst(shot, "sac_golem_idle", rally + Vector2.up * 0.4f, 8, 0.25f, 1.0f);
            HumanUnit h1 = stage.DevSpawn(tank, 0, Mathf.Max(0.5f, Along(route, rally) - 2.2f));
            for (float t = 0f; t < 8f && !(altar.Golem != null && altar.Golem.Punching); t += Time.deltaTime) yield return null;
            int hp1 = h1 != null ? h1.Hp : 0;
            yield return ZoomBurst(shot, "sac_golem_attack", rally + Vector2.up * 0.4f, 20, 0.06f, 1.1f);
            Check("golem-new-attack-hits", h1 != null && h1.Hp < 3000, "hp=" + (h1 != null ? h1.Hp : -1) + " before=" + hp1);

            // ---------- 준비 시간엔 제물 불가 ----------
            Check("sac-prep-blocked", stage.State == StageState.Prep && !stage.CanSacrifice(altar), stage.SacrificeBlocker(altar));
            TowerBase archer = BuildAt(stage, near.Last(), archerD);
            Check("sac-archer-none", !stage.CanSacrifice(archer), stage.SacrificeBlocker(archer));
            stage.TrySell(archer);   // 남겨 두면 테스트 인간을 쏴서 피해 확인이 흐려진다

            // ---------- 웨이브 중 제단 제물 → 거대 골렘 ----------
            stage.DevStartEmptyWave();   // 인간을 내보내지 않는 웨이브 (테스트 인간만)
            yield return null;
            Check("sac-altar-can", stage.CanSacrifice(altar), stage.SacrificeBlocker(altar));
            // 메뉴의 제물 버튼 + 설명 (판매 반대편). 웨이브 시작 알림 띠가 걷힌 뒤에 찍는다
            yield return new WaitForSecondsRealtime(2.2f);
            yield return MenuShot(shot, A, "sac_menu_altar", true);
            Vector2 altarPos = altar.transform.position;
            bool ok = stage.TrySacrifice(altar);
            yield return null;
            var sac = Object.FindFirstObjectByType<GolemSacrifice>();
            Check("sac-altar-done", ok && altar == null && sac != null && sac.Rising, "ok=" + ok);
            Check("sac-slot-held", !A.IsEmpty && A.Reserved && !A.MarkerShown, "reserved=" + A.Reserved + " marker=" + A.MarkerShown);
            yield return ZoomBurst(shot, "sac_rise", altarPos + Vector2.up * 0.5f, 20, 0.13f, 1.4f);
            for (float t = 0f; t < 3f && sac != null && sac.Giant == null; t += Time.deltaTime) yield return null;
            GolemUnit giant = sac != null ? sac.Giant : null;
            Check("sac-giant-spawned", giant != null && giant.IsAlive && giant.slamRadius > 0f, "hp=" + (giant != null ? giant.MaxHp : 0));
            Check("sac-slot-freed", A.IsEmpty && A.MarkerShown);
            if (giant != null) yield return ZoomBurst(shot, "sac_giant_walk", (Vector2.Lerp(altarPos, rally, 0.5f)) + Vector2.up * 0.6f, 10, 0.15f, 1.4f);
            for (float t = 0f; t < 6f && giant != null && giant.Walking; t += Time.deltaTime) yield return null;
            Check("sac-giant-at-rally", giant != null && Vector2.Distance(giant.transform.position, rally) < 0.2f, giant != null ? F(giant.transform.position) + " rally=" + F(rally) : "none");
            // 무리 4명을 보내 내려찍기 (막힌 1~2명뿐 아니라 반경 안 모두 맞는지)
            float sr = Along(route, rally);
            var group = Enumerable.Range(0, 4).Select(i => stage.DevSpawn(tank, 0, Mathf.Max(0.3f, sr - 1.8f - i * 0.25f))).ToList();
            for (float t = 0f; t < 10f && giant != null && !giant.Punching; t += Time.deltaTime) yield return null;
            yield return ZoomBurst(shot, "sac_giant_slam", rally + Vector2.up * 0.6f, 28, 0.07f, 1.6f);
            Capture(shot.Replace(".png", "_sac_full_giant.png"), null, 1920, 1080);
            int hurt = group.Count(g => g != null && g.Hp < 3000);
            Check("sac-giant-slam-aoe", giant != null && hurt >= 2, "hurt=" + hurt + " blocked=" + (giant != null ? giant.BlockedCount : -1));
            ClearHumans(stage);
            yield return new WaitForSeconds(0.5f);

            // ---------- 슬라임: 새 이동·터짐 ----------
            var nest = (SlimeNestTower)BuildAt(stage, B, nestD);
            yield return new WaitForSeconds(1.2f);
            var slime = Object.FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None).FirstOrDefault();
            if (slime != null) yield return ZoomBurst(shot, "sac_slime_move", (Vector2)slime.transform.position + Vector2.up * 0.25f, 14, 0.05f, 0.8f);
            Check("slime-new-move", slime != null && slime.move != null && slime.move.frames.Length == 36);
            HumanUnit bait = stage.DevSpawn(tank, 0, sB);
            bait.ApplyStatus(StatusKind.Bind, 1f, 30f);
            yield return ZoomBurst(shot, "sac_slime_burst", Vector2.Lerp(nest.transform.position, bait.transform.position, 0.6f), 24, 0.07f, 1.4f);
            ClearHumans(stage);
            yield return new WaitForSeconds(0.5f);

            // ---------- 둥지 제물 → 거대 슬라임 ----------
            Check("sac-nest-no-target", !stage.CanSacrifice(nest), stage.SacrificeBlocker(nest));
            yield return MenuShot(shot, B, "sac_menu_nest_off", false);   // 흐린 버튼 + "사거리 안에 인간이 없다"
            var lone = stage.DevSpawn(tank, 0, sB - 2.2f);
            var pack = Enumerable.Range(0, 5).Select(i => stage.DevSpawn(tank, 0, sB + 0.6f + i * 0.18f)).ToList();
            foreach (HumanUnit h in pack.Append(lone)) if (h != null) h.ApplyStatus(StatusKind.Bind, 1f, 30f);
            yield return null;
            Check("sac-nest-can", stage.CanSacrifice(nest), stage.SacrificeBlocker(nest));
            Vector2 nestPos = nest.transform.position;
            Vector2 packAt = pack[2].transform.position;
            ok = stage.TrySacrifice(nest);
            Check("sac-nest-done", ok && B.IsEmpty, "ok=" + ok);
            yield return ZoomBurst(shot, "sac_giant_slime", Vector2.Lerp(nestPos, packAt, 0.5f) + Vector2.up * 0.4f, 34, 0.06f, 2.2f);
            int packHurt = pack.Count(h => h != null && (!h.IsAlive || h.Hp < 3000));
            bool slowed = pack.Any(h => h != null && h.IsAlive && h.Status.Has(StatusKind.Slow));
            Check("sac-giant-slime-hits-pack", packHurt >= 4, "hurt=" + packHurt);
            Check("sac-giant-slime-slow", slowed);
            Check("sac-giant-slime-skips-lone", lone != null && lone.Hp == 3000, "lone hp=" + (lone != null ? lone.Hp : -1));
            Check("sac-pool", Object.FindFirstObjectByType<SlimePool>() != null);
            Capture(shot.Replace(".png", "_sac_full_slime.png"), null, 1920, 1080);

            // ---------- 웨이브 끝: 거대 골렘·점액이 사라진다 ----------
            stage.DevEndWave();
            ClearHumans(stage);
            for (float t = 0f; t < 3f && stage.State != StageState.Prep; t += Time.deltaTime) yield return null;
            Check("sac-wave-ended", stage.State == StageState.Prep, stage.State.ToString());
            yield return new WaitForSeconds(0.6f);
            Check("sac-waveend-clean", !GolemUnit.Active.Any(g => g != null && g.IsAlive) && Object.FindFirstObjectByType<GolemSacrifice>() == null
                && Object.FindFirstObjectByType<SlimePool>() == null && Object.FindFirstObjectByType<GiantSlimeLeap>() == null);
            Log("sacrifice summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done sacrifice");
        }

        // 자리를 골라 타워 메뉴를 띄우고 제물 버튼에 마우스를 올린 사진. armed = 한 번 눌러 "확인"이 된 모습도 찍는다
        IEnumerator MenuShot(string shot, BuildSlot slot, string tag, bool armed)
        {
            var input = Object.FindFirstObjectByType<WorldClickInput>();
            var actions = Object.FindFirstObjectByType<TowerActionsView>();
            if (input == null || actions == null) { Check(tag, false, "no input/menu"); yield break; }
            input.Select(slot);
            yield return new WaitForSecondsRealtime(0.3f);
            bool shown = actions.SacrificeChoice != null && actions.SacrificeChoice.gameObject.activeInHierarchy;
            Check(tag + "-button-shown", shown);
            if (shown)
            {
                var hover = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
                UnityEngine.EventSystems.ExecuteEvents.Execute(actions.SacrificeChoice.gameObject, hover, UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                yield return new WaitForSecondsRealtime(0.2f);
                Capture(shot.Replace(".png", "_" + tag + ".png"), null, 1920, 1080);
                if (armed)
                {
                    actions.SacrificeChoice.button.onClick.Invoke();   // 한 번 = 확인 (바치지는 않는다)
                    yield return new WaitForSecondsRealtime(0.2f);
                    Capture(shot.Replace(".png", "_" + tag + "_armed.png"), null, 1920, 1080);
                }
            }
            input.Select(null);
            yield return null;
        }
    }
}
#endif
