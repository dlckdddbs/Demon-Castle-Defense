using UnityEngine;

namespace DemonCastle
{
    // 마왕 간부 종류 (12/14 사용자 결정: 3명)
    //   TowerDamage : 주변 타워 공격력 강화 (악마의 눈)
    //   SummonHp    : 주변 소환 유닛 체력 강화 (강령술사)
    //   Fighter     : 같이 싸우는 유닛 (흑기사) - 골렘처럼 길에 나가 막고 싸운다
    public enum GeneralKind { TowerDamage, SummonHp, Fighter }

    // 마왕 간부 (기획서 v2.3 8장). 덱에 1명 데려가서, 준비 시간에 빈 타워 자리에 세운다 (골드 없음, 타워 한 자리를 쓴다).
    // 옮기기: 준비 시간에만 거두었다가 다시 세운다. 스테이지를 처음 지켜 내면 열린다 (unlockStage).
    [CreateAssetMenu(menuName = "DemonCastle/General", fileName = "General_")]
    public class GeneralData : ScriptableObject
    {
        // 덱 편성과 간부 데이터는 유지하고, 현재 전투에서의 배치만 비활성화한다.
        public static bool BattleEnabled => false;

        public string id;
        public string displayName;
        [TextArea] public string description;
        public GeneralKind kind;
        [Tooltip("이 스테이지를 처음 지켜 내면 열린다")] [Min(1)] public int unlockStage = 1;
        public TowerBase prefab;   // 자리에 서는 모습 (GeneralTower)

        [Header("주변 효과 (반경 안의 타워)")]
        [Min(0f)] public float auraRadius = 3.5f;
        [Tooltip("타워 공격력 +n (0.2 = +20%)")] [Min(0f)] public float towerDamageBonus;
        [Tooltip("소환 유닛 체력 +n (0.3 = +30%)")] [Min(0f)] public float summonHpBonus;
        [Tooltip("다시 소환하는 시간 -n (0.2 = 20% 빨라짐)")] [Range(0f, 0.9f)] public float respawnBonus;

        [Header("같이 싸우는 간부 (Fighter)")]
        [Min(1)] public int fighterHp = 240;
        [Min(0)] public int fighterDamage = 14;
        [Min(1)] public int fighterBlock = 2;
        [Min(0.2f)] public float fighterInterval = 1.1f;
        [Min(1f)] public float fighterRespawn = 15f;
        public HumanData fighterLook;   // 임시 그림: 이 인간 그림을 어둡게 칠해 쓴다 (전용 그림이 오면 바꾼다)
        public Color fighterTint = new Color(0.42f, 0.32f, 0.58f);

        [Header("그림")]
        public Sprite icon;
        public Color placeholderColor = Color.white;

        public string EffectText => kind switch
        {
            GeneralKind.TowerDamage => $"주변 {auraRadius:0.#}칸 타워 공격력 +{Mathf.RoundToInt(towerDamageBonus * 100f)}%",
            GeneralKind.SummonHp => $"주변 {auraRadius:0.#}칸 소환 유닛 체력 +{Mathf.RoundToInt(summonHpBonus * 100f)}%, 다시 소환 -{Mathf.RoundToInt(respawnBonus * 100f)}%",
            _ => $"가장 가까운 길에 나가 인간 {fighterBlock}명을 막고 싸운다 (체력 {fighterHp}, 쓰러지면 {fighterRespawn:0}초 뒤 다시)",
        };
    }
}
