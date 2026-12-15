using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 길을 막는 우리 편 유닛의 수치. 주인(골렘 제단, 언데드 묘지, 전투 간부)이 정해서 준다.
    public struct BlockerStats
    {
        public int maxHp, damage, blockCount;
        public float punchInterval;
        public float damageTaken;   // 받는 피해 배율 (0.6 = 40% 덜 받음)
        public float lifetime;      // 0이 아니면 매초 최대 체력의 1/lifetime을 잃는다 (언데드 하수인)
    }

    // 막는 유닛을 부른 쪽. 수치를 주고, 사라지면 알림을 받는다.
    public interface IBlockerOwner
    {
        BlockerStats GetBlockerStats(GolemUnit unit);
        void OnBlockerGone(GolemUnit unit, bool waveEnded);
    }

    // 길을 막는 우리 편 유닛 (처음엔 골렘만 있어서 이름이 GolemUnit).
    //   골렘 (골렘 제단): 길 위 고정 지점에 서서 인간을 blockCount명까지 막고 한 명씩 주먹으로 때린다.
    //   언데드 하수인 (언데드 묘지, 12/14): 죽은 인간의 그림을 회녹색으로 칠해 쓴다. 길을 거꾸로 걸어가다 인간을 만나면 서서 막는다.
    //                                     매초 체력이 줄어 lifetime초 뒤 쓰러진다. 하수인이 죽인 인간은 다시 일어나지 않는다.
    //   전투 간부 (12/14): 골렘처럼 서서 막는다. 쓰러지면 간부가 다시 부른다.
    // 쓰러지면 막혀 있던 인간이 다시 걷고, 주인이 다시 부른다.
    // 주먹은 공격 시트로, 시트가 없으면 몸을 앞으로 내밀었다 돌아오는 움직임으로 대신한다.
    // 웨이브가 끝나면 (기획서 5.1) 옅어지며 사라진다.
    public class GolemUnit : MonoBehaviour, IWaveScoped
    {
        public static readonly List<GolemUnit> Active = new List<GolemUnit>();

        public SpriteAnimator body;
        public SpriteAnimData idle;
        public SpriteAnimData attack;        // 주먹 내려찍기. eventFrame에 피해 (없으면 몸을 내미는 움직임으로 대신)
        public SpriteAnimData walk;          // 하수인이 길을 거꾸로 걸을 때 (없으면 idle)
        public Transform hpBar;
        public Transform hpFill;
        public float hpBarWidth = 0.7f;
        public float blockRadius = 0.6f;     // 인간이 이 거리 안으로 오면 막힌다 (칸). 옆으로는 1.05칸으로 더 넓다 (InBlockRange)
        public float punchReach = 0.14f;
        public float bodyHalfWidth = 0.42f;  // 몸통·팔 반폭 (칸). 막힌 인간은 여기서 무기 길이만큼 떨어진 옆자리에 선다
        public float aimHeight = 0.45f;      // 인간 궁수의 화살이 노리는 높이 (몸 가운데)
        public float barHeight = 0.86f;      // 체력바 높이
        public Vector2 shadowSize = new Vector2(0.9f, 0.28f);
        public Color tint = Color.white;     // 몸 색 (하수인 = 회녹색)
        public Color barColor = new Color(0f, 0f, 0f, 0f);   // 체력바 색 (투명 = 프리팹 그대로)
        public bool isMinion;                // 언데드 하수인: 이 유닛이 죽인 인간은 일어나지 않는다
        [Tooltip("0보다 크면 내려찍기: 공격 순간 이 반경(칸) 안의 인간 모두에게 피해 (12/16 제물 거대 골렘)")]
        public float slamRadius;

        public bool IsAlive { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp => maxHp;
        public Vector3 AimPoint => transform.position + Vector3.up * aimHeight;
        public bool CanBlock => IsAlive && blocked.Count < blockCount;
        public int BlockedCount => blocked.Count;
        public IReadOnlyList<HumanUnit> Blocked => blocked;
        public bool Punching => punching;
        public HumanUnit PunchTarget => punchTarget;
        public bool FacingLeft => body.Renderer.flipX;
        public bool Marching => marchRoute != null;
        public IBlockerOwner Owner => owner;

        readonly List<HumanUnit> blocked = new List<HumanUnit>();
        IBlockerOwner owner;
        int maxHp, blockCount, damage;
        float attackInterval, cooldown, flinch, damageTaken = 1f, lifetime, decayCarry;
        bool punching, appearing;
        HumanUnit punchTarget;
        Vector3 bodyHome, bodyBase = Vector3.one;
        SpriteRenderer shadow;
        // 길을 거꾸로 걷기 (하수인)
        PathRoute marchRoute;
        float marchLane;   // 길 가운데에서 옆으로 벗어난 거리 (칸)

        // 길 점 i에서의 옆 방향 (앞뒤 점을 이은 방향의 수직, 길이 1)
        Vector2 MarchSide(int i)
        {
            int last = marchRoute.Count - 1;
            i = Mathf.Clamp(i, 0, last);
            Vector2 d = (Vector2)marchRoute.GetPoint(Mathf.Min(i + 1, last)) - (Vector2)marchRoute.GetPoint(Mathf.Max(i - 1, 0));
            return d.sqrMagnitude < 1e-8f ? Vector2.zero : new Vector2(-d.y, d.x).normalized;
        }
        int marchNext;
        float marchSpeed;

        const float BarWidth = 0.56f;    // 화면 기준 폭 약 36px
        const float BarHeight = 0.05f;
        const float FlinchTime = 0.1f;
        const float MarchStopDistance = 0.9f;   // 걷는 하수인 앞 이 거리 안에 인간이 오면 서서 막는다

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
            if (slamRadius > 0f) { Slam(); return; }
            HumanUnit target = punchTarget != null && punchTarget.IsAlive ? punchTarget : blocked.Find(h => h != null && h.IsAlive && h.InPlace);
            if (target != null) HitHuman(target);
        }

        void HitHuman(HumanUnit target)
        {
            HitSpark.Spawn(target.AimPoint + new Vector3(0f, -0.05f, 0f), HitSpark.Punch, 0.5f);
            if (isMinion) target.MarkMinionHit();
            target.TakeDamage(damage);
        }

        // 두 주먹으로 땅을 찍는다: 주먹이 닿는 곳(골렘 발 앞) 둘레의 인간 모두에게 피해 + 흙먼지·돌 조각·퍼지는 고리
        void Slam()
        {
            StageManager stage = StageManager.Instance;
            if (stage == null) return;
            Vector3 at = transform.position;
            Fx.Dust(at, slamRadius * 0.8f, Fx.Dirt, 10, 0.6f);
            Fx.Debris(at + Vector3.up * 0.1f, Fx.StoneChip, Fx.Dirt, 6, 1.5f);
            TowerFx.Ring(at, slamRadius, new Color(0.85f, 0.75f, 0.55f, 0.7f), 0.4f, -3, 0.5f);   // 땅 충격파: 몸 위에 그리면 몸 전체가 뿌옇게 보였다 (12/16 사진)
            float r = slamRadius + 0.12f;
            foreach (HumanUnit h in new List<HumanUnit>(stage.Humans))
            {
                if (h == null || !h.IsAlive) continue;
                if (((Vector2)(h.transform.position - at)).sqrMagnitude > r * r) continue;
                HitHuman(h);
            }
        }

        void OnAnimFinished(SpriteAnimData clip)
        {
            if (clip != attack) return;
            punching = false;
            body.Play(idle, true);
        }

        // ---------- 정한 자리까지 걸어간다 (12/16 제물 거대 골렘: 제단 자리에서 솟아 길 위 방어 지점으로) ----------
        Vector2 walkGoal;
        float walkSpeed;
        bool walking;
        public bool Walking => walking;

        public void WalkTo(Vector2 goal, float speed)
        {
            walkGoal = goal;
            walkSpeed = speed;
            walking = true;
        }

        void StopWalk()
        {
            if (!walking) return;
            walking = false;
            if (!punching && idle != null) body.Play(idle, true);
        }

        void WalkStep()
        {
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, new Vector3(walkGoal.x, walkGoal.y, before.z), walkSpeed * Time.deltaTime);
            float dx = transform.position.x - before.x;
            if (Mathf.Abs(dx) > 0.0005f) body.Renderer.flipX = dx < 0f;
            if (walk != null && body.Current != walk) body.Play(walk, true);
            if (((Vector2)transform.position - walkGoal).sqrMagnitude < 0.0004f) StopWalk();
        }

        public void Init(IBlockerOwner by) => Init(by, true);

        // appear = false: 소환 그림(제물 소환)이 이미 솟아오르는 모습을 보여 줬을 때는 코드로 다시 솟지 않는다
        public void Init(IBlockerOwner by, bool appear)
        {
            owner = by;
            ReadStats(true);
            cooldown = 0.5f;
            IsAlive = true;
            bodyHome = body.transform.localPosition;
            bodyBase = body.transform.localScale;
            body.Renderer.color = tint;
            if (idle != null) body.Play(idle, true, Random.value * idle.Duration);
            shadow = FxSprites.AddShadow(transform, shadowSize, 0.4f);
            SetupHpBar();
            UpdateHpBar();
            if (appear) StartCoroutine(Appear());
            WaveScope.Add(this);
        }

        void ReadStats(bool fill)
        {
            BlockerStats s = owner.GetBlockerStats(this);
            int previousMaxHp = maxHp;
            maxHp = Mathf.Max(1, s.maxHp);
            Hp = fill ? maxHp : Mathf.Clamp(Hp + maxHp - previousMaxHp, 1, maxHp);
            blockCount = Mathf.Max(1, s.blockCount);
            attackInterval = Mathf.Max(0.1f, s.punchInterval);
            damage = Mathf.Max(0, s.damage);
            damageTaken = s.damageTaken > 0f ? s.damageTaken : 1f;
            lifetime = s.lifetime;
        }

        // 길을 거꾸로 걷기 시작한다 (언데드 하수인). nextIndex = 죽은 인간이 향하던 다음 지점 → 그 앞 지점부터 거꾸로
        public void StartMarch(PathRoute route, int nextIndex, float speed)
        {
            if (route == null || route.Count < 2) return;
            marchRoute = route;
            marchNext = Mathf.Clamp(nextIndex - 1, 0, route.Count - 1);
            marchSpeed = speed;
            // 12/15 일어난 자리의 좌우 위치를 지키며 걷는다 (길 가운데 점으로 비스듬히 모여들지 않게)
            Vector2 side = MarchSide(marchNext);
            Vector2 centre = route.GetPoint(marchNext);
            marchLane = side.sqrMagnitude > 0f ? Mathf.Clamp(Vector2.Dot((Vector2)transform.position - centre, side), -0.4f, 0.4f) : 0f;
        }

        void StopMarch()
        {
            if (marchRoute == null) return;
            marchRoute = null;
            if (!punching && idle != null) body.Play(idle, true);
        }

        void OnDestroy() => WaveScope.Remove(this);

        public void EndWithWave()
        {
            if (!IsAlive) return;   // 이미 쓰러져 사라지는 중
            Vanish(waveEnded: true);
        }

        // 강화·진화·간부 효과가 바뀐 직후: 체력(늘어난 만큼 회복), 막는 수, 주먹 간격을 다시 읽는다
        public void RefreshStats()
        {
            if (!IsAlive) return;
            ReadStats(false);
            UpdateHpBar();
        }

        // 체력바: 얇고 작게, 처음엔 숨겼다가 맞으면 보인다. 막대 전체를 한 덩어리로 정렬한다
        void SetupHpBar()
        {
            hpBarWidth = BarWidth;
            Transform back = hpBar.Find("Back");
            if (back) back.localScale = new Vector3(BarWidth + 0.03f, BarHeight + 0.03f, 1f);
            hpFill.localScale = new Vector3(BarWidth, BarHeight, 1f);
            hpBar.localPosition = new Vector3(0f, barHeight, 0f);
            var group = hpBar.GetComponent<UnityEngine.Rendering.SortingGroup>();
            if (group == null) group = hpBar.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingOrder = 50;
            if (back) back.GetComponent<SpriteRenderer>().sortingOrder = 0;
            var fill = hpFill.GetComponent<SpriteRenderer>();
            fill.sortingOrder = 1;
            if (barColor.a > 0f) fill.color = barColor;
            // 하수인은 처음부터 체력이 줄어드니 바로 보인다
            hpBar.gameObject.SetActive(lifetime > 0f);
        }

        // 소환 빛이 닿은 자리에서 솟아오르듯 커진다
        IEnumerator Appear()
        {
            appearing = true;
            Transform t = body.transform;
            for (float time = 0f; time < 0.35f; time += Time.deltaTime)
            {
                float k = time / 0.35f;
                t.localScale = Vector3.Scale(bodyBase, new Vector3(Mathf.Lerp(1.25f, 1f, k), Mathf.Lerp(0.2f, 1f, k), 1f));
                body.Renderer.color = new Color(tint.r, tint.g, tint.b, tint.a * k);
                if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.4f * k);
                yield return null;
            }
            t.localScale = bodyBase;
            body.Renderer.color = tint;
            if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.4f);   // 배속이 빨라 마지막 프레임을 건너뛰어도 끝까지 진하게
            appearing = false;
        }

        // ---------- 막은 인간이 서서 싸울 자리 ----------
        // 인간 그림의 공격은 옆모습뿐이라, 위·아래에서 와도 골렘의 왼쪽이나 오른쪽 옆에 서야 무기가 골렘에 닿아 보인다.
        // 한쪽에 줄 5개: 가운데 → 위(뒤) → 아래(앞) → 더 위 → 더 아래. 바깥 줄일수록 조금 더 떨어진다.
        static readonly Vector2[] Rows =
        {
            new Vector2(0f, 0f), new Vector2(0.05f, 0.2f), new Vector2(0.05f, -0.2f), new Vector2(0.1f, 0.38f), new Vector2(0.1f, -0.38f),
        };
        readonly Dictionary<HumanUnit, Vector2Int> spots = new Dictionary<HumanUnit, Vector2Int>();   // (쪽 -1/1, 줄 번호)

        // 골렘 중심에서 인간 발까지 가로 거리: 몸 반폭 + 무기가 닿는 길이 - 겹침
        // (반폭 0.42는 주먹까지라서, 무기를 휘두르는 높이의 몸통·다리에 닿으려면 0.16칸 더 들어와야 한다. 몽둥이병 0.67, 방패병 0.52)
        public float EngageDistance(HumanUnit h) => Mathf.Clamp(bodyHalfWidth + h.Reach - 0.16f, 0.5f, 0.9f);

        // 막히는 범위: 위·아래로 blockRadius, 옆으로 1.05칸인 네모.
        // 옆자리에서 싸우는 인간은 골렘에서 가로 최대 약 0.95칸에 서므로, 뒤따라온 인간이 (길 가운데가 아닌 줄로 와도)
        // 그 사람을 밟고 지나가기 전에 막히게 한다.
        public bool InBlockRange(HumanUnit h)
        {
            Vector2 d = h.transform.position - transform.position;
            return Mathf.Abs(d.x) <= Mathf.Max(blockRadius, 1.05f) && Mathf.Abs(d.y) <= blockRadius;
        }

        public Vector2 SpotFor(HumanUnit h)
        {
            if (!spots.TryGetValue(h, out Vector2Int s)) return h.transform.position;
            Vector2 row = Rows[s.y];
            return (Vector2)transform.position + new Vector2(s.x * (EngageDistance(h) + row.x), row.y);
        }

        // 비어 있는 자리 중 이 인간에게서 가장 가까운 곳. 골렘 너머 반대쪽은 몸을 뚫고 지나가야 해서 웬만하면 피한다.
        Vector2Int PickSpot(HumanUnit h)
        {
            Vector2 me = h.transform.position - transform.position;
            float d = EngageDistance(h);
            Vector2Int best = new Vector2Int(me.x < 0f ? -1 : 1, 0);
            float bestCost = float.MaxValue;
            foreach (int side in new[] { -1, 1 })
                for (int r = 0; r < Rows.Length; r++)
                {
                    var key = new Vector2Int(side, r);
                    if (spots.ContainsValue(key)) continue;
                    Vector2 at = new Vector2(side * (d + Rows[r].x), Rows[r].y);
                    float cost = Vector2.Distance(me, at) + r * 0.15f;   // 안쪽 줄 먼저 (무리가 좁게 모여야 지나가는 인간이 비켜 갈 틈이 남는다)
                    if (Mathf.Abs(me.x) > 0.15f && Mathf.Sign(me.x) != side) cost += 1f;
                    if (cost < bestCost) { bestCost = cost; best = key; }
                }
            return best;
        }

        public bool TryBlock(HumanUnit human)
        {
            if (!CanBlock || blocked.Contains(human)) return false;
            StopMarch();   // 걷던 하수인은 그 자리에 서서 막는다
            StopWalk();    // 방어 지점으로 걷던 거대 골렘도 그 자리에서 막는다
            spots[human] = PickSpot(human);
            blocked.Add(human);
            return true;
        }

        public void Unblock(HumanUnit human)
        {
            blocked.Remove(human);
            spots.Remove(human);
        }

        // 자리에 도착한 인간 중에서 때린다: 지금 때리던 상대 → 가장 가까운 상대
        HumanUnit PickTarget()
        {
            if (punchTarget != null && punchTarget.IsAlive && punchTarget.InPlace && blocked.Contains(punchTarget)) return punchTarget;
            HumanUnit best = null;
            float bestSqr = float.MaxValue;
            foreach (HumanUnit h in blocked)
            {
                if (h == null || !h.IsAlive || !h.InPlace) continue;
                float sqr = (h.transform.position - transform.position).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = h; }
            }
            return best;
        }

        void Update()
        {
            if (!IsAlive) return;
            // 맞으면 잠깐 옆으로 퍼지고 납작해졌다 돌아온다 (붉게 번쩍이면 다른 골렘처럼 보여서)
            if (flinch > 0f && !appearing)
            {
                flinch -= Time.deltaTime;
                float k = Mathf.Clamp01(flinch / FlinchTime);
                body.transform.localScale = Vector3.Scale(bodyBase, new Vector3(1f + 0.07f * k, 1f - 0.07f * k, 1f));
            }

            StageManager stage = StageManager.Instance;
            if (stage == null || stage.IsOver) return;

            // 하수인: 매초 최대 체력의 1/lifetime을 잃는다
            if (lifetime > 0f)
            {
                decayCarry += maxHp / lifetime * Time.deltaTime;
                int loss = Mathf.FloorToInt(decayCarry);
                if (loss > 0)
                {
                    decayCarry -= loss;
                    Hp -= loss;
                    UpdateHpBar();
                    if (Hp <= 0) { Vanish(waveEnded: false); return; }
                }
            }

            blocked.RemoveAll(h => h == null || !h.IsAlive);
            if (spots.Count != blocked.Count)
                foreach (HumanUnit gone in new List<HumanUnit>(spots.Keys))
                    if (!blocked.Contains(gone)) spots.Remove(gone);
            if (blocked.Count == 0)
            {
                if (marchRoute != null) March(stage);
                else if (walking) WalkStep();
                return;
            }

            // 때릴 상대(자리에 도착한 인간)를 본다. 아직 걸어오는 중이면 가장 먼저 막은 인간 쪽을 보고 기다린다.
            HumanUnit target = PickTarget();
            HumanUnit look = target != null ? target : blocked[0];
            if (!punching) body.Renderer.flipX = look.transform.position.x < transform.position.x;   // 그림은 오른쪽을 보고 있음
            if (target == null) return;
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

        // 길을 거꾸로 걷다가 앞에 막을 수 있는 인간이 오면 선다 (막히는 건 인간 쪽에서 TryBlock으로)
        void March(StageManager stage)
        {
            foreach (HumanUnit h in stage.Humans)
            {
                if (h == null || !h.IsAlive || h.Blocker != null || h.IsCocooned) continue;
                if (((Vector2)(h.transform.position - transform.position)).sqrMagnitude < MarchStopDistance * MarchStopDistance)
                {
                    StopMarch();
                    return;
                }
            }
            Vector3 target = marchRoute.GetPoint(marchNext) + (Vector3)(MarchSide(marchNext) * marchLane);
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, new Vector3(target.x, target.y, before.z), marchSpeed * Time.deltaTime);
            float dx = transform.position.x - before.x;
            if (Mathf.Abs(dx) > 0.0005f) body.Renderer.flipX = dx < 0f;
            if (walk != null && body.Current != walk) body.Play(walk, true);
            if (((Vector2)(transform.position - target)).sqrMagnitude < 0.0004f)
            {
                if (marchNext == 0) StopMarch();   // 길 처음까지 왔으면 그 자리에서 기다린다
                else marchNext--;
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
            Hp -= Mathf.Max(1, Mathf.RoundToInt(amount * damageTaken));
            flinch = FlinchTime;
            if (!hpBar.gameObject.activeSelf) hpBar.gameObject.SetActive(true);   // 처음 맞을 때부터 체력바를 보인다
            UpdateHpBar();
            if (Hp <= 0) Vanish(waveEnded: false);
        }

        // 쓰러지거나(waveEnded false) 웨이브가 끝나서(true) 사라진다. 막혀 있던 인간은 다시 걷는다
        void Vanish(bool waveEnded)
        {
            IsAlive = false;
            marchRoute = null;
            walking = false;
            foreach (HumanUnit h in blocked)
                if (h != null) h.ReleaseBlock(this);
            blocked.Clear();
            spots.Clear();
            if (owner != null && !(owner is Object o && o == null)) owner.OnBlockerGone(this, waveEnded);
            StopAllCoroutines();
            body.transform.localPosition = bodyHome;
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            hpBar.gameObject.SetActive(false);
            body.transform.localScale = bodyBase;
            for (float time = 0f; time < 0.4f; time += Time.deltaTime)
            {
                float k = time / 0.4f;
                body.Renderer.color = new Color(tint.r, tint.g, tint.b, tint.a * (1f - k));
                if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.4f * (1f - k));
                yield return null;
            }
            Destroy(gameObject);
        }

        // 주인이 사라질 때 (판매, 제물 등) 바로 치운다
        public void Dismiss()
        {
            if (IsAlive)
            {
                IsAlive = false;
                foreach (HumanUnit h in blocked)
                    if (h != null) h.ReleaseBlock(this);
                blocked.Clear();
                spots.Clear();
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
