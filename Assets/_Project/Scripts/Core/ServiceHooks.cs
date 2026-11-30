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
        public const string AdView = "ad_view";
        public const string Purchase = "purchase";
        public const string Revive = "revive";
        public const string GemSpend = "gem_spend";

        public static void Track(string name, string detail = "")
        {
            Debug.Log("[Event] " + name + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
        }
    }
}
