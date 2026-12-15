using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 웨이브 사이 덱 바꾸기 (기획서 v2.2 5.2). 웨이브가 하나 이상 끝난 뒤의 준비 시간에만 화면 아래에
    // 지금 덱 4칸과 "덱 바꾸기 (남은 n번)" 버튼이 보인다. 누르면 덱 편성 화면(전투용)이 열린다.
    // 판당 3번, 바뀐 게 없으면 세지 않는다, 이미 지은 타워는 그대로 (StageManager.TryChangeDeck).
    // 12/15 밤 사용자: 같은 막대에 "봉인 해제"(장비) 버튼도 둔다. 보이는 때는 덱 바꾸기와 같다 (웨이브가 끝난 뒤 준비 시간에만).
    // 화면은 Tools > 전투 덱 바꾸기 화면 넣기 (GameDeckBuilder)가 Game 씬에 만든다.
    public class BattleDeckView : MonoBehaviour
    {
        public GameObject bar;
        public Image[] icons = new Image[DeckRules.Size];
        public Button changeButton;
        public TMP_Text changeLabel;
        public DeckPanel panel;
        public Button modButton;      // 봉인 해제 (장비 개조 풀기)
        public TMP_Text modLabel;
        public ModPanel modPanel;
        public TowerData[] roster = new TowerData[0];

        StageManager stage;

        void Start()
        {
            stage = StageManager.Instance;
            if (stage == null) { enabled = false; return; }
            stage.Changed += Refresh;
            changeButton.onClick.AddListener(Open);
            if (modButton) modButton.onClick.AddListener(OpenMods);
            UIIcons.AddToButton(changeButton, "Cards", 32f, 8f);   // 12/16 아이콘
            UIIcons.AddToButton(modButton, "Unlock", 30f, 6f);
            if (modPanel) modPanel.gameObject.SetActive(false);
            if (panel)
            {
                panel.BattleConfirmed += OnConfirmed;
                panel.gameObject.SetActive(false);
            }
            Refresh();
        }

        void OnDestroy()
        {
            if (stage) stage.Changed -= Refresh;
            if (panel) panel.BattleConfirmed -= OnConfirmed;
        }

        public void Open()
        {
            if (panel != null && stage.CanChangeDeck) panel.OpenForBattle(stage, roster);
        }

        public void OpenMods()
        {
            if (modPanel != null && Visible) modPanel.OpenForBattle(stage, roster);
        }

        void OnConfirmed(List<TowerData> deck) => stage.TryChangeDeck(deck);

        bool Visible => !stage.IsOver && stage.State == StageState.Prep && stage.WaveIndex >= 1 && stage.WaveIndex < stage.WaveCount;

        void Refresh()
        {
            bool show = Visible;
            bar.SetActive(show);
            if (!show)
            {
                if (panel != null && panel.IsOpen) panel.Close();
                if (modPanel != null && modPanel.IsOpen) modPanel.Close();
                return;
            }
            for (int i = 0; i < icons.Length; i++)
            {
                TowerData t = i < stage.Towers.Count ? stage.Towers[i] : null;
                icons[i].enabled = t != null;
                if (t == null) continue;
                icons[i].sprite = t.icon;
                icons[i].color = t.icon != null ? Color.white : t.placeholderColor;
                icons[i].preserveAspect = true;
            }
            changeLabel.text = "덱 바꾸기\n<size=68%><color=#E8DDF5>남은 " + stage.DeckChangesLeft + "번</color></size>";
            changeButton.interactable = stage.CanChangeDeck;
            if (modButton)
            {
                // 지금 풀 수 있는 타워 수를 같이 보여 준다
                int ready = 0;
                foreach (TowerData t in roster) if (t != null && DeckRules.IsPlayable(t) && stage.CanUnlockMod(t)) ready++;
                if (modLabel) modLabel.text = "봉인 해제\n<size=68%><color=#CFEFF2>" + (ready > 0 ? "지금 " + ready + "개 풀 수 있다" : "장비 개조") + "</color></size>";
                modButton.interactable = modPanel != null;
            }
            if (modPanel != null && modPanel.IsOpen) modPanel.Refresh();
        }
    }
}
