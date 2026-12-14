using UnityEngine;

namespace DemonCastle
{
    // 해골 궁수 타워 (기획서 4.1~4.3): 망루 위에 궁수 2명이 서 있다.
    // 궁수는 각자 사거리 안에서 성에 가장 가까운 인간을 노려 따로 쏜다 (TowerArcher).
    // 공격력·공격 간격·사거리는 궁수 한 명 기준이다.
    public class ArcherTower : TowerBase
    {
        public TowerArcher[] archers;
        public Projectile arrowPrefab;

        // 시너지(죽음의 군단): 공격 속도 +10%
        public override float AttackInterval => base.AttackInterval * Buffs.ArcherInterval(this);

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            foreach (TowerArcher archer in archers)
                if (archer) archer.Init(this, 0.3f + Random.Range(0f, 0.15f));   // 지은 직후 바로 쏘지 않게 약간의 준비 시간
        }

        public void Shoot(Vector2 from, HumanUnit target)
        {
            Projectile arrow = ObjectPool.Get(arrowPrefab, from, Quaternion.identity);   // 화살은 돌려 쓴다 (ObjectPool)
            arrow.Launch(target, Damage, IgnoreArmor);
        }

        public bool IsValidTarget(HumanUnit h, Vector2 origin) =>
            h != null && h.IsAlive && ((Vector2)h.transform.position - origin).sqrMagnitude <= Range * Range;

        // 기본 조준: 사거리 안에서 가장 멀리 걸어온(= 성에 가장 가까운) 적
        public HumanUnit FindTarget(Vector2 origin)
        {
            HumanUnit best = null;
            foreach (HumanUnit h in Stage.Humans)
            {
                if (!IsValidTarget(h, origin)) continue;
                if (best == null || h.Progress > best.Progress) best = h;
            }
            return best;
        }
    }
}
