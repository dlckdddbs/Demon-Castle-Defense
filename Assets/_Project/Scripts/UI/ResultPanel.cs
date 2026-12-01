using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 결과 화면 (기획서 11.1). 4단계에서 획득·반출·폐기 장비 표시가 추가된다.
    public class ResultPanel : MonoBehaviour
    {
        public TMP_Text titleText;
        public TMP_Text detailText;
        public Button lobbyButton;
        public Button retryButton;

        bool shown;

        public void Show(bool cleared, StageManager stage)
        {
            if (shown) return;
            shown = true;
            gameObject.SetActive(true);

            titleText.text = cleared ? "방어 성공!" : "마왕성 함락...";
            detailText.text = "스테이지 " + stage.Stage.stageNumber + "\n"
                            + "웨이브 " + stage.WaveIndex + "/" + stage.WaveCount + "\n"
                            + "남은 성 체력 " + stage.CastleHp + "/" + stage.Stage.castleHp + "\n"
                            + "처치 " + stage.Kills + "  |  성 도착 " + stage.Leaks;   // Jua 글꼴에 "·"가 없어 "|"로

            lobbyButton.onClick.AddListener(stage.GoToLobby);
            retryButton.onClick.AddListener(stage.Retry);
        }
    }
}
