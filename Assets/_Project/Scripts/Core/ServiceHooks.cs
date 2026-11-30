using System;
using UnityEngine;

namespace DemonCastle
{
    // 14강 데이터 추적이 들어올 자리. 게임 코드는 기록할 때 여기만 부른다.
    // 지금은 Console에만 남긴다.
    public static class GameEvents
    {
        public const string StageStart = "stage_start";
        public const string StageClear = "stage_clear";
        public const string StageFail = "stage_fail";   // 게임오버
        public const string TowerBuild = "tower_build";

        public static void Track(string name, string detail = "")
        {
            Debug.Log("[Event] " + name + (string.IsNullOrEmpty(detail) ? "" : " " + detail));
        }
    }

    // 11강 더미 광고가 들어올 자리. 지금은 광고 없이 바로 다음으로 넘어간다.
    public static class AdService
    {
        // 전면 광고: 판과 판 사이(결과 화면에서 로비/재도전으로 넘어갈 때)에만 부른다.
        public static void ShowInterstitialBetweenRuns(Action next)
        {
            next?.Invoke();
        }

        // 보상형 광고 준비 여부. 준비되지 않으면 보상 버튼을 숨긴다.
        public static bool IsRewardedReady => false;
    }
}
