using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace DemonCastle
{
    // 맵 클릭 처리. UI 위를 누른 클릭은 무시한다.
    // 빈 슬롯과 설치된 타워를 선택한다.
    public class WorldClickInput : MonoBehaviour
    {
        public Camera cam;

        public BuildSlot Selected { get; private set; }
        public event Action<BuildSlot> SelectionChanged;

        BuildSlot hovered;

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            bool clicked = mouse.leftButton.wasPressedThisFrame;

            BuildSlot slot = null;
            if (!overUI)
            {
                Vector2 world = cam.ScreenToWorldPoint(mouse.position.ReadValue());
                Collider2D hit = Physics2D.OverlapPoint(world);
                slot = hit ? hit.GetComponentInParent<BuildSlot>() : null;
                if (slot != null && slot.Reserved) slot = null;   // 제물 효과가 쓰는 중인 자리
                if (slot == null && clicked) slot = FindTowerAt(world);
            }
            SetHovered(slot != null && slot.IsEmpty ? slot : null);

            if (clicked && !overUI) Select(slot != null && !slot.IsEmpty && slot == Selected ? null : slot);
        }

        static BuildSlot FindTowerAt(Vector2 point)
        {
            StageManager stage = StageManager.Instance;
            if (stage == null) return null;
            foreach (BuildSlot slot in stage.Map.slots)
                if (slot != null && slot.Tower != null && slot.Tower.ContainsPoint(point)) return slot;
            return null;
        }

        void SetHovered(BuildSlot slot)
        {
            if (hovered == slot) return;
            if (hovered) hovered.SetHovered(false);
            hovered = slot;
            if (hovered) hovered.SetHovered(true);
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
