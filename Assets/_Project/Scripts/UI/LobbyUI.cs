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
        public Button startButton;
        public TMP_Text infoText;
        public TMP_Text versionText;

        [Header("스테이지 카드")]
        public TMP_Text stageTitleText;
        public Image[] deckIcons = new Image[DeckRules.Size];

        [Header("메뉴")]
        public Button deckButton;
        public Button warehouseButton;
        public Button researchButton;
        public DeckPanel deckPanel;
        public ModPanel modPanel;          // 봉인 해제 (장비 개조, 기획서 v2.2)
        public TMP_Text warehouseLabel;    // 봉인 해제 버튼 글자 (보유 장비 수를 같이 보여 준다)

        [Header("계정")]
        public TMP_Text userText;
        public TMP_Text gemsText;
        public Button shopButton;
        public Button logoutButton;

        StageData Stage => stages.Length > 0 ? stages[0] : null;

        void Start()
        {
            GameSpeed.ResetAll();
            versionText.text = "v" + Application.version;
            startButton.onClick.AddListener(() => OpenDeck(true));
            if (deckButton) deckButton.onClick.AddListener(() => OpenDeck(false));
            if (warehouseButton) { warehouseButton.interactable = modPanel != null; warehouseButton.onClick.AddListener(OpenMods); }
            if (researchButton) researchButton.interactable = false;     // 준비 중 (마왕 연구 작업 때)
            if (shopButton) shopButton.onClick.AddListener(() => ShopOverlay.Open());
            if (logoutButton) logoutButton.onClick.AddListener(Logout);
            if (deckPanel) { deckPanel.Saved += Refresh; deckPanel.gameObject.SetActive(false); }
            if (modPanel) { modPanel.Changed += Refresh; modPanel.gameObject.SetActive(false); }
            SaveService.ProfileChanged += Refresh;
            Refresh();
        }

        void OnDestroy() => SaveService.ProfileChanged -= Refresh;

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
            if (stageTitleText && stage != null) stageTitleText.text = "스테이지 " + stage.stageNumber + " : " + stage.displayName;
            infoText.text = stage != null && profile.IsCleared(stage.stageNumber)
                ? "방어 성공 기록 있음, 다시 도전할 수 있다"
                : "아직 지켜 내지 못한 스테이지";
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
                string stock = items.Count == 0 ? "" : string.Join(", ", items.ConvertAll(e => e.displayName + " " + EquipmentRules.Count(profile, e.id) + "/" + EquipmentRules.Cap));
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
