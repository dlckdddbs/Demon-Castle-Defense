using UnityEngine;

namespace DemonCastle
{
    // 대상을 따라가는 투사체(화살). 대상이 먼저 죽으면 마지막 위치까지 날아가 사라진다.
    public class Projectile : MonoBehaviour
    {
        public float speed = 12f;   // 칸/초

        HumanUnit target;
        int damage;
        Vector3 lastTargetPosition;

        public void Launch(HumanUnit t, int dmg)
        {
            target = t;
            damage = dmg;
            lastTargetPosition = t.transform.position;
            Vector3 dir = lastTargetPosition - transform.position;   // 첫 프레임부터 대상 쪽을 보게
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }

        void Update()
        {
            bool targetAlive = target != null && target.IsAlive;
            if (targetAlive) lastTargetPosition = target.transform.position;

            Vector3 toTarget = lastTargetPosition - transform.position;
            float step = speed * Time.deltaTime;
            if (toTarget.magnitude <= step)
            {
                if (targetAlive) target.TakeDamage(damage);
                Destroy(gameObject);
                return;
            }

            transform.position += toTarget.normalized * step;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg);
        }
    }
}
