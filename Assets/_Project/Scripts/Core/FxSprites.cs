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

        // 떨어지는 장비 아이콘 (그림 파일이 없을 때 쓰는 임시 그림). 방패 = 방패병의 빨간 둥근 방패, 나머지는 색 원.
        // 화풍 규칙대로 얇은 어두운 보라갈색 테두리 + 2~3단 명암. 진짜 아이콘 그림이 생기면 EquipmentData.icon에 넣는다.
        static readonly System.Collections.Generic.Dictionary<string, Sprite> equipmentIcons = new System.Collections.Generic.Dictionary<string, Sprite>();
        static readonly Color Outline = new Color32(58, 36, 48, 255);

        public static Sprite EquipmentIcon(string id, Color fallback)
        {
            string key = id ?? "";
            if (equipmentIcons.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite s = key == "shield" ? MakeColor("FxEquip_shield", 64, ShieldPixel) : MakeColor("FxEquip_" + key, 64, (x, y) => DiscPixel(x, y, fallback));
            equipmentIcons[key] = s;
            return s;
        }

        // ---------- 12/15 이펙트 알갱이 그림 (FxBit). 흰 면 + 짙은 외곽선, 색은 SpriteRenderer가 곱한다 ----------
        static Sprite puff, drop, chip, bubble;
        static readonly Color FxInk = new Color32(70, 52, 64, 255);   // 알갱이 외곽선 (인간 외곽선보다 조금 연하게)

        static Color Inked(float d, float edge, Color fill, float band = 0.16f)
        {
            if (d > edge) return Color.clear;
            Color c = d > edge - band ? FxInk : fill;
            c.a = Mathf.Clamp01((edge - d) * 24f);
            return c;
        }

        // 연기·포자 덩어리: 울퉁불퉁한 구름 원. 단단한 돌처럼 보이지 않게 (12/15 사진 확인) 테두리는 얇고 연하게,
        //   속은 가장자리로 갈수록 조금 비치게, 위 왼쪽 밝게 / 아래 오른쪽 살짝 어둡게
        public static Sprite Puff => puff != null ? puff : puff = MakeColor("FxPuff", 48, (x, y) =>
        {
            float ang = Mathf.Atan2(y, x);
            float edge = 0.88f + 0.07f * Mathf.Sin(ang * 3f + 0.6f) + 0.04f * Mathf.Sin(ang * 5f);
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > edge) return Color.clear;
            float shade = Mathf.Clamp01(0.5f + (y - x) * 0.35f);
            Color c = d > edge - 0.07f ? new Color(0.66f, 0.64f, 0.7f) : Color.Lerp(new Color(0.84f, 0.84f, 0.88f), Color.white, shade);
            c.a = Mathf.Clamp01((edge - d) * 20f) * (d > edge - 0.07f ? 0.75f : Mathf.Lerp(0.95f, 0.7f, d / edge));
            return c;
        });

        // 물방울: 위가 뾰족한 방울 (슬라임 점액)
        public static Sprite Drop => drop != null ? drop : drop = MakeColor("FxDrop", 32, (x, y) =>
        {
            float cy = -0.3f, r = 0.6f;
            float d;
            if (y < cy) d = Mathf.Sqrt(x * x + (y - cy) * (y - cy)) / r;
            else { float w = r * Mathf.Clamp01(1f - (y - cy) / 1.2f); d = w <= 0.001f ? 2f : Mathf.Abs(x) / w; }
            Color fill = (x < -0.15f && y < 0.1f && y > -0.6f) ? Color.white : new Color(0.88f, 0.9f, 0.88f);
            return Inked(d, 1f, fill, 0.3f);
        });

        // 돌·뼈 조각: 모난 다섯 모 조각
        public static Sprite Chip => chip != null ? chip : chip = MakeColor("FxChip", 24, (x, y) =>
        {
            float ang = Mathf.Atan2(y, x);
            float k = Mathf.Repeat(ang / (Mathf.PI * 2f) * 5f, 1f);
            float edge = Mathf.Lerp(0.95f, 0.72f, Mathf.Abs(k - 0.5f) * 2f);
            float d = Mathf.Sqrt(x * x + y * y);
            Color fill = (y - x) > 0.2f ? Color.white : new Color(0.82f, 0.82f, 0.82f);
            return Inked(d, edge, fill, 0.25f);
        });

        // 거품: 테두리 + 반투명 속 + 흰 반짝임 (독 거품)
        public static Sprite Bubble => bubble != null ? bubble : bubble = MakeColor("FxBubble", 32, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 1f) return Color.clear;
            if (Mathf.Sqrt((x + 0.32f) * (x + 0.32f) + (y - 0.32f) * (y - 0.32f)) < 0.2f) return Color.white;
            Color c = d > 0.78f ? FxInk : new Color(1f, 1f, 1f, 0.45f);
            c.a *= Mathf.Clamp01((1f - d) * 24f);
            return c;
        });

        // ---------- 12/14 새 타워 임시 효과 그림 (진짜 그림이 오면 바꾼다) ----------
        static Sprite cocoon, flame, skull, orb, glow, square;

        // 1 x 1칸 흰 네모 (선, 막대)
        public static Sprite Square => square != null ? square : square = Make("FxSquare", 4, 4, (x, y) => 1f);

        // 거미 고치: 흰 타원 + 비스듬한 실 줄무늬 + 얇은 테두리. 1 x 1칸 (고치를 감을 때 인간 키에 맞춰 늘린다)
        public static Sprite Cocoon => cocoon != null ? cocoon : cocoon = MakeColor("FxCocoon", 48, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x / 0.62f + y * y);
            if (d > 1f) return Color.clear;
            // 12/15: 실이 두 방향으로 엇갈려 감긴 줄무늬 + 탑·인간 그림처럼 짙은 테두리
            bool strand = Mathf.Repeat((y + x * 0.35f) * 6f, 1f) < 0.22f || Mathf.Repeat((y - x * 0.6f) * 3.5f + 0.4f, 1f) < 0.12f;
            Color c = d > 0.88f ? new Color32(84, 70, 92, 255) : strand ? new Color32(196, 198, 214, 255) : new Color32(244, 244, 250, 255);
            if (d <= 0.9f && x - y > 0.6f) c *= 0.88f;   // 아래 오른쪽 그늘
            c.a = Mathf.Clamp01((1f - d) * 24f) * 0.95f;
            return c;
        });

        // 저주 불꽃: 아래가 둥글고 위가 뾰족한 물방울 (흰색, 색은 SpriteRenderer에서)
        public static Sprite Flame => flame != null ? flame : flame = Make("FxFlame", 24, 32, (x, y) =>
        {
            float w = y < 0f ? Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)) : 1f - y;   // 아래 반원 + 위 삼각
            float a = w <= 0f ? 0f : Mathf.Clamp01((w - Mathf.Abs(x)) * 6f);
            return a;
        });

        // 투석기가 던지는 해골 (임시): 뼈색 머리 + 눈구멍 둘 + 턱
        public static Sprite Skull => skull != null ? skull : skull = MakeColor("FxSkull", 32, (x, y) =>
        {
            float head = Mathf.Sqrt(x * x + (y - 0.12f) * (y - 0.12f) * 1.2f);
            bool jaw = y < -0.35f && y > -0.85f && Mathf.Abs(x) < 0.45f;
            if (head > 0.85f && !jaw) return Color.clear;
            bool eye = Mathf.Sqrt((Mathf.Abs(x) - 0.32f) * (Mathf.Abs(x) - 0.32f) + (y - 0.05f) * (y - 0.05f)) < 0.2f;
            if (eye) return new Color32(58, 36, 48, 255);
            bool edge = head > 0.72f && !jaw;
            Color c = edge ? new Color32(58, 36, 48, 255) : y > 0.35f ? new Color32(246, 240, 222, 255) : new Color32(222, 212, 188, 255);
            if (jaw && Mathf.Repeat(x * 4f, 1f) < 0.18f) c = new Color32(150, 138, 120, 255);   // 이빨 사이
            return c;
        });

        // 마법탄: 가운데가 하얗고 바깥이 흐린 빛 (색은 SpriteRenderer에서)
        public static Sprite Orb => orb != null ? orb : orb = Make("FxOrb", 32, 32, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1.6f - d * 1.6f);
        });

        // 범위 표시용 부드러운 원 (포자 구름, 폭발 먼지)
        public static Sprite Glow => glow != null ? glow : glow = Make("FxGlow", 64, 64, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            return d > 1f ? 0f : Mathf.Clamp01((1f - d) * 3f) * (0.55f + 0.45f * d);
        });

        static Color ShieldPixel(float x, float y)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 1f) return Color.clear;
            Color c;
            // 굵은 테두리 → 쇠테(징 4개) → 빨간 판(위 왼쪽 밝게, 아래 어둡게) → 작은 쇠 돌기. 과녁처럼 보이지 않게 안쪽 줄은 없앴다
            float ang = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            bool rivet = d > 0.72f && d < 0.86f && Mathf.Abs(Mathf.DeltaAngle(ang, 45f + Mathf.Round((ang - 45f) / 90f) * 90f)) < 9f;
            if (d > 0.88f) c = Outline;
            else if (d > 0.7f) c = rivet ? Outline : y > -0.1f ? new Color32(206, 210, 218, 255) : new Color32(150, 155, 164, 255);   // 쇠테 (위가 밝게)
            else if (d < 0.13f) c = (x + y) > 0f ? new Color32(236, 238, 242, 255) : new Color32(170, 174, 182, 255);                   // 가운데 쇠 돌기
            else if (d > 0.62f) c = new Color32(140, 36, 32, 255);                                                                           // 판 가장자리 그늘
            else c = (y - x) > 0.45f && d < 0.58f ? new Color32(226, 92, 76, 255) : (y < -0.25f ? new Color32(168, 44, 38, 255) : new Color32(200, 57, 47, 255));
            c.a = Mathf.Clamp01((1f - d) * 32f);
            return c;
        }

        static Color DiscPixel(float x, float y, Color fill)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            if (d > 1f) return Color.clear;
            Color c = d > 0.84f ? Outline : (y - x) > 0.5f && d < 0.6f ? Color.Lerp(fill, Color.white, 0.35f) : y < -0.3f ? fill * 0.8f : fill;
            c.a = Mathf.Clamp01((1f - d) * 32f);
            return c;
        }

        static Sprite MakeColor(string name, int size, System.Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                    px[j * size + i] = pixel((i + 0.5f) / size * 2f - 1f, (j + 0.5f) / size * 2f - 1f);
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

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
