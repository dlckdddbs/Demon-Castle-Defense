using UnityEngine;

namespace DemonCastle
{
    // Firebase 웹 API 키와 Realtime Database 주소 (10강 실습 3, 6).
    // 파일 위치: Assets/_Project/Resources/FirebaseConfig.asset — Inspector에서 값을 넣는다.
    // API 키는 비밀번호가 아니라 프로젝트 꼬리표라 빌드에 들어가도 된다. 보안은 DB 규칙이 담당 (10강 2.6).
    [CreateAssetMenu(menuName = "DemonCastle/Firebase Config", fileName = "FirebaseConfig")]
    public class FirebaseConfig : ScriptableObject
    {
        public string apiKey;
        [Tooltip("데이터 탭 맨 위 주소. 끝에 / 없이")]
        public string databaseUrl;
        [Tooltip("이 게임의 데이터를 모아 두는 최상위 경로. 다른 실습(scores, adstats)과 섞이지 않게")]
        public string root = "dcd";

        public bool IsSet => !string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(databaseUrl);

        static FirebaseConfig cached;
        public static FirebaseConfig Load()
        {
            if (cached == null) cached = Resources.Load<FirebaseConfig>("FirebaseConfig");
            return cached;
        }
    }
}
