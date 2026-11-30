using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle
{
    // 로비 (기획서 11.1). 지금은 스테이지 1 시작, 계정 정보(손님 번호·마석), 마석 상점, 로그아웃.
    // 5단계에서 스테이지 선택·창고·마왕 연구가 들어온다.
    public class LobbyUI : MonoBehaviour
    {
        public StageData[] stages = new StageData[0];
        public Button startButton;
        public TMP_Text infoText;
        public TMP_Text versionText;

        [Header("계정")]
        public TMP_Text userText;
        public TMP_Text gemsText;
        public Button shopButton;
        public Button logoutButton;

        void Start()
        {
            GameSpeed.ResetAll();
            versionText.text = "v" + Application.version;
            startButton.onClick.AddListener(() => Play(0));
            if (shopButton) shopButton.onClick.AddListener(() => ShopOverlay.Open());
            if (logoutButton) logoutButton.onClick.AddListener(Logout);
            SaveService.ProfileChanged += Refresh;
            Refresh();
        }

        void OnDestroy() => SaveService.ProfileChanged -= Refresh;

        void Refresh()
        {
            PlayerProfile profile = SaveService.Profile;
            infoText.text = profile.clearedStages.Count == 0
                ? "아직 지켜 낸 스테이지가 없습니다"
                : "지켜 낸 스테이지: " + string.Join(", ", profile.clearedStages);
            if (userText) userText.text = AuthService.LoggedIn ? AuthService.Name : "로그인 안 함 (이 기기에만 저장)";
            if (gemsText) gemsText.text = "마석 " + profile.gems;
            if (logoutButton) logoutButton.gameObject.SetActive(AuthService.LoggedIn);
        }

        void Play(int index)
        {
            StageSession.Current = stages[index];
            SceneManager.LoadScene(SceneNames.Game);
        }

        void Logout()
        {
            AuthService.Logout();
            SceneManager.LoadScene(SceneNames.Login);
        }
    }
}
