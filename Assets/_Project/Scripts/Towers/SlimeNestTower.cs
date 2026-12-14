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
