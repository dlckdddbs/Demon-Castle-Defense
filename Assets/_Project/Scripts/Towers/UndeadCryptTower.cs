using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 언데드 묘지 (소환형, 기획서 v2.3 1.2): 3초마다 사거리 3칸 안 인간 하나에 저주.
    //   저주받은 인간이 죽으면 (누가 죽이든, 하수인만 빼고) 그 자리에서 하수인으로 일어난다. 최대 3.
    //   하수인: 원래 인간과 같은 그림을 회녹색으로. 체력·공격은 원래의 50%. 길을 거꾸로 걸어가며 처음 만나는 인간 1명을 막고 싸운다.
    //           매초 최대 체력의 1/15을 잃어 15초쯤 뒤 쓰러진다. 장비를 떨어뜨리지 않는다 (인간이 아니라서).
    //   불어남 방지: 하수인이 죽인 인간은 일어나지 않는다. 정예는 저주하지 않는다 (진화 B 전까지).
    //   진화 A 망자의 무리: 하수인 최대 5
    //   진화 B 죽음의 기사: 하수인 1명만, 체력 150%, 30초, 정예도 살림
    //   개조 C 방패 하수인: 막기 2명, 받는 피해 -30%
    // 그림은 임시 도형 (회색 묘비 + 하늘색 불꽃).
    public class UndeadCryptTower : TowerBase, IBlockerOwner
    {
        public static readonly Color FlameColor = new Color(0.55f, 0.85f, 1f);
        public static readonly Color MinionTint = new Color(0.62f, 0.8f, 0.68f);

        public GolemUnit minionPrefab;
        public Vector2 flameOffset = new Vector2(0f, 0.55f);

        public int MaxMinions
        {
            get
            {
                int over = Evolution?.maxSummonOverride ?? 0;
                return (over > 0 ? over : Data.maxSummons + (Evolution?.maxSummonBonus ?? 0)) + Buffs.ExtraMinions(this);
            }
        }
        public float AttackRatio => Data.minionRatio + UpgradeBonus(TowerUpgradeStat.MinionPower);
        public float HpRatio
        {
            get
            {
                float over = Evolution?.minionHpRatioOverride ?? 0f;
                return over > 0f ? over + UpgradeBonus(TowerUpgradeStat.MinionPower) : AttackRatio;
            }
        }
        public float MinionLifetime
        {
            get
            {
                float over = Evolution?.minionLifetimeOverride ?? 0f;
                return over > 0f ? over : Data.minionLifetime;
            }
        }
        public int MinionBlock => Data.blockCount + (Evolution?.blockBonus ?? 0);
        public bool CursesElite => Evolution?.raiseElite ?? false;
        public int MinionCount => minions.Count;
        public IReadOnlyList<GolemUnit> Minions => minions;

        readonly List<GolemUnit> minions = new List<GolemUnit>();
        readonly Dictionary<GolemUnit, HumanData> sources = new Dictionary<GolemUnit, HumanData>();
        readonly List<HumanUnit> cursed = new List<HumanUnit>();
        float cooldown;

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            cooldown = 0.5f;
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            HumanUnit target = FindHuman(transform.position, Range, false, h => !h.IsCursed && (!h.IsElite || CursesElite));
            if (target == null) return;
            cooldown = AttackInterval;
            TowerFx.Line((Vector2)transform.position + flameOffset, target.AimPoint, FlameColor, 0.05f, 0.3f);
            target.Curse(this);
            cursed.RemoveAll(h => h == null || !h.IsAlive);
            cursed.Add(target);
        }

        // 저주받은 인간이 죽었다 (HumanUnit.Remove). 하수인이 죽였거나 하수인이 가득이면 일어나지 않는다
        internal void OnCursedDied(HumanUnit h, bool killedByMinion)
        {
            cursed.Remove(h);
            if (killedByMinion || Stage == null || Stage.IsOver || minionPrefab == null) return;
            minions.RemoveAll(m => m == null || !m.IsAlive);
            if (minions.Count >= MaxMinions) return;
            Raise(h);
        }

        void Raise(HumanUnit h)
        {
            HumanData d = h.Data;
            Vector3 at = h.transform.position;
            GolemUnit m = Instantiate(minionPrefab, new Vector3(at.x, at.y, 0f), Quaternion.identity);
            m.name = "Minion_" + d.id;
            m.isMinion = true;
            m.tint = MinionTint;
            m.barColor = FlameColor;
            if (d.walk != null && d.walk.frames.Length > 0)
            {
                m.walk = d.walk;
                m.idle = d.idle != null ? d.idle : d.walk;
                m.attack = d.attack;
                m.body.transform.localScale = Vector3.one * HumanUnit.ArtScale;
                m.body.Renderer.sprite = d.walk.frames[0];
                float top = d.walk.frames[0].bounds.max.y * HumanUnit.ArtScale;
                m.barHeight = top + 0.08f;
                m.aimHeight = top * 0.5f;
            }
            else
            {
                // 그림 없는 인간: 인간 임시 원과 같은 크기의 원
                m.body.transform.localScale = Vector3.one * d.placeholderSize;
                m.tint = Color.Lerp(d.placeholderColor, MinionTint, 0.6f);
            }
            sources[m] = d;
            minions.Add(m);
            m.Init(this);
            // 하수인 표시: 머리 위 하늘색 불꽃 (저주 불꽃과 같은 모양)
            var flame = new GameObject("Flame").AddComponent<SpriteRenderer>();
            flame.transform.SetParent(m.transform, false);
            flame.transform.localPosition = new Vector3(0f, m.barHeight + 0.14f, 0f);
            flame.transform.localScale = new Vector3(0.14f, 0.19f, 1f);
            flame.sprite = FxSprites.Flame;
            flame.color = FlameColor;
            flame.sortingOrder = 52;
            m.StartMarch(h.Route, h.NextPoint, d.moveSpeed);
            HitSpark.Spawn(at + Vector3.up * 0.3f, FlameColor, 0.6f);
            Stage.Popup("일어남", at + Vector3.up * 0.55f, FlameColor);
        }

        public BlockerStats GetBlockerStats(GolemUnit unit)
        {
            HumanData d = sources.TryGetValue(unit, out HumanData found) ? found : null;
            int baseHp = d != null ? d.maxHp : 20;
            int baseAttack = d != null ? d.attackDamage : 3;
            return new BlockerStats
            {
                maxHp = Mathf.Max(1, Mathf.RoundToInt(baseHp * HpRatio * Buffs.SummonHp(this))),
                damage = Mathf.Max(1, Mathf.RoundToInt(baseAttack * AttackRatio * Buffs.TowerDamage(this))),
                blockCount = MinionBlock,
                punchInterval = d != null ? d.attackInterval : 1f,
                damageTaken = Evolution?.summonDamageTakenMultiplier ?? 1f,
                lifetime = MinionLifetime,
            };
        }

        public void OnBlockerGone(GolemUnit unit, bool waveEnded)
        {
            minions.Remove(unit);
            sources.Remove(unit);
        }

        protected override void OnUpgraded()
        {
            foreach (GolemUnit m in minions)
                if (m != null) m.RefreshStats();
        }

        void OnDestroy()
        {
            foreach (GolemUnit m in minions)
                if (m != null) m.Dismiss();
            minions.Clear();
            foreach (HumanUnit h in cursed)
                if (h != null && h.Curser == this) h.LiftCurse();
            cursed.Clear();
        }
    }
}
