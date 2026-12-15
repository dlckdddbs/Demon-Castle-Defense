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
        bool spending;          // 서버 답을 기다리는 중 (두 번 눌러 두 번 깎이지 않게)
        float failedAt = -1f;   // 실패 문구를 잠깐 보여 준다

        public void Show(StageManager owner)
        {
            UIKit.MakeOpaque(transform);
            var dimImage = GetComponent<Image>();
            if (dimImage != null) dimImage.color = UIKit.DimColor;   // 창 뒤 맵을 어둡게 (프리팹은 0.6)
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
            if (failedAt < 0f || Time.realtimeSinceStartup - failedAt > 2.5f)
                gemLabel.text = spending ? "마석 쓰는 중..." : "마석 " + StageManager.ReviveGemCost + "개로 부활 (보유 " + SaveService.Profile.gems + ")";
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
            if (spending) return;
            PlayerProfile profile = SaveService.Profile;
            if (profile.gems < StageManager.ReviveGemCost)
            {
                ShopOverlay.Open();   // 마석이 모자란 순간에 상품이 보임
                return;
            }
            // 13강: 서버 지갑을 먼저 깎고, 성공 답이 오면 그때 부활
            spending = true;
            gemButton.interactable = false;
            CoroutineHost.Run(Payments.SpendGems(StageManager.ReviveGemCost, "revive", ok =>   // 창이 꺼져도 답은 받는다
            {
                spending = false;
                gemButton.interactable = true;
                if (ok && stage != null && stage.State == StageState.ReviveOffer) stage.Revive("gems");
                else gemLabel.text = "마석을 쓰지 못했다. 다시 눌러 주세요";
                failedAt = ok ? -1f : Time.realtimeSinceStartup;
            }));
        }
    }
}
