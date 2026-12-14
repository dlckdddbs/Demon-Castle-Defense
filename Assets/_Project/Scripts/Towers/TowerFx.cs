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

        public static void Ring(Vector3 at, float radius, Color color, float duration = 0.35f, int order = 44)
        {
            TowerFx fx = Make("FxRing", FxSprites.Glow, at, color, order);
            fx.fromScale = Vector3.one * radius * 0.8f;
            fx.toScale = Vector3.one * radius * 2f;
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

        // 번개: 꺾인 선 3토막
        public static void Bolt(Vector3 from, Vector3 to, Color color)
        {
            Vector3 d = to - from;
            Vector3 n = new Vector3(-d.y, d.x, 0f).normalized * Mathf.Min(0.18f, d.magnitude * 0.15f);
            Vector3 a = from + d * 0.33f + n, b = from + d * 0.66f - n;
            Line(from, a, color, 0.07f, 0.2f);
            Line(a, b, color, 0.07f, 0.2f);
            Line(b, to, color, 0.07f, 0.2f);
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
            s.gameObject.SetActive(true);
            s.sr.sprite = sprite;
            s.sr.color = color;
            s.sr.sortingOrder = 47;
            return s;
        }

        void Update()
        {
            if (StageManager.Instance == null || StageManager.Instance.IsOver) { Done(); return; }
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
            transform.position += to.normalized * step;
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
