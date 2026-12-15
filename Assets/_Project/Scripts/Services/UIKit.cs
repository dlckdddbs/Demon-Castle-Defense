using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 광고·상점처럼 씬과 상관없이 코드로 만드는 화면용 도우미 (글꼴은 TMP 기본 = Jua)
    public static class UIKit
    {
        // 12/15: 이 프로젝트는 Linear 색 공간이라 UI 반투명이 숫자보다 훨씬 옅게 섞인다 (알파 0.98 상자도 뒤 글자가 17%쯤 비친다).
        //   글이 있는 창 상자는 완전히 불투명하게. 씬을 다시 짓지 않고 열 때 맞춘다 (덱 편성·봉인 해제·부활·결과 창)
        // 창 뒤 맵을 어둡게 (12/16 점검: 상점·부활 창 뒤가 안 어두워 창이 떠 보였다). Linear 색 공간이라 검정 0.6~0.8은 눈에는 절반 밝기쯤 → 0.92
        public static readonly Color DimColor = new Color(0f, 0f, 0f, 0.92f);

        // 12/16 점검 "살 수 있는지 버튼만 보고는 알 수 없다": 꺼진 버튼을 확실히 회색으로 (바탕 틴트 + 글자 흐리게)
        public static void SetAffordable(Button button, bool can)
        {
            if (button == null) return;
            button.interactable = can;
            ColorBlock cb = button.colors;
            cb.disabledColor = new Color(0.42f, 0.42f, 0.42f, 0.7f);
            button.colors = cb;
            foreach (TMP_Text t in button.GetComponentsInChildren<TMP_Text>(true))
            {
                Color c = t.color;
                c.a = can ? 1f : 0.45f;
                t.color = c;
            }
        }

        public static void MakeOpaque(Transform panel, string child = "Box")
        {
            if (panel == null) return;
            Transform box = panel.Find(child);
            Image image = box != null ? box.GetComponent<Image>() : null;
            if (image == null) return;
            Color c = image.color;
            c.a = 1f;
            image.color = c;
            // Jua에 "…"가 없어서 말줄임 글자는 그릴 때마다 경고를 남기고 어차피 자르기로 바뀐다 → 처음부터 자르기
            foreach (TMP_Text t in panel.GetComponentsInChildren<TMP_Text>(true))
                if (t.overflowMode == TextOverflowModes.Ellipsis) t.overflowMode = TextOverflowModes.Truncate;
        }
        public static Canvas Overlay(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var t = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = alignment;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string name, string label, float size, Color color, out TextMeshProUGUI text)
        {
            Image bg = Panel(parent, name, color);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            text = Label(bg.transform, "Label", label, size, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        // 가운데 기준 배치
        public static void Place(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = alpha;
            return c;
        }
    }
}
