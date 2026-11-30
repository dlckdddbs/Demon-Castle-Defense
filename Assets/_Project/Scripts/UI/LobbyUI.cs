using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle
{
    // 로비 (기획서 11.1). 지금은 스테이지 1 시작만. 5단계에서 스테이지 선택·창고·마왕 연구가 들어온다.
    public class LobbyUI : MonoBehaviour
    {
        public StageData[] stages = new StageData[0];
        public Button startButton;
        public TMP_Text infoText;
        public TMP_Text versionText;

        void Start()
        {
            GameSpeed.ResetAll();

            var profile = SaveService.Profile;
            infoText.text = profile.clearedStages.Count == 0
                ? "아직 지켜 낸 스테이지가 없습니다"
                : "지켜 낸 스테이지: " + string.Join(", ", profile.clearedStages);
            versionText.text = "v" + Application.version;

            startButton.onClick.AddListener(() => Play(0));
        }

        void Play(int index)
        {
            StageSession.Current = stages[index];
            SceneManager.LoadScene(SceneNames.Game);
        }
    }
}
