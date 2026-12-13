using UnityEngine;

namespace DemonCastle
{
    // 화살. 대상이 먼저 죽으면 마지막 위치까지 날아가 사라진다.
    //   Launch   : 해골 궁수 → 인간 (움직이는 대상을 따라가는 직선)
    //   LaunchAt : 인간 궁수 → 골렘 (포물선: 활이 보는 쪽으로 나가서 골렘 몸에 꽂힌다)
    public class Projectile : MonoBehaviour
    {
        public float speed = 12f;   // 칸/초 (직선)

        // 포물선: 거리 2칸이면 약 0.33초, 꼭대기 높이 약 0.3칸
        const float ArcSpeed = 6.5f;
        const float ArcMinTime = 0.2f, ArcMaxTime = 0.5f;

        HumanUnit target;
        GolemUnit golemTarget;
        int damage;
        bool ignoreArmor;   // 관통 화살 (진화): 인간 방어를 빼지 않는다
        Vector3 lastTargetPosition;
        bool arcing;
        Vector3 arcStart, arcControl;
        float arcTime, arcT;

        public void Launch(HumanUnit t, int dmg, bool pierceArmor = false)
        {
            target = t;
            damage = dmg;
            ignoreArmor = pierceArmor;
            lastTargetPosition = t.AimPoint;
            FaceTarget();
        }

        // facing: 궁수가 보는 쪽 (오른쪽 1, 왼쪽 -1)
        public void LaunchAt(GolemUnit g, int dmg, float facing)
        {
            golemTarget = g;
            damage = dmg;
            lastTargetPosition = g.AimPoint;
            arcStart = transform.position;
            Vector3 d = lastTargetPosition - arcStart;
            float dist = d.magnitude;
            arcTime = Mathf.Clamp(dist / ArcSpeed, ArcMinTime, ArcMaxTime);
            // 2차 베지어의 제어점: 가운데에서 위로 (꼭대기 = 들어 올린 양의 절반)
            float lift = 0.1f + dist * 0.1f;
            arcControl = (arcStart + lastTargetPosition) * 0.5f + Vector3.up * lift * 2f;
            // 활이 보는 쪽으로 나가게 (골렘이 거의 위·아래에 있어도 화살이 등 뒤로 나가지 않게).
            // 위·아래로 쏠수록 옆으로 더 내밀어서, 옆을 보고 당긴 활에서 나와 크게 휘어 들어가는 곡선이 되게 한다.
            float side = 0.3f + 0.35f * Mathf.Abs(d.y) / Mathf.Max(dist, 0.01f);
            if ((arcControl.x - arcStart.x) * facing < side) arcControl.x = arcStart.x + facing * side;
            arcT = 0f;
            arcing = true;
            transform.rotation = Rotation(ArcTangent(0f));
        }

        Vector3 ArcPoint(float t) => (1f - t) * (1f - t) * arcStart + 2f * (1f - t) * t * arcControl + t * t * lastTargetPosition;
        Vector3 ArcTangent(float t) => 2f * (1f - t) * (arcControl - arcStart) + 2f * t * (lastTargetPosition - arcControl);
        static Quaternion Rotation(Vector3 dir) => Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

        // 첫 프레임부터 대상 쪽을 보게
        void FaceTarget()
        {
            Vector3 dir = lastTargetPosition - transform.position;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }

        void Update()
        {
            if (arcing) { UpdateArc(); return; }
            bool humanAlive = target != null && target.IsAlive;
            bool golemAlive = golemTarget != null && golemTarget.IsAlive;
            if (humanAlive) lastTargetPosition = target.AimPoint;
            if (golemAlive) lastTargetPosition = golemTarget.AimPoint;

            Vector3 toTarget = lastTargetPosition - transform.position;
            float step = speed * Time.deltaTime;
            if (toTarget.magnitude <= step)
            {
                if (humanAlive || golemAlive) HitSpark.Spawn(lastTargetPosition, golemAlive ? HitSpark.Stone : HitSpark.Arrow, 0.35f);
                if (humanAlive) target.TakeDamage(damage, ignoreArmor);
                if (golemAlive) golemTarget.TakeDamage(damage);
                Destroy(gameObject);
                return;
            }

            transform.position += toTarget.normalized * step;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg);
        }

        // 골렘은 제자리에 서 있으므로 쏜 순간 정한 곡선을 그대로 날아간다
        void UpdateArc()
        {
            arcT += Time.deltaTime / arcTime;
            if (arcT >= 1f)
            {
                if (golemTarget != null && golemTarget.IsAlive)
                {
                    HitSpark.Spawn(lastTargetPosition, HitSpark.Stone, 0.35f);
                    golemTarget.TakeDamage(damage);
                }
                Destroy(gameObject);
                return;
            }
            transform.position = ArcPoint(arcT);
            transform.rotation = Rotation(ArcTangent(arcT));
        }
    }
}
