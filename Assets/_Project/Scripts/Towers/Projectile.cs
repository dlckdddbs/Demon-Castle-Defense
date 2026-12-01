using UnityEngine;

namespace DemonCastle
{
    // 대상을 따라가는 투사체(화살). 대상이 먼저 죽으면 마지막 위치까지 날아가 사라진다.
    //   Launch   : 해골 궁수 → 인간
    //   LaunchAt : 인간 궁수 → 골렘
    public class Projectile : MonoBehaviour
    {
        public float speed = 12f;   // 칸/초

        HumanUnit target;
        GolemUnit golemTarget;
        int damage;
        Vector3 lastTargetPosition;

        public void Launch(HumanUnit t, int dmg)
        {
            target = t;
            damage = dmg;
            lastTargetPosition = t.AimPoint;
            FaceTarget();
        }

        public void LaunchAt(GolemUnit g, int dmg)
        {
            golemTarget = g;
            damage = dmg;
            lastTargetPosition = g.AimPoint;
            FaceTarget();
        }

        // 첫 프레임부터 대상 쪽을 보게
        void FaceTarget()
        {
            Vector3 dir = lastTargetPosition - transform.position;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }

        void Update()
        {
            bool humanAlive = target != null && target.IsAlive;
            bool golemAlive = golemTarget != null && golemTarget.IsAlive;
            if (humanAlive) lastTargetPosition = target.AimPoint;
            if (golemAlive) lastTargetPosition = golemTarget.AimPoint;

            Vector3 toTarget = lastTargetPosition - transform.position;
            float step = speed * Time.deltaTime;
            if (toTarget.magnitude <= step)
            {
                if (humanAlive || golemAlive) HitSpark.Spawn(lastTargetPosition, golemAlive ? HitSpark.Stone : HitSpark.Arrow, 0.35f);
                if (humanAlive) target.TakeDamage(damage);
                if (golemAlive) golemTarget.TakeDamage(damage);
                Destroy(gameObject);
                return;
            }

            transform.position += toTarget.normalized * step;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg);
        }
    }
}
