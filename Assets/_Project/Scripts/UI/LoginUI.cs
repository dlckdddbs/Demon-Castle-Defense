using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle
{
    // Login 씬: 게스트 로그인 → 서버 기록 불러오기 → 로비 (10강 실습 5)
    // 전에 로그인한 브라우저면 "이어하기 (손님 ○○○○○○)"로 보인다.
    public class LoginUI : MonoBehaviour
    {
        public Button startButton;
        public TMP_Text startLabel;
        public TMP_Text statusText;
        public Button offlineButton;
        public TMP_Text versionText;

        bool busy;

        void Start()
        {
            GameSpeed.ResetAll();
            startLabel.text = AuthService.HasSavedLogin && AuthService.SavedName != ""
                ? "이어하기 (" + AuthService.SavedName + ")"
                : "게스트로 시작";
            statusText.text = "";
            offlineButton.gameObject.SetActive(false);
            versionText.text = "v" + Application.version;
            startButton.onClick.AddListener(OnStart);
            offlineButton.onClick.AddListener(OnOffline);
        }

        void OnStart()
        {
            if (busy) return;
            busy = true;
            statusText.text = "로그인 중...";
            StartCoroutine(LoginRoutine());
        }

        IEnumerator LoginRoutine()
        {
            bool ok = false;
            string message = "";
            yield return AuthService.SignIn((success, text) => { ok = success; message = text; });
            if (!ok)
            {
                statusText.text = "로그인 실패: " + message;
                startLabel.text = "다시 시도";
                offlineButton.gameObject.SetActive(true);   // 네트워크가 없어도 게임은 할 수 있게
                busy = false;
                yield break;
            }

            statusText.text = message + "  기록 불러오는 중...";
            yield return SaveService.SyncOnLogin();
            statusText.text = message + "  마석·구매 기록 불러오는 중...";
            yield return Payments.Restore();   // 13강: 서버 지갑과 구매 기록으로 마석·광고 제거·계약을 되살린다
            Analytics.StartSession();          // 14강: 세션 시작 (session_start)
            SceneManager.LoadScene(SceneNames.Lobby);
        }

        void OnOffline()
        {
            AuthService.Logout();
            SceneManager.LoadScene(SceneNames.Lobby);
        }
    }
}
