#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle
{
    // 12/14 새 실험 모음 (PlaytestDriver와 같은 클래스).
    //   towers : 새 타워 5종(마법사·투석기·독버섯·거미·언데드)의 능력과 진화 A/B/C를 하나씩 확인 + 임시 도형 사진
    //   content: 스테이지 5개, 마왕 간부 3명, 덱 시너지 4개, 마왕 연구(장비 연구·계약) 확인 + 사진
    public partial class PlaytestDriver
    {
        static readonly HashSet<string> LabModes = new HashSet<string> { "towers", "content", "balance", "fx", "watch", "audit", "sacrifice", "pause", "presentation" };

        void StartLab(StageManager stage)
        {
            if (mode == "pause") StartCoroutine(PauseLab(stage));
            if (mode == "presentation") StartCoroutine(PresentationLab(stage));
            if (mode == "watch") StartCoroutine(WatchLab());   // 12/15 실제 판 관찰 (PlaytestWatchLab.cs)
            if (mode == "fx") StartCoroutine(FxLab(stage));   // 12/15 이펙트 사진 (PlaytestFxLab.cs)
            if (mode == "towers") { GameSpeed.SetSpeed(2f); StartCoroutine(TowerLab(stage)); }
            if (mode == "content") { GameSpeed.SetSpeed(2f); StartCoroutine(ContentLab(stage)); }
            if (mode == "balance") StartCoroutine(BalanceLab());
            if (mode == "audit") StartCoroutine(AuditLab(stage));   // 12/15 밤 게임 점검 사진 (PlaytestAuditLab.cs)
            if (mode == "sacrifice") StartCoroutine(SacrificeLab(stage));   // 12/16 골렘·슬라임 새 움직임 + 제물 (PlaytestSacrificeLab.cs)
        }

        static TowerData LoadTower(string id) =>
            AssetDatabase.FindAssets("t:TowerData", new[] { "Assets/_Project/Data/Towers" })
                .Select(g => AssetDatabase.LoadAssetAtPath<TowerData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(t => t != null && t.id == id);

        static HumanData LoadHuman(string id) =>
            AssetDatabase.FindAssets("t:HumanData", new[] { "Assets/_Project/Data/Humans" })
                .Select(g => AssetDatabase.LoadAssetAtPath<HumanData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(h => h != null && h.id == id);

        static void ClearHumans(StageManager stage)
        {
            foreach (HumanUnit h in stage.Humans.ToArray())
                if (h != null && h.IsAlive) h.TakeDamage(999999, true);
        }

        static TowerBase BuildAt(StageManager stage, BuildSlot slot, TowerData data)
        {
            if (!slot.IsEmpty) stage.TrySell(slot.Tower);
            stage.TryBuild(slot, data);
            return slot.Tower;
        }

        // Lv1 → Lv3 (골드 강화 2번) → 갈래 하나. C는 장비를 넣고 봉인부터 푼다
        static void EvolveTo(StageManager stage, TowerBase t, int branch)
        {
            stage.TryUpgrade(t, TowerUpgradePath.Gold);
            stage.TryUpgrade(t, TowerUpgradePath.Gold);
            if (branch != TowerData.BranchMod) { stage.TryEvolve(t, branch); return; }
            stage.DevSetEquipment(t.Data.modEquipment, 20, 0);
            if (!stage.IsModUnlocked(t.Data)) stage.TryUnlockMod(t.Data);
            stage.TryEquipMod(t);
        }

        // 피해가 들어올 때까지 기다린다 (최대 limit초)
        static IEnumerator WaitHit(HumanUnit h, float limit)
        {
            int hp = h.Hp;
            for (float t = 0f; t < limit && h != null && h.IsAlive && h.Hp == hp; t += Time.deltaTime) yield return null;
        }

        static HumanData Clone(HumanData d, string name, int hp, bool elite = false)
        {
            HumanData c = Object.Instantiate(d);
            c.name = name;
            c.id = d.id;
            c.maxHp = hp;
            c.elite = elite;
            return c;
        }

        IEnumerator TowerLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            stage.AddGold(100000);
            string[] ids = { "skeleton_archer", "mage", "skull_catapult", "poison_mushroom", "slime_nest", "golem_altar", "undead_crypt", "spider_nest" };
            var all = ids.Select(LoadTower).ToList();
            Check("towers-8-playable", all.All(t => t != null && DeckRules.IsPlayable(t)) && LoadTower("vampire") == null,
                string.Join(",", all.Select(t => t == null ? "null" : t.id + (DeckRules.IsPlayable(t) ? "" : "(no prefab)"))));
            stage.DevSetDeck(all);
            TowerData mageD = all[1], catD = all[2], mushD = all[3], cryptD = all[6], spiderD = all[7];

            HumanData club = LoadHuman("clubman"), shield = LoadHuman("shieldman");
            HumanData tank = Clone(club, "tank", 1000);
            HumanData elite = Clone(shield, "elite", 400, true);
            PathRoute route = stage.Map.routes[0];
            BuildSlot A = stage.Map.slots.Where(s => Along(route, s.transform.position) > 3f)
                .OrderBy(s => route.DistanceTo(s.transform.position)).First();
            float s0 = Along(route, A.transform.position);
            Log("towers slot=" + A.name + " along=" + s0.ToString("F2") + " dist=" + route.DistanceTo(A.transform.position).ToString("F2"));
            HumanUnit Put(HumanData d, float at, bool hold)
            {
                HumanUnit h = stage.DevSpawn(d, 0, at);
                if (hold) h.ApplyStatus(StatusKind.Bind, 1f, 300f);
                return h;
            }

            // ---------- 마법사 ----------
            var mage = (MageTower)BuildAt(stage, A, mageD);
            HumanUnit m1 = Put(shield, s0, true);
            int hp = m1.Hp;
            yield return WaitHit(m1, 3f);
            Check("mage-30-ignores-armor", hp - m1.Hp == 30, "lost=" + (hp - m1.Hp));
            ClearHumans(stage);
            HumanUnit m2 = Put(elite, s0, true);
            hp = m2.Hp;
            yield return WaitHit(m2, 3f);
            Check("mage-elite-45", hp - m2.Hp == 45, "lost=" + (hp - m2.Hp));
            ClearHumans(stage);

            EvolveTo(stage, mage, TowerData.BranchA);
            HumanUnit m3 = Put(tank, s0, true);
            var losses = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                hp = m3.Hp;
                yield return WaitHit(m3, 4f);
                losses.Add(hp - m3.Hp);
            }
            Check("mage-A-focus", mage.Level == 4 && losses.Count == 3 && losses[0] == 46 && losses[1] == 55 && losses[2] == 64, string.Join(",", losses));
            ClearHumans(stage);

            mage = (MageTower)BuildAt(stage, A, mageD);
            EvolveTo(stage, mage, TowerData.BranchB);
            var chain = new[] { Put(tank, s0 - 0.5f, true), Put(tank, s0, true), Put(tank, s0 + 0.5f, true) };
            yield return WaitHit(chain[2], 4f);
            yield return new WaitForSeconds(0.05f);
            var chainLoss = chain.Select(h => 1000 - h.Hp).OrderByDescending(x => x).ToList();
            Check("mage-B-chain", chainLoss.SequenceEqual(new[] { 46, 28, 17 }), string.Join(",", chainLoss));
            ClearHumans(stage);

            mage = (MageTower)BuildAt(stage, A, mageD);
            EvolveTo(stage, mage, TowerData.BranchMod);
            HumanUnit back = Put(tank, s0 - 1f, true), front = Put(tank, s0 + 1f, true);
            yield return new WaitForSeconds(1.5f);
            Check("mage-C-last-first", mage.EvolutionBranch == TowerData.BranchMod && back.Hp < 1000 && front.Hp == 1000 && mage.Range > 4.1f,
                "branch=" + mage.EvolutionBranch + " back=" + back.Hp + " front=" + front.Hp + " range=" + mage.Range);
            ClearHumans(stage);
            stage.TrySell(mage);
            yield return null;

            // ---------- 해골 투석기 ----------
            var cat = (CatapultTower)BuildAt(stage, A, catD);
            var pack = new[] { Put(tank, s0, true), Put(tank, s0 + 0.3f, true), Put(tank, s0 + 0.6f, true) };
            for (float t = 0f; t < 4f && pack.All(h => h.Hp == 1000); t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.05f);
            int splashed = pack.Count(h => h.Hp < 1000);
            Check("catapult-splash", splashed >= 2 && pack.Where(h => h.Hp < 1000).All(h => 1000 - h.Hp == 20), "hit=" + splashed + " hp=" + string.Join(",", pack.Select(h => h.Hp)));
            if (shot != "") Capture(shot.Replace(".png", "_catapult.png"), null, 1920, 1080);
            EvolveTo(stage, cat, TowerData.BranchB);
            int shots = 0;
            for (float t = 0f; t < 4f && shots == 0; t += Time.deltaTime)
            {
                shots = FindObjectsByType<TowerShot>(FindObjectsSortMode.None).Length;
                yield return null;
            }
            Check("catapult-B-three", shots == 3 && cat.Damage == 19, "shots=" + shots + " dmg=" + cat.Damage);
            yield return new WaitForSeconds(1.2f);
            ClearHumans(stage);
            stage.TrySell(cat);
            yield return null;

            // ---------- 독버섯 ----------
            var mush = (MushroomTower)BuildAt(stage, A, mushD);
            HumanUnit p1 = Put(shield, s0, true);
            for (float t = 0f; t < 3f && !p1.Status.Has(StatusKind.Poison); t += Time.deltaTime) yield return null;
            Check("mushroom-poison", Mathf.Approximately(p1.Status.Strength(StatusKind.Poison), 3f) && Mathf.Approximately(p1.Status.Strength(StatusKind.Vulnerable), 0.15f),
                "poison=" + p1.Status.Strength(StatusKind.Poison) + " vuln=" + p1.Status.Strength(StatusKind.Vulnerable));
            ClearHumans(stage);
            EvolveTo(stage, mush, TowerData.BranchA);
            HumanUnit p2 = Put(tank, s0, true);
            for (float t = 0f; t < 3f && !p2.Status.Has(StatusKind.Poison); t += Time.deltaTime) yield return null;
            Check("mushroom-A-double", Mathf.Approximately(p2.Status.Strength(StatusKind.Poison), 6f) && p2.Status.TimeLeft(StatusKind.Poison) > 5f,
                "poison=" + p2.Status.Strength(StatusKind.Poison) + " left=" + p2.Status.TimeLeft(StatusKind.Poison).ToString("F1"));
            ClearHumans(stage);
            mush = (MushroomTower)BuildAt(stage, A, mushD);
            EvolveTo(stage, mush, TowerData.BranchMod);
            HumanUnit p3 = Put(shield, s0, true);
            for (float t = 0f; t < 3f && !p3.Status.Has(StatusKind.Shred); t += Time.deltaTime) yield return null;
            Check("mushroom-C-shred", p3.Armor == shield.armor - 2, "armor=" + p3.Armor);
            ClearHumans(stage);
            stage.TrySell(mush);
            yield return null;

            // ---------- 거미 둥지 ----------
            EquipmentData shieldItem = shield.dropItem;
            stage.DevSetEquipment(shieldItem, 0, 0);
            var spider = (SpiderNestTower)BuildAt(stage, A, spiderD);
            HumanUnit c1 = Put(club, s0 + 0.6f, false), sh = Put(shield, s0, false), c2 = Put(club, s0 - 0.6f, false);
            for (float t = 0f; t < 2f && spider.CocoonCount == 0; t += Time.deltaTime) yield return null;
            Check("spider-carrier-first", sh.IsCocooned && !c1.IsCocooned, "shield=" + sh.IsCocooned + " club=" + c1.IsCocooned);
            float pr = sh.Progress;
            yield return new WaitForSeconds(3.3f);
            Check("spider-two", spider.CocoonCount == 2 && Mathf.Abs(sh.Progress - pr) < 0.001f, "count=" + spider.CocoonCount + " moved=" + (sh.Progress - pr).ToString("F3"));
            HumanUnit second = spider.Cocoons.First(h => h != sh);
            HumanUnit third = new[] { c1, c2 }.First(h => h != second);
            yield return new WaitForSeconds(3.3f);
            Check("spider-rests-at-two", spider.CocoonCount == 2 && !third.IsCocooned && second.Hp < second.Data.maxHp,
                "count=" + spider.CocoonCount + " third=" + third.IsCocooned + " drainHp=" + second.Hp);
            int gold = stage.Gold;
            sh.TakeDamage(99999, true);
            yield return null;
            Check("spider-cocoon-reward", stage.Gold - gold == shield.goldReward * 2 && stage.GetEquipmentCount(shieldItem) == 1 && stage.CocoonKills == 1,
                "gold+" + (stage.Gold - gold) + " shields=" + stage.GetEquipmentCount(shieldItem));
            stage.TrySell(spider);
            yield return null;
            float pr2 = second.Progress;
            yield return new WaitForSeconds(0.5f);
            Check("spider-sold-unwraps", !second.IsCocooned && second.Progress > pr2, "moved=" + (second.Progress - pr2).ToString("F3"));
            ClearHumans(stage);

            spider = (SpiderNestTower)BuildAt(stage, A, spiderD);
            EvolveTo(stage, spider, TowerData.BranchB);
            HumanUnit ex = Put(club, s0, false);
            for (float t = 0f; t < 2f && !ex.IsCocooned; t += Time.deltaTime) yield return null;
            ex.TakeDamage(16, true);
            yield return new WaitForSeconds(0.1f);
            Check("spider-B-execute", ex == null || !ex.IsAlive, "alive=" + (ex != null && ex.IsAlive));
            ClearHumans(stage);

            spider = (SpiderNestTower)BuildAt(stage, A, spiderD);
            EvolveTo(stage, spider, TowerData.BranchA);
            HumanUnit pulled = Put(club, s0 + 1f, false);
            float before = pulled.Progress;
            for (float t = 0f; t < 2f && !pulled.IsCocooned; t += Time.deltaTime) yield return null;
            Check("spider-A-pullback", pulled.IsCocooned && pulled.Progress < before - 1.4f, "progress " + before.ToString("F2") + "->" + pulled.Progress.ToString("F2"));
            ClearHumans(stage);
            stage.TrySell(spider);
            yield return null;

            // ---------- 언데드 묘지 ----------
            var crypt = (UndeadCryptTower)BuildAt(stage, A, cryptD);
            HumanUnit u1 = Put(club, s0, true);
            for (float t = 0f; t < 2f && !u1.IsCursed; t += Time.deltaTime) yield return null;
            Check("crypt-curse", u1.IsCursed);
            Check("crypt-flame-lit", crypt.FlameLit && u1.BurnTimeLeft > 0f && u1.BurnTimeLeft <= UndeadCryptTower.BurnSeconds,
                "lit=" + crypt.FlameLit + " burn=" + u1.BurnTimeLeft.ToString("F2"));
            u1.TakeDamage(99999, true);
            yield return null;
            GolemUnit minion = crypt.Minions.FirstOrDefault();
            Check("crypt-raise", crypt.MinionCount == 1 && minion != null && minion.isMinion && minion.MaxHp == Mathf.RoundToInt(club.maxHp * 0.5f),
                "count=" + crypt.MinionCount + " hp=" + (minion != null ? minion.MaxHp : -1));
            HumanUnit walker = Put(club, Mathf.Max(0.5f, s0 - 3.5f), false);
            for (float t = 0f; t < 6f && walker.Blocker == null; t += Time.deltaTime) yield return null;
            Check("crypt-minion-blocks", minion != null && walker.Blocker == minion && !minion.Marching, "blocker=" + (walker.Blocker != null ? walker.Blocker.name : "none"));
            if (shot != "") Capture(shot.Replace(".png", "_minion.png"), null, 1920, 1080);
            Check("crypt-minion-decays", minion != null && minion.Hp < minion.MaxHp, "hp=" + (minion != null ? minion.Hp : -1));
            ClearHumans(stage);
            HumanUnit u2 = Put(club, s0, true);
            for (float t = 0f; t < 4f && !u2.IsCursed; t += Time.deltaTime) yield return null;
            int count = crypt.MinionCount;
            u2.MarkMinionHit();
            u2.TakeDamage(99999, true);
            yield return null;
            Check("crypt-minion-kill-no-raise", crypt.MinionCount == count, "before=" + count + " after=" + crypt.MinionCount);
            for (int i = 0; i < 5; i++)
            {
                HumanUnit u = Put(club, s0, true);
                for (float t = 0f; t < 4f && !u.IsCursed; t += Time.deltaTime) yield return null;
                u.TakeDamage(99999, true);
                yield return null;
            }
            // 12/15 밤: 시너지가 덱 기준이 되어, 덱에 해골 궁수가 있으면 죽음의 군단 +1 (3 → 4)
            Check("crypt-max-3", crypt.MinionCount == crypt.MaxMinions && crypt.MaxMinions == crypt.Data.maxSummons + Buffs.ExtraMinions(crypt),
                "count=" + crypt.MinionCount + " max=" + crypt.MaxMinions + " synergy=" + Buffs.ExtraMinions(crypt));

            // 유령불 (12/15): 한 번에 최대 3명, 불은 약한 피해를 준다, 사거리에 아무도 없으면 묘비 불이 꺼진다
            ClearHumans(stage);
            for (float t = 0f; t < 1.5f && crypt.FlameLit; t += Time.deltaTime) yield return null;
            Check("crypt-flame-off", !crypt.FlameLit);
            HumanData tough = Clone(club, "fire_test", 3000);
            var four = new List<HumanUnit>();
            for (int i = 0; i < 4; i++) four.Add(Put(tough, s0 + i * 0.2f, true));
            for (float t = 0f; t < 4f && four.Count(h => h.IsCursed) < 3; t += Time.deltaTime) yield return null;
            int burning = four.Count(h => h.IsCursed);
            Check("crypt-fire-3", burning == UndeadCryptTower.FireTargets, "burning=" + burning);
            HumanUnit burnt = four.FirstOrDefault(h => h.IsCursed);
            int hp0 = burnt != null ? burnt.Hp : 0;
            yield return new WaitForSeconds(2f);
            // 2초 동안 초당 1.5 = 3 (하수인이 와서 때리면 더 깎일 수 있어 아래만 본다)
            Check("crypt-burn-damage", burnt != null && burnt.Hp <= hp0 - 2, "hp " + hp0 + "->" + (burnt != null ? burnt.Hp : -1));
            ClearHumans(stage);
            stage.TrySell(crypt);
            yield return null;
            Check("crypt-sold-dismissed", !GolemUnit.Active.Any(g => g.isMinion && g.IsAlive));
            ClearHumans(stage);

            // ---------- 사진: 새 타워 5종을 길 가까운 자리에 짓고 인간을 보낸다 ----------
            var spots = stage.Map.slots.Where(s => s.IsEmpty).OrderBy(s => route.DistanceTo(s.transform.position)).Take(5).ToList();
            TowerData[] five = { mageD, catD, mushD, cryptD, spiderD };
            for (int i = 0; i < spots.Count; i++) BuildAt(stage, spots[i], five[i]);
            for (int i = 0; i < 10; i++) Put(i % 3 == 0 ? shield : club, 1f + i * 0.7f, false);
            GameSpeed.SetSpeed(1f);
            yield return new WaitForSeconds(5f);
            if (shot != "") Capture(shot.Replace(".png", "_towers.png"), null, 1920, 1080);
            Log("towers summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done towers");
        }
    }
}
#endif
