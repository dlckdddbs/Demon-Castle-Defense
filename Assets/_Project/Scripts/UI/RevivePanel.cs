using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 성 체력이 0이 된 순간 뜨는 부활 창 (판당 1회).
    //   보상형 광고를 끝까지 보면 부활 / 마석 30개로 부활 (모자라면 그 자리에서 상점) / 포기
    public class RevivePanel : MonoBehaviour
    {
        public TMP_Text infoText;
        public Button adButton;
        public Button gemButton;
        public TMP_Text gemLabel;
        public Button giveUpButton;

        StageManager stage;
        bool wired;

        public void Show(StageManager owner)
        {
            stage = owner;
            if (!wired)
            {
                adButton.onClick.AddListener(WatchAd);
                gemButton.onClick.AddListener(UseGems);
                giveUpButton.onClick.AddListener(() => stage.GiveUp());
                wired = true;
            }
            gameObject.SetActive(true);
            Refresh();
        }

        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        // 광고 준비 상태와 마석 수는 창이 떠 있는 동안에도 바뀐다
        void Update()
        {
            if (stage != null) Refresh();
        }

        void Refresh()
        {
            infoText.text = "부활하면 성 체력이 " + stage.reviveHp + " 회복됩니다 (한 판에 한 번)";
            adButton.gameObject.SetActive(AdService.IsRewardedReady);   // 광고가 없으면 버튼을 숨김 (11강 실습 8)
            gemLabel.text = "마석 " + StageManager.ReviveGemCost + "개로 부활 (보유 " + SaveService.Profile.gems + ")";
        }

        void WatchAd()
        {
            AdService.ShowRewarded("revive", earned =>
            {
                if (earned) stage.Revive("ad");   // 중간에 닫으면 보상 없음, 창은 그대로
            });
        }

        void UseGems()
        {
            PlayerProfile profile = SaveService.Profile;
            if (profile.gems < StageManager.ReviveGemCost)
            {
                ShopOverlay.Open();   // 마석이 모자란 순간에 상품이 보임
                return;
            }
            profile.gems -= StageManager.ReviveGemCost;
            SaveService.Save();
            GameEvents.Track(GameEvents.GemSpend, "item=revive cost=" + StageManager.ReviveGemCost + " left=" + profile.gems);
            stage.Revive("gems");
        }
    }
}
