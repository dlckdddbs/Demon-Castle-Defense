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
            var bg = UIKit.Panel(canvas.transform, "Screen", UIKit.Hex("#141B2D"));
            UIKit.Stretch(bg.rectTransform);
            screen = bg.gameObject;

            kindText = UIKit.Label(bg.transform, "Kind", "광고 (테스트)", 26, UIKit.Hex("#8FA3C8"));
            UIKit.Place(kindText.rectTransform, new Vector2(0f, 120f), new Vector2(600f, 40f));
            countText = UIKit.Label(bg.transform, "Count", "3", 96, Color.white);
            UIKit.Place(countText.rectTransform, new Vector2(0f, 10f), new Vector2(600f, 140f));
            var note = UIKit.Label(bg.transform, "Note", "실제 광고가 아닌 수업용 더미 광고입니다", 20, UIKit.Hex("#6B7A99"));
            UIKit.Place(note.rectTransform, new Vector2(0f, -110f), new Vector2(700f, 30f));

            closeButton = UIKit.Button(bg.transform, "Close", "X  닫기", 22, UIKit.Hex("#33405E"), out closeLabel);
            var rt = (RectTransform)closeButton.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-20f, -20f);
            rt.sizeDelta = new Vector2(240f, 50f);
            closeButton.onClick.AddListener(() => closed = true);

            screen.SetActive(false);
        }
    }
}
