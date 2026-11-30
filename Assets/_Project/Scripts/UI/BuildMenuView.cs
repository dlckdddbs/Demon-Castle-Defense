using System;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 빈 슬롯 주위에 뜨는 원형 건설 메뉴. 이 컴포넌트는 항상 켜 두고 ring만 켜고 끈다.
    public class BuildMenuView : MonoBehaviour
    {
        public RectTransform ring;           // 슬롯 위치로 옮겨지는 메뉴 본체
        public BuildOption[] options = new BuildOption[0];
        public float edgeMargin = 120f;      // 화면 가장자리에서 메뉴가 잘리지 않게

        public Color affordable = new Color(1f, 0.85f, 0.4f);
        public Color notEnough = new Color(1f, 0.42f, 0.38f);
        public Color lockedTint = new Color(0.42f, 0.42f, 0.42f);

        public event Action<TowerData> OptionChosen;
        public event Action<TowerData> OptionHovered;

        public bool IsOpen => ring.gameObject.activeSelf;

        void Awake()
        {
            foreach (BuildOption option in options)
            {
                BuildOption o = option;
                o.button.onClick.AddListener(() => { if (o.Data != null) OptionChosen?.Invoke(o.Data); });
                o.Hovered += data => OptionHovered?.Invoke(data);
            }
        }

        public void Show(Vector3 worldPosition, IList<TowerData> towers, int gold)
        {
            ring.gameObject.SetActive(true);

            var area = (RectTransform)transform;
            Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 screen = Camera.main.WorldToScreenPoint(worldPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, uiCamera, out Vector2 local);
            Vector2 half = area.rect.size * 0.5f;
            local.x = Mathf.Clamp(local.x, -half.x + edgeMargin, half.x - edgeMargin);
            local.y = Mathf.Clamp(local.y, -half.y + edgeMargin, half.y - edgeMargin - 56f);   // 상단 바 아래로
            ring.anchoredPosition = local;

            for (int i = 0; i < options.Length; i++)
            {
                bool used = i < towers.Count && towers[i] != null;
                options[i].gameObject.SetActive(used);
                if (used) options[i].Set(towers[i]);
            }
            Refresh(gold);
        }

        public void Refresh(int gold)
        {
            foreach (BuildOption option in options)
                if (option.gameObject.activeSelf && option.Data != null)
                    option.Apply(gold >= option.Data.buildCost, affordable, notEnough, lockedTint);
        }

        public void Hide()
        {
            ring.gameObject.SetActive(false);
            OptionHovered?.Invoke(null);
        }

        public void ShakeOption(TowerData data)
        {
            foreach (BuildOption option in options)
                if (option.Data == data && option.gameObject.activeInHierarchy) StartCoroutine(option.Shake());
        }
    }
}
