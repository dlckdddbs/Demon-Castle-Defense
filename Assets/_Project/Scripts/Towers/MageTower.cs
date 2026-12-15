using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 마법사 (기획서 v2.3 1.2): 2초마다 마법탄 1발. 방어 무시, 정예에게 +50%. 한 명 강타 담당.
    //   진화 A 집중 마력: 같은 인간을 계속 때리면 피해 +20%씩 (최대 +80%)
    //   진화 B 연쇄 번개: 맞은 인간 옆으로 2명에게 더 튕긴다, 튕길 때마다 -40%
    //   개조 C 마력 화살: 사거리 +1, 맨 뒤 인간 먼저
    // 그림 (12/14 새 화풍): 뿔 달린 돌탑 위에 임프 마법사 한 명 (caster, 그림 한 장, 오른쪽을 봄).
    //   움직이는 그림(Ether)이 나오기 전까지 코드로 움직인다: 대기 = 숨쉬기 + 구슬 빛이 은은하게 깜빡임,
    //   쏠 때 = 대상 쪽으로 돌아서 몸을 쭉 펴고 구슬 빛이 번쩍이며 마법탄이 구슬에서 나간다.
    //   caster가 없으면 예전 임시 도형 (orb만 번쩍).
    public class MageTower : TowerBase
    {
        public static readonly Color BoltColor = new Color(0.78f, 0.58f, 1f);
        const float ChainRange = 1.6f;   // 연쇄 번개가 튕겨 가는 거리 (칸)

        public Transform orb;                                 // 쏠 때 번쩍이는 구슬 (임시 그림)
        public Vector2 muzzleOffset = new Vector2(0f, 0.78f); // 마법탄이 나가는 곳 (caster가 없을 때)
        public SpriteRenderer caster;                         // 탑 위 마법사 (그림은 오른쪽을 봄, 기준점 = 발)
        public Vector2 casterOrb = new Vector2(0.15f, 0.32f); // 마법사 발 기준 지팡이 구슬 (오른쪽을 볼 때, 칸)

        static readonly Color OrbGlowColor = new Color(1f, 0.42f, 0.9f);
        const float OrbGlowSize = 0.2f;     // 구슬 빛 크기 (칸)
        const float OrbGlowAlpha = 0.45f;
        const float BreathTime = 1.6f;      // 숨쉬기 한 번 (초)
        const float CastTime = 0.3f;        // 쏠 때 몸을 펴고 빛이 번쩍이는 시간

        float cooldown;
        HumanUnit focusTarget;
        int focusStacks;
        Vector3 orbScale;
        Vector3 casterScale, casterHome;
        SpriteRenderer orbGlow;
        float breath, castTimer;

        public bool Casting => castTimer > 0f;   // 플레이 테스트 사진용

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            cooldown = 0.4f;
            if (orb != null) orbScale = orb.localScale;
            if (caster != null)
            {
                casterScale = caster.transform.localScale;
                casterHome = caster.transform.localPosition;
                breath = Random.value * BreathTime;
                var glow = new GameObject("OrbGlow");
                glow.transform.SetParent(caster.transform, false);
                orbGlow = glow.AddComponent<SpriteRenderer>();
                orbGlow.sprite = FxSprites.Glow;
                orbGlow.sortingOrder = caster.sortingOrder + 1;
                glow.transform.localScale = Vector3.one * OrbGlowSize;
                PlaceOrb();
            }
        }

        // 구슬 빛은 마법사의 자식이라 flipX를 따라가지 않는다 → 바라보는 쪽에 맞춰 옮긴다
        void PlaceOrb()
        {
            if (orbGlow == null) return;
            orbGlow.transform.localPosition = new Vector3(caster.flipX ? -casterOrb.x : casterOrb.x, casterOrb.y, 0f);
        }

        void AnimateCaster()
        {
            breath += Time.deltaTime;
            float s = Mathf.Sin(breath / BreathTime * Mathf.PI * 2f);
            float k = castTimer / CastTime;                       // 1 → 0
            castTimer = Mathf.Max(0f, castTimer - Time.deltaTime);
            float stretch = 0.1f * Mathf.Sin(k * Mathf.PI);       // 쏠 때 몸을 위로 쭉 폈다가 돌아온다 (발은 그대로)
            // 12/16 점검 "쏘는 동작이 없다": 쏘는 순간 지팡이를 내밀며 앞으로 살짝 나갔다가(0.06칸) 뒤로 튕겨 돌아온다
            float lunge = k > 0.6f ? (1f - k) / 0.4f : k / 0.6f;   // 0 → 1 (빠르게) → 0 (천천히)
            float facing = caster.flipX ? -1f : 1f;
            caster.transform.localPosition = casterHome + new Vector3(facing * 0.06f * lunge * (castTimer > 0f ? 1f : 0f), 0f, 0f);
            caster.transform.localScale = new Vector3(casterScale.x * (1f - 0.012f * s - 0.5f * stretch),
                                                      casterScale.y * (1f + 0.02f * s + stretch), casterScale.z);
            if (orbGlow == null) return;
            float flash = k * k;
            orbGlow.transform.localScale = Vector3.one * OrbGlowSize * (1f + 0.12f * s + 1.3f * flash);
            orbGlow.color = new Color(OrbGlowColor.r, OrbGlowColor.g, OrbGlowColor.b, OrbGlowAlpha + 0.1f * s + 0.45f * flash);
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            if (caster != null) AnimateCaster();
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            HumanUnit target = FindHuman(transform.position, Range, Evolution?.targetLast ?? false);
            if (target == null) return;
            cooldown = AttackInterval;
            Vector2 muzzle = (Vector2)transform.position + muzzleOffset;
            if (caster != null)
            {
                caster.flipX = target.transform.position.x < caster.transform.position.x;   // 그림은 오른쪽을 보고 있음
                PlaceOrb();
                castTimer = CastTime;
                muzzle = orbGlow != null ? (Vector2)orbGlow.transform.position : (Vector2)caster.transform.position + casterOrb;
            }
            // 12/16 사용자 그림 마법탄 (보라 공 + 꼬리 불꽃, 나는 방향을 본다): 공 지름 = 0.7 x 0.52 = 0.36칸. 그림이 없으면 예전 빛 공
            if (FxArt.HasMageBolt) TowerShot.Homing(muzzle, target, FxArt.MageBolt, Color.white, 0.7f, 9f, OnBoltHit).FaceForward().Trail(FxSprites.Orb, BoltColor, 0.16f, 0.04f, 0.18f);
            else TowerShot.Homing(muzzle, target, FxSprites.Orb, BoltColor, 0.42f, 9f, OnBoltHit).Trail(FxSprites.Orb, BoltColor, 0.26f);
            if (orb != null) StartCoroutine(Flash());
        }

        void OnBoltHit(HumanUnit h, Vector3 at)
        {
            if (h == null || !h.IsAlive) return;
            float damage = Damage;
            // 집중 마력: 같은 대상을 연달아 맞히면 쌓인다
            float step = Evolution?.focusStep ?? 0f;
            if (step > 0f)
            {
                if (h == focusTarget) focusStacks++;
                else { focusTarget = h; focusStacks = 0; }
                damage *= 1f + Mathf.Min(focusStacks * step, Evolution.focusMax);
            }
            HumanUnit current = h;
            Hit(h, damage);
            // 연쇄 번개: 가까운 다른 인간에게 튕긴다
            int chains = Evolution?.chainCount ?? 0;
            if (chains <= 0) return;
            var struck = new List<HumanUnit> { h };
            for (int i = 0; i < chains; i++)
            {
                damage *= 1f - Evolution.chainFalloff;
                HumanUnit next = Nearest(current.transform.position, struck);
                if (next == null) break;
                TowerFx.Bolt(current.AimPoint, next.AimPoint, BoltColor);
                struck.Add(next);
                Hit(next, damage);
                current = next;
            }
        }

        HumanUnit Nearest(Vector2 from, List<HumanUnit> skip)
        {
            HumanUnit best = null;
            float bestSqr = ChainRange * ChainRange;
            foreach (HumanUnit h in Stage.Humans)
            {
                if (h == null || !h.IsAlive || skip.Contains(h)) continue;
                float sqr = ((Vector2)h.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; best = h; }
            }
            return best;
        }

        // 정예 +50%, 시너지(고치 사냥: 고치에 싸인 인간 x2)
        void Hit(HumanUnit h, float damage)
        {
            if (h == null || !h.IsAlive) return;
            if (h.IsElite) damage *= 1f + Data.eliteBonus;
            damage *= Buffs.MageVs(h);
            HitSpark.Spawn(h.AimPoint, BoltColor, 0.62f);   // 12/16: 새 마법탄이 커서 맞는 빛도 키움 (0.45 → 0.62)
            Fx.Sparkles(h.AimPoint, Color.Lerp(BoltColor, Color.white, 0.35f), 7, 2.2f, 0.22f);   // 12/15: 원판은 몸을 가려서 반짝이만
            h.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(damage)), IgnoreArmor);
        }

        IEnumerator Flash()
        {
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float k = 1f - t / 0.25f;
                orb.localScale = orbScale * (1f + 0.45f * k);
                yield return null;
            }
            orb.localScale = orbScale;
        }
    }
}
