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

        public void Refresh(string price, bool available, Color accent)
        {
            cost.text = price;
            cost.color = available ? accent : new Color32(210, 168, 164, 255);
            button.interactable = available;
            icon.alpha = available ? 1f : 0.45f;
        }

        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(true);
        public void OnPointerExit(PointerEventData eventData) => Hovered?.Invoke(false);
    }
}
