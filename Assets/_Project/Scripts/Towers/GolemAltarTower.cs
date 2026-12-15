using System.Collections;
using UnityEngine;

namespace DemonCastle
{
    // 골렘 제단 (기획서 v2.1): 제단에서 가장 가까운 길 위 지점(방어 지점)에 골렘을 소환한다.
    // 수정이 번쩍이는 순간 수정 → 방어 지점으로 소환 빛줄기를 쏘고, 그 자리에 골렘이 나타난다.
    // 골렘이 쓰러지면 respawnDelay 뒤에 다시 소환한다.
    // 웨이브가 끝나면 골렘은 사라지고(WaveScope), 제단은 쿨다운을 비우고 곧바로 새 골렘을 부른다.
    public class GolemAltarTower : TowerBase, IBlockerOwner
    {
        public SpriteAnimator body;
        public SpriteAnimData idle;
        public SpriteAnimData summon;
        public GolemUnit golemPrefab;
        public Vector2 crystalOffset = new Vector2(0f, 0.36f);   // 타워 중심 기준 수정 위치
        public Sprite beamSprite;
        public Sprite glowSprite;
        public Color beamColor = new Color(0.45f, 1f, 0.95f, 0.9f);

        [Header("제물: 거대 골렘 (12/16)")]
        public GolemUnit giantPrefab;
        public SpriteAnimData riseAnim;          // 제단이 무너지고 거대 골렘이 솟는 그림 (기준점 = 제단 바닥 가운데)
        public Vector2 riseOffset;               // 타워 중심 → 소환 그림 기준점
        public Vector2 giantOffset;              // 소환 그림 기준점 → 끝 그림 거대 골렘 발 (키우기 전)
        public float riseGrow = 1.1f;            // 솟는 동안 키우는 배율
        // 임시 수치 (12/16, 사용자 확인 전): 체력 = 골렘 x4, 피해 = 골렘 주먹 x2.5, 6명까지 막고 3초마다 반경 1.2칸 내려찍기
        public const float GiantHpScale = 4f, GiantDamageScale = 2.5f, GiantInterval = 3f;
        public const int GiantBlock = 6;
        public float GiantSlamRadius => giantPrefab != null ? giantPrefab.slamRadius : 0f;
        int GiantHp => Mathf.RoundToInt(SummonHp * GiantHpScale);
        int GiantDamage => Mathf.RoundToInt(Damage * GiantDamageScale);

        public override bool HasSacrifice => giantPrefab != null && riseAnim != null;
        public override string SacrificeName => "거대 골렘";
        public override string SacrificeText =>
            // 설명 창 한 줄 = 한글 18자 안쪽 (넘으면 단어 중간에서 끊긴다, 12/16 사진)
            $"제단이 무너지고 거대 골렘이 솟는다\n체력 {GiantHp}, {GiantBlock}명까지 막는다\n{GiantInterval:0.#}초마다 땅을 내려찍어\n반경 {GiantSlamRadius:0.#}칸 안 모두 피해 {GiantDamage}\n웨이브가 끝나면 사라진다 (제단도)";

        protected internal override bool BeginSacrifice()
        {
            GolemSacrifice.Begin(this, new BlockerStats
            {
                maxHp = GiantHp,
                damage = GiantDamage,
                blockCount = GiantBlock,
                punchInterval = GiantInterval,
                damageTaken = GolemDamageTaken,
            });
            return false;   // 제단 자리에서 솟는 그림이 끝나면 자리를 비운다
        }

        public Vector2 RallyPoint { get; private set; }
        public GolemUnit Golem => golem;
        public int SummonHp => Mathf.RoundToInt((Data.summonHp + UpgradeBonus(TowerUpgradeStat.SummonHp)) * (Evolution?.summonHpMultiplier ?? 1f) * Buffs.SummonHp(this));
        public int BlockCount => Data.blockCount + (Evolution?.blockBonus ?? 0);
        public float PunchInterval => Data.summonAttackInterval * (Evolution?.intervalMultiplier ?? 1f);
        public float GolemDamageTaken => Evolution?.summonDamageTakenMultiplier ?? 1f;   // 방패 골렘: 덜 아프다

