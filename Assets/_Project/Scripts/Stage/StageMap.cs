using UnityEngine;

namespace DemonCastle
{
    // 스테이지별 맵 프리팹의 루트. Game 씬은 StageData.mapPrefab을 불러와 이 참조들을 쓴다.
    public class StageMap : MonoBehaviour
    {
        public PathRoute route;
        public BuildSlot[] slots = new BuildSlot[0];
        public Transform castle;
    }
}
