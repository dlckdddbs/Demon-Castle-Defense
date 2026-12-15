using System;
using UnityEngine;

namespace DemonCastle
{
    // 새 타워의 임시 효과 (그림 파일 없이 코드 도형으로). 진짜 이펙트 그림이 오면 여기만 바꾼다.
    //   Ring : 퍼지며 흐려지는 원 (포자 구름, 폭발 먼지)
    //   Line : 잠깐 보이고 사라지는 선 (번개, 거미줄, 저주 빛줄기)
    public class TowerFx : MonoBehaviour
    {
        SpriteRenderer sr;
        float time, duration;
        Vector3 fromScale, toScale;
        Color color;

        // flatY < 1 = 땅에 납작하게 깔린 충격파 (12/16 거대 골렘·거대 슬라임: order를 낮춰 유닛 밑에, 위아래로 반)
        public static void Ring(Vector3 at, float radius, Color color, float duration = 0.35f, int order = 44, float flatY = 1f)
        {
            TowerFx fx = Make("FxRing", FxSprites.Glow, at, color, order);
            fx.fromScale = new Vector3(1f, flatY, 1f) * radius * 0.8f;
            fx.toScale = new Vector3(1f, flatY, 1f) * radius * 2f;
            fx.Begin(duration);
        }

        public static void Line(Vector3 from, Vector3 to, Color color, float width = 0.06f, float duration = 0.25f)
        {
            Vector3 d = to - from;
            d.z = 0f;
            TowerFx fx = Make("FxLine", FxSprites.Square, (from + to) * 0.5f, color, 47);
            fx.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            fx.fromScale = new Vector3(d.magnitude, width, 1f);
            fx.toScale = new Vector3(d.magnitude, width * 0.3f, 1f);
            fx.Begin(duration);
        }

        // 번개 (12/15): 지그재그 4토막을 두 겹으로 (바깥 = 색, 안 = 거의 흰 심지). 끝에 작은 불똥
        static readonly Vector3[] boltPoints = new Vector3[5];
        public static void Bolt(Vector3 from, Vector3 to, Color color)
        {
            Vector3 d = to - from;
            d.z = 0f;
            Vector3 n = new Vector3(-d.y, d.x, 0f).normalized * Mathf.Min(0.2f, d.magnitude * 0.16f);
            boltPoints[0] = from;
            boltPoints[4] = to;
            for (int i = 1; i < 4; i++)
                boltPoints[i] = from + d * (i / 4f) + n * ((i % 2 == 0 ? -1f : 1f) * UnityEngine.Random.Range(0.6f, 1.2f));
            Color core = Color.Lerp(color, Color.white, 0.75f);
            for (int i = 0; i < 4; i++)
            {
                Line(boltPoints[i], boltPoints[i + 1], color, 0.11f, 0.24f);
                Line(boltPoints[i], boltPoints[i + 1], core, 0.04f, 0.2f);
            }
            Fx.Sparkles(to, color, 4, 1.2f, 0.16f);
        }

        // 꺼 둔 효과를 돌려 쓴다 (12/14 풀링, 씬이 바뀌면 사라진 것은 건너뛴다)
        static readonly System.Collections.Generic.Stack<TowerFx> idle = new System.Collections.Generic.Stack<TowerFx>();

        static TowerFx Make(string name, Sprite sprite, Vector3 at, Color color, int order)
        {
            TowerFx fx = null;
            while (fx == null && idle.Count > 0) fx = idle.Pop();
            if (fx == null)
            {
                fx = new GameObject(name).AddComponent<TowerFx>();
                fx.sr = fx.gameObject.AddComponent<SpriteRenderer>();
            }
            fx.name = name;
            fx.transform.SetPositionAndRotation(new Vector3(at.x, at.y, 0f), Quaternion.identity);
            fx.gameObject.SetActive(true);
            fx.sr.sprite = sprite;
            fx.sr.sortingOrder = order;
            fx.color = color;
            return fx;
        }

        void Begin(float d)
        {
            duration = Mathf.Max(0.05f, d);
            time = 0f;
            Apply(0f);
        }

        void Update()
        {
            time += Time.deltaTime;
            float k = time / duration;
            if (k >= 1f) { gameObject.SetActive(false); idle.Push(this); return; }
            Apply(k);
        }

        void Apply(float k)
        {
            transform.localScale = Vector3.Lerp(fromScale, toScale, 1f - (1f - k) * (1f - k));
            Color c = color;
            c.a = color.a * (1f - k);
            sr.color = c;
        }
    }

