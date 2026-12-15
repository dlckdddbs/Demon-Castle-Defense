using System;
using System.Collections;
using System.Collections.Generic;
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
        public bool consumable = true;   // 마석: 여러 번 살 수 있다 / 광고 제거·계약: 한 번 사면 끝 (13강 소모형·비소모형)
        public string desc = "";
        public string icon = "Gem";
    }

    // 상품표: 가격과 지급량은 여기 한 곳에서만 정한다
    public static class ShopCatalog
    {
        public static readonly Product[] Products =
        {
            new Product { id = "gem_100", name = "마석 100개", gems = 100, priceWon = 1100 },
            new Product { id = "gem_600", name = "마석 600개", gems = 600, priceWon = 5500 },
            new Product { id = Payments.NoAds, name = "광고 제거", priceWon = 3300, consumable = false, icon = "Shop",
                          desc = "전면 광고가 사라진다. 보상 광고는 그대로" },
        };

        // 마석으로 사는 장비 1개 값 (방패·검·활·총, 로비에서만)
        public const int EquipGemPrice = 10;
    }

    // 마석 상점: 상품 목록 → 결제 확인 → "결제 중..." → 결과 5가지 → 서버 기록·지급 (13강, 결과·기록은 Payments)
    //   성공: 지급하고 화면 갱신 / 취소: 아무 일 없음 / 실패: 알리고 다시 시도 / 이미 보유: 결제 창 없이 "구매 완료"
    //   대기: "결제 대기 중" → 잠시 뒤 스스로 완료되고 화면이 바뀐다
    // 로비의 상점 버튼과, 마석이 모자란 순간(부활 창)에 열린다. 씬이 바뀌어도 남는다.
    public class ShopOverlay : MonoBehaviour
    {
        static ShopOverlay instance;
        public static bool IsOpen => instance != null && instance.screen.activeSelf;
        public static event Action Purchased;

        static readonly Color BuyColor = UIKit.Hex("#7A2E2E");
        static readonly Color OwnedColor = UIKit.Hex("#2F5A3A");

        class Row
        {
            public Product product;
            public Button buy;
            public TextMeshProUGUI label;
        }

        class EquipRow
        {
            public EquipmentData item;
            public Button buy;
            public TextMeshProUGUI label, count;
        }

        GameObject screen;
        GameObject dialog;
        TextMeshProUGUI gemsText, noticeText, modeLabel;
        TextMeshProUGUI dialogTitle, dialogText, payLabel, cancelLabel;
        Button payButton, cancelButton, okButton;
        readonly List<Row> rows = new List<Row>();
        readonly List<EquipRow> equipRows = new List<EquipRow>();
        Transform boxT;
        bool buyingEquip;   // 마석으로 장비를 사는 중 (서버 지갑 차감 대기)
        Product pending;
        bool paying;
        bool afterFail;   // 실패 뒤 창: 결제 버튼 = 다시 시도, 취소 버튼 = 닫기 (취소 기록 안 함)
        Action onClosed;

        // towers: 로비의 전체 타워 (그 타워들이 쓰는 장비를 마석으로 판다). 전투 중(부활 창)에 열면 장비 줄은 잠긴다
        public static void Open(Action closed = null, IList<TowerData> towers = null)
        {
            if (instance == null)
            {
                var go = new GameObject("ShopOverlay");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<ShopOverlay>();
                instance.Build();
            }
            if (towers != null) instance.SetEquipment(towers);
            instance.Show(closed);
        }

        public static void CloseIfOpen()
        {
            if (IsOpen) instance.Close();
        }

        void OnDestroy()
        {
            Payments.Changed -= OnPaymentsChanged;
            if (instance == this) instance = null;
        }

        void Show(Action closed)
        {
            onClosed = closed;
            screen.SetActive(true);
            dialog.SetActive(false);
            Notice(Payments.LastNotice);
            Payments.ClearNotice();
            Refresh();
        }

        void Close()
        {
            if (paying) return;
            screen.SetActive(false);
            Action callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        // 대기 결제 완료·복원 완료·마석 사용 → 열려 있으면 바로 다시 그린다
        void OnPaymentsChanged()
        {
            if (screen == null) return;
            if (IsOpen && !string.IsNullOrEmpty(Payments.LastNotice))
            {
                Notice(Payments.LastNotice);
                Payments.ClearNotice();
            }
            Refresh();
            Purchased?.Invoke();
        }

        void Notice(string text) => noticeText.text = text ?? "";

        void Refresh()
        {
            gemsText.text = "보유 마석 " + SaveService.Profile.gems;
            modeLabel.text = "결제 테스트: " + Payments.ModeName(Payments.Mode);
            if (!Payments.Loaded) Notice("마석과 구매 기록을 불러오는 중...");
            else if (noticeText.text.StartsWith("마석과 구매 기록")) Notice("");
            foreach (Row r in rows)
            {
                Product p = r.product;
                var image = (Image)r.buy.targetGraphic;
                if (!Payments.Loaded) { r.label.text = "불러오는 중"; image.color = BuyColor; UIKit.SetAffordable(r.buy, false); }
                else if (Payments.IsPending(p.id)) { r.label.text = "대기 중"; image.color = BuyColor; UIKit.SetAffordable(r.buy, false); }
                else if (!p.consumable && Payments.IsOwned(p.id)) { r.label.text = "구매 완료"; image.color = OwnedColor; UIKit.SetAffordable(r.buy, true); }
                else { r.label.text = p.priceWon.ToString("N0") + "원"; image.color = BuyColor; UIKit.SetAffordable(r.buy, true); }
            }
            // 장비 줄: 전투 중에는 잠근다 (판이 끝날 때 창고 수를 그 판 기준으로 다시 쓰기 때문, StageManager.EndStage)
            bool inBattle = StageManager.Instance != null;
            PlayerProfile prof = SaveService.Profile;
            foreach (EquipRow e in equipRows)
            {
                int have = EquipmentRules.Count(prof, e.item.id);
                e.count.text = "보유 " + have + " / " + EquipmentRules.Cap;
                bool can = false;
                if (inBattle) e.label.text = "지도에서 구매";
                else if (!Payments.Loaded) e.label.text = "불러오는 중";
                else if (have >= EquipmentRules.Cap) e.label.text = "최대";
                else if (buyingEquip) e.label.text = "구매 중";
                else { e.label.text = "마석 " + ShopCatalog.EquipGemPrice; can = prof.gems >= ShopCatalog.EquipGemPrice; }
                UIKit.SetAffordable(e.buy, can);
            }
        }

        void SetEquipment(IList<TowerData> towers)
        {
            if (equipRows.Count > 0 || boxT == null) return;
            List<EquipmentData> items = EquipmentRules.UsedBy(towers);
            for (int i = 0; i < items.Count && i < 4; i++)
            {
                EquipmentData item = items[i];
                Image row = UIKit.Panel(boxT, "Equip" + i, UIKit.Hex("#3A2B28"));
                UIKit.Place(row.rectTransform, new Vector2(270f, 62f - i * 64f), new Vector2(500f, 56f));
                var icon = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
                icon.transform.SetParent(row.transform, false);
                icon.sprite = item.icon != null ? item.icon : FxSprites.EquipmentIcon(item.id, item.placeholderColor);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                UIKit.Place(icon.rectTransform, new Vector2(-218f, 0f), new Vector2(44f, 44f));
                var nameLabel = UIKit.Label(row.transform, "Name", item.displayName, 26, Color.white, TextAlignmentOptions.MidlineLeft);
                UIKit.Place(nameLabel.rectTransform, new Vector2(-122f, 0f), new Vector2(140f, 36f));
                var count = UIKit.Label(row.transform, "Count", "", 18, UIKit.Hex("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
                UIKit.Place(count.rectTransform, new Vector2(15f, 0f), new Vector2(130f, 30f));
                Button buy = UIKit.Button(row.transform, "Buy", "", 22, BuyColor, out TextMeshProUGUI label);
                UIKit.Place((RectTransform)buy.transform, new Vector2(165f, 0f), new Vector2(150f, 44f));
                buy.onClick.AddListener(() => BuyEquipment(item));
                equipRows.Add(new EquipRow { item = item, buy = buy, label = label, count = count });
            }
            dialog.transform.SetAsLastSibling();   // 결제 확인 창이 장비 줄보다 위에 뜨게
        }

        void BuyEquipment(EquipmentData item)
        {
            if (paying || buyingEquip || !Payments.Loaded || StageManager.Instance != null) return;
            PlayerProfile p = SaveService.Profile;
            if (EquipmentRules.Count(p, item.id) >= EquipmentRules.Cap) { Notice(item.displayName + ": 이미 최대 " + EquipmentRules.Cap + "개"); return; }
            if (p.gems < ShopCatalog.EquipGemPrice) { Notice("마석이 부족합니다. 왼쪽에서 마석을 충전하세요"); return; }
            StartCoroutine(BuyEquipmentRoutine(item));
        }

        // 마석으로 장비 1개: 서버 지갑을 먼저 깎고(실패하면 지급 안 함) 창고에 +1 → 한 번에 저장 (Payments.SpendGems, coin_spend where=equip_id)
        IEnumerator BuyEquipmentRoutine(EquipmentData item)
        {
            buyingEquip = true;
            Refresh();
            bool ok = false;
            yield return Payments.SpendGems(ShopCatalog.EquipGemPrice, "equip_" + item.id, r => ok = r,
                () => EquipmentRules.SetCount(SaveService.Profile, item.id, EquipmentRules.Count(SaveService.Profile, item.id) + 1));
            buyingEquip = false;
            Notice(ok ? item.displayName + " +1  (보유 " + EquipmentRules.Count(SaveService.Profile, item.id) + "/" + EquipmentRules.Cap + ", 마석 -" + ShopCatalog.EquipGemPrice + ")"
                      : "구매하지 못했습니다 (마석은 그대로). 다시 시도해 주세요");
            Refresh();
        }

        void Ask(Product product)
        {
            if (paying || !Payments.Loaded) return;
            if (!product.consumable && Payments.IsOwned(product.id))
            {
                // 이미 보유: 결제 창을 띄우지 않는다 (결과 AlreadyOwned만 기록)
                StartCoroutine(Payments.Buy(product, _ => Notice("이미 가진 상품입니다: " + product.name)));
                return;
            }
            pending = product;
            afterFail = false;
            dialog.SetActive(true);
            dialogTitle.text = "결제 확인";
            dialogText.text = product.name + "\n" + product.priceWon.ToString("N0") + "원\n\n<size=20><color=#9A8F86>실제 돈이 나가지 않는 테스트 결제입니다</color></size>";
            ShowChoice("결제하기", "취소");
        }

        void ShowChoice(string pay, string cancel)
        {
            payLabel.text = pay;
            cancelLabel.text = cancel;
            payButton.gameObject.SetActive(true);
            cancelButton.gameObject.SetActive(true);
            okButton.gameObject.SetActive(false);
        }

        void ShowOk()
        {
            payButton.gameObject.SetActive(false);
            cancelButton.gameObject.SetActive(false);
            okButton.gameObject.SetActive(true);
        }

        void OnCancel()
        {
            if (!afterFail) Payments.Cancel(pending);   // 취소: 아무 일도 일어나지 않는다 (기록만)
            dialog.SetActive(false);
        }

        IEnumerator PayRoutine()
        {
            paying = true;
            payButton.gameObject.SetActive(false);
            cancelButton.gameObject.SetActive(false);
            okButton.gameObject.SetActive(false);
            dialogTitle.text = "결제 확인";
            dialogText.text = "결제 중...";
            PurchaseState state = PurchaseState.Failed;
            yield return Payments.Buy(pending, s => state = s);
            paying = false;
            afterFail = false;
            switch (state)
            {
                case PurchaseState.Success:
                    dialogTitle.text = "결제 완료";
                    dialogText.text = pending.gems > 0 ? "마석 +" + pending.gems : pending.name + "\n<size=20><color=#6A5F56>" + pending.desc + "</color></size>";
                    ShowOk();
                    break;
                case PurchaseState.Pending:
                    dialogTitle.text = "결제 대기 중";
                    dialogText.text = pending.name + "\n\n<size=20><color=#6A5F56>결제 승인을 기다리는 중입니다.\n잠시 뒤 자동으로 완료됩니다</color></size>";
                    ShowOk();
                    break;
                case PurchaseState.AlreadyOwned:
                    dialogTitle.text = "구매 완료";
                    dialogText.text = pending.name + "\n이미 가진 상품입니다";
                    ShowOk();
                    break;
                default:
                    afterFail = true;
                    dialogTitle.text = "결제 실패";
                    dialogText.text = pending.name + "\n\n<size=20><color=#6A5F56>결제가 승인되지 않았습니다 (돈은 나가지 않음).\n다시 시도해 주세요</color></size>";
                    ShowChoice("다시 시도", "닫기");
                    break;
            }
            Refresh();
        }

        void CycleTestMode()
        {
            Payments.Mode = (PayTestMode)(((int)Payments.Mode + 1) % 3);
            Refresh();
        }

        void Build()
        {
            Canvas canvas = UIKit.Overlay(transform, "ShopCanvas", 900);
            Image dim = UIKit.Panel(canvas.transform, "Shop", UIKit.DimColor);   // 12/15 Linear 색 공간이라 0.6은 거의 안 어두웠다 (12/16 0.8 → 0.92)
            UIKit.Stretch(dim.rectTransform);
            screen = dim.gameObject;

            Image box = UIKit.Panel(dim.transform, "Box", UIKit.Hex("#2A1E1E"));
            UIKit.Place(box.rectTransform, Vector2.zero, new Vector2(1100f, 560f));   // 12/16 왼쪽 마석 충전 · 오른쪽 장비 구매
            boxT = box.transform;
            var title = UIKit.Label(box.transform, "Title", "마석 상점", 40, UIKit.Hex("#FFD166"));
            UIKit.Place(title.rectTransform, new Vector2(0f, 238f), new Vector2(500f, 56f));
            gemsText = UIKit.Label(box.transform, "Gems", "보유 마석 0", 24, UIKit.Hex("#C9B8E8"));
            UIKit.Place(gemsText.rectTransform, new Vector2(0f, 196f), new Vector2(500f, 32f));
            UIIcons.AddBeforeText(gemsText, "Gem", 26f);   // 12/16 아이콘
            noticeText = UIKit.Label(box.transform, "Notice", "", 18, UIKit.Hex("#9BE09B"));
            UIKit.Place(noticeText.rectTransform, new Vector2(0f, 162f), new Vector2(1000f, 26f));
            var leftHead = UIKit.Label(box.transform, "LeftHead", "마석 충전  <size=70%><color=#B8AFC4>테스트 결제</color></size>", 24, UIKit.Hex("#C9B8E8"));
            UIKit.Place(leftHead.rectTransform, new Vector2(-270f, 112f), new Vector2(500f, 32f));
            var rightHead = UIKit.Label(box.transform, "RightHead", "장비 구매  <size=70%><color=#B8AFC4>마석 " + ShopCatalog.EquipGemPrice + "개에 1개 · 지도 화면에서</color></size>", 24, UIKit.Hex("#C9B8E8"));
            UIKit.Place(rightHead.rectTransform, new Vector2(270f, 112f), new Vector2(500f, 32f));

            for (int i = 0; i < ShopCatalog.Products.Length; i++)
            {
                Product product = ShopCatalog.Products[i];
                float y = 58f - i * 82f;
                Image row = UIKit.Panel(box.transform, "Row" + i, UIKit.Hex("#3A2B28"));
                UIKit.Place(row.rectTransform, new Vector2(-270f, y), new Vector2(500f, 70f));
                bool hasDesc = !string.IsNullOrEmpty(product.desc);
                var nameLabel = UIKit.Label(row.transform, "Name", product.name, 28, Color.white, TextAlignmentOptions.MidlineLeft);
                UIKit.Place(nameLabel.rectTransform, new Vector2(-55f, hasDesc ? 12f : 0f), new Vector2(270f, 40f));   // 12/16 왼쪽에 아이콘 자리
                UIIcons.AddBeforeText(nameLabel, product.icon, 40f, 6f);
                if (hasDesc)
                {
                    var desc = UIKit.Label(row.transform, "Desc", product.desc, 15, UIKit.Hex("#B8AFC4"), TextAlignmentOptions.MidlineLeft);
                    UIKit.Place(desc.rectTransform, new Vector2(-55f, -18f), new Vector2(270f, 24f));
                }
                Button buy = UIKit.Button(row.transform, "Buy", product.priceWon.ToString("N0") + "원", 26, BuyColor, out TextMeshProUGUI buyLabel);
                UIKit.Place((RectTransform)buy.transform, new Vector2(160f, 0f), new Vector2(150f, 50f));
                buy.onClick.AddListener(() => Ask(product));
                rows.Add(new Row { product = product, buy = buy, label = buyLabel });
            }

            Button close = UIKit.Button(box.transform, "Close", "닫기", 26, UIKit.Hex("#5A3A2E"), out _);
            UIKit.Place((RectTransform)close.transform, new Vector2(0f, -218f), new Vector2(200f, 54f));
            close.onClick.AddListener(Close);

            // 발표용 결제 테스트 모드 (정상 → 항상 실패 → 대기)
            Button mode = UIKit.Button(box.transform, "TestMode", "", 15, UIKit.Hex("#3A2E3E"), out modeLabel);
            UIKit.Place((RectTransform)mode.transform, new Vector2(-430f, -240f), new Vector2(170f, 34f));
            mode.onClick.AddListener(CycleTestMode);

            // 결제 확인 창 (상점 위에 겹쳐 뜸)
            Image dialogBg = UIKit.Panel(box.transform, "Payment", new Color(0f, 0f, 0f, 0.85f));
            UIKit.Stretch(dialogBg.rectTransform);
            dialog = dialogBg.gameObject;
            Image card = UIKit.Panel(dialogBg.transform, "Card", UIKit.Hex("#F4EBDD"));
            UIKit.Place(card.rectTransform, Vector2.zero, new Vector2(440f, 300f));
            dialogTitle = UIKit.Label(card.transform, "Title", "결제 확인", 26, UIKit.Hex("#2A1E1E"));
            UIKit.Place(dialogTitle.rectTransform, new Vector2(0f, 118f), new Vector2(400f, 36f));
            dialogText = UIKit.Label(card.transform, "Text", "", 30, UIKit.Hex("#2A1E1E"));
            UIKit.Place(dialogText.rectTransform, new Vector2(0f, 20f), new Vector2(410f, 150f));
            payButton = UIKit.Button(card.transform, "Pay", "결제하기", 24, UIKit.Hex("#2F7A4A"), out payLabel);
            UIKit.Place((RectTransform)payButton.transform, new Vector2(-100f, -108f), new Vector2(170f, 50f));
            cancelButton = UIKit.Button(card.transform, "Cancel", "취소", 24, UIKit.Hex("#7A6A5E"), out cancelLabel);
            UIKit.Place((RectTransform)cancelButton.transform, new Vector2(100f, -108f), new Vector2(170f, 50f));
            okButton = UIKit.Button(card.transform, "Ok", "확인", 24, UIKit.Hex("#2F7A4A"), out _);
            UIKit.Place((RectTransform)okButton.transform, new Vector2(0f, -108f), new Vector2(170f, 50f));
            payButton.onClick.AddListener(() => { if (!paying) StartCoroutine(PayRoutine()); });
            cancelButton.onClick.AddListener(OnCancel);
            okButton.onClick.AddListener(() => dialog.SetActive(false));

            Payments.Changed += OnPaymentsChanged;
            screen.SetActive(false);
        }

        // 테스트용: 열린 상점에서 결제 확인 창까지 (실제 결제는 하지 않음)
        public static void DevAsk(string productId)
        {
            if (instance == null) return;
            foreach (Product p in ShopCatalog.Products)
                if (p.id == productId) instance.Ask(p);
        }

        public static void DevPay() { if (instance != null && !instance.paying) instance.StartCoroutine(instance.PayRoutine()); }
    }
}
