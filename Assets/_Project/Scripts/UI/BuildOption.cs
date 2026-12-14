using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DemonCastle
{
    // 원형 건설 메뉴의 버튼 하나 (타워 1종)
    public class BuildOption : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Button button;
        public Image icon;
        public TMP_Text nameText;
        public TMP_Text costText;
        public GameObject lockBadge;   // "2단계"

        public TowerData Data { get; private set; }
        public bool Locked => Data == null || Data.prefab == null;
        public event Action<TowerData> Hovered;

        public void Set(TowerData data)
        {
            Data = data;
            nameText.text = data.displayName;
            costText.text = data.buildCost > 0 || !data.id.StartsWith("general_") ? data.buildCost.ToString() : "간부";
            if (data.icon != null)
            {
                icon.sprite = data.icon;
                icon.preserveAspect = true;
            }
        }

        public void Apply(bool canAfford, Color affordable, Color notEnough, Color lockedTint)
        {
            lockBadge.SetActive(Locked);
            costText.gameObject.SetActive(!Locked);
            button.interactable = !Locked;
            Color normal = Data.icon != null ? Color.white : Data.placeholderColor;
            icon.color = Locked ? lockedTint : normal;
            costText.color = canAfford ? affordable : notEnough;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!Locked) Hovered?.Invoke(Data);
        }

        public void OnPointerExit(PointerEventData eventData) => Hovered?.Invoke(null);

        // 골드가 모자랄 때 버튼을 좌우로 흔든다 (일시정지 중에도 보이게 unscaled 시간)
        public IEnumerator Shake()
        {
            var rt = (RectTransform)button.transform;
            Vector2 origin = rt.anchoredPosition;
            for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 60f) * 6f, 0f);
                yield return null;
            }
            rt.anchoredPosition = origin;
        }
    }
}
