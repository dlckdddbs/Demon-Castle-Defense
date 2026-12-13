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

        public Vector2 GuardPoint { get; private set; }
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

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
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
            Vector2 guard = GuardPoint + Random.insideUnitCircle * 0.25f;   // 두 마리가 겹치지 않게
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
