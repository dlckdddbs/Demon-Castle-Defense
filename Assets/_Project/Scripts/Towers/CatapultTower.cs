using System.Collections;
using UnityEngine;

namespace DemonCastle
{
    // 해골 투석기 (기획서 v2.3 1.2): 3초마다 해골 병사를 던진다. 떨어진 자리 반경 1.0칸에 피해 20. 최소 사거리 없음.
    //   진화 A 거대 해골: 반경 +0.4, 피해 +30%
    //   진화 B 해골 3연발: 해골 3개를 흩뿌림, 각 피해 60%
    //   개조 C 화약 해골: 반경 +0.5, 피해 x1.3
    // 그림은 임시 도형 (나무 받침 + 팔 + 해골). 팔(arm)을 코드로 돌린다: 뒤로 젖혔다가 앞으로 휙.
    public class CatapultTower : TowerBase
    {
        public static readonly Color DustColor = new Color(0.86f, 0.8f, 0.68f, 0.85f);
        const float FlightTime = 0.8f;
        const float FlightHeight = 1.6f;
        const float Scatter = 0.9f;   // 3연발이 흩어지는 거리 (칸)

        public Transform arm;                                  // 던지는 팔 (임시 그림). 받침 쪽 끝이 회전 중심
        public GameObject loadedSkull;                         // 팔 끝에 얹힌 해골 (던지면 잠깐 사라짐)
        public Vector2 launchOffset = new Vector2(0f, 0.62f);

        public float BlastRadius => Data.aoeRadius + UpgradeBonus(TowerUpgradeStat.BlastRadius) + (Evolution?.blastRadiusBonus ?? 0f);
        public int ShotCount => Mathf.Max(1, Evolution?.projectileCount ?? 1);

        float cooldown;
        bool throwing;

        public override void Init(TowerData data, BuildSlot slot)
        {
            base.Init(data, slot);
            cooldown = 0.5f;
        }

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver || throwing) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            HumanUnit target = FindHuman(transform.position, Range);
            if (target == null) return;
            cooldown = AttackInterval;
            StartCoroutine(Throw(target));
        }

        IEnumerator Throw(HumanUnit target)
        {
            throwing = true;
            // 뒤로 젖힌다 (0.15초) → 앞으로 휙 (0.08초) 하는 순간 해골이 날아간다 → 천천히 제자리 (0.3초)
            yield return Swing(0f, 35f, 0.15f);
            Vector3 aim = target != null && target.IsAlive ? target.transform.position : (Vector3)transform.position + Vector3.right;
            yield return Swing(35f, -50f, 0.08f);
            Release(aim);
            yield return Swing(-50f, 0f, 0.3f);
            throwing = false;
        }

        IEnumerator Swing(float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (arm != null) arm.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            if (arm != null) arm.localRotation = Quaternion.Euler(0f, 0f, to);
        }

        void Release(Vector3 aim)
        {
            Vector3 from = (Vector2)transform.position + launchOffset;
            for (int i = 0; i < ShotCount; i++)
            {
                Vector3 to = aim + (i == 0 ? Vector3.zero : (Vector3)(Random.insideUnitCircle * Scatter));
                TowerShot.Arc(from, to, FxSprites.Skull, Color.white, 0.34f, FlightTime + i * 0.08f, FlightHeight, (h, at) => Land(at));
            }
            if (loadedSkull != null) StartCoroutine(Reload());
        }

        IEnumerator Reload()
        {
            loadedSkull.SetActive(false);
            yield return new WaitForSeconds(Mathf.Min(1f, AttackInterval * 0.5f));
            if (loadedSkull != null) loadedSkull.SetActive(true);
        }

        // 떨어진 자리 반경 안 인간 모두에게 피해. 시너지(막고 부수기): 골렘에게 막힌 인간 +30%
        void Land(Vector3 at)
        {
            if (this == null || Stage == null) return;   // 날아가는 사이에 팔렸다
            float radius = BlastRadius;
            TowerFx.Ring(at, radius, DustColor, 0.4f);
            // 12/15 흙먼지가 피해 반경만큼 퍼지고, 뼈·돌 조각이 튄다
            Fx.Dust(at, radius, Fx.Dirt, 9);
            Fx.Debris(at, Fx.Bone, Fx.StoneChip, 5, 1.6f);
            HitSpark.Spawn(at + Vector3.up * 0.1f, HitSpark.Stone, 0.7f);
            foreach (HumanUnit h in HumansAround(at, radius).ToArray())
                h.TakeDamage(Mathf.Max(1, Mathf.RoundToInt(Damage * Buffs.CatapultVs(h))), IgnoreArmor);
        }
    }
}
