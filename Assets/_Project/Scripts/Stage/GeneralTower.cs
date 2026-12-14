using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 타워 자리에 선 마왕 간부 (기획서 v2.3 8장). 타워처럼 자리를 차지하지만 공격하지 않고 공격받지 않는다.
    //   악마의 눈·강령술사: 주변 원(auraRadius) 안 타워를 강화한다 (계산은 Buffs).
    //   흑기사(Fighter): 가장 가까운 길 위 지점에 나가 인간을 막고 싸운다 (막는 유닛 = GolemUnit). 쓰러지면 fighterRespawn초 뒤 다시.
    // 강화·진화는 없다 (TowerData.upgradeCosts가 비어 있음). 거두기(판매 버튼)는 준비 시간에만, 골드 0.
    public class GeneralTower : TowerBase, IBlockerOwner
    {
        public static readonly List<GeneralTower> Placed = new List<GeneralTower>();

        public GolemUnit fighterPrefab;   // 흑기사 유닛 (하수인과 같은 프리팹을 쓴다)
        public SpriteRenderer auraRing;   // 주변 효과 범위 원

        public GeneralData General { get; private set; }
        public Vector2 RallyPoint { get; private set; }
        public GolemUnit Fighter => fighter;

        GolemUnit fighter;
        float timer;

        public override float Range => General != null ? General.auraRadius : base.Range;

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            General = StageManager.Instance != null ? StageManager.Instance.General : null;
            Placed.Add(this);
            if (auraRing != null && General != null)
            {
                auraRing.transform.localScale = Vector3.one * General.auraRadius * 2f;
                Color c = General.placeholderColor;
                c.a = 0.35f;
                auraRing.color = c;
            }
            if (General != null && General.kind == GeneralKind.Fighter)
            {
                RallyPoint = Stage.Map.ClosestPathPoint(transform.position, out _);
                timer = 0.3f;
                Stage.WaveEnded += OnWaveEnded;
            }
            Buffs.RefreshSummons();
        }

        void Update()
        {
            if (General == null || General.kind != GeneralKind.Fighter || Stage == null || Stage.IsOver) return;
            if (fighter != null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            SpawnFighter();
        }

        void SpawnFighter()
        {
            if (fighterPrefab == null) return;
            fighter = Instantiate(fighterPrefab, new Vector3(RallyPoint.x, RallyPoint.y, 0f), Quaternion.identity);
            fighter.name = "General_" + General.id;
            fighter.isMinion = false;
            fighter.tint = General.fighterTint;
            fighter.barColor = General.placeholderColor;
            HumanData look = General.fighterLook;
            if (look != null && look.walk != null && look.walk.frames.Length > 0)
            {
                float scale = HumanUnit.ArtScale * 1.15f;
                fighter.walk = look.walk;
                fighter.idle = look.idle != null ? look.idle : look.walk;
                fighter.attack = look.attack;
                fighter.body.transform.localScale = Vector3.one * scale;
                fighter.body.Renderer.sprite = look.walk.frames[0];
                float top = look.walk.frames[0].bounds.max.y * scale;
                fighter.barHeight = top + 0.08f;
                fighter.aimHeight = top * 0.5f;
                fighter.bodyHalfWidth = 0.26f;
            }
            fighter.Init(this);
            HitSpark.Spawn(RallyPoint + Vector2.up * 0.3f, General.placeholderColor, 0.7f);
        }

        public BlockerStats GetBlockerStats(GolemUnit unit) => new BlockerStats
        {
            maxHp = Mathf.RoundToInt(General.fighterHp * Buffs.SummonHp(this)),
            damage = Mathf.RoundToInt(General.fighterDamage * Buffs.TowerDamage(this)),
            blockCount = General.fighterBlock,
            punchInterval = General.fighterInterval,
            damageTaken = 1f,
            lifetime = 0f,
        };

        public void OnBlockerGone(GolemUnit unit, bool waveEnded)
        {
            if (unit != fighter) return;
            fighter = null;
            timer = waveEnded ? WaveScope.ResummonDelay : General.fighterRespawn * Buffs.RespawnTime(this);
        }

        void OnWaveEnded()
        {
            if (fighter == null) timer = Mathf.Min(timer, WaveScope.ResummonDelay);
        }

        void OnDestroy()
        {
            Placed.Remove(this);
            if (StageManager.Instance != null) StageManager.Instance.WaveEnded -= OnWaveEnded;
            if (fighter != null) fighter.Dismiss();
            Buffs.RefreshSummons();
        }
    }
}
