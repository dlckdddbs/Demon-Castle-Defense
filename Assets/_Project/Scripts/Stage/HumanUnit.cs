using UnityEngine;

namespace DemonCastle
{
    // 길을 따라 마왕성으로 가는 인간 한 명 (기획서 7.1, 13.2 EnemyPathing)
    // 2단계에서 길막(골렘) 만나면 멈추고 공격, 둔화 같은 상태 효과가 추가된다.
    public class HumanUnit : MonoBehaviour
    {
        public SpriteRenderer body;
        public Transform hpBar;
        public Transform hpFill;
        public float hpBarWidth = 0.6f;
        public float laneSpread = 0.22f;   // 한 줄로 겹치지 않게 길 안에서 조금씩 흩어짐

        public HumanData Data { get; private set; }
        public int Hp { get; private set; }
        public bool IsAlive { get; private set; }
        public float Progress { get; private set; }   // 지금까지 걸어온 거리. 클수록 성에 가깝다(타워 조준용)

        StageManager stage;
        PathRoute route;
        int nextPoint;
        Vector3 laneOffset;

        public void Init(HumanData data, PathRoute path, StageManager owner)
        {
            Data = data;
            route = path;
            stage = owner;
            Hp = data.maxHp;
            IsAlive = true;
            Progress = 0f;
            nextPoint = 1;
            laneOffset = Random.insideUnitCircle * laneSpread;
            transform.position = route.GetPoint(0) + laneOffset;

            body.color = data.placeholderColor;
            body.transform.localScale = Vector3.one * data.placeholderSize;
            hpBar.localPosition = new Vector3(0f, data.placeholderSize * 0.5f + 0.15f, 0f);
            UpdateHpBar();
        }

        void Update()
        {
            if (!IsAlive || stage.IsOver) return;

            float step = Data.moveSpeed * Time.deltaTime;
            while (step > 0f && nextPoint < route.Count)
            {
                Vector3 target = route.GetPoint(nextPoint) + laneOffset;
                float distance = Vector2.Distance(transform.position, target);
                if (distance <= step)
                {
                    transform.position = target;
                    Progress += distance;
                    step -= distance;
                    nextPoint++;
                }
                else
                {
                    transform.position = Vector3.MoveTowards(transform.position, target, step);
                    Progress += step;
                    step = 0f;
                }
            }

            if (nextPoint >= route.Count) ReachCastle();
        }

        // 피해 = 공격력 - 방어 (최소 1)
        public void TakeDamage(int amount)
        {
            if (!IsAlive) return;
            Hp -= Mathf.Max(1, amount - Data.armor);
            UpdateHpBar();
            if (Hp <= 0) Remove(killed: true);
        }

        void ReachCastle() => Remove(killed: false);

        void Remove(bool killed)
        {
            IsAlive = false;
            stage.OnHumanRemoved(this, killed);
            Destroy(gameObject);
        }

        void UpdateHpBar()
        {
            float ratio = Mathf.Clamp01((float)Hp / Data.maxHp);
            hpFill.localScale = new Vector3(hpBarWidth * ratio, hpFill.localScale.y, 1f);
            hpFill.localPosition = new Vector3(-hpBarWidth * 0.5f * (1f - ratio), 0f, 0f);
        }
    }
}
