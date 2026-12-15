using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 슬라임 둥지가 낳은 작은 슬라임 (기획서 v2.1):
    // 길가로 통통 뛰어가 기다리다가 → 둥지 사거리 안의 인간에게 뛰어가 → 가까워지면 포물선을 그리며 덮쳐 → 그 자리에서 터진다.
    // 터짐: 반경 안 인간 모두에게 피해 + 둔화 (가장 센 둔화 하나만, 같거나 센 것은 시간 갱신).
    //
    // 움직임은 그림에 맞춘다:
    //   - 뛰기: 공중에 떠 있는 프레임(airFrom~airTo)에만 앞으로 나아간다 (땅에 붙은 채 미끄러지지 않게)
    //   - 덮치기: 뛰기 그림의 공중 프레임(leap)을 보여 주며 코드가 대상까지 포물선으로 날린다 (대상이 움직이면 따라감)
    //   - 터짐: 제자리 폭발 그림(burst). 그림의 폭발 크기 ≈ 피해 반경(aoeRadius)
    // 웨이브가 끝나면 (기획서 5.1) 그 자리에서 옅어지며 사라지고, 둥지가 다음 슬라임을 다시 낳는다.
    public class SlimeUnit : MonoBehaviour, IWaveScoped
    {
        // 터질 때마다 맞힌 인간 수 (자동 테스트 기록용)
        public static event System.Action<int> Exploded;

        public SpriteAnimator body;
        public SpriteAnimData idle;
        public SpriteAnimData move;
        public SpriteAnimData leap;    // 덮칠 때 공중 자세
        public SpriteAnimData burst;   // 제자리 폭발. eventFrame = 터지는 순간
        [Tooltip("대상과 이만큼 가까워지면 덮친다 (칸)")]
        public float leapRange = 1.4f;
        public float leapTime = 0.4f;     // 덮치는 데 걸리는 시간 (초)
        public float leapHeight = 0.55f;  // 포물선 꼭대기 높이 (칸)
        [Tooltip("뛰기 애니메이션에서 공중에 떠 있는 프레임 번호 (이때만 앞으로 간다)")]
        public int airFrom = 4, airTo = 9;
        [Tooltip("두 번째 공중 구간 (12/16 에테르 시트는 한 바퀴에 두 번 뛴다). -1이면 없음")]
        public int airFrom2 = -1, airTo2 = -1;
        [Tooltip("공중 프레임 동안 코드가 몸을 띄우는 높이 (칸). 그림이 제자리에서 늘어나기만 해서")]
        public float hopLift = 0.1f;
        [Tooltip("뛰기 애니메이션 재생 배율: 빠를수록 한 번에 뛰는 거리가 짧아진다")]
        public float hopAnimSpeed = 1.3f;

        enum Mode { ToGuard, Guard, Chase, Leap, Burst }

        public bool IsLeaping => mode == Mode.Leap && body.transform.localPosition.y > leapHeight * 0.6f;   // 꼭대기 근처 (테스트 사진용)
        public bool Gone { get; private set; }   // 웨이브 끝으로 사라지는 중 (더 이상 싸우지 않음)

        SlimeNestTower nest;
        TowerData data;
        Vector2 guard;
        HumanUnit target;
        Mode mode;
        float retarget;
        Vector2 leapStart;
        Vector2 lastTargetPos;
        float leapTimer;
        bool exploded;
        SpriteRenderer shadow;
        static readonly Vector2 ShadowSize = new Vector2(0.55f, 0.17f);
        static readonly Color SplashColor = new Color(0.61f, 0.85f, 0.34f);   // 슬라임 몸 색 #9BD957
        const float ShadowAlpha = 0.35f;

        // 그림이 한 장뿐일 때 (12/14 새 화풍 슬라임, Ether 애니메이션 전까지) 코드가 움직임을 낸다:
        //   뛰기 = 몸을 포물선으로 띄우며 착지 때 납작해지고, 대기 = 천천히 숨 쉬듯 출렁인다.
        const float StillHopTime = 0.36f;     // 한 번 뛰는 시간 (초)
        const float StillHopHeight = 0.16f;   // 뛰는 높이 (칸)
        const float StillBreathTime = 1.4f;   // 대기 출렁임 한 번 (초)
        Vector3 bodyScale;
        float wobble;
        const float PopTime = 0.2f;           // 둥지 꼭대기에서 작게 튀어나와 제 크기가 되는 시간 (초)
        float age;

        void Awake()
        {
            body.EventFrame += OnEventFrame;
            body.Finished += OnFinished;
            bodyScale = body.transform.localScale;
        }

        static bool IsStill(SpriteAnimData anim) => anim != null && anim.frames != null && anim.frames.Length == 1;

        void Wobble(bool hopping)
        {
            wobble += Time.deltaTime;
            age += Time.deltaTime;
            float pop = age >= PopTime ? 1f : Mathf.Lerp(0.3f, 1f, 1f - Mathf.Pow(1f - age / PopTime, 2f));   // 태어날 때만 작게 시작
            Transform t = body.transform;
            if (hopping)
            {
                float lift = Mathf.Abs(Mathf.Sin(wobble * Mathf.PI / StillHopTime));   // 0 = 땅, 1 = 꼭대기
                float land = Mathf.Pow(1f - lift, 3f);                                  // 땅에 닿을 때만 납작
                t.localPosition = new Vector3(0f, StillHopHeight * lift, 0f);
                t.localScale = Vector3.Scale(bodyScale, new Vector3(1f + 0.12f * land - 0.04f * lift, 1f - 0.12f * land + 0.06f * lift, 1f)) * pop;
                if (shadow) shadow.transform.localScale = new Vector3(ShadowSize.x, ShadowSize.y * 2f, 1f) * (1f - 0.25f * lift) * pop;
            }
            else
            {
                float s = Mathf.Sin(wobble * Mathf.PI * 2f / StillBreathTime);
                t.localPosition = Vector3.zero;
                t.localScale = Vector3.Scale(bodyScale, new Vector3(1f + 0.03f * s, 1f - 0.03f * s, 1f));
            }
        }

        void ResetWobble()
        {
            body.transform.localPosition = Vector3.zero;
            body.transform.localScale = bodyScale;
            if (shadow) shadow.transform.localScale = new Vector3(ShadowSize.x, ShadowSize.y * 2f, 1f);
        }

        public void Init(SlimeNestTower owner, TowerData towerData, Vector2 guardPoint)
        {
            nest = owner;
            data = towerData;
            guard = guardPoint;
            mode = Mode.ToGuard;
            shadow = FxSprites.AddShadow(transform, ShadowSize, ShadowAlpha);
            body.Play(move, true);
            WaveScope.Add(this);
        }

        void OnDestroy() => WaveScope.Remove(this);

        public void EndWithWave()
        {
            if (Gone) return;
            Gone = true;
            enabled = false;   // 더 이상 쫓거나 덮치지 않는다 (사라지는 코루틴은 계속 돈다)
            StartCoroutine(FadeOut());
        }

        System.Collections.IEnumerator FadeOut()
        {
            SpriteRenderer r = body.Renderer;
            Color c = r.color;
            float shadowStart = shadow ? shadow.color.a : 0f;
            for (float time = 0f; time < 0.3f; time += Time.deltaTime)
            {
                float k = 1f - time / 0.3f;
                r.color = new Color(c.r, c.g, c.b, c.a * k);
                if (shadow) shadow.color = new Color(0f, 0f, 0f, shadowStart * k);
                yield return null;
            }
            Destroy(gameObject);
        }

        void Update()
        {
            StageManager stage = StageManager.Instance;
            if (stage == null || stage.IsOver || nest == null) return;

            switch (mode)
            {
                case Mode.ToGuard:
                    if (TryFindTarget()) break;
                    if (HopTo(guard)) { mode = Mode.Guard; body.speed = 1f; body.Play(idle, true); ResetWobble(); }
                    break;

                case Mode.Guard:
                    if (IsStill(idle)) Wobble(false);
                    retarget -= Time.deltaTime;
                    if (retarget <= 0f) { retarget = 0.2f; TryFindTarget(); }
                    break;

                case Mode.Chase:
                    if (!nest.InRange(target) && !TryFindTarget())
                    {
                        mode = Mode.ToGuard;
                        body.Play(move);
                        break;
                    }
                    Vector2 to = target.transform.position - transform.position;
                    if (to.magnitude <= leapRange) StartLeap();
                    else HopTo(target.transform.position);
                    break;

                case Mode.Leap:
                    FlyLeap();
                    break;
            }
        }

        bool TryFindTarget()
        {
            HumanUnit h = nest.FindTarget(transform.position);
            if (h == null) return false;
            target = h;
            if (mode != Mode.Chase) { mode = Mode.Chase; body.Play(move); }
            return true;
        }

        // 공중에 떠 있는 프레임에만 앞으로 간다. 도착하면 true
        bool HopTo(Vector2 point)
        {
            Vector2 pos = transform.position;
            Face(point.x - pos.x, 0.1f);
            float speed = data.summonMoveSpeed;
            if (body.Current == move && IsStill(move)) Wobble(true);   // 그림 한 장: 같은 속도로 가며 코드가 통통 띄운다
            else if (body.Current == move)
            {
                body.speed = hopAnimSpeed;
                int f = body.FrameIndex;
                bool second = airFrom2 >= 0 && airTo2 >= airFrom2;
                int airFrames = Mathf.Max(1, airTo - airFrom + 1 + (second ? airTo2 - airFrom2 + 1 : 0));
                // 공중 프레임에만 움직이되, 평균 속도는 summonMoveSpeed가 되게. 공중에서는 포물선으로 조금 띄운다
                float u = -1f;
                if (f >= airFrom && f <= airTo) u = (f - airFrom + 0.5f) / (airTo - airFrom + 1);
                else if (second && f >= airFrom2 && f <= airTo2) u = (f - airFrom2 + 0.5f) / (airTo2 - airFrom2 + 1);
                speed = u >= 0f ? speed * move.frames.Length / airFrames : 0f;
                body.transform.localPosition = new Vector3(0f, u >= 0f ? hopLift * Mathf.Sin(u * Mathf.PI) : 0f, 0f);
                if (shadow) shadow.transform.localScale = new Vector3(ShadowSize.x, ShadowSize.y * 2f, 1f) * (u >= 0f ? 1f - 0.2f * Mathf.Sin(u * Mathf.PI) : 1f);
            }
            Vector2 next = Vector2.MoveTowards(pos, point, speed * Time.deltaTime);
            transform.position = next;
            return (next - point).sqrMagnitude < 0.0004f;
        }

        // 좌우로 조금만 엇갈려도 휙휙 돌지 않게 threshold보다 클 때만 방향을 바꾼다 (그림은 오른쪽을 보고 있음)
        void Face(float dx, float threshold)
        {
            if (Mathf.Abs(dx) < threshold) return;
            body.Renderer.flipX = dx < 0f;
        }

        void StartLeap()
        {
            mode = Mode.Leap;
            leapStart = transform.position;
            lastTargetPos = target.transform.position;
            leapTimer = 0f;
            Face(lastTargetPos.x - leapStart.x, 0.05f);
            ResetWobble();
            body.speed = 1f;
            body.Renderer.sortingOrder = 2;   // 날아가는 동안은 인간 위에 그린다
            body.Play(leap, true);
        }

        // 땅 위 위치는 대상 쪽으로, 그림은 포물선 높이만큼 띄운다
        void FlyLeap()
        {
            if (target != null && target.IsAlive) lastTargetPos = target.transform.position;
            leapTimer += Time.deltaTime;
            float k = Mathf.Clamp01(leapTimer / leapTime);
            transform.position = Vector2.Lerp(leapStart, lastTargetPos, k);
            float lift = 4f * k * (1f - k);   // 0 → 1(꼭대기) → 0
            body.transform.localPosition = new Vector3(0f, leapHeight * lift, 0f);
            // 그림자는 땅에 남고, 높이 뜰수록 작고 옅어진다
            if (shadow)
            {
                shadow.transform.localScale = new Vector3(ShadowSize.x, ShadowSize.y * 2f, 1f) * (1f - 0.35f * lift);
                shadow.color = new Color(0f, 0f, 0f, ShadowAlpha * (1f - 0.45f * lift));
            }
            if (k < 1f) return;

            // 착지 → 그 자리에서 터진다 (슬라임 몸이 터지므로 그림자도 사라진다)
            if (shadow) shadow.enabled = false;
            body.transform.localPosition = Vector3.zero;
            body.Renderer.sortingOrder = 0;
            mode = Mode.Burst;
            exploded = false;
            if (burst == null || burst.frames == null || burst.frames.Length == 0)
            {
                Explode();   // 폭발 그림이 연결 안 됐을 때도 멈추지 않게
                Destroy(gameObject);
                return;
            }
            body.Play(burst, true);
        }

        void OnEventFrame(SpriteAnimData anim)
        {
            if (anim == burst && !Gone) Explode();
        }

        void Explode()
        {
            if (exploded) return;
            exploded = true;
            StageManager stage = StageManager.Instance;
            if (stage == null || stage.IsOver || nest == null) return;

            Vector2 center = transform.position;
            float radius = nest.BlastRadius;
            float radiusSquared = radius * radius;
            Fx.Splash(center, SplashColor, 10, 2.4f);   // 12/15 점액 방울이 사방으로 튄다
            int hits = 0;
            // 피해로 인간이 죽으면 목록이 바뀌므로 복사해서 돈다
            foreach (HumanUnit h in new List<HumanUnit>(stage.Humans))
            {
                if (h == null || !h.IsAlive) continue;
                if (((Vector2)h.transform.position - center).sqrMagnitude > radiusSquared) continue;
                h.ApplyStatus(StatusKind.Slow, nest.SlowPercent, nest.SlowDuration);
                if (nest.PoisonDps > 0f) h.ApplyStatus(StatusKind.Poison, nest.PoisonDps, nest.PoisonDuration);
                h.TakeDamage(nest.Damage);
                hits++;
            }
            Exploded?.Invoke(hits);
        }

        void OnFinished(SpriteAnimData anim)
        {
            if (anim == burst && !Gone) Destroy(gameObject);
        }
    }
}
