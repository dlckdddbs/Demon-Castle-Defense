using UnityEngine;

namespace DemonCastle
{
    // 인간이 장비를 떨어뜨리는 연출: 쓰러진 자리에서 튀어 올라 땅에 떨어지고, 잠깐 놓여 있다가 위쪽 바의 장비 칸으로 날아간다.
    // 개수는 떨어뜨리는 순간 이미 늘어 있다(StageManager.AddLoot). 이건 보이기만 하는 것.
    // 가득 차서 골드로 바뀐 장비(toHud = false)는 땅에 떨어진 뒤 흐려지며 사라진다.
    public class LootDrop : MonoBehaviour
    {
        const float PopTime = 0.42f, RestTime = 0.4f, FlyTime = 0.45f, FadeTime = 0.3f;
        const float IconSize = 0.5f;    // 칸 (1080p에서 약 48px, 인간 키의 약 0.9배)
        const int SortOrder = 400;       // 인간(50)과 체력바보다 위

        SpriteRenderer body, shadow;
        Vector3 start, land;
        bool toHud;
        float t;
        Vector3 flyFrom;

        public static LootDrop Spawn(EquipmentData item, Vector3 position, bool toHud)
        {
            if (item == null) return null;
            var go = new GameObject("LootDrop_" + item.id);
            var drop = go.AddComponent<LootDrop>();
            drop.Init(item, position, toHud);
            return drop;
        }

        void Init(EquipmentData item, Vector3 position, bool flyToHud)
        {
            toHud = flyToHud;
            start = position;
            land = position + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.18f, -0.05f), 0f);
            transform.position = start;

            shadow = FxSprites.AddShadow(transform, new Vector2(0.3f, 0.1f), 0.3f);
            shadow.sortingOrder = SortOrder - 1;

            body = new GameObject("Icon").AddComponent<SpriteRenderer>();
            body.transform.SetParent(transform, false);
            body.sprite = item.icon != null ? item.icon : FxSprites.EquipmentIcon(item.id, item.placeholderColor);
            body.sortingOrder = SortOrder;
            float scale = IconSize / Mathf.Max(0.01f, body.sprite.bounds.size.x);
            body.transform.localScale = Vector3.one * scale;
        }

        void Update()
        {
            t += Time.deltaTime;
            if (t < PopTime)
            {
                // 포물선: 위로 0.55칸 튀었다가 떨어진 자리로
                float k = t / PopTime;
                transform.position = Vector3.Lerp(start, land, k);
                body.transform.localPosition = new Vector3(0f, 0.55f * 4f * k * (1f - k) + 0.12f, 0f);
                body.transform.localRotation = Quaternion.Euler(0f, 0f, (1f - k) * 200f);
                shadow.transform.localScale = new Vector3(0.3f, 0.2f, 1f) * (0.6f + 0.4f * k);
                return;
            }
            if (t < PopTime + RestTime)
            {
                // 땅에서 살짝 통통
                float k = (t - PopTime) / RestTime;
                transform.position = land;
                body.transform.localRotation = Quaternion.identity;
                body.transform.localPosition = new Vector3(0f, 0.12f + Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * 0.05f * (1f - k), 0f);
                flyFrom = body.transform.position;
                return;
            }

            if (!toHud || !HudView.TryGetLootWorldPoint(out Vector3 target))
            {
                // 골드로 바뀐 장비 (또는 위쪽 바를 못 찾을 때): 흐려지며 사라진다
                float k = (t - PopTime - RestTime) / FadeTime;
                SetAlpha(1f - k);
                if (k >= 1f) Destroy(gameObject);
                return;
            }

            float f = Mathf.Clamp01((t - PopTime - RestTime) / FlyTime);
            float ease = f * f;
            if (shadow) shadow.enabled = false;
            body.transform.position = Vector3.Lerp(flyFrom, target, ease) + Vector3.up * Mathf.Sin(f * Mathf.PI) * 0.6f;
            body.transform.localScale = Vector3.one * (IconSize / Mathf.Max(0.01f, body.sprite.bounds.size.x)) * Mathf.Lerp(1f, 0.6f, f);
            if (f >= 1f)
            {
                HudView.PulseLoot();
                Destroy(gameObject);
            }
        }

        void SetAlpha(float a)
        {
            a = Mathf.Clamp01(a);
            Color c = body.color; c.a = a; body.color = c;
            if (shadow) { Color s = shadow.color; s.a = 0.3f * a; shadow.color = s; }
        }
    }
}
