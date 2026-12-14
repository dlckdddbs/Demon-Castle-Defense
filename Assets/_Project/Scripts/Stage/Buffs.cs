using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 덱 시너지 (기획서 v2.3 9장): 두 타워가 둘 다 맵에 지어져 있으면 켜진다
    public enum Synergy { BlockAndCrush, RottenSlime, DeathLegion, CocoonHunt }

    // 타워 밖에서 오는 강화를 한곳에서 계산한다 (12/14).
    //   마왕 간부 (8장): 반경 안 타워의 공격력, 소환 유닛 체력, 다시 소환 시간
    //   덱 시너지 (9장): 두 타워가 다 지어져 있으면 켜진다
    //   장비 연구 (10장): 타워마다 영구 강화 (ResearchRules)
    // 타워·소환 유닛은 수치를 읽을 때마다 여기를 거친다.
    public static class Buffs
    {
        public struct SynergyInfo
        {
            public Synergy id;
            public string name, towerA, towerB, effect;
        }

        public static readonly SynergyInfo[] Synergies =
        {
            new SynergyInfo { id = Synergy.BlockAndCrush, name = "막고 부수기", towerA = "golem_altar", towerB = "skull_catapult", effect = "골렘에게 막힌 인간에게 투석기 피해 +30%" },
            new SynergyInfo { id = Synergy.RottenSlime, name = "썩은 점액", towerA = "slime_nest", towerB = "poison_mushroom", effect = "둔화된 인간에게 독 피해 +50%" },
            new SynergyInfo { id = Synergy.DeathLegion, name = "죽음의 군단", towerA = "undead_crypt", towerB = "skeleton_archer", effect = "하수인 최대 수 +1, 해골 궁수 공격 속도 +10%" },
            new SynergyInfo { id = Synergy.CocoonHunt, name = "고치 사냥", towerA = "spider_nest", towerB = "mage", effect = "고치에 싸인 인간에게 마법사 피해 x2" },
        };

        static StageManager Stage => StageManager.Instance;

        // ---------- 간부 ----------

        static float Aura(TowerBase tower, GeneralKind kind, System.Func<GeneralData, float> value)
        {
            if (tower == null) return 0f;
            float total = 0f;
            Vector2 at = tower.transform.position;
            foreach (GeneralTower g in GeneralTower.Placed)
            {
                if (g == null || g.General == null || g.General.kind != kind) continue;
                float r = g.General.auraRadius;
                if (((Vector2)g.transform.position - at).sqrMagnitude <= r * r) total += value(g.General);
            }
            return total;
        }

        // 타워 공격력 배율 (궁수 화살, 마법탄, 투석기, 골렘 주먹, 슬라임 폭발, 하수인·흑기사 공격)
        public static float TowerDamage(TowerBase tower) =>
            (1f + Aura(tower, GeneralKind.TowerDamage, g => g.towerDamageBonus)) * ResearchRules.Factor(tower);

        // 소환 유닛 체력 배율 (골렘, 언데드 하수인, 흑기사)
        public static float SummonHp(TowerBase tower) =>
            (1f + Aura(tower, GeneralKind.SummonHp, g => g.summonHpBonus)) * ResearchRules.Factor(tower);

        // 다시 소환하는 시간 배율 (골렘, 흑기사)
        public static float RespawnTime(TowerBase tower) =>
            Mathf.Max(0.1f, 1f - Aura(tower, GeneralKind.SummonHp, g => g.respawnBonus));

        // 간부를 세우거나 거두면 이미 나와 있는 소환 유닛의 체력을 다시 계산한다
        public static void RefreshSummons()
        {
            foreach (GolemUnit g in GolemUnit.Active.ToArray())
                if (g != null && g.IsAlive) g.RefreshStats();
        }

        // ---------- 시너지 ----------

        static readonly HashSet<string> built = new HashSet<string>();
        static int builtFrame = -1;

        static HashSet<string> Built()
        {
            if (builtFrame == Time.frameCount) return built;
            builtFrame = Time.frameCount;
            built.Clear();
            if (Stage == null || Stage.Map == null) return built;
            foreach (BuildSlot s in Stage.Map.slots)
                if (s != null && s.Tower != null && s.Tower.Data != null) built.Add(s.Tower.Data.id);
            return built;
        }

        public static bool IsOn(Synergy id)
        {
            SynergyInfo info = Synergies[(int)id];
            HashSet<string> b = Built();
            return b.Contains(info.towerA) && b.Contains(info.towerB);
        }

        // 덱(타워 id 목록)으로 켤 수 있는 시너지
        public static List<SynergyInfo> PossibleWith(IEnumerable<TowerData> deck)
        {
            var ids = new HashSet<string>();
            foreach (TowerData t in deck) if (t != null) ids.Add(t.id);
            var list = new List<SynergyInfo>();
            foreach (SynergyInfo s in Synergies)
                if (ids.Contains(s.towerA) && ids.Contains(s.towerB)) list.Add(s);
            return list;
        }

        // 죽음의 군단: 하수인 최대 수 +1
        public static int ExtraMinions(TowerBase tower) => IsOn(Synergy.DeathLegion) ? 1 : 0;

        // 죽음의 군단: 해골 궁수 공격 속도 +10% (간격 / 1.1)
        public static float ArcherInterval(TowerBase tower) => IsOn(Synergy.DeathLegion) ? 1f / 1.1f : 1f;

        // 막고 부수기: 골렘에게 막힌 인간에게 투석기 피해 +30%
        public static float CatapultVs(HumanUnit h) => h != null && h.Blocker != null && h.Blocker.Owner is GolemAltarTower && IsOn(Synergy.BlockAndCrush) ? 1.3f : 1f;

        // 썩은 점액: 둔화된 인간에게 독 피해 +50%
        public static float PoisonVs(HumanUnit h) => h != null && h.SlowPercent > 0f && IsOn(Synergy.RottenSlime) ? 1.5f : 1f;

        // 고치 사냥: 고치에 싸인 인간에게 마법사 피해 x2
        public static float MageVs(HumanUnit h) => h != null && h.IsCocooned && IsOn(Synergy.CocoonHunt) ? 2f : 1f;
    }
}
