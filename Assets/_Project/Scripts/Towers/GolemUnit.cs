using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 골렘 제단이 부른 골렘 (기획서 v2.1 골렘): 길 위 고정 지점에 서서 인간을 blockCount명까지 막고 한 명씩 주먹으로 때린다.
    // 쓰러지면 막혀 있던 인간이 다시 걷고, 제단이 respawnDelay 뒤에 다시 부른다.
    // 주먹은 공격 시트(내려찍기)로, 시트가 없으면 몸을 앞으로 내밀었다 돌아오는 움직임으로 대신한다.
    public class GolemUnit : MonoBehaviour
    {
        public static readonly List<GolemUnit> Active = new List<GolemUnit>();

        public SpriteAnimator body;
        public SpriteAnimData idle;
        public SpriteAnimData attack;        // 주먹 내려찍기. eventFrame에 피해 (없으면 몸을 내미는 움직임으로 대신)
        public Transform hpBar;
        public Transform hpFill;
        public float hpBarWidth = 0.7f;
        public float blockRadius = 0.6f;     // 인간이 이 거리 안으로 오면 막힌다 (칸)
        public float punchReach = 0.14f;

        public bool IsAlive { get; private set; }
        public int Hp { get; private set; }
        public Vector3 AimPoint => transform.position + Vector3.up * 0.45f;   // 인간 궁수의 화살이 노리는 곳 (몸 가운데)
        public bool CanBlock => IsAlive && blocked.Count < blockCount;
        public int BlockedCount => blocked.Count;

        readonly List<HumanUnit> blocked = new List<HumanUnit>();
        GolemAltarTower altar;
        int maxHp, damage, blockCount;
        float attackInterval, cooldown, flinch;
        bool punching, appearing;
        HumanUnit punchTarget;
        Vector3 bodyHome;
        SpriteRenderer shadow;

        const float BarWidth = 0.56f;    // 화면 기준 폭 약 36px
        const float BarHeight = 0.05f;
        const float FlinchTime = 0.1f;

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        void Awake()
        {
            body.EventFrame += OnAnimEvent;
            body.Finished += OnAnimFinished;
        }

        void OnAnimEvent(SpriteAnimData clip)
        {
            if (clip != attack || !IsAlive) return;
            HumanUnit target = punchTarget != null && punchTarget.IsAlive ? punchTarget : blocked.Find(h => h != null && h.IsAlive);
            if (target != null) HitHuman(target);
        }

        void HitHuman(HumanUnit target)
        {
            HitSpark.Spawn(target.AimPoint + new Vector3(0f, -0.05f, 0f), HitSpark.Punch, 0.5f);
            target.TakeDamage(damage);
        }

        void OnAnimFinished(SpriteAnimData clip)
        {
            if (clip != attack) return;
            punching = false;
            body.Play(idle, true);
        }

        public void Init(GolemAltarTower owner, TowerData data)
        {
            altar = owner;
            maxHp = data.summonHp;
            Hp = maxHp;
            damage = data.damage;
            blockCount = data.blockCount;
            attackInterval = data.summonAttackInterval;
            cooldown = 0.5f;
            IsAlive = true;
            bodyHome = body.transform.localPosition;
            body.Play(idle, true, Random.value * idle.Duration);
            shadow = FxSprites.AddShadow(transform, new Vector2(0.9f, 0.28f), 0.4f);
            SetupHpBar();
            UpdateHpBar();
            StartCoroutine(Appear());
        }

        // 체력바: 얇고 작게, 처음엔 숨겼다가 맞으면 보인다. 막대 전체를 한 덩어리로 정렬한다
        void SetupHpBar()
        {
            hpBarWidth = BarWidth;
            Transform back = hpBar.Find("Back");
            if (back) back.localScale = new Vector3(BarWidth + 0.03f, BarHeight + 0.03f, 1f);
            hpFill.localScale = new Vector3(BarWidth, BarHeight, 1f);
            hpBar.localPosition = new Vector3(0f, 0.86f, 0f);
            var group = hpBar.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = hpBar.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingOrder = 50;
            if (back) back.GetComponent<SpriteRenderer>().sortingOrder = 0;
            hpFill.GetComponent<SpriteRenderer>().sortingOrder = 1;
            hpBar.gameObject.SetActive(false);
        }

        // 소환 빛이 닿은 자리에서 솟아오르듯 커진다
        IEnumerator Appear()
        {
            appearing = true;
            Transform t = body.transform;
            for (float time = 0f; time < 0.35f; time += Time.deltaTime)
            {
                float k = time / 0.35f;
                t.localScale = new Vector3(Mathf.Lerp(1.25f, 1f, k), Mathf.Lerp(0.2f, 1f, k), 1f);
                body.Renderer.color = new Color(1f, 1f, 1f, k);
                if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.4f * k);
                yield return null;
            }
            t.localScale = Vector3.one;
            body.Renderer.color = Color.white;
            if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.4f);   // 배속이 빨라 마지막 프레임을 건너뛰어도 끝까지 진하게
            appearing = false;
        }

        public bool TryBlock(HumanUnit human)
        {
            if (!CanBlock || blocked.Contains(human)) return false;
            blocked.Add(human);
            return true;
        }

        public void Unblock(HumanUnit human) => blocked.Remove(human);

        void Update()
        {
            if (!IsAlive) return;
            // 맞으면 잠깐 옆으로 퍼지고 납작해졌다 돌아온다 (붉게 번쩍이면 다른 골렘처럼 보여서)
            if (flinch > 0f && !appearing)
            {
                flinch -= Time.deltaTime;
                float k = Mathf.Clamp01(flinch / FlinchTime);
                body.transform.localScale = new Vector3(1f + 0.07f * k, 1f - 0.07f * k, 1f);
            }

            StageManager stage = StageManager.Instance;
            if (stage == null || stage.IsOver) return;

            blocked.RemoveAll(h => h == null || !h.IsAlive);
            if (blocked.Count == 0) return;

            HumanUnit target = blocked[0];
            body.Renderer.flipX = target.transform.position.x < transform.position.x;   // 그림은 오른쪽을 보고 있음
            cooldown -= Time.deltaTime;
            if (cooldown <= 0f && !punching)
            {
                cooldown = attackInterval;
                punchTarget = target;
                if (attack != null)
                {
                    punching = true;
                    body.Play(attack, true);
                }
                else StartCoroutine(Punch(target));
            }
        }

        IEnumerator Punch(HumanUnit target)
        {
            punching = true;
            Vector3 dir = target.transform.position - transform.position;
            dir.z = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.right;
            Transform t = body.transform;
            for (float time = 0f; time < 0.12f; time += Time.deltaTime)
            {
                t.localPosition = bodyHome + dir * punchReach * (time / 0.12f);
                yield return null;
            }
            if (IsAlive && target != null && target.IsAlive) HitHuman(target);
            for (float time = 0f; time < 0.18f; time += Time.deltaTime)
            {
                t.localPosition = bodyHome + dir * punchReach * (1f - time / 0.18f);
                yield return null;
            }
            t.localPosition = bodyHome;
            punching = false;
        }

        public void TakeDamage(int amount)
        {
            if (!IsAlive) return;
            Hp -= Mathf.Max(1, amount);
            flinch = FlinchTime;
            if (!hpBar.gameObject.activeSelf) hpBar.gameObject.SetActive(true);   // 처음 맞을 때부터 체력바를 보인다
            UpdateHpBar();
            if (Hp <= 0) Die();
        }

        void Die()
        {
            IsAlive = false;
            foreach (HumanUnit h in blocked)
                if (h != null) h.ReleaseBlock(this);
            blocked.Clear();
            if (altar != null) altar.OnGolemDied(this);
            StopAllCoroutines();
            body.transform.localPosition = bodyHome;
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            hpBar.gameObject.SetActive(false);
            body.transform.localScale = Vector3.one;
            for (float time = 0f; time < 0.4f; time += Time.deltaTime)
            {
                float k = time / 0.4f;
                body.Renderer.color = new Color(1f, 1f, 1f, 1f - k);
                if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.4f * (1f - k));
                yield return null;
            }
            Destroy(gameObject);
        }

        // 제단이 사라질 때 (제물 등) 바로 치운다
        public void Dismiss()
        {
            if (IsAlive)
            {
                IsAlive = false;
                foreach (HumanUnit h in blocked)
                    if (h != null) h.ReleaseBlock(this);
                blocked.Clear();
            }
            Destroy(gameObject);
        }

        void UpdateHpBar()
        {
            float ratio = Mathf.Clamp01((float)Hp / maxHp);
            hpFill.localScale = new Vector3(hpBarWidth * ratio, hpFill.localScale.y, 1f);
            hpFill.localPosition = new Vector3(-hpBarWidth * 0.5f * (1f - ratio), 0f, 0f);
        }
    }
}
