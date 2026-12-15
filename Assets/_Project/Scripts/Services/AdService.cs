using System;
using UnityEngine;

namespace DemonCastle
{
    // 게임 코드가 광고를 부르는 유일한 곳. 실제 SDK로 바꿀 때는 DummyAds를 부르는 줄만 바꾸면 된다 (11강 2.14).
    public static class AdService
    {
        public static float interstitialCooldown = 60f;   // 전면 광고 사이 최소 간격(초, 실제 시간)

        static int runsEnded;
        static float lastInterstitial = -999f;

        public static void NotifyRunEnded() => runsEnded++;

        // 전면 광고: 판과 판 사이에서만. 첫 판 뒤 X, 쿨다운 안 X, 광고 없으면 그냥 진행 (11강 2.7)
        // "광고 제거"를 샀으면 전면 광고만 끈다. 보상형은 손님이 골라서 보는 것이라 그대로 (13강)
        public static void ShowInterstitialBetweenRuns(Action next)
        {
            if (Payments.HasNoAds) { next?.Invoke(); return; }
            bool enoughRuns = runsEnded >= 2;
            bool enoughTime = Time.realtimeSinceStartup - lastInterstitial > interstitialCooldown;
            if (enoughRuns && enoughTime && DummyAds.Instance.IsInterstitialReady())
            {
                lastInterstitial = Time.realtimeSinceStartup;
                GameEvents.Track(GameEvents.AdShow, "kind=interstitial placement=between_runs");
                Count("interstitial");
                DummyAds.Instance.ShowInterstitial(next);
            }
            else next?.Invoke();
        }

        // 보상형 광고: 준비됐을 때만 버튼을 보여 준다 (11강 2.8)
        public static bool IsRewardedReady => DummyAds.Instance.IsRewardedReady();

        public static void ShowRewarded(string placement, Action<bool> onClosed)
        {
            if (IsRewardedReady) GameEvents.Track(GameEvents.AdShow, "kind=rewarded placement=" + placement);
            DummyAds.Instance.ShowRewarded(earned =>
            {
                if (earned)   // 보상 기준은 '끝까지 봤는가' (11강 2.9). 중간에 닫으면 ad_reward 없음
                {
                    GameEvents.Track(GameEvents.AdReward, "placement=" + placement);
                    Count("rewarded");
                }
                onClosed?.Invoke(earned);
            });
        }

        // 광고 횟수: 계정 데이터에 누적 + Firebase dcd/adstats/{uid}/{kind} (11강 실습 12~14)
        static void Count(string kind)
        {
            PlayerProfile profile = SaveService.Profile;
            int n = kind == "rewarded" ? ++profile.adRewarded : ++profile.adInterstitial;
            SaveService.Save();
            RemoteStore.PutValue("adstats", "/" + kind, n.ToString());
        }
    }
}
