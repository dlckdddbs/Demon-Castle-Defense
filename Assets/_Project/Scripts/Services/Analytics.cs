using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DemonCastle
{
    // 14강 데이터 추적. 이벤트 하나 = Firebase events/{uid} 에 한 줄 (POST, 시간은 서버 시간).
    // 수업 DummyAnalytics와 같은 모양이라 '지표 보기.html'로 그대로 볼 수 있다.
    //   {"name":"game_start","session":"S638...","time":{".sv":"timestamp"},"stage":1}
    // 규칙: 이름과 값 이름은 영어 소문자, 숫자, _ 만. name / session / time 은 값 이름으로 못 쓴다. 개인 정보는 넣지 않는다.
    // 게임 코드는 GameEvents.Track("이름", "키=값 키=값")만 부르고, 여기서 값을 나눠 숫자/참거짓/글자로 보낸다.
    public static class Analytics
    {
        static string session = "";
        static string sessionUid = "";

        public static string Session => session;

        // 로그인 직후 한 번: 새 세션 번호 + session_start (first = 이 브라우저에서 이 손님의 첫 접속인가)
        public static void StartSession()
        {
            if (!AuthService.LoggedIn) return;
            session = "S" + DateTime.UtcNow.Ticks;
            sessionUid = AuthService.Uid;
            string key = "da_first_" + AuthService.Uid;
            bool first = PlayerPrefs.GetInt(key, 0) == 0;
            if (first) { PlayerPrefs.SetInt(key, 1); PlayerPrefs.Save(); }
            GameEvents.Track(GameEvents.SessionStart, "first=" + (first ? "true" : "false"));
        }

        public static void Log(string name, string detail)
        {
            if (!ValidName(name)) { Debug.LogWarning("[Analytics] 이벤트 이름 규칙 위반: " + name); return; }
            if (!RemoteStore.Available || session == "" || sessionUid != AuthService.Uid) return;   // 로그인 안 함 → Console에만
            CoroutineHost.Run(RemoteStore.PostRoot("events/" + AuthService.Uid, ToJson(name, detail)));
        }

        public static string ToJson(string name, string detail)
        {
            var json = new StringBuilder();
            json.Append("{\"name\":\"").Append(name).Append("\",\"session\":\"").Append(session).Append("\",\"time\":{\".sv\":\"timestamp\"}");
            if (!string.IsNullOrEmpty(detail))
            {
                // "stage=1 out=a+b" → 키=값. 값에 띄어쓰기가 있으면 다음 '=' 전까지 이어 붙인다
                string key = null;
                var value = new StringBuilder();
                foreach (string token in detail.Split(' '))
                {
                    int eq = token.IndexOf('=');
                    if (eq > 0 && ValidName(token.Substring(0, eq)))
                    {
                        if (key != null) Add(json, key, value.ToString());
                        key = token.Substring(0, eq);
                        value.Clear().Append(token.Substring(eq + 1));
                    }
                    else if (key != null && token.Length > 0) value.Append(' ').Append(token);
                }
                if (key != null) Add(json, key, value.ToString());
            }
            return json.Append('}').ToString();
        }

        static void Add(StringBuilder json, string key, string value)
        {
            if (key == "name" || key == "session" || key == "time") { Debug.LogWarning("[Analytics] 쓸 수 없는 값 이름: " + key); return; }
            json.Append(",\"").Append(key).Append("\":");
            if (value == "true" || value == "false") json.Append(value);
            else if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && !double.IsNaN(number) && !double.IsInfinity(number))
                json.Append(number.ToString("0.###", CultureInfo.InvariantCulture));
            else json.Append('"').Append(value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ")).Append('"');
        }

        static bool ValidName(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 40) return false;
            foreach (char ch in s)
                if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_')) return false;
            return true;
        }
    }
}
