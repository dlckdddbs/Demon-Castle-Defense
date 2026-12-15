using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DemonCastle
{
    // 11강 DummyAds와 같은 순서로 동작하는 가짜 광고: 미리 받기 → 준비 확인 → 보여 주기 → 닫힘 콜백.
    // 실제 광고 대신 화면 전체에 "광고 3, 2, 1"을 띄운다. 씬이 바뀌어도 남는다.
    //   전면: 숫자가 끝나야 X로 닫을 수 있음
    //   보상형: 언제든 닫을 수 있지만 끝까지 봐야 earned = true
    public class DummyAds : MonoBehaviour
    {
        static DummyAds instance;
        public static DummyAds Instance
        {
            get
            {
                if (instance == null) Create();
                return instance;
            }
        }

        public bool noFill;                 // 테스트: 항상 광고 없음 (보상 버튼이 숨겨지는지 확인)
        [Range(0f, 1f)] public float fillRate = 0.9f;
        public float loadSeconds = 1f;
        public float interstitialSeconds = 3f;
        public float rewardedSeconds = 5f;
        public static bool AutoCloseForTests;   // 자동 플레이 테스트용: 끝나면 X를 누른 것처럼

        bool interstitialReady, rewardedReady, showing, closed;
        GameObject screen;
        TextMeshProUGUI countText;
        TextMeshProUGUI kindText;
        Button closeButton;
        TextMeshProUGUI closeLabel;

        static void Create()
        {
            var go = new GameObject("DummyAds");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DummyAds>();
            instance.BuildScreen();
            instance.LoadInterstitial();
            instance.LoadRewarded();
        }

        public bool IsInterstitialReady() => interstitialReady && !showing;
        public bool IsRewardedReady() => rewardedReady && !showing;
        public bool IsShowing => showing;

        public void LoadInterstitial() => StartCoroutine(Load(false));
        public void LoadRewarded() => StartCoroutine(Load(true));

        // 받는 데 시간이 걸리고, 가끔 광고가 없다(No Fill). 없으면 잠시 뒤 다시 요청.
        IEnumerator Load(bool rewarded)
        {
            yield return new WaitForSecondsRealtime(loadSeconds);
            bool filled = !noFill && Random.value < fillRate;
            if (rewarded) rewardedReady = filled; else interstitialReady = filled;
            Debug.Log("[Ads] " + (rewarded ? "Rewarded" : "Interstitial") + (filled ? " loaded" : " load failed (no fill)"));
            if (!filled)
            {
                yield return new WaitForSecondsRealtime(2f);
                StartCoroutine(Load(rewarded));
            }
        }

        public void ShowInterstitial(Action onClosed)
        {
            if (!IsInterstitialReady()) { onClosed?.Invoke(); return; }
            interstitialReady = false;
            StartCoroutine(Play(false, earned => onClosed?.Invoke()));
        }

        public void ShowRewarded(Action<bool> onClosed)
        {
            if (!IsRewardedReady()) { onClosed?.Invoke(false); return; }
            rewardedReady = false;
            StartCoroutine(Play(true, onClosed));
        }

        IEnumerator Play(bool rewarded, Action<bool> onClosed)
        {
            showing = true;
            closed = false;
            GameSpeed.Hold();                 // 광고 중: 게임 정지, 소리 끔
            AudioListener.pause = true;
            screen.SetActive(true);
            kindText.text = rewarded ? "보상형 광고 (테스트)" : "광고 (테스트)";
            closeButton.gameObject.SetActive(rewarded);
            closeLabel.text = "건너뛰기 (보상 없음)";

            float left = rewarded ? rewardedSeconds : interstitialSeconds;
            while (left > 0f && !closed)
            {
                countText.text = Mathf.CeilToInt(left).ToString();
                left -= Time.unscaledDeltaTime;
                yield return null;
            }

            bool earned = !closed;
            countText.text = "광고 끝";
            closeLabel.text = "X  닫기";
            closeButton.gameObject.SetActive(true);
            if (AutoCloseForTests) closed = true;
            while (!closed) yield return null;   // 닫기 버튼을 기다림

            screen.SetActive(false);
            AudioListener.pause = false;
            GameSpeed.Release();
            showing = false;
            if (rewarded) LoadRewarded(); else LoadInterstitial();   // 다음 광고를 미리 받음
            onClosed?.Invoke(earned);
        }

        void BuildScreen()
        {
            Canvas canvas = UIKit.Overlay(transform, "AdCanvas", 1000);
            // 12/16 점검 "광고 화면이 남색 바탕에 글자만": 게임과 같은 짙은 보라 + 금색 테두리 카드 + 마석 그림 (우리 게임 마석 상점 홍보 모양의 더미 광고)
            var bg = UIKit.Panel(canvas.transform, "Screen", UIKit.Hex("#160D20"));
            UIKit.Stretch(bg.rectTransform);
            screen = bg.gameObject;

            var frame = UIKit.Panel(bg.transform, "Frame", UIKit.Hex("#C9A04A"));
            UIKit.Place(frame.rectTransform, new Vector2(0f, 10f), new Vector2(684f, 344f));
            var card = UIKit.Panel(frame.transform, "Card", UIKit.Hex("#2A1A38"));
            UIKit.Place(card.rectTransform, Vector2.zero, new Vector2(672f, 332f));
            Sprite gem = UIIcons.Get("Gem");
            if (gem != null)
            {
                var icon = new GameObject("Gem", typeof(RectTransform)).AddComponent<Image>();
                icon.transform.SetParent(card.transform, false);
                icon.sprite = gem;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                UIKit.Place(icon.rectTransform, new Vector2(-206f, 20f), new Vector2(170f, 170f));
            }
            kindText = UIKit.Label(card.transform, "Kind", "광고 (테스트)", 24, UIKit.Hex("#C9B8E8"));
            UIKit.Place(kindText.rectTransform, new Vector2(80f, 110f), new Vector2(440f, 36f));
            var headline = UIKit.Label(card.transform, "Headline", "마석으로 마왕의 계약을!\n<size=70%><color=#C9B8E8>시작 골드와 덱 바꾸기가 늘어난다</color></size>", 34, UIKit.Hex("#FFD166"));
            UIKit.Place(headline.rectTransform, new Vector2(80f, 34f), new Vector2(440f, 100f));
            countText = UIKit.Label(card.transform, "Count", "3", 64, Color.white);
            UIKit.Place(countText.rectTransform, new Vector2(80f, -80f), new Vector2(440f, 80f));
            var note = UIKit.Label(bg.transform, "Note", "실제 광고가 아닌 수업용 더미 광고입니다", 20, UIKit.Hex("#8A7CA0"));
            UIKit.Place(note.rectTransform, new Vector2(0f, -200f), new Vector2(700f, 30f));

            closeButton = UIKit.Button(bg.transform, "Close", "X  닫기", 22, UIKit.Hex("#4A3A5E"), out closeLabel);
            var rt = (RectTransform)closeButton.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -20f);
            rt.sizeDelta = new Vector2(240f, 50f);
            closeButton.onClick.AddListener(() => closed = true);

            screen.SetActive(false);
        }
    }
}
