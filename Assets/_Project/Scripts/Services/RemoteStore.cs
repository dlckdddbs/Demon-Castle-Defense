using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace DemonCastle
{
    // Realtime Database 읽기/쓰기 (10강 2.8~2.9). 주소: {db}/{root}/{section}/{uid}{sub}.json?auth={idToken}
    // 규칙: dcd/$section/$uid 는 본인만 읽고 쓰기. 실패해도 게임은 멈추지 않고 Console에 남긴다 (10강 2.14).
    public static class RemoteStore
    {
        public static bool Available => AuthService.LoggedIn && FirebaseConfig.Load() != null && FirebaseConfig.Load().IsSet;

        static string Url(string section, string sub)
        {
            FirebaseConfig c = FirebaseConfig.Load();
            return c.databaseUrl.TrimEnd('/') + "/" + c.root + "/" + section + "/" + AuthService.Uid + sub + ".json?auth=" + AuthService.IdToken;
        }

        public static IEnumerator Get(string section, string sub, Action<bool, string> done)
        {
            if (!Available) { done(false, null); yield break; }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using UnityWebRequest req = UnityWebRequest.Get(Url(section, sub));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) { done(true, req.downloadHandler.text); yield break; }
                if (req.responseCode == 401 && attempt == 0)
                {
                    bool refreshed = false;
                    yield return AuthService.RefreshIdToken(ok => refreshed = ok);
                    if (refreshed) continue;
                }
                Debug.LogWarning("[Remote] 읽기 실패 " + section + sub + ": " + req.error);
                done(false, null);
                yield break;
            }
        }

        public static IEnumerator Put(string section, string sub, string json, Action<bool> done = null)
        {
            if (!Available) { done?.Invoke(false); yield break; }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using UnityWebRequest req = UnityWebRequest.Put(Url(section, sub), json);
                req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) { done?.Invoke(true); yield break; }
                if (req.responseCode == 401 && attempt == 0)
                {
                    bool refreshed = false;
                    yield return AuthService.RefreshIdToken(ok => refreshed = ok);
                    if (refreshed) continue;
                }
                Debug.LogWarning("[Remote] 저장 실패 " + section + sub + ": " + req.error);
                done?.Invoke(false);
                yield break;
            }
        }

        // 숫자 하나 같은 작은 값을 기다리지 않고 올릴 때
        public static void PutValue(string section, string sub, string json)
        {
            if (Available) CoroutineHost.Run(Put(section, sub, json));
        }
    }

    // 씬이 바뀌어도 살아 있는 코루틴 실행기 (static 코드에서 네트워크 요청을 돌릴 때)
    public class CoroutineHost : MonoBehaviour
    {
        static CoroutineHost instance;

        public static Coroutine Run(IEnumerator routine)
        {
            if (instance == null)
            {
                var go = new GameObject("CoroutineHost");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CoroutineHost>();
            }
            return instance.StartCoroutine(routine);
        }
    }
}
