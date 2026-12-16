using System;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    [Serializable]
    public class SpawnGroup
    {
        public HumanData human;
        [Min(1)] public int count = 5;
        [Min(0.1f)] public float interval = 1f;   // 같은 그룹 안 출현 간격(초)
        [Min(0f)] public float startDelay;        // 웨이브 시작 후 이 그룹이 나오기까지(초)
        [Tooltip("나오는 길: 0 = 첫 번째 길(위 굴), 1 = 두 번째 길(아래 굴), -1 = 한 명씩 번갈아")]
        public int route;
    }

    // 기획서 13.1 WaveData
    [Serializable]
    public class WaveData
    {
        public List<SpawnGroup> groups = new List<SpawnGroup>();
    }

    // 기획서 8.3 스테이지·장비별 누적 반출 한도
    [Serializable]
    public class ExtractionLimit
    {
        public EquipmentData item;
        [Min(0)] public int limit;
    }

    // 기획서 13.1 StageData
    [CreateAssetMenu(menuName = "DemonCastle/Stage", fileName = "Stage_")]
    public class StageData : ScriptableObject
    {
        public const int DemoStartGold = 2000;

        public int stageNumber = 1;
        public string displayName;
        public GameObject mapPrefab;
        [Min(1)] public int castleHp = 20;
        [Min(0)] public int startGold = DemoStartGold;
        [Tooltip("인간 체력 배율 (난이도, 12/14). 1 = 병종 체력 그대로")] [Min(0.1f)] public float humanHpScale = 1f;
        public List<TowerData> towers = new List<TowerData>();
        public List<WaveData> waves = new List<WaveData>();
        public List<EquipmentData> loot = new List<EquipmentData>();
        public List<ExtractionLimit> extractionLimits = new List<ExtractionLimit>();

        [Header("테스트")]
        [Tooltip("지정하면 모든 무리가 이 병종으로 나온다 (새 그림 확인용). 비우면 웨이브에 적힌 병종 그대로")]
        public HumanData onlyHuman;
    }
}
