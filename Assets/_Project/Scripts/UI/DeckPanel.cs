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

        [Header("마왕 간부 (기획서 v2.3 8장)")]
        public GeneralData[] generals = new GeneralData[0];
        public Button generalButton;       // 누를 때마다 열린 간부를 차례로 (없음 포함)
        public Image generalIcon;
        public TMP_Text generalLabel;
        public GeneralData SelectedGeneral => general;
        GeneralData general;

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
            if (generalButton) generalButton.onClick.AddListener(NextGeneral);
            cardTemplate.gameObject.SetActive(false);
        }

        public void Open(StageData stageData, IList<TowerData> towers, bool startWhenConfirmed)
        {
            UIKit.MakeOpaque(transform);
            battle = null;
            stage = stageData;
            roster = towers.Where(t => t != null).ToList();
            startAfter = startWhenConfirmed;
            BuildCards();
            deck = DeckRules.FromIds(SaveService.Profile.deck, stage, roster);
            titleText.text = startAfter ? "출전 준비 : 방어 덱 편성" : "방어 덱 편성";
            confirmLabel.text = startAfter ? "출전!" : "저장";
            // 12/15 사용자: 시너지 설명을 덱 편성에 둔다 → 오른쪽 위 칸은 시너지, 스테이지 설명은 제목 옆 한 줄 + 아래 설명 칸(처음 열 때, 추천 덱 누를 때)
            SetHint(StageLine());
            gameObject.SetActive(true);
            detailText.text = StageInfo();
            general = FindUnlocked(SaveService.Profile.general);
            if (generalButton) generalButton.gameObject.SetActive(generals != null && generals.Length > 0);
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
            if (battle == null) detailText.text = StageInfo();   // 추천 이유 (스테이지 적에 맞춘 역할)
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
            UIKit.MakeOpaque(transform);
            battle = stageManager;
            stage = stageManager.Stage;
            roster = towers.Where(t => t != null).ToList();
            startAfter = false;
            BuildCards();
            deck = new List<TowerData>(stageManager.Towers);
            titleText.text = "덱 바꾸기 (남은 " + stageManager.DeckChangesLeft + "번)";
            confirmLabel.text = "바꾸기";
            SetHint(NextWaveLine());
            gameObject.SetActive(true);
            detailText.text = NextWaveInfo();
            if (generalButton) generalButton.gameObject.SetActive(false);   // 간부는 판 도중에 못 바꾼다
            Refresh();
        }

        string NextWaveInfo()
        {
            WaveData next = battle.NextWave;
            var sb = new StringBuilder();
            sb.Append("<size=115%><b>다음 웨이브 ").Append(battle.WaveIndex + 1).Append(" / ").Append(battle.WaveCount).Append("</b></size>\n");
            if (next != null)
            {
                sb.Append("적: ").Append(WaveEnemies(next)).Append('\n');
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
            SaveService.Profile.general = general != null ? general.id : "";   // 저장 전에 (12/14)
            SaveService.Save();
            StageSession.Deck = new List<TowerData>(deck);
            StageSession.General = general;
            Saved?.Invoke();
            GameEvents.Track(GameEvents.DeckConfirm, "stage=" + (stage != null ? stage.stageNumber : 0) + " deck=" + string.Join("+", SaveService.Profile.deck) + " general=" + SaveService.Profile.general);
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
            // 12/15: 확정 버튼이 꺼진 진짜 이유를 보여 준다 (덜 골랐는데 "지금 덱과 달라야"라고 나와서 헷갈렸다)
            string why = "";
            if (deck.Count < need) why = "  (" + (need - deck.Count) + "개 더 고르기)";
            else if (battle != null && SameAs(battle.Towers)) why = "  (지금 덱과 달라야 바꿀 수 있다)";
            else if (battle == null && need < DeckRules.Size) why = "  (새 타워가 완성되면 4칸)";
            countText.text = deck.Count + " / " + need + why;
            stageInfoText.text = SynergyBox();
            RefreshGeneral();
            confirmButton.interactable = CanConfirm;
        }

        void ShowDetail(TowerData t)
        {
            if (t == null) { detailText.text = ""; return; }
            var sb = new StringBuilder();
            sb.Append("<size=120%><b>").Append(t.displayName).Append("</b></size>   ")
              .Append(t.RoleLabel).Append(", ").Append(t.buildCost).Append(" 골드\n");
            if (!string.IsNullOrEmpty(t.description)) sb.Append(t.description.Trim()).Append('\n');
            if (t.role == TowerRole.Special) sb.Append("<color=#C9B8E8>사거리 ").Append(t.range.ToString("0.#")).Append("칸, ").Append(t.attackInterval.ToString("0.#")).Append("초마다 고치, 최대 ").Append(t.maxSummons).Append("개</color>\n");
            else if (t.role == TowerRole.Summon) sb.Append("<color=#C9B8E8>사거리 ").Append(t.range.ToString("0.#")).Append("칸, 동시에 ").Append(t.maxSummons).Append("마리까지</color>\n");
            else sb.Append("<color=#C9B8E8>사거리 ").Append(t.range.ToString("0.#")).Append("칸, ").Append(t.attackInterval.ToString("0.0#")).Append("초마다 피해 ").Append(t.damage)
                   .Append(t.ignoreArmor ? " (방어 무시)" : "").Append("</color>\n");
            if (t.HasEvolutions) sb.Append("<color=#FFD166>Lv3 진화: A ").Append(t.evolutionA.displayName).Append(" / B ").Append(t.evolutionB.displayName).Append("</color>\n");
            if (t.HasMod) sb.Append("<color=#ADE6EA>장비 개조 C: ").Append(t.equipmentMod.displayName).Append(" (").Append(t.modEquipment.displayName).Append(" ").Append(t.modCost).Append(EquipmentRules.IsUnlocked(SaveService.Profile, t) ? ", 해제됨" : ", 잠김").Append(")</color>\n");
            foreach (Buffs.SynergyInfo s in Buffs.Synergies)
                if (s.towerA == t.id || s.towerB == t.id) sb.Append("<color=#FFD166>시너지 ").Append(s.name).Append(": ").Append(s.effect).Append("</color>\n");
            if (t.SacrificeReady) sb.Append("<color=#FF9E8C>제물 " + t.prefab.SacrificeName + ": 웨이브 중에 바치면 그 웨이브에만 강한 효과, 바친 타워는 사라진다</color>\n");
            if (!DeckRules.IsPlayable(t)) sb.Append("<color=#D9A07A>준비 중: 그림과 동작을 만드는 중이라 아직 고를 수 없다</color>");
            detailText.text = sb.ToString().TrimEnd();
        }

        // 기획서 3.3: 적 병종, 약탈 가능 장비, 설치 슬롯 수, 추천 역할
        // ---------- 마왕 간부 ----------

        public static bool IsGeneralUnlocked(GeneralData g) => g != null && SaveService.Profile.IsCleared(g.unlockStage);

        GeneralData FindUnlocked(string id)
        {
            if (generals == null || string.IsNullOrEmpty(id)) return null;
            foreach (GeneralData g in generals)
                if (g != null && g.id == id && IsGeneralUnlocked(g)) return g;
            return null;
        }

        // 없음 → 열린 간부 차례로 → 없음
        public void NextGeneral()
        {
            if (generals == null || generals.Length == 0) return;
            int start = general == null ? -1 : System.Array.IndexOf(generals, general);
            GeneralData next = null;
            for (int i = start + 1; i < generals.Length; i++)
                if (IsGeneralUnlocked(generals[i])) { next = generals[i]; break; }
            general = next;
            ShowGeneralDetail();
            Refresh();
        }

        void RefreshGeneral()
        {
            if (generalButton == null) return;
            if (generalIcon)
            {
                generalIcon.enabled = general != null;
                if (general != null)
                {
                    generalIcon.sprite = general.icon != null ? general.icon : generalIcon.sprite;
                    generalIcon.color = general.icon != null ? Color.white : general.placeholderColor;
                }
            }
            int open = generals == null ? 0 : generals.Count(IsGeneralUnlocked);
            if (generalLabel) generalLabel.text = general != null ? general.displayName
                : open == 0 ? "<color=#8F86A0>간부 잠김</color>" : "간부 없음";
        }

        void ShowGeneralDetail()
        {
            var sb = new StringBuilder();
            if (general == null)
            {
                sb.Append("<size=120%><b>마왕 간부</b></size>\n");
                sb.Append(GeneralData.BattleEnabled
                    ? "한 판에 1명을 데려가 준비 시간에 빈 타워 자리에 세운다 (골드 0). 준비 시간에는 거두었다 다시 세워 옮길 수 있다.\n"
                    : "마왕 간부를 덱에 편성하고 저장할 수 있다.\n");
            }
            else
            {
                sb.Append("<size=120%><b>").Append(general.displayName).Append("</b></size>   마왕 간부\n");
                if (!string.IsNullOrEmpty(general.description)) sb.Append(general.description.Trim()).Append('\n');
                sb.Append("<color=#C9B8E8>").Append(general.EffectText).Append("</color>\n");
            }
            if (!GeneralData.BattleEnabled) sb.Append("<color=#EBC58B>현재 전투에서는 간부를 사용할 수 없다.</color>\n");
            if (generals != null)
                foreach (GeneralData g in generals)
                    if (g != null && !IsGeneralUnlocked(g))
                        sb.Append("<color=#8F86A0>").Append(g.displayName).Append(": 스테이지 ").Append(g.unlockStage).Append("을 지켜 내면 열린다</color>\n");
            detailText.text = sb.ToString().TrimEnd();
        }

        // 12/15 시너지 칸 (기획서 v2.3 9장): 시너지 4개를 모두 보여 주고, 고른 덱으로 켜지는 것은 금색 + "켜짐",
        //   한 타워만 있는 것은 연보라(짝이 되는 타워를 넣으면 켤 수 있다), 없는 것은 회색
        string SynergyBox()
        {
            // 칸 높이 176에 9줄 (제목 + 시너지 4개 x 2줄): 글자 크기를 칸에 맞춘다
            stageInfoText.enableAutoSizing = true;
            stageInfoText.fontSizeMin = 11f;
            stageInfoText.fontSizeMax = 16f;
            stageInfoText.lineSpacing = -4f;
            var ids = new HashSet<string>(deck.Where(d => d != null).Select(d => d.id));
            var sb = new StringBuilder();
            // 12/15 밤 사용자: 덱에 두 타워가 있으면 전투 시작부터 켜진다 (짓지 않아도). 전투 중 알림은 없다
            sb.Append("<b>시너지</b>  <size=80%><color=#A89CB8>두 타워가 덱에 있으면 전투 내내 켜진다</color></size>\n");
            foreach (Buffs.SynergyInfo s in Buffs.Synergies)
            {
                int have = (ids.Contains(s.towerA) ? 1 : 0) + (ids.Contains(s.towerB) ? 1 : 0);
                string nameColor = have == 2 ? "#FFD166" : have == 1 ? "#D9C8F0" : "#8F86A0";
                string textColor = have == 2 ? "#F2ECF8" : have == 1 ? "#B8AACB" : "#7A7088";
                sb.Append("<color=").Append(nameColor).Append(">").Append(s.name).Append("</color>  <size=85%><color=").Append(textColor).Append(">")
                  .Append(TowerName(s.towerA)).Append(" + ").Append(TowerName(s.towerB)).Append("</color></size>")
                  .Append(have == 2 ? "  <size=85%><color=#9BE7A0>켜짐</color></size>\n" : "\n");
                sb.Append("<size=85%><color=").Append(textColor).Append(">  ").Append(s.effect).Append("</color></size>\n");
            }
            return sb.ToString().TrimEnd();
        }

        string TowerName(string id)
        {
            TowerData t = roster != null ? roster.FirstOrDefault(r => r != null && r.id == id) : null;
            return t != null ? t.displayName : id;
        }

        // 제목 옆 한 줄 (예전 "카드를 눌러 고르거나 뺀다" 자리)
        TMP_Text hint;
        void SetHint(string text)
        {
            if (hint == null && titleText != null)
            {
                Transform h = titleText.transform.parent.Find("Hint");
                if (h != null) hint = h.GetComponent<TMP_Text>();
                if (hint != null)
                {
                    hint.enableAutoSizing = true;
                    hint.fontSizeMin = 12f;
                    hint.fontSizeMax = 17f;
                    hint.textWrappingMode = TextWrappingModes.NoWrap;
                }
            }
            if (hint != null) hint.text = text;
        }

        string StageLine()
        {
            if (stage == null) return "";
            var humans = new List<string>();
            foreach (WaveData w in stage.waves)
                foreach (SpawnGroup g in w.groups)
                    if (g.human != null && !humans.Contains(g.human.displayName)) humans.Add(g.human.displayName);
            string loot = stage.loot.Count > 0 ? string.Join(", ", stage.loot.Where(e => e != null).Select(e => e.displayName)) : "없음";
            return "<color=#E8E0F0>스테이지 " + stage.stageNumber + " " + stage.displayName + "</color>   적: " + string.Join(", ", humans) + "   장비: " + loot;
        }

        string NextWaveLine()
        {
            WaveData next = battle != null ? battle.NextWave : null;
            if (next == null) return "";
            return "<color=#E8E0F0>다음 웨이브 " + (battle.WaveIndex + 1) + " / " + battle.WaveCount + "</color>   적: " + WaveEnemies(next);
        }

        static string WaveEnemies(WaveData wave) => string.Join(", ", wave.groups
            .Where(g => g.human != null && g.count > 0)
            .GroupBy(g => g.human)
            .Select(group => group.Key.displayName + " " + group.Sum(g => g.count)));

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
            sb.Append("타워 자리 ").Append(slots).Append("곳, 웨이브 ").Append(stage.waves.Count).Append(", 성 체력 ").Append(stage.castleHp)
              .Append(stage.humanHpScale > 1.01f ? ", 인간 체력 x" + stage.humanHpScale.ToString("0.0#") : "").Append('\n');
            sb.Append("추천: ").Append(string.Join(" / ", roles));
            return sb.ToString();
        }
    }
}
