using UnityEngine;

namespace DemonCastle
{
    // 그림 파일 없이 코드로 만드는 작은 효과용 그림 (처음 쓸 때 한 번 만든다).
    //   Shadow : 발밑 그림자 (가운데 진하고 가장자리로 흐려지는 타원). 1 x 0.5칸
    //   Spark  : 맞는 순간 반짝임 (네 갈래 별빛). 1 x 1칸
    public static class FxSprites
    {
        static Sprite shadow, spark;

        // 가운데는 발에 가려지므로, 가장자리 가까이까지 고르게 진하다가 바깥 40%에서만 부드럽게 사라지게
        public static Sprite Shadow => shadow != null ? shadow : shadow = Make("FxShadow", 64, 32, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);              // 타원 가장자리 = 1
            float a = Mathf.Clamp01((1f - d) / 0.4f);
            return a * a * (3f - 2f * a);
        });

        public static Sprite Spark => spark != null ? spark : spark = Make("FxSpark", 32, 32, (x, y) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float cross = Mathf.Max(1f - ay * 7f - ax * 0.9f, 1f - ax * 7f - ay * 0.9f);
            float core = 1f - Mathf.Sqrt(x * x + y * y) * 2.2f;
            return Mathf.Clamp01(Mathf.Max(cross, core));
        });

        // alpha(x, y): x, y는 -1~1 (그림 가운데 0)
        static Sprite Make(string name, int w, int h, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = (i + 0.5f) / w * 2f - 1f, y = (j + 0.5f) / h * 2f - 1f;
                    px[j * w + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);   // 가로 1칸
        }

        // 발밑 그림자를 붙인다 (몸보다 뒤, 배경·타워 자리 표시보다 앞)
        public static SpriteRenderer AddShadow(Transform parent, Vector2 size, float alpha = 0.35f)
        {
            Transform existing = parent.Find("Shadow");
            var sr = existing != null ? existing.GetComponent<SpriteRenderer>() : new GameObject("Shadow").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.transform.localPosition = new Vector3(0f, -0.02f, 0f);   // 발보다 살짝 아래로 내려 앞쪽이 보이게
            sr.transform.localScale = new Vector3(size.x, size.y * 2f, 1f);   // 그림이 1 x 0.5칸이라 세로는 2배
            sr.sprite = Shadow;
            sr.color = new Color(0f, 0f, 0f, alpha);
            sr.sortingOrder = -2;
            return sr;
        }
    }
}
