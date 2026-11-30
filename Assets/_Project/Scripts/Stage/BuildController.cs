using UnityEngine;
using UnityEngine.InputSystem;

namespace DemonCastle
{
    // 슬롯 선택 → 건설 메뉴 / 사거리 표시를 잇는다.
    //   빈 슬롯: 원형 건설 메뉴 (버튼에 마우스를 올리면 사거리 미리보기, 기획서 11.2)
    //   타워가 선 슬롯: 사거리 원만 표시 (3단계에서 오른쪽 아래 패널이 붙는다)
    public class BuildController : MonoBehaviour
    {
        public WorldClickInput input;
        public BuildMenuView menu;
        public Sprite rangeFillSprite;
        public Sprite rangeRingSprite;
        public Color rangeFillColor = new Color(1f, 0.95f, 0.6f, 0.12f);
        public Color rangeRingColor = new Color(1f, 0.95f, 0.6f, 0.75f);

        StageManager stage;
        BuildSlot current;
        Transform rangeIndicator;

        void Start()
        {
            stage = StageManager.Instance;
            input.SelectionChanged += OnSelectionChanged;
            menu.OptionChosen += OnOptionChosen;
            menu.OptionHovered += OnOptionHovered;
            stage.Changed += OnStageChanged;
            CreateRangeIndicator();
            menu.Hide();
        }

        void OnDestroy()
        {
            if (input) input.SelectionChanged -= OnSelectionChanged;
            if (menu) { menu.OptionChosen -= OnOptionChosen; menu.OptionHovered -= OnOptionHovered; }
            if (stage) stage.Changed -= OnStageChanged;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) input.Select(null);
        }

        void OnSelectionChanged(BuildSlot slot)
        {
            current = slot;
            HideRange();
            if (slot == null || stage.IsOver) { menu.Hide(); return; }

            if (slot.IsEmpty)
            {
                menu.Show(slot.transform.position, stage.Stage.towers, stage.Gold);
            }
            else
            {
                menu.Hide();
                ShowRange(slot.transform.position, slot.Tower.Range);
            }
        }

        void OnOptionHovered(TowerData data)
        {
            if (current == null || !current.IsEmpty) return;
            if (data == null) HideRange();
            else ShowRange(current.transform.position, data.range);
        }

        void OnOptionChosen(TowerData data)
        {
            if (current == null || !current.IsEmpty || data.prefab == null) return;
            if (!stage.TryBuild(current, data))
            {
                menu.ShakeOption(data);   // 골드 부족
                return;
            }
            input.Select(null);
        }

        void OnStageChanged()
        {
            if (stage.IsOver) { input.Select(null); return; }
            if (menu.IsOpen) menu.Refresh(stage.Gold);
        }

        void CreateRangeIndicator()
        {
            rangeIndicator = new GameObject("RangeIndicator").transform;
            AddRenderer("Fill", rangeFillSprite, rangeFillColor, -5);
            AddRenderer("Ring", rangeRingSprite, rangeRingColor, -4);
            rangeIndicator.gameObject.SetActive(false);
        }

        void AddRenderer(string name, Sprite sprite, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rangeIndicator, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
        }

        void ShowRange(Vector3 position, float range)
        {
            rangeIndicator.position = position;
            rangeIndicator.localScale = Vector3.one * range * 2f;   // 스프라이트 지름 1칸 기준
            rangeIndicator.gameObject.SetActive(true);
        }

        void HideRange() => rangeIndicator.gameObject.SetActive(false);
    }
}
