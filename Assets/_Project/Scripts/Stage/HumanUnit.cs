using System.Collections;
using UnityEngine;

namespace DemonCastle
{
    // 길을 따라 마왕성으로 가는 인간 한 명 (기획서 7.1, 13.2 EnemyPathing)
    // 2단계: 골렘에게 막히면 멈춰서 골렘을 때리고, 슬라임 자폭에 맞으면 잠깐 느려진다.
    // HumanData에 걷기/공격 애니메이션이 있으면 그림으로, 없으면 임시 원으로 보인다.
    public class HumanUnit : MonoBehaviour
    {
        public SpriteRenderer body;
        public SpriteAnimator anim;          // body와 같은 오브젝트
        public Transform hpBar;
        public Transform hpFill;
        public float hpBarWidth = 0.6f;
        public float laneSpread = 0.22f;   // 한 줄로 겹치지 않게 길 안에서 조금씩 흩어짐
        public Projectile arrowPrefab;     // 원거리병이 골렘에게 쏘는 화살
        public Vector2 bowOffset = new Vector2(0.2f, 0.28f);   // 오른쪽을 볼 때 화살이 나가는 곳 (발 기준)
        static readonly Color SlowTint = new Color(0.5f, 1f, 0.3f);   // 슬라임 둔화 색 (프리팹 값이 아니라 코드 값을 쓴다)

        // 걷는 방향에 따라 고르는 그림: 가로·대각선 = 옆모습, 거의 세로 = 뒷모습(위로) / 앞모습(아래로)
        public enum WalkFacing { Side, Up, Down }

        public HumanData Data { get; private set; }
        public WalkFacing Facing { get; private set; }
        public int Hp { get; private set; }
        public bool IsAlive { get; private set; }
        public float Progress { get; private set; }   // 지금까지 걸어온 거리. 클수록 성에 가깝다(타워 조준용)
        public GolemUnit Blocker { get; private set; }
        public bool ShootingGolem => rangedTarget != null && IsAlive;
        public float SlowPercent { get; private set; }
        // 화살·투사체가 노리는 곳 (그림이면 몸 가운데, 원이면 중심)
        public Vector3 AimPoint => transform.position + Vector3.up * aimHeight;

        StageManager stage;
        PathRoute route;
        int nextPoint;
        Vector3 laneOffset;
        float slowTimer;
        float attackCooldown;
        bool attacking;
        GolemUnit attackTarget;   // 지금 휘두르는/쏘는 대상
        GolemUnit rangedTarget;   // 원거리병이 멈춰서 쏘는 골렘
        bool animated;
        float aimHeight;
        Color baseColor = Color.white;
        SpriteRenderer shadow;
        Vector3 bodyScale = Vector3.one;
        float flinch;   // 맞았을 때 잠깐 움찔 (남은 시간)

        // 체력바: 얇고 작게, 처음엔 숨겼다가 한 번이라도 맞으면 보인다 (화면 기준 폭 약 26px, 두께 3px)
        const float BarWidth = 0.4f;
        const float BarHeight = 0.045f;
        const float FlinchTime = 0.1f;

        void Awake()
        {
            if (anim != null)
            {
                anim.EventFrame += OnAnimEvent;
                anim.Finished += OnAnimFinished;
            }
        }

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

            animated = anim != null && data.walk != null && data.walk.frames.Length > 0;
            if (animated)
            {
                // 그림은 발이 기준점: 길 위에 서 있고, 체력바는 머리 위
                baseColor = Color.white;
                body.transform.localScale = Vector3.one;
                float top = data.walk.frames[0].bounds.max.y;
                hpBar.localPosition = new Vector3(0f, top + 0.08f, 0f);
                aimHeight = top * 0.5f;
                Facing = WalkFacing.Side;
                if (route.Count > 1) UpdateFacing(route.GetPoint(1) - route.GetPoint(0));
                SpriteAnimData first = WalkClip();
                anim.Play(first, true, Random.value * first.Duration);
                if (first != data.walk) body.flipX = false;
            }
            else
            {
                baseColor = data.placeholderColor;
                body.transform.localScale = Vector3.one * data.placeholderSize;
                hpBar.localPosition = new Vector3(0f, data.placeholderSize * 0.5f + 0.15f, 0f);
                aimHeight = 0f;
                if (anim != null) anim.enabled = false;
            }
            body.color = baseColor;
            bodyScale = body.transform.localScale;
            shadow = FxSprites.AddShadow(transform, animated ? new Vector2(0.48f, 0.17f) : new Vector2(0.4f, 0.14f), 0.32f);
            SetupHpBar();
            UpdateHpBar();
        }

        // 뒤에 있는 유닛의 막대가 앞 유닛 막대를 가리지 않게 막대 전체를 한 덩어리(SortingGroup)로 정렬한다
        void SetupHpBar()
        {
            hpBarWidth = BarWidth;
            Transform back = hpBar.Find("Back");
            if (back) back.localScale = new Vector3(BarWidth + 0.03f, BarHeight + 0.03f, 1f);
            hpFill.localScale = new Vector3(BarWidth, BarHeight, 1f);
            var group = hpBar.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = hpBar.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingOrder = 50;
            if (back) back.GetComponent<SpriteRenderer>().sortingOrder = 0;
            hpFill.GetComponent<SpriteRenderer>().sortingOrder = 1;
            hpBar.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsAlive || stage.IsOver) return;

