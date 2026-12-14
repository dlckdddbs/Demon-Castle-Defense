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
        public event Action ModChosen;   // Lv3 세 번째 갈래 C (봉인 해제 / 장비 개조)

        // C 버튼은 씬을 고치지 않고 실행 중에 장비 버튼을 복제해 만든다
        TowerUpgradeOption modChoice;
        static readonly Color LockedColor = new Color32(196, 186, 214, 255);

        const float HudClearance = 64f;
        const float ScreenMargin = 12f;
        static readonly Color GoldColor = new Color32(255, 209, 120, 255);
        static readonly Color EquipmentColor = new Color32(173, 230, 234, 255);
        static readonly Color EvolveColor = new Color32(255, 158, 140, 255);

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

            modChoice = Instantiate(equipmentChoice, equipmentChoice.transform.parent);
            modChoice.name = "ModChoice";
            modChoice.button.onClick.RemoveAllListeners();
            modChoice.button.onClick.AddListener(() => ModChosen?.Invoke());
            modChoice.Hovered += OnModHovered;
            modChoice.gameObject.SetActive(false);
            CreateSellButton();
        }

        public TowerUpgradeOption ModChoice => modChoice;
        public TowerUpgradeOption SellChoice => sellChoice;

        // ---------- 판매: 한 번 누르면 "확인"으로 바뀌고, 2.5초 안에 한 번 더 누르면 판다 ----------
        public event Action SellChosen;
        TowerUpgradeOption sellChoice;
        TowerBase sellArmedFor;
        float sellArmedUntil;
        static readonly Color SellColor = new Color32(255, 209, 120, 255);
        static readonly Color SellConfirmColor = new Color32(255, 120, 104, 255);
        const float SellConfirmTime = 2.5f;

        void CreateSellButton()
        {
            sellChoice = Instantiate(goldChoice, upgradeRing);   // 고리(orbit)가 꺼지는 Lv4에서도 보이게 고리 밖에 둔다
            sellChoice.name = "SellChoice";
            sellChoice.transform.localScale = Vector3.one * 0.82f;
            sellChoice.button.onClick.RemoveAllListeners();
            sellChoice.button.onClick.AddListener(OnSellClicked);
            sellChoice.Hovered += OnSellHovered;
        }

        bool SellArmed => selectedTower != null && sellArmedFor == selectedTower && Time.unscaledTime < sellArmedUntil;

        void OnSellClicked()
        {
            if (selectedTower == null) return;
            if (SellArmed) { sellArmedFor = null; SellChosen?.Invoke(); return; }
            sellArmedFor = selectedTower;
            sellArmedUntil = Time.unscaledTime + SellConfirmTime;
            RefreshSell();
            OnSellHovered(true);
        }

        void RefreshSell()
        {
            StageManager stage = StageManager.Instance;
            if (sellChoice == null || selectedTower == null || stage == null) return;
            string refund = "+" + stage.SellValue(selectedTower);
            if (SellArmed) sellChoice.Refresh(selectedTower is GeneralTower ? "" : refund, stage.CanSell(selectedTower), SellConfirmColor, "확인", false, 22f);
            else sellChoice.Refresh(selectedTower is GeneralTower ? "" : refund, stage.CanSell(selectedTower), SellColor, selectedTower is GeneralTower ? "거두기" : "판매", false, 22f);
        }

        void OnSellHovered(bool entered)
        {
            if (!entered) { HideTooltip(); return; }
            if (selectedTower == null || StageManager.Instance == null) return;
            int refund = StageManager.Instance.SellValue(selectedTower);
            string how = SellArmed ? "<color=#FF7868>한 번 더 누르면 판다</color>" : "누르면 확인으로 바뀌고, 한 번 더 누르면 판다";
            if (selectedTower is GeneralTower)
            {
                ShowTooltip("간부 거두기", "준비 시간에만",
                    "자리를 비우고 다시 세울 수 있다 (골드 0).\n다른 빈 자리에 세우면 옮겨진다.\n" + how.Replace("판다", "거둔다"), upgradeRing, 113f, 150f);
                return;
            }
            ShowTooltip("타워 팔기", "골드 +" + refund,
                $"쓴 골드(짓기, 강화, 진화)의 {Mathf.RoundToInt(StageManager.SellRate * 100f)}%를 돌려받는다.\n장비는 돌려받지 않는다.\n{how}", upgradeRing, 113f, 150f);
        }

        void LateUpdate()
        {
            if (selectedTower != null) PositionUpgradeRing();
            if (sellArmedFor != null && !SellArmed) { sellArmedFor = null; RefreshSell(); }
            if (tooltipOrigin != null) PositionTooltip();
        }

        public void ShowBuildTooltip(TowerData data, RectTransform buildRing)
        {
            string role = data.id.StartsWith("general_") ? "마왕 간부 (골드 0)" : data.RoleLabel;
            ShowTooltip(data.displayName, role, data.description, buildRing, 150f, 146f);
        }

        public void HideTooltip()
        {
            tooltipOrigin = null;
            tooltip.gameObject.SetActive(false);
        }

        public void ShowUpgrades(TowerBase tower, StageManager stage, Camera camera)
        {
            if (selectedTower != tower) sellArmedFor = null;
            if (selectedTower != tower || displayedLevel != tower.Level) HideTooltip();
            selectedTower = tower;
            displayedLevel = tower.Level;
            worldCamera = camera;
            TowerData data = tower.Data;

            // Lv3: 두 버튼이 진화 A(왼쪽) / B(오른쪽)로 바뀌고(값은 같은 골드), 가운데에 장비 개조 C가 생긴다
            bool evolve = tower.CanEvolveNow;
            bool evolveAB = evolve && data.HasEvolutions;
            bool showMod = evolve && data.HasMod;
            bool showGold = evolveAB || (!evolve && data.GetUpgrade(TowerUpgradePath.Gold, tower.Level) != null);
            bool showEquipment = evolveAB || (!evolve && data.GetUpgrade(TowerUpgradePath.Equipment, tower.Level) != null);
            goldChoice.gameObject.SetActive(showGold);
            equipmentChoice.gameObject.SetActive(showEquipment);
            modChoice.gameObject.SetActive(showMod);
            orbit.SetActive(showGold || showEquipment || showMod);
            levelText.text = $"Lv.{tower.Level}" + BranchLetter(tower.EvolutionBranch);

            if (evolveAB)
            {
                string price = data.GetGoldUpgradeCost(tower.Level).ToString();
                bool can = stage.CanEvolve(tower);
                goldChoice.Refresh(price, can, EvolveColor, "A");
                equipmentChoice.Refresh(price, can, EvolveColor, "B");
            }
            if (showMod)
            {
                // 잠금(봉인)이면 "봉인 6/10", 풀렸으면 "방패 5/3" (가진 수 / 드는 수)
                int have = stage.GetEquipmentCount(data.modEquipment);
                bool unlocked = stage.IsModUnlocked(data);
                if (unlocked)
                    modChoice.Refresh($"{data.modEquipment.displayName} {have}/{data.modCost}", stage.CanEquipMod(tower), EquipmentColor, "C");
                else
                    modChoice.Refresh($"봉인 {have}/{data.modUnlockCost}", stage.CanUnlockMod(data), LockedColor, "C", locked: true);
            }
            else if (showGold)
                goldChoice.Refresh(data.GetGoldUpgradeCost(tower.Level).ToString(),
                    stage.CanUpgrade(tower, TowerUpgradePath.Gold), GoldColor);
            if (showEquipment && !evolve)
                equipmentChoice.Refresh(
                    $"{data.upgradeEquipment.displayName} {stage.GetEquipmentCount(data.upgradeEquipment)}/{data.EquipmentUpgradeCost}",
                    stage.CanUpgrade(tower, TowerUpgradePath.Equipment), EquipmentColor);

            sellChoice.gameObject.SetActive(true);
            RefreshSell();

            upgradeRing.gameObject.SetActive(true);
            PositionUpgradeRing();
        }

        public void Hide()
        {
            selectedTower = null;
            sellArmedFor = null;
            HideTooltip();
            upgradeRing.gameObject.SetActive(false);
        }

        void OnUpgradeHovered(TowerUpgradePath path, bool entered)
        {
            if (!entered) { HideTooltip(); return; }
            if (selectedTower == null) return;
            if (selectedTower.CanEvolveNow)
            {
                int branch = path == TowerUpgradePath.Gold ? 0 : 1;
                TowerEvolution evolution = selectedTower.Data.GetEvolution(branch);
                ShowTooltip(evolution.displayName, "진화 " + (branch == 0 ? "A" : "B"), evolution.description, upgradeRing, 113f, 146f);
                return;
            }
            TowerUpgradeData upgrade = selectedTower.Data.GetUpgrade(path, selectedTower.Level);
            if (upgrade != null)
                ShowTooltip(upgrade.displayName, $"Lv.{selectedTower.Level + 1}", EffectText(upgrade), upgradeRing, 113f, 84f);
        }

        static string BranchLetter(int branch) =>
            branch == TowerData.BranchA ? "A" : branch == TowerData.BranchB ? "B" : branch == TowerData.BranchMod ? "C" : "";

        void OnModHovered(bool entered)
        {
            if (!entered) { HideTooltip(); return; }
            if (selectedTower == null || !selectedTower.Data.HasMod) return;
            TowerData data = selectedTower.Data;
            StageManager stage = StageManager.Instance;
            string item = data.modEquipment.displayName;
            string how = stage != null && stage.IsModUnlocked(data)
                ? $"\n<color=#ADE6EA>{item} {data.modCost}개로 개조 (이번 판)</color>"
                : $"\n<color=#C4BAD6>잠김: {item} {data.modUnlockCost}개로 봉인 해제 (한 번 풀면 계속)</color>";
            ShowTooltip(data.equipmentMod.displayName, "장비 개조 C", data.equipmentMod.description + how, upgradeRing, 113f, 170f);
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
            bool triple = hasOptions && modChoice.gameObject.activeSelf && goldChoice.gameObject.activeSelf;
            float extra = triple ? 30f : 0f;   // C 버튼이 위(아래)로 한 칸 더 나온다
            bool below = hasOptions && point.y + 131f + extra > top;
            float topInset = !hasOptions ? 16f : below ? 88f : 131f + extra;
            float bottomInset = !hasOptions ? 63f : below ? 149f + extra : 100f;
            float sideInset = hasOptions ? (triple ? 126f : 110f) : 36f;
            upgradeRing.anchoredPosition = new Vector2(
                Fit(point.x, bounds.xMin + sideInset, bounds.xMax - sideInset),
                Fit(point.y, bounds.yMin + bottomInset, top - topInset));

            bool pair = goldChoice.gameObject.activeSelf && equipmentChoice.gameObject.activeSelf;
            float buttonY = triple ? 62f : pair ? 76f : 96f;
            float sideX = triple ? 82f : 64f;
            float sign = below ? -1f : 1f;
            ((RectTransform)goldChoice.transform).anchoredPosition = new Vector2(pair ? -sideX : 0f, buttonY * sign);
            ((RectTransform)equipmentChoice.transform).anchoredPosition = new Vector2(pair ? sideX : 0f, buttonY * sign);
            ((RectTransform)modChoice.transform).anchoredPosition = new Vector2(0f, (triple ? 106f : 96f) * sign);
            levelBadge.anchoredPosition = below ? new Vector2(72f, 52f) : new Vector2(0f, hasOptions ? -78f : -48f);
            // 판매 버튼: 레벨 표시 옆 (아래쪽 오른편, 메뉴가 아래로 펼쳐질 때는 위쪽 왼편)
            ((RectTransform)sellChoice.transform).anchoredPosition = below ? new Vector2(-74f, 52f) : new Vector2(80f, hasOptions ? -70f : -44f);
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
            TowerUpgradeStat.DrainRate => $"고치 체력 감소 +{Mathf.RoundToInt(upgrade.bonus * 100f)}%p",
            TowerUpgradeStat.MinionPower => $"하수인 체력, 공격 +{Mathf.RoundToInt(upgrade.bonus * 100f)}%p",
            _ => ""
        };
    }
}
