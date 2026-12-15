using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace DemonCastle
{
    // Realtime Database 읽기/쓰기 (10강 2.8~2.9). 주소: {db}/{root}/{section}/{uid}{sub}.json?auth={idToken}
    // 규칙: dcd/$section/$uid 는 본인만 읽고 쓰기. 실패해도 게임은 멈추지 않고 Console에 남긴다 (10강 2.14).
    // 12/16 13·14강: 결제(wallets, purchases)와 이벤트(events)는 수업 규칙과 같은 자리(DB 맨 위)에 쓴다 → *Root 함수
    public static class RemoteStore
    {
        public static bool Available => AuthService.LoggedIn && FirebaseConfig.Load() != null && FirebaseConfig.Load().IsSet;

        static string Base => FirebaseConfig.Load().databaseUrl.TrimEnd('/');

        static string Url(string section, string sub) =>
            Base + "/" + FirebaseConfig.Load().root + "/" + section + "/" + AuthService.Uid + sub + ".json?auth=" + AuthService.IdToken;

        // path 예: "wallets/{uid}/coins" (uid는 부르는 쪽이 넣는다)
        static string RootUrl(string path) => Base + "/" + path + ".json?auth=" + AuthService.IdToken;

        public static IEnumerator Get(string section, string sub, Action<bool, string> done) =>
            Send(() => Url(section, sub), "GET", null, done, section + sub);

        public static IEnumerator Put(string section, string sub, string json, Action<bool> done = null) =>
            Send(() => Url(section, sub), "PUT", json, (ok, _) => done?.Invoke(ok), section + sub);

        public static IEnumerator GetRoot(string path, Action<bool, string> done) =>
            Send(() => RootUrl(path), "GET", null, done, path);

        public static IEnumerator PutRoot(string path, string json, Action<bool> done = null) =>
            Send(() => RootUrl(path), "PUT", json, (ok, _) => done?.Invoke(ok), path);

        // POST: Firebase가 겹치지 않는 키를 만들어 붙인다 (이벤트 기록, 14강)
        public static IEnumerator PostRoot(string path, string json, Action<bool> done = null) =>
            Send(() => RootUrl(path), "POST", json, (ok, _) => done?.Invoke(ok), path);

        // 401(토큰 만료)이면 한 번만 새 토큰을 받아 다시 보낸다. 주소는 새 토큰으로 다시 만든다
        static IEnumerator Send(Func<string> url, string method, string json, Action<bool, string> done, string label)
        {
            if (!Available) { done(false, null); yield break; }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using UnityWebRequest req = method switch
                {
                    "GET" => UnityWebRequest.Get(url()),
                    "POST" => UnityWebRequest.Post(url(), json, "application/json"),
                    _ => UnityWebRequest.Put(url(), json),
                };
                if (method == "PUT") req.SetRequestHeader("Content-Type", "application/json");
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) { done(true, req.downloadHandler.text); yield break; }
                if (req.responseCode == 401 && attempt == 0)
                {
                    bool refreshed = false;
                    yield return AuthService.RefreshIdToken(ok => refreshed = ok);
                    if (refreshed) continue;
                }
                string why = req.responseCode == 401 ? " (규칙 거절: Firebase 규칙에 이 경로 블록이 있는지 확인)" : "";
                Debug.LogWarning("[Remote] " + method + " 실패 " + label + ": " + req.error + why);
                done(false, null);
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
