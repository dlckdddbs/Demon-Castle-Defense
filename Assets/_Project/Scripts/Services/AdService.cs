using System;
using UnityEngine;

namespace DemonCastle
{
    // 게임 코드가 광고를 부르는 유일한 곳. 실제 SDK로 바꿀 때는 DummyAds를 부르는 줄만 바꾸면 된다 (11강 2.14).
    public static class AdService
    {
        // 전면 광고: 마지막 웨이브를 앞둔 준비 시간에 한 판에 한 번 (StageManager.OnWaveFinished).
        //   웨이브 사이 쉬는 시간이라 전투 흐름을 끊지 않고, 결전 전에 숨을 돌리게 한다. 광고가 없으면 기다리지 않고 그냥 진행 (11강 2.7)
        //   "광고 제거"를 샀으면 전면 광고만 끈다. 보상형은 손님이 골라서 보는 것이라 그대로 (13강)
        public static void ShowBeforeFinalWave(Action next)
        {
            if (Payments.HasNoAds || !DummyAds.Instance.IsInterstitialReady()) { next?.Invoke(); return; }
            GameEvents.Track(GameEvents.AdShow, "kind=interstitial placement=before_final_wave");
            Count("interstitial");
            DummyAds.Instance.ShowInterstitial(next);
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
