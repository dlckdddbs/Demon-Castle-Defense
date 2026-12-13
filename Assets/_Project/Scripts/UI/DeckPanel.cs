using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle
{
    // 덱 편성 화면 (기획서 3.1, 3.3, 9.3): 전체 몬스터 타워를 나란히 비교하고 4종을 골라 스테이지에 가져간다.
    // 오른쪽에는 스테이지 정보(적 병종·약탈 장비·설치 자리 수·추천 역할)와 고른 타워 설명. 제물 정보는 소환형에만 보인다.
    // 출전 준비로 열면 확정 = 바로 출전, 로비의 "덱 편성"으로 열면 확정 = 저장만.
    public class DeckPanel : MonoBehaviour
    {
        public RectTransform grid;
        public DeckCard cardTemplate;
        public Image[] slotIcons = new Image[DeckRules.Size];
        public TMP_Text[] slotLabels = new TMP_Text[DeckRules.Size];
        public TMP_Text titleText;
        public TMP_Text countText;
        public TMP_Text stageInfoText;
        public TMP_Text detailText;
        public Button confirmButton;
        public TMP_Text confirmLabel;
        public Button recommendButton;
        public Button closeButton;

        public event Action Saved;
        public IReadOnlyList<TowerData> Deck => deck;
        public bool IsOpen => gameObject.activeSelf;

        readonly List<DeckCard> cards = new List<DeckCard>();
        List<TowerData> deck = new List<TowerData>();
        IList<TowerData> roster = new List<TowerData>();
        StageData stage;
        bool startAfter;

        void Awake()
        {
            confirmButton.onClick.AddListener(Confirm);
            recommendButton.onClick.AddListener(UseRecommended);
            closeButton.onClick.AddListener(Close);
            cardTemplate.gameObject.SetActive(false);
        }

        public void Open(StageData stageData, IList<TowerData> towers, bool startWhenConfirmed)
        {
            battle = null;
            stage = stageData;
            roster = towers.Where(t => t != null).ToList();
            startAfter = startWhenConfirmed;
            BuildCards();
            deck = DeckRules.FromIds(SaveService.Profile.deck, stage, roster);
            titleText.text = startAfter ? "출전 준비 : 방어 덱 편성" : "방어 덱 편성";
            confirmLabel.text = startAfter ? "출전!" : "저장";
            stageInfoText.text = StageInfo();
            gameObject.SetActive(true);
            ShowDetail(deck.Count > 0 ? deck[0] : roster.FirstOrDefault());
            Refresh();
        }

        public void Close() => gameObject.SetActive(false);

        void BuildCards()
        {
            foreach (DeckCard c in cards) Destroy(c.gameObject);
            cards.Clear();
            foreach (TowerData t in roster)
            {
                DeckCard card = Instantiate(cardTemplate, grid);
                card.name = "Card_" + t.id;
                card.gameObject.SetActive(true);
                card.Set(t);
                card.Clicked += c => { ShowDetail(c.Data); Toggle(c.Data); };
                card.Hovered += c => ShowDetail(c.Data);
                cards.Add(card);
            }
        }

        // 고르기/빼기. 준비 중 타워거나 이미 4종이면 false
        public bool Toggle(TowerData t)
        {
            if (deck.Contains(t)) deck.Remove(t);
            else if (DeckRules.IsPlayable(t) && deck.Count < DeckRules.Size) deck.Add(t);
            else return false;
            Refresh();
            return true;
        }

        public void UseRecommended()
        {
            deck = DeckRules.Recommended(stage, roster);
            Refresh();
        }

        // 전투 중(웨이브 사이)에 열면 지금 덱과 달라야 확정할 수 있다 (기획서 v2.2 5.2)
        public bool CanConfirm => DeckRules.IsComplete(deck, roster)
            && (battle == null || (battle.CanChangeDeck && !SameAs(battle.Towers)));

        bool SameAs(List<TowerData> other) => other != null && other.Count == deck.Count && deck.All(other.Contains);

        // ---------- 전투 중 덱 바꾸기 (웨이브가 끝난 뒤 준비 시간, 판당 3번) ----------
        public event Action<List<TowerData>> BattleConfirmed;
        StageManager battle;

        public void OpenForBattle(StageManager stageManager, IList<TowerData> towers)
        {
            battle = stageManager;
            stage = stageManager.Stage;
            roster = towers.Where(t => t != null).ToList();
            startAfter = false;
            BuildCards();
            deck = new List<TowerData>(stageManager.Towers);
            titleText.text = "덱 바꾸기 (남은 " + stageManager.DeckChangesLeft + "번)";
            confirmLabel.text = "바꾸기";
            stageInfoText.text = NextWaveInfo();
            gameObject.SetActive(true);
            ShowDetail(deck.Count > 0 ? deck[0] : roster.FirstOrDefault());
            Refresh();
        }

        string NextWaveInfo()
        {
            WaveData next = battle.NextWave;
            var sb = new StringBuilder();
            sb.Append("<size=115%><b>다음 웨이브 ").Append(battle.WaveIndex + 1).Append(" / ").Append(battle.WaveCount).Append("</b></size>\n");
            if (next != null)
            {
                var counts = new List<string>();
                foreach (SpawnGroup g in next.groups)
                    if (g.human != null) counts.Add(g.human.displayName + " " + g.count);
                sb.Append("적: ").Append(string.Join(", ", counts)).Append('\n');
            }
            sb.Append("<color=#C9B8E8>이미 지은 타워는 덱에서 빼도 그대로 남는다. 새로 짓기만 못 한다</color>");
            return sb.ToString();
        }

        public void Confirm()
        {
            if (!CanConfirm) return;
            if (battle != null)
            {
                BattleConfirmed?.Invoke(new List<TowerData>(deck));
                Close();
                return;
            }
            SaveService.Profile.deck = DeckRules.ToIds(deck);
            SaveService.Save();
            StageSession.Deck = new List<TowerData>(deck);
            Saved?.Invoke();
            GameEvents.Track(GameEvents.DeckConfirm, "stage=" + (stage != null ? stage.stageNumber : 0) + " deck=" + string.Join("+", SaveService.Profile.deck));
            if (!startAfter) { Close(); return; }
            StageSession.Current = stage;
            SceneManager.LoadScene(SceneNames.Game);
        }

        void Refresh()
        {
            foreach (DeckCard c in cards) c.SetSelected(deck.Contains(c.Data));
            for (int i = 0; i < slotIcons.Length; i++)
            {
                TowerData t = i < deck.Count ? deck[i] : null;
                bool open = i < DeckRules.RequiredSize(roster);
                slotIcons[i].enabled = t != null;
                if (t != null)
                {
                    slotIcons[i].sprite = t.icon;
                    slotIcons[i].color = t.icon != null ? Color.white : t.placeholderColor;
                    slotIcons[i].preserveAspect = true;
                }
                slotLabels[i].text = t != null ? t.displayName : open ? "빈 칸" : "준비 중";
                slotLabels[i].color = t != null ? Color.white : new Color(0.6f, 0.56f, 0.66f);
            }
            int need = DeckRules.RequiredSize(roster);
            countText.text = deck.Count + " / " + need + (battle != null ? "  (지금 덱과 달라야 바꿀 수 있다)" : need < DeckRules.Size ? "  (새 타워가 완성되면 4칸)" : "");
            confirmButton.interactable = CanConfirm;
        }

        void ShowDetail(TowerData t)
        {
            if (t == null) { detailText.text = ""; return; }
            var sb = new StringBuilder();
            sb.Append("<size=120%><b>").Append(t.displayName).Append("</b></size>   ")
              .Append(t.role == TowerRole.Summon ? "소환형" : "공격형").Append(", ").Append(t.buildCost).Append(" 골드\n");
            if (!string.IsNullOrEmpty(t.description)) sb.Append(t.description.Trim()).Append('\n');
            if (t.role == TowerRole.Summon) sb.Append("<color=#C9B8E8>사거리 ").Append(t.range.ToString("0.#")).Append("칸, 동시에 ").Append(t.maxSummons).Append("마리까지</color>\n");
            else sb.Append("<color=#C9B8E8>사거리 ").Append(t.range.ToString("0.#")).Append("칸, ").Append(t.attackInterval.ToString("0.0#")).Append("초마다 피해 ").Append(t.damage)
                   .Append(t.ignoreArmor ? " (방어 무시)" : "").Append("</color>\n");
            if (t.HasEvolutions) sb.Append("<color=#FFD166>Lv3 진화: A ").Append(t.evolutionA.displayName).Append(" / B ").Append(t.evolutionB.displayName).Append("</color>\n");
            if (t.HasMod) sb.Append("<color=#ADE6EA>장비 개조 C: ").Append(t.equipmentMod.displayName).Append(" (").Append(t.modEquipment.displayName).Append(" ").Append(t.modCost).Append(EquipmentRules.IsUnlocked(SaveService.Profile, t) ? ", 해제됨" : ", 잠김").Append(")</color>\n");
            if (t.canSacrifice) sb.Append("<color=#FF9E8C>제물 가능: 이번 웨이브에만 강한 효과, 바친 타워는 이 스테이지에서 사라진다</color>\n");
            if (!DeckRules.IsPlayable(t)) sb.Append("<color=#D9A07A>준비 중: 그림과 동작을 만드는 중이라 아직 고를 수 없다</color>");
            detailText.text = sb.ToString().TrimEnd();
        }

        // 기획서 3.3: 적 병종, 약탈 가능 장비, 설치 슬롯 수, 추천 역할
        string StageInfo()
        {
            if (stage == null) return "";
            var humans = new List<HumanData>();
            foreach (WaveData w in stage.waves)
                foreach (SpawnGroup g in w.groups)
                    if (g.human != null && !humans.Contains(g.human)) humans.Add(g.human);
            int slots = stage.mapPrefab != null ? stage.mapPrefab.GetComponentsInChildren<BuildSlot>(true).Length : 0;
            var roles = new List<string>();
            if (humans.Any(h => h.armor > 0)) roles.Add("방어 무시 공격(방패병)");
            if (humans.Any(h => h.ranged)) roles.Add("빠른 처치(궁수)");
            if (humans.Any(h => !h.ranged)) roles.Add("길막과 둔화(근접 무리)");

            var sb = new StringBuilder();
            sb.Append("<size=115%><b>스테이지 ").Append(stage.stageNumber).Append(" : ").Append(stage.displayName).Append("</b></size>\n");
            sb.Append("적: ").Append(string.Join(", ", humans.Select(h => h.displayName))).Append('\n');
            sb.Append("약탈 장비: ").Append(stage.loot.Count > 0 ? string.Join(", ", stage.loot.Where(e => e != null).Select(e => e.displayName)) : "없음").Append('\n');
            sb.Append("타워 자리 ").Append(slots).Append("곳, 웨이브 ").Append(stage.waves.Count).Append(", 성 체력 ").Append(stage.castleHp).Append('\n');
            sb.Append("추천: ").Append(string.Join(" / ", roles));
            return sb.ToString();
        }
    }
}
