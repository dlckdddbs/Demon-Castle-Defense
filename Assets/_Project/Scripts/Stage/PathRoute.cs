using UnityEngine;

namespace DemonCastle
{
    // 인간이 따라가는 길 (기획서 13.3 Waypoint 기반 이동). points 순서대로 이어진다.
    public class PathRoute : MonoBehaviour
    {
        public Transform[] points = new Transform[0];
        [Min(0.1f)] public float width = 1.1f;

        public int Count => points.Length;
        public Vector3 GetPoint(int index) => points[index].position;

        // 길 위에서 p와 가장 가까운 점. 골렘이 막아설 고정 위치를 정할 때 쓴다.
        public Vector2 ClosestPoint(Vector2 p, out float distance)
        {
            Vector2 best = points.Length > 0 ? (Vector2)points[0].position : p;
            distance = float.MaxValue;
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = points[i].position;
                Vector2 ab = (Vector2)points[i + 1].position - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                Vector2 c = a + ab * t;
                float d = Vector2.Distance(p, c);
                if (d < distance) { distance = d; best = c; }
            }
            return best;
        }

        public float DistanceTo(Vector2 p)
        {
            ClosestPoint(p, out float d);
            return d;
        }

        // 길 시작점에서 p와 가장 가까운 길 위 지점까지, 길을 따라 잰 거리 (누가 더 앞에 있는지 비교할 때)
        public float DistanceAlong(Vector2 p)
        {
            float best = float.MaxValue, at = 0f, walked = 0f;
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector2 a = points[i].position;
                Vector2 ab = (Vector2)points[i + 1].position - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) { best = d; at = walked + ab.magnitude * t; }
                walked += ab.magnitude;
            }
            return at;
        }

        void OnDrawGizmos()
        {
            if (points == null) return;
            Gizmos.color = Color.yellow;
            for (int i = 0; i < points.Length - 1; i++)
                if (points[i] && points[i + 1]) Gizmos.DrawLine(points[i].position, points[i + 1].position);
        }
    }
}
