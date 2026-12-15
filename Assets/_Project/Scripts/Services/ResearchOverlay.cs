using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 마왕 연구 화면 (기획서 v2.3 10장, 12/14). 로비의 "마왕 연구" 버튼으로 연다. 마석 상점처럼 실행 중에 만든다.
    //   왼쪽  장비 연구 (무료): 타워마다 3단계, 개조 장비 3 / 5 / 8개, 단계마다 핵심 수치 +5%
    //   오른쪽 마왕의 계약 (결제): 시작 골드 +30/+60/+100, 덱 바꾸기 +1번.
    //         지금은 테스트 결제 (마석 상점과 같은 흐름: 확인 → 결제 중 → 지급·기록·저장). 실제 결제는 사용자가 연결한다.
    public class ResearchOverlay : MonoBehaviour
    {
        static ResearchOverlay instance;
        public static bool IsOpen => instance != null && instance.screen.activeSelf;
        public static event Action Changed;

        class Row
        {
            public TowerData tower;
            public TextMeshProUGUI level, effect, cost;
            public Button button;
        }

        GameObject screen, dialog;
        TextMeshProUGUI dialogText, goldInfo, deckInfo;
        Button payButton, cancelButton, okButton, goldButton, deckButton;
        TextMeshProUGUI goldPrice, deckPrice;
        readonly List<Row> rows = new List<Row>();
        Transform list;
        string pending;   // 결제 창에 띄운 계약 id
        Product pendingProduct;
        bool paying, afterFail;
        TextMeshProUGUI payLabel, cancelLabel;

        public static void Open(IList<TowerData> roster)
        {
            if (instance == null)
            {
                var go = new GameObject("ResearchOverlay");
                instance = go.AddComponent<ResearchOverlay>();   // 로비 씬에만 (씬이 바뀌면 같이 사라진다)
                instance.Build();
            }
            instance.Show(roster);
        }

        public static void Close() { if (IsOpen) instance.screen.SetActive(false); }

        // 테스트용: 열려 있는 화면에서 바로 연구·계약
        public static bool DevResearch(TowerData t) => instance != null && instance.TryResearch(t);
        public static int RowCount => instance != null ? instance.rows.Count : 0;

        void OnDestroy() { Payments.Changed -= OnPaymentsChanged; if (instance == this) instance = null; }

        void OnPaymentsChanged() { if (screen != null && screen.activeSelf) Refresh(); }   // 대기 결제가 끝나면 스스로 갱신

        void Show(IList<TowerData> roster)
        {
            foreach (Row r in rows) Destroy(r.button.transform.parent.gameObject);
            rows.Clear();
            int i = 0;
            foreach (TowerData t in roster)
                if (t != null && t.modEquipment != null) rows.Add(MakeRow(t, i++));
            screen.SetActive(true);
            dialog.SetActive(false);
            Refresh();
        }

        bool TryResearch(TowerData t)
        {
            if (!ResearchRules.TryResearch(SaveService.Profile, t)) return false;
            SaveService.Save();
            Refresh();
            Changed?.Invoke();
            return true;
        }

        static string StatName(TowerData t) => t.id switch
        {
            "poison_mushroom" => "공격력, 독",
            "spider_nest" => "고치 체력 감소",
            _ => t.role == TowerRole.Summon ? "공격력, 소환 체력" : "공격력",
        };

        void Refresh()
        {
            PlayerProfile p = SaveService.Profile;
            foreach (Row r in rows)
            {
                int level = ResearchRules.TowerLevel(p, r.tower);
                r.level.text = level + "<color=#8F86A0> / " + ResearchRules.MaxLevel + "단계</color>";   // 글꼴(Jua)에 ● 같은 기호가 없다
                r.effect.text = StatName(r.tower) + " +" + Mathf.RoundToInt(level * ResearchRules.PerLevel * 100f) + "%";
                bool max = level >= ResearchRules.MaxLevel;
                int have = EquipmentRules.Count(p, r.tower.modEquipment.id);
                int need = ResearchRules.NextCost(p, r.tower);
                r.cost.text = max ? "<color=#8F86A0>완료</color>"
                    : r.tower.modEquipment.displayName + " " + (have >= need ? "<color=#9BE09B>" : "<color=#FF8A7A>") + have + "</color>/" + need;
                UIKit.SetAffordable(r.button, ResearchRules.CanResearch(p, r.tower));
            }

            int gold = ResearchRules.Level(p, ResearchRules.GoldContract);
            goldInfo.text = "시작 골드 +" + ResearchRules.GoldBonus[gold] + "\n<size=78%><color=#B8AFC4>" + gold + " / 3단계, 모든 스테이지" + (gold < 3 ? ". 다음 +" + ResearchRules.GoldBonus[gold + 1] : "") + "</color></size>";
            bool goldWait = Payments.IsPending(ContractProduct(ResearchRules.GoldContract, p).id);
            UIKit.SetAffordable(goldButton, gold < 3 && !goldWait && Payments.Loaded);
            goldPrice.text = gold >= 3 ? "완료" : goldWait ? "대기 중" : ResearchRules.GoldPriceWon[gold].ToString("N0") + "원";
            bool deck = ResearchRules.Level(p, ResearchRules.DeckContract) > 0;
            bool deckWait = Payments.IsPending(ContractProduct(ResearchRules.DeckContract, p).id);
            deckInfo.text = "덱 바꾸기 +1번\n<size=78%><color=#B8AFC4>판마다 " + StageManager.DeckChangesPerRun + "번에서 " + (StageManager.DeckChangesPerRun + 1) + "번으로" + (deck ? " (계약함)" : "") + "</color></size>";
            UIKit.SetAffordable(deckButton, !deck && !deckWait && Payments.Loaded);
            deckPrice.text = deck ? "완료" : deckWait ? "대기 중" : ResearchRules.DeckPriceWon.ToString("N0") + "원";
        }

        // ---------- 마왕의 계약 (테스트 결제, 13강 결제 흐름은 Payments) ----------

        // 계약 한 단계 = 한 번 사면 끝인 상품 (contract_gold_1, contract_gold_2, ..., contract_deck_1)
        static Product ContractProduct(string contract, PlayerProfile p)
        {
            int next = ResearchRules.Level(p, contract) + 1;
            bool goldContract = contract == ResearchRules.GoldContract;
            return new Product
            {
                id = contract + "_" + next,
                name = goldContract ? "마왕의 계약: 시작 골드 +" + ResearchRules.GoldBonus[Mathf.Clamp(next, 0, 3)] : "마왕의 계약: 덱 바꾸기 +1번",
                priceWon = PriceOf(contract, p),
                consumable = false,
            };
        }

        void Ask(string contract)
        {
            if (paying) return;
            PlayerProfile p = SaveService.Profile;
            pending = contract;
            pendingProduct = ContractProduct(contract, p);
            if (Payments.IsPending(pendingProduct.id)) return;
            afterFail = false;
            dialog.SetActive(true);
            dialogText.text = pendingProduct.name + "\n" + pendingProduct.priceWon.ToString("N0") + "원\n\n<size=18><color=#9A8F86>실제 돈이 나가지 않는 테스트 결제입니다</color></size>";
            ShowChoice("결제", "취소");
        }

        void ShowChoice(string pay, string cancel)
        {
            payLabel.text = pay;
            cancelLabel.text = cancel;
            payButton.gameObject.SetActive(true);
            cancelButton.gameObject.SetActive(true);
            okButton.gameObject.SetActive(false);
        }

        static int PriceOf(string contract, PlayerProfile p) => contract == ResearchRules.GoldContract
            ? ResearchRules.GoldPriceWon[Mathf.Clamp(ResearchRules.Level(p, contract), 0, 2)]
            : ResearchRules.DeckPriceWon;

        IEnumerator PayRoutine()
        {
            paying = true;
            payButton.gameObject.SetActive(false);
            cancelButton.gameObject.SetActive(false);
            okButton.gameObject.SetActive(false);
            dialogText.text = "결제 중...";
            string contract = pending;
            Product product = pendingProduct;
            int target = ResearchRules.Level(SaveService.Profile, contract) + 1;
            PurchaseState state = PurchaseState.Failed;
            yield return Payments.Buy(product, s => state = s, () => ApplyContract(contract, target, product.priceWon));
            paying = false;
            afterFail = false;
            switch (state)
            {
                case PurchaseState.Success: dialogText.text = "계약 완료!\n<size=20><color=#B8AFC4>" + product.name + "</color></size>"; break;
                case PurchaseState.Pending: dialogText.text = "결제 대기 중\n<size=20><color=#B8AFC4>승인을 기다리는 중입니다. 잠시 뒤 자동으로 완료됩니다</color></size>"; break;
                case PurchaseState.AlreadyOwned: dialogText.text = "이미 맺은 계약입니다"; break;
                default:
                    afterFail = true;
                    dialogText.text = "결제 실패\n<size=20><color=#B8AFC4>결제가 승인되지 않았습니다 (돈은 나가지 않음). 다시 시도해 주세요</color></size>";
                    ShowChoice("다시 시도", "닫기");
                    break;
            }
            if (!afterFail) okButton.gameObject.SetActive(true);
            Refresh();
        }

        // 결제가 끝나 지급할 때 (대기 결제는 몇 초 뒤). 저장과 구매 기록은 Payments가 한다
        static void ApplyContract(string contract, int level, int price)
        {
            PlayerProfile p = SaveService.Profile;
            if (ResearchRules.Level(p, contract) >= level) return;
            ResearchRules.SetLevel(p, contract, level);
            GameEvents.Track(GameEvents.Contract, "contract=" + contract + " level=" + level + " price=" + price);
            if (instance != null) instance.Refresh();
            Changed?.Invoke();
        }

        // 테스트용 바로 지급 (결제 없이): 계약 단계를 올리고 구매 기록을 남긴 뒤 저장
        public static void Grant(string contract)
        {
            PlayerProfile p = SaveService.Profile;
            int level = ResearchRules.Level(p, contract);
            int max = contract == ResearchRules.GoldContract ? 3 : 1;
            if (level >= max) return;
            int price = PriceOf(contract, p);
            ResearchRules.SetLevel(p, contract, level + 1);
            p.purchases.Add(new PurchaseRecord { productId = contract + "_" + (level + 1), priceWon = price, gems = 0, time = DateTime.UtcNow.ToString("o") });
            SaveService.Save();
            GameEvents.Track(GameEvents.Contract, "contract=" + contract + " level=" + (level + 1) + " price=" + price);
            if (instance != null) instance.Refresh();
            Changed?.Invoke();
        }

        // ---------- 화면 만들기 (기준 1280x720) ----------

        void Build()
        {
            Canvas canvas = UIKit.Overlay(transform, "ResearchCanvas", 800);
            Image dim = UIKit.Panel(canvas.transform, "Research", new Color(0f, 0f, 0f, 0.8f));   // 12/15 Linear 색 공간이라 0.6은 거의 안 어두웠다
            UIKit.Stretch(dim.rectTransform);
            screen = dim.gameObject;

            Image box = UIKit.Panel(dim.transform, "Box", new Color(0.08f, 0.06f, 0.11f, 1f));   // 12/15 불투명 (UIKit.MakeOpaque 참고)
            UIKit.Place(box.rectTransform, Vector2.zero, new Vector2(1200f, 640f));
            var title = UIKit.Label(box.transform, "Title", "마왕 연구", 30, UIKit.Hex("#FFD166"), TextAlignmentOptions.MidlineLeft);
            UIKit.Place(title.rectTransform, new Vector2(-440f, 290f), new Vector2(300f, 44f));
            Button close = UIKit.Button(box.transform, "Close", "닫기", 20, UIKit.Hex("#4A3A44"), out _);
            UIKit.Place((RectTransform)close.transform, new Vector2(530f, 290f), new Vector2(100f, 38f));
            close.onClick.AddListener(Close);

            // 왼쪽: 장비 연구
            Image left = UIKit.Panel(box.transform, "Equipment", UIKit.Hex("#1B1426"));
            UIKit.Place(left.rectTransform, new Vector2(-195f, -24f), new Vector2(770f, 560f));
            var lh = UIKit.Label(left.transform, "Header", "장비 연구 <size=70%><color=#B8AFC4>무료, 영구. 타워의 개조 장비 3 / 5 / 8개로 단계마다 +5%</color></size>", 22, Color.white, TextAlignmentOptions.MidlineLeft);
            UIKit.Place(lh.rectTransform, new Vector2(0f, 254f), new Vector2(730f, 36f));
            list = UIKit.Rect(left.transform, "List");
            UIKit.Place(list as RectTransform, new Vector2(0f, -20f), new Vector2(740f, 500f));

            // 오른쪽: 마왕의 계약
            Image right = UIKit.Panel(box.transform, "Contract", UIKit.Hex("#241628"));
            UIKit.Place(right.rectTransform, new Vector2(395f, -24f), new Vector2(370f, 560f));
            var rh = UIKit.Label(right.transform, "Header", "마왕의 계약", 22, UIKit.Hex("#FF9E8C"), TextAlignmentOptions.MidlineLeft);
            UIKit.Place(rh.rectTransform, new Vector2(0f, 254f), new Vector2(330f, 36f));
            // 12/16 점검: "지금은 테스트 결제라..."는 개발용 문구로 보였다 → 손님용 문구. 테스트 결제 안내는 결제 확인 창에 그대로 있다
            var note = UIKit.Label(right.transform, "Note", "한 번 계약하면 모든 판에 계속 적용된다", 15, UIKit.Hex("#9A8F86"), TextAlignmentOptions.TopLeft);
            note.textWrappingMode = TextWrappingModes.Normal;
            UIKit.Place(note.rectTransform, new Vector2(0f, 214f), new Vector2(330f, 40f));
            goldButton = ContractCard(right.transform, "GoldContract", 120f, out goldInfo, out goldPrice);
            goldButton.onClick.AddListener(() => Ask(ResearchRules.GoldContract));
            deckButton = ContractCard(right.transform, "DeckContract", -40f, out deckInfo, out deckPrice);
            deckButton.onClick.AddListener(() => Ask(ResearchRules.DeckContract));

            // 결제 확인 창
            Image dlgDim = UIKit.Panel(dim.transform, "Dialog", new Color(0f, 0f, 0f, 0.75f));
            UIKit.Stretch(dlgDim.rectTransform);
            dialog = dlgDim.gameObject;
            Image dlg = UIKit.Panel(dlgDim.transform, "Box", UIKit.Hex("#2A1E1E"));
            UIKit.Place(dlg.rectTransform, Vector2.zero, new Vector2(460f, 280f));
            dialogText = UIKit.Label(dlg.transform, "Text", "", 26, Color.white);
            UIKit.Place(dialogText.rectTransform, new Vector2(0f, 40f), new Vector2(420f, 170f));
            payButton = UIKit.Button(dlg.transform, "Pay", "결제", 24, UIKit.Hex("#7A2E2E"), out payLabel);
            UIKit.Place((RectTransform)payButton.transform, new Vector2(-90f, -95f), new Vector2(150f, 52f));
            payButton.onClick.AddListener(() => { if (!paying) StartCoroutine(PayRoutine()); });
            cancelButton = UIKit.Button(dlg.transform, "Cancel", "취소", 24, UIKit.Hex("#4A3A44"), out cancelLabel);
            UIKit.Place((RectTransform)cancelButton.transform, new Vector2(90f, -95f), new Vector2(150f, 52f));
            cancelButton.onClick.AddListener(() => { if (!afterFail) Payments.Cancel(pendingProduct); dialog.SetActive(false); });
            okButton = UIKit.Button(dlg.transform, "Ok", "확인", 24, UIKit.Hex("#4B3470"), out _);
            UIKit.Place((RectTransform)okButton.transform, new Vector2(0f, -95f), new Vector2(150f, 52f));
            okButton.onClick.AddListener(() => dialog.SetActive(false));
            dialog.SetActive(false);
            Payments.Changed += OnPaymentsChanged;
        }

        Button ContractCard(Transform parent, string name, float y, out TextMeshProUGUI info, out TextMeshProUGUI price)
        {
            Image card = UIKit.Panel(parent, name, UIKit.Hex("#33203A"));
            UIKit.Place(card.rectTransform, new Vector2(0f, y), new Vector2(330f, 140f));
            info = UIKit.Label(card.transform, "Info", "", 22, Color.white, TextAlignmentOptions.TopLeft);
            info.textWrappingMode = TextWrappingModes.Normal;
            UIKit.Place(info.rectTransform, new Vector2(0f, 28f), new Vector2(300f, 70f));
            Button buy = UIKit.Button(card.transform, "Buy", "", 22, UIKit.Hex("#7A2E2E"), out price);
            UIKit.Place((RectTransform)buy.transform, new Vector2(80f, -40f), new Vector2(150f, 44f));
            var colors = buy.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            buy.colors = colors;
            return buy;
        }

        Row MakeRow(TowerData t, int index)
        {
            var r = new Row { tower = t };
            Image bg = UIKit.Panel(list, "Row_" + t.id, index % 2 == 0 ? UIKit.Hex("#241B2E") : UIKit.Hex("#1F1728"));
            UIKit.Place(bg.rectTransform, new Vector2(0f, 218f - index * 62f), new Vector2(740f, 56f));
            Image icon = UIKit.Panel(bg.transform, "Icon", t.icon != null ? Color.white : t.placeholderColor);
            icon.sprite = t.icon;
            icon.preserveAspect = true;
            UIKit.Place(icon.rectTransform, new Vector2(-340f, 0f), new Vector2(44f, 44f));
            var name = UIKit.Label(bg.transform, "Name", t.displayName, 20, Color.white, TextAlignmentOptions.MidlineLeft);
            UIKit.Place(name.rectTransform, new Vector2(-235f, 0f), new Vector2(150f, 40f));
            r.level = UIKit.Label(bg.transform, "Level", "", 18, UIKit.Hex("#FFD166"));
            UIKit.Place(r.level.rectTransform, new Vector2(-108f, 0f), new Vector2(100f, 40f));
            r.effect = UIKit.Label(bg.transform, "Effect", "", 17, UIKit.Hex("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
            UIKit.Place(r.effect.rectTransform, new Vector2(62f, 0f), new Vector2(200f, 40f));
            r.cost = UIKit.Label(bg.transform, "Cost", "", 17, Color.white);
            UIKit.Place(r.cost.rectTransform, new Vector2(212f, 0f), new Vector2(100f, 40f));
            r.button = UIKit.Button(bg.transform, "Research", "연구", 20, UIKit.Hex("#4B3470"), out _);
            UIKit.Place((RectTransform)r.button.transform, new Vector2(315f, 0f), new Vector2(96f, 42f));
            var colors = r.button.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            r.button.colors = colors;
            TowerData tower = t;
            r.button.onClick.AddListener(() => TryResearch(tower));
            return r;
        }
    }
}
