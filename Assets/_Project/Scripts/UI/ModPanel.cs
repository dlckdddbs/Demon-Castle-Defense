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
    // 12/15 밤 사용자: 전투 중에도 웨이브 사이 준비 시간에 아래 막대의 "봉인 해제" 버튼으로 연다 (OpenForBattle):
    //   그때는 이번 판에 가진 장비 수로 보여 주고, 푸는 것도 StageManager.TryUnlockMod (계정에 영구, 장비는 이번 판에서 뺀다).
    // 화면은 Tools > 로비 다시 만들기 (LobbyBuilder)가 만들고, 전투용은 GameDeckBuilder가 같은 함수로 만든다.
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
        StageManager battle;   // 전투 중에 열었으면 그 판 (없으면 로비)

        void Awake()
        {
            closeButton.onClick.AddListener(Close);
            rowTemplate.gameObject.SetActive(false);
        }

        public void Open(IList<TowerData> towers)
        {
            battle = null;
            OpenRows(towers);
        }

        // 전투 중 (웨이브 사이 준비 시간)
        public void OpenForBattle(StageManager stage, IList<TowerData> towers)
        {
            battle = stage;
            OpenRows(towers);
        }

        void OpenRows(IList<TowerData> towers)
        {
            UIKit.MakeOpaque(transform);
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
            if (battle != null)
            {
                if (!battle.TryUnlockMod(tower)) return false;
                Refresh();
                Changed?.Invoke();
                return true;
            }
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
                : (battle != null ? "이번 판 장비  " : "보유 장비  ") + string.Join("   ", items.Select(e => e.displayName + " " + Have(e) + "/" + EquipmentRules.Cap));
            foreach (ModRow row in rows)
                row.Show(profile, row.Tower.HasMod ? Have(row.Tower.modEquipment) : 0,
                    battle != null ? battle.CanUnlockMod(row.Tower) : EquipmentRules.CanUnlockInLobby(profile, row.Tower));
        }

        int Have(EquipmentData item) => battle != null ? battle.GetEquipmentCount(item) : EquipmentRules.Count(SaveService.Profile, item.id);
    }
}