        public BlockerStats GetBlockerStats(GolemUnit unit) => new BlockerStats
        {
            maxHp = SummonHp,
            damage = Damage,
            blockCount = BlockCount,
            punchInterval = PunchInterval,
            damageTaken = GolemDamageTaken,
        };

        GolemUnit golem;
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
            RallyPoint = Stage.Map.ClosestPathPoint(transform.position, out _);
            body.Play(idle, true);
            timer = 0.3f;
            Stage.WaveEnded += OnWaveEnded;
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            if (golem != null || summoning) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            summoning = true;
            body.Play(summon, true);
        }

        void OnEventFrame(SpriteAnimData anim)
        {
            if (anim != summon || golem != null) return;
            golem = Instantiate(golemPrefab, RallyPoint, Quaternion.identity);
            golem.Init(this);
            StartCoroutine(Beam());
        }

        void OnFinished(SpriteAnimData anim)
        {
            if (anim != summon) return;
            summoning = false;
            body.Play(idle, true);
        }

        // 쓰러지면 respawnDelay 뒤에, 웨이브 끝으로 사라지면 곧바로(WaveScope.ResummonDelay) 다시 부른다
        public void OnBlockerGone(GolemUnit g, bool waveEnded = false)
        {
            if (golem != g) return;
            golem = null;
            timer = waveEnded ? WaveScope.ResummonDelay : Data.respawnDelay * Buffs.RespawnTime(this);
        }

        // 웨이브 끝: 골렘이 쓰러져 다시 부르기를 기다리던 중이어도 쿨다운을 비운다 (다음 웨이브는 새로 시작)
        void OnWaveEnded()
        {
            if (golem == null && !summoning) timer = Mathf.Min(timer, WaveScope.ResummonDelay);
        }

        protected override void OnUpgraded()
        {
            if (golem != null) golem.RefreshStats();
        }

        // 수정 → 방어 지점 빛줄기 + 도착 지점의 빛 (0.5초 동안 가늘어지며 사라짐)
        IEnumerator Beam()
        {
            Vector2 from = (Vector2)transform.position + crystalOffset;
            Vector2 to = RallyPoint;
            Vector2 d = to - from;

            var beam = new GameObject("SummonBeam").AddComponent<SpriteRenderer>();
            beam.sprite = beamSprite;
            beam.sortingOrder = 45;
            beam.transform.position = (from + to) * 0.5f;
            beam.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);

            var glow = new GameObject("SummonGlow").AddComponent<SpriteRenderer>();
            glow.sprite = glowSprite;
            glow.sortingOrder = 46;
            glow.transform.position = to;

            const float duration = 0.5f;
            // 빛줄기 도중 제단을 팔면 이 코루틴이 멈춘다 → 빛줄기가 맵에 영원히 남지 않게 따로 지운다 (12/14)
            Destroy(beam.gameObject, duration + 0.05f);
            Destroy(glow.gameObject, duration + 0.05f);
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float k = time / duration;
                Color c = beamColor;
                c.a = beamColor.a * (1f - k);
                beam.color = c;
                glow.color = c;
                beam.transform.localScale = new Vector3(d.magnitude, Mathf.Lerp(0.16f, 0.02f, k), 1f);
                glow.transform.localScale = new Vector3(1.2f, 0.6f, 1f) * Mathf.Lerp(0.4f, 1.1f, k);
                yield return null;
            }
        }

        void OnDestroy()
        {
            if (StageManager.Instance != null) StageManager.Instance.WaveEnded -= OnWaveEnded;
            if (golem != null) golem.Dismiss();
        }
    }
}
