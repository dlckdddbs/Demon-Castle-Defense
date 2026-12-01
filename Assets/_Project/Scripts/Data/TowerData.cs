using UnityEngine;

namespace DemonCastle
{
    public enum TowerRole { Attack, Summon }

    // 몬스터 타워 (기획서 4.2, 13.1 TowerData). 진화·장착·제물은 3~4단계에서 추가.
    [CreateAssetMenu(menuName = "DemonCastle/Tower", fileName = "Tower_")]
    public class TowerData : ScriptableObject
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public TowerRole role;
        public TowerBase prefab;   // 비어 있으면 건설 메뉴에서 잠김("2단계")으로 보인다
        [Min(0)] public int buildCost = 70;
        public int[] upgradeCosts = { 60, 90, 130 };   // Lv2, Lv3(진화 선택), Lv4

        [Header("공격형")]
        [Min(0f)] public float range = 3.5f;           // 칸
        [Min(0.05f)] public float attackInterval = 1.2f;
        [Min(0)] public int damage = 8;

        [Header("소환형")]
        [Min(0.1f)] public float summonInterval = 5f;
        [Min(1)] public int maxSummons = 2;
        [Min(0f)] public float respawnDelay = 12f;

        [Header("그림")]
        public Sprite icon;                         // 건설 메뉴 아이콘. 없으면 placeholderColor 원으로
        public Color placeholderColor = Color.white;
    }
}
