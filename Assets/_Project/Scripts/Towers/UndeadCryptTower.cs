using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 언데드 묘지 (소환형, 기획서 v2.3 1.2 → 12/15 유령불 방식):
    //   묘비 위 불은 평소엔 색 없는 회색 불. 사거리 3칸 안에 인간이 오면 하늘색으로 켜지고 일렁인다 (떠나면 천천히 꺼진다).
    //   켜져 있는 동안 3초마다 사거리 안 인간 최대 3명에게 유령불을 날린다 (아직 불이 안 붙은 인간 먼저, 그다음 성에 가까운 순).
    //   유령불: 4초 동안 초당 1.5 피해 (방어 무시, 독버섯 독 초당 3보다 약하게 = 표시 + 약한 피해). 다시 맞으면 시간만 새로.
    //   불이 붙은 채 죽으면 (누가 죽이든, 하수인만 빼고) 그 자리에서 하수인으로 일어난다. 최대 3.
    //   하수인: 원래 인간과 같은 그림을 회녹색으로. 체력·공격은 원래의 50%. 길을 거꾸로 걸어가며 처음 만나는 인간 1명을 막고 싸운다.
    //           매초 최대 체력의 1/15을 잃어 15초쯤 뒤 쓰러진다. 장비를 떨어뜨리지 않는다 (인간이 아니라서).
    //   불어남 방지: 하수인이 죽인 인간은 일어나지 않는다. 정예에게는 불을 붙이지 않는다 (진화 B 전까지).
    //   진화 A 망자의 무리: 하수인 최대 5
    //   진화 B 죽음의 기사: 하수인 1명만, 체력 150%, 30초, 정예도 살림
    //   개조 C 방패 하수인: 막기 2명, 받는 피해 -30%
    // 그림 (12/15): 제미나이 묘지 한 장에서 불만 떼어 낸 세 장 (Tools/split_flame.ps1)
    //   body = 불을 뺀 묘지, flameOff = 회색 불, flameOn = 하늘색 불 (같은 캔버스라 같은 자리에 겹친다). 불빛(flameGlow)은 코드 빛.
    //   그림이 없으면 예전 임시 도형 그대로 (flameOn 없음 = 켜고 끄기 생략).
    public class UndeadCryptTower : TowerBase, IBlockerOwner
    {
        public static readonly Color FlameColor = new Color(0.55f, 0.85f, 1f);
        public static readonly Color MinionTint = new Color(0.62f, 0.8f, 0.68f);
        static readonly Color RiseSmoke = new Color(0.45f, 0.68f, 1f, 0.5f);   // 하수인이 일어날 때 연기 (12/15: 옅고 푸르게, 불길이 보이게)
        public const int FireTargets = 3;
        public const float BurnSeconds = 6f;   // 12/15 밸런스: 4초면 새 타워만 덱이 5스테이지에서 하수인이 모자라 짐
        public const float BaseBurnDps = 1.5f;

        public GolemUnit minionPrefab;
        [Header("하수인 그림: 해골 병사 (12/16). 비어 있으면 예전처럼 죽은 인간 그림을 회녹색으로")]
        public SpriteAnimData skeletonWalk;
        public SpriteAnimData skeletonIdle;
        public SpriteAnimData skeletonAttack;   // eventFrame = 칼이 맞는 프레임
        public Vector2 flameOffset = new Vector2(0f, 0.55f);   // 유령불이 나가는 곳 (불 가운데)
        public SpriteRenderer flameOn, flameOff, flameGlow;
        public Vector2 glowSize = new Vector2(1.1f, 1.3f);

        // 장비 연구 +5%/단계, 시너지 공격력 (독버섯 독과 같은 규칙)
        public float BurnDps => BaseBurnDps * ResearchRules.Factor(this) * Buffs.TowerDamage(this);
        public bool FlameLit { get; private set; }
        float lit, seed;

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
            seed = Random.Range(1f, 100f);
            lit = 0f;
            if (flameGlow != null && flameGlow.sprite == null) flameGlow.sprite = FxSprites.Glow;   // 코드로 만든 빛 (프리팹에 저장 못 함)
            AnimateFlame();
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) { FlameLit = false; return; }
            float range = Range;
            FlameLit = FindHuman(transform.position, range) != null;
            // 켜질 땐 빨리 (0.25초), 꺼질 땐 천천히 (0.8초)
            lit = Mathf.MoveTowards(lit, FlameLit ? 1f : 0f, Time.deltaTime / (FlameLit ? 0.25f : 0.8f));
            AnimateFlame();

            cooldown -= Time.deltaTime;
            if (cooldown > 0f || !FlameLit) return;
            List<HumanUnit> targets = PickTargets(range);
            if (targets.Count == 0) return;
            cooldown = AttackInterval;
            Vector3 from = (Vector2)transform.position + flameOffset;
            foreach (HumanUnit target in targets)
                TowerShot.Homing(from, target, FxArt.GhostTongue, Color.white, 0.4f, 6.5f, OnFireHit).TailBack().Trail(FxSprites.Orb, FlameColor, 0.2f, 0.035f, 0.3f);   // 12/15 묘지 불꽃 그림, 꼬리가 뒤로 (12/16 점검 "유령불이 작다": 0.26 → 0.4)
            if (flameOn != null) flare = 1f;
        }

        // 아직 불이 안 붙은 인간 먼저, 그다음 성에 가까운 순으로 최대 3명 (정예는 진화 B부터)
        List<HumanUnit> PickTargets(float range)
        {
            var around = new List<HumanUnit>(HumansAround(transform.position, range));   // 공용 버퍼를 복사해서 정렬
            around.RemoveAll(h => h == null || !h.IsAlive || (h.IsElite && !CursesElite));
            around.Sort((a, b) =>
            {
                bool ab = a.BurnTimeLeft > 0.6f, bb = b.BurnTimeLeft > 0.6f;
                if (ab != bb) return ab ? 1 : -1;
                return b.Progress.CompareTo(a.Progress);
            });
            if (around.Count > FireTargets) around.RemoveRange(FireTargets, around.Count - FireTargets);
            return around;
        }

        void OnFireHit(HumanUnit h, Vector3 at)
        {
            if (this == null || h == null || !h.IsAlive) return;   // 날아가는 사이에 묘지가 팔렸다
            h.Ignite(this, BurnSeconds, BurnDps);
            cursed.RemoveAll(c => c == null || !c.IsAlive || c.Curser != this);
            if (!cursed.Contains(h)) cursed.Add(h);
            HitSpark.Spawn(at, FlameColor, 0.4f);
        }

        // 불 켜고 끄기: 회색 불 위에 하늘색 불을 lit만큼 겹치고, 켜진 동안은 일렁이며 묘비 둘레에 빛이 번진다.
        //   쏠 때(flare) 잠깐 더 밝게.
        float flare;
        void AnimateFlame()
        {
            if (flameOn == null) return;
            float flick = Mathf.PerlinNoise(Time.time * 6f, seed);
            flare = Mathf.MoveTowards(flare, 0f, Time.deltaTime * 2.5f);
            flameOn.color = new Color(1f, 1f, 1f, lit * (0.82f + 0.18f * flick));
            if (flameGlow != null)
            {
                flameGlow.enabled = lit > 0.01f;
                Color g = FlameColor;
                g.a = lit * (0.2f + 0.08f * flick + 0.2f * flare);   // 12/16 점검 "묘비 둘레 파란 번짐이 너무 크다": 옅게 + 작게 (ArtBuilder glowSize)
                flameGlow.color = g;
                flameGlow.transform.localScale = new Vector3(glowSize.x, glowSize.y, 1f) * (0.92f + 0.12f * flick + 0.2f * flare);
            }
        }

        // 불이 붙은 인간이 죽었다 (HumanUnit.Remove). 하수인이 죽였거나 하수인이 가득이면 일어나지 않는다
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
            // 12/15 땅에서 푸른 연기가 피어오르며 일어난다
            Fx.Smoke(at + Vector3.up * 0.05f, RiseSmoke, 4, 0.32f);
            Fx.Embers(at + Vector3.up * 0.2f, FlameColor, 5, 0.25f);
            GolemUnit m = Instantiate(minionPrefab, new Vector3(at.x, at.y, 0f), Quaternion.identity);
            m.name = "Minion_" + d.id;
            m.isMinion = true;
            m.tint = MinionTint;
            m.barColor = FlameColor;
            if (skeletonWalk != null && skeletonWalk.frames.Length > 0)
            {
                // 12/16: 죽은 인간 그림에 색만 입히면 적처럼 보였다 (점검) → 우리 편 해골 병사 그림 (보라 두건). 수치는 그대로 원래 인간 기준
                m.tint = Color.white;
                m.walk = skeletonWalk;
                m.idle = skeletonIdle != null ? skeletonIdle : skeletonWalk;
                m.attack = skeletonAttack;
                m.body.transform.localScale = Vector3.one * HumanUnit.ArtScale;
                m.body.Renderer.sprite = skeletonWalk.frames[0];
                float top = skeletonWalk.frames[0].bounds.max.y * HumanUnit.ArtScale;
                m.barHeight = top + 0.08f;
                m.aimHeight = top * 0.5f;
            }
            else if (d.walk != null && d.walk.frames.Length > 0)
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
            // 하수인 표시 (12/15): 머리 위에 뜬 불꽃 대신 등 뒤에서 옅은 푸른 불이 일렁인다 (유령불에 탄 인간과 같은 불, 더 옅게).
            //   그림 가운데가 몸 가운데보다 위라 몸 뒤에 그려진다
            // 그림 키(bounds)는 머리 위 빈칸 포함 → 보이는 키 약 85%. 폭은 몸보다 넓게, 머리 위까지 솟게 (불에 탄 인간의 뒤 불과 같은 비율)
            float fh = Mathf.Max(0.3f, m.aimHeight * 2f) * 0.85f;
            FlameFlicker.Attach(m.transform, FxArt.GhostFlame, new Vector3(0f, fh * 0.02f, 0f), new Vector2(fh * 1.25f, fh * 1.35f / FxArt.GhostFlameAspect), 0.8f, m.body.Renderer.sortingOrder, m.body.Renderer);
            // 발밑에서 낮게 타는 푸른 불 (몸 앞): 적 인간과 한눈에 구별되게
            FlameFlicker.Attach(m.transform, FxArt.GhostFlame, new Vector3(0f, -0.01f, 0f), new Vector2(fh * 0.85f, fh * 0.32f / FxArt.GhostFlameAspect), 0.7f, m.body.Renderer.sortingOrder, m.body.Renderer, true);
            m.StartMarch(h.Route, h.NextPoint, d.moveSpeed);
            HitSpark.Spawn(at + Vector3.up * 0.3f, FlameColor, 0.6f);
            Stage.Popup("일어남", at + Vector3.up * Mathf.Max(0.9f, m.barHeight + 0.32f), FlameColor);   // 골드 글자(+0.3)·체력바와 겹치지 않게 (12/16 점검: 체력바와 겹침)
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
