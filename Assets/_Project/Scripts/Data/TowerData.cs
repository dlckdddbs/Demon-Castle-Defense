using System;
using UnityEngine;

namespace DemonCastle
{
    public enum TowerRole { Attack, Summon, Special }   // Special = 거미 둥지 (공격도 소환도 아닌 고치)
    public enum TowerUpgradePath { Gold, Equipment }
    // DrainRate = 거미 고치 체력 감소 (+0.02 = +2%p), MinionPower = 언데드 하수인 체력·공격 비율 (+0.1 = +10%p)
    public enum TowerUpgradeStat { Damage, Range, BlastRadius, SummonHp, DrainRate, MinionPower }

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
        [Tooltip("슬라임·투석기 폭발 반경 추가 (칸)")] public float blastRadiusBonus;

        [Header("12/14 새 타워 갈래 (안 쓰는 항목은 기본값)")]
        [Tooltip("독버섯: 독 피해 배율")] [Min(0f)] public float poisonMultiplier = 1f;
        [Tooltip("독버섯: 독·약화 시간 추가 (초)")] public float poisonDurationBonus;
        [Tooltip("독버섯: 받는 피해 증가 추가 (0.15 = +15%p)")] public float vulnerableBonus;
        [Tooltip("독버섯: 독 걸린 인간 방어 감소")] [Min(0)] public int armorShred;
        [Tooltip("마법사: 같은 인간을 계속 때릴 때마다 피해 +n (0.2 = +20%)")] [Min(0f)] public float focusStep;
        [Tooltip("마법사: 집중 최대 추가 피해 (0.8 = +80%)")] [Min(0f)] public float focusMax;
        [Tooltip("마법사: 연쇄 번개가 더 튕기는 수")] [Min(0)] public int chainCount;
        [Tooltip("마법사: 튕길 때마다 줄어드는 피해 (0.4 = -40%)")] [Range(0f, 1f)] public float chainFalloff;
        [Tooltip("투석기: 한 번에 던지는 해골 수 (0, 1 = 하나)")] [Min(0)] public int projectileCount;
        [Tooltip("언데드: 하수인 최대 수 추가")] public int maxSummonBonus;
        [Tooltip("언데드: 하수인 최대 수를 이 값으로 (0 = 그대로)")] [Min(0)] public int maxSummonOverride;
        [Tooltip("언데드: 하수인 체력 = 원래 인간의 이 비율로 (0 = 그대로)")] [Min(0f)] public float minionHpRatioOverride;
        [Tooltip("언데드: 하수인이 버티는 시간 (0 = 그대로)")] [Min(0f)] public float minionLifetimeOverride;
        [Tooltip("언데드: 정예도 저주한다")] public bool raiseElite;
        [Tooltip("거미: 감기 전에 길 뒤로 끌고 오는 거리 (칸)")] [Min(0f)] public float pullBack;
        [Tooltip("거미: 고치 속 체력이 이 비율 이하면 바로 먹어 치운다")] [Range(0f, 1f)] public float executeThreshold;
        [Tooltip("마법사·거미: 맨 뒤 인간을 먼저 노린다")] public bool targetLast;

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
        // 제물을 실제로 바칠 수 있는 타워 (canSacrifice여도 효과 코드가 없으면 false: 12/16 언데드 묘지 "망자의 행진"은 아직 없음)
        public bool SacrificeReady => canSacrifice && prefab != null && prefab.HasSacrifice;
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

        // 12/14 타워 8종 (기획서 v2.3 1.2). 언데드 저주·거미 고치도 위 공격형 값(사거리, 공격 간격)을 쓰고,
        // 최대 하수인·고치 수는 maxSummons, 하수인이 막는 수는 blockCount를 쓴다.
        [Header("특수 능력 (새 타워용)")]
        [Tooltip("마법사·독버섯: 방어력을 무시하고 피해를 준다")]
        public bool ignoreArmor;
        [Tooltip("마법사: 정예에게 추가 피해 (0.5 = +50%)")]
        [Min(0f)] public float eliteBonus;
        [Tooltip("독버섯: 초당 독 피해")]
        [Min(0f)] public float poisonDps;
        [Min(0f)] public float poisonDuration;
        [Tooltip("독버섯: 독에 걸린 인간이 받는 피해 증가 (0.15 = 15%)")]
        [Range(0f, 1f)] public float damageTakenBonus;
        [Tooltip("거미 둥지: 고치가 매초 잃는 최대 체력 비율 (0.04 = 4%, 정예는 절반)")]
        [Range(0f, 1f)] public float drainPercent;
        [Tooltip("언데드 묘지: 하수인 체력·공격 = 원래 인간의 이 비율")]
        [Min(0.05f)] public float minionRatio = 0.5f;
        [Tooltip("언데드 묘지: 하수인이 버티는 시간 (초). 매초 최대 체력의 1/n을 잃는다")]
        [Min(1f)] public float minionLifetime = 15f;

        [Header("제물")]
        [Tooltip("소환형 3종(슬라임 둥지·골렘 제단·언데드 묘지)만 제물로 바칠 수 있다")]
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

        public string RoleLabel => role switch { TowerRole.Summon => "소환형", TowerRole.Special => "특수형", _ => "공격형" };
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
