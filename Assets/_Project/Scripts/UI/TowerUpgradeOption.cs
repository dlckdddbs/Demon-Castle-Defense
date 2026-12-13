using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DemonCastle
{
    public class TowerUpgradeOption : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Button button;
        public CanvasGroup icon;
        public TMP_Text cost;

        public event Action<bool> Hovered;

        TMP_Text badge;   // Lv3 진화·개조 버튼일 때 아이콘(동전, 장비) 대신 보이는 글자 (A / B / C)

        public void Refresh(string price, bool available, Color accent, string letter = null, bool locked = false, float letterSize = 34f)
        {
            cost.text = price;
            cost.color = available ? accent : new Color32(210, 168, 164, 255);
            button.interactable = available;
            bool lettered = !string.IsNullOrEmpty(letter);
            icon.alpha = lettered ? 0f : available ? 1f : 0.45f;
            if (lettered)
            {
                EnsureBadge();
                // 잠긴 갈래(봉인된 장비 개조)는 글자 위에 "잠김"을 작게 얹는다 (Jua 폰트에 자물쇠 그림 글자가 없다)
                badge.text = locked ? "<size=15><color=#C4BAD6>잠김</color></size>\n" + letter : letter;
                badge.lineSpacing = locked ? -18f : 0f;
                badge.fontSize = letterSize;
                badge.color = available ? accent : new Color32(210, 168, 164, 160);
            }
            if (badge) badge.gameObject.SetActive(lettered);
        }

        // 씬을 고치지 않고 실행 중에 아이콘 자리에 글자를 하나 만든다
        void EnsureBadge()
        {
            if (badge) return;
            var iconRect = (RectTransform)icon.transform;
            var go = new GameObject("EvolveBadge", typeof(RectTransform));
            go.layer = icon.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(iconRect.parent, false);
            rt.anchorMin = iconRect.anchorMin;
            rt.anchorMax = iconRect.anchorMax;
            rt.pivot = iconRect.pivot;
            rt.anchoredPosition = iconRect.anchoredPosition;
            rt.sizeDelta = iconRect.sizeDelta;
            var text = go.AddComponent<TextMeshProUGUI>();
            text.font = cost.font;
            text.fontSize = 34f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            badge = text;
        }

        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(true);
        public void OnPointerExit(PointerEventData eventData) => Hovered?.Invoke(false);
    }
}