            TickFlinch();
            TickSlow();
            if (animated) anim.speed = 1f - SlowPercent;
            if (Blocker != null && !Blocker.IsAlive) Blocker = null;
            if (!attacking)
            {
                // 원거리병은 막히지 않고 앞쪽 골렘을 멀리서 쏜다, 근접병은 골렘에게 막힌다
                if (Data.ranged) rangedTarget = FindGolemToShoot();
                else if (Blocker == null) TryGetBlocked();
            }

            if (Blocker != null || rangedTarget != null || attacking)
            {
                Fight();
                return;
            }

            Vector3 before = transform.position;
            Walk(Data.moveSpeed * (1f - SlowPercent) * Time.deltaTime);
            Vector3 moved = transform.position - before;
            UpdateFacing(moved);
            SpriteAnimData clip = WalkClip();
            PlayWalk(clip);
            if (clip == Data.walk) Face(moved.x);
            else body.flipX = false;   // 앞·뒷모습은 뒤집지 않는다 (방패는 늘 왼팔)
            if (nextPoint >= route.Count) ReachCastle();
        }

        // 세로 성분이 가로의 1.4배(약 55도)를 넘으면 앞·뒷모습으로, 1배(45도) 아래로 내려오면 옆모습으로.
        // 들어가고 나오는 기준을 다르게 해서 굽은 길에서 그림이 깜빡이지 않게 한다.
        void UpdateFacing(Vector2 dir)
        {
            if (dir.sqrMagnitude < 1e-10f) return;
            float ax = Mathf.Abs(dir.x), ay = Mathf.Abs(dir.y);
            if (Facing == WalkFacing.Side)
            {
                if (ay > ax * 1.4f) Facing = dir.y > 0f ? WalkFacing.Up : WalkFacing.Down;
            }
            else if (ay < ax) Facing = WalkFacing.Side;
            else Facing = dir.y > 0f ? WalkFacing.Up : WalkFacing.Down;
        }

        SpriteAnimData WalkClip()
        {
            if (Facing == WalkFacing.Up && Data.walkUp != null) return Data.walkUp;
            if (Facing == WalkFacing.Down && Data.walkDown != null) return Data.walkDown;
            return Data.walk;
        }

        // 걷기끼리 바뀔 때는 한 바퀴 중 같은 위치(박자)에서 이어서 재생한다
        void PlayWalk(SpriteAnimData clip)
        {
            if (!animated || clip == null) return;
            SpriteAnimData current = anim.Current;
            if (current == clip) { anim.Play(clip); return; }
            bool fromWalk = current != null && (current == Data.walk || current == Data.walkUp || current == Data.walkDown);
            float phase = fromWalk && current.Duration > 0f ? Mathf.Repeat(anim.PlayTime, current.Duration) / current.Duration : 0f;
            anim.Play(clip, true, phase * clip.Duration);
        }

        void Walk(float step)
        {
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
        }

        void Play(SpriteAnimData clip)
        {
            if (animated && clip != null) anim.Play(clip);
        }

        // 그림은 오른쪽(성 쪽)을 보고 있다
        void Face(float dx)
        {
            if (Mathf.Abs(dx) > 0.0005f) body.flipX = dx < 0f;
        }

        // ---------- 골렘 길막 ----------

        // 자리가 남은 골렘 가까이 오면 그 골렘에게 막힌다
        void TryGetBlocked()
        {
            Vector2 p = transform.position;
            foreach (GolemUnit golem in GolemUnit.Active)
            {
                if (!golem.CanBlock) continue;
                if (((Vector2)golem.transform.position - p).sqrMagnitude > golem.blockRadius * golem.blockRadius) continue;
                if (golem.TryBlock(this))
                {
                    Blocker = golem;
                    attackCooldown = Data.attackInterval * 0.5f;
                    return;
                }
            }
        }

        // 원거리병: 사거리 안에서 앞쪽(가는 방향)에 있는 살아 있는 골렘 중 가장 가까운 것
        GolemUnit FindGolemToShoot()
        {
            if (nextPoint >= route.Count) return null;
            Vector2 p = transform.position;
            Vector2 ahead = ((Vector2)(route.GetPoint(nextPoint) + laneOffset) - p).normalized;
            GolemUnit best = null;
            float bestSqr = Data.attackRange * Data.attackRange;
            foreach (GolemUnit golem in GolemUnit.Active)
            {
                if (!golem.IsAlive) continue;
                Vector2 to = (Vector2)golem.transform.position - p;
                float sqr = to.sqrMagnitude;
                if (sqr > bestSqr) continue;
                if (sqr > 0.09f && Vector2.Dot(to.normalized, ahead) < -0.3f) continue;   // 이미 지나친 골렘은 무시
                best = golem;
                bestSqr = sqr;
            }
            return best;
        }

        // 근접병은 막은 골렘을 휘둘러 때리고, 원거리병은 멈춰서 화살을 쏜다
        void Fight()
        {
            attackCooldown -= Time.deltaTime;
            GolemUnit foe = Blocker != null ? Blocker : rangedTarget;
            if (attacking || foe == null) return;   // 휘두르는 중이면 끝까지 (골렘이 쓰러졌으면 끝난 뒤 다시 걷는다)

            Face(foe.transform.position.x - transform.position.x);
            if (attackCooldown > 0f)
            {
                Play(Data.idle != null ? Data.idle : Data.walk);
                return;
            }
            attackCooldown = Data.attackInterval;
            attackTarget = foe;
            if (animated && Data.attack != null)
            {
                attacking = true;
                anim.Play(Data.attack, true);   // 피해는 휘두르는/시위를 놓는 프레임(eventFrame)에
            }
            else Hit(foe);
        }

        void Hit(GolemUnit foe)
        {
            if (foe == null || !foe.IsAlive) return;
            if (Data.ranged && arrowPrefab != null)
            {
                float dir = body.flipX ? -1f : 1f;
                Vector3 from = transform.position + new Vector3(bowOffset.x * dir, bowOffset.y, 0f);
                Instantiate(arrowPrefab, from, Quaternion.identity).LaunchAt(foe, Data.attackDamage);
            }
            else
            {
                // 골렘 몸에서 이 인간 쪽 가장자리에 돌가루 반짝임
                Vector3 toMe = transform.position - foe.transform.position;
                Vector3 at = foe.AimPoint + new Vector3(Mathf.Sign(toMe.x) * 0.2f, Random.Range(-0.08f, 0.08f), 0f);
                HitSpark.Spawn(at, HitSpark.Stone, 0.4f);
                foe.TakeDamage(Data.attackDamage);
            }
        }

        void OnAnimEvent(SpriteAnimData clip)
        {
            if (Data == null || clip != Data.attack || !IsAlive) return;
            Hit(attackTarget);
        }

        void OnAnimFinished(SpriteAnimData clip)
        {
            if (Data != null && clip == Data.attack) attacking = false;
        }

        // 골렘이 쓰러지면 다시 걷는다
        public void ReleaseBlock(GolemUnit golem)
        {
            if (Blocker == golem) Blocker = null;
        }

        // ---------- 둔화 (가장 센 것 하나만, 같거나 센 것이 오면 시간 갱신) ----------

        public void ApplySlow(float percent, float duration)
        {
            if (!IsAlive || percent <= 0f || duration <= 0f) return;
            if (percent > SlowPercent + 0.001f) { SlowPercent = percent; slowTimer = duration; }
            else if (percent >= SlowPercent - 0.001f) slowTimer = Mathf.Max(slowTimer, duration);
            else return;
            body.color = Color.Lerp(baseColor, SlowTint, animated ? 0.45f : 0.55f);   // 점액 초록빛 (너무 진하면 다른 적처럼 보여서 절반 정도)
        }

        void TickSlow()
        {
            if (slowTimer <= 0f) return;
            slowTimer -= Time.deltaTime;
            if (slowTimer > 0f) return;
            SlowPercent = 0f;
            body.color = baseColor;
        }

        // ---------- 피해·제거 ----------

        // 피해 = 공격력 - 방어 (최소 1)
        public void TakeDamage(int amount)
        {
            if (!IsAlive) return;
            Hp -= Mathf.Max(1, amount - Data.armor);
            if (!hpBar.gameObject.activeSelf) hpBar.gameObject.SetActive(true);   // 처음 맞을 때부터 체력바를 보인다
            UpdateHpBar();
            flinch = FlinchTime;
            if (Hp <= 0) Remove(killed: true);
        }

        // 맞으면 잠깐 옆으로 퍼지고 납작해졌다 돌아온다
        void TickFlinch()
        {
            if (flinch <= 0f) return;
            flinch -= Time.deltaTime;
            float k = Mathf.Clamp01(flinch / FlinchTime);
            body.transform.localScale = Vector3.Scale(bodyScale, new Vector3(1f + 0.12f * k, 1f - 0.12f * k, 1f));
        }

        void ReachCastle() => Remove(killed: false);

        void Remove(bool killed)
        {
            IsAlive = false;
            if (Blocker != null) Blocker.Unblock(this);
            Blocker = null;
            stage.OnHumanRemoved(this, killed);
            if (killed && animated) StartCoroutine(FadeOut());
            else Destroy(gameObject);
        }

        // 쓰러지면 잠깐 깜빡이며 사라진다 (죽는 시트 대신)
        IEnumerator FadeOut()
        {
            hpBar.gameObject.SetActive(false);
            anim.enabled = false;
            body.transform.localScale = bodyScale;
            Color c = baseColor;
            Color sc = shadow != null ? shadow.color : Color.clear;
            float shadowAlpha = sc.a;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                float k = t / 0.4f;
                c.a = (Mathf.Repeat(t, 0.1f) < 0.05f ? 0.35f : 1f) * (1f - k);
                body.color = c;
                if (shadow != null) { sc.a = shadowAlpha * (1f - k); shadow.color = sc; }
                yield return null;
            }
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
