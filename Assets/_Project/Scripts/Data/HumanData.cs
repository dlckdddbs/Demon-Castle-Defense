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
        [Tooltip("정예: 마법사 추가 피해를 받고, 저주받지 않으며(죽음의 기사 전까지), 거미 고치 체력 감소가 절반")]
        public bool elite;
        public bool ranged;                        // 원거리병: 골렘에게 막히지 않고, 앞쪽 골렘을 attackRange 거리에서 화살로 쏜다

        [Header("골렘과 싸울 때 (근접: 막힌 자리에서 / 원거리: 멀리서)")]
        [Min(0)] public int attackDamage = 4;
        [Min(0.2f)] public float attackInterval = 1f;
        [Min(0f)] public float attackRange = 2.2f;   // 원거리병만 (칸)
        [Tooltip("원거리병이 쏘는 것 (비우면 인간 프리팹의 화살). 총병 = 총알")]
        public Projectile shot;
        [Tooltip("오른쪽을 볼 때 쏘는 곳 (발 기준, 그림 1배 칸). 0이면 HumanUnit.bowOffset (활)")]
        public Vector2 shotOffset;

        [Header("약탈")]
        public EquipmentData dropItem;
        [Range(0f, 1f)] public float dropChance = 0.5f;

        [Header("그림 (없으면 아래 임시 원으로)")]
        public SpriteAnimData walk;       // 옆모습 (오른쪽을 본다, 왼쪽으로 갈 때는 뒤집는다)
        public SpriteAnimData walkUp;     // 뒷모습: 화면 위로 걸어갈 때 (없으면 walk)
        public SpriteAnimData walkDown;   // 앞모습: 화면 아래로 걸어올 때 (없으면 walk)
        public SpriteAnimData attack;     // eventFrame에 골렘에게 피해
        public SpriteAnimData idle;       // 막혀서 다음 공격을 기다릴 때

        [Header("그림 변형 (같은 그림으로 다른 병종: 정예 방패병 = 방패병 금빛, 크게)")]
        public Color tint = Color.white;
        [Min(0.5f)] public float sizeScale = 1f;
        [Header("임시 그림")]
        public Color placeholderColor = Color.white;
        [Min(0.1f)] public float placeholderSize = 0.5f;   // 칸
    }
}
