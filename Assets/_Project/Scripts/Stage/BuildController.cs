using UnityEngine;
using UnityEngine.InputSystem;

namespace DemonCastle
{
    // 빈 슬롯의 건설 메뉴, 타워 설명, 설치된 타워의 강화 분기를 연결한다.
    public class BuildController : MonoBehaviour
    {
        public WorldClickInput input;
        public BuildMenuView menu;
        public TowerActionsView towerActions;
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
            if (towerActions)
            {
                towerActions.UpgradeChosen += OnUpgradeChosen;
                towerActions.ModChosen += OnModChosen;
                towerActions.SellChosen += OnSellChosen;
                towerActions.Hide();
            }
            CreateRangeIndicator();
            menu.Hide();
        }

        void OnDestroy()
        {
            if (input) input.SelectionChanged -= OnSelectionChanged;
            if (menu) { menu.OptionChosen -= OnOptionChosen; menu.OptionHovered -= OnOptionHovered; }
            if (stage) stage.Changed -= OnStageChanged;
            if (towerActions) { towerActions.UpgradeChosen -= OnUpgradeChosen; towerActions.ModChosen -= OnModChosen; towerActions.SellChosen -= OnSellChosen; }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) CloseSelection();
        }

        void CloseSelection() => input.Select(null);

        void OnSelectionChanged(BuildSlot slot)
        {
            current = slot;
            HideRange();
            if (towerActions) towerActions.Hide();
            if (slot == null || stage.IsOver || stage.State == StageState.ReviveOffer) { menu.Hide(); return; }

            if (slot.IsEmpty)
            {
                menu.Show(slot.transform.position, stage.BuildOptions, stage.Gold);
            }
            else
            {
                menu.Hide();
                ShowSelectedTower();
            }
        }

        void OnOptionHovered(TowerData data)
        {
            if (current == null || !current.IsEmpty) return;
            if (data == null)
            {
                if (towerActions) towerActions.HideTooltip();
                HideRange();
                return;
            }
            if (towerActions) towerActions.ShowBuildTooltip(data, menu.ring);
            ShowRange(current.transform.position, data.range);
        }

        void OnOptionChosen(TowerData data)
        {
            if (current == null || !current.IsEmpty || data.prefab == null) return;
            if (!stage.TryBuild(current, data))
            {
                menu.ShakeOption(data);   // 골드 부족
                return;
            }
            CloseSelection();
        }

        void OnUpgradeChosen(TowerUpgradePath path)
        {
            if (current == null || current.Tower == null) return;
            // Lv3에서는 같은 두 버튼이 진화 A(왼쪽)·B(오른쪽)
            if (current.Tower.CanEvolveNow) stage.TryEvolve(current.Tower, path == TowerUpgradePath.Gold ? 0 : 1);
            else stage.TryUpgrade(current.Tower, path);
        }

        void OnSellChosen()
        {
            if (current == null || current.Tower == null) return;
            if (stage.TrySell(current.Tower)) CloseSelection();
        }

        // Lv3 세 번째 갈래 C: 봉인돼 있으면 먼저 봉인 해제(장비 10), 풀려 있으면 장비 개조(장비 3)
        void OnModChosen()
        {
            if (current == null || current.Tower == null) return;
            TowerData data = current.Tower.Data;
            if (!stage.IsModUnlocked(data)) stage.TryUnlockMod(data);
            else stage.TryEquipMod(current.Tower);
        }

        void OnStageChanged()
        {
            if (stage.IsOver || stage.State == StageState.ReviveOffer) { CloseSelection(); return; }
            if (menu.IsOpen) menu.Refresh(stage.Gold);
            if (current != null && !current.IsEmpty) ShowSelectedTower();
        }

        void ShowSelectedTower()
        {
            ShowRange(current.transform.position, current.Tower.Range);
            if (towerActions) towerActions.ShowUpgrades(current.Tower, stage, input.cam);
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
