#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle
{
    // content: 스테이지 5개, 마왕 간부 3명, 덱 시너지 4개, 마왕 연구 (12/14)
    public partial class PlaytestDriver
    {
        static GeneralData LoadGeneral(string id) =>
            AssetDatabase.FindAssets("t:GeneralData", new[] { "Assets/_Project/Data/Generals" })
                .Select(g => AssetDatabase.LoadAssetAtPath<GeneralData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(g => g != null && g.id == id);

        static void ClearSlots(StageManager stage)
        {
            foreach (BuildSlot s in stage.Map.slots)
            {
                TowerBase t = s.Tower;
                if (t == null) continue;
                s.SetTower(null);
                Object.Destroy(t.gameObject);
            }
        }

        IEnumerator ContentLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            PlayerProfile profile = SaveService.Profile;   // 테스트 중엔 저장 안 됨 (SaveService.Suspended)
            profile.research.Clear();
            stage.AddGold(100000);

            // ---------- 스테이지 5개 ----------
            StageData[] stages = AssetDatabase.FindAssets("t:StageData", new[] { "Assets/_Project/Data/Stages" })
                .Select(g => AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null).OrderBy(s => s.stageNumber).ToArray();
            Check("stages-5", stages.Select(s => s.stageNumber).SequenceEqual(new[] { 1, 2, 3, 4, 5 }), string.Join(",", stages.Select(s => s.stageNumber)));
            Check("stages-valid", stages.All(s => s.mapPrefab == stages[0].mapPrefab && s.waves.Count >= 5 && s.loot.Count > 0
                && s.waves.All(w => w.groups.Count > 0 && w.groups.All(g => g.human != null && g.count > 0))));
            int[] totals = stages.Select(s => s.waves.Sum(w => w.groups.Sum(g => g.count))).ToArray();
            bool rising = true;
            for (int i = 1; i < totals.Length; i++) rising &= totals[i] > totals[i - 1];
            Check("stages-get-bigger", rising, "humans=" + string.Join(",", totals));
            HumanData gunner = LoadHuman("gunman"), eliteH = LoadHuman("elite_shieldman");
            Check("humans-new", gunner != null && gunner.ranged && gunner.dropItem != null && gunner.dropItem.id == "gun"
                && eliteH != null && eliteH.elite && eliteH.sizeScale > 1f && eliteH.dropChance >= 1f,
                "gun=" + (gunner != null && gunner.dropItem != null ? gunner.dropItem.id : "-"));
            Check("humans-drops", LoadHuman("footman").dropItem?.id == "sword" && LoadHuman("archer").dropItem?.id == "bow" && LoadHuman("shieldman").dropItem?.id == "shield");
            var saved = new List<int>(profile.clearedStages);
            profile.clearedStages.Clear();
            Check("stages-demo-open", stages.All(s => LobbyUI.IsUnlocked(s, profile)));
            profile.clearedStages.Add(1);
            Check("stages-demo-stay-open", stages.All(s => LobbyUI.IsUnlocked(s, profile)));
            profile.clearedStages.Clear();
            profile.clearedStages.AddRange(saved);

            // ---------- 마왕 간부 ----------
            GeneralData eye = LoadGeneral("demon_eye"), necro = LoadGeneral("necromancer"), knight = LoadGeneral("black_knight");
            Check("generals-3", eye != null && necro != null && knight != null && eye.unlockStage == 1 && necro.unlockStage == 2 && knight.unlockStage == 3
                && eye.prefab != null && necro.prefab != null && knight.prefab != null);
            string[] ids = { "skeleton_archer", "mage", "skull_catapult", "poison_mushroom", "slime_nest", "golem_altar", "undead_crypt", "spider_nest" };
            var all = ids.Select(LoadTower).ToList();
            stage.DevSetDeck(all);
            TowerData archerD = all[0], mageD = all[1], catD = all[2], mushD = all[3], slimeD = all[4], golemD = all[5], cryptD = all[6], spiderD = all[7];

            // 서로 2.3칸 안인 자리 A·B, B에서 4.2칸 넘게 떨어진 자리 C (간부 원 3.5칸 밖)
            BuildSlot[] slots = stage.Map.slots;
            BuildSlot A = null, B = null, C = null;
            foreach (BuildSlot a in slots)
            {
                BuildSlot b = slots.Where(s => s != a && Vector2.Distance(s.transform.position, a.transform.position) <= 2.3f)
                    .OrderBy(s => Vector2.Distance(s.transform.position, a.transform.position)).FirstOrDefault();
                BuildSlot c = b == null ? null : slots.FirstOrDefault(s => s != a && Vector2.Distance(s.transform.position, b.transform.position) > 4.2f);   // 간부(B) 원 밖
                if (b != null && c != null) { A = a; B = b; C = c; break; }
            }
            Log("content slots A=" + A?.name + " B=" + B?.name + " C=" + C?.name);
            if (A == null) { Check("content-slots", false); Log("done content"); yield break; }

            if (GeneralData.BattleEnabled)
            {
                stage.SetupGeneral(null);
                Check("no-general-no-option", stage.GeneralPlace == null && stage.BuildOptions.Count == 8);
                stage.SetupGeneral(eye);
                Check("eye-option", stage.CanPlaceGeneral && stage.BuildOptions.Contains(stage.GeneralPlace) && stage.GeneralPlace.buildCost == 0);
                TowerBase near = BuildAt(stage, A, archerD);
                TowerBase far = BuildAt(stage, C, archerD);
                int baseDmg = near.Damage;
                int gold = stage.Gold;
                Check("eye-place", stage.TryBuild(B, stage.GeneralPlace) && B.Tower is GeneralTower && stage.Gold == gold && !stage.CanPlaceGeneral
                    && !stage.BuildOptions.Contains(stage.GeneralPlace));
                Check("eye-aura", near.Damage == Mathf.RoundToInt(archerD.damage * 1.2f) && far.Damage == baseDmg, "near=" + near.Damage + " far=" + far.Damage + " base=" + baseDmg);
                BuildSlot other = slots.First(s => s.IsEmpty);
                Check("eye-only-one", !stage.TryBuild(other, stage.GeneralPlace));
                Check("eye-recall", stage.CanSell(B.Tower) && stage.SellValue(B.Tower) == 0 && stage.TrySell(B.Tower) && stage.Gold == gold);
                yield return null;
                Check("eye-recalled", B.IsEmpty && stage.CanPlaceGeneral && near.Damage == baseDmg, "dmg=" + near.Damage);
                Check("eye-move", stage.TryBuild(other, stage.GeneralPlace) && other.Tower is GeneralTower);
                stage.TrySell(other.Tower);
                yield return null;

                // 강령술사: 이미 나와 있는 골렘도 체력이 오른다
                stage.SetupGeneral(necro);
                var altar = (GolemAltarTower)BuildAt(stage, A, golemD);
                for (float t = 0f; altar.Golem == null && t < 8f; t += Time.deltaTime) yield return null;
                int golemHp0 = altar.Golem != null ? altar.Golem.MaxHp : -1;
                stage.TryBuild(B, stage.GeneralPlace);
                Check("necro-hp", altar.SummonHp == Mathf.RoundToInt(golemD.summonHp * 1.3f) && altar.Golem != null && altar.Golem.MaxHp == altar.SummonHp
                    && Mathf.Approximately(Buffs.RespawnTime(altar), 0.8f), "before=" + golemHp0 + " after=" + (altar.Golem != null ? altar.Golem.MaxHp : -1));
                stage.TrySell(B.Tower);
                yield return null;
                Check("necro-recalled", altar.Golem != null && altar.Golem.MaxHp == golemD.summonHp, "hp=" + (altar.Golem != null ? altar.Golem.MaxHp : -1));
                stage.TrySell(altar);
                yield return null;

                // 흑기사: 길로 나가 막고 싸우고, 쓰러지면 15초 뒤 다시
                stage.SetupGeneral(knight);
                stage.TryBuild(B, stage.GeneralPlace);
                var gt = (GeneralTower)B.Tower;
                for (float t = 0f; gt.Fighter == null && t < 3f; t += Time.deltaTime) yield return null;
                GolemUnit f = gt.Fighter;
                Check("knight-out", f != null && f.IsAlive && f.MaxHp == knight.fighterHp && (Vector2)f.transform.position == gt.RallyPoint && f.Owner == (IBlockerOwner)gt,
                    f != null ? "hp=" + f.MaxHp : "none");
                if (f != null)
                {
                    PathRoute route = stage.Map.routes[0];
                    float at = Along(route, gt.RallyPoint);
                    HumanData club = LoadHuman("clubman");
                    HumanUnit h1 = stage.DevSpawn(Clone(club, "kc1", 400), 0, Mathf.Max(0.2f, at - 1.6f));
                    HumanUnit h2 = stage.DevSpawn(Clone(club, "kc2", 400), 0, Mathf.Max(0.1f, at - 2.2f));
                    for (float t = 0f; f.BlockedCount < 2 && t < 8f; t += Time.deltaTime) yield return null;
                    Check("knight-blocks-2", f.BlockedCount == 2, "blocked=" + f.BlockedCount);
                    int hp1 = h1.Hp;
                    yield return WaitHit(h1, 4f);
                    Check("knight-hits", h1.Hp < hp1 || !h1.IsAlive, "lost=" + (hp1 - h1.Hp));
                    ClearHumans(stage);
                    f.TakeDamage(99999);
                    yield return new WaitForSeconds(1.5f);
                    Check("knight-respawn-wait", gt.Fighter == null || gt.Fighter != f);
                }
                stage.TrySell(B.Tower);
                yield return null;
                Check("knight-recall-dismiss", GolemUnit.Active.Count(g => g != null && g.IsAlive && g.Owner is GeneralTower) == 0);
                stage.SetupGeneral(null);
                ClearSlots(stage);
                yield return null;
            }
            else
            {
                foreach (GeneralData general in new[] { eye, necro, knight })
                {
                    stage.SetupGeneral(general);
                    Check("general-deck-only-" + general.id, stage.General == general && !stage.CanPlaceGeneral
                        && !stage.BuildOptions.Contains(stage.GeneralPlace) && !stage.TryBuild(B, stage.GeneralPlace) && B.IsEmpty);
                }
                stage.SetupGeneral(null);
            }
            // ---------- 덱 시너지 (12/15 밤 사용자: 두 타워가 덱에 있으면 켜진다, 짓지 않아도) ----------
            var archer = (ArcherTower)BuildAt(stage, slots[0], archerD);
            stage.DevSetDeck(new List<TowerData> { archerD, mageD, slimeD, golemD });   // 짝이 하나도 없는 덱
            yield return null;
            float interval0 = archer.AttackInterval;
            Check("synergy-off", !Buffs.IsOn(Synergy.DeathLegion) && !Buffs.IsOn(Synergy.RottenSlime) && !Buffs.IsOn(Synergy.CocoonHunt) && !Buffs.IsOn(Synergy.BlockAndCrush));
            stage.DevSetDeck(new List<TowerData> { archerD, cryptD, slimeD, mushD });   // 묘지·슬라임·독버섯은 덱에만 (아직 안 지음)
            yield return null;
            Check("synergy-deck-only", Buffs.IsOn(Synergy.DeathLegion) && Buffs.IsOn(Synergy.RottenSlime) && !Buffs.IsOn(Synergy.CocoonHunt)
                && Mathf.Abs(archer.AttackInterval - interval0 / 1.1f) < 0.001f, "interval " + interval0.ToString("F3") + "→" + archer.AttackInterval.ToString("F3"));
            stage.DevSetDeck(all);
            var crypt = (UndeadCryptTower)BuildAt(stage, slots[1], cryptD);
            yield return null;
            Check("synergy-death-legion", Buffs.IsOn(Synergy.DeathLegion) && Mathf.Abs(archer.AttackInterval - interval0 / 1.1f) < 0.001f && crypt.MaxMinions == cryptD.maxSummons + 1,
                "interval " + interval0.ToString("F3") + "→" + archer.AttackInterval.ToString("F3") + " max=" + crypt.MaxMinions);

            HumanData clubD = LoadHuman("clubman");
            BuildAt(stage, slots[2], slimeD);
            BuildAt(stage, slots[3], mushD);
            yield return null;
            HumanUnit slowed = stage.DevSpawn(Clone(clubD, "slowed", 500), 0, 1f);
            slowed.ApplyStatus(StatusKind.Slow, 0.3f, 10f);
            Check("synergy-rotten-slime", Buffs.IsOn(Synergy.RottenSlime) && Mathf.Approximately(Buffs.PoisonVs(slowed), 1.5f));

            var spiderT = BuildAt(stage, slots[4], spiderD);
            BuildAt(stage, slots[5], mageD);
            yield return null;
            Check("synergy-cocoon-hunt", Buffs.IsOn(Synergy.CocoonHunt) && Mathf.Approximately(Buffs.MageVs(slowed), 1f));

            var golemAltar = (GolemAltarTower)BuildAt(stage, slots[6], golemD);
            BuildAt(stage, slots[7], catD);
            yield return null;
            Check("synergy-block-crush-on", Buffs.IsOn(Synergy.BlockAndCrush) && Mathf.Approximately(Buffs.CatapultVs(slowed), 1f));
            ClearHumans(stage);
            // 거미 둥지가 시험용 인간을 고치로 감으면 골렘까지 못 걸어온다 (12/15 실패 원인): 막기 검사 전에 판다
            stage.TrySell(spiderT);
            for (float t = 0f; golemAltar.Golem == null && t < 8f; t += Time.deltaTime) yield return null;
            if (golemAltar.Golem != null)
            {
                PathRoute route = stage.Map.routes[0];
                float at = Along(route, golemAltar.RallyPoint);
                HumanUnit blockedH = stage.DevSpawn(Clone(clubD, "blocked", 2000), 0, Mathf.Max(0.1f, at - 1.4f));
                for (float t = 0f; blockedH.Blocker == null && t < 8f; t += Time.deltaTime) yield return null;
                Check("synergy-block-crush", blockedH.Blocker != null && Mathf.Approximately(Buffs.CatapultVs(blockedH), 1.3f),
                    "blocker=" + (blockedH.Blocker != null ? blockedH.Blocker.Owner?.GetType().Name : "null") + " alive=" + blockedH.IsAlive
                    + " cocoon=" + blockedH.IsCocooned + " pos=" + blockedH.transform.position.ToString("F2") + " rally=" + golemAltar.RallyPoint.ToString("F2")
                    + " golem=" + golemAltar.Golem.transform.position.ToString("F2") + " at=" + at.ToString("F2"));
            }
            ClearHumans(stage);
            Check("synergy-deck-list", Buffs.PossibleWith(all).Count == 4 && Buffs.PossibleWith(new[] { archerD, golemD, slimeD, mageD }).Count == 0);
            ClearSlots(stage);
            yield return null;

            // ---------- 마왕 연구 ----------
            var arc2 = BuildAt(stage, slots[0], archerD);
            int d0 = arc2.Damage;
            ResearchRules.SetLevel(profile, ResearchRules.TowerKey(archerD), 2);
            Check("research-damage", arc2.Damage == Mathf.RoundToInt(archerD.damage * 1.1f), d0 + "→" + arc2.Damage);
            EquipmentRules.SetCount(profile, archerD.modEquipment.id, 10);
            Check("research-up", ResearchRules.TryResearch(profile, archerD) && ResearchRules.TowerLevel(profile, archerD) == 3
                && EquipmentRules.Count(profile, archerD.modEquipment.id) == 2 && !ResearchRules.TryResearch(profile, archerD));
            EquipmentRules.SetCount(profile, mageD.modEquipment.id, 2);
            Check("research-cost", !ResearchRules.CanResearch(profile, mageD) && ResearchRules.NextCost(profile, mageD) == 3);
            ResearchRules.SetLevel(profile, ResearchRules.GoldContract, 2);
            ResearchRules.SetLevel(profile, ResearchRules.DeckContract, 1);
            Check("contract", ResearchRules.StartGoldBonus(profile) == 60 && ResearchRules.ExtraDeckChanges(profile) == 1 && stage.DeckChangesMax == StageManager.DeckChangesPerRun + 1);
            profile.research.Clear();
            ClearSlots(stage);
            yield return null;

            // ---------- 웨이브 중: 간부를 세우지도 거두지도 못한다 + 사진 ----------
            stage.SetupGeneral(knight);
            BuildAt(stage, A, archerD);
            BuildAt(stage, slots.First(s => s.IsEmpty && s != B), mageD);
            stage.TryBuild(B, stage.GeneralPlace);
            BuildSlot g2 = slots.First(s => s.IsEmpty);
            BuildAt(stage, g2, golemD);
            BuildAt(stage, slots.First(s => s.IsEmpty), catD);
            stage.StartNextWave();
            yield return null;
            Check("wave-general-placement", !stage.CanPlaceGeneral && (GeneralData.BattleEnabled ? B.Tower is GeneralTower && !stage.CanSell(B.Tower) : B.IsEmpty));
            GameSpeed.SetSpeed(1f);
            yield return new WaitForSeconds(6f);
            if (shot != "") Capture(shot.Replace(".png", "_content.png"), null, 1920, 1080);
            Log("content summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done content");
        }
    }
}
#endif
