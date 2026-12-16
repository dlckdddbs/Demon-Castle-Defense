using UnityEngine;

namespace DemonCastle
{
    // 해골 궁수 타워 (기획서 4.1~4.3): 망루 위에 궁수 2명이 서 있다.
    // 궁수는 각자 사거리 안에서 성에 가장 가까운 인간을 노려 따로 쏜다 (TowerArcher).
    // 공격력·공격 간격·사거리는 궁수 한 명 기준이다.
    public class ArcherTower : TowerBase
    {
        public TowerArcher[] archers;
        public Projectile arrowPrefab;   // 인간 궁수와 같은 Arrow.prefab (배율 0.8)
        [Tooltip("해골 궁수 화살만 이 배율로 줄인다 (프리팹 크기 x 이 값). 인간 궁수 화살은 그대로")]
        // 12/16 사용자: "화살이 너무 크다" → 60% → "아직 길다" → 그 40% = 0.24 (1080p에서 길이 약 82px → 20px).
        //   화살촉(그림 기준점)이 활 앞(muzzleOffset)에 오므로, 이 길이면 쏘기 직전 그림의 당긴 화살 자리(손 → 활)에 그대로 겹쳐 활에서 나가 보인다.
        //   0.6일 때는 화살이 궁수 그림보다 길어 꼬리가 머리·등 뒤까지 덮어서 몸에서 나오는 것처럼 보였다.
        [Range(0.1f, 2f)] public float arrowScale = 0.24f;

        // 시너지(죽음의 군단): 공격 속도 +10%
        public override float AttackInterval => base.AttackInterval * Buffs.ArcherInterval(this);

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            foreach (TowerArcher archer in archers)
                if (archer) archer.Init(this, 0.3f + Random.Range(0f, 0.15f));   // 지은 직후 바로 쏘지 않게 약간의 준비 시간
        }

        // from = 활 손잡이, lead = 화살촉을 쏘는 방향으로 내밀 거리 (TowerArcher.nockLead)
        public void Shoot(Vector2 from, HumanUnit target, float lead = 0f)
        {
            Projectile arrow = ObjectPool.Get(arrowPrefab, from, Quaternion.identity);   // 화살은 돌려 쓴다 (ObjectPool)
            arrow.transform.localScale = arrowPrefab.transform.localScale * arrowScale;
            arrow.Launch(target, Damage, IgnoreArmor, lead);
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
