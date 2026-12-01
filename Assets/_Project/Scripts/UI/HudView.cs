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
            lootText.text = "장비 " + stage.LootCount;
            waveText.text = "웨이브 " + stage.WaveIndex + "/" + stage.WaveCount;
            if (stage.State == StageState.Wave)
                waveText.text += "   |   남은 적 " + (stage.RemainingSpawns + stage.Humans.Count);

            nextWaveButton.gameObject.SetActive(stage.State == StageState.Prep);
            nextWaveLabel.text = stage.WaveIndex == 0 ? "침공 시작" : "다음 침공 시작";

            if (revivePanel)
            {
                if (stage.State == StageState.ReviveOffer) revivePanel.Show(stage);
                else revivePanel.Hide();
            }
            if (stage.IsOver) resultPanel.Show(stage.State == StageState.Victory, stage);
        }

        void RefreshSpeed()
        {
            pauseLabel.text = GameSpeed.Paused ? "계속" : "II";
            speed1Background.color = GameSpeed.Speed < 1.5f ? speedOn : speedOff;
            speed2Background.color = GameSpeed.Speed >= 1.5f ? speedOn : speedOff;
        }
    }
}
