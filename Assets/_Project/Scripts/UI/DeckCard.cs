using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DemonCastle
{
    // 덱 편성 화면의 타워 카드 한 장: 아이콘, 이름, 가격, 분류(공격/소환·제물 가능/준비 중), 선택 표시
    public class DeckCard : MonoBehaviour, IPointerEnterHandler
    {
        public Button button;
        public Image frame;
        public Image icon;
        public TMP_Text nameText;
        public TMP_Text costText;
        public TMP_Text tagText;
        public GameObject selectedBadge;

        public TowerData Data { get; private set; }
        public event Action<DeckCard> Clicked;
        public event Action<DeckCard> Hovered;

        static readonly Color FrameNormal = new Color(0.17f, 0.13f, 0.22f, 0.96f);
        static readonly Color FrameSelected = new Color(0.42f, 0.25f, 0.62f, 1f);
        static readonly Color FrameLocked = new Color(0.11f, 0.1f, 0.13f, 0.92f);

        void Awake() => button.onClick.AddListener(() => Clicked?.Invoke(this));

        public void OnPointerEnter(PointerEventData eventData) => Hovered?.Invoke(this);

        public void Set(TowerData data)
        {
            Data = data;
            nameText.text = data.displayName;
            costText.text = data.buildCost + " 골드";
            if (data.icon != null)
            {
                icon.sprite = data.icon;
                icon.preserveAspect = true;
            }
            bool playable = DeckRules.IsPlayable(data);
            string kind = data.role == TowerRole.Summon ? "소환" : "공격";
            if (data.canSacrifice) kind += ", 제물 가능";
            tagText.text = playable ? kind : "준비 중";
        }

        public void SetSelected(bool selected)
        {
            bool playable = DeckRules.IsPlayable(Data);
            frame.color = !playable ? FrameLocked : selected ? FrameSelected : FrameNormal;
            if (selectedBadge) selectedBadge.SetActive(selected);
            // 아이콘이 없으면 임시 색 사각형, 준비 중이면 흐리게
            Color iconColor = Data.icon != null ? Color.white : Data.placeholderColor;
            if (!playable) iconColor = Color.Lerp(iconColor, new Color(0.25f, 0.25f, 0.3f), 0.6f);
            icon.color = iconColor;
            nameText.color = playable ? Color.white : new Color(0.6f, 0.58f, 0.64f);
            tagText.color = !playable ? new Color(0.75f, 0.55f, 0.45f) : Data.canSacrifice ? new Color(1f, 0.62f, 0.55f) : new Color(0.78f, 0.72f, 0.88f);
        }
    }
}
