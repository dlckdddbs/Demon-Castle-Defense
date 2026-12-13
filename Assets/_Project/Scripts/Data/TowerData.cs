using System;
using UnityEngine;

namespace DemonCastle
{
    public enum TowerRole { Attack, Summon }
    public enum TowerUpgradePath { Gold, Equipment }
    public enum TowerUpgradeStat { Damage, Range, BlastRadius, SummonHp }

    // Lv3 진화 한 갈래: 공격 방식을 바꾸는 배율·추가값. 타워마다 자기에게 맞는 항목만 읽는다 (안 쓰는 항목은 기본값 그대로)
    [Serializable]
    public class TowerEvolution
    {
        public string displayName;
        [TextArea] public string description;
        [Tooltip("피해 배율 (궁수 화살, 골렘 주먹, 슬라임 폭발)")]
        [Min(0f)] public float damageMultiplier = 1f;
        [Tooltip("공격 간격 배율. 0.6 = 40% 빨라짐 (궁수 화살, 골렘 주먹)")]
        [Min(0.1f)] public float intervalMultiplier = 1f;
        [Tooltip("사거리 추가 (칸)")] public float rangeBonus;
        [Tooltip("방어 무시 (궁수 화살)")] public bool ignoreArmor;
        [Tooltip("슬라임 둔화 추가 (0.2 = +20%p)")] public float slowBonus;
        [Tooltip("슬라임 둔화 시간 추가 (초)")] public float slowDurationBonus;
        [Tooltip("슬라임 폭발 독: 초당 피해 (0이면 없음)")] [Min(0f)] public float poisonDps;
        [Tooltip("슬라임 폭발 독: 지속 (초)")] [Min(0f)] public float poisonDuration;
        [Tooltip("골렘이 막는 인간 수 추가")] public int blockBonus;
        [Tooltip("골렘 체력 배율")] [Min(0.1f)] public float summonHpMultiplier = 1f;
        [Tooltip("골렘이 받는 피해 배율. 0.6 = 40% 덜 받음")] [Min(0.1f)] public float summonDamageTakenMultiplier = 1f;
        [Tooltip("슬라임 폭발 반경 추가 (칸)")] public float blastRadiusBonus;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(displayName);
    }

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

        // 새 타워 4종(마법사·독버섯·뱀파이어·거미 둥지)의 수치. 12/13에는 데이터만 있고 전투 코드는 아직 없다.
        [Header("특수 능력 (새 타워용)")]
        [Tooltip("마법사·독버섯: 방어력을 무시하고 피해를 준다")]
        public bool ignoreArmor;
        [Tooltip("독버섯: 초당 독 피해")]
        [Min(0f)] public float poisonDps;
        [Min(0f)] public float poisonDuration;
        [Tooltip("독버섯: 독에 걸린 인간이 받는 피해 증가 (0.15 = 15%)")]
        [Range(0f, 1f)] public float damageTakenBonus;
        [Tooltip("거미 둥지: 속박(완전 정지) 시간")]
        [Min(0f)] public float bindDuration;
        [Tooltip("거미 둥지: 함정 하나가 묶는 인간 수")]
        [Min(0)] public int bindMaxTargets;
        [Tooltip("거미 둥지: 풀린 인간이 다시 묶이지 않는 시간 (무한 속박 방지)")]
        [Min(0f)] public float bindImmunity;
        [Tooltip("거미 둥지: 거미줄 함정이 길에 남는 시간")]
        [Min(0f)] public float trapLifetime;
        [Tooltip("뱀파이어: 인간을 쓰러뜨릴 때마다 오르는 공격력")]
        [Min(0f)] public float stackDamage;
        [Tooltip("뱀파이어: 공격력이 오르는 최대 횟수 (스테이지 동안 유지)")]
        [Min(0)] public int maxStacks;

        [Header("제물")]
        [Tooltip("소환형 3종(슬라임 둥지·골렘 제단·거미 둥지)만 제물로 바칠 수 있다")]
        public bool canSacrifice;

        [Header("그림")]
        public Sprite icon;                         // 건설 메뉴 아이콘. 없으면 placeholderColor 원으로
        public Color placeholderColor = Color.white;

        [Header("Lv3 진화 (둘 중 하나, 기획서 5.2)")]
        public TowerEvolution evolutionA = new TowerEvolution();
        public TowerEvolution evolutionB = new TowerEvolution();

        [Header("장비 개조 (Lv3 세 번째 갈래 C, 기획서 v2.2)")]
        public TowerEvolution equipmentMod = new TowerEvolution();
        public EquipmentData modEquipment;
        [Tooltip("봉인 해제에 드는 장비 (한 번, 계정에 영구)")] [Min(1)] public int modUnlockCost = 10;
        [Tooltip("개조할 때마다 드는 장비")] [Min(1)] public int modCost = 3;
        public bool HasMod => equipmentMod != null && equipmentMod.IsConfigured && modEquipment != null;

        // Lv3에서 일반 강화 대신 진화 A/B(골드) 또는 장비 개조 C(봉인 해제 후 장비) 중 하나를 고른다. 고르면 Lv4(마지막)
        public const int BranchA = 0, BranchB = 1, BranchMod = 2;
        public const int EvolveLevel = 3;
        public bool HasEvolutions => evolutionA != null && evolutionA.IsConfigured && evolutionB != null && evolutionB.IsConfigured;
        public TowerEvolution GetEvolution(int branch) => branch == BranchA ? evolutionA : branch == BranchB ? evolutionB : equipmentMod;

        public int MaxLevel => 1 + (upgradeCosts?.Length ?? 0);
        public int EquipmentUpgradeCost => Mathf.Max(1, upgradeEquipmentCount);

        public int GetGoldUpgradeCost(int level) =>
            level >= 1 && level < MaxLevel ? Mathf.Max(0, upgradeCosts[level - 1]) : 0;

        public TowerUpgradeData GetUpgrade(TowerUpgradePath path, int level)
        {
            if (level < 1 || level >= MaxLevel) return null;
            if (level >= EvolveLevel && (HasEvolutions || HasMod)) return null;   // Lv3부터는 진화·개조로
            if (path == TowerUpgradePath.Equipment) return null;   // v2.2: 장비는 봉인 해제·장비 개조에만 쓴다 (예전 장비 강화 없음)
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
