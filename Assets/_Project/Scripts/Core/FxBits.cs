using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 12/15 이펙트 알갱이 (그림 파일 없이 코드로): 날아가고, 떨어지고, 커지며 흐려지는 작은 그림 하나.
    //   연기 덩어리·물방울·돌 조각·거품·불씨를 섞어 포자 구름, 흙먼지, 점액 튐, 죽을 때 연기 같은 효과를 만든다 (Fx).
    //   인간·탑 그림처럼 짙은 외곽선이 있는 만화체 (FxSprites의 Puff, Drop, Chip, Bubble). 색은 SpriteRenderer에서 곱한다.
    //   웹에서 버벅이지 않게 미리 만든 것을 돌려 쓴다 (씬이 바뀌어 사라진 것은 건너뛴다).
    public class FxBit : MonoBehaviour
    {
        static readonly Stack<FxBit> idle = new Stack<FxBit>();

        SpriteRenderer sr;
        Vector3 vel;
        Vector2 shape;
        float gravity, drag, life, t, spin, size0, size1, fadeIn, floorY;
        bool hasFloor;
        Color color;

        public static FxBit Spawn(Sprite sprite, Vector3 at, Color color, float size, float life, int order = 47)
        {
            FxBit b = null;
            while (b == null && idle.Count > 0) b = idle.Pop();
            if (b == null)
            {
                b = new GameObject("FxBit").AddComponent<FxBit>();
                b.sr = b.gameObject.AddComponent<SpriteRenderer>();
            }
            b.transform.SetPositionAndRotation(new Vector3(at.x, at.y, 0f), Quaternion.identity);
            b.sr.sprite = sprite;
            b.sr.sortingOrder = order;
            b.sr.flipX = false;
            b.color = color;
            b.size0 = b.size1 = size;
            b.life = Mathf.Max(0.05f, life);
            b.t = 0f;
            b.vel = Vector3.zero;
            b.gravity = b.drag = b.spin = b.fadeIn = 0f;
            b.shape = Vector2.one;
            b.hasFloor = false;
            b.gameObject.SetActive(true);
            b.Apply();
            return b;
        }

        public FxBit Move(Vector2 velocity, float gravity = 0f, float drag = 0f) { vel = velocity; this.gravity = gravity; this.drag = drag; return this; }
        public FxBit Grow(float to) { size1 = to; return this; }
        public FxBit Spin(float degPerSec) { spin = degPerSec; return this; }
        public FxBit Turn(float deg) { transform.rotation = Quaternion.Euler(0f, 0f, deg); return this; }
        public FxBit Shape(float x, float y) { shape = new Vector2(x, y); Apply(); return this; }
        public FxBit FadeIn(float seconds) { fadeIn = seconds; Apply(); return this; }
        // 땅(y)에 닿으면 멈춘다 (튀는 조각이 땅에 떨어져 잠깐 놓였다 사라지게)
        public FxBit Floor(float y) { floorY = y; hasFloor = true; return this; }
        // 좌우 뒤집기 (같은 연기 그림이 반복돼 보이지 않게)
        public FxBit Flip(bool flip) { sr.flipX = flip; return this; }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            if (t >= life) { gameObject.SetActive(false); idle.Push(this); return; }
            if (drag > 0f) vel *= Mathf.Max(0f, 1f - drag * dt);
            vel.y -= gravity * dt;
            Vector3 p = transform.position + vel * dt;
            if (hasFloor && p.y < floorY && vel.y < 0f) { p.y = floorY; vel = Vector3.zero; gravity = 0f; spin = 0f; }
            transform.position = p;
            if (spin != 0f) transform.Rotate(0f, 0f, spin * dt);
            Apply();
        }

        void Apply()
        {
            float k = Mathf.Clamp01(t / life);
            float s = Mathf.Lerp(size0, size1, 1f - (1f - k) * (1f - k));
            transform.localScale = new Vector3(s * shape.x, s * shape.y, 1f);
            float a = k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f;   // 끝 45%에서 사라진다
            if (fadeIn > 0f) a *= Mathf.Clamp01(t / fadeIn);
            Color c = color;
            c.a *= a;
            sr.color = c;
        }
    }

    // 효과 모음 (12/15). 크기·범위는 칸 단위. 반경을 받는 효과는 실제 피해 반경만큼 퍼져서 플레이어가 범위를 읽을 수 있다.
    public static class Fx
    {
        public static readonly Color Dirt = new Color(0.78f, 0.66f, 0.5f);        // 흙먼지 (길 흙색보다 조금 회색)
        public static readonly Color SmokeGray = new Color(0.86f, 0.85f, 0.88f);   // 죽을 때 연기
        public static readonly Color Bone = new Color(0.95f, 0.91f, 0.8f);
        public static readonly Color StoneChip = new Color(0.62f, 0.6f, 0.58f);
        public static readonly Color Gold = new Color(1f, 0.86f, 0.4f);

        static float R(float a, float b) => Random.Range(a, b);
        static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        // 땅에 퍼지는 먼지 구름: 가운데서 반경까지 납작하게 퍼지며 커졌다 사라진다 (투석 착지, 탑 짓기, 하수인 일어남)
        public static void Dust(Vector3 at, float radius, Color color, int count = 8, float life = 0.55f)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = i * 360f / count + R(-18f, 18f);
                Vector2 d = Dir(ang);
                d.y *= 0.5f;   // 땅은 위에서 비스듬히 보이므로 위아래로는 반만
                float speed = radius / life * R(1.1f, 1.6f);
                Color c = color;
                c.a *= 0.7f;   // 12/15 사진: 외곽선 있는 코드 구름은 진하면 돌무더기처럼 보였다. 그림 연기는 명암이 있어 조금 진해도 된다
                FxBit.Spawn(FxArt.Smoke(i % 3), at + (Vector3)(d * radius * 0.15f), c, radius * 0.22f, life * R(0.85f, 1.15f), 44)
                    .Move(d * speed, 0f, 5f).Grow(radius * R(0.42f, 0.52f)).Shape(1f, 0.78f).Turn(R(-12f, 12f)).Flip(Random.value < 0.5f);
            }
        }

        // 튀는 조각: 위로 튀었다가 땅(at.y 근처)에 떨어진다 (투석 착지의 돌·뼈 조각)
        public static void Debris(Vector3 at, Color a, Color b, int count, float power)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 v = new Vector2(R(-1f, 1f) * power * 0.8f, R(0.9f, 1.6f) * power);
                FxBit.Spawn(FxSprites.Chip, at + new Vector3(R(-0.1f, 0.1f), 0.05f, 0f), i % 2 == 0 ? a : b, R(0.09f, 0.14f), R(0.7f, 0.9f), 46)
                    .Move(v, power * 3.2f).Spin(R(-540f, 540f)).Turn(R(0f, 360f)).Floor(at.y + R(-0.2f, 0.05f));
            }
        }

        // 물방울 튐 (슬라임 터짐)
        public static void Splash(Vector3 at, Color color, int count, float power)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = R(20f, 160f);
                Vector2 v = Dir(ang) * power * R(0.6f, 1.1f);
                // 방울 꼬리(뾰족한 쪽)가 날아가는 반대쪽을 보게
                FxBit.Spawn(FxSprites.Drop, at + new Vector3(0f, 0.1f, 0f), color, R(0.1f, 0.15f), R(0.45f, 0.6f), 46)
                    .Move(v, power * 3f).Floor(at.y + R(-0.25f, 0f)).Turn(ang + 90f);
            }
        }

        // 반짝이 알갱이가 사방으로 (마법탄 맞음, 거미줄 감김, 강화)
        public static void Sparkles(Vector3 at, Color color, int count, float power, float size = 0.18f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 v = Dir(i * 360f / count + R(-20f, 20f)) * power * R(0.6f, 1f);
                FxBit.Spawn(FxSprites.Spark, at, color, size * R(0.8f, 1.2f), R(0.25f, 0.4f), 48).Move(v, 0f, 6f).Grow(size * 0.3f).Spin(R(-200f, 200f));
            }
        }

        // 올라가는 연기 (인간이 쓰러질 때)
        public static void Smoke(Vector3 at, Color color, int count, float size)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 v = new Vector2(R(-0.6f, 0.6f), R(0.3f, 0.7f));
                Color c = color;
                c.a *= 0.75f;
                FxBit.Spawn(FxArt.Smoke(i % 3), at + new Vector3(R(-0.18f, 0.18f), R(-0.05f, 0.1f), 0f), c, size * R(0.45f, 0.65f), R(0.45f, 0.65f), 47)
                    .Move(v, -0.4f, 2.5f).Grow(size * R(0.95f, 1.2f)).Turn(R(-15f, 15f)).Flip(Random.value < 0.5f);
            }
        }

        // 위로 날아오르는 불씨 (유령불, 하수인 일어남)
        public static void Embers(Vector3 at, Color color, int count, float spread = 0.2f)
        {
            for (int i = 0; i < count; i++)
                FxBit.Spawn(FxSprites.Orb, at + new Vector3(R(-spread, spread), R(-0.05f, 0.1f), 0f), color, R(0.08f, 0.13f), R(0.5f, 0.8f), 49)
                    .Move(new Vector2(R(-0.2f, 0.2f), R(0.6f, 1.1f)), 0f, 1.5f).Grow(0.02f);
        }

        // 강화·진화: 금빛 원 + 위로 올라가는 반짝이
        public static void LevelUp(Vector3 at)
        {
            for (int i = 0; i < 14; i++)
                FxBit.Spawn(FxSprites.Spark, at + new Vector3(R(-0.45f, 0.45f), R(0f, 0.5f), 0f), Gold, R(0.16f, 0.24f), R(0.55f, 0.85f), 49)
                    .Move(new Vector2(0f, R(0.8f, 1.4f)), 0f, 1.5f).Grow(0.05f).Spin(R(-180f, 180f));
        }

        // (길이 사거리 안에 없을 때만 쓰는 예전 방식) 12/15 독버섯 독 안개: 갓에서 연기가 퐁 솟고, 밑동에서 안개가 땅을 따라 사거리 끝까지 굴러 퍼져 잠깐 머물다 흐려진다.
        //   사거리 판정은 탑 바닥(ground) 기준 원이라 안개도 원으로 퍼진다. 절반 넘게는 가장자리 띠에 고르게 놓아 범위가 읽히게,
        //   나머지는 안쪽에 흩는다. 안개는 땅에 깔리므로 유닛·탑보다 아래(정렬 -5)에 그린다.
        public static void PoisonFog(Vector3 cap, Vector3 ground, float radius, Color color)
        {
            const float Drag = 3.2f;
            float spin = R(0f, 360f);
            // 1) 바닥에 깔리는 옅은 안개 (테두리 없는 부드러운 원, FxSprites.Glow): 연기 덩어리 사이를 메워 한 장의 안개로 보이게
            int haze = Mathf.Clamp(Mathf.RoundToInt(radius * 3f), 5, 10);
            for (int i = 0; i < haze; i++)
            {
                float ang = spin + i * 360f / haze + R(-15f, 15f);
                float dist = radius * (i == 0 ? 0f : R(0.35f, 0.6f));
                Vector2 target = (Vector2)ground + Dir(ang) * dist;
                float travel = R(0.5f, 0.7f);
                Vector2 v0 = (target - (Vector2)ground) * Drag / (1f - Mathf.Exp(-Drag * travel));
                Color c = color;
                c.a *= 0.14f;   // 풀밭 초록과 섞이면 회색이 되므로 아주 옅게 (보라는 연기 덩어리가 맡는다)
                FxBit.Spawn(FxSprites.Glow, ground, c, 0.4f, R(1.6f, 1.9f), -6)
                    .Move(v0, 0f, Drag).Grow(radius * R(0.75f, 0.9f)).Shape(1f, 0.6f).FadeIn(0.15f);
            }
            // 2) 굴러 퍼지는 연기 덩어리: 절반 넘게는 가장자리 띠에 고르게 (범위가 읽히게), 나머지는 안쪽
            int rim = Mathf.Clamp(Mathf.RoundToInt(radius * 4.5f), 8, 16);   // 3칸 → 14
            int inner = Mathf.Clamp(Mathf.RoundToInt(radius * 2f), 4, 8);    // 3칸 → 6
            for (int i = 0; i < rim + inner; i++)
            {
                bool edge = i < rim;
                float ang = edge ? spin + i * 360f / rim + R(-8f, 8f) : R(0f, 360f);
                // 끌림 때문에 travel초 뒤에도 조금 더 밀려 나가 약 1.2배에서 멈춘다 → 가장자리는 사거리의 약 85%에 멈추고, 연기 폭만큼 사거리 끝을 덮는다
                float dist = radius * (edge ? R(0.66f, 0.72f) : Mathf.Sqrt(R(0.04f, 0.4f)));
                Vector2 start = (Vector2)ground + Dir(ang) * 0.15f;
                Vector2 target = (Vector2)ground + Dir(ang) * dist;
                float travel = R(0.45f, 0.7f);
                Vector2 v0 = (target - start) * Drag / (1f - Mathf.Exp(-Drag * travel));
                Color c = color;
                c.a *= edge ? R(0.52f, 0.62f) : R(0.32f, 0.4f);
                FxBit.Spawn(FxArt.Smoke(i % 3), start, c, 0.35f, R(1.5f, 1.85f), -5)
                    .Move(v0, 0f, Drag).Grow(edge ? R(1.3f, 1.55f) : R(1.4f, 1.7f)).Shape(1f, 0.6f)
                    .FadeIn(0.12f).Turn(R(-10f, 10f)).Flip(Random.value < 0.5f);
            }
            PoisonCapPuff(cap, color);
        }

        // 뿜는 순간: 갓에서 작은 연기가 위로 솟았다 흩어진다 (탑 위에 그린다) + 거품
        public static void PoisonCapPuff(Vector3 cap, Color color)
        {
            for (int i = 0; i < 4; i++)
            {
                Color c = color;
                c.a *= 0.75f;
                FxBit.Spawn(FxArt.Smoke(i % 3), cap + new Vector3(R(-0.12f, 0.12f), R(-0.05f, 0.05f), 0f), c, 0.2f, R(0.55f, 0.75f), 47)
                    .Move(new Vector2(R(-0.5f, 0.5f), R(0.5f, 0.9f)), 0.6f, 2f).Grow(R(0.45f, 0.6f)).Flip(Random.value < 0.5f);
            }
            for (int i = 0; i < 3; i++)
                FxBit.Spawn(FxSprites.Bubble, cap + new Vector3(R(-0.2f, 0.2f), R(0f, 0.15f), 0f), color, R(0.08f, 0.12f), R(0.6f, 0.9f), 48)
                    .Move(new Vector2(R(-0.4f, 0.4f), R(0.4f, 0.8f)), 0f, 1f);
        }

        // 12/15 사용자: 독 안개는 길 위에만, 촘촘하게 (풀밭·폭포·나무에 깔리면 배경을 칠한 것처럼 어색하다).
        //   MushroomTower가 사거리 원 안에 들어오는 길 위 점들을 골라 버섯에서 가까운 곳부터 차례로 부른다 → 길을 따라 번진다.
        // 길 위 한 점: 길 폭(병사들이 옆으로 벌려 걷는 ±0.4칸 포함)을 덮게 양옆 두 덩어리 + (haze면) 옅은 바닥 안개.
        //   along = 길 방향(단위), away = 시작점에서 멀어지는 쪽으로 천천히 밀린다. strength = 사거리 끝에서 조금 옅게
        public static void RoadFog(Vector2 at, Vector2 along, Vector2 away, Color color, float strength, bool haze)
        {
            Vector2 side = new Vector2(-along.y, along.x);
            for (int k = -1; k <= 1; k++)
            {
                // 양옆 + 가운데 세 덩어리 (12/15 밤: 가운데가 비어 두 줄로 보이던 것을 메운다)
                // 옆 위치·앞뒤 위치·크기를 흩어서 줄지어 늘어선 무늬가 안 보이게
                // 12/16 점검 "뭉개진 덩어리라 구름 모양이 없다": 옅은 덩어리가 너무 많이 겹쳐 연기 그림의 몽실한 테두리가 사라졌다
                //   → 가운데 덩어리는 절반만, 덩어리마다 조금 더 진하게 (테두리가 읽히게)
                if (k == 0 && Random.value < 0.5f) continue;
                float offset = k == 0 ? R(-0.08f, 0.08f) : k * R(0.14f, 0.38f);
                Vector2 p = at + side * offset + along * R(-0.1f, 0.1f);
                Color c = color;
                c.a *= R(0.55f, 0.7f) * strength * (k == 0 ? 0.85f : 1f);   // 가운데는 바닥 안개와 겹치니 조금 옅게
                Vector2 drift = side * (k == 0 ? R(-0.04f, 0.04f) : k * R(0.05f, 0.12f));
                FxBit.Spawn(FxArt.Smoke(Random.Range(0, 3)), p, c, 0.3f, R(1.4f, 1.7f), -5)
                    .Move(away * R(0.25f, 0.4f) + drift, 0f, 2.2f).Grow(R(0.62f, 0.98f)).Shape(1f, R(0.55f, 0.7f))
                    .FadeIn(0.12f).Turn(R(-10f, 10f)).Flip(Random.value < 0.5f);
            }
            if (haze)
            {
                Color c = color;
                c.a *= 0.16f * strength;
                FxBit.Spawn(FxSprites.Glow, at, c, 0.5f, R(1.5f, 1.8f), -6).Grow(R(1.1f, 1.3f)).Shape(1f, 0.6f).FadeIn(0.15f);
            }
        }

        // 버섯 밑동에서 가장 가까운 길까지 안개가 흘러나간다
        public static void FogStream(Vector2 from, Vector2 to, Color color)
        {
            const float Drag = 3f;
            int n = Mathf.Clamp(Mathf.RoundToInt(Vector2.Distance(from, to) / 0.3f), 2, 5);
            for (int i = 0; i < n; i++)
            {
                Vector2 target = Vector2.Lerp(from, to, (i + 1f) / n);
                float travel = R(0.3f, 0.45f);
                Vector2 v0 = (target - from) * Drag / (1f - Mathf.Exp(-Drag * travel));
                Color c = color;
                c.a *= 0.45f;
                FxBit.Spawn(FxArt.Smoke(i % 3), from, c, 0.25f, R(1f, 1.3f), -5)
                    .Move(v0, 0f, Drag).Grow(R(0.55f, 0.7f)).Shape(1f, 0.62f).FadeIn(0.08f).Flip(Random.value < 0.5f);
            }
        }

        // 독에 걸린 인간 발밑에 옅은 보라 안개가 감돈다
        public static void PoisonWisp(Vector3 feet, Color color)
        {
            Color c = color;
            c.a *= 0.5f;
            // 발밑 땅에 깔린다 (몸보다 아래, 정렬 -4): 다리를 덮지 않고 안개 속에 서 있는 것처럼
            FxBit.Spawn(FxArt.Smoke(), feet + new Vector3(R(-0.14f, 0.14f), R(-0.04f, 0.04f), 0f), c, 0.22f, R(0.6f, 0.8f), -4)
                .Move(new Vector2(R(-0.3f, 0.3f), R(-0.03f, 0.08f)), 0f, 1.5f).Grow(R(0.36f, 0.46f)).Shape(1f, 0.7f).FadeIn(0.1f).Flip(Random.value < 0.5f);
        }

        // 12/15 유령불이 붙은 채 쓰러질 때: 발밑에서 푸른 불길이 확 솟았다 사그라든다 (묘지 불꽃 그림)
        public static void GhostFlare(Vector3 feet, float height)
        {
            float w = Mathf.Max(0.4f, height * 1.05f);
            FxBit.Spawn(FxArt.GhostFlame, feet, Color.white, w * 0.6f, 0.6f, 49).Grow(w * 1.3f).Shape(1f, 1.6f);
            FxBit.Spawn(FxSprites.Glow, feet + Vector3.up * height * 0.4f, new Color(0.5f, 0.8f, 1f, 0.45f), w * 0.8f, 0.45f, 48).Grow(w * 1.5f);
            Embers(feet + Vector3.up * height * 0.5f, new Color(0.55f, 0.85f, 1f), 6, 0.2f);
        }
    }
}
