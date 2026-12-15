using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 12/15 전투 알림 띠: 웨이브 시작, 웨이브 클리어, 승리, 패배, 시너지 발동.
    //   화면 가운데 조금 위에 어두운 띠가 옆으로 펼쳐지고 큰 글자가 커졌다 자리 잡은 뒤 사라진다.
    //   여러 개가 겹치면 차례로 (시너지가 웨이브 시작과 같이 켜져도 순서대로).
    //   승리·패배는 띠가 뜬 뒤에 결과 창이 나온다 (HudView가 기다린다). 패배는 화면이 어두워진다.
    //   글꼴은 위쪽 바 글자(HudView.waveText)와 같은 것을 쓰고, 외곽선만 이 글자에 따로 준다.
    public class BattleBanner : MonoBehaviour
    {
        public const float EndBannerSeconds = 1.5f;   // 승리·패배 띠를 보여 준 뒤 결과 창

        struct Item { public string title, sub; public Color color; public float hold; public float size; public bool wide; }
        // 12/16 점검: 웨이브 시작·성공 띠(화면 가로 전체, 가운데 위)가 적이 들어오는 왼쪽 위 길을 가렸다
        //   → 웨이브 띠는 위쪽 바 바로 아래 가운데에 좁게. 승리·패배(wide)만 예전처럼 가로 전체, 가운데
        const float WaveBandWidth = 620f, WaveBandTop = 64f;

        readonly Queue<Item> queue = new Queue<Item>();
        RectTransform root, band;
        TMP_Text title, sub;
        Image bandImage, dim;
        StageManager stage;
        StageState lastState;
        int lastWave = -1;
        bool playing;
        Coroutine playRoutine;

        static readonly Color WaveColor = new Color(1f, 0.85f, 0.45f);
        static readonly Color ClearColor = new Color(0.75f, 1f, 0.7f);
        static readonly Color WinColor = new Color(1f, 0.82f, 0.3f);
        static readonly Color LoseColor = new Color(1f, 0.45f, 0.45f);

        public static BattleBanner Create(Transform canvas, TMP_Text fontFrom)
        {
            var go = new GameObject("BattleBanner", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var b = go.AddComponent<BattleBanner>();
            b.Build(fontFrom);
            return b;
        }

        void Build(TMP_Text fontFrom)
        {
            root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;

            // 패배 때 화면 어둡게 (클릭은 막지 않는다)
            dim = NewImage("Dim", root, new Color(0f, 0f, 0f, 0f));
            Stretch(dim.rectTransform);
            dim.gameObject.SetActive(false);

            band = NewImage("Band", root, new Color(0.08f, 0.05f, 0.12f, 0.72f)).rectTransform;
            bandImage = band.GetComponent<Image>();
            band.anchorMin = new Vector2(0f, 0.5f);
            band.anchorMax = new Vector2(1f, 0.5f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.anchoredPosition = new Vector2(0f, 110f);
            band.sizeDelta = new Vector2(0f, 118f);

            title = NewText("Title", band, fontFrom, 64f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            sub = NewText("Sub", band, fontFrom, 24f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            sub.outlineWidth = 0.15f;
            band.gameObject.SetActive(false);
        }

        static Image NewImage(string name, Transform parent, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static TMP_Text NewText(string name, Transform parent, TMP_Text fontFrom, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (fontFrom != null) { t.font = fontFrom.font; t.fontSharedMaterial = fontFrom.fontSharedMaterial; }
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.outlineWidth = 0.22f;
            t.outlineColor = new Color32(30, 16, 40, 255);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(0f, size * 1.3f);
            return t;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        void Start()
        {
            stage = StageManager.Instance;
            if (stage == null) return;
            lastState = stage.State;
            lastWave = stage.WaveIndex;
            stage.Changed += OnChanged;
            stage.WaveEnded += OnWaveEnded;
        }

        void OnDestroy()
        {
            if (stage == null) return;
            stage.Changed -= OnChanged;
            stage.WaveEnded -= OnWaveEnded;
        }

        void OnChanged()
        {
            if (stage == null) return;
            // 웨이브 시작
            if (stage.State == StageState.Wave && stage.WaveIndex != lastWave)
            {
                lastWave = stage.WaveIndex;
                bool last = stage.WaveIndex >= stage.WaveCount;
                Show("웨이브 " + stage.WaveIndex, last ? "마지막 침공이다!" : "인간들이 몰려온다", WaveColor, 1.1f);
            }
            // 승리·패배: 남은 알림을 끊고 바로
            if (stage.State != lastState && stage.IsOver)
            {
                bool won = stage.State == StageState.Victory;
                HideBand();
                Show(won ? "승리!" : "패배...", won ? "마왕성을 지켜 냈다" : "마왕성이 무너졌다", won ? WinColor : LoseColor, EndBannerSeconds, 80f, true);
                if (won) StartCoroutine(Confetti());
                else StartCoroutine(Darken());
            }
            lastState = stage.State;
        }

        // 12/15 밤 사용자: 시너지는 덱에 있으면 켜지고, 덱 편성 화면에서만 알려 준다 (예전 '시너지 발동' 띠와 반짝이는 없앴다)

        void OnWaveEnded()
        {
            if (stage == null || stage.WaveIndex >= stage.WaveCount) return;   // 마지막 웨이브는 승리 띠
            Show("웨이브 " + stage.WaveIndex + " 방어 성공", "다음 침공을 준비하자", ClearColor, 1f, 48f);
        }

        void PlaceBand(bool wide)
        {
            if (wide)
            {
                band.anchorMin = new Vector2(0f, 0.5f);
                band.anchorMax = new Vector2(1f, 0.5f);
                band.anchoredPosition = new Vector2(0f, 110f);
                band.sizeDelta = new Vector2(0f, 118f);
            }
            else
            {
                band.anchorMin = band.anchorMax = new Vector2(0.5f, 1f);
                band.sizeDelta = new Vector2(WaveBandWidth, 118f);
                band.anchoredPosition = new Vector2(0f, -WaveBandTop - 59f);
            }
        }

        void Show(string t, string s, Color c, float hold, float size = 64f, bool wide = false)
        {
            queue.Enqueue(new Item { title = t, sub = s, color = c, hold = hold, size = size, wide = wide });
            if (!playing) playRoutine = StartCoroutine(Play());
        }

        IEnumerator Play()
        {
            playing = true;
            while (queue.Count > 0)
            {
                Item it = queue.Dequeue();
                title.text = it.title;
                title.fontSize = it.size;
                title.color = it.color;
                sub.text = it.sub;
                sub.gameObject.SetActive(!string.IsNullOrEmpty(it.sub));
                PlaceBand(it.wide);
                band.gameObject.SetActive(true);
                // 띠가 가운데서 옆으로 펼쳐지고, 글자는 크게 나타났다가 제자리 크기로 (0.22초)
                const float In = 0.22f, Out = 0.3f;
                for (float t = 0f; t < In; t += Time.unscaledDeltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / In);
                    band.localScale = new Vector3(k, 1f, 1f);
                    title.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k);
                    SetAlpha(k);
                    yield return null;
                }
                band.localScale = Vector3.one;
                title.transform.localScale = Vector3.one;
                SetAlpha(1f);
                for (float t = 0f; t < it.hold; t += Time.unscaledDeltaTime) yield return null;
                if (stage != null && stage.IsOver && queue.Count == 0) { playing = false; yield break; }   // 결과 창이 나올 때까지 그대로
                for (float t = 0f; t < Out; t += Time.unscaledDeltaTime)
                {
                    float k = 1f - t / Out;
                    SetAlpha(k);
                    title.transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, k);
                    yield return null;
                }
                band.gameObject.SetActive(false);
            }
            playing = false;
        }

        // 결과 창이 열릴 때 띠를 치운다 (패배의 어두운 화면은 남긴다)
        public void HideBand()
        {
            queue.Clear();
            if (playRoutine != null) StopCoroutine(playRoutine);
            playing = false;
            if (band != null) band.gameObject.SetActive(false);
        }

        void SetAlpha(float a)
        {
            Color c = bandImage.color;
            c.a = 0.72f * a;
            bandImage.color = c;
            title.alpha = a;
            sub.alpha = a;
        }

        // 승리: 띠 아래쪽에서 금빛 반짝이가 터진다 (게임 화면 좌표. 띠와 겹치면 가려진다)
        IEnumerator Confetti()
        {
            Camera cam = Camera.main;
            if (cam == null) yield break;
            for (int i = 0; i < 4; i++)
            {
                Vector3 c = cam.ViewportToWorldPoint(new Vector3(Random.Range(0.25f, 0.75f), Random.Range(0.3f, 0.48f), -cam.transform.position.z));
                c.z = 0f;
                Fx.Sparkles(c, Fx.Gold, 12, 3f, 0.24f);
                Fx.LevelUp(c + Vector3.down * 0.4f);
                float wait = 0.22f;
                for (float t = 0f; t < wait; t += Time.unscaledDeltaTime) yield return null;
            }
        }

        // 패배: 0.8초에 걸쳐 화면이 어두워진다
        IEnumerator Darken()
        {
            dim.gameObject.SetActive(true);
            dim.transform.SetAsFirstSibling();
            for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
            {
                dim.color = new Color(0f, 0f, 0f, 0.45f * t / 0.8f);
                yield return null;
            }
            dim.color = new Color(0f, 0f, 0f, 0.45f);
        }
    }
}