    // 새 타워의 임시 투사체.
    //   Homing : 움직이는 인간을 따라가는 직선 (마법탄). 대상이 먼저 죽으면 마지막 자리까지 가서 사라진다
    //   Arc    : 정한 땅 지점으로 포물선 (투석기 해골). 빙글빙글 돌며 날아가고, 떨어지면 onLand
    public class TowerShot : MonoBehaviour
    {
        SpriteRenderer sr;
        HumanUnit target;
        Vector3 last;
        float speed;
        Action<HumanUnit, Vector3> onHit;
        bool arc;
        Vector3 start, end;
        float time, duration, height, spin;
        // 꼬리 (12/15): 지나간 자리에 작은 빛 알갱이를 떨어뜨린다 (마법탄, 유령불)
        Sprite trailSprite;
        Color trailColor;
        float trailSize, trailEvery, trailLife, trailTimer;
        bool faceForward;   // 12/16 마법탄 그림(공이 오른쪽): 나는 방향을 본다
        bool tailBack;   // 12/15 불꽃 그림(기준점 = 아래 끝): 나는 방향 반대로 꼬리가 눕는다 (유령불)

        public TowerShot TailBack() { tailBack = true; return this; }
        public TowerShot FaceForward()
        {
            faceForward = true;
            if (target != null)   // 첫 프레임부터 과녁 쪽을 보게
            {
                Vector3 d = target.AimPoint - transform.position;
                if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            return this;
        }

        public TowerShot Trail(Sprite sprite, Color color, float size, float every = 0.03f, float life = 0.22f)
        {
            trailSprite = sprite;
            trailColor = color;
            trailSize = size;
            trailEvery = Mathf.Max(0.01f, every);
            trailLife = life;
            trailTimer = 0f;
            return this;
        }

        void DropTrail()
        {
            if (trailSprite == null) return;
            trailTimer -= Time.deltaTime;
            if (trailTimer > 0f) return;
            trailTimer = trailEvery;
            FxBit.Spawn(trailSprite, transform.position, trailColor, trailSize, trailLife, 46).Grow(trailSize * 0.2f);
        }

        public static TowerShot Homing(Vector3 from, HumanUnit target, Sprite sprite, Color color, float size, float speed, Action<HumanUnit, Vector3> onHit)
        {
            TowerShot s = Make(from, sprite, color, size);
            s.target = target;
            s.last = target.AimPoint;
            s.speed = speed;
            s.onHit = onHit;
            return s;
        }

        public static TowerShot Arc(Vector3 from, Vector3 to, Sprite sprite, Color color, float size, float duration, float height, Action<HumanUnit, Vector3> onLand)
        {
            TowerShot s = Make(from, sprite, color, size);
            s.arc = true;
            s.start = new Vector3(from.x, from.y, 0f);
            s.end = new Vector3(to.x, to.y, 0f);
            s.duration = Mathf.Max(0.1f, duration);
            s.height = height;
            s.spin = UnityEngine.Random.Range(-720f, -480f);
            s.onHit = onLand;
            return s;
        }

        static readonly System.Collections.Generic.Stack<TowerShot> idle = new System.Collections.Generic.Stack<TowerShot>();

        static TowerShot Make(Vector3 from, Sprite sprite, Color color, float size)
        {
            TowerShot s = null;
            while (s == null && idle.Count > 0) s = idle.Pop();
            if (s == null)
            {
                s = new GameObject("TowerShot").AddComponent<TowerShot>();
                s.sr = s.gameObject.AddComponent<SpriteRenderer>();
            }
            s.transform.SetPositionAndRotation(new Vector3(from.x, from.y, 0f), Quaternion.identity);
            s.transform.localScale = Vector3.one * size;
            s.target = null;
            s.arc = false;
            s.time = 0f;
            s.onHit = null;
            s.trailSprite = null;
            s.tailBack = false;
            s.faceForward = false;
            s.gameObject.SetActive(true);
            s.sr.sprite = sprite;
            s.sr.color = color;
            s.sr.sortingOrder = 47;
            return s;
        }

        void Update()
        {
            if (StageManager.Instance == null || StageManager.Instance.IsOver) { Done(); return; }
            DropTrail();
            if (arc)
            {
                time += Time.deltaTime;
                float k = Mathf.Clamp01(time / duration);
                Vector3 p = Vector3.Lerp(start, end, k) + Vector3.up * (4f * height * k * (1f - k));
                transform.position = p;
                transform.Rotate(0f, 0f, spin * Time.deltaTime);
                if (k >= 1f)
                {
                    onHit?.Invoke(null, end);
                    Done();
                }
                return;
            }
            bool alive = target != null && target.IsAlive;
            if (alive) last = target.AimPoint;
            Vector3 to = last - transform.position;
            to.z = 0f;
            float step = speed * Time.deltaTime;
            if (to.magnitude <= step)
            {
                if (alive) onHit?.Invoke(target, last);
                Done();
                return;
            }
            Vector3 dir = to.normalized;
            transform.position += dir * step;
            // 그림 위쪽(불꽃 끝)이 나는 방향 반대를 보게: 위(0,1)를 각도 a만큼 돌리면 (-sin a, cos a) = -dir
            if (tailBack) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg);
            if (faceForward) transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        }

        void Done()
        {
            onHit = null;
            target = null;
            gameObject.SetActive(false);
            idle.Push(this);
        }
    }
}
