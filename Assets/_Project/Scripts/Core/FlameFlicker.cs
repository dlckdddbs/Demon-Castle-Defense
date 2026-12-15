using UnityEngine;

namespace DemonCastle
{
    // 12/15 일렁이는 불 그림 하나 (하수인 등 뒤의 푸른 불): 키가 늘었다 줄었다, 조금 기울고, 밝기가 흔들린다
    public class FlameFlicker : MonoBehaviour
    {
        public Vector2 baseScale = Vector2.one;
        public float alpha = 0.6f;
        public SpriteRenderer follow;   // 이 그림이 흐려지면 불도 같이 흐려진다 (나타날 때, 쓰러질 때)
        SpriteRenderer sr;
        float seed;

        public static FlameFlicker Attach(Transform parent, Sprite sprite, Vector3 localPos, Vector2 scale, float alpha, int order, SpriteRenderer follow = null, bool front = false)
        {
            var go = new GameObject("GhostFlame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            // 앞 불: 정렬 기준을 그림 아래 끝으로 → 같은 순서의 몸보다 앞에 그려진다
            sr.spriteSortPoint = front ? SpriteSortPoint.Pivot : SpriteSortPoint.Center;
            var f = go.AddComponent<FlameFlicker>();
            f.baseScale = scale;
            f.alpha = alpha;
            f.follow = follow;
            f.sr = sr;
            f.seed = Random.Range(1f, 100f);
            f.Update();
            return f;
        }

        void Update()
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            float a = Mathf.PerlinNoise(Time.time * 7f, seed);
            float b = Mathf.PerlinNoise(Time.time * 8f, seed + 5f);
            transform.localScale = new Vector3(baseScale.x * (0.94f + 0.12f * a), baseScale.y * (0.85f + 0.3f * a), 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, (b - 0.5f) * 8f);
            float k = follow != null ? follow.color.a : 1f;
            sr.color = new Color(1f, 1f, 1f, alpha * k * (0.8f + 0.2f * b));
        }
    }
}
