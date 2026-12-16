using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 길을 따라 마왕성으로 가는 인간 한 명 (기획서 7.1, 13.2 EnemyPathing)
    // 2단계: 골렘에게 막히면 골렘이 정해 준 옆자리(왼쪽/오른쪽)까지 걸어가서 옆모습으로 때리고, 슬라임 자폭에 맞으면 잠깐 느려진다.
    // 상태이상(둔화·속박·독·받는 피해 증가)은 StatusEffects 한 곳에서 관리한다 (ApplyStatus).
    // 궁수는 막히지 않고, 화면 안에 들어온 뒤 자기 길 앞쪽의 골렘을 포물선 화살로 쏜다.
    // 골렘이 꽉 차서 막히지 않고 지나갈 때는 골렘과 그 옆에서 싸우는 인간들을 비어 있는 쪽으로 비켜 걷는다.
    // HumanData에 걷기/공격 애니메이션이 있으면 그림으로, 없으면 임시 원으로 보인다.
    public class HumanUnit : MonoBehaviour
    {
        public SpriteRenderer body;
        public SpriteAnimator anim;          // body와 같은 오브젝트
        public Transform hpBar;
        public Transform hpFill;
        public float hpBarWidth = 0.6f;
        public float laneSpread = 0.4f;    // 길 가운데에서 옆으로 최대 이만큼 벗어나 걷는다 (12/15: 0.22면 모두 길 한가운데 한 줄로 걸어 어색함. 길 폭 약 1.5칸)
        public Projectile arrowPrefab;     // 원거리병이 골렘에게 쏘는 화살
        public Vector2 bowOffset = new Vector2(0.2f, 0.28f);   // 오른쪽을 볼 때 화살이 나가는 곳 (발 기준)

        // 상태이상 색 (프리팹 값이 아니라 코드 값을 쓴다). 여러 개가 걸리면 앞쪽 것 하나만: 속박 > 독 > 둔화 > 받는 피해 증가
        static readonly StatusKind[] TintOrder = { StatusKind.Bind, StatusKind.Poison, StatusKind.Slow, StatusKind.Vulnerable };
        static Color TintOf(StatusKind kind) => kind switch
        {
            StatusKind.Slow => new Color(0.5f, 1f, 0.3f),        // 점액 초록
            StatusKind.Bind => new Color(0.72f, 0.76f, 0.9f),    // 거미줄 잿빛
            StatusKind.Poison => new Color(0.72f, 0.38f, 1f),    // 독 보라
            _ => new Color(1f, 0.5f, 0.38f),                      // 받는 피해 증가: 붉은빛
        };

        // 걷는 방향에 따라 고르는 그림: 가로·대각선 = 옆모습, 거의 세로 = 뒷모습(위로) / 앞모습(아래로)
        public enum WalkFacing { Side, Up, Down }

        public HumanData Data { get; private set; }
        public WalkFacing Facing { get; private set; }
        public int Hp { get; private set; }
        // 이 판의 최대 체력 = 병종 체력 x 스테이지 난이도 (StageData.humanHpScale, 12/14)
        public int MaxHp { get; private set; }
        public bool IsAlive { get; private set; }
        public float Progress { get; private set; }   // 지금까지 걸어온 거리. 클수록 성에 가깝다(타워 조준용)
        public GolemUnit Blocker { get; private set; }
        public bool InPlace { get; private set; }     // 막힌 뒤 골렘 옆 싸울 자리에 도착했다 (그 전에는 걸어가는 중)
        public float Reach { get; private set; }      // 발 기준점에서 무기 끝까지 앞쪽 거리 (공격 그림의 가장 먼 곳, 칸)
        public bool ShootingGolem => rangedTarget != null && IsAlive;
        // 상태이상 (둔화·속박·독·받는 피해 증가). 걸 때는 ApplyStatus를 쓴다
        public StatusEffects Status { get; } = new StatusEffects();
        public float SlowPercent => Status.Strength(StatusKind.Slow);
        public bool IsBound => Status.Has(StatusKind.Bind);
        // 걷기·애니메이션 속도 배율: 속박·고치면 0, 둔화면 (1 - 둔화)
        float MoveFactor => IsBound || IsCocooned ? 0f : 1f - SlowPercent;
        float VulnerableFactor => 1f + Status.Strength(StatusKind.Vulnerable);
        public int Armor => Mathf.Max(0, Data.armor - Mathf.RoundToInt(Status.Strength(StatusKind.Shred)));
        public bool IsElite => Data != null && Data.elite;

        // 거미 고치 (12/14): 죽거나 거미 둥지가 팔릴 때까지 걷지도 공격하지도 못하고, 매초 최대 체력의 일부를 잃는다
        public SpiderNestTower CocoonOwner { get; private set; }
        public bool IsCocooned => wrapped && CocoonOwner != null;
        // 언데드 유령불 (12/14 저주 → 12/15 유령불): 불이 붙은 채 죽으면 (하수인이 죽인 게 아니면) 묘지가 하수인으로 일으킨다
        public UndeadCryptTower Curser { get; private set; }
        public bool IsCursed => Curser != null;
        public bool DiedInCocoon { get; private set; }
        internal PathRoute Route => route;
        internal int NextPoint => nextPoint;
        bool wrapped, pendingMinionHit, lastHitByMinion;
        float drainCarry;
        SpriteRenderer cocoonSprite;
        float burnTime, burnDps, burnCarry, burnSeed, burnAge;   // 유령불 (12/15)
        // 12/15 몸 전체가 타는 유령불: 몸 뒤 큰 불길(burnBack) + 몸 앞 아랫도리 작은 불 두 갈래 (묘지 불꽃 그림, FxArt)
        SpriteRenderer burnBack, burnBase, burnFrontA, burnFrontB;
        static readonly Color BurnTint = new Color(0.6f, 0.82f, 1f);        // 타는 동안 몸이 창백한 푸른빛으로 일렁인다
        static readonly Color BurnSmoke = new Color(0.62f, 0.78f, 1f, 0.32f);
        static readonly Color PoisonFog = new Color(0.7f, 0.48f, 0.95f, 1f);
        // 12/15 맞을 때 하얗게 번쩍 (몸 재질을 잠깐 한 색 실루엣으로)
        float flashTime;
        Material bodyMaterial;
        Color tintColor = Color.white;   // 상태이상 색 (RefreshTint). 번쩍임·불이 끝나면 이 색으로 돌아온다
        bool Burning => burnBack != null && burnBack.enabled && burnTime > 0f;
        // 화살·투사체가 노리는 곳 (그림이면 몸 가운데, 원이면 중심)
        public Vector3 AimPoint => transform.position + Vector3.up * aimHeight;

        StageManager stage;
        PathRoute route;
        int nextPoint;
        float laneSide;   // 길 가운데에서 옆으로 벗어나 걷는 거리 (칸, ±laneSpread)

        // 길 점 i에서 길의 옆 방향(앞뒤 점을 이은 방향의 수직)으로 laneSide만큼. 굽은 길에서도 앞뒤가 아니라 옆으로만 벗어난다
        Vector3 LaneOffset(int i)
        {
            int last = route.Count - 1;
            i = Mathf.Clamp(i, 0, last);
            Vector2 d = (Vector2)route.GetPoint(Mathf.Min(i + 1, last)) - (Vector2)route.GetPoint(Mathf.Max(i - 1, 0));
            if (d.sqrMagnitude < 1e-8f) return Vector3.zero;
            d.Normalize();
            return new Vector3(-d.y, d.x, 0f) * laneSide;
        }
        float poisonCarry;   // 독 피해 중 아직 주지 않은 소수점 부분
        int tintMask;        // 지금 색이 반영하고 있는 상태이상 (바뀌면 색을 다시 칠한다)
        float attackCooldown;
        bool attacking;
        GolemUnit attackTarget;   // 지금 휘두르는/쏘는 대상
        GolemUnit rangedTarget;   // 원거리병이 멈춰서 쏘는 골렘
        const int RangedVolleySize = 3;
        const float AdvanceAfterVolley = 1.3f;
        int shotsFromPosition;
        float rangedAdvanceRemaining;
        bool animated;
        float aimHeight;
        Color baseColor = Color.white;
        SpriteRenderer shadow;
        Vector3 bodyScale = Vector3.one;
        float flinch;   // 맞았을 때 잠깐 움찔 (남은 시간)

        // 막히지 않고 골렘 곁을 지나갈 때(골렘이 꽉 참 / 궁수) 골렘과 그 옆에서 싸우는 인간들을 비켜 걷는다.
        // detour = 걸어가는 줄(길 + LaneOffset)에서 옆으로 비켜 있는 양. 길 따라 걷기는 줄 위에서 계산하고 그림만 옆으로 옮긴다.
        Vector2 detour;
        GolemUnit detourGolem;
        float detourSide;
        static readonly List<Vector2> detourSpans = new List<Vector2>();
        const float DetourRampIn = 1.5f;    // 비켜야 할 것들 앞 이 거리부터 조금씩 옆으로
        const float DetourRampOut = 0.7f;   // 다 지나간 뒤 이 거리 동안 원래 줄로 돌아온다
        const float DetourLateralRatio = 0.65f;   // 옆걸음 속도 = 걷는 속도의 65% 이하 (옆모습이 앞·뒷모습으로 바뀌지 않는 각도)

        // 체력바: 얇고 작게, 처음엔 숨겼다가 한 번이라도 맞으면 보인다 (화면 기준 폭 약 26px, 두께 3px)
        const float BarWidth = 0.4f;
        const float BarHeight = 0.045f;
        const float FlinchTime = 0.1f;

        // 인간 그림 크기 배율 (12/8 사용자 결정: 화면 키 42px → 약 45px, 12/10: 1.1배 → 약 46px,
        // 12/13 사용자 결정: 1.2배 더 → 1.32, 약 55px (1.3배는 시험만 함). 12/14 사용자 결정: 그 1.2배를 1.1배로 → 1.1 x 1.1 = 1.21, 약 51px.
        // 전투 수치는 아직 안 맞춤). 해골 소환병·장군(HumanUnit.ArtScale을 쓰는 것)도 같이 바뀐다.
        // 그림만 키우지 않고, 그림에서 재는 값(무기 닿는 거리, 그림자, 체력바 높이, 화살 나가는 곳, 싸우는 인간 비켜 걷기 범위)도 같이 키운다.
        public const float ArtScale = 1.21f;
        // 12/15 사용자 결정: 적 병사만 10% 작게 (약 51px → 46px). 하수인·간부는 ArtScale 그대로
        public const float EnemyArtScale = ArtScale * 0.9f;

        // 걸음 박자 (12/8 시험): Ether 걷기 그림은 보폭이 짧아서, 발이 안 미끄러지는 박자로는 종종걸음처럼 빠르다.
        // 1 = 발이 땅에 딱 붙는 박자, 0.75 = 25% 느리게 (대신 발이 조금 앞으로 미끄러짐). 되돌리려면 1로.
        public const float WalkTempo = 0.75f;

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
            MaxHp = Mathf.Max(1, Mathf.RoundToInt(data.maxHp * (owner != null && owner.Stage != null ? owner.Stage.humanHpScale : 1f)));
            Hp = MaxHp;
            IsAlive = true;
            Progress = 0f;
            nextPoint = 1;
            shotsFromPosition = 0;
            rangedAdvanceRemaining = 0f;
            laneSide = Random.Range(-1f, 1f) * laneSpread;
            transform.position = route.GetPoint(0) + LaneOffset(0);

            animated = anim != null && data.walk != null && data.walk.frames.Length > 0;
            if (animated)
            {
                // 그림은 발이 기준점: 길 위에 서 있고, 체력바는 머리 위
                baseColor = data.tint;   // 같은 그림을 색만 바꿔 다른 병종으로 (총병, 정예)
                body.transform.localScale = Vector3.one * (EnemyArtScale * data.sizeScale);
                float top = data.walk.frames[0].bounds.max.y * EnemyArtScale * data.sizeScale;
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
            tintColor = baseColor;
            bodyScale = body.transform.localScale;
            InPlace = false;
            Reach = 0.3f;
            if (animated && data.attack != null)
                foreach (Sprite s in data.attack.frames)
                    if (s != null) Reach = Mathf.Max(Reach, s.bounds.max.x * EnemyArtScale * data.sizeScale);
            // 그림자는 그림 키에 맞춘다 (키 0.6칸 = 예전 58px 유닛 기준 크기, 새 화풍은 그만큼 작게)
            Vector2 shadowSize = animated
                ? new Vector2(0.48f, 0.17f) * Mathf.Clamp(data.walk.frames[0].bounds.max.y * EnemyArtScale * data.sizeScale / 0.6f, 0.6f, 1.3f)
                : new Vector2(0.4f, 0.14f);
            shadow = FxSprites.AddShadow(transform, shadowSize, 0.32f);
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
            TickFlash();
            if (!IsAlive || stage.IsOver) return;

            TickFlinch();
            TickStatus();
            if (!IsAlive) return;   // 독으로 쓰러짐
            TickBurn();
            if (!IsAlive) return;   // 유령불로 쓰러짐
            TickStatusFx();
            // 걷기 fps는 "이동 속도 / 그림 보폭"으로 정해져 있다(HumanBuilder). 그림을 ArtScale배 키우면 보폭도 그만큼 길어지므로
            // 걷기만 그만큼 늦춰야 발이 땅에서 미끄러지지 않는다. 거기에 걸음 박자(WalkTempo)를 곱한다.
            // 공격은 박자(피해 프레임)를 지키려고 그대로 둔다. 속박이면 그림도 멈춘다 (휘두르던 공격도 그 자리에서 멈췄다가 풀리면 이어서).
            if (animated) anim.speed = MoveFactor * (IsWalkClip(anim.Current) ? WalkTempo / (EnemyArtScale * Data.sizeScale) : 1f);
            if (Blocker != null && !Blocker.IsAlive) ReleaseBlock(Blocker);
            if (wrapped)
            {
                if (CocoonOwner == null) Unwrap();   // 거미 둥지가 팔렸다
                else { TickCocoon(); return; }        // 고치: 걷기·공격 모두 멈춤
            }
            if (Burning) AnimateBurn();
            if (IsBound) return;    // 속박: 걷기·공격 모두 멈춤
            if (!attacking)
            {
                // 원거리병은 막히지 않고 앞쪽 골렘을 멀리서 쏜다, 근접병은 골렘에게 막힌다
                if (Data.ranged)
                {
                    // 한 자리에서 세 번 쏘면 공격 동작을 마친 뒤 전진한다.
                    if (shotsFromPosition >= RangedVolleySize)
                        rangedAdvanceRemaining = AdvanceAfterVolley;
                    rangedTarget = rangedAdvanceRemaining > 0f ? null : FindGolemToShoot();
                    if (rangedTarget == null) shotsFromPosition = 0;
                }
                else if (Blocker == null) TryGetBlocked();
            }

            // 막혔으면 먼저 골렘 옆 싸울 자리까지 걸어간다 (그 자리에서 옆모습으로 골렘을 보고 때린다)
            if (Blocker != null && !InPlace)
            {
                WalkToSpot();
                return;
            }

            if (Blocker != null || rangedTarget != null || attacking)
            {
                Fight();
                return;
            }

            Vector3 before = transform.position;
            float speed = Data.moveSpeed * MoveFactor;
            float step = speed * Time.deltaTime;
            Vector2 laneBefore = (Vector2)before - detour;
            transform.position = new Vector3(laneBefore.x, laneBefore.y, before.z);
            Walk(step);
            if (rangedAdvanceRemaining > 0f)
                rangedAdvanceRemaining -= step;
            Vector2 lane = transform.position;
            Vector2 want = WantedDetour(lane, lane - laneBefore);
            detour = Vector2.MoveTowards(detour, want, speed * DetourLateralRatio * Time.deltaTime);
            transform.position = new Vector3(lane.x + detour.x, lane.y + detour.y, before.z);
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

        bool IsWalkClip(SpriteAnimData clip) => clip != null && (clip == Data.walk || clip == Data.walkUp || clip == Data.walkDown);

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
                Vector3 target = route.GetPoint(nextPoint) + LaneOffset(nextPoint);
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

#if UNITY_EDITOR
        // 자동 테스트용: 길을 따라 distance만큼 바로 옮긴다 (골렘 바로 앞에서 출발시키기)
        public void DevAdvance(float distance) => Walk(distance);
#endif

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
            foreach (GolemUnit golem in GolemUnit.Active)
            {
                if (!golem.CanBlock || !golem.InBlockRange(this)) continue;
                if (golem.TryBlock(this))
                {
                    Blocker = golem;
                    InPlace = false;
                    detour = Vector2.zero;   // 여기부터는 실제 위치에서 골렘 옆자리로 걸어간다
                    return;
                }
            }
        }

        // 걸어가는 줄 위의 지금 위치(lane)와 이번 걸음(step) 기준으로, 옆으로 얼마나 비켜야 하는지.
        //   비킬 것 = 앞뒤로 가까운 살아 있는 골렘 하나(꽉 차서 나를 막아 줄 수 없거나, 내가 궁수일 때) + 그 골렘에게 막힌 인간들.
        //   각각 발밑 타원을 걸음 방향의 옆축에 비춘 구간으로 보고, 내 줄(옆 위치 0)이 들어 있는 구간 덩어리의 바깥 끝까지 비킨다.
        //   한 번 고른 쪽(위·아래 또는 왼쪽·오른쪽)은 그 골렘을 다 지날 때까지 바꾸지 않는다.
        Vector2 WantedDetour(Vector2 lane, Vector2 step)
        {
            if (step.sqrMagnitude < 1e-10f) return detour;
            Vector2 dir = step.normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x);

            GolemUnit golem = null;
            float golemAlong = 0f;
            foreach (GolemUnit g in GolemUnit.Active)
            {
                if (g == null || !g.IsAlive) continue;
                if (!Data.ranged && g.CanBlock) continue;   // 나를 막아 줄 골렘이면 비키지 않고 막힌다
                Vector2 rel = (Vector2)g.transform.position - lane;
                float along = Vector2.Dot(rel, dir);
                if (along > 2.4f || along < -1.6f || Mathf.Abs(Vector2.Dot(rel, perp)) > 1.6f) continue;
                if (golem == null || Mathf.Abs(along) < Mathf.Abs(golemAlong)) { golem = g; golemAlong = along; }
            }
            if (golem == null) { detourGolem = null; return Vector2.zero; }

            // 비킬 것들을 옆축 구간 [아래, 위]로 모은다 (골렘 몸: 가로 0.62, 세로 0.34 / 싸우는 인간: 0.3, 0.16 × 그림 배율)
            detourSpans.Clear();
            float alongMin = float.MaxValue, alongMax = float.MinValue;
            AddSpan(golem.transform.position, 0.62f, 0.34f);
            foreach (HumanUnit h in golem.Blocked)
                if (h != null && h != this && h.IsAlive) AddSpan(h.transform.position, 0.3f * EnemyArtScale, 0.16f * EnemyArtScale);

            void AddSpan(Vector2 p, float rx, float ry)
            {
                Vector2 rel = p - lane;
                float lat = Vector2.Dot(rel, perp);
                float c = 1f / Mathf.Sqrt((perp.x / rx) * (perp.x / rx) + (perp.y / ry) * (perp.y / ry));
                detourSpans.Add(new Vector2(lat - c, lat + c));
                float along = Vector2.Dot(rel, dir);
                alongMin = Mathf.Min(alongMin, along);
                alongMax = Mathf.Max(alongMax, along);
            }

            // 내 줄(0)이 들어 있는 구간 덩어리 [lo, hi] (겹치거나 거의 붙은 구간은 하나로)
            float lo = 0f, hi = 0f;
            bool inside = false, grew = true;
            while (grew)
            {
                grew = false;
                foreach (Vector2 s in detourSpans)
                {
                    bool touches = inside ? (s.x <= hi + 0.05f && s.y >= lo - 0.05f) : (s.x < 0f && s.y > 0f);
                    if (!touches) continue;
                    if (!inside) { lo = s.x; hi = s.y; inside = true; grew = true; }
                    else if (s.x < lo - 1e-4f || s.y > hi + 1e-4f) { lo = Mathf.Min(lo, s.x); hi = Mathf.Max(hi, s.y); grew = true; }
                }
            }
            if (!inside) return Vector2.zero;

            // 덜 비켜도 되는 쪽으로. 아직 멀리 있을 때는 무리가 바뀌면(새로 막힌 인간) 쪽을 다시 고르고, 가까워지면 고정한다.
            float lead = alongMin - 0.35f;
            float trail = -(alongMax + 0.3f);
            if (detourGolem != golem)
            {
                detourGolem = golem;
                detourSide = hi <= -lo ? 1f : -1f;
            }
            else if (lead > 0.5f)   // 0.1칸 넘게 더 나을 때만 바꾼다 (양쪽이 비슷하면 왔다 갔다 하지 않게)
            {
                if (detourSide > 0f && hi > -lo + 0.1f) detourSide = -1f;
                else if (detourSide < 0f && -lo > hi + 0.1f) detourSide = 1f;
            }
            float shift = detourSide > 0f ? hi + 0.04f : lo - 0.04f;

            // 비킬 것들 앞에서는 서서히, 옆을 지나는 동안은 다, 지나간 뒤에는 서서히 원래 줄로
            float w = 1f;
            if (lead > 0f) w = 1f - lead / DetourRampIn;
            else if (trail > 0f) w = 1f - trail / DetourRampOut;
            w = Mathf.Clamp01(w);
            w = w * w * (3f - 2f * w);
            return perp * (shift * w);
        }

        // 골렘이 정해 준 옆자리까지 걷는다. 걷는 방향에 맞는 그림(옆·앞·뒤)으로, 도착하면 골렘 쪽을 본다.
        void WalkToSpot()
        {
            Vector2 spot = Blocker.SpotFor(this);
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, spot, Data.moveSpeed * MoveFactor * Time.deltaTime);
            Vector3 moved = transform.position - before;
            if (((Vector2)transform.position - spot).sqrMagnitude < 0.0004f)
            {
                InPlace = true;
                Facing = WalkFacing.Side;
                Face(Blocker.transform.position.x - transform.position.x);
                attackCooldown = 0.15f;   // 도착하면 곧바로 첫 공격 (늦게 휘두르다 먼저 쓰러지지 않게)
                Play(Data.idle != null ? Data.idle : Data.walk);
                return;
            }
            UpdateFacing(moved);
            SpriteAnimData clip = WalkClip();
            PlayWalk(clip);
            if (clip == Data.walk) Face(moved.x);
            else body.flipX = false;
        }

        // 골렘 옆자리에서 다시 걸을 때: 지금 위치에서 가장 가까운 길 구간을 찾아 그 끝 점부터 따라간다
        // (골렘 옆자리가 다음 점을 이미 지나 있으면 뒤로 돌아가지 않게)
        void RejoinRoute()
        {
            if (route == null || route.Count < 2) return;
            Vector2 p = transform.position - LaneOffset(nextPoint);
            float best = float.MaxValue;
            int next = nextPoint;
            int from = Mathf.Max(0, nextPoint - 3), to = Mathf.Min(route.Count - 2, nextPoint + 2);
            for (int i = from; i <= to; i++)
            {
                Vector2 a = route.GetPoint(i);
                Vector2 ab = (Vector2)route.GetPoint(i + 1) - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) { best = d; next = t > 0.95f ? i + 2 : i + 1; }
            }
            nextPoint = Mathf.Clamp(next, 1, route.Count - 1);
        }

        // 원거리병: 사거리 안에서, 내 길 위 앞쪽에 서 있는 살아 있는 골렘 중 가장 가까운 것.
        // 화면 밖에서는 쏘지 않는다 (보이지 않는 곳에서 화살만 날아오지 않게, 화면 안으로 걸어 들어온 뒤에 쏜다).
        GolemUnit FindGolemToShoot()
        {
            if (nextPoint >= route.Count) return null;
            Vector2 p = transform.position;
            if (!OnScreen(p)) return null;
            float myAlong = route.DistanceAlong(p - (Vector2)LaneOffset(nextPoint));
            GolemUnit best = null;
            float bestSqr = Data.attackRange * Data.attackRange;
            foreach (GolemUnit golem in GolemUnit.Active)
            {
                if (!golem.IsAlive) continue;
                Vector2 g = golem.transform.position;
                float sqr = (g - p).sqrMagnitude;
                if (sqr > bestSqr) continue;
                if (route.DistanceTo(g) > 0.6f) continue;                      // 다른 길의 골렘
                if (route.DistanceAlong(g) < myAlong - 0.3f) continue;         // 이미 지나친 골렘
                best = golem;
                bestSqr = sqr;
            }
            return best;
        }

        // 화면(가로 20칸 x 세로 11.25칸, 가운데 0,0) 안에 몸 전체가 보이는지 (발 기준, 머리 높이만큼 위쪽 여유)
        static bool OnScreen(Vector2 p) => Mathf.Abs(p.x) < 9.6f && p.y < 5.625f - 0.6f && p.y > -5.625f + 0.15f;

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
            if (Data.ranged) shotsFromPosition++;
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
            Projectile shot = Data.shot != null ? Data.shot : arrowPrefab;   // 총병은 총알 (12/15)
            if (Data.ranged && shot != null)
            {
                float dir = body.flipX ? -1f : 1f;
                Vector2 off = Data.shotOffset != Vector2.zero ? Data.shotOffset : bowOffset;
                Vector3 from = transform.position + new Vector3(off.x * dir, off.y, 0f) * EnemyArtScale;
                ObjectPool.Get(shot, from, Quaternion.identity).LaunchAt(foe, Data.attackDamage, dir);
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
            if (Blocker != golem) return;
            Blocker = null;
            InPlace = false;
            detour = Vector2.zero;
            if (IsAlive) RejoinRoute();   // 골렘 옆자리(길 밖일 수도 있음)에서 길로 돌아간다
        }

        // ---------- 상태이상 (규칙은 StatusEffects: 같은 종류는 가장 센 것 하나, 같은 세기면 시간 갱신) ----------

        // 걸리거나 갱신되면 true (약해서 무시됐거나 속박 면역이면 false).
        //   둔화: value = 느려지는 비율, 속박: value = 1 + immunityAfter(풀린 뒤 면역 초), 독: value = 초당 피해, 받는 피해 증가: value = 늘어나는 비율
        public bool ApplyStatus(StatusKind kind, float value, float duration, float immunityAfter = 0f)
        {
            if (!IsAlive || !Status.Apply(kind, value, duration, immunityAfter)) return false;
            RefreshTint();
            return true;
        }

        void TickStatus()
        {
            float dt = Time.deltaTime;
            // 독: 초당 피해를 소수점까지 모았다가 1 이상이 될 때마다 준다 (방어 무시, 받는 피해 증가는 적용, 움찔하지 않음)
            if (Status.Has(StatusKind.Poison))
            {
                poisonCarry += Status.Strength(StatusKind.Poison) * VulnerableFactor * Mathf.Min(dt, Status.TimeLeft(StatusKind.Poison));
                int poison = Mathf.FloorToInt(poisonCarry + 0.001f);
                if (poison > 0)
                {
                    poisonCarry -= poison;
                    lastHitByMinion = false;
                    ApplyDamage(poison, false);
                    if (!IsAlive) return;
                }
            }
            else poisonCarry = 0f;
            Status.Tick(dt);
            if (Status.ActiveMask != tintMask) RefreshTint();
        }

        // 걸린 상태이상 중 가장 앞 순서 하나의 색을 절반쯤 섞는다 (너무 진하면 다른 적처럼 보여서)
        void RefreshTint()
        {
            tintMask = Status.ActiveMask;
            Color c = baseColor;
            foreach (StatusKind kind in TintOrder)
                if (Status.Has(kind)) { c = Color.Lerp(baseColor, TintOf(kind), animated ? 0.45f : 0.55f); break; }
            if (IsCocooned) c = Color.Lerp(baseColor, Color.white, 0.6f);   // 고치가 가장 앞 (기획서 2장)
            tintColor = c;
            if (flashTime <= 0f) body.color = c;
        }

        // ---------- 피해·제거 ----------

        // 피해 = 공격력 - 방어 (최소 1). ignoreArmor면 방어를 빼지 않는다 (마법사 등).
        // 받는 피해 증가가 걸려 있으면 그 비율만큼 더 받는다 (방어를 뺀 뒤에 곱한다).
        public void TakeDamage(int amount, bool ignoreArmor = false)
        {
            if (!IsAlive) return;
            lastHitByMinion = pendingMinionHit;
            pendingMinionHit = false;
            int dealt = Mathf.Max(1, amount - (ignoreArmor ? 0 : Armor));
            if (Status.Has(StatusKind.Vulnerable)) dealt = Mathf.Max(dealt, Mathf.RoundToInt(dealt * VulnerableFactor));
            ApplyDamage(dealt, true);
        }

        // ---------- 하수인·고치·저주·끌어오기 (12/14) ----------

        // 언데드 하수인의 주먹: 다음 피해가 하수인 것임을 표시 (하수인이 죽인 인간은 일어나지 않는다)
        internal void MarkMinionHit() => pendingMinionHit = true;

        // 거미 고치로 감는다 (걷기·공격 멈춤). 고치 그림은 몸을 덮는 흰 타원
        internal void Wrap(SpiderNestTower by)
        {
            if (!IsAlive) return;
            CocoonOwner = by;
            wrapped = true;
            drainCarry = 0f;
            if (cocoonSprite == null)
            {
                cocoonSprite = new GameObject("Cocoon").AddComponent<SpriteRenderer>();
                cocoonSprite.transform.SetParent(transform, false);
                cocoonSprite.sprite = FxSprites.Cocoon;
                cocoonSprite.sortingOrder = body.sortingOrder + 1;
            }
            float height = Mathf.Max(0.45f, aimHeight * 2f);
            cocoonSprite.transform.localPosition = new Vector3(0f, height * 0.48f, 0f);
            cocoonSprite.transform.localScale = new Vector3(height * 0.62f, height, 1f);
            cocoonSprite.enabled = true;
            RefreshTint();
        }

        // 거미 둥지가 팔리면 고치가 풀려 다시 걷는다
        internal void Unwrap()
        {
            wrapped = false;
            CocoonOwner = null;
            if (cocoonSprite != null) cocoonSprite.enabled = false;
            RefreshTint();
        }

        // 12/15 상태 효과 알갱이: 독 = 보라 거품이 몸에서 올라온다, 유령불 = 하늘색 불씨가 튄다
        float statusFxTimer;
        static readonly Color PoisonBubble = new Color(0.78f, 0.5f, 1f, 0.9f);
        void TickStatusFx()
        {
            statusFxTimer -= Time.deltaTime;
            if (statusFxTimer > 0f) return;
            bool poisoned = Status.Has(StatusKind.Poison);
            bool burning = Burning;
            if (!poisoned && !burning) { statusFxTimer = 0.1f; return; }
            statusFxTimer = Random.Range(0.22f, 0.34f);
            if (poisoned && Random.value < 0.6f) Fx.PoisonWisp(transform.position, PoisonFog);
            if (poisoned)
                FxBit.Spawn(FxSprites.Bubble, transform.position + new Vector3(Random.Range(-0.14f, 0.14f), aimHeight * Random.Range(0.5f, 1.4f), 0f),
                        PoisonBubble, Random.Range(0.07f, 0.11f), 0.6f, 49)
                    .Move(new Vector2(Random.Range(-0.1f, 0.1f), 0.55f));
            if (burning)
            {
                // 불씨는 몸 여기저기서, 가끔 머리 위로 옅은 연기
                float top = Mathf.Max(0.3f, aimHeight * 2f);
                Fx.Embers(transform.position + new Vector3(Random.Range(-0.12f, 0.12f), top * Random.Range(0.3f, 0.95f), 0f), UndeadCryptTower.FlameColor, 1, 0.04f);
                if (Random.value < 0.3f)
                    FxBit.Spawn(FxArt.Smoke(), transform.position + new Vector3(Random.Range(-0.08f, 0.08f), top * 1.05f, 0f), BurnSmoke, 0.1f, Random.Range(0.6f, 0.8f), 47)
                        .Move(new Vector2(Random.Range(-0.15f, 0.15f), Random.Range(0.45f, 0.7f)), 0f, 1f).Grow(0.22f).Flip(Random.value < 0.5f);
            }
        }

        void TickCocoon()
        {
            // 12/15 고치 안에서 꿈틀거린다
            if (cocoonSprite != null)
                cocoonSprite.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 6f + (GetInstanceID() & 31)) * 4f);
            drainCarry += MaxHp * CocoonOwner.DrainFor(this) * Time.deltaTime;
            int drain = Mathf.FloorToInt(drainCarry);
            if (drain > 0)
            {
                drainCarry -= drain;
                lastHitByMinion = false;
                ApplyDamage(drain, false);
                if (!IsAlive) return;
            }
            float execute = CocoonOwner.ExecuteThreshold;
            if (execute > 0f && Hp <= MaxHp * execute)
            {
                stage.Popup("먹어 치움", transform.position + Vector3.up * 0.5f, new Color(0.95f, 0.95f, 1f));
                lastHitByMinion = false;
                ApplyDamage(Hp, false);
            }
        }

        // 언데드 묘지의 유령불 (12/15, 예전 "저주"): seconds 동안 초당 dps 피해 (방어 무시, 움찔하지 않음).
        //   불이 붙은 채 죽으면 (누가 죽이든) 마지막으로 불을 붙인 묘지의 하수인으로 일어난다. 다시 붙으면 남은 시간이 긴 쪽으로.
        //   몸 전체가 푸른 불에 탄다 (AnimateBurn).
        internal void Ignite(UndeadCryptTower by, float seconds, float dps)
        {
            if (!IsAlive) return;
            Curser = by;
            burnTime = Mathf.Max(burnTime, seconds);
            burnDps = dps;
            if (burnSeed == 0f) burnSeed = Random.Range(1f, 100f);
            if (burnBack == null)
            {
                burnBack = MakeBurnSprite("BurnBack", FxArt.GhostFlame, false);
                burnBase = MakeBurnSprite("BurnBase", FxArt.GhostFlame, true);
                burnFrontA = MakeBurnSprite("BurnFrontA", FxArt.GhostTongue, true);
                burnFrontB = MakeBurnSprite("BurnFrontB", FxArt.GhostTongue, true);
                burnFrontB.flipX = true;
            }
            if (!burnBack.enabled) burnAge = 0f;
            SetBurnVisible(true);
        }

        // 몸에 붙는 불 그림 하나. 정렬 순서는 몸과 같고(0) 그림 가운데 높이로 앞뒤가 정해진다 (몸 뒤 큰 불은 가운데가 몸보다 위, 앞 불은 아래)
        SpriteRenderer MakeBurnSprite(string name, Sprite sprite, bool front)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = sprite;
            sr.sortingOrder = body.sortingOrder;
            sr.spriteSortPoint = front ? SpriteSortPoint.Pivot : SpriteSortPoint.Center;
            sr.enabled = false;
            return sr;
        }

        void SetBurnVisible(bool on)
        {
            if (burnBack == null) return;
            burnBack.enabled = on;
            burnBase.enabled = on;
            burnFrontA.enabled = on;
            burnFrontB.enabled = on;
            if (on) AnimateBurn();
        }

        // 12/15 몸 전체가 타는 유령불 (묘지 불꽃 그림 4장):
        //   몸 뒤 큰 불길(burnBack) = 발밑에서 머리 위까지 솟아 어깨·머리 둘레로 불꽃이 비친다.
        //   몸 앞 = 다리를 덮는 불(burnBase) + 허리에서 가슴까지 핥아 오르는 두 갈래(burnFrontA/B, 반투명).
        //   앞 불은 정렬 기준을 그림 아래 끝(Pivot)으로 둬서 몸 앞에 그려진다 (같은 순서 0이라 다른 인간과의 앞뒤는 그대로).
        //   몸은 창백한 푸른빛으로 일렁인다. 붙을 때 0.2초에 걸쳐 커지고, 꺼지기 0.5초 전부터 옅어진다.
        void AnimateBurn()
        {
            burnAge += Time.deltaTime;
            // 그림 키(bounds)는 머리 위 빈칸까지 포함 → 실제 보이는 키는 약 85%
            float h = Mathf.Max(0.3f, aimHeight * 2f) * 0.85f;
            float grow = Mathf.SmoothStep(0f, 1f, burnAge / 0.2f);
            float fade = Mathf.Clamp01(burnTime / 0.5f) * grow;
            float time = Time.time;
            float f1 = Mathf.PerlinNoise(time * 7f, burnSeed);
            float f2 = Mathf.PerlinNoise(time * 9f, burnSeed + 3.1f);
            float f3 = Mathf.PerlinNoise(time * 8f, burnSeed + 7.7f);
            float f4 = Mathf.PerlinNoise(time * 10f, burnSeed + 1.3f);
            float flameH = 51f / 95f;   // GhostFlame 그림 세로/가로 (가로 1칸 기준)

            // 몸 뒤: 폭 = 키의 135% (팔 밖으로 옆 불꽃이 삐져나오게), 머리 위 50%까지
            float bw = h * 1.35f;
            burnBack.transform.localPosition = new Vector3((f2 - 0.5f) * 0.03f, h * 0.02f, 0f);
            burnBack.transform.localScale = new Vector3(bw * (0.94f + 0.12f * f1), h * 1.5f / flameH * (0.88f + 0.24f * f1) * grow, 1f);
            burnBack.transform.localRotation = Quaternion.Euler(0f, 0f, (f3 - 0.5f) * 7f);
            burnBack.color = new Color(1f, 1f, 1f, 0.95f * fade);

            // 몸 앞 아래: 다리를 감싸는 불 (키의 40%)
            float lw = h * 0.95f;
            burnBase.transform.localPosition = new Vector3((f3 - 0.5f) * 0.02f, -0.01f, 0f);
            burnBase.transform.localScale = new Vector3(lw * (0.95f + 0.1f * f4), h * 0.3f / flameH * (0.85f + 0.3f * f4) * grow, 1f);   // 12/16 점검 "불이 인간을 뿌옇게 덮는다": 키의 42% → 30%
            burnBase.color = new Color(1f, 1f, 1f, 0.7f * fade);

            // 몸 앞 가운데: 허리 양옆에서 가슴까지 핥아 오르는 두 갈래 (반투명이라 몸이 비친다)
            float tw = h * 0.3f;   // 12/16: 0.36 → 0.3, 더 옅게 (몸이 또렷이 보이게. 불길은 몸 뒤 큰 불이 맡는다)
            burnFrontA.transform.localPosition = new Vector3(-h * 0.17f, h * 0.18f, -0.001f);
            burnFrontA.transform.localScale = new Vector3(tw * (0.9f + 0.2f * f2), tw * (1.25f + 0.5f * f2) * grow, 1f);
            burnFrontA.transform.localRotation = Quaternion.Euler(0f, 0f, -6f + (f1 - 0.5f) * 10f);
            burnFrontA.color = new Color(1f, 1f, 1f, 0.38f * fade);
            burnFrontB.transform.localPosition = new Vector3(h * 0.18f, h * 0.14f, -0.001f);
            burnFrontB.transform.localScale = new Vector3(tw * (0.85f + 0.2f * f3), tw * (1.15f + 0.5f * f3) * grow, 1f);
            burnFrontB.transform.localRotation = Quaternion.Euler(0f, 0f, 6f + (f4 - 0.5f) * 10f);
            burnFrontB.color = new Color(1f, 1f, 1f, 0.38f * fade);

            if (flashTime <= 0f && !IsCocooned)
                body.color = Color.Lerp(tintColor, BurnTint, (0.24f + 0.1f * Mathf.Sin(time * 10f + burnSeed)) * fade);   // 12/16: 0.42±0.16 → 0.24±0.1 (몸이 허옇게 바래 보였다)
        }
        // 맞으면 0.07초 동안 몸이 하얗게 번쩍인다 (그림이 30% 비침, SpriteSilhouette._Amount) (독·불·고치 피해는 움찔하지 않으므로 번쩍이지도 않는다)
        void Flash()
        {
            if (!animated || body == null) return;
            Material m = FxArt.Silhouette;
            if (m == null) return;
            if (flashTime <= 0f)
            {
                bodyMaterial = body.sharedMaterial;
                body.sharedMaterial = m;
            }
            flashTime = 0.07f;
            body.color = new Color(1f, 1f, 0.97f, 1f);
        }

        void TickFlash()
        {
            if (flashTime <= 0f) return;
            flashTime -= Time.deltaTime;
            if (flashTime > 0f) return;
            body.sharedMaterial = bodyMaterial;
            body.color = tintColor;
        }

        internal void LiftCurse()
        {
            Curser = null;
            burnTime = 0f;
            burnCarry = 0f;
            SetBurnVisible(false);
            RefreshTint();
        }

        public float BurnTimeLeft => IsCursed ? burnTime : 0f;

        // 유령불 피해: 독처럼 초당 피해를 소수점까지 모았다가 1 이상이 될 때마다 준다 (받는 피해 증가는 적용)
        void TickBurn()
        {
            if (Curser == null) { if (burnTime > 0f) LiftCurse(); return; }   // 묘지가 팔렸다
            float dt = Mathf.Min(Time.deltaTime, burnTime);
            burnTime -= Time.deltaTime;
            burnCarry += burnDps * VulnerableFactor * dt;
            int burn = Mathf.FloorToInt(burnCarry + 0.001f);
            if (burn > 0)
            {
                burnCarry -= burn;
                lastHitByMinion = false;
                ApplyDamage(burn, false);
                if (!IsAlive) return;
            }
            if (burnTime <= 0f) LiftCurse();
        }

        // 길을 거꾸로 distance만큼 끌려간다 (거미 진화 A 되감기). 막혀 있었으면 풀린다
        internal void PullBack(float distance)
        {
            if (!IsAlive || route == null || route.Count < 2) return;
            if (Blocker != null) ReleaseBlock(Blocker);
            attacking = false;
            rangedTarget = null;
            detour = Vector2.zero;
            float left = distance;
            int prev = Mathf.Clamp(nextPoint - 1, 0, route.Count - 1);
            while (left > 0f)
            {
                Vector3 target = route.GetPoint(prev) + LaneOffset(prev);
                float d = Vector2.Distance(transform.position, target);
                if (d <= left)
                {
                    transform.position = new Vector3(target.x, target.y, transform.position.z);
                    Progress = Mathf.Max(0f, Progress - d);
                    left -= d;
                    if (prev == 0) break;
                    nextPoint = prev;
                    prev--;
                }
                else
                {
                    transform.position = Vector3.MoveTowards(transform.position, new Vector3(target.x, target.y, transform.position.z), left);
                    Progress = Mathf.Max(0f, Progress - left);
                    left = 0f;
                }
            }
        }

        void ApplyDamage(int dealt, bool showFlinch)
        {
            Hp -= dealt;
            if (!hpBar.gameObject.activeSelf) hpBar.gameObject.SetActive(true);   // 처음 맞을 때부터 체력바를 보인다
            UpdateHpBar();
            if (showFlinch) { flinch = FlinchTime; Flash(); }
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
            InPlace = false;
            DiedInCocoon = killed && IsCocooned;
            stage.OnHumanRemoved(this, killed);
            if (wrapped && CocoonOwner != null) CocoonOwner.OnCocoonGone(this);
            if (killed && Curser != null) Curser.OnCursedDied(this, lastHitByMinion);
            if (cocoonSprite != null) cocoonSprite.enabled = false;
            if (killed && Burning) Fx.GhostFlare(transform.position, Mathf.Max(0.3f, aimHeight * 2f));   // 12/15 푸른 불길이 확 솟는다
            SetBurnVisible(false);
            if (flashTime > 0f) { flashTime = 0f; body.sharedMaterial = bodyMaterial; }
            wrapped = false;
            CocoonOwner = null;
            Curser = null;
            // 12/15 쓰러질 때 연기. 사진 검토: 진한 회색 4덩이는 솜뭉치처럼 보이고, 뒤따라오는 병사 머리에 얹혔다 → 옅고 작게 3덩이
            if (killed) Fx.Smoke(transform.position + Vector3.up * 0.1f, new Color(Fx.SmokeGray.r, Fx.SmokeGray.g, Fx.SmokeGray.b, 0.5f), 3, 0.24f);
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
            float ratio = Mathf.Clamp01((float)Hp / MaxHp);
            hpFill.localScale = new Vector3(hpBarWidth * ratio, hpFill.localScale.y, 1f);
            hpFill.localPosition = new Vector3(-hpBarWidth * 0.5f * (1f - ratio), 0f, 0f);
        }
    }
}
