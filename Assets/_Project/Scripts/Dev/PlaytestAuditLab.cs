#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle
{
    // 12/15 밤 audit: 게임 점검용 사진 모음 (합격/불합격 검사 없음).
    //   1) 적 유닛 7종: 옆·앞·뒤로 걷기와 공격 자세를 따라가며 확대 (_unit_<id>_<side|front|back|attack>_00.png)
    //   2) 적 7종 한 줄 (게임 크기 그대로)
    //   3) 타워 공격: 해골 궁수 화살, 마법사 마법탄 (확대 + 게임 크기의 2배)
    //   4) 실제 판처럼 6탑 + 적 7종이 섞인 전체 화면 (1920x1080, 1280x720)
    //   5) 전투 UI: 건설 메뉴, 지은 탑 메뉴 (1920x1080, 1280x720)
    public partial class PlaytestDriver
    {
        IEnumerator AuditLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            if (shot == "") { Log("audit needs -playtestShot"); Log("done audit"); yield break; }
            string P(string name) => shot.Replace(".png", "_" + name + ".png");
            stage.AddGold(100000);
            string[] towerIds = { "skeleton_archer", "mage", "poison_mushroom", "slime_nest", "golem_altar", "undead_crypt" };
            List<TowerData> six = towerIds.Select(LoadTower).ToList();
            stage.DevSetDeck(six);
            string[] unitIds = { "clubman", "footman", "spearman", "gunman", "archer", "shieldman", "elite_shieldman" };
            List<HumanData> units = unitIds.Select(LoadHuman).Where(h => h != null).ToList();
            HumanData Tough(HumanData d) => Clone(d, d.id + "_audit", 5000, d.elite);
            PathRoute route = stage.Map.routes[0];
            GameSpeed.SetSpeed(1f);
            yield return new WaitForSeconds(0.5f);

            // 길 방향 표본 (0.2칸마다): 옆(가로)·앞(아래로)·뒤(위로) 구간을 찾는다
            var samples = new List<(float s, Vector2 dir)>();
            float walked = 0f;
            for (int i = 0; i < route.Count - 1; i++)
            {
                Vector2 a = route.GetPoint(i), b = route.GetPoint(i + 1);
                float len = Vector2.Distance(a, b);
                if (len < 1e-4f) continue;
                Vector2 dir = (b - a) / len;
                for (float t = 0f; t < len; t += 0.2f) samples.Add((walked + t, dir));
                walked += len;
            }
            float Find(System.Func<Vector2, bool> ok)
            {
                // 앞으로 1.6칸 동안 계속 그 방향인 첫 자리 (시작 1칸은 화면 밖이라 건너뛴다)
                for (int i = 0; i < samples.Count; i++)
                {
                    if (samples[i].s < 1f) continue;
                    bool all = true;
                    for (int j = i; j < samples.Count && samples[j].s < samples[i].s + 1.6f; j++)
                        if (!ok(samples[j].dir)) { all = false; break; }
                    if (all) return samples[i].s;
                }
                return -1f;
            }
            float sideS = Find(d => Mathf.Abs(d.x) > 0.8f);
            float frontS = Find(d => d.y < -0.6f);
            float backS = Find(d => d.y > 0.6f);
            Log("audit route side=" + sideS.ToString("0.0") + " front=" + frontS.ToString("0.0") + " back=" + backS.ToString("0.0") + " length=" + walked.ToString("0.0"));

            // ---- 1) 적 유닛 걷기 확대 ----
            foreach (HumanData d in units)
            {
                foreach ((string tag, float s) in new[] { ("side", sideS), ("front", frontS), ("back", backS) })
                {
                    if (s < 0f) continue;
                    HumanUnit h = stage.DevSpawn(Tough(d), 0, s);
                    yield return new WaitForSeconds(0.3f);
                    yield return Follow(h, P("unit_" + d.id + "_" + tag), 6, 0.09f);
                    ClearHumans(stage);
                    yield return new WaitForSeconds(0.1f);
                }
            }

            // ---- 2) 적 7종 한 줄 (게임 크기) ----
            if (sideS >= 0f)
            {
                for (int i = 0; i < units.Count; i++) stage.DevSpawn(Tough(units[i]), 0, sideS + 0.2f + i * 0.55f);
                yield return new WaitForSeconds(0.4f);
                Vector2 c = Vector2.zero;
                foreach (HumanUnit h in stage.Humans) c += (Vector2)h.transform.position;
                c /= Mathf.Max(1, stage.Humans.Count);
                Capture(P("units_lineup_gamesize"), null, 1280, 720, c + Vector2.up * 0.3f, 2.8f);   // 1920 화면의 실제 크기와 같은 배율 (1칸 = 128px)
                Capture(P("units_lineup_zoom"), null, 1600, 600, c + Vector2.up * 0.3f, 1.1f);
                ClearHumans(stage);
                yield return new WaitForSeconds(0.2f);
            }

            // ---- 1b) 공격 자세: 골렘에게 막히게 한다 (궁수·총병은 멀리서 쏜다) ----
            BuildSlot A = stage.Map.slots.Where(sl => Along(route, sl.transform.position) > 3f)
                .OrderBy(sl => route.DistanceTo(sl.transform.position)).First();
            float s0 = Along(route, A.transform.position);
            BuildAt(stage, A, six[4]);
            yield return new WaitForSeconds(2.5f);   // 골렘이 나와 자리 잡을 때까지
            foreach (HumanData d in units)
            {
                HumanUnit h = stage.DevSpawn(Tough(d), 0, Mathf.Max(0.5f, s0 - 2.2f));
                // 근접은 골렘에게 막힐 때까지, 원거리(궁수·총병)는 막히지 않으니 3.5초 걸어가 멈춰 쏘기 시작할 때까지
                for (float t = 0f; t < 3.5f && h != null && h.IsAlive && h.Blocker == null; t += Time.deltaTime) yield return null;
                // 12/16: 막힌 뒤에도 골렘 옆자리까지 걸어간다 (느린 방패병은 1초 넘게) → 도착한 뒤에 찍어야 싸우는 자세가 보인다
                for (float t = 0f; t < 4f && h != null && h.IsAlive && h.Blocker != null && !h.InPlace; t += Time.deltaTime) yield return null;
                Log("audit attack " + d.id + " blocked=" + (h != null && h.Blocker != null) + " inPlace=" + (h != null && h.InPlace));
                yield return new WaitForSeconds(0.4f);
                yield return Follow(h, P("unit_" + d.id + "_attack"), 10, 0.07f);
                ClearHumans(stage);
                yield return new WaitForSeconds(0.3f);
            }
            stage.TrySell(A.Tower);
            ClearHumans(stage);
            yield return new WaitForSeconds(0.5f);

            // ---- 3) 타워 공격: 해골 궁수, 마법사 ----
            Vector2 slotPos = A.transform.position;
            HumanUnit probe = stage.DevSpawn(Tough(units[0]), 0, s0);
            Vector2 road = probe.transform.position;
            ClearHumans(stage);
            Vector2 mid = Vector2.Lerp(slotPos, road, 0.5f) + new Vector2(0f, 0.25f);
            foreach (int ti in new[] { 0, 1 })
            {
                BuildAt(stage, A, six[ti]);
                yield return new WaitForSeconds(0.3f);
                for (int i = 0; i < 4; i++) stage.DevSpawn(Tough(units[i % 2]), 0, s0 - 2.5f - i * 0.6f);
                yield return new WaitForSeconds(2.2f);
                yield return ZoomBurst(shot, "atk_" + towerIds[ti], mid, 18, 0.05f, 1.3f);
                yield return ZoomBurst(shot, "atk_" + towerIds[ti] + "_wide", mid, 6, 0.15f, 2.8f);
                stage.TrySell(A.Tower);
                ClearHumans(stage);
                yield return new WaitForSeconds(0.4f);
            }

            // ---- 4) 실제 판처럼: 6탑 + 적 7종 ----
            var spots = stage.Map.slots.Where(sl => sl.IsEmpty).OrderBy(sl => route.DistanceTo(sl.transform.position)).Take(6).ToList();
            for (int i = 0; i < spots.Count; i++) BuildAt(stage, spots[i], six[i]);
            yield return new WaitForSeconds(2.5f);
            for (int i = 0; i < 14; i++)
            {
                stage.DevSpawn(units[i % units.Count], i % stage.Map.routes.Length, 0.5f);
                yield return new WaitForSeconds(0.45f);
            }
            for (int k = 1; k <= 3; k++)
            {
                yield return new WaitForSeconds(2.5f);
                Capture(P("play_" + k), null, 1920, 1080);
            }
            Capture(P("play_720"), null, 1280, 720);
            // 12/16 해골 병사 하수인: 확대 (몸·체력바·"일어남" 글자). 묘지 불이 붙은 인간이 죽어야 생긴다
            //   → 묘지 바로 앞 길에 약한 인간 3명 (불에 타 죽음)
            var cryptNow = FindFirstObjectByType<UndeadCryptTower>();
            if (cryptNow != null)
            {
                int ri = 0;
                for (int r = 1; r < stage.Map.routes.Length; r++)
                    if (stage.Map.routes[r].DistanceTo(cryptNow.transform.position) < stage.Map.routes[ri].DistanceTo(cryptNow.transform.position)) ri = r;
                float near = Along(stage.Map.routes[ri], cryptNow.transform.position);
                for (int i = 0; i < 3; i++)
                {
                    HumanUnit weak = stage.DevSpawn(Clone(units[0], "weak_" + i, 30), ri, Mathf.Max(0.1f, near - 0.4f * i));
                    weak.Ignite(cryptNow, 3f, 40f);   // 궁수·마법사가 먼저 죽이면 안 일어나서 바로 불을 붙인다
                    yield return new WaitForSeconds(0.3f);
                }
                for (float t = 0f; !GolemUnit.Active.Any(g => g != null && g.isMinion) && t < 8f; t += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(0.15f);
            }
            for (int k = 0; k < 4; k++)
            {
                GolemUnit minion = GolemUnit.Active.FirstOrDefault(g => g != null && g.isMinion);
                if (minion != null) Capture(P("minion_" + k), null, 640, 480, (Vector2)minion.transform.position + Vector2.up * 0.3f, 0.9f);
                yield return new WaitForSeconds(0.8f);
            }
            var cryptT = FindFirstObjectByType<UndeadCryptTower>();
            Check("minion-skeleton", cryptT != null && cryptT.skeletonWalk != null && GolemUnit.Active.Any(g => g != null && g.isMinion && g.walk == cryptT.skeletonWalk),
                "minions=" + GolemUnit.Active.Count(g => g != null && g.isMinion));
            yield return new WaitForSeconds(6f);
            ClearHumans(stage);
            yield return new WaitForSeconds(1f);

            // ---- 5) 전투 UI ----
            var input = FindFirstObjectByType<WorldClickInput>();
            var menu = FindFirstObjectByType<BuildMenuView>();
            BuildSlot empty = stage.Map.slots.FirstOrDefault(sl => sl.IsEmpty);
            if (input && empty)
            {
                foreach ((string name, int w, int hgt) in new[] { ("ui_menu", 1920, 1080), ("ui_menu_720", 1280, 720) })
                    Capture(P(name), () =>
                    {
                        input.Select(empty);
                        if (menu && menu.options.Length > 0) menu.options[0].OnPointerEnter(null);
                        Canvas.ForceUpdateCanvases();
                    }, w, hgt);
                input.Select(null);
            }
            BuildSlot built = spots.FirstOrDefault(sl => !sl.IsEmpty);
            var actions = FindFirstObjectByType<TowerActionsView>();
            if (input && built)
            {
                foreach ((string name, int w, int hgt) in new[] { ("ui_tower", 1920, 1080), ("ui_tower_720", 1280, 720) })
                    Capture(P(name), () =>
                    {
                        input.Select(built);
                        if (actions && actions.goldChoice) actions.goldChoice.OnPointerEnter(null);
                        Canvas.ForceUpdateCanvases();
                    }, w, hgt);
                input.Select(null);
                // 12/16 사거리 원 가장자리 확대 (예전: 점선이 계단처럼 깨짐)
                TowerBase bt = built.Tower;
                if (bt != null)
                    Capture(P("range_zoom"), () => input.Select(built), 960, 540, (Vector2)bt.transform.position + Vector2.right * bt.Range * 0.85f, 1.2f);
                input.Select(null);
            }
            Capture(P("ui_prep_720"), null, 1280, 720);
            // 12/16 상점 창 뒤 어둡게
            Capture(P("ui_shop_720"), () => ShopOverlay.Open(), 1280, 720);
            ShopOverlay.CloseIfOpen();
            // 12/16 광고 화면 (보라 바탕 + 금색 테 카드). 테스트에선 끝나면 저절로 닫힌다
            for (float w = 0f; w < 6f && !AdService.IsRewardedReady; w += 0.2f) yield return new WaitForSecondsRealtime(0.2f);
            if (AdService.IsRewardedReady)
            {
                AdService.ShowRewarded("audit", _ => { });
                yield return new WaitForSecondsRealtime(0.3f);
                Capture(P("ui_ad_720"), null, 1280, 720);
                for (float w = 0f; w < 12f && DummyAds.Instance.IsShowing; w += 0.2f) yield return new WaitForSecondsRealtime(0.2f);
            }
            Check("ad-screen-closed", !DummyAds.Instance.IsShowing, "");
            // 12/16 웨이브 띠: 위쪽 가운데 좁게 (적 입구를 가리지 않게)
            stage.DevStartEmptyWave();
            yield return new WaitForSeconds(0.6f);
            Capture(P("ui_banner_720"), null, 1280, 720);
            stage.DevEndWave();
            for (float t = 0f; stage.State != StageState.Prep && t < 5f; t += Time.deltaTime) yield return null;
            // 16:9가 아닌 창 (웹 브라우저 크기): 카메라 크기는 CameraFit과 같은 식 (맵 20 x 11.25칸이 다 보이게)
            foreach ((string name, int w, int hgt) in new[] { ("ui_4x3", 1024, 768), ("ui_16x10", 1280, 800), ("ui_21x9", 2520, 1080) })
                Capture(P(name), null, w, hgt, null, Mathf.Max(5.625f, 10f * hgt / w));
            yield return PaymentAudit(P);
            Log("done audit");
        }

        // 12/16 13·14강: 결제 결과 5가지, 광고 제거, 서버 먼저 마석 쓰기, 이벤트 JSON 모양.
        // 테스트는 로그인하지 않으므로 서버 없이 이 기기 기록으로 돈다 (저장도 막혀 있다)
        IEnumerator PaymentAudit(System.Func<string, string> P)
        {
            float oldProcess = Payments.processSeconds, oldPending = Payments.pendingSeconds;
            Payments.processSeconds = 0.2f;
            Payments.pendingSeconds = 0.8f;
            Product gem = ShopCatalog.Products[0];
            Product noAds = ShopCatalog.Products.First(p => p.id == Payments.NoAds);
            PlayerProfile prof = SaveService.Profile;
            int gems0 = prof.gems;
            PurchaseState st = PurchaseState.Cancelled;

            Payments.Mode = PayTestMode.AlwaysFail;
            yield return Payments.Buy(gem, s => st = s);
            Check("pay-failed", st == PurchaseState.Failed && prof.gems == gems0, "state=" + st + " gems=" + prof.gems);

            Payments.Mode = PayTestMode.Normal;
            yield return Payments.Buy(gem, s => st = s);
            Check("pay-success", st == PurchaseState.Success && prof.gems == gems0 + gem.gems, "state=" + st + " gems=" + prof.gems);

            Payments.Mode = PayTestMode.Pending;
            yield return Payments.Buy(gem, s => st = s);
            bool waitingOk = st == PurchaseState.Pending && prof.gems == gems0 + gem.gems && Payments.IsPending(gem.id);
            yield return new WaitForSecondsRealtime(1.3f);
            Check("pay-pending", waitingOk && prof.gems == gems0 + 2 * gem.gems && !Payments.IsPending(gem.id), "waitingOk=" + waitingOk + " gems=" + prof.gems);

            // 화면: 실패 창, 대기 창, 대기 결제가 끝난 뒤 알림
            Payments.Mode = PayTestMode.AlwaysFail;
            ShopOverlay.Open();
            ShopOverlay.DevAsk(gem.id);
            ShopOverlay.DevPay();
            yield return new WaitForSecondsRealtime(0.5f);
            Capture(P("ui_shop_fail_720"), null, 1280, 720);
            ShopOverlay.CloseIfOpen();
            Payments.Mode = PayTestMode.Pending;
            ShopOverlay.Open();
            ShopOverlay.DevAsk(gem.id);
            ShopOverlay.DevPay();
            yield return new WaitForSecondsRealtime(0.5f);
            Capture(P("ui_shop_pending_720"), null, 1280, 720);
            ShopOverlay.CloseIfOpen();
            ShopOverlay.Open();   // 대기 창을 닫고 상점을 보고 있는 동안 결제가 끝난다 → 알림 줄과 마석이 스스로 바뀐다
            yield return new WaitForSecondsRealtime(1.2f);
            Capture(P("ui_shop_notice_720"), null, 1280, 720);
            ShopOverlay.CloseIfOpen();

            // 광고 제거 (한 번 사면 끝) → 다시 사면 이미 보유, 판 사이 광고 없음
            Payments.Mode = PayTestMode.Normal;
            yield return Payments.Buy(noAds, s => st = s);
            Check("pay-noads", st == PurchaseState.Success && Payments.HasNoAds, "state=" + st);
            yield return Payments.Buy(noAds, s => st = s);
            Check("pay-already-owned", st == PurchaseState.AlreadyOwned, "state=" + st);
            Payments.Cancel(gem);
            Capture(P("ui_shop_owned_720"), () => ShopOverlay.Open(), 1280, 720);
            ShopOverlay.CloseIfOpen();
            bool next = false;
            AdService.ShowInterstitialBetweenRuns(() => next = true);
            Check("noads-skips-interstitial", next && !DummyAds.Instance.IsShowing, "");

            // 마석 쓰기 (로그인했으면 서버 지갑을 먼저 깎는다)
            int before = prof.gems;
            bool spent = false;
            yield return Payments.SpendGems(30, "audit", ok => spent = ok);
            Check("coin-spend", spent && prof.gems == before - 30, "gems " + before + " -> " + prof.gems);

            // 이벤트 한 줄 모양 (수업 DummyAnalytics와 같게). name 은 값 이름으로 못 쓴다
            string json = Analytics.ToJson("game_over", "result=clear stage=2 out=a+b first=true name=x");
            Check("event-json", json.Contains("\"name\":\"game_over\"") && json.Contains("\"time\":{\".sv\":\"timestamp\"}")
                && json.Contains("\"result\":\"clear\"") && json.Contains("\"stage\":2") && json.Contains("\"out\":\"a+b\"")
                && json.Contains("\"first\":true") && !json.Contains("\"name\":\"x\""), json);

            Payments.processSeconds = oldProcess;
            Payments.pendingSeconds = oldPending;
        }

        // 유닛을 따라가며 확대 사진 (몸 높이 약 0.45칸 → 사진 높이의 절반쯤)
        IEnumerator Follow(HumanUnit h, string path, int count, float interval)
        {
            float before = GameSpeed.Speed;
            GameSpeed.SetSpeed(1f);
            for (int i = 0; i < count && h != null; i++)
            {
                Capture(path.Replace(".png", "_" + i.ToString("00") + ".png"), null, 480, 480, (Vector2)h.transform.position + Vector2.up * 0.25f, 0.5f);
                yield return new WaitForSeconds(interval);
            }
            GameSpeed.SetSpeed(before);
        }
    }
}
#endif
