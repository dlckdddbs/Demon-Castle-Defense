using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 더미 결제 상품 (실제 돈이 오가지 않음). 발표 4번 장: 상품 2개 이상과 가격
    public class Product
    {
        public string id;
        public string name;
        public int gems;
        public int priceWon;
    }

    public static class ShopCatalog
    {
        public static readonly Product[] Products =
        {
            new Product { id = "gem_100", name = "마석 100개", gems = 100, priceWon = 1100 },
            new Product { id = "gem_600", name = "마석 600개", gems = 600, priceWon = 5500 },
        };
    }

    // 마석 상점: 상품 목록 → 결제 확인 → "결제 중..." → 지급 → 계정에 저장 (기말 안내: 상품 목록, 구매, 지급의 흐름)
    // 로비의 상점 버튼과, 마석이 모자란 순간(부활 창)에 열린다. 씬이 바뀌어도 남는다.
    public class ShopOverlay : MonoBehaviour
    {
        static ShopOverlay instance;
        public static bool IsOpen => instance != null && instance.screen.activeSelf;
        public static event Action Purchased;

        GameObject screen;
        GameObject dialog;
        TextMeshProUGUI gemsText;
        TextMeshProUGUI dialogText;
        Button payButton, cancelButton, okButton;
        Product pending;
        Action onClosed;

        public static void Open(Action closed = null)
        {
            if (instance == null)
            {
                var go = new GameObject("ShopOverlay");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ShopOverlay>();
                instance.Build();
            }
            instance.Show(closed);
        }

        public static void CloseIfOpen()
        {
            if (IsOpen) instance.Close();
        }

        void Show(Action closed)
        {
            onClosed = closed;
            screen.SetActive(true);
            dialog.SetActive(false);
            RefreshGems();
        }

        void Close()
        {
            screen.SetActive(false);
            Action callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        void RefreshGems() => gemsText.text = "보유 마석 " + SaveService.Profile.gems;

        void Ask(Product product)
        {
            pending = product;
            dialog.SetActive(true);
            dialogText.text = product.name + "\n" + product.priceWon.ToString("N0") + "원\n\n<size=20><color=#9A8F86>실제 돈이 나가지 않는 테스트 결제입니다</color></size>";
            payButton.gameObject.SetActive(true);
            cancelButton.gameObject.SetActive(true);
            okButton.gameObject.SetActive(false);
        }

        IEnumerator PayRoutine()
        {
            payButton.gameObject.SetActive(false);
            cancelButton.gameObject.SetActive(false);
            dialogText.text = "결제 중...";
            yield return new WaitForSecondsRealtime(1f);
            Grant(pending);
            dialogText.text = "결제 완료!\n마석 +" + pending.gems;
            okButton.gameObject.SetActive(true);
        }

        // 지급: 계정의 마석을 늘리고 구매 기록을 남긴 뒤 저장
        void Grant(Product product)
        {
            PlayerProfile profile = SaveService.Profile;
            profile.gems += product.gems;
            profile.purchases.Add(new PurchaseRecord
            {
                productId = product.id, priceWon = product.priceWon, gems = product.gems, time = DateTime.UtcNow.ToString("o"),
            });
            SaveService.Save();
            GameEvents.Track(GameEvents.Purchase, "product=" + product.id + " price=" + product.priceWon + " gems=" + profile.gems);
            RefreshGems();
            Purchased?.Invoke();
        }

        void Build()
        {
            Canvas canvas = UIKit.Overlay(transform, "ShopCanvas", 900);
            Image dim = UIKit.Panel(canvas.transform, "Shop", new Color(0f, 0f, 0f, 0.6f));
            UIKit.Stretch(dim.rectTransform);
            screen = dim.gameObject;

            Image box = UIKit.Panel(dim.transform, "Box", UIKit.Hex("#2A1E1E"));
            UIKit.Place(box.rectTransform, Vector2.zero, new Vector2(560f, 420f));
            var title = UIKit.Label(box.transform, "Title", "마석 상점", 40, UIKit.Hex("#FFD166"));
            UIKit.Place(title.rectTransform, new Vector2(0f, 165f), new Vector2(500f, 56f));
            gemsText = UIKit.Label(box.transform, "Gems", "보유 마석 0", 24, UIKit.Hex("#C9B8E8"));
            UIKit.Place(gemsText.rectTransform, new Vector2(0f, 118f), new Vector2(500f, 32f));

            for (int i = 0; i < ShopCatalog.Products.Length; i++)
            {
                Product product = ShopCatalog.Products[i];
                float y = 45f - i * 82f;
                Image row = UIKit.Panel(box.transform, "Row" + i, UIKit.Hex("#3A2B28"));
                UIKit.Place(row.rectTransform, new Vector2(0f, y), new Vector2(480f, 68f));
                var nameLabel = UIKit.Label(row.transform, "Name", product.name, 28, Color.white, TextAlignmentOptions.MidlineLeft);
                UIKit.Place(nameLabel.rectTransform, new Vector2(-80f, 0f), new Vector2(280f, 60f));
                Button buy = UIKit.Button(row.transform, "Buy", product.priceWon.ToString("N0") + "원", 26, UIKit.Hex("#7A2E2E"), out _);
                UIKit.Place((RectTransform)buy.transform, new Vector2(150f, 0f), new Vector2(150f, 50f));
                buy.onClick.AddListener(() => Ask(product));
            }

            Button close = UIKit.Button(box.transform, "Close", "닫기", 26, UIKit.Hex("#5A3A2E"), out _);
            UIKit.Place((RectTransform)close.transform, new Vector2(0f, -165f), new Vector2(200f, 54f));
            close.onClick.AddListener(Close);

            // 결제 확인 창 (상점 위에 겹쳐 뜸)
            Image dialogBg = UIKit.Panel(box.transform, "Payment", new Color(0f, 0f, 0f, 0.75f));
            UIKit.Stretch(dialogBg.rectTransform);
            dialog = dialogBg.gameObject;
            Image card = UIKit.Panel(dialogBg.transform, "Card", UIKit.Hex("#F4EBDD"));
            UIKit.Place(card.rectTransform, Vector2.zero, new Vector2(420f, 280f));
            var cardTitle = UIKit.Label(card.transform, "Title", "결제 확인", 26, UIKit.Hex("#2A1E1E"));
            UIKit.Place(cardTitle.rectTransform, new Vector2(0f, 110f), new Vector2(380f, 36f));
            dialogText = UIKit.Label(card.transform, "Text", "", 30, UIKit.Hex("#2A1E1E"));
            UIKit.Place(dialogText.rectTransform, new Vector2(0f, 20f), new Vector2(380f, 140f));
            payButton = UIKit.Button(card.transform, "Pay", "결제하기", 24, UIKit.Hex("#2F7A4A"), out _);
            UIKit.Place((RectTransform)payButton.transform, new Vector2(-95f, -100f), new Vector2(170f, 50f));
            cancelButton = UIKit.Button(card.transform, "Cancel", "취소", 24, UIKit.Hex("#7A6A5E"), out _);
            UIKit.Place((RectTransform)cancelButton.transform, new Vector2(95f, -100f), new Vector2(170f, 50f));
            okButton = UIKit.Button(card.transform, "Ok", "확인", 24, UIKit.Hex("#2F7A4A"), out _);
            UIKit.Place((RectTransform)okButton.transform, new Vector2(0f, -100f), new Vector2(170f, 50f));
            payButton.onClick.AddListener(() => StartCoroutine(PayRoutine()));
            cancelButton.onClick.AddListener(() => dialog.SetActive(false));
            okButton.onClick.AddListener(() => dialog.SetActive(false));

            screen.SetActive(false);
        }
    }
}
