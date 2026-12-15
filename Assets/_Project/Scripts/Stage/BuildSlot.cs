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
        public bool IsEmpty => Tower == null && !Reserved;
        // 제물 효과가 아직 자리를 쓰는 중 (12/16 거대 골렘이 제단 자리에서 솟는 2.5초): 비어 있지만 짓거나 고를 수 없다. SetTower가 풀어 준다
        public bool Reserved { get; private set; }
        public void Reserve() { Reserved = true; if (ring) ring.enabled = false; if (marker) marker.enabled = false; }

        bool selected, hovered;
        SpriteRenderer marker;   // 빈 자리 표시 돌 원 (자식 "Base")
        public bool MarkerShown => marker != null && marker.enabled;   // 자동 테스트용 (12/16 제물: 솟는 동안 자리 표시가 숨어 있는지)

        void Awake()
        {
            Transform t = transform.Find("Base");
            if (t != null) marker = t.GetComponent<SpriteRenderer>();
        }

        public void SetSelected(bool value) { selected = value; RefreshRing(); }

        // 마우스를 올리면 빈 자리임을 알려 주게 테두리를 밝힌다
        public void SetHovered(bool value) { hovered = value; RefreshRing(); }

        void RefreshRing()
        {
            if (ring) ring.color = selected ? selectedColor : hovered ? hoverColor : idleColor;
        }

        // 타워가 서면 빈 슬롯 표시(빛나는 테두리와 돌 원)를 끈다. 타워 밑에는 타워가 그림자를 깐다(TowerBase).
        // 제물로 타워가 사라지면 null로 다시 켠다(3단계).
        public void SetTower(TowerBase tower)
        {
            Tower = tower;
            Reserved = false;
            if (ring) ring.enabled = tower == null;
            if (marker) marker.enabled = tower == null;
        }

#if UNITY_EDITOR
        // 프리팹에서 자리를 옮길 때 보는 표시: 타워가 차지하는 칸(노란 상자)과 번호, 선택하면 궁수 사거리(3.5칸)
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.9f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0f, 0.255f, 0f), new Vector3(1.06f, 1.23f, 0f));
            UnityEditor.Handles.Label(transform.position + new Vector3(-0.12f, 0.15f, 0f), name.Replace("Slot", ""));
        }

        void OnDrawGizmosSelected()
        {
            UnityEditor.Handles.color = new Color(1f, 1f, 1f, 0.6f);
            UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.forward, 3.5f);
        }
#endif
    }
}
