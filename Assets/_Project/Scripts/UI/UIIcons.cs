using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 12/16 UI 아이콘 (사용자 그림 "판타지 타워디펜스 아이콘 모음", Tools/cut_icons.ps1 → Resources/UI/Icon_<이름>.png)
    //   Sword 칼, Gold 금화 주머니, Gem 마석, Book 연구 책, Cards 카드(덱), Unlock 열린 자물쇠(봉인 해제), Pause 일시정지, Shop 상점 가판대.
    //   씬을 다시 만들지 않고 실행 중에 버튼·글자 옆에 붙인다. 그림이 없으면 아무것도 안 붙인다.
    public static class UIIcons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out Sprite s)) return s;
            Texture2D tex = Resources.Load<Texture2D>("UI/Icon_" + name);
            s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            if (s != null) s.name = "Icon_" + name;
            cache[name] = s;
            return s;
        }

        static Image NewIcon(Transform parent, string name, float size)
        {
            Sprite s = Get(name);
            if (s == null || parent == null) return null;
            Transform old = parent.Find("Icon_" + name);
            if (old != null) return old.GetComponent<Image>();   // 두 번 붙이지 않는다
            var go = new GameObject("Icon_" + name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = s;
            img.preserveAspect = true;
            img.raycastTarget = false;
            ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
            return img;
        }

        // 버튼 안 왼쪽에 아이콘, 글자는 그만큼 오른쪽으로 (글자 상자 왼쪽 여백)
        public static Image AddToButton(Button button, string name, float size, float pad = 8f)
        {
            if (button == null) return null;
            Image img = NewIcon(button.transform, name, size);
            if (img == null) return null;
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(pad, 0f);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                Vector4 m = label.margin;
                m.x = Mathf.Max(m.x, pad + size + 2f);
                label.margin = m;
            }
            return img;
        }

        // 버튼 가운데에 아이콘만 (일시정지처럼 글자 대신)
        public static Image AddCentered(Button button, string name, float size)
        {
            if (button == null) return null;
            Image img = NewIcon(button.transform, name, size);
            if (img == null) return null;
            var rt = (RectTransform)img.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            return img;
        }

        // 글자 바로 왼쪽에 아이콘 (정렬과 상관없이 실제 글자 앞을 따라간다)
        public static Image AddBeforeText(TMP_Text text, string name, float size, float gap = 4f)
        {
            if (text == null) return null;
            Image img = NewIcon(text.transform, name, size);
            if (img == null) return null;
            var follow = img.GetComponent<IconBesideText>();
            if (follow == null) follow = img.gameObject.AddComponent<IconBesideText>();
            follow.text = text;
            follow.gap = gap;
            follow.Place();
            return img;
        }
    }

    // 글자의 실제 왼쪽 끝(textBounds) 앞에 아이콘을 세운다. 글자가 바뀌어도 따라간다
    public class IconBesideText : MonoBehaviour
    {
        public TMP_Text text;
        public float gap = 4f;

        void OnEnable() => Place();
        void LateUpdate() => Place();

        public void Place()
        {
            if (text == null) return;
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            Bounds b = text.textBounds;
            // 창이 막 열린 첫 프레임엔 글자 모양이 아직 안 만들어져 크기가 0 → 그때만 바로 만든다 (상점 "보유 마석" 아이콘이 창 왼쪽 끝에 붙던 것)
            if (b.size.x <= 0.01f && !string.IsNullOrEmpty(text.text)) { text.ForceMeshUpdate(); b = text.textBounds; }
            Vector2 center = text.rectTransform.rect.center;
            float left = b.size.x > 0.01f ? b.min.x : text.rectTransform.rect.xMin;
            float midY = b.size.y > 0.01f ? b.center.y : center.y;
            rt.anchoredPosition = new Vector2(left - gap - center.x, midY - center.y);
        }
    }
}
