using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace DemonCastle
{
    // 게스트(익명) 로그인 — 10강 AuthManager와 같은 방식 (REST, refreshToken을 브라우저 저장소에 보관).
    // 처음: 새 손님 가입 / 다음부터: 저장한 refreshToken으로 같은 손님의 새 토큰
    public static class AuthService
    {
        public static string Uid { get; private set; } = "";
        public static string IdToken { get; private set; } = "";
        public static string Name { get; private set; } = "";
        public static bool LoggedIn => Uid != "";

        const string RefreshKey = "dcd_refreshToken";
        const string NameKey = "dcd_lastName";

        public static bool HasSavedLogin => PlayerPrefs.GetString(RefreshKey, "") != "";
        public static string SavedName => PlayerPrefs.GetString(NameKey, "");

        public static IEnumerator SignIn(Action<bool, string> done)
        {
            FirebaseConfig config = FirebaseConfig.Load();
            if (config == null || !config.IsSet) { done(false, "Firebase 설정이 비어 있습니다"); yield break; }

            string saved = PlayerPrefs.GetString(RefreshKey, "");
            string signUp = "https://identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + config.apiKey;
            string refresh = "https://securetoken.googleapis.com/v1/token?key=" + config.apiKey;
            using UnityWebRequest req = saved == ""
                ? UnityWebRequest.Post(signUp, "{\"returnSecureToken\":true}", "application/json")
                : UnityWebRequest.Post(refresh, "grant_type=refresh_token&refresh_token=" + saved, "application/x-www-form-urlencoded");
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                PlayerPrefs.DeleteKey(RefreshKey);   // 저장값이 무효일 수 있음 → 다음엔 새 손님 (10강 4.1)
                done(false, req.error);
                yield break;
            }

            var r = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
            Uid = saved == "" ? r.localId : r.user_id;
            IdToken = saved == "" ? r.idToken : r.id_token;
            PlayerPrefs.SetString(RefreshKey, saved == "" ? r.refreshToken : r.refresh_token);
            Name = "손님 " + Uid.Substring(0, Mathf.Min(6, Uid.Length));
            PlayerPrefs.SetString(NameKey, Name);
            PlayerPrefs.Save();
            done(true, Name);
        }

        // idToken은 1시간이면 만료 → 저장 요청이 401이면 refreshToken으로 새 토큰을 받아 다시 보낸다 (10강 2.14)
        public static IEnumerator RefreshIdToken(Action<bool> done)
        {
            FirebaseConfig config = FirebaseConfig.Load();
            string saved = PlayerPrefs.GetString(RefreshKey, "");
            if (config == null || !config.IsSet || saved == "") { done(false); yield break; }

            using UnityWebRequest req = UnityWebRequest.Post("https://securetoken.googleapis.com/v1/token?key=" + config.apiKey,
                "grant_type=refresh_token&refresh_token=" + saved, "application/x-www-form-urlencoded");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { done(false); yield break; }

            var r = JsonUtility.FromJson<AuthResponse>(req.downloadHandler.text);
            IdToken = r.id_token;
            PlayerPrefs.SetString(RefreshKey, r.refresh_token);
            PlayerPrefs.Save();
            done(true);
        }

        // 로그아웃해도 refreshToken은 남겨 둔다 → 다시 누르면 같은 손님 (10강 3.7)
        public static void Logout()
        {
            Uid = "";
            IdToken = "";
            Name = "";
        }
    }

    [Serializable]
    public class AuthResponse
    {
        public string idToken, localId, refreshToken, id_token, user_id, refresh_token;
    }
}
