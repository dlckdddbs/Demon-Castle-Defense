using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 슬라임 둥지 (기획서 v2.1): summonInterval마다 입을 벌려 작은 슬라임을 낳는다 (동시에 maxSummons마리까지).
    // 슬라임은 둥지에서 가장 가까운 길가에서 기다리다가, 둥지 사거리 안에 인간이 오면 뛰어가 자폭한다.
    // 웨이브가 끝나면 슬라임은 모두 사라지고(WaveScope), 둥지는 곧바로 다시 낳기 시작한다.
    public class SlimeNestTower : TowerBase
    {
        public SpriteAnimator body;
        public SpriteAnimData idle;
        public SpriteAnimData summon;
        public SlimeUnit slimePrefab;
        public Vector2 mouthOffset = new Vector2(0.1f, 0.25f);   // 타워 중심 기준 둥지 입 위치
        // 12/14 새 그림: 돌 그릇에 담긴 큰 슬라임 한 장 + 그릇 위로 솟은 몸만 오린 그림(jelly, 기준점 = 몸 아래 가운데).
        //   움직이는 그림(Ether)이 나오기 전까지 코드가 jelly만 늘이고 눌러 움직인다 (돌 그릇은 그대로).
        //   대기 = 천천히 부풀었다 가라앉기, 소환 = 옆으로 퍼졌다가 위로 쭉 솟고(이때 꼭대기에서 아기 슬라임이 튀어나옴) 출렁이며 가라앉기.
        //   jelly는 원래 크기(1)보다 작아지지 않는다: 아래 통째 그림이 삐져나오지 않게.
        public Transform jelly;

        [Header("제물: 거대 슬라임 (12/16)")]
        public SpriteAnimData giantSquash;   // 웅크림 (끝나면 뛴다)
        public SpriteAnimData giantFly;      // 공중 (길게 늘어난 몸)
        public SpriteAnimData giantLand;     // 착지 (납작)
        public SpriteAnimData giantBurst;    // 터짐. eventFrame = 피해
        // 임시 수치 (12/16, 사용자 확인 전): 사거리 +1칸 안 가장 큰 무리, 반경 1.8칸, 피해 = 슬라임 x8, 둔화 50% 3초, 점액 4초 동안 30%
        public const float GiantRadius = 1.8f, GiantDamageScale = 8f, GiantSlow = 0.5f, GiantSlowTime = 3f, PoolTime = 4f, PoolSlow = 0.3f;
        public float SacrificeRange => Range + 1f;
        int GiantDamage => Mathf.RoundToInt(Damage * GiantDamageScale);

        public override bool HasSacrifice => true;   // 12/16 거대 슬라임은 이제 그림 한 장 (Resources/Fx/GiantSlime.png). giant* 애니메이션은 안 씀
        public override string SacrificeName => "거대 슬라임";
        public override string SacrificeText =>
            // 설명 창 한 줄 = 한글 18자 안쪽 (넘으면 단어 중간에서 끊긴다, 12/16 사진)
            $"둥지가 터지며 거대 슬라임이 나와\n사거리 {SacrificeRange:0.#}칸 안 가장 큰 무리로\n뛰어들어 터진다\n반경 {GiantRadius:0.#}칸 안 모두 피해 {GiantDamage}\n둔화 {GiantSlowNow * 100f:0}% {GiantSlowTimeNow:0.#}초" +
            (PoisonDps > 0f ? $", 독 {PoisonDuration:0.#}초" : "") +
            $"\n점액이 {PoolTime:0.#}초 동안 {PoolSlow * 100f:0}% 둔화\n웨이브가 끝나면 사라진다 (둥지도)";
        // 둥지 자체 둔화(진화·강화)가 더 세면 그쪽을 쓴다
        float GiantSlowNow => Mathf.Max(GiantSlow, SlowPercent);
        float GiantSlowTimeNow => Mathf.Max(GiantSlowTime, SlowDuration);

        public override string SacrificeBlocker() =>
            FindCluster(transform.position, SacrificeRange, GiantRadius, out _) ? null : "사거리 안에 인간이 없다";

        protected internal override bool BeginSacrifice()
        {
            FindCluster(transform.position, SacrificeRange, GiantRadius, out Vector2 target);
            GiantSlimeLeap.Begin(this, target, new GiantSlimeLeap.Stats
            {
                damage = GiantDamage,
                radius = GiantRadius,
                slow = GiantSlowNow,
                slowTime = GiantSlowTimeNow,
                poolTime = PoolTime,
                poolSlow = PoolSlow,
                poisonDps = PoisonDps,
                poisonTime = PoisonDuration,
                range = SacrificeRange,
                nest = transform.position,
            });
            return true;
        }

        // 둥지에서 range 안의 인간 중, 둘레 radius 안에 인간이 가장 많은 사람을 고르고 그 무리의 가운데를 돌려준다
        // (같으면 성에 더 가까운 쪽). 아무도 없으면 false
        public static bool FindCluster(Vector2 nest, float range, float radius, out Vector2 center)
        {
            center = nest;
            StageManager stage = StageManager.Instance;
            if (stage == null) return false;
            HumanUnit best = null;
            int bestCount = 0;
            foreach (HumanUnit h in stage.Humans)
            {
                if (h == null || !h.IsAlive || ((Vector2)h.transform.position - nest).sqrMagnitude > range * range) continue;
                int count = 0;
                foreach (HumanUnit o in stage.Humans)
                    if (o != null && o.IsAlive && ((Vector2)(o.transform.position - h.transform.position)).sqrMagnitude <= radius * radius) count++;
                if (count > bestCount || (count == bestCount && best != null && h.Progress > best.Progress)) { best = h; bestCount = count; }
            }
            if (best == null) return false;
            Vector2 sum = Vector2.zero;
            int n = 0;
            foreach (HumanUnit o in stage.Humans)
                if (o != null && o.IsAlive && ((Vector2)(o.transform.position - best.transform.position)).sqrMagnitude <= radius * radius) { sum += (Vector2)o.transform.position; n++; }
            center = n > 0 ? sum / n : (Vector2)best.transform.position;
            return true;
        }

        public Vector2 GuardPoint { get; private set; }
        int guardSide = 1;   // 12/15 두 마리가 한 자리에 겹쳐 서 있지 않게 번갈아 왼쪽·오른쪽
        public float BlastRadius => Data.aoeRadius + UpgradeBonus(TowerUpgradeStat.BlastRadius) + (Evolution?.blastRadiusBonus ?? 0f);
        // 진화: 끈끈한 점액(둔화 세게·오래) / 산성 슬라임(터질 때 독)
        public float SlowPercent => Mathf.Min(0.9f, Data.slowPercent + (Evolution?.slowBonus ?? 0f));
        public float SlowDuration => Data.slowDuration + (Evolution?.slowDurationBonus ?? 0f);
        public float PoisonDps => Evolution?.poisonDps ?? 0f;
        public float PoisonDuration => Evolution?.poisonDuration ?? 0f;

        readonly List<SlimeUnit> slimes = new List<SlimeUnit>();
        float timer;
        bool summoning;

        void Awake()
        {
            body.EventFrame += OnEventFrame;
            body.Finished += OnFinished;
        }

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            GuardPoint = Stage.Map.ClosestPathPoint(transform.position, out _);
            body.Play(idle, true);
            timer = 0.5f;
            Stage.WaveEnded += OnWaveEnded;
        }

        void OnWaveEnded() => timer = Mathf.Min(timer, WaveScope.ResummonDelay);

        const float BreathTime = 1.8f;   // 대기 숨쉬기 한 번 (초)
        // 소환 동작 열쇠 (시간 초, 가로 배율, 세로 배율). 소환 그림 = 12장 12fps = 1초, 6번째(0.5초)에 아기 슬라임이 나온다
        static readonly Vector3[] SummonKeys =
        {
            new Vector3(0f, 1f, 1f),
            new Vector3(0.28f, 1.07f, 1f),     // 옆으로 퍼지며 힘을 모은다
            new Vector3(0.5f, 1f, 1.17f),      // 위로 쭉 솟는다 → 꼭대기에서 아기 슬라임
            new Vector3(0.66f, 1.05f, 1f),     // 털썩 가라앉으며 다시 퍼진다
            new Vector3(0.82f, 1f, 1.05f),     // 한 번 더 출렁
            new Vector3(1f, 1f, 1f),
        };
        float breath;

        public bool Summoning => summoning;   // 플레이 테스트 사진용

        void AnimateJelly()
        {
            Vector2 k = Vector2.one;
            if (summoning && body.Current == summon)
            {
                float t = body.PlayTime;
                for (int i = 1; i < SummonKeys.Length; i++)
                {
                    if (t > SummonKeys[i].x && i < SummonKeys.Length - 1) continue;
                    Vector3 a = SummonKeys[i - 1], b = SummonKeys[i];
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.x, b.x, t));
                    k = new Vector2(Mathf.Lerp(a.y, b.y, u), Mathf.Lerp(a.z, b.z, u));
                    break;
                }
            }
            else
            {
                breath += Time.deltaTime;
                float s = 0.5f + 0.5f * Mathf.Sin(breath / BreathTime * Mathf.PI * 2f);
                k = new Vector2(1f + 0.01f * s, 1f + 0.03f * s);
            }
            jelly.localScale = new Vector3(Mathf.Max(1f, k.x), Mathf.Max(1f, k.y), 1f);
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            if (jelly != null) AnimateJelly();
            slimes.RemoveAll(s => s == null || s.Gone);
            if (summoning) return;
            if (timer > 0f) timer -= Time.deltaTime;
            if (timer > 0f || slimes.Count >= Data.maxSummons) return;
            summoning = true;
            body.Play(summon, true);
        }

        void OnEventFrame(SpriteAnimData anim)
        {
            if (anim != summon) return;
            Vector2 from = (Vector2)transform.position + mouthOffset;
            guardSide = -guardSide;
            Vector2 guard = GuardPoint + new Vector2(guardSide * Random.Range(0.26f, 0.34f), Random.Range(-0.08f, 0.08f));   // 두 마리가 겹치지 않게 양옆으로
            SlimeUnit slime = Instantiate(slimePrefab, from, Quaternion.identity);
            slime.Init(this, Data, guard);
            slimes.Add(slime);
        }

        void OnFinished(SpriteAnimData anim)
        {
            if (anim != summon) return;
            summoning = false;
            timer = Data.summonInterval;
            body.Play(idle, true);
        }

        public bool InRange(HumanUnit h) =>
            h != null && h.IsAlive && ((Vector2)h.transform.position - (Vector2)transform.position).sqrMagnitude <= Range * Range;

        // 둥지 사거리 안에서 슬라임과 가장 가까운 인간
        public HumanUnit FindTarget(Vector2 from)
        {
            HumanUnit best = null;
            float bestSqr = float.MaxValue;
            foreach (HumanUnit h in Stage.Humans)
            {
                if (!InRange(h)) continue;
                float d = ((Vector2)h.transform.position - from).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = h; }
            }
            return best;
        }

        void OnDestroy()
        {
            if (StageManager.Instance != null) StageManager.Instance.WaveEnded -= OnWaveEnded;
            foreach (SlimeUnit s in slimes)
                if (s != null) Destroy(s.gameObject);
        }
    }
}
