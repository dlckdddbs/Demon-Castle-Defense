using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DemonCastle
{
    // 맵 클릭 처리. UI 위를 누른 클릭은 무시한다.
    // 1단계: 빈 슬롯 → 원형 건설 메뉴, 3단계: 설치된 타워 → 오른쪽 아래 패널
    public class WorldClickInput : MonoBehaviour
    {
        public Camera cam;

        public BuildSlot Selected { get; private set; }
        public event Action<BuildSlot> SelectionChanged;

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Vector2 world = cam.ScreenToWorldPoint(mouse.position.ReadValue());
            Collider2D hit = Physics2D.OverlapPoint(world);
            Select(hit ? hit.GetComponentInParent<BuildSlot>() : null);
        }

        public void Select(BuildSlot slot)
        {
            if (Selected == slot) return;
            if (Selected) Selected.SetSelected(false);
            Selected = slot;
            if (Selected) Selected.SetSelected(true);
            SelectionChanged?.Invoke(Selected);
        }
    }
}
