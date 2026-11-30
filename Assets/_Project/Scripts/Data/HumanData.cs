using UnityEngine;

namespace DemonCastle
{
    // 침공하는 인간 병종 (기획서 7.1, 13.1 HumanData)
    [CreateAssetMenu(menuName = "DemonCastle/Human", fileName = "Human_")]
    public class HumanData : ScriptableObject
    {
        public string id;
        public string displayName;
        [Min(1)] public int maxHp = 30;
        [Min(0)] public int armor;                 // 방패병 등의 방어
        [Min(0.1f)] public float moveSpeed = 1f;   // 칸/초
        [Min(1)] public int castleDamage = 1;      // 성에 도착하면 깎는 체력 (일반 1, 정예/보스는 더 크게)
        [Min(0)] public int goldReward = 5;
        public bool ranged;                        // 원거리병: 소환 유닛을 멀리서 공격

        [Header("약탈")]
        public EquipmentData dropItem;
        [Range(0f, 1f)] public float dropChance = 0.5f;

        [Header("임시 그림")]
        public Color placeholderColor = Color.white;
        [Min(0.1f)] public float placeholderSize = 0.5f;   // 칸
    }
}
