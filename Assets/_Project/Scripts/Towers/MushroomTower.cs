using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 독버섯 (기획서 v2.3 1.2, 12/15 사용자: 2초, 3칸): 2초마다 반경 3칸에 독 안개. 독 초당 3, 4초, 방어 무시. 독이 걸린 동안 받는 피해 +15%.
    //   진화 A 맹독: 독 피해 2배, 6초
    //   진화 B 약화 포자: 받는 피해 +30%, 범위 +0.5
    //   개조 C 독칼 포자: 독 걸린 인간 방어 -2
    // 사거리 안에 인간이 있을 때만 뿜는다.
    // 그림 (12/15): 제미나이 독버섯 한 장에서 큰 갓만 떼어 낸 두 장 (cut_tower → split_jelly + 갓 자리 비우기)
    //   몸(돌 받침 + 작은 버섯 + 기둥) 위에 갓(cap, 기준점 = 갓 아래 가운데)을 겹친다.
    //   뿜을 때 갓이 눌렸다가(옆으로 퍼지고 납작) 위로 튀어 오르며 포자를 뿜고 출렁이며 돌아온다. 가만히 있을 땐 아주 천천히 숨 쉰다.
    //   그림이 없으면 예전 임시 도형 (자주 갓 + 흰 점 + 기둥).
    public class MushroomTower : TowerBase
    {
        // 12/16 점검 "보라가 버섯 갓의 자홍색과 안 맞는다" → 갓과 같은 자홍 보라
        public static readonly Color SporeColor = new Color(0.9f, 0.42f, 0.85f, 0.45f);
        static readonly Color FogColor = new Color(0.78f, 0.26f, 0.74f, 1f);   // 12/16: 파란 보라(0.58, 0.25, 0.92) → 자홍 보라.   // 독 안개 (풀밭 초록과 섞여도 보라로 읽히게 진하게) (투명도는 Fx.PoisonFog에서)

        public Transform cap;   // 뿜을 때 움찔하는 갓

        public float PoisonDps => Data.poisonDps * (Evolution?.poisonMultiplier ?? 1f) * ResearchRules.Factor(this);   // 장비 연구 +5%/단계
        public float PoisonDuration => Data.poisonDuration + (Evolution?.poisonDurationBonus ?? 0f);
        public float Vulnerable => Data.damageTakenBonus + (Evolution?.vulnerableBonus ?? 0f);
        public int ArmorShred => Evolution?.armorShred ?? 0;

        float cooldown;
        Vector3 capScale;

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            cooldown = 0.5f;
            if (cap != null) capScale = cap.localScale;
        }

        bool squashing;

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            // 가만히 있을 때: 갓이 아주 조금 부풀었다 가라앉는다 (2.6초에 한 번)
            if (cap != null && !squashing)
            {
                float b = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f + transform.position.x);
                cap.localScale = Vector3.Scale(capScale, new Vector3(1f + 0.015f * b, 1f + 0.03f * b, 1f));
            }
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            if (FindHuman(transform.position, Range) == null) return;
            cooldown = AttackInterval;
            if (cap != null) StartCoroutine(Squash());
            else Puff();
        }

        void Puff()
        {
            float range = Range;
            // 12/15 독 안개 (사용자: 길 위에만, 촘촘하게): 갓에서 퐁 솟고, 밑동에서 가장 가까운 길로 흘러가 사거리 안의 길을 따라 번진다.
            //   판정은 그대로 사거리 원. 인간은 길로만 다니므로 '원 안의 길'이 곧 독이 걸리는 곳이다
            Vector3 top = cap != null ? cap.position + Vector3.up * 0.25f : transform.position + Vector3.up * 0.9f;
            Fx.PoisonCapPuff(top, FogColor);
            if (!gameObject.activeInHierarchy || !StartRoadFog(range)) Fx.PoisonFog(top, transform.position, range, FogColor);
            foreach (HumanUnit h in HumansAround(transform.position, range).ToArray())
            {
                // 시너지(썩은 점액): 둔화된 인간은 독 +50%
                h.ApplyStatus(StatusKind.Poison, PoisonDps * Buffs.PoisonVs(h), PoisonDuration);
                h.ApplyStatus(StatusKind.Vulnerable, Vulnerable, PoisonDuration);
                if (ArmorShred > 0) h.ApplyStatus(StatusKind.Shred, ArmorShred, PoisonDuration);
            }
        }

        // ---------- 길 위 독 안개 ----------
        const float FogSpacing = 0.18f;   // 길을 따라 이 간격마다 연기 세 덩어리 (양옆 + 가운데). 12/15 밤 사용자: 사거리를 줄인 뒤 더 촘촘히 (0.28에서)
        const float FogSpread = 0.45f;    // 가장 가까운 길 점에서 사거리 끝까지 번지는 시간

        struct FogSpot { public Vector2 pos, along; public float dist; }

        // 사거리 원 안에 들어오는 길 위 점을 모은다 (길이 둘이면 둘 다, 겹치는 점은 하나로). 없으면 false
        bool StartRoadFog(float range)
        {
            if (Stage == null || Stage.Map == null) return false;
            Vector2 c = transform.position;
            float r2 = range * range;
            var spots = new List<FogSpot>();
            foreach (PathRoute route in Stage.Map.routes)
            {
                if (route == null || route.Count < 2) continue;
                for (int i = 0; i < route.Count - 1; i++)
                {
                    Vector2 a = route.GetPoint(i), b = route.GetPoint(i + 1);
                    float len = Vector2.Distance(a, b);
                    if (len < 1e-4f) continue;
                    Vector2 dir = (b - a) / len;
                    for (float s = 0f; s < len; s += FogSpacing)
                    {
                        Vector2 p = a + dir * s;
                        if ((p - c).sqrMagnitude > r2) continue;
                        bool near = false;
                        foreach (FogSpot o in spots)
                            if ((o.pos - p).sqrMagnitude < FogSpacing * FogSpacing * 0.5f) { near = true; break; }
                        if (!near) spots.Add(new FogSpot { pos = p, along = dir });
                    }
                }
            }
            if (spots.Count == 0) return false;
            // 버섯에서 가장 가까운 길 점에서 시작해, 거기서 먼 순서로 번진다
            Vector2 start = spots[0].pos;
            foreach (FogSpot o in spots) if ((o.pos - c).sqrMagnitude < (start - c).sqrMagnitude) start = o.pos;
            for (int i = 0; i < spots.Count; i++) { FogSpot o = spots[i]; o.dist = Vector2.Distance(o.pos, start); spots[i] = o; }
            spots.Sort((x, y) => x.dist.CompareTo(y.dist));
            Fx.FogStream(c, start, FogColor);
            StartCoroutine(RoadFog(spots, start, range));
            return true;
        }

        IEnumerator RoadFog(List<FogSpot> spots, Vector2 start, float range)
        {
            Vector2 c = transform.position;
            float far = Mathf.Max(0.3f, spots[spots.Count - 1].dist);
            int next = 0;
            for (float t = 0f; next < spots.Count; t += Time.deltaTime)
            {
                float reach = 0.15f + far * Mathf.Clamp01(t / FogSpread);
                while (next < spots.Count && spots[next].dist <= reach)
                {
                    FogSpot o = spots[next];
                    Vector2 away = o.pos - start;
                    away = away.sqrMagnitude > 1e-4f ? (Vector2.Dot(away, o.along) >= 0f ? o.along : -o.along) : Vector2.zero;
                    // 사거리 끝 0.4칸은 조금 옅게 → 안개가 뚝 끊기지 않고 끝에서 흐려진다
                    float edge = Mathf.Clamp01((range - Vector2.Distance(o.pos, c)) / 0.4f);
                    Fx.RoadFog(o.pos, o.along, away, FogColor, Mathf.Lerp(0.55f, 1f, edge), next % 3 == 0);   // 바닥 안개는 세 점마다 (간격이 줄어도 예전과 비슷한 밀도)
                    next++;
                }
                yield return null;
            }
        }

        // 눌림(0.16초) → 튀어 오르며 뿜기 → 출렁이며 돌아옴 (0.34초). 갓 아래 가운데가 기준점이라 기둥에서 떨어지지 않는다
        IEnumerator Squash()
        {
            squashing = true;
            const float Press = 0.16f, Release = 0.34f;
            for (float t = 0f; t < Press; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / Press);
                cap.localScale = Vector3.Scale(capScale, new Vector3(1f + 0.1f * k, 1f - 0.16f * k, 1f));
                yield return null;
            }
            Puff();
            for (float t = 0f; t < Release; t += Time.deltaTime)
            {
                float u = t / Release;
                // 납작(-0.16) → 길쭉(+0.12) → 조금 납작 → 원래: 줄어드는 진동
                float y = -0.16f * Mathf.Cos(u * Mathf.PI * 2.2f) * (1f - u);
                float x = -0.6f * y;
                cap.localScale = Vector3.Scale(capScale, new Vector3(1f + x, 1f + y, 1f));
                yield return null;
            }
            cap.localScale = capScale;
            squashing = false;
        }

        void OnDisable() { squashing = false; if (cap != null && capScale != Vector3.zero) cap.localScale = capScale; }
    }
}
