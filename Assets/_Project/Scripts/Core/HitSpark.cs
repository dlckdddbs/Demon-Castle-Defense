using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 맞는 순간 반짝임: 작은 별빛이 0.15초 동안 커졌다 사라진다.
    // 웹에서 버벅이지 않게 미리 만든 것을 돌려 쓴다 (씬이 바뀌면 새로 만든다).
    public class HitSpark : MonoBehaviour
    {
        public static readonly Color Arrow = new Color(1f, 0.95f, 0.7f);   // 화살
        public static readonly Color Stone = new Color(0.85f, 0.82f, 0.78f); // 골렘을 때릴 때 (돌가루)
        public static readonly Color Punch = new Color(1f, 1f, 1f);       // 골렘 주먹
        public static readonly Color Muzzle = new Color(1f, 0.8f, 0.3f);  // 총구 불꽃 (12/15 총병)

        const float Duration = 0.15f;
        static readonly List<HitSpark> pool = new List<HitSpark>();

        SpriteRenderer sr;
        float timer, size;
        Color color;

        public static void Spawn(Vector3 position, Color color, float size)
        {
            HitSpark spark = null;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (pool[i] == null) { pool.RemoveAt(i); continue; }   // 씬이 바뀌어 사라진 것
                if (!pool[i].gameObject.activeSelf) { spark = pool[i]; break; }
            }
            if (spark == null)
            {
                spark = new GameObject("HitSpark").AddComponent<HitSpark>();
                spark.sr = spark.gameObject.AddComponent<SpriteRenderer>();
                spark.sr.sprite = FxSprites.Spark;
                spark.sr.sortingOrder = 48;   // 유닛 위, 체력바 아래
                pool.Add(spark);
            }
            spark.transform.position = position;
            spark.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f));
            spark.color = color;
            spark.size = size;
            spark.timer = 0f;
            spark.gameObject.SetActive(true);
            spark.Apply(0f);
        }

        void Update()
        {
            timer += Time.deltaTime;
            if (timer >= Duration) { gameObject.SetActive(false); return; }
            Apply(timer / Duration);
        }

        void Apply(float k)
        {
            transform.localScale = Vector3.one * size * Mathf.Lerp(0.45f, 1f, Mathf.Sqrt(k));
            Color c = color;
            c.a = 1f - k * k;
            sr.color = c;
        }
    }
}
