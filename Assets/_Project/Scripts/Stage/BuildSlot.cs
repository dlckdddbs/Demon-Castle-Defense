using UnityEngine;

namespace DemonCastle
{
    // 맵마다 정해진 타워 설치 지점 (기획서 3.1). 클릭은 WorldClickInput이 처리한다.
    [RequireComponent(typeof(CircleCollider2D))]
    public class BuildSlot : MonoBehaviour
    {
        public SpriteRenderer ring;
        public Color idleColor = new Color(0.95f, 0.76f, 0.31f, 0.8f);
        public Color hoverColor = new Color(1f, 0.88f, 0.45f, 0.95f);
        public Color selectedColor = new Color(1f, 0.95f, 0.55f, 1f);

        public TowerBase Tower { get; private set; }
        public bool IsEmpty => Tower == null;

        bool selected, hovered;

        public void SetSelected(bool value) { selected = value; RefreshRing(); }

        // 마우스를 올리면 빈 자리임을 알려 주게 테두리를 밝힌다
        public void SetHovered(bool value) { hovered = value; RefreshRing(); }

        void RefreshRing()
        {
            if (ring) ring.color = selected ? selectedColor : hovered ? hoverColor : idleColor;
        }

        // 타워가 서면 빈 슬롯 표시(빛나는 테두리)를 끈다. 제물로 타워가 사라지면 null로 다시 켠다(3단계).
        public void SetTower(TowerBase tower)
        {
            Tower = tower;
            if (ring) ring.enabled = tower == null;
        }
    }
}
