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

        [Header("보상형 광고: 준비 시간에 골드 +100 (판당 1회)")]
        public Button goldAdButton;

        public Color speedOn = new Color(0.93f, 0.71f, 0.25f);
        public Color speedOff = new Color(0.35f, 0.27f, 0.22f);

        StageManager stage;
        static HudView instance;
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

            pauseButton.onClick.AddListener(GameSpeed.TogglePause);
            speed1Button.onClick.AddListener(() => GameSpeed.SetSpeed(1f));
            speed2Button.onClick.AddListener(() => GameSpeed.SetSpeed(2f));
            nextWaveButton.onClick.AddListener(stage.StartNextWave);
            if (goldAdButton)
                goldAdButton.onClick.AddListener(() => AdService.ShowRewarded("gold", earned => { if (earned) stage.GrantAdGold(); }));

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
            castleText.text = "성 " + stage.CastleHp + "/" + stage.Stage.castleHp;
            goldText.text = "골드 " + stage.Gold;
            // 이 스테이지에서 나오는 장비만 "방패 6/15"처럼 (보유 최대 15)
            var shown = new System.Collections.Generic.List<string>();
            foreach (EquipmentData e in stage.Stage.loot)
                if (e != null) shown.Add(e.displayName + " " + stage.GetEquipmentCount(e) + "/" + EquipmentRules.Cap);
            lootText.text = shown.Count > 0 ? string.Join("  ", shown) : "장비 " + stage.LootCount;
            waveText.text = "웨이브 " + stage.WaveIndex + "/" + stage.WaveCount;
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
            if (stage.IsOver) resultPanel.Show(stage.State == StageState.Victory, stage);
        }

        // 위쪽 바 왼쪽 글자(성, 골드, 장비)를 글자 길이대로 줄 세우고, 장비 글자는 가운데 웨이브 글자 앞에서 멈추게 한다
        // (장비 종류가 늘어 길어지면 글자 크기를 줄여서 겹치지 않게)
        const float BarLeft = 20f, BarGap = 36f, WaveGap = 24f, LootMaxSize = 26f, LootMinSize = 15f;

        void LayoutTopBar()
        {
            var bar = (RectTransform)castleText.rectTransform.parent;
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
            float avail = waveLeft - x;
            float shift = Mathf.Max(0f, lootWidth * LootMinSize / LootMaxSize - avail);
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
            pauseLabel.text = GameSpeed.Paused ? "계속" : "II";
            speed1Background.color = GameSpeed.Speed < 1.5f ? speedOn : speedOff;
            speed2Background.color = GameSpeed.Speed >= 1.5f ? speedOn : speedOff;
        }
    }
}
