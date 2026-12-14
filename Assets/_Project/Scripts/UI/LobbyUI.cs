using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle
{
    // 로비 (기획서 1.1, 9.1, 11.1): 계정(손님, 마석, 상점, 로그아웃), 스테이지 카드(기록, 지금 덱), 메뉴(덱 편성, 봉인 해제, 마왕 연구).
    // 출전 준비 → 덱 편성 화면에서 덱을 확정하면 바로 전투로. 봉인 해제 = 보유 장비로 장비 개조를 푸는 화면 (v2.2). 마왕 연구는 아직 준비 중.
    // 화면은 Tools > 로비 다시 만들기 (LobbyBuilder)가 만든다.
    public class LobbyUI : MonoBehaviour
    {
        public StageData[] stages = new StageData[0];
        public TowerData[] roster = new TowerData[0];   // 덱 편성 화면에 보일 전체 몬스터 타워
        public GeneralData[] generals = new GeneralData[0];   // 마왕 간부 (스테이지 보상 글에 쓴다)
        public Button startButton;
        public TMP_Text infoText;
        public TMP_Text versionText;

        [Header("스테이지 카드")]
        public TMP_Text stageTitleText;
        public Image[] deckIcons = new Image[DeckRules.Size];
        public Button prevStageButton;     // 스테이지 고르기 (12/14)
        public Button nextStageButton;

        [Header("메뉴")]
        public Button deckButton;
        public Button warehouseButton;
        public Button researchButton;
        public Button invasionButton;      // 역침공: 준비 중 (누르면 설명 창)
        public GameObject invasionPopup;
        public DeckPanel deckPanel;
        public ModPanel modPanel;          // 봉인 해제 (장비 개조, 기획서 v2.2)
        public TMP_Text warehouseLabel;    // 봉인 해제 버튼 글자 (보유 장비 수를 같이 보여 준다)

        [Header("계정")]
        public TMP_Text userText;
        public TMP_Text gemsText;
        public Button shopButton;
        public Button logoutButton;

        // 고른 스테이지 (전투에서 돌아와도 그대로). 처음에는 열린 스테이지 중 가장 뒤
        static int selected = -1;
        StageData Stage => stages.Length > 0 ? stages[Mathf.Clamp(selected, 0, stages.Length - 1)] : null;
        public int SelectedIndex => Mathf.Clamp(selected, 0, Mathf.Max(0, stages.Length - 1));

        // 스테이지 1은 늘 열려 있고, 나머지는 앞 스테이지를 지켜 내면 열린다
        public static bool IsUnlocked(StageData stage, PlayerProfile profile) =>
            stage != null && (stage.stageNumber <= 1 || profile.IsCleared(stage.stageNumber - 1));

        public void SelectStage(int index)
        {
            if (stages.Length == 0) return;
            selected = Mathf.Clamp(index, 0, stages.Length - 1);
            Refresh();
        }

        void Start()
        {
            GameSpeed.ResetAll();
            versionText.text = "v" + Application.version;
            if (selected < 0 || selected >= stages.Length)
            {
                selected = 0;
                for (int i = 0; i < stages.Length; i++)
                    if (IsUnlocked(stages[i], SaveService.Profile)) selected = i;
            }
            if (prevStageButton) prevStageButton.onClick.AddListener(() => SelectStage(selected - 1));
            if (nextStageButton) nextStageButton.onClick.AddListener(() => SelectStage(selected + 1));
            startButton.onClick.AddListener(() => OpenDeck(true));
            if (deckButton) deckButton.onClick.AddListener(() => OpenDeck(false));
            if (warehouseButton) { warehouseButton.interactable = modPanel != null; warehouseButton.onClick.AddListener(OpenMods); }
            if (researchButton) researchButton.onClick.AddListener(() => ResearchOverlay.Open(roster));   // 마왕 연구 (12/14)
            ResearchOverlay.Changed += Refresh;
            if (invasionButton && invasionPopup)
            {
                invasionButton.onClick.AddListener(() => invasionPopup.SetActive(true));
                Button close = invasionPopup.transform.Find("Box/Close")?.GetComponent<Button>();
                if (close) close.onClick.AddListener(() => invasionPopup.SetActive(false));
                invasionPopup.SetActive(false);
            }
            if (shopButton) shopButton.onClick.AddListener(() => ShopOverlay.Open());
            if (logoutButton) logoutButton.onClick.AddListener(Logout);
            if (deckPanel) { deckPanel.Saved += Refresh; deckPanel.gameObject.SetActive(false); }
            if (modPanel) { modPanel.Changed += Refresh; modPanel.gameObject.SetActive(false); }
            SaveService.ProfileChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            SaveService.ProfileChanged -= Refresh;
            ResearchOverlay.Changed -= Refresh;
        }

        // 처음 클리어 보상 글 (간부: GeneralData.unlockStage)
        string StageRewardText(StageData stage)
        {
            if (stage == null) return "";
            var names = new System.Collections.Generic.List<string>();
            if (generals != null)
                foreach (GeneralData g in generals)
                    if (g != null && g.unlockStage == stage.stageNumber) names.Add("간부 " + g.displayName);
            return string.Join(", ", names);
        }

        public void OpenMods() { if (modPanel) modPanel.Open(roster); }

        public void OpenDeck(bool startAfter)
        {
            if (deckPanel == null) { Play(); return; }
            deckPanel.Open(Stage, roster, startAfter);
        }

        void Refresh()
        {
            PlayerProfile profile = SaveService.Profile;
            StageData stage = Stage;
            bool unlocked = IsUnlocked(stage, profile);
            if (stageTitleText && stage != null)
                stageTitleText.text = "스테이지 " + stage.stageNumber + " : " + stage.displayName + (unlocked ? "" : "  <size=70%><color=#B8AFC4>(잠김)</color></size>");
            string state = stage == null ? "" : !unlocked ? "스테이지 " + (stage.stageNumber - 1) + "을 지켜 내면 열린다"
                : profile.IsCleared(stage.stageNumber) ? "방어 성공 기록 있음, 다시 도전할 수 있다"
                : "아직 지켜 내지 못한 스테이지";
            string reward = StageRewardText(stage);
            infoText.text = state + (reward != "" ? "  <color=#FFD166>보상: " + reward + "</color>" : "");
            startButton.interactable = unlocked;
            if (prevStageButton) prevStageButton.interactable = selected > 0;
            if (nextStageButton) nextStageButton.interactable = selected < stages.Length - 1;
            var deck = DeckRules.FromIds(profile.deck, stage, roster);
            for (int i = 0; i < deckIcons.Length; i++)
            {
                if (deckIcons[i] == null) continue;
                TowerData t = i < deck.Count ? deck[i] : null;
                deckIcons[i].enabled = t != null;
                if (t == null) continue;
                deckIcons[i].sprite = t.icon;
                deckIcons[i].color = t.icon != null ? Color.white : t.placeholderColor;
                deckIcons[i].preserveAspect = true;
            }
            if (userText) userText.text = AuthService.LoggedIn ? AuthService.Name : "로그인 안 함 (이 기기에만 저장)";
            if (gemsText) gemsText.text = "마석 " + profile.gems;
            if (warehouseLabel)
            {
                var items = EquipmentRules.UsedBy(roster);
                // 장비가 4종(방패·검·활·총)이라 "/15"는 빼고 개수만 (버튼 두 줄 안에)
                string stock = items.Count == 0 ? "" : string.Join(", ", items.ConvertAll(e => e.displayName + " " + EquipmentRules.Count(profile, e.id)));
                warehouseLabel.text = "봉인 해제\n<size=62%><color=#B8AFC4>" + stock + "</color></size>";
            }
            if (logoutButton) logoutButton.gameObject.SetActive(AuthService.LoggedIn);
        }

        // 덱 화면이 없을 때(예전 씬) 대비: 저장된 덱으로 바로 출전
        void Play()
        {
            StageSession.Current = Stage;
            StageSession.Deck = DeckRules.FromIds(SaveService.Profile.deck, Stage, roster);
            SceneManager.LoadScene(SceneNames.Game);
        }

        void Logout()
        {
            AuthService.Logout();
            SceneManager.LoadScene(SceneNames.Login);
        }
    }
}
