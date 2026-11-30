using UnityEngine;

namespace DemonCastle
{
    // 해골 궁수: 사거리 안에서 성에 가장 가까운 인간에게 일정 시간마다 화살을 쏜다 (기획서 4.1~4.3)
    public class ArcherTower : TowerBase
    {
        public Transform aim;      // 활이 적을 향해 돈다
        public Transform muzzle;   // 화살이 나가는 위치
        public Projectile arrowPrefab;

        float cooldown;

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            cooldown = 0.3f;   // 지은 직후 바로 쏘지 않게 약간의 준비 시간
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;

            cooldown -= Time.deltaTime;
            HumanUnit target = FindTarget();
            if (target == null) return;

            if (aim)
            {
                Vector2 dir = target.transform.position - aim.position;
                aim.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            }

            if (cooldown <= 0f)
            {
                cooldown = Data.attackInterval;
                Projectile arrow = Instantiate(arrowPrefab, muzzle ? muzzle.position : transform.position, Quaternion.identity);
                arrow.Launch(target, Data.damage);
            }
        }

        // 기본 조준: 사거리 안에서 가장 멀리 걸어온(= 성에 가장 가까운) 적
        HumanUnit FindTarget()
        {
            HumanUnit best = null;
            float rangeSqr = Range * Range;
            Vector2 origin = transform.position;
            foreach (HumanUnit h in Stage.Humans)
            {
                if (!h.IsAlive) continue;
                if (((Vector2)h.transform.position - origin).sqrMagnitude > rangeSqr) continue;
                if (best == null || h.Progress > best.Progress) best = h;
            }
            return best;
        }
    }
}
