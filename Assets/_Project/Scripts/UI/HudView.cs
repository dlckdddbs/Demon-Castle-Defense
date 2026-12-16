using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 상단 바(성 체력, 골드, 장비 가방, 웨이브, 일시정지, 배속)와 침공 시작 버튼 (기획서 11.1 전투 HUD)
    public class HudView : MonoBehaviour
    {
        public TMP_Text castleText;
        public TMP_Text goldText;
        public TMP_Text lootText;
        public TMP_Text waveText;

        public Button pauseButton;
        public TMP_Text pauseLabel;
        public Button speed1Button;
        public Button speed2Button;
        public Image speed1Background;
        public Image speed2Background;

        public Button nextWaveButton;
        public TMP_Text nextWaveLabel;

        public ResultPanel resultPanel;
        public RevivePanel revivePanel;
        public PausePanel pausePanel;

        [Header("보상형 광고: 준비 시간에 골드 +100 (판당 1회)")]
        public Button goldAdButton;

        Image pauseIcon;
        public Color speedOn = new Color(0.93f, 0.71f, 0.25f);
        public Color speedOff = new Color(0.35f, 0.27f, 0.22f);

        StageManager stage;
        static HudView instance;
        BattleBanner banner;   // 12/15 웨이브·승리·패배·시너지 알림 띠
        bool resultQueued;
        float lootPulse;

        // 떨어진 장비가 날아갈 곳 = 위쪽 바 장비 글자의 앞쪽 (월드 좌표)
        public static bool TryGetLootWorldPoint(out Vector3 world)
        {
            world = Vector3.zero;
            Camera cam = Camera.main;
            if (instance == null || instance.lootText == null || cam == null) return false;
            RectTransform rt = instance.lootText.rectTransform;
            Canvas canvas = instance.lootText.canvas;
            Camera uiCam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector3 local = new Vector3(rt.rect.xMin + 28f, rt.rect.center.y, 0f);
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCam, rt.TransformPoint(local));
            world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            world.z = 0f;
            return true;
        }

        // 장비가 도착하면 장비 글자가 잠깐 커졌다 돌아온다
        public static void PulseLoot() { if (instance != null) instance.lootPulse = 0.22f; }

        void Awake() => instance = this;

        void Start()
        {
            stage = StageManager.Instance;
            stage.Changed += Refresh;
            GameSpeed.Changed += RefreshSpeed;

            Canvas rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
            if (pausePanel == null) pausePanel = PausePanel.Create(rootCanvas.transform, waveText.font);
            pausePanel.Initialize(stage);
            pauseButton.onClick.AddListener(() => pausePanel.Open(stage));
            // 12/16 아이콘 (UIIcons): 골드 앞 금화 주머니, 일시정지 버튼은 "II" 글자 대신 그림
            UIIcons.AddBeforeText(goldText, "Gold", 30f);
            pauseIcon = UIIcons.AddCentered(pauseButton, "Pause", 24f);
            // 12/16 점검: 위쪽 바가 반투명해서 맵이 비쳐 글자가 덜 읽혔다 → 불투명. 광고 버튼이 침공 시작 버튼만큼 커서 작게 (+ 금화 아이콘)
            var barImage = castleText.rectTransform.parent.GetComponent<Image>();
            if (barImage != null) { Color bc = barImage.color; bc.a = 1f; barImage.color = bc; }
            if (goldAdButton)
            {
                ((RectTransform)goldAdButton.transform).sizeDelta = new Vector2(200f, 40f);
                TMP_Text adLabel = goldAdButton.GetComponentInChildren<TMP_Text>(true);
                if (adLabel != null) adLabel.fontSize = 18f;
                UIIcons.AddToButton(goldAdButton, "Gold", 26f, 6f);
            }
            speed1Button.onClick.AddListener(() => GameSpeed.SetSpeed(1f));
            speed2Button.onClick.AddListener(() => GameSpeed.SetSpeed(2f));
            nextWaveButton.onClick.AddListener(stage.StartNextWave);
            if (goldAdButton)
                goldAdButton.onClick.AddListener(() => AdService.ShowRewarded("gold", earned => { if (earned) stage.GrantAdGold(); }));

            // 12/15 알림 띠: 결과 창·부활 창보다 아래에 그린다
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                banner = BattleBanner.Create(canvas.rootCanvas.transform, waveText);
                int under = int.MaxValue;
                foreach (Component p in new Component[] { resultPanel, revivePanel })
                    if (p != null && p.transform.parent == banner.transform.parent) under = Mathf.Min(under, p.transform.GetSiblingIndex());
                if (under != int.MaxValue) banner.transform.SetSiblingIndex(under);
            }

            Refresh();
            RefreshSpeed();
        }

        // 광고는 몇 초 뒤에 준비되므로, 골드 광고 버튼은 매 프레임 확인 (광고가 없으면 숨김)
        void Update()
        {
            if (lootPulse > 0f)
            {
                lootPulse = Mathf.Max(0f, lootPulse - Time.unscaledDeltaTime);
                lootText.transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(lootPulse / 0.22f * Mathf.PI));
            }
            // 12/15: 창 크기가 바뀌면(브라우저 크기 조절, 전체 화면) 위쪽 바를 다시 줄 세운다. 값이 바뀔 때만 하면 웨이브 글자가 엉뚱한 자리에 남았다
            float barWidth = ((RectTransform)castleText.rectTransform.parent).rect.width;
            if (!Mathf.Approximately(barWidth, laidOutWidth)) LayoutTopBar();
            if (goldAdButton)
                goldAdButton.gameObject.SetActive(stage.State == StageState.Prep && !stage.GoldAdUsed && AdService.IsRewardedReady);
        }

        void OnDestroy()
        {
            if (stage) stage.Changed -= Refresh;
            GameSpeed.Changed -= RefreshSpeed;
        }

        void Refresh()
        {
            // 종료 직전의 상태 전환에서도 설정 창이 부활·결과 화면을 덮지 않게 한다.
            if (pausePanel != null && pausePanel.IsOpen && (stage.IsOver || stage.State == StageState.ReviveOffer))
                pausePanel.Continue();
            castleText.text = "성 " + stage.CastleHp + "/" + stage.Stage.castleHp;
            goldText.text = "골드 " + stage.Gold;
            // 이 스테이지에서 나오는 장비만 "방패 6/15"처럼 (보유 최대 15)
            var shown = new System.Collections.Generic.List<string>();
            foreach (EquipmentData e in stage.Stage.loot)
                if (e != null) shown.Add(e.displayName + " " + stage.GetEquipmentCount(e) + "/" + EquipmentRules.Cap);
            lootText.text = shown.Count > 0 ? string.Join("  ", shown) : "장비 " + stage.LootCount;
            // 준비 시간에는 다음에 올 웨이브 번호 (12/16 점검: 시작 전 "웨이브 0/5"로 보였다)
            int waveShown = stage.State == StageState.Prep ? Mathf.Min(stage.WaveIndex + 1, stage.WaveCount) : stage.WaveIndex;
            waveText.text = "웨이브 " + waveShown + "/" + stage.WaveCount;
            if (stage.State == StageState.Wave)
                waveText.text += "   |   남은 적 " + (stage.RemainingSpawns + stage.Humans.Count);

            LayoutTopBar();

            nextWaveButton.gameObject.SetActive(stage.State == StageState.Prep);
            nextWaveLabel.text = stage.WaveIndex == 0 ? "침공 시작" : "다음 침공 시작";

            if (revivePanel)
            {
                if (stage.State == StageState.ReviveOffer) revivePanel.Show(stage);
                else revivePanel.Hide();
            }
            // 12/15 승리·패배 띠를 잠깐 보여 준 뒤 결과 창
            if (stage.IsOver && !resultQueued) { resultQueued = true; StartCoroutine(ShowResultLater()); }
        }

        System.Collections.IEnumerator ShowResultLater()
        {
            if (banner != null) yield return new WaitForSecondsRealtime(BattleBanner.EndBannerSeconds + 0.25f);
            if (banner != null) banner.HideBand();
            resultPanel.Show(stage.State == StageState.Victory, stage);
        }

        // 위쪽 바 왼쪽 글자(성, 골드, 장비)를 글자 길이대로 줄 세우고, 장비 글자는 가운데 웨이브 글자 앞에서 멈추게 한다
        // (장비 종류가 늘어 길어지면 글자 크기를 줄여서 겹치지 않게)
        const float BarLeft = 20f, BarGap = 44f, WaveGap = 24f, LootMaxSize = 26f, LootMinSize = 15f, LootReadSize = 22f;

        float laidOutWidth = -1f;

        void LayoutTopBar()
        {
            var bar = (RectTransform)castleText.rectTransform.parent;
            laidOutWidth = bar.rect.width;
            float x = Place(castleText, BarLeft, PreferredWidth(castleText)) + BarGap;
            x = Place(goldText, x, PreferredWidth(goldText)) + BarGap;

            float waveWidth = PreferredWidth(waveText);
            waveText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, waveWidth + 8f);
            float waveLeft = bar.rect.width * 0.5f - waveWidth * 0.5f - WaveGap;

            lootText.enableAutoSizing = false;
            lootText.fontSize = LootMaxSize;
            float lootWidth = PreferredWidth(lootText);
            lootText.fontSizeMax = LootMaxSize;
            lootText.fontSizeMin = LootMinSize;
            lootText.enableAutoSizing = true;
            // 12/14: 장비가 3종(방패·검·활)이면 가장 작은 글자로도 모자랄 수 있다 → 모자란 만큼 웨이브 글자를 오른쪽으로 민다
            // 12/16 점검: 16:9에서도 장비 글자가 15pt쯤으로 작았다 (웨이브 글자 오른쪽은 비어 있는데) →
            //   읽기 좋은 크기(LootReadSize)가 될 때까지 웨이브 글자를 오른쪽 버튼(일시정지) 앞까지 민다
            float avail = waveLeft - x;
            float rightLimit = bar.rect.width - 24f;
            if (pauseButton != null)
            {
                var pr = (RectTransform)pauseButton.transform;
                Vector3[] corners = new Vector3[4];
                pr.GetWorldCorners(corners);
                rightLimit = bar.InverseTransformPoint(corners[0]).x - bar.rect.xMin - WaveGap;
            }
            float maxShift = Mathf.Max(0f, rightLimit - (bar.rect.width * 0.5f + waveWidth * 0.5f));
            float shift = Mathf.Clamp(lootWidth * LootReadSize / LootMaxSize - avail, 0f, maxShift);
            shift = Mathf.Max(shift, Mathf.Min(maxShift, lootWidth * LootMinSize / LootMaxSize - avail));
            Vector2 wavePos = waveText.rectTransform.anchoredPosition;
            waveText.rectTransform.anchoredPosition = new Vector2(shift, wavePos.y);
            Place(lootText, x, Mathf.Max(60f, Mathf.Min(lootWidth, avail + shift)));
        }

        static float PreferredWidth(TMP_Text t) => Mathf.Ceil(t.GetPreferredValues(t.text).x) + 2f;

        static float Place(TMP_Text t, float x, float width)
        {
            RectTransform rt = t.rectTransform;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            return x + width;
        }

        void RefreshSpeed()
        {
            pauseLabel.text = GameSpeed.Paused ? "계속" : (pauseIcon != null ? "" : "II");
            if (pauseIcon != null) pauseIcon.enabled = !GameSpeed.Paused;
            speed1Background.color = GameSpeed.Speed < 1.5f ? speedOn : speedOff;
            speed2Background.color = GameSpeed.Speed >= 1.5f ? speedOn : speedOff;
        }
    }
}
