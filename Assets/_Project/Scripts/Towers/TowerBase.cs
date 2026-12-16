using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 모든 몬스터 타워의 공통 부분 (기획서 4.1, 13.2 TowerController).
    // 기본 능력에 단계별 강화 효과를 누적한다.
    public abstract class TowerBase : MonoBehaviour
    {
        public TowerData Data { get; private set; }
        public BuildSlot Slot { get; private set; }
        public int Level { get; private set; } = 1;
        public int GoldSpent { get; private set; }   // 짓기 + 골드 강화 + 진화에 쓴 골드 (판매 환급 계산)
        internal void AddGoldSpent(int gold) => GoldSpent += Mathf.Max(0, gold);

        // Lv3에서 고른 진화 갈래 (없으면 null, Branch = -1)
        public TowerEvolution Evolution { get; private set; }
        public int EvolutionBranch { get; private set; } = -1;
        public bool CanEvolveNow => Evolution == null && Level == TowerData.EvolveLevel && (Data.HasEvolutions || Data.HasMod);

        public virtual float Range => Data.range + UpgradeBonus(TowerUpgradeStat.Range) + (Evolution?.rangeBonus ?? 0f);
        // 공격력: 기본 + 골드 강화, x 진화 배율, x 밖에서 오는 강화 (간부·연구, Buffs)
        public int Damage => Mathf.RoundToInt((Data.damage + UpgradeBonus(TowerUpgradeStat.Damage)) * (Evolution?.damageMultiplier ?? 1f) * Buffs.TowerDamage(this));
        public virtual float AttackInterval => Data.attackInterval * (Evolution?.intervalMultiplier ?? 1f);
        public bool IgnoreArmor => Data.ignoreArmor || (Evolution?.ignoreArmor ?? false);
        protected StageManager Stage => StageManager.Instance;

        // 사거리 안에서 고른다: 가장 앞선(성에 가까운) 인간, last면 가장 뒤 인간. accept가 있으면 그 조건을 만족하는 인간만
        protected HumanUnit FindHuman(Vector2 origin, float range, bool last = false, System.Func<HumanUnit, bool> accept = null)
        {
            if (Stage == null) return null;
            HumanUnit best = null;
            float sqr = range * range;
            foreach (HumanUnit h in Stage.Humans)
            {
                if (h == null || !h.IsAlive) continue;
                if (((Vector2)h.transform.position - origin).sqrMagnitude > sqr) continue;
                if (accept != null && !accept(h)) continue;
                if (best == null || (last ? h.Progress < best.Progress : h.Progress > best.Progress)) best = h;
            }
            return best;
        }

        // 지점 둘레 radius 안의 살아 있는 인간들 (폭발, 포자). 몸 반폭만큼 조금 넉넉하게
        protected static readonly List<HumanUnit> Hits = new List<HumanUnit>();
        protected List<HumanUnit> HumansAround(Vector2 at, float radius)
        {
            Hits.Clear();
            if (Stage == null) return Hits;
            float r = radius + 0.12f;
            foreach (HumanUnit h in Stage.Humans)
                if (h != null && h.IsAlive && ((Vector2)h.transform.position - at).sqrMagnitude <= r * r) Hits.Add(h);
            return Hits;
        }

        // 탑 밑 그림자 (빈 자리 돌 원 대신 땅에 붙어 보이게). 모든 탑 그림의 바닥은 슬롯 중심 아래 0.36칸.
        [Header("땅 그림자")]
        [SerializeField] Vector2 shadowSize = new Vector2(1.15f, 0.4f);
        [SerializeField] float shadowY = -0.27f;
        [SerializeField] float shadowX = 0f;      // 맵의 빛이 왼쪽 위에서 오므로 그림자를 오른쪽으로 조금 밀 때 (12/14 해골 망루)
        [SerializeField, Range(0f, 1f)] float shadowAlpha = 0.35f;

        readonly Dictionary<TowerUpgradeStat, float> upgradeBonuses = new Dictionary<TowerUpgradeStat, float>();
        Bounds clickBounds;

        public virtual void Init(TowerData data, BuildSlot slot)
        {
            Data = data;
            Slot = slot;
            Level = 1;
            Evolution = null;
            EvolutionBranch = -1;
            upgradeBonuses.Clear();
            clickBounds = new Bounds(transform.position, Vector3.zero);
            foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>())
                if (sprite.enabled && sprite.sprite != null) clickBounds.Encapsulate(sprite.bounds);

            SpriteRenderer shadow = FxSprites.AddShadow(transform, shadowSize, shadowAlpha);
            shadow.transform.localPosition = new Vector3(shadowX, shadowY, 0f);
        }

        public bool ContainsPoint(Vector2 point) =>
            clickBounds.Contains(new Vector3(point.x, point.y, clickBounds.center.z));

        internal void ApplyUpgrade(TowerUpgradeData upgrade)
        {
            upgradeBonuses[upgrade.stat] = UpgradeBonus(upgrade.stat) + upgrade.bonus;
            Level++;
            ShowLevelLook();
            OnUpgraded();
        }

        // Lv3 → Lv4: 갈래 하나를 고른다 (0 = 진화 A, 1 = 진화 B, 2 = 장비 개조 C). 되돌릴 수 없다
        internal void ApplyEvolution(int branch)
        {
            Evolution = Data.GetEvolution(branch);
            EvolutionBranch = branch;
            Level++;
            ShowLevelLook();
            OnUpgraded();
        }

        // 12/16 사용자: 강화하면 "강화했구나" 정도로만 살짝 커진다 (Lv2 +5%, Lv3 +10%, 진화 Lv4 +14%). 발밑 기준이라 위로 자란다
        static readonly float[] LevelScale = { 1f, 1.05f, 1.1f, 1.14f };
        Vector3 baseScale;
        bool baseScaleSet;

        // 발밑에 옅은 금빛 자국: 레벨이 오를수록 조금 더 진하다. 강화 순간에는 잠깐 밝아졌다가 가라앉는다 (그림자 아래, 길·풀 위)
        static readonly float[] GlowAlpha = { 0f, 0.18f, 0.27f, 0.36f };
        static readonly Color GlowColor = new Color(1f, 0.82f, 0.38f);
        SpriteRenderer levelGlow;
        Coroutine glowPulse;

        void ShowLevelLook()
        {
            if (!baseScaleSet) { baseScale = transform.localScale; baseScaleSet = true; }
            int i = Mathf.Clamp(Level - 1, 0, LevelScale.Length - 1);
            transform.localScale = baseScale * LevelScale[i];
            if (levelGlow == null)
            {
                var go = new GameObject("LevelGlow");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(shadowX, shadowY, 0f);
                go.transform.localScale = new Vector3(shadowSize.x * 1.9f, shadowSize.y * 1.9f, 1f);
                levelGlow = go.AddComponent<SpriteRenderer>();
                levelGlow.sprite = FxSprites.Glow;
                levelGlow.sortingOrder = -3;
                levelGlow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f);
            }
            if (glowPulse != null) StopCoroutine(glowPulse);
            glowPulse = StartCoroutine(GlowPulse(GlowAlpha[Mathf.Min(i, GlowAlpha.Length - 1)]));
        }

        System.Collections.IEnumerator GlowPulse(float settle)
        {
            const float time = 0.6f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = t / time;
                levelGlow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, Mathf.Lerp(settle + 0.3f, settle, k * k));
                yield return null;
            }
            levelGlow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, settle);
            glowPulse = null;
        }

        protected float UpgradeBonus(TowerUpgradeStat stat) => upgradeBonuses.TryGetValue(stat, out float bonus) ? bonus : 0f;

        protected virtual void OnUpgraded() { }

        // ---------- 제물 (12/16, 기획서 v2.3 1.2): 소환형 타워를 바쳐 이번 웨이브에만 강한 효과. 바친 타워는 사라진다 ----------
        // 효과가 만들어진 타워만 버튼이 보인다 (골렘 제단 = 거대 골렘, 슬라임 둥지 = 거대 슬라임. 언데드 묘지는 아직)
        public virtual bool HasSacrifice => false;
        public virtual string SacrificeName => "";
        public virtual string SacrificeText => "";
        public virtual string SacrificeBlocker() => null;   // 지금 바칠 수 없는 이유 (바칠 수 있으면 null)
        // 효과를 시작한다 (StageManager.TrySacrifice가 부르고 곧바로 타워를 지운다).
        // true = 자리를 바로 비운다. false = 효과가 끝날 때 효과 쪽이 비운다 (제단 자리에서 거대 골렘이 솟는 동안)
        protected internal virtual bool BeginSacrifice() => true;
    }
}
