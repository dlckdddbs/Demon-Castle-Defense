using UnityEngine;

namespace DemonCastle
{
    // 14강 데이터 추적. 게임 코드는 기록할 때 여기만 부른다 → Console + Firebase events/{uid} (Analytics)
    // 위 7개는 수업 '지표 보기.html'이 세는 이름, 아래는 우리 게임만의 이벤트.
    public static class GameEvents
    {
        public const string SessionStart = "session_start"; // 로그인 직후 한 번 (first)
        public const string GameStart = "game_start";       // 판 시작 (stage)
        public const string GameOver = "game_over";         // 판 끝, 한 판에 한 번 (result=clear|fail, stage, wave)
        public const string AdShow = "ad_show";             // 광고를 띄움 (kind=interstitial|rewarded, placement)
        public const string AdReward = "ad_reward";         // 보상형 광고를 끝까지 봐서 보상을 받았을 때만
        public const string Purchase = "purchase";          // 결제 결과 (product, state=Success|Cancelled|Failed|AlreadyOwned|Pending)
        public const string CoinSpend = "coin_spend";       // 마석 사용 (amount, where)

        public const string TowerBuild = "tower_build";
        public const string TowerSell = "tower_sell";       // 타워 판매 (어느 타워를 언제 파는지)
        public const string TowerSacrifice = "tower_sacrifice";   // 제물 (12/16: 어느 소환 타워를 몇 웨이브에 바치는지)
        public const string DeckChange = "deck_change";     // 웨이브 사이 덱 바꾸기 (기획서 v2.2 5.2)
        public const string Revive = "revive";
        public const string DeckConfirm = "deck_confirm";   // 덱 편성 확정 (어떤 조합을 많이 쓰는지)
        public const string TowerEvolve = "tower_evolve";   // Lv3 진화·장비 개조 (어느 갈래를 많이 고르는지)
        public const string ModUnlock = "mod_unlock";       // 장비 개조 봉인 해제 (전투 중/로비)
        public const string ResearchUp = "research_up";     // 장비 연구 한 단계 (12/14)
        public const string Contract = "contract";          // 마왕의 계약 지급 (결제 기록은 purchase)

        // detail: "키=값 키=값" (키는 영어 소문자, 숫자, _)
        public static void Track(string name, string detail = "")
        {
            Debug.Log("[Event] " + name + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
            Analytics.Log(name, detail);
        }
    }
}
