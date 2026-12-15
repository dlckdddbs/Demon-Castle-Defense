using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DemonCastle
{
    // 결제 결과 5가지 (13강, 수업 DummyIAP와 같은 이름 → 지표 보기의 purchase:state=Success 와 맞는다)
    public enum PurchaseState { Success, Cancelled, Failed, AlreadyOwned, Pending }

    // 발표용 결제 테스트 모드: 정상 / 항상 실패 / 대기 (상점 왼쪽 아래 작은 버튼)
    public enum PayTestMode { Normal, AlwaysFail, Pending }

    // 13강 결제. 화면은 우리 상점(ShopOverlay)과 계약 창(ResearchOverlay)이 그리고, 여기는 결과와 서버 기록만 맡는다.
    //   Firebase (수업 규칙과 같은 자리, DB 맨 위)
    //     purchases/{uid}/{거래번호} = {product, time}   한 번만 쓰기. 기록이 먼저, 지급이 나중
    //     wallets/{uid}/coins       = 마석               0 ~ 100000
    //   마석을 쓸 때는 서버 지갑을 먼저 깎고, 성공 답이 오면 그때 효과를 준다.
    //   로그인 직후 Restore: 서버 지갑과 구매 기록을 읽어 마석·보유 상품을 맞춘다 (구매 복원).
    //   로그인 없이(오프라인) 하면 서버 없이 이 기기에만 기록한다.
    public static class Payments
    {
        public const string NoAds = "no_ads";
        public static float processSeconds = 1.5f;   // 결제 서버 승인을 기다리는 시간 (수업 값)
        public static float pendingSeconds = 5f;     // 대기 결제가 끝나기까지

        public static PayTestMode Mode = PayTestMode.Normal;
        public static bool Loaded { get; private set; } = true;   // 복원 중에는 false → 상점 버튼을 잠근다
        public static string LastNotice { get; private set; } = "";   // 대기 결제가 끝났을 때 상점에 띄울 한 줄
        public static event Action Changed;
        public static void ClearNotice() => LastNotice = "";

        static readonly HashSet<string> pendingIds = new HashSet<string>();
        static readonly HashSet<string> serverOwned = new HashSet<string>();
        static string ownedFor = "";

        static string Uid => AuthService.Uid;

        public static bool IsPending(string productId) => pendingIds.Contains(productId);

        // 한 번 사면 끝인 상품(광고 제거, 계약 단계)을 가졌는가: 이 기기의 구매 기록 + 서버 구매 기록
        public static bool IsOwned(string productId)
        {
            foreach (PurchaseRecord r in SaveService.Profile.purchases)
                if (r.productId == productId) return true;
            return ownedFor == Uid && Uid != "" && serverOwned.Contains(productId);
        }

        public static bool HasNoAds => IsOwned(NoAds);

        public static string ModeName(PayTestMode mode) => mode switch
        {
            PayTestMode.AlwaysFail => "항상 실패",
            PayTestMode.Pending => "대기",
            _ => "정상",
        };

        // ---------- 복원 (로그인 직후, 프로필을 받은 다음) ----------

        public static IEnumerator Restore()
        {
            serverOwned.Clear();
            ownedFor = Uid;
            if (!RemoteStore.Available) { Loaded = true; yield break; }
            Loaded = false;
            Changed?.Invoke();

            PlayerProfile p = SaveService.Profile;
            int before = p.gems;
            bool ok = false;
            string body = null;
            yield return RemoteStore.GetRoot("wallets/" + Uid + "/coins", (s, t) => { ok = s; body = t; });
            if (ok)
            {
                if (int.TryParse(body?.Trim(), out int coins)) p.gems = coins;
                else yield return PushWallet();   // 지갑이 처음(null) → 지금 마석을 지갑에 올린다
            }

            ok = false;
            body = null;
            yield return RemoteStore.GetRoot("purchases/" + Uid, (s, t) => { ok = s; body = t; });
            bool contractRestored = false;
            if (ok && body != null)
            {
                foreach (Match m in Regex.Matches(body, "\"product\"\\s*:\\s*\"([a-z0-9_]+)\""))
                    serverOwned.Add(m.Groups[1].Value);
                // 계약 단계도 구매 기록에서 되살린다 (contract_gold_2 → 시작 골드 계약 2단계)
                foreach (string id in serverOwned)
                {
                    Match c = Regex.Match(id, "^(" + ResearchRules.GoldContract + "|" + ResearchRules.DeckContract + ")_(\\d)$");
                    if (!c.Success) continue;
                    int level = int.Parse(c.Groups[2].Value);
                    if (ResearchRules.Level(p, c.Groups[1].Value) < level)
                    {
                        ResearchRules.SetLevel(p, c.Groups[1].Value, level);
                        contractRestored = true;
                    }
                }
            }
            Debug.Log("[Pay] 복원: 마석 " + p.gems + ", 광고 제거 " + (HasNoAds ? "있음" : "없음") + (ok ? "" : " (구매 기록을 읽지 못함)"));
            Loaded = true;
            if (p.gems != before || contractRestored) SaveService.Save();
            Changed?.Invoke();
        }

        // ---------- 결제 ----------

        // 결제 한 번. 끝나면 done이 결과 5가지 중 하나로 한 번 불린다 (취소는 Cancel).
        // 지급: 마석 상품은 마석을 늘리고, extraGrant는 그 밖의 효과(계약 단계 올리기)
        public static IEnumerator Buy(Product product, Action<PurchaseState> done, Action extraGrant = null)
        {
            if (!product.consumable && IsOwned(product.id)) { Finish(product, PurchaseState.AlreadyOwned, done); yield break; }
            if (IsPending(product.id)) { Finish(product, PurchaseState.Pending, done); yield break; }
            if (!Loaded) { Finish(product, PurchaseState.Failed, done); yield break; }

            yield return new WaitForSecondsRealtime(processSeconds);
            if (Mode == PayTestMode.AlwaysFail) { Finish(product, PurchaseState.Failed, done); yield break; }

            string tx = "T" + DateTime.UtcNow.Ticks;   // 거래 번호
            if (Mode == PayTestMode.Pending)
            {
                pendingIds.Add(product.id);
                Finish(product, PurchaseState.Pending, done);
                CoroutineHost.Run(CompleteLater(product, tx, extraGrant));
                yield break;
            }

            bool ok = false;
            yield return Fulfill(product, tx, extraGrant, r => ok = r);
            Finish(product, ok ? PurchaseState.Success : PurchaseState.Failed, done);
        }

        // 결제 확인 창에서 "취소": 아무것도 일어나지 않고 기록만
        public static void Cancel(Product product) => Finish(product, PurchaseState.Cancelled, null);

        // 대기 결제: 결과(Pending)를 먼저 돌려주고, 잠시 뒤 완료 → Changed로 화면이 스스로 바뀐다
        static IEnumerator CompleteLater(Product product, string tx, Action extraGrant)
        {
            yield return new WaitForSecondsRealtime(pendingSeconds);
            bool ok = false;
            yield return Fulfill(product, tx, extraGrant, r => ok = r);
            pendingIds.Remove(product.id);
            LastNotice = ok ? "대기 중이던 결제 완료: " + product.name : "대기 중이던 결제 실패: " + product.name;
            GameEvents.Track(GameEvents.Purchase, "product=" + product.id + " state=" + (ok ? PurchaseState.Success : PurchaseState.Failed) + " price=" + product.priceWon + " from=pending");
            Changed?.Invoke();
        }

        // 서버에 구매 기록 → 지급 → 지갑 저장. 기록을 못 남기면 지급하지 않는다 (수업 Fulfill과 같은 순서)
        static IEnumerator Fulfill(Product product, string tx, Action extraGrant, Action<bool> done)
        {
            if (RemoteStore.Available)
            {
                bool recorded = false;
                string body = "{\"product\":\"" + product.id + "\",\"time\":{\".sv\":\"timestamp\"}}";
                yield return RemoteStore.PutRoot("purchases/" + Uid + "/" + tx, body, r => recorded = r);
                if (!recorded) { Debug.LogWarning("[Pay] 구매 기록 실패 → 지급하지 않음 (규칙에 purchases 블록이 있는지 확인)"); done(false); yield break; }
                serverOwned.Add(product.id);
            }

            PlayerProfile p = SaveService.Profile;
            p.gems += product.gems;
            p.purchases.Add(new PurchaseRecord
            {
                productId = product.id, priceWon = product.priceWon, gems = product.gems, time = DateTime.UtcNow.ToString("o"),
            });
            extraGrant?.Invoke();
            SaveService.Save();
            if (product.gems > 0) yield return PushWallet();
            done(true);
            Changed?.Invoke();
        }

        static void Finish(Product product, PurchaseState state, Action<PurchaseState> done)
        {
            GameEvents.Track(GameEvents.Purchase, "product=" + product.id + " state=" + state + " price=" + product.priceWon);
            done?.Invoke(state);
        }

        // ---------- 마석 쓰기 (서버 먼저) ----------

        public static IEnumerator SpendGems(int amount, string where, Action<bool> done, Action grant = null)
        {
            PlayerProfile p = SaveService.Profile;
            if (amount <= 0 || p.gems < amount || !Loaded) { done(false); yield break; }
            if (RemoteStore.Available)
            {
                bool ok = false;
                yield return RemoteStore.PutRoot("wallets/" + Uid + "/coins", (p.gems - amount).ToString(), r => ok = r);
                if (!ok) { Debug.LogWarning("[Pay] 지갑 차감 실패 → 효과를 주지 않음"); done(false); yield break; }
            }
            p.gems -= amount;
            grant?.Invoke();   // 산 것 (장비 등)을 같은 저장에 넣는다
            SaveService.Save();
            GameEvents.Track(GameEvents.CoinSpend, "amount=" + amount + " where=" + where + " left=" + p.gems);
            Changed?.Invoke();
            done(true);
        }

        static IEnumerator PushWallet()
        {
            if (!RemoteStore.Available) yield break;
            bool ok = false;
            yield return RemoteStore.PutRoot("wallets/" + Uid + "/coins", Mathf.Clamp(SaveService.Profile.gems, 0, 100000).ToString(), r => ok = r);
            if (!ok) Debug.LogWarning("[Pay] 지갑 저장 실패 (규칙에 wallets 블록이 있는지 확인)");
        }
    }
}
