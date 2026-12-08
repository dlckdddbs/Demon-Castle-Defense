using System;
using UnityEngine;

namespace DemonCastle
{
    public enum TowerRole { Attack, Summon }
    public enum TowerUpgradePath { Gold, Equipment }
    public enum TowerUpgradeStat { Damage, Range, BlastRadius, SummonHp }

    [Serializable]
    public class TowerUpgradeData
    {
        public string displayName;
        public TowerUpgradeStat stat;
        [Min(0f)] public float bonus;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(displayName) && bonus > 0f;
    }

    // 몬스터 타워의 기본 능력과 분기별 강화 설정.
    [CreateAssetMenu(menuName = "DemonCastle/Tower", fileName = "Tower_")]
    public class TowerData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public TowerRole role;
        public TowerBase prefab;   // 비어 있으면 건설 메뉴에서 잠김("2단계")으로 보인다
        [Min(0)] public int buildCost = 70;
        public int[] upgradeCosts = { 60, 90, 130 };   // 각 레벨에서 다음 단계로 올릴 때 드는 골드

        [Header("강화 분기")]
        public TowerUpgradeData goldUpgrade;
        public TowerUpgradeData equipmentUpgrade;
        public EquipmentData upgradeEquipment;
        [Min(1)] public int upgradeEquipmentCount = 3;

        [Header("공격형")]
        [Min(0f)] public float range = 3.5f;           // 칸
        [Min(0.05f)] public float attackInterval = 1.2f;
        [Min(0)] public int damage = 8;

        [Header("소환형")]
        [Min(0.1f)] public float summonInterval = 5f;
        [Min(1)] public int maxSummons = 2;
        [Min(0f)] public float respawnDelay = 12f;
        [Min(0.1f)] public float summonMoveSpeed = 1.8f;    // 슬라임이 뛰어가는 속도 (칸/초)
        [Tooltip("슬라임: 자폭 피해 반경 (칸)")]
        [Min(0f)] public float aoeRadius = 0.8f;
        [Range(0f, 0.9f)] public float slowPercent = 0.3f;  // 슬라임 자폭 둔화 (0.3 = 30% 느리게)
        [Min(0f)] public float slowDuration = 2f;
        [Tooltip("골렘: 체력")]
        [Min(1)] public int summonHp = 120;
        [Tooltip("골렘: 동시에 막는 인간 수")]
        [Min(1)] public int blockCount = 3;
        [Min(0.1f)] public float summonAttackInterval = 1f; // 골렘 주먹 간격 (공격력은 damage)

        [Header("그림")]
        public Sprite icon;                         // 건설 메뉴 아이콘. 없으면 placeholderColor 원으로
        public Color placeholderColor = Color.white;

        public int MaxLevel => 1 + (upgradeCosts?.Length ?? 0);
        public int EquipmentUpgradeCost => Mathf.Max(1, upgradeEquipmentCount);

        public int GetGoldUpgradeCost(int level) =>
            level >= 1 && level < MaxLevel ? Mathf.Max(0, upgradeCosts[level - 1]) : 0;

        public TowerUpgradeData GetUpgrade(TowerUpgradePath path, int level)
        {
            if (level < 1 || level >= MaxLevel) return null;
            TowerUpgradeData upgrade = path switch
            {
                TowerUpgradePath.Gold => goldUpgrade,
                TowerUpgradePath.Equipment when level >= 2 && upgradeEquipment != null => equipmentUpgrade,
                _ => null
            };
            return upgrade != null && upgrade.IsConfigured ? upgrade : null;
        }
    }
}
