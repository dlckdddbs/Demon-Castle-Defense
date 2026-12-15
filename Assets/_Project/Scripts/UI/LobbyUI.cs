using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle
{
    // 로비 (기획서 1.1, 9.1, 11.1). 12/15 밤 사용자: 진짜 로비 = 두 화면.
    //   타이틀: 게임 제목, 게임 시작, 로그인 상태, 진행도
    //   스테이지 지도 (게임 시작을 누르면): 길을 따라 스테이지 깃발 5개, 위 막대(타이틀로, 계정, 마석, 상점),
    //     아래 막대(덱 편성, 봉인 해제, 마왕 연구, 역침공 + 고른 스테이지 정보, 출전 준비)
    // 출전 준비 → 덱 편성 화면에서 덱을 확정하면 바로 전투로. 전투에서 돌아오면 타이틀이 아니라 지도로.
    // 화면은 Tools > 로비 다시 만들기 (LobbyBuilder)가 만든다. 배경 그림은 임시 (StageTest 배경).
    public class LobbyUI : MonoBehaviour
    {
        public StageData[] stages = new StageData[0];
        public TowerData[] roster = new TowerData[0];   // 덱 편성 화면에 보일 전체 몬스터 타워
        public GeneralData[] generals = new GeneralData[0];   // 마왕 간부 (스테이지 보상 글에 쓴다)
        public Button startButton;
        public TMP_Text infoText;
        public TMP_Text versionText;

        [Header("화면 (12/15 밤): 타이틀 → 게임 시작 → 스테이지 지도")]
        public GameObject titleScreen;
        public GameObject mapScreen;
        public Button gameStartButton;
        public Button backToTitleButton;
        public TMP_Text titleUserText;     // 타이틀의 로그인 상태
        public TMP_Text progressText;      // 타이틀: 방어 성공 n / 5

        // 한 번 게임 시작을 누르면 전투에서 돌아와도 지도를 연다 (로그아웃·타이틀로 버튼이 끈다)
        static bool mapOpen;
        public bool MapShown => mapScreen != null && mapScreen.activeSelf;

        [Header("스테이지 카드")]
        public TMP_Text stageTitleText;
        public Image[] deckIcons = new Image[DeckRules.Size];
        public Button prevStageButton;     // 스테이지 고르기 (12/14). 12/15부터는 아래 스테이지 칸을 눌러 고른다 (화살표는 옛 씬 대비)
        public Button nextStageButton;

        // 스테이지 깃발 (12/15 밤, 지도 위 길을 따라 5개): 누르면 그 스테이지를 고른다.
        //   둥근 패에 대표 병종 그림(잠긴 곳은 그림자), 테두리 색 = 상태 (금색 방어 성공 / 빨강 도전 가능 / 회색 잠김),
        //   번호 메달, 아래 이름표(이름, 상태). 고른 깃발은 금빛 후광이 숨 쉬고, 다음에 할 스테이지 위에는 화살표가 통통 튄다
        [System.Serializable]
        public class StageNodeView
        {
            public Button button;
            public GameObject selectedFrame;
            public CanvasGroup group;
            public Image portrait;
            public Image ring;
            public RectTransform nextMarker;
            public TMP_Text numberText, nameText, stateText;
            public Image[] pips = new Image[0];
        }
        public StageNodeView[] stageNodes = new StageNodeView[0];
        public HumanData[] stagePosters = new HumanData[0];   // 스테이지 칸 그림 (LobbyBuilder가 넣는다, 스테이지 순)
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
        TMP_Text startLabel;
        Image startImage;
        Color startBaseColor = Color.white;
        static readonly Color LockedButton = new Color(0.24f, 0.22f, 0.28f, 1f);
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
            // 방금 지켜 낸 스테이지에서 돌아왔으면 다음 스테이지를 골라 둔다
            if (StageSession.JustCleared && StageSession.Current != null)
            {
                for (int i = 0; i < stages.Length - 1; i++)
                    if (stages[i] != null && stages[i].stageNumber == StageSession.Current.stageNumber) selected = i + 1;
                StageSession.JustCleared = false;
            }
            if (StageSession.JustCleared) mapOpen = true;
            if (gameStartButton) gameStartButton.onClick.AddListener(() => ShowMap(true));
            if (backToTitleButton) backToTitleButton.onClick.AddListener(() => ShowMap(false));
            ShowMap(mapOpen || titleScreen == null);
            if (prevStageButton) prevStageButton.onClick.AddListener(() => SelectStage(selected - 1));
            if (nextStageButton) nextStageButton.onClick.AddListener(() => SelectStage(selected + 1));
            for (int i = 0; i < stageNodes.Length; i++)
            {
                int index = i;
                if (stageNodes[i] != null && stageNodes[i].button) stageNodes[i].button.onClick.AddListener(() => SelectStage(index));
            }
            startButton.onClick.AddListener(() => OpenDeck(true));
            // 12/16 아이콘 (UIIcons): 아래 메뉴 4개, 마석 상점, 보유 마석
            UIIcons.AddToButton(deckButton, "Cards", 34f, 6f);
            UIIcons.AddToButton(warehouseButton, "Unlock", 32f, 7f);
            UIIcons.AddToButton(researchButton, "Book", 34f, 6f);
            UIIcons.AddToButton(invasionButton, "Sword", 32f, 7f);
            UIIcons.AddToButton(shopButton, "Shop", 28f, 5f);
            UIIcons.AddBeforeText(gemsText, "Gem", 26f);
            // 12/16 점검 "스테이지 카드 글자가 작다": 이름 16 → 20, 상태 13 → 16 (이름판도 그만큼 크게)
            foreach (var node in stageNodes)
            {
                if (node == null || node.nameText == null) continue;
                ((RectTransform)node.nameText.transform.parent).sizeDelta = new Vector2(176f, 52f);
                node.nameText.rectTransform.sizeDelta = new Vector2(170f, 28f);
                node.nameText.fontSizeMin = 14f;
                node.nameText.fontSizeMax = 20f;
                if (node.stateText != null) { node.stateText.fontSize = 16f; node.stateText.rectTransform.sizeDelta = new Vector2(170f, 22f); }
            }
            // 잠긴 스테이지에서는 출전 버튼이 확실히 꺼져 보이게: 틴트는 버튼 바탕색에 곱해져서(회색 x 빨강 = 어두운 빨강)
            // 회색이 안 나왔다. 그래서 바탕색 자체를 바꾸고, 꺼짐 틴트는 흰색(=그대로)으로 둔다
            var startColors = startButton.colors;
            startColors.disabledColor = Color.white;
            startButton.colors = startColors;
            startImage = startButton.targetGraphic as Image;
            if (startImage) startBaseColor = startImage.color;
            startLabel = startButton.GetComponentInChildren<TMP_Text>();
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
            if (shopButton) shopButton.onClick.AddListener(() => ShopOverlay.Open(null, roster));   // roster: 마석으로 살 장비 종류
            if (logoutButton) logoutButton.onClick.AddListener(Logout);
            if (deckPanel) { deckPanel.Saved += Refresh; deckPanel.gameObject.SetActive(false); }
            if (modPanel) { modPanel.Changed += Refresh; modPanel.gameObject.SetActive(false); }
            SaveService.ProfileChanged += Refresh;
            Refresh();
        }

        public void ShowMap(bool map)
        {
            mapOpen = map;
            if (titleScreen) titleScreen.SetActive(!map);
            if (mapScreen) mapScreen.SetActive(map);
        }

        // 고른 깃발 후광이 숨 쉬고, 다음 스테이지 화살표가 위아래로 튄다
        void Update()
        {
            if (!MapShown) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < stageNodes.Length; i++)
            {
                StageNodeView node = stageNodes[i];
                if (node == null) continue;
                if (node.selectedFrame && node.selectedFrame.activeSelf)
                {
                    // 후광(첫 자식)만 숨 쉰다 (이름표 금테는 그대로)
                    Transform glow = node.selectedFrame.transform.childCount > 0 ? node.selectedFrame.transform.GetChild(0) : node.selectedFrame.transform;
                    glow.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(t * 4f));
                }
                if (node.nextMarker && node.nextMarker.gameObject.activeSelf)
                    node.nextMarker.anchoredPosition = new Vector2(0f, NextMarkerY + 5f * Mathf.Sin(t * 5f));
            }
        }

        public const float NextMarkerY = 58f;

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
            string facts = stage == null ? "" : "웨이브 " + stage.waves.Count + "  |  성 체력 " + stage.castleHp + "  |  인간 체력 x" + stage.humanHpScale.ToString("0.#");
            infoText.text = state + (reward != "" ? "  <color=#FFD166>보상: " + reward + "</color>" : "") + (facts != "" ? "\n<size=85%><color=#B8AFC4>" + facts + "</color></size>" : "");
            startButton.interactable = unlocked;
            if (startLabel) startLabel.text = unlocked ? "출전 준비" : "잠김";
            if (startImage) startImage.color = unlocked ? startBaseColor : LockedButton;
            if (startLabel) startLabel.color = unlocked ? Color.white : LockedText;
            // 버튼 색 전환(0.1초 페이드)을 기다리지 않고 바로 (스테이지 칸을 빠르게 넘길 때도 색이 맞게)
            if (startButton.targetGraphic)
                startButton.targetGraphic.CrossFadeColor(startButton.colors.normalColor * startButton.colors.colorMultiplier, 0f, true, true);
            if (prevStageButton) prevStageButton.interactable = selected > 0;
            if (nextStageButton) nextStageButton.interactable = selected < stages.Length - 1;
            RefreshNodes(profile);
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
            if (titleUserText) titleUserText.text = AuthService.LoggedIn ? AuthService.Name + " 님으로 플레이 중" : "로그인 안 함 (이 기기에만 저장)";
            if (progressText)
            {
                int done = 0;
                foreach (StageData s in stages) if (s != null && profile.IsCleared(s.stageNumber)) done++;
                progressText.text = "방어 성공  " + done + " / " + stages.Length + "      마석  " + profile.gems;
            }
            if (gemsText) gemsText.text = "마석 " + profile.gems;
            if (warehouseLabel)
            {
                // 12/15 밤: 지도 아래 막대의 좁은 버튼이라 장비 수 대신 "지금 풀 수 있는 개수"만
                int ready = 0;
                foreach (TowerData t in roster) if (EquipmentRules.CanUnlockInLobby(profile, t)) ready++;
                warehouseLabel.text = "봉인 해제\n<size=62%><color=" + (ready > 0 ? "#9BE7A0>" + ready + "개 풀 수 있다" : "#B8AFC4>장비 개조") + "</color></size>";
            }
            if (logoutButton) logoutButton.gameObject.SetActive(AuthService.LoggedIn);
        }

        static readonly Color PipOn = new Color(0.93f, 0.36f, 0.3f, 1f);
        static readonly Color PipOff = new Color(1f, 1f, 1f, 0.14f);
        static readonly Color LockedText = new Color(0.56f, 0.52f, 0.62f, 1f);

        void RefreshNodes(PlayerProfile profile)
        {
            for (int i = 0; i < stageNodes.Length; i++)
            {
                StageNodeView node = stageNodes[i];
                if (node == null) continue;
                StageData s = i < stages.Length ? stages[i] : null;
                if (node.button) node.button.gameObject.SetActive(s != null);
                if (s == null) continue;
                bool open = IsUnlocked(s, profile);
                bool cleared = profile.IsCleared(s.stageNumber);
                if (node.selectedFrame) node.selectedFrame.SetActive(i == SelectedIndex);
                // 잠긴 칸도 상자는 불투명하게 두고(뒤 배경이 비치면 깨져 보인다) 글자·그림만 어둡게
                if (node.group) node.group.alpha = 1f;
                if (node.numberText) node.numberText.color = open ? Color.white : LockedText;
                if (node.nameText) node.nameText.color = open ? Color.white : LockedText;
                if (node.nameText) node.nameText.text = s.displayName;
                if (node.stateText)
                    node.stateText.text = cleared ? "<color=#FFD166>방어 성공</color>"
                        : open ? "<color=#9BE7A0>도전 가능</color>" : "<color=#9A90A8>잠김</color>";
                if (node.ring) node.ring.color = cleared ? RingCleared : open ? RingOpen : RingLocked;
                if (node.numberText) node.numberText.text = s.stageNumber.ToString();
                // 다음에 할 스테이지 = 열렸지만 아직 못 지킨 첫 스테이지
                if (node.nextMarker) node.nextMarker.gameObject.SetActive(open && !cleared && i == NextStageIndex(profile));
                for (int p = 0; p < node.pips.Length; p++)
                    if (node.pips[p]) node.pips[p].color = p < s.stageNumber ? PipOn : PipOff;
                if (node.portrait)
                {
                    Sprite art = Poster(i);
                    node.portrait.enabled = art != null;
                    node.portrait.sprite = art;
                    // 잠긴 스테이지는 대표 병종을 그림자로만 보여 준다
                    node.portrait.color = open ? Color.white : new Color(0.16f, 0.12f, 0.22f, 1f);
                }
            }
        }

        static readonly Color RingCleared = new Color(0.98f, 0.78f, 0.3f, 1f);
        static readonly Color RingOpen = new Color(0.86f, 0.3f, 0.24f, 1f);
        static readonly Color RingLocked = new Color(0.36f, 0.33f, 0.4f, 1f);

        int NextStageIndex(PlayerProfile profile)
        {
            for (int i = 0; i < stages.Length; i++)
                if (stages[i] != null && IsUnlocked(stages[i], profile) && !profile.IsCleared(stages[i].stageNumber)) return i;
            return -1;
        }

        Sprite Poster(int index)
        {
            HumanData h = stagePosters != null && index < stagePosters.Length ? stagePosters[index] : null;
            if (h == null) return null;
            SpriteAnimData anim = h.idle != null && h.idle.frames != null && h.idle.frames.Length > 0 ? h.idle : h.walk;
            return anim != null && anim.frames != null && anim.frames.Length > 0 ? anim.frames[0] : null;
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
            mapOpen = false;
            AuthService.Logout();
            SceneManager.LoadScene(SceneNames.Login);
        }
    }
}
