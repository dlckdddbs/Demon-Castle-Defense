using UnityEngine;

namespace DemonCastle
{
    // 14강 데이터 추적이 들어올 자리. 게임 코드는 기록할 때 여기만 부른다.
    // 지금은 Console에만 남긴다 (광고 횟수는 AdService가 Firebase adstats에 따로 올린다).
    public static class GameEvents
    {
        public const string Login = "login";
        public const string StageStart = "stage_start";
        public const string StageClear = "stage_clear";
        public const string StageFail = "stage_fail";   // 게임오버
        public const string TowerBuild = "tower_build";
        public const string TowerSell = "tower_sell";       // 타워 판매 (어느 타워를 언제 파는지)
        public const string DeckChange = "deck_change";     // 웨이브 사이 덱 바꾸기 (기획서 v2.2 5.2)
        public const string AdView = "ad_view";
        public const string Purchase = "purchase";
        public const string Revive = "revive";
        public const string GemSpend = "gem_spend";
        public const string DeckConfirm = "deck_confirm";   // 덱 편성 확정 (어떤 조합을 많이 쓰는지)
        public const string TowerEvolve = "tower_evolve";   // Lv3 진화·장비 개조 (어느 갈래를 많이 고르는지)
        public const string ModUnlock = "mod_unlock";       // 장비 개조 봉인 해제 (전투 중/로비)
        public const string ResearchUp = "research_up";     // 장비 연구 한 단계 (12/14)
        public const string Contract = "contract";          // 마왕의 계약 (테스트 모드 결제)

        public static void Track(string name, string detail = "")
        {
            Debug.Log("[Event] " + name + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
        }
    }
}
