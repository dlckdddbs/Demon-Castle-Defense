using System.Collections;
using UnityEngine;

namespace DemonCastle
{
    // 독버섯 (기획서 v2.3 1.2): 2.5초마다 반경 2.2칸에 포자. 독 초당 3, 4초, 방어 무시. 독이 걸린 동안 받는 피해 +15%.
    //   진화 A 맹독: 독 피해 2배, 6초
    //   진화 B 약화 포자: 받는 피해 +30%, 범위 +0.5
    //   개조 C 독칼 포자: 독 걸린 인간 방어 -2
    // 사거리 안에 인간이 있을 때만 뿜는다. 그림은 임시 도형 (자주 갓 + 흰 점 + 기둥). 뿜을 때 갓이 납작해졌다 돌아온다.
    public class MushroomTower : TowerBase
    {
        public static readonly Color SporeColor = new Color(0.72f, 0.38f, 1f, 0.45f);

        public Transform cap;   // 뿜을 때 움찔하는 갓 (임시 그림)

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

        void Update()
        {
            if (Data == null || Stage == null || Stage.IsOver) return;
            cooldown -= Time.deltaTime;
            if (cooldown > 0f) return;
            if (FindHuman(transform.position, Range) == null) return;
            cooldown = AttackInterval;
            Puff();
        }

        void Puff()
        {
            float range = Range;
            TowerFx.Ring(transform.position, range * 0.5f, SporeColor, 0.6f, 43);
            foreach (HumanUnit h in HumansAround(transform.position, range).ToArray())
            {
                // 시너지(썩은 점액): 둔화된 인간은 독 +50%
                h.ApplyStatus(StatusKind.Poison, PoisonDps * Buffs.PoisonVs(h), PoisonDuration);
                h.ApplyStatus(StatusKind.Vulnerable, Vulnerable, PoisonDuration);
                if (ArmorShred > 0) h.ApplyStatus(StatusKind.Shred, ArmorShred, PoisonDuration);
            }
            if (cap != null) StartCoroutine(Squash());
        }

        IEnumerator Squash()
        {
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / 0.3f * Mathf.PI);
                cap.localScale = Vector3.Scale(capScale, new Vector3(1f + 0.15f * k, 1f - 0.2f * k, 1f));
                yield return null;
            }
            cap.localScale = capScale;
        }
    }
}
