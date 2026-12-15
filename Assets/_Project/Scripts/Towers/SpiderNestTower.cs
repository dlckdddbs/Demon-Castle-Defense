using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 거미 둥지 (특수형, 기획서 v2.3 1.2): 3초마다 사거리 3칸 안 인간 하나를 고치로 감는다.
    //   고치는 최대 2개, 2개가 다 있으면 쉰다 (하나가 죽어야 다시 감는다).
    //   고치 속 인간은 걷지도 공격하지도 못하고, 매초 최대 체력의 4%(정예 2%)를 잃는다. 다른 타워는 그대로 때릴 수 있다.
    //   고치 속에서 죽으면 장비 확정 + 골드 2배 (StageManager.OnHumanRemoved).
    //   누구를 감나: 장비를 가진 인간 먼저, 없으면 가장 앞선 인간.
    //   진화 A 되감기: 가장 앞선 인간을 길 뒤로 2칸 끌고 와서 감는다
    //   진화 B 처형: 고치 속 체력이 30% 이하면 바로 먹어 치운다
    //   개조 C 원거리 실: 사거리 +1.5, 맨 뒤 인간 먼저
    // 팔면 고치가 풀려 인간이 다시 걷는다. 그림은 임시 도형 (보라 몸통 + 다리 + 흰 거미줄).
    public class SpiderNestTower : TowerBase
    {
        public static readonly Color SilkColor = new Color(0.95f, 0.95f, 1f, 0.9f);

        public Vector2 spinneretOffset = new Vector2(0f, 0.35f);

        public int MaxCocoons => Data.maxSummons;
        public int CocoonCount => cocoons.Count;
        public float ExecuteThreshold => Evolution?.executeThreshold ?? 0f;
        public IReadOnlyList<HumanUnit> Cocoons => cocoons;

        readonly List<HumanUnit> cocoons = new List<HumanUnit>();
        float cooldown;

        // 고치가 매초 잃는 최대 체력 비율 (정예는 절반)
        public float DrainFor(HumanUnit h) => (Data.drainPercent + UpgradeBonus(TowerUpgradeStat.DrainRate)) * (h != null && h.IsElite ? 0.5f : 1f) * ResearchRules.Factor(this);   // 장비 연구 +5%/단계

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            cooldown = 0.5f;
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            cocoons.RemoveAll(h => h == null || !h.IsAlive || h.CocoonOwner != this);
            if (cocoons.Count >= MaxCocoons) return;   // 고치가 다 찼으면 쉰다
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            HumanUnit target = PickTarget();
            if (target == null) return;
            cooldown = AttackInterval;
            float pull = Evolution?.pullBack ?? 0f;
            if (pull > 0f) target.PullBack(pull);
            TowerFx.Line((Vector2)transform.position + spinneretOffset, target.AimPoint, SilkColor, 0.05f, 0.35f);
            Fx.Sparkles(target.AimPoint, SilkColor, 7, 1.3f, 0.15f);   // 12/15 감길 때 실 부스러기
            target.Wrap(this);
            cocoons.Add(target);
        }

        HumanUnit PickTarget()
        {
            Vector2 origin = transform.position;
            bool last = Evolution?.targetLast ?? false;
            bool pulling = (Evolution?.pullBack ?? 0f) > 0f;
            System.Func<HumanUnit, bool> free = h => !h.IsCocooned;
            // 되감기·원거리 실은 앞·뒤만 본다. 기본은 장비를 가진 인간 먼저
            if (!pulling && !last)
            {
                HumanUnit carrier = FindHuman(origin, Range, false, h => free(h) && h.Data.dropItem != null);
                if (carrier != null) return carrier;
            }
            return FindHuman(origin, Range, last, free);
        }

        internal void OnCocoonGone(HumanUnit h) => cocoons.Remove(h);

        void OnDestroy()
        {
            foreach (HumanUnit h in cocoons)
                if (h != null && h.IsAlive && h.CocoonOwner == this) h.Unwrap();
            cocoons.Clear();
        }
    }
}
