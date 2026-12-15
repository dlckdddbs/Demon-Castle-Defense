#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle
{
    // 12/15 fx: 이펙트를 눈으로 확인하는 사진 모음 (합격/불합격 검사 없음).
    //   탑마다 인간을 붙잡아 두고, 1배속으로 확대 연속 사진을 찍는다 (_fx_<이름>_00.png ...). 끝에 8탑 전체 화면 한 장.
    public partial class PlaytestDriver
    {
        IEnumerator FxLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            if (shot == "") { Log("fx needs -playtestShot"); Log("done fx"); yield break; }
            stage.AddGold(100000);
            string[] ids = { "skeleton_archer", "mage", "skull_catapult", "poison_mushroom", "slime_nest", "golem_altar", "undead_crypt", "spider_nest" };
            var all = ids.Select(LoadTower).ToList();
            stage.DevSetDeck(all);
            TowerData archerD = all[0], mageD = all[1], catD = all[2], mushD = all[3], slimeD = all[4], cryptD = all[6], spiderD = all[7];

            HumanData club = LoadHuman("clubman");
            HumanData tank = Clone(club, "tank", 3000);
            PathRoute route = stage.Map.routes[0];
            BuildSlot A = stage.Map.slots.Where(s => Along(route, s.transform.position) > 3f)
                .OrderBy(s => route.DistanceTo(s.transform.position)).First();
            float s0 = Along(route, A.transform.position);
            HumanUnit Put(HumanData d, float at)
            {
                HumanUnit h = stage.DevSpawn(d, 0, at);
                h.ApplyStatus(StatusKind.Bind, 1f, 300f);
                return h;
            }
            Vector2 slotPos = A.transform.position;
            Vector2 road = route.GetPoint(0);
            {
                HumanUnit probe = Put(tank, s0);
                road = probe.transform.position;
                ClearHumans(stage);
            }
            Vector2 mid = Vector2.Lerp(slotPos, road, 0.5f) + new Vector2(0f, 0.25f);
            string Tag(string name) => "fx_" + name;
            GameSpeed.SetSpeed(1f);
            yield return new WaitForSeconds(0.6f);   // 죽은 시험용 인간이 사라질 때까지

            // 짓기 먼지 + 마법탄
            BuildAt(stage, A, mageD);
            yield return ZoomBurst(shot, Tag("build"), slotPos + Vector2.up * 0.3f, 4, 0.08f, 1.2f);
            HumanUnit hit = Put(tank, s0);
            yield return ZoomBurst(shot, Tag("mage"), mid, 16, 0.07f, 1.4f);
            // 맞을 때 하얗게 번쩍 (0.07초): 직접 때리고 바로 찍는다 → 번쩍 / 0.04초 뒤 / 0.08초 뒤(원래 색)
            for (int k = 0; k < 2 && hit != null && hit.IsAlive; k++)
            {
                hit.TakeDamage(1, true);
                Check("fx-flash-shader", FxArt.Silhouette != null && FxArt.Silhouette.shader.isSupported);
                yield return ZoomBurst(shot, Tag("flash" + k), road + Vector2.up * 0.3f, 3, 0.04f, 0.7f);
                yield return new WaitForSeconds(0.3f);
            }
            // 강화 빛
            stage.TryUpgrade(A.Tower, TowerUpgradePath.Gold);
            yield return ZoomBurst(shot, Tag("upgrade"), slotPos + Vector2.up * 0.3f, 4, 0.1f, 1.2f);
            ClearHumans(stage);

            // 연쇄 번개 (마법사 진화 B)
            var mage = BuildAt(stage, A, mageD);
            EvolveTo(stage, mage, TowerData.BranchB);
            Put(tank, s0 - 0.5f); Put(tank, s0); Put(tank, s0 + 0.5f);
            yield return ZoomBurst(shot, Tag("chain"), mid, 16, 0.07f, 1.6f);
            ClearHumans(stage);

            // 투석기 착지
            BuildAt(stage, A, catD);
            Put(tank, s0);
            yield return ZoomBurst(shot, Tag("catapult"), mid, 36, 0.08f, 1.6f);
            ClearHumans(stage);

            // 독버섯 독 안개 (사거리 3칸 원 전체가 보이게 넓게) + 독 걸린 인간 발밑 안개
            BuildAt(stage, A, mushD);
            Put(tank, s0 - 0.3f); Put(tank, s0 + 0.3f);
            yield return ZoomBurst(shot, Tag("mushroom"), slotPos, 22, 0.1f, 3.4f);
            yield return ZoomBurst(shot, Tag("poisoned"), road + Vector2.up * 0.3f, 6, 0.15f, 0.8f);
            ClearHumans(stage);

            // 슬라임 자폭 (나와서 뛰어오르기까지 기다린다)
            BuildAt(stage, A, slimeD);
            yield return new WaitForSeconds(1.5f);
            Put(tank, s0);
            yield return ZoomBurst(shot, Tag("slime"), mid, 24, 0.1f, 1.6f);
            ClearHumans(stage);

            // 거미 고치
            BuildAt(stage, A, spiderD);
            Put(tank, s0);
            yield return ZoomBurst(shot, Tag("spider"), mid, 12, 0.1f, 1.4f);
            ClearHumans(stage);

            // 유령불 → 불타는 인간 → 죽으면 연기 + 하수인 일어남
            BuildAt(stage, A, cryptD);
            HumanUnit burn = Put(tank, s0);
            yield return ZoomBurst(shot, Tag("crypt"), mid, 16, 0.08f, 1.5f);
            for (float t = 0f; t < 4f && burn != null && burn.BurnTimeLeft <= 0f; t += Time.deltaTime) yield return null;
            // 몸 전체가 타는 유령불 확대
            if (burn != null) yield return ZoomBurst(shot, Tag("burn"), (Vector2)burn.transform.position + Vector2.up * 0.3f, 10, 0.1f, 0.7f);
            if (burn != null && burn.IsAlive) burn.TakeDamage(999999, true);
            yield return ZoomBurst(shot, Tag("raise"), road + Vector2.up * 0.3f, 10, 0.08f, 1.2f);
            // 일어난 하수인 (등 뒤 푸른 불)
            GolemUnit minion = FindObjectsByType<GolemUnit>(FindObjectsSortMode.None).FirstOrDefault(g => g.isMinion && g.IsAlive);
            if (minion != null) yield return ZoomBurst(shot, Tag("minion"), (Vector2)minion.transform.position + Vector2.up * 0.3f, 4, 0.15f, 0.7f);

            // 팔기 먼지
            stage.TrySell(A.Tower);
            yield return ZoomBurst(shot, Tag("sell"), slotPos + Vector2.up * 0.3f, 4, 0.08f, 1.2f);
            ClearHumans(stage);

            // 8탑 전체 화면 (새 그림 자리 확인)
            var spots = stage.Map.slots.Where(s => s.IsEmpty).OrderBy(s => route.DistanceTo(s.transform.position)).Take(8).ToList();
            TowerData[] eight = { archerD, mageD, catD, mushD, slimeD, all[5], cryptD, spiderD };
            for (int i = 0; i < spots.Count && i < eight.Length; i++) BuildAt(stage, spots[i], eight[i]);
            yield return new WaitForSecondsRealtime(0.4f);
            // 12/15 밤: 시너지 알림 띠는 없앴다 → 8탑을 지어도 띠가 안 떠야 한다 (사진은 확인용으로 남긴다)
            Capture(shot.Replace(".png", "_fx_no_synergy_banner.png"), null, 1920, 1080);
            for (int i = 0; i < 10; i++) stage.DevSpawn(i % 3 == 0 ? LoadHuman("shieldman") : club, 0, 1f + i * 0.7f);
            yield return new WaitForSeconds(6f);
            Capture(shot.Replace(".png", "_fx_all.png"), null, 1920, 1080);
            yield return new WaitForSeconds(3f);
            Capture(shot.Replace(".png", "_fx_all2.png"), null, 1920, 1080);

            // 알림 띠: 웨이브 시작 → 승리 또는 패배(-fxDefeat) → 결과 창
            yield return new WaitForSeconds(1f);
            stage.StartNextWave();
            yield return new WaitForSecondsRealtime(0.4f);
            Capture(shot.Replace(".png", "_fx_banner_wave.png"), null, 1920, 1080);
            yield return new WaitForSecondsRealtime(1.5f);
            bool defeat = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fxDefeat") >= 0;
            stage.DevEndStage(!defeat);
            yield return new WaitForSecondsRealtime(0.45f);
            Capture(shot.Replace(".png", defeat ? "_fx_banner_lose.png" : "_fx_banner_win.png"), null, 1920, 1080);
            yield return new WaitForSecondsRealtime(0.5f);
            Capture(shot.Replace(".png", defeat ? "_fx_banner_lose2.png" : "_fx_banner_win2.png"), null, 1920, 1080);
            yield return new WaitForSecondsRealtime(1.4f);
            Capture(shot.Replace(".png", "_fx_result.png"), null, 1920, 1080);
            Log("done fx");
        }
    }
}
#endif
