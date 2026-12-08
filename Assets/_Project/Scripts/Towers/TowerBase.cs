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

        public virtual float Range => Data.range + UpgradeBonus(TowerUpgradeStat.Range);
        public int Damage => Data.damage + Mathf.RoundToInt(UpgradeBonus(TowerUpgradeStat.Damage));
        protected StageManager Stage => StageManager.Instance;

        // 탑 밑 그림자 (빈 자리 돌 원 대신 땅에 붙어 보이게). 모든 탑 그림의 바닥은 슬롯 중심 아래 0.36칸.
        [Header("땅 그림자")]
        [SerializeField] Vector2 shadowSize = new Vector2(1.15f, 0.4f);
        [SerializeField] float shadowY = -0.27f;
        [SerializeField, Range(0f, 1f)] float shadowAlpha = 0.35f;

        readonly Dictionary<TowerUpgradeStat, float> upgradeBonuses = new Dictionary<TowerUpgradeStat, float>();
        Bounds clickBounds;

        public virtual void Init(TowerData data, BuildSlot slot)
        {
            Data = data;
            Slot = slot;
            Level = 1;
            upgradeBonuses.Clear();
            clickBounds = new Bounds(transform.position, Vector3.zero);
            foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>())
                if (sprite.enabled && sprite.sprite != null) clickBounds.Encapsulate(sprite.bounds);

            SpriteRenderer shadow = FxSprites.AddShadow(transform, shadowSize, shadowAlpha);
            shadow.transform.localPosition = new Vector3(0f, shadowY, 0f);
        }

        public bool ContainsPoint(Vector2 point) =>
            clickBounds.Contains(new Vector3(point.x, point.y, clickBounds.center.z));

        internal void ApplyUpgrade(TowerUpgradeData upgrade)
        {
            upgradeBonuses[upgrade.stat] = UpgradeBonus(upgrade.stat) + upgrade.bonus;
            Level++;
            OnUpgraded();
        }

        protected float UpgradeBonus(TowerUpgradeStat stat) => upgradeBonuses.TryGetValue(stat, out float bonus) ? bonus : 0f;

        protected virtual void OnUpgraded() { }
    }
}
