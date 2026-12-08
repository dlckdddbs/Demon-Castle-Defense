using UnityEngine;

namespace DemonCastle
{
    // 모든 몬스터 타워의 공통 부분 (기획서 4.1, 13.2 TowerController).
    // 타워 자체는 인간의 공격 대상이 아니다. 강화·진화·장착·제물은 3~4단계에서 여기에 붙는다.
    public abstract class TowerBase : MonoBehaviour
    {
        public TowerData Data { get; private set; }
        public BuildSlot Slot { get; private set; }
        public int Level { get; private set; } = 1;

        public virtual float Range => Data.range;
        protected StageManager Stage => StageManager.Instance;

        // 탑 밑 그림자 (빈 자리 돌 원 대신 땅에 붙어 보이게). 모든 탑 그림의 바닥은 슬롯 중심 아래 0.36칸.
        [Header("땅 그림자")]
        [SerializeField] Vector2 shadowSize = new Vector2(1.15f, 0.4f);
        [SerializeField] float shadowY = -0.27f;
        [SerializeField, Range(0f, 1f)] float shadowAlpha = 0.35f;

        public virtual void Init(TowerData data, BuildSlot slot)
        {
            Data = data;
            Slot = slot;
            Level = 1;
            SpriteRenderer shadow = FxSprites.AddShadow(transform, shadowSize, shadowAlpha);
            shadow.transform.localPosition = new Vector3(0f, shadowY, 0f);
        }
    }
}
