using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 로비의 "봉인 해제" 화면 (Docs/GDD_v2.2.md 7장): 보유 장비(종류마다 최대 15)와 타워마다 장비 개조(Lv3 C 갈래)의 잠금 상태.
    // 장비가 해제 비용만큼 있으면 여기서 바로 풀 수 있다 (전투 중에는 Lv3 타워의 C 버튼으로).
    // 화면은 Tools > 로비 다시 만들기 (LobbyBuilder)가 만든다.
    public class ModPanel : MonoBehaviour
    {
        public RectTransform list;
        public ModRow rowTemplate;
        public TMP_Text stockText;
        public Button closeButton;

        public event Action Changed;
        public bool IsOpen => gameObject.activeSelf;

        readonly List<ModRow> rows = new List<ModRow>();
        IList<TowerData> roster = new List<TowerData>();

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            rowTemplate.gameObject.SetActive(false);
        }

        public void Open(IList<TowerData> towers)
        {
            roster = towers.Where(t => t != null).ToList();
            foreach (ModRow r in rows) Destroy(r.gameObject);
            rows.Clear();
            // 개조가 있는 타워 먼저, 그다음 아직 없는(준비 중) 타워
            foreach (TowerData t in roster.OrderBy(t => t.HasMod && DeckRules.IsPlayable(t) ? 0 : 1))
            {
                ModRow row = Instantiate(rowTemplate, list);
                row.name = "Row_" + t.id;
                row.gameObject.SetActive(true);
                row.Tower = t;
                row.button.onClick.AddListener(() => Unlock(row.Tower));
                rows.Add(row);
            }
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        public bool Unlock(TowerData tower)
        {
            PlayerProfile profile = SaveService.Profile;
            if (!EquipmentRules.UnlockInLobby(profile, tower)) return false;
            SaveService.Save();
            GameEvents.Track(GameEvents.ModUnlock, "tower=" + tower.id + " where=lobby");
            Refresh();
            Changed?.Invoke();
            return true;
        }

        public void Refresh()
        {
            PlayerProfile profile = SaveService.Profile;
            List<EquipmentData> items = EquipmentRules.UsedBy(roster);
            stockText.text = items.Count == 0
                ? "보유 장비 없음"
                : "보유 장비  " + string.Join("   ", items.Select(e => e.displayName + " " + EquipmentRules.Count(profile, e.id) + "/" + EquipmentRules.Cap));
            foreach (ModRow row in rows) row.Show(profile);
        }
    }
}
