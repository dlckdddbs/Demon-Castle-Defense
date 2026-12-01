using System.Linq;
using UnityEngine;

namespace DemonCastle
{
    // 스테이지별 맵 프리팹의 루트. Game 씬은 StageData.mapPrefab을 불러와 이 참조들을 쓴다.
    // 길은 여러 개일 수 있다 (스테이지 1: 위 굴, 아래 굴 → 성 앞에서 합쳐짐).
    // 타워 자리(BuildSlot)는 자식에서 자동으로 모은다: 프리팹에서 자리를 옮기거나 복제·삭제해도 따로 연결할 필요가 없다.
    public class StageMap : MonoBehaviour
    {
        public PathRoute[] routes = new PathRoute[0];
        public BuildSlot[] slots = new BuildSlot[0];
        public Transform castle;

        public int RouteCount => routes.Length;

        void Awake() => CollectSlots();

        void OnValidate() => CollectSlots();

        void CollectSlots()
        {
            BuildSlot[] found = GetComponentsInChildren<BuildSlot>(true);
            if (!found.SequenceEqual(slots)) slots = found;
        }

        // 범위를 벗어난 번호는 가장 가까운 길로 (길이 1개인 맵에서도 웨이브 데이터가 그대로 동작)
        public PathRoute GetRoute(int index) =>
            routes.Length == 0 ? null : routes[Mathf.Clamp(index, 0, routes.Length - 1)];

        // 모든 길 중에서 p와 가장 가까운 길 위의 점 (골렘이 막아설 위치, 슬라임이 기다릴 위치)
        public Vector2 ClosestPathPoint(Vector2 p, out float distance)
        {
            Vector2 best = p;
            distance = float.MaxValue;
            foreach (PathRoute route in routes)
            {
                if (route == null) continue;
                Vector2 c = route.ClosestPoint(p, out float d);
                if (d < distance) { distance = d; best = c; }
            }
            return best;
        }
    }
}
