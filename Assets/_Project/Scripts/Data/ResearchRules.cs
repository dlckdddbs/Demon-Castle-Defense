using UnityEngine;

namespace DemonCastle
{
    // 마왕 연구 (기획서 v2.3 10장, 12/14 사용자 결정: 두 갈래)
    //   장비 연구 (무료): 타워마다 3단계 영구 강화. 그 타워의 개조 장비(7.3)를 3 / 5 / 8개 쓴다.
    //                    단계마다 핵심 수치 +5% (최대 +15%): 공격력(모든 타워), 소환 유닛 체력, 독버섯 독, 거미 고치 체력 감소.
    //   마왕의 계약 (결제): 시작 골드 +30 / +60 / +100 (3단계), 덱 바꾸기 +1번 (판당 3 → 4, 한 번).
    //                    마석 없이 바로 산다 (12/14 임시 결정). 지금은 테스트 모드: 실제 결제 없이 산 것으로 기록한다.
    //                    실제 결제(결제 회사 연결, 서버 확인)는 사용자가 연결한다.
    // 단계는 PlayerProfile.research (researchId, level)에 저장한다.
    public static class ResearchRules
    {
        public const int MaxLevel = 3;
        public static readonly int[] Costs = { 3, 5, 8 };       // 다음 단계에 드는 장비
        public const float PerLevel = 0.05f;

        public const string GoldContract = "contract_gold";
        public const string DeckContract = "contract_deck";
        public static readonly int[] GoldBonus = { 0, 30, 60, 100 };
        public static readonly int[] GoldPriceWon = { 1100, 2200, 3300 };   // 계약 단계별 값 (테스트 모드 표시용, 임시)
        public const int DeckPriceWon = 3300;

        public static int Level(PlayerProfile p, string researchId)
        {
            if (p == null || p.research == null) return 0;
            foreach (ResearchLevel r in p.research)
                if (r != null && r.researchId == researchId) return r.level;
            return 0;
        }

        public static void SetLevel(PlayerProfile p, string researchId, int level)
        {
            foreach (ResearchLevel r in p.research)
                if (r != null && r.researchId == researchId) { r.level = level; return; }
            p.research.Add(new ResearchLevel { researchId = researchId, level = level });
        }

        // ---------- 장비 연구 ----------

        public static string TowerKey(TowerData t) => "equip_" + t.id;
        public static int TowerLevel(PlayerProfile p, TowerData t) => t == null ? 0 : Level(p, TowerKey(t));
        public static int NextCost(PlayerProfile p, TowerData t)
        {
            int level = TowerLevel(p, t);
            return level < MaxLevel ? Costs[level] : 0;
        }

        public static bool CanResearch(PlayerProfile p, TowerData t) =>
            t != null && t.modEquipment != null && TowerLevel(p, t) < MaxLevel && EquipmentRules.Count(p, t.modEquipment.id) >= NextCost(p, t);

        public static bool TryResearch(PlayerProfile p, TowerData t)
        {
            if (!CanResearch(p, t)) return false;
            int cost = NextCost(p, t);
            EquipmentRules.SetCount(p, t.modEquipment.id, EquipmentRules.Count(p, t.modEquipment.id) - cost);
            SetLevel(p, TowerKey(t), TowerLevel(p, t) + 1);
            GameEvents.Track(GameEvents.ResearchUp, "tower=" + t.id + " level=" + TowerLevel(p, t) + " item=" + t.modEquipment.id + " cost=" + cost);
            return true;
        }

        // 타워가 읽는 배율 (공격력, 소환 체력, 독, 고치 체력 감소)
        public static float Factor(TowerBase tower) =>
            tower == null || tower.Data == null ? 1f : 1f + PerLevel * TowerLevel(SaveService.Profile, tower.Data);

        // ---------- 마왕의 계약 ----------

        public static int StartGoldBonus(PlayerProfile p) => GoldBonus[Mathf.Clamp(Level(p, GoldContract), 0, GoldBonus.Length - 1)];
        public static int ExtraDeckChanges(PlayerProfile p) => Level(p, DeckContract) > 0 ? 1 : 0;
    }
}
