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
                // 잠긴 갈래(봉인된 장비 개조): 예전엔 글자 위에 "잠김"을 얹었는데 동그라미 테두리에 반쯤 가려져서 뺐다.
                //   아래 값 칸의 "봉인 0/10"과 회색 글자로 잠김을 알린다 (12/15)
                badge.text = letter;
                badge.lineSpacing = 0f;
                badge.fontSize = letterSize;
                badge.color = locked ? new Color32(150, 140, 168, 200) : available ? accent : new Color32(210, 168, 164, 160);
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
            rt.sizeDelta = Vector2.Max(iconRect.sizeDelta, new Vector2(56f, 50f));   // 34pt 글자 한 줄이 들어가게 (가운데 맞춤이라 위치는 그대로)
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
