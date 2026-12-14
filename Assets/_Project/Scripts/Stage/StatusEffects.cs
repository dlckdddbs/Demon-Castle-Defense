using UnityEngine;

namespace DemonCastle
{
    // 인간에게 걸리는 상태이상 종류 (Docs/TowerDesign.md "원칙")
    //   Slow       : 이동 속도 감소. 세기 = 느려지는 비율 (0.3 = 30% 느리게)   ← 슬라임 자폭, 슬라임 제물 점액 지대
    //   Bind       : 속박 = 걷기·공격 모두 멈춤. 세기 1                        ← 거미줄 함정, 여왕 거미
    //   Poison     : 독 = 초당 피해, 방어 무시. 세기 = 초당 피해               ← 독버섯, 독거미, 점액 지대
    //   Vulnerable : 받는 피해 증가. 세기 = 늘어나는 비율 (0.15 = 15% 더 받음)  ← 독버섯 포자, (나중에) 표식
    //   Shred      : 방어 감소. 세기 = 줄어드는 방어 (2 = 방어 -2)            ← 독칼 포자 (독버섯 개조 C)
    //   (거미 고치는 시간이 아니라 "죽거나 풀릴 때까지"라 상태이상이 아니라 HumanUnit.IsCocooned로 따로 둔다)
    public enum StatusKind { Slow, Bind, Poison, Vulnerable, Shred }

    // 한 인간의 상태이상 묶음. 규칙 (기획서 4.3 둔화 규칙을 모든 종류에 넓힘):
    //   - 종류가 다르면 함께 걸린다 (둔화 + 독 + 피해 증가를 동시에).
    //   - 같은 종류는 합산하지 않는다: 지금보다 세면 바꾸고, 같은 세기면 남은 시간을 더 긴 쪽으로 갱신, 약하면 무시.
    //   - 속박이 풀리면 그 속박이 정한 시간(immunityAfter) 동안은 다시 묶이지 않는다 (거미줄로 계속 묶어 두기 방지).
    public class StatusEffects
    {
        public const int KindCount = 5;
        const float Same = 0.001f;   // 이 차이 안이면 같은 세기

        readonly float[] strength = new float[KindCount];
        readonly float[] timer = new float[KindCount];
        float bindImmunityAfter;   // 지금 속박이 풀린 뒤 줄 면역 시간
        float bindImmune;          // 남은 속박 면역 시간

        public bool Has(StatusKind kind) => timer[(int)kind] > 0f;
        public float Strength(StatusKind kind) => Has(kind) ? strength[(int)kind] : 0f;
        public float TimeLeft(StatusKind kind) => Mathf.Max(0f, timer[(int)kind]);
        public bool BindImmune => bindImmune > 0f;

        // 걸린 종류를 비트로 (색 바꿀 때 변화 감지용)
        public int ActiveMask
        {
            get
            {
                int mask = 0;
                for (int k = 0; k < KindCount; k++) if (timer[k] > 0f) mask |= 1 << k;
                return mask;
            }
        }

        // 새로 걸리거나 세기·시간이 바뀌면 true, 약해서 무시되거나 속박 면역이면 false
        public bool Apply(StatusKind kind, float value, float duration, float immunityAfter = 0f)
        {
            if (value <= 0f || duration <= 0f) return false;
            if (kind == StatusKind.Bind && bindImmune > 0f) return false;
            int k = (int)kind;
            float current = Strength(kind);
            if (value > current + Same) { strength[k] = value; timer[k] = duration; }
            else if (value >= current - Same)
            {
                if (duration <= timer[k]) return false;
                timer[k] = duration;
            }
            else return false;
            if (kind == StatusKind.Bind) bindImmunityAfter = Mathf.Max(bindImmunityAfter, immunityAfter);
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (bindImmune > 0f) bindImmune -= deltaTime;
            for (int k = 0; k < KindCount; k++)
            {
                if (timer[k] <= 0f) continue;
                timer[k] -= deltaTime;
                if (timer[k] > 0f) continue;
                timer[k] = 0f;
                strength[k] = 0f;
                if (k == (int)StatusKind.Bind)
                {
                    bindImmune = bindImmunityAfter;
                    bindImmunityAfter = 0f;
                }
            }
        }
    }
}
