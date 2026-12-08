using System;
using TMPro;
using UnityEngine;

namespace DemonCastle
{
    public class TowerActionsView : MonoBehaviour
    {
        public RectTransform upgradeRing;
        public GameObject orbit;
        public RectTransform levelBadge;
        public TMP_Text levelText;
        public TowerUpgradeOption goldChoice;
        public TowerUpgradeOption equipmentChoice;

        public RectTransform tooltip;
        public TMP_Text tooltipTitle;
        public TMP_Text tooltipTag;
        public TMP_Text tooltipDescription;

        public event Action<TowerUpgradePath> UpgradeChosen;

        const float HudClearance = 64f;
        const float ScreenMargin = 12f;
        static readonly Color GoldColor = new Color32(255, 209, 120, 255);
        static readonly Color EquipmentColor = new Color32(173, 230, 234, 255);

        RectTransform area;
        Canvas canvas;
        Camera worldCamera;
        TowerBase selectedTower;
        int displayedLevel;
        RectTransform tooltipOrigin;
        float tooltipGap;

        void Awake()
        {
            area = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            goldChoice.button.onClick.AddListener(() => UpgradeChosen?.Invoke(TowerUpgradePath.Gold));
            equipmentChoice.button.onClick.AddListener(() => UpgradeChosen?.Invoke(TowerUpgradePath.Equipment));
            goldChoice.Hovered += entered => OnUpgradeHovered(TowerUpgradePath.Gold, entered);
            equipmentChoice.Hovered += entered => OnUpgradeHovered(TowerUpgradePath.Equipment, entered);
        }

        void LateUpdate()
        {
            if (selectedTower != null) PositionUpgradeRing();
            if (tooltipOrigin != null) PositionTooltip();
        }

        public void ShowBuildTooltip(TowerData data, RectTransform buildRing)
        {
            string role = data.role == TowerRole.Summon ? "소환형" : "공격형";
            ShowTooltip(data.displayName, role, data.description, buildRing, 150f, 146f);
        }

        public void HideTooltip()
        {
            tooltipOrigin = null;
            tooltip.gameObject.SetActive(false);
        }

        public void ShowUpgrades(TowerBase tower, StageManager stage, Camera camera)
        {
            if (selectedTower != tower || displayedLevel != tower.Level) HideTooltip();
            selectedTower = tower;
            displayedLevel = tower.Level;
            worldCamera = camera;
            TowerData data = tower.Data;

            bool showGold = data.GetUpgrade(TowerUpgradePath.Gold, tower.Level) != null;
            bool showEquipment = data.GetUpgrade(TowerUpgradePath.Equipment, tower.Level) != null;
            goldChoice.gameObject.SetActive(showGold);
            equipmentChoice.gameObject.SetActive(showEquipment);
            orbit.SetActive(showGold || showEquipment);
            levelText.text = $"Lv.{tower.Level}";

            if (showGold)
                goldChoice.Refresh(data.GetGoldUpgradeCost(tower.Level).ToString(),
                    stage.CanUpgrade(tower, TowerUpgradePath.Gold), GoldColor);
            if (showEquipment)
                equipmentChoice.Refresh(
                    $"{data.upgradeEquipment.displayName} {stage.GetEquipmentCount(data.upgradeEquipment)}/{data.EquipmentUpgradeCost}",
                    stage.CanUpgrade(tower, TowerUpgradePath.Equipment), EquipmentColor);

            upgradeRing.gameObject.SetActive(true);
            PositionUpgradeRing();
        }

        public void Hide()
        {
            selectedTower = null;
            HideTooltip();
            upgradeRing.gameObject.SetActive(false);
        }

        void OnUpgradeHovered(TowerUpgradePath path, bool entered)
        {
            if (!entered) { HideTooltip(); return; }
            if (selectedTower == null) return;
            TowerUpgradeData upgrade = selectedTower.Data.GetUpgrade(path, selectedTower.Level);
            if (upgrade != null)
                ShowTooltip(upgrade.displayName, $"Lv.{selectedTower.Level + 1}", EffectText(upgrade), upgradeRing, 113f, 84f);
        }

        void ShowTooltip(string title, string tag, string description, RectTransform origin, float gap, float height)
        {
            tooltipTitle.text = title;
            tooltipTag.text = tag;
            tooltipDescription.text = description;
            tooltip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            tooltipOrigin = origin;
            tooltipGap = gap;
            tooltip.gameObject.SetActive(true);
            PositionTooltip();
        }

        void PositionUpgradeRing()
        {
            Vector3 center = selectedTower.transform.position + Vector3.up * 0.24f;
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, worldCamera.WorldToScreenPoint(center), uiCamera, out Vector2 point);

            Rect bounds = area.rect;
            float top = bounds.yMax - HudClearance;
            bool hasOptions = orbit.activeSelf;
            bool below = hasOptions && point.y + 131f > top;
            float topInset = !hasOptions ? 16f : below ? 88f : 131f;
            float bottomInset = !hasOptions ? 63f : below ? 149f : 100f;
            float sideInset = hasOptions ? 110f : 36f;
            upgradeRing.anchoredPosition = new Vector2(
                Fit(point.x, bounds.xMin + sideInset, bounds.xMax - sideInset),
                Fit(point.y, bounds.yMin + bottomInset, top - topInset));

            bool pair = goldChoice.gameObject.activeSelf && equipmentChoice.gameObject.activeSelf;
            float buttonY = pair ? 76f : 96f;
            if (below) buttonY = -buttonY;
            ((RectTransform)goldChoice.transform).anchoredPosition = new Vector2(pair ? -64f : 0f, buttonY);
            ((RectTransform)equipmentChoice.transform).anchoredPosition = new Vector2(pair ? 64f : 0f, buttonY);
            levelBadge.anchoredPosition = below ? new Vector2(72f, 52f) : new Vector2(0f, hasOptions ? -78f : -48f);
        }

        void PositionTooltip()
        {
            Rect bounds = area.rect;
            Vector3 center = area.InverseTransformPoint(tooltipOrigin.position);
            float width = tooltip.rect.width;
            float halfHeight = tooltip.rect.height * 0.5f;
            float right = center.x + tooltipGap;
            float x = right + width <= bounds.xMax - ScreenMargin ? right : center.x - tooltipGap - width;
            tooltip.anchoredPosition = new Vector2(
                Fit(x, bounds.xMin + ScreenMargin, bounds.xMax - ScreenMargin - width),
                Fit(center.y + 12f, bounds.yMin + ScreenMargin + halfHeight, bounds.yMax - HudClearance - halfHeight));
        }

        static float Fit(float value, float min, float max) => min <= max ? Mathf.Clamp(value, min, max) : (min + max) * 0.5f;

        static string EffectText(TowerUpgradeData upgrade) => upgrade.stat switch
        {
            TowerUpgradeStat.Damage => $"공격 피해 +{Mathf.RoundToInt(upgrade.bonus)}",
            TowerUpgradeStat.Range => $"사거리 +{upgrade.bonus:0.##}칸",
            TowerUpgradeStat.BlastRadius => $"폭발 반경 +{upgrade.bonus:0.##}칸",
            TowerUpgradeStat.SummonHp => $"골렘 체력 +{Mathf.RoundToInt(upgrade.bonus)}",
            _ => ""
        };
    }
}
