using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DemonCastle
{
    // 제물 효과 (12/16). 바친 타워는 곧바로 지워지고, 효과는 여기 있는 따로 된 오브젝트가 맡는다.
    // 모두 웨이브가 끝나면 (기획서 3장) 흐려지며 사라진다 (WaveScope).

    // 거대 골렘: 제단 자리에서 "제물 소환" 그림(제단이 무너지고 거대 골렘이 솟음)을 보여 준 뒤,
    // 거대 골렘이 길 위 방어 지점까지 걸어가 막고, 두 주먹으로 땅을 내려찍어 주변 인간 모두를 때린다.
    // 거대 골렘의 주인(수치 제공) 노릇도 한다. 거대 골렘이 쓰러지거나 웨이브가 끝나면 사라진다 (다시 부르지 않는다).
    public class GolemSacrifice : MonoBehaviour, IBlockerOwner, IWaveScoped
    {
        SpriteAnimator anim;
        SpriteRenderer shadow;
        BuildSlot slot;
        BlockerStats stats;
        GolemUnit giantPrefab, giant;
        Vector2 rally, giantOffset;
        float grow;
        bool rising, ended;

        const float GiantWalkSpeed = 0.45f;   // 칸/초
        const float ShadowAlpha = 0.5f;

        public GolemUnit Giant => giant;
        public bool Rising => rising;

        public static GolemSacrifice Begin(GolemAltarTower altar, BlockerStats stats)
        {
            var go = new GameObject("GolemSacrifice");
            go.transform.position = altar.transform.position + (Vector3)altar.riseOffset;
            go.AddComponent<SortingGroup>();   // 인간과 앞뒤 순서를 한 덩어리로 (제단 타워와 같게)
            var s = go.AddComponent<GolemSacrifice>();
            s.slot = altar.Slot;
            if (s.slot != null) s.slot.Reserve();   // 솟는 동안 이 자리에 짓지 못하게
            s.stats = stats;
            s.giantPrefab = altar.giantPrefab;
            s.rally = altar.RallyPoint;
            s.giantOffset = altar.giantOffset;
            s.grow = altar.riseGrow;

            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.AddComponent<SpriteRenderer>().sortingOrder = 1;
            s.anim = body.AddComponent<SpriteAnimator>();
            s.shadow = FxSprites.AddShadow(go.transform, new Vector2(1.65f, 0.66f), ShadowAlpha);
            s.shadow.transform.localPosition = new Vector3(0.2f, 0.22f, 0f);
            s.anim.Finished += s.OnRiseFinished;
            s.rising = true;
            s.anim.Play(altar.riseAnim, true);
            WaveScope.Add(s);
            return s;
        }

        void Update()
        {
            if (!rising || anim.Current == null) return;
            // 빛이 터지고 골렘이 솟는 동안(9~25번 칸 = 8~24번 프레임) 조금 키운다: 끝 그림의 거대 골렘(1.4배) → 걷기·공격 그림(1.6배)
            int n = anim.Current.frames.Length;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, Mathf.Min(24f, n - 1), anim.FrameIndex));
            anim.transform.localScale = Vector3.one * Mathf.Lerp(1f, grow, k);
            // 제단 그림자 → 거대 골렘 그림자로 바뀔 때까지 옅게
            if (shadow) shadow.color = new Color(0f, 0f, 0f, ShadowAlpha * (1f - 0.4f * k));
        }

        void OnRiseFinished(SpriteAnimData clip)
        {
            if (!rising) return;
            rising = false;
            FreeSlot();
            if (shadow) Destroy(shadow.gameObject);
            StageManager stage = StageManager.Instance;
            if (giantPrefab == null || stage == null || stage.IsOver) { Destroy(gameObject); return; }
            Vector3 at = transform.position + (Vector3)(giantOffset * grow);
            giant = Instantiate(giantPrefab, at, Quaternion.identity);
            giant.Init(this, false);
            giant.WalkTo(rally, GiantWalkSpeed);
            Destroy(anim.gameObject);
        }

        // 솟는 동안 잡아 두었던 자리를 비운다 (빈 자리 표시가 다시 켜지고 지을 수 있다)
        void FreeSlot()
        {
            if (slot != null && slot.Reserved) slot.SetTower(null);
            slot = null;
        }

        public BlockerStats GetBlockerStats(GolemUnit unit) => stats;

        public void OnBlockerGone(GolemUnit unit, bool waveEnded)
        {
            if (unit != giant) return;
            giant = null;
            Destroy(gameObject);
        }

        public void EndWithWave()
        {
            if (ended) return;
            ended = true;
            if (!rising) return;   // 거대 골렘은 스스로 사라진다 (GolemUnit.EndWithWave → OnBlockerGone)
            rising = false;
            FreeSlot();
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            SpriteRenderer r = anim.Renderer;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.3f;
                r.color = new Color(1f, 1f, 1f, k);
                if (shadow) shadow.color = new Color(0f, 0f, 0f, ShadowAlpha * k);
                yield return null;
            }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            WaveScope.Remove(this);
            FreeSlot();
        }
    }

    // 거대 슬라임: 둥지가 터지며 거대 슬라임이 나와 몸을 웅크렸다가, 사거리 안 가장 큰 인간 무리로 크게 뛰어들어
    // 떨어진 자리에서 터진다 (반경 안 모두 피해 + 둔화). 터진 자리에는 잠깐 끈끈한 점액이 남아 지나가는 인간을 느리게 한다.
    public class GiantSlimeLeap : MonoBehaviour, IWaveScoped
    {
        public struct Stats
        {
            public int damage;
            public float radius, slow, slowTime;
            public float poolTime, poolSlow;
            public float poisonDps, poisonTime;   // 산성 슬라임(진화 B)이면 독도
            public float range;                   // 떨어질 자리를 다시 고를 때 둥지에서 이 거리 안
            public Vector2 nest;
        }

        SpriteAnimator anim;
        SpriteRenderer shadow;
        Stats stats;
        SpriteAnimData squash, fly, land, burst;
        Vector2 from, to;
        float flyTimer;
        bool flying, exploded, ended;

        const float FlyTime = 0.75f;      // 뛰어드는 시간 (초)
        const float FlyHeight = 1.8f;     // 포물선 꼭대기 (칸)
        const float BodyScale = 1.2f;     // 작은 슬라임 프리팹과 같은 배율 (그림은 이미 2.6배로 잘려 있음)
        static readonly Vector2 ShadowSize = new Vector2(1.3f, 0.4f);
        static readonly Color SplashColor = new Color(0.36f, 0.62f, 0.22f);   // 게임 슬라임 초록 (둥지 몸 색)

        public static GiantSlimeLeap Begin(SlimeNestTower nest, Vector2 target, Stats stats)
        {
            var go = new GameObject("GiantSlime");
            go.transform.position = nest.transform.position + new Vector3(0f, -0.15f, 0f);
            var s = go.AddComponent<GiantSlimeLeap>();
            s.stats = stats;
            s.to = target;
            s.squash = nest.giantSquash; s.fly = nest.giantFly; s.land = nest.giantLand; s.burst = nest.giantBurst;
            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.transform.localScale = Vector3.one * BodyScale;
            var sr = body.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 2;
            sr.flipX = target.x < go.transform.position.x;   // 그림은 오른쪽을 보고 있음
            s.anim = body.AddComponent<SpriteAnimator>();
            s.anim.EventFrame += s.OnEvent;
            s.anim.Finished += s.OnFinished;
            s.shadow = FxSprites.AddShadow(go.transform, ShadowSize, 0.35f);
            // 둥지가 터진다: 점액 방울 + 흙먼지
            Fx.Splash(go.transform.position, SplashColor, 14, 2.6f);
            Fx.Dust(go.transform.position, 0.8f, Fx.Dirt, 8, 0.5f);
            s.anim.Play(s.squash, true);
            WaveScope.Add(s);
            return s;
        }

        void OnFinished(SpriteAnimData clip)
        {
            if (clip == squash) StartFly();
            else if (clip == land) anim.Play(burst, true);
            else if (clip == burst) Destroy(gameObject);
        }

        void StartFly()
        {
            // 웅크리는 사이 인간이 움직였으니 떨어질 자리를 다시 고른다 (사거리 안에 아무도 없으면 처음 자리)
            if (SlimeNestTower.FindCluster(stats.nest, stats.range, stats.radius, out Vector2 again)) to = again;
            from = transform.position;
            flyTimer = 0f;
            flying = true;
            anim.Renderer.flipX = to.x < from.x;
            anim.Renderer.sortingOrder = 40;   // 날아가는 동안은 인간·탑 위에
            anim.Play(fly, true);
        }

        void Update()
        {
            if (!flying) return;
            flyTimer += Time.deltaTime;
            float k = Mathf.Clamp01(flyTimer / FlyTime);
            transform.position = Vector2.Lerp(from, to, k);
            float lift = 4f * k * (1f - k);
            anim.transform.localPosition = new Vector3(0f, FlyHeight * lift, 0f);
            if (shadow)
            {
                shadow.transform.localScale = new Vector3(ShadowSize.x, ShadowSize.y * 2f, 1f) * (1f - 0.5f * lift);
                shadow.color = new Color(0f, 0f, 0f, 0.35f * (1f - 0.5f * lift));
            }
            if (k < 1f) return;
            flying = false;
            anim.transform.localPosition = Vector3.zero;
            anim.Renderer.sortingOrder = 2;
            if (shadow) shadow.enabled = false;
            Fx.Dust(transform.position, stats.radius * 0.6f, Fx.Dirt, 10, 0.5f);
            if (land != null) anim.Play(land, true); else anim.Play(burst, true);
        }

        void OnEvent(SpriteAnimData clip)
        {
            if (clip == burst) Explode();
        }

        void Explode()
        {
            if (exploded || ended) return;
            exploded = true;
            StageManager stage = StageManager.Instance;
            if (stage == null || stage.IsOver) return;
            Vector2 center = transform.position;
            Fx.Splash(center, SplashColor, 18, 3.4f);
            TowerFx.Ring(center, stats.radius, new Color(0.55f, 0.85f, 0.35f, 0.7f), 0.45f, -3, 0.5f);   // 땅에 납작하게, 인간 밑에
            float r = stats.radius + 0.12f;
            foreach (HumanUnit h in new List<HumanUnit>(stage.Humans))
            {
                if (h == null || !h.IsAlive) continue;
                if (((Vector2)h.transform.position - center).sqrMagnitude > r * r) continue;
                h.ApplyStatus(StatusKind.Slow, stats.slow, stats.slowTime);
                if (stats.poisonDps > 0f) h.ApplyStatus(StatusKind.Poison, stats.poisonDps, stats.poisonTime);
                h.TakeDamage(stats.damage);
            }
            if (stats.poolTime > 0f) SlimePool.Spawn(center, stats.radius * 0.8f, stats.poolSlow, stats.poolTime);
        }

        public void EndWithWave()
        {
            if (ended) return;
            ended = true;
            flying = false;
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            SpriteRenderer sr = anim.Renderer;
            Color c = sr.color;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.3f;
                sr.color = new Color(c.r, c.g, c.b, c.a * k);
                if (shadow) shadow.color = new Color(0f, 0f, 0f, 0.35f * k);
                yield return null;
            }
            Destroy(gameObject);
        }

        void OnDestroy() => WaveScope.Remove(this);
    }

    // 거대 슬라임이 터진 자리에 남는 끈끈한 점액: poolTime초 동안 안에 있는 인간을 느리게 한다 (마지막 0.5초에 옅어짐)
    public class SlimePool : MonoBehaviour, IWaveScoped
    {
        SpriteRenderer sr;
        float radius, slow, life, age, tick;
        bool ended;
        // 12/16 점검 "점액 웅덩이가 옅다": 0.5 투명 연두 → 진한 점액 초록 + 가운데 더 짙은 점액 (같은 둥근 빛 그림을 작게 겹침)
        static readonly Color PoolColor = new Color(0.3f, 0.66f, 0.12f, 0.82f);
        static readonly Color CoreColor = new Color(0.2f, 0.48f, 0.06f, 0.6f);
        SpriteRenderer core;

        public static SlimePool Spawn(Vector2 at, float radius, float slow, float life)
        {
            var go = new GameObject("SlimePool");
            go.transform.position = at;
            go.transform.localScale = new Vector3(radius * 2f, radius, 1f);   // 땅은 위에서 비스듬히 보여 위아래로 반
            var p = go.AddComponent<SlimePool>();
            p.sr = go.AddComponent<SpriteRenderer>();
            p.sr.sprite = FxSprites.Glow;
            p.sr.color = PoolColor;
            p.sr.sortingOrder = -5;   // 길 위, 인간 아래
            var coreGo = new GameObject("Core");
            coreGo.transform.SetParent(go.transform, false);
            coreGo.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
            p.core = coreGo.AddComponent<SpriteRenderer>();
            p.core.sprite = FxSprites.Glow;
            p.core.color = CoreColor;
            p.core.sortingOrder = -4;
            p.radius = radius;
            p.slow = slow;
            p.life = life;
            WaveScope.Add(p);
            return p;
        }

        void Update()
        {
            StageManager stage = StageManager.Instance;
            if (stage == null || ended) return;
            age += Time.deltaTime;
            float fade = Mathf.Clamp01((life - age) / 0.5f);
            float shown = fade * Mathf.Clamp01(age / 0.2f);
            sr.color = new Color(PoolColor.r, PoolColor.g, PoolColor.b, PoolColor.a * shown);
            if (core != null) core.color = new Color(CoreColor.r, CoreColor.g, CoreColor.b, CoreColor.a * shown);
            if (age >= life) { Destroy(gameObject); return; }
            tick -= Time.deltaTime;
            if (tick > 0f || stage.IsOver) return;
            tick = 0.25f;
            Vector2 c = transform.position;
            foreach (HumanUnit h in stage.Humans)
            {
                if (h == null || !h.IsAlive) continue;
                Vector2 d = (Vector2)h.transform.position - c;
                d.y *= 2f;   // 납작한 타원 안
                if (d.sqrMagnitude <= radius * radius) h.ApplyStatus(StatusKind.Slow, slow, 0.5f);
            }
        }

        public void EndWithWave()
        {
            if (ended) return;
            ended = true;
            StartCoroutine(FadeOut());
        }

        IEnumerator FadeOut()
        {
            Color c = sr.color;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                sr.color = new Color(c.r, c.g, c.b, c.a * (1f - t / 0.3f));
                if (core != null) core.color = new Color(CoreColor.r, CoreColor.g, CoreColor.b, CoreColor.a * (1f - t / 0.3f));
                yield return null;
            }
            Destroy(gameObject);
        }

        void OnDestroy() => WaveScope.Remove(this);
    }
}
