#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle
{
    // 에디터 전용 자동 플레이 테스트 (빌드에는 들어가지 않음).
    // Tools > 자동 플레이 테스트 메뉴나 배치 모드에서 켜면, Game 씬을 8배속으로 끝까지 진행하며 Console에 기록한다.
    //   idle    : 아무것도 안 함 → 적이 성에 도착해 패배하는지
    //   defend  : 가장 앞의 적에게 0.25초마다 피해 → 처치·골드·웨이브 종료·승리 흐름
    //   archers : 골드가 될 때마다 길을 많이 덮는 슬롯부터 해골 궁수를 짓는다 → 실제 타워로 깰 수 있는지(밸런스 확인)
    //   sizes   : 새 화풍 방패병 정지 그림을 길 위에 세우고 100% / 85% 크기로 1920x1080 사진 두 장 (웨이브는 시작하지 않음)
    //   golemlab: 골렘 제단을 슬롯마다(+ 세로 길 옆 임시 자리) 옮겨 가며 인간 8명씩 보내고, 붙는 거리·방향·겹침·화살을 숫자와 확대 사진으로 기록
    public partial class PlaytestDriver : MonoBehaviour
    {
        public const string ModeKey = "DC_PlaytestMode";
        public const string ShotKey = "DC_PlaytestShot";

        string mode;
        bool defend;
        float nextHit;
        float startRealTime;
        StageState lastState = (StageState)(-1);
        int lastWave = -1;
        bool menuShotTaken;
        bool goldAdDone;
        bool adShotTaken, reviveShotTaken, shopShotTaken, waveShotTaken, arrowShotTaken;
        int arrowCloseShots;   // 해골 궁수가 화살을 막 놓은 순간 가까이 (12/16 화살 크기·나가는 위치 확인)
        bool fightShotTaken, lootShotTaken;
        float lootSeenAt = -1f;
        int battleShots;   // 인간이 많이 올라와 있는 전투 사진 (크기 확인용, 웨이브 2 이상 1장 + 웨이브 5 1장)
        bool reviveRequested;
        float reviveWaitStart = -1f;
        TowerData archer;
        List<BuildSlot> buildOrder = new List<BuildSlot>();
        List<TowerData> buildPlan = new List<TowerData>();   // 지을 타워 순서 (반복)
        int builtCount;
        // 소환 타워 확인용 기록
        int maxBlocked, maxSlowed, golemDeaths;
        readonly HashSet<int> deadGolems = new HashSet<int>();
        readonly HashSet<int> slimesSeen = new HashSet<int>();
        bool blockShotTaken, slimeShotTaken, beamShotTaken, leapShotTaken, rangedShotTaken, burstRunning;
        // 새 화풍 병종마다 한 번씩: 앞·뒷모습 사진 ("clubman_up" 등), 걷기 연속 사진 ("clubman")
        static readonly string[] NewStyleIds = { "shieldman", "clubman", "archer" };
        readonly HashSet<string> dirShots = new HashSet<string>();
        readonly HashSet<string> walkBursts = new HashSet<string>();
        readonly HashSet<string> attackBursts = new HashSet<string>();
        int slimeBlasts, slimeMisses, slimeHits;

        void OnEnable() => SlimeUnit.Exploded += OnSlimeExploded;
        void OnDisable() => SlimeUnit.Exploded -= OnSlimeExploded;

        void OnSlimeExploded(int hits)
        {
            slimeBlasts++;
            slimeHits += hits;
            if (hits == 0) slimeMisses++;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string mode = SessionState.GetString(ModeKey, "");
            if (string.IsNullOrEmpty(mode)) return;
            bool lobby = mode == "lobby";
            if (lobby ? FindFirstObjectByType<LobbyUI>() == null : StageManager.Instance == null) return;
            SaveService.Suspended = true;
            DummyAds.AutoCloseForTests = true;
            var driver = new GameObject("PlaytestDriver").AddComponent<PlaytestDriver>();
            driver.mode = mode;
            driver.defend = mode == "defend";
            if (lobby) DontDestroyOnLoad(driver.gameObject);   // 출전 → Game 씬까지 따라가서 덱이 넘어갔는지 본다
        }

        void Start()
        {
            if (mode == "lobby") { StartCoroutine(LobbyLab()); return; }
            GameSpeed.SetSpeed(8f);
            startRealTime = Time.realtimeSinceStartup;
            if (mode == "archers" || mode == "mixed" || mode == "mages") PrepareBuildOrder();
            Log("start mode=" + mode);
            if (mode == "sizes") StartCoroutine(SizeCompare(StageManager.Instance));
            if (mode == "golemlab") { GameSpeed.SetSpeed(4f); StartCoroutine(GolemLab(StageManager.Instance)); }
            if (mode == "status") { GameSpeed.SetSpeed(2f); StartCoroutine(StatusLab(StageManager.Instance)); }
            if (mode == "evolve") { GameSpeed.SetSpeed(2f); StartCoroutine(EvolveLab(StageManager.Instance)); }
            if (mode == "equip") { GameSpeed.SetSpeed(2f); StartCoroutine(EquipLab(StageManager.Instance)); }
            if (mode == "sell") { GameSpeed.SetSpeed(2f); StartCoroutine(SellLab(StageManager.Instance)); }
            if (mode == "artref") StartCoroutine(ArtRefShot(StageManager.Instance));
            if (mode == "artref_empty") StartCoroutine(ArtRefShot(StageManager.Instance, false));   // 탑 없이 빈 돌 원만 (새 탑 그림 기준)
            if (mode == "summons") StartCoroutine(ArtRefShot(StageManager.Instance, true, true));   // 소환된 골렘·슬라임이 대기하는 화면
            StartLab(StageManager.Instance);   // 12/14 새 실험 (PlaytestLabs.cs)
            StageManager.Instance.WaveEnded += OnWaveEnded;
        }

        void OnDestroy()
        {
            if (StageManager.Instance != null) StageManager.Instance.WaveEnded -= OnWaveEnded;
        }

        // ---------- evolve: 궁수·슬라임·골렘을 Lv3까지 올리고 진화 A/B (기획서 5.2) ----------
        IEnumerator EvolveLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            stage.AddGold(10000);
            TowerData Find(string id) => stage.Towers.First(t => t.id == id);
            var built = new Dictionary<string, TowerBase>();
            string[] ids = { "skeleton_archer", "slime_nest", "golem_altar" };
            int[] slotIndex = { 0, 1, 4 };
            for (int i = 0; i < ids.Length; i++)
            {
                BuildSlot slot = stage.Map.slots[slotIndex[i]];
                Check("build-" + ids[i], stage.TryBuild(slot, Find(ids[i])));
                built[ids[i]] = slot.Tower;
            }
            yield return new WaitForSeconds(1.5f);   // 골렘이 나올 때까지
            foreach (TowerBase t in built.Values)
            {
                stage.TryUpgrade(t, TowerUpgradePath.Gold);
                stage.TryUpgrade(t, TowerUpgradePath.Gold);
                Check("lv3-" + t.Data.id, t.Level == 3 && t.CanEvolveNow && t.Data.GetUpgrade(TowerUpgradePath.Gold, 3) == null && !stage.TryUpgrade(t, TowerUpgradePath.Gold), "level=" + t.Level);
            }

            // 진화 메뉴 사진: 궁수 자리를 고르고 진화 A에 마우스를 올린 상태
            if (shot != "")
            {
                var input = FindFirstObjectByType<WorldClickInput>();
                var actions = FindFirstObjectByType<TowerActionsView>();
                input.Select(built["skeleton_archer"].Slot);
                yield return null;
                if (actions) actions.goldChoice.OnPointerEnter(null);
                yield return null;
                Capture(shot.Replace(".png", "_evolve.png"), null, 1920, 1080);
                input.Select(null);
            }

            ArcherTower archer = (ArcherTower)built["skeleton_archer"];
            int archerBefore = archer.Damage;
            int gold = stage.Gold;
            int cost = archer.Data.GetGoldUpgradeCost(3);
            Check("evolve-archer-B", stage.TryEvolve(archer, 1) && archer.Level == 4 && archer.IgnoreArmor && archer.Damage == Mathf.RoundToInt(archerBefore * 1.5f) && stage.Gold == gold - cost,
                "damage " + archerBefore + "->" + archer.Damage + " cost=" + cost);
            Check("evolve-once", !stage.TryEvolve(archer, 0) && !archer.CanEvolveNow);

            var slime = (SlimeNestTower)built["slime_nest"];
            Check("evolve-slime-B", stage.TryEvolve(slime, 1) && slime.PoisonDps == 4f && slime.PoisonDuration == 3f);

            var altar = (GolemAltarTower)built["golem_altar"];
            int hpBefore = altar.SummonHp;
            int golemHpBefore = altar.Golem != null ? altar.Golem.Hp : -1;
            Check("evolve-golem-A", stage.TryEvolve(altar, 0) && altar.BlockCount == 5 && altar.SummonHp == Mathf.RoundToInt(hpBefore * 1.5f),
                "block=" + altar.BlockCount + " hp " + hpBefore + "->" + altar.SummonHp);
            Check("golem-refreshed", altar.Golem != null && altar.Golem.Hp > golemHpBefore, "golemHp " + golemHpBefore + "->" + (altar.Golem != null ? altar.Golem.Hp : -1));

            // 진화한 채로 웨이브 1을 끝까지: 오류 없이 돌아가는지, 웨이브 끝 규칙도 그대로인지
            GameSpeed.SetSpeed(8f);
            stage.StartNextWave();
            for (float t = 0f; stage.State == StageState.Wave && t < 120f; t += Time.deltaTime) yield return null;
            Check("wave1-with-evolutions", stage.State == StageState.Prep && stage.CastleHp == stage.Stage.castleHp && waveEndFails == 0, "state=" + stage.State + " castle=" + stage.CastleHp + " kills=" + stage.Kills);
            Log("evolve summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done evolve");
        }

        // ---------- equip: 장비 보유(15, 넘치면 골드), 봉인 해제(10), 장비 개조 C(3), 판 끝 규칙 (Docs/GDD_v2.2.md 7장) ----------
        IEnumerator EquipLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            stage.AddGold(10000);
            PlayerProfile profile = SaveService.Profile;   // 테스트 중엔 저장 안 됨 (SaveService.Suspended)
            profile.unlockedMods.Clear();
            profile.warehouse.Clear();
            TowerData Find(string id) => stage.Towers.First(t => t.id == id);
            TowerData golemData = Find("golem_altar");
            EquipmentData shield = golemData.modEquipment;

            Check("rules-keep", EquipmentRules.KeepAfterRun(5, 12, true) == 12 && EquipmentRules.KeepAfterRun(5, 12, false) == 5
                && EquipmentRules.KeepAfterRun(5, 3, false) == 3 && EquipmentRules.KeepAfterRun(5, 20, true) == 15);
            Check("mod-data", shield != null && shield.id == "shield" && golemData.HasMod && Find("skeleton_archer").HasMod && Find("slime_nest").HasMod,
                "golem=" + golemData.equipmentMod.displayName + " archer=" + Find("skeleton_archer").modEquipment?.id + " slime=" + Find("slime_nest").modEquipment?.id);
            Check("no-old-equipment-upgrade", golemData.GetUpgrade(TowerUpgradePath.Equipment, 1) == null);

            // 15개 가득이면 넘친 만큼 골드
            stage.DevSetEquipment(shield, 14, 0);
            int gold = stage.Gold;
            stage.DevAddLoot(shield, 3);
            Check("cap-overflow-gold", stage.GetEquipmentCount(shield) == 15 && stage.Gold == gold + 2 * EquipmentRules.OverflowGold,
                "count=" + stage.GetEquipmentCount(shield) + " gold+" + (stage.Gold - gold));

            // 골렘 제단 Lv3: C는 잠김으로 보인다
            BuildSlot slot = stage.Map.slots[4];
            Check("build-golem", stage.TryBuild(slot, golemData));
            var altar = (GolemAltarTower)slot.Tower;
            yield return new WaitForSeconds(1.5f);
            stage.TryUpgrade(altar, TowerUpgradePath.Gold);
            stage.TryUpgrade(altar, TowerUpgradePath.Gold);
            Check("golem-lv3-locked", altar.Level == 3 && altar.CanEvolveNow && !stage.IsModUnlocked(golemData) && !stage.CanEquipMod(altar) && !stage.TryEquipMod(altar));

            var input = FindFirstObjectByType<WorldClickInput>();
            var actions = FindFirstObjectByType<TowerActionsView>();
            input.Select(slot);
            yield return null;
            Check("c-button-shown", actions.ModChoice != null && actions.ModChoice.gameObject.activeInHierarchy && actions.goldChoice.gameObject.activeInHierarchy);
            if (shot != "")
            {
                actions.ModChoice.OnPointerEnter(null);
                yield return null;
                Capture(shot.Replace(".png", "_mod_locked.png"), null, 1920, 1080);
            }

            // 전투 중 봉인 해제: 15 → 5, 계정에 영구
            Check("unlock-in-battle", stage.TryUnlockMod(golemData) && stage.GetEquipmentCount(shield) == 5 && profile.unlockedMods.Contains("golem_altar") && !stage.TryUnlockMod(golemData),
                "shield=" + stage.GetEquipmentCount(shield));
            yield return null;
            if (shot != "")
            {
                actions.ModChoice.OnPointerEnter(null);
                yield return null;
                Capture(shot.Replace(".png", "_mod_open.png"), null, 1920, 1080);
            }

            // 장비 개조 C: 5 → 2, 방패 골렘 (막기 +1, 받는 피해 -40%)
            int blockBefore = altar.BlockCount;
            Check("equip-mod", stage.TryEquipMod(altar) && stage.GetEquipmentCount(shield) == 2 && altar.EvolutionBranch == TowerData.BranchMod
                && altar.BlockCount == blockBefore + 1 && Mathf.Approximately(altar.GolemDamageTaken, 0.6f) && altar.Level == 4,
                "shield=" + stage.GetEquipmentCount(shield) + " block " + blockBefore + "->" + altar.BlockCount);
            Check("mod-excludes-evolve", !stage.TryEvolve(altar, 0) && !altar.CanEvolveNow);
            input.Select(null);
            if (altar.Golem != null)
            {
                int hp = altar.Golem.Hp;
                altar.Golem.TakeDamage(10);
                Check("shield-golem-damage", hp - altar.Golem.Hp == 6, "lost=" + (hp - altar.Golem.Hp));
            }
            else Check("shield-golem-damage", false, "no golem");

            // 궁수: 총이 없으면 C는 잠긴 채로 못 푼다
            BuildSlot archerSlot = stage.Map.slots[0];
            stage.TryBuild(archerSlot, Find("skeleton_archer"));
            TowerBase archer = archerSlot.Tower;
            stage.TryUpgrade(archer, TowerUpgradePath.Gold);
            stage.TryUpgrade(archer, TowerUpgradePath.Gold);
            Check("archer-gun-locked", archer.CanEvolveNow && !stage.CanUnlockMod(archer.Data) && stage.CanEvolve(archer));

            // 판을 지면: 가지고 들어온 4개 + 주운 5개 = 9 → 4개만 남는다
            stage.DevSetEquipment(shield, 9, 4);
            stage.DevEndStage(false);
            Check("defeat-keeps-carried", EquipmentRules.Count(profile, "shield") == 4 && stage.State == StageState.Defeat,
                "saved=" + EquipmentRules.Count(profile, "shield"));
            Log("equip summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done equip");
        }

        // ---------- artref: 그림 기준용 깨끗한 게임 화면 (탑 3개, 위쪽 바와 인간 없이, 소환물도 숨김) ----------
        // Docs/ArtStyleGuide.md 1장, 7장: 새 탑을 뽑을 때 GPT/제미나이에 첨부하는 그림
        // summons: 같은 화면에서 소환물을 숨기지 않고, 골렘·슬라임이 자리에 가서 대기하는 모습을 찍는다 (12/14 새 화풍 골렘·슬라임 확인)
        IEnumerator ArtRefShot(StageManager stage, bool withTowers = true, bool withSummons = false)
        {
            string shot = SessionState.GetString(ShotKey, "");
            stage.AddGold(10000);
            var plan = new (string id, Vector2 pos)[] { ("skeleton_archer", new Vector2(-6.56f, 0.73f)), ("slime_nest", new Vector2(-3.02f, 2.19f)), ("golem_altar", new Vector2(2.71f, -1.09f)), ("mage", new Vector2(1f, 1.6f)) };   // 마법사 = 5번 자리, 제단 = 7번 자리 (12/14 다리 아래 넓은 풀밭으로 옮김)
            // 1스테이지 덱에 없는 탑(마법사)은 덱에 넣고 짓는다
            var deck = new List<TowerData>(stage.Towers);
            foreach (var (id, _) in plan) if (!deck.Any(t => t.id == id) && LoadTower(id) != null) deck.Add(LoadTower(id));
            stage.DevSetDeck(deck);
            foreach (var (id, pos) in withTowers ? plan : new (string, Vector2)[0])
            {
                BuildSlot s = stage.Map.slots.Where(x => x.IsEmpty).OrderBy(x => ((Vector2)x.transform.position - pos).sqrMagnitude).First();
                Check("artref-build-" + id, stage.TryBuild(s, stage.Towers.First(t => t.id == id)));
            }
            // 소환물: 골렘이 길 위 자리에 서고, 둥지가 슬라임 2마리를 낳아 길가 자리에 갈 때까지 (둥지 4초마다 1마리)
            if (!withSummons) yield return new WaitForSeconds(0.5f);
            // 둥지가 몸을 위로 쭉 솟구며 아기 슬라임을 내놓는 순간 한 장 (확대)
            for (float waited = 0f, shots = 0; withSummons && waited < 11f; waited += Time.deltaTime)
            {
                foreach (SlimeNestTower n in FindObjectsByType<SlimeNestTower>(FindObjectsSortMode.None))
                {
                    float pt = n.body.PlayTime;
                    if (shot == "" || shots >= 2 || !n.Summoning || n.body.Current != n.summon || pt < 0.4f + 0.12f * shots || pt > 0.62f + 0.12f * shots) continue;
                    Log("nest summon shot playTime=" + pt.ToString("0.00") + " jellyScale=" + (n.jelly != null ? n.jelly.localScale.ToString("0.00") : "-"));
                    Capture(shot.Replace(".png", "_nestsummon" + shots + ".png"), null, 960, 600, (Vector2)n.transform.position + new Vector2(0f, 0.3f), 1.6f);
                    shots++;
                }
                yield return null;
            }
            Camera cam = Camera.main;
            Vector3 home = cam.transform.position;
            string ScreenPos(Vector3 p) => "(" + Mathf.RoundToInt(960f + (p.x - home.x) * 96f) + "," + Mathf.RoundToInt(540f - (p.y - home.y) * 96f) + ")";
            foreach (BuildSlot s in stage.Map.slots)
                Log("artref slot " + s.name + " screen=" + ScreenPos(s.transform.position) + " tower=" + (s.Tower != null ? s.Tower.Data.id : "-"));
            if (withSummons)
            {
                foreach (GolemUnit g in FindObjectsByType<GolemUnit>(FindObjectsSortMode.None))
                    Log("summons golem screen=" + ScreenPos(g.transform.position) + " anim=" + (g.body.Current != null ? g.body.Current.name : "-") + " punching=" + g.Punching);
                foreach (SlimeUnit u in FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None))
                    Log("summons slime screen=" + ScreenPos(u.transform.position) + " anim=" + (u.body.Current != null ? u.body.Current.name : "-") + " bodyY=" + u.body.transform.localPosition.y.ToString("0.00"));
                Check("summons-golem", FindObjectsByType<GolemUnit>(FindObjectsSortMode.None).Length >= 1);
                Check("summons-slimes", FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None).Length >= 2);
            }
            if (shot != "")
                Capture(shot, withSummons ? null : () =>
                {
                    foreach (GolemUnit g in FindObjectsByType<GolemUnit>(FindObjectsSortMode.None)) g.gameObject.SetActive(false);
                    foreach (SlimeUnit u in FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None)) u.gameObject.SetActive(false);
                }, 1920, 1080, (Vector2)home, 5.625f);
            Log("artref summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done artref");
        }

        // ---------- sell: 타워 판매(두 번 클릭), 장비 떨어뜨리기 연출, 웨이브 사이 덱 바꾸기 (기획서 v2.2) ----------
        IEnumerator SellLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            stage.AddGold(10000);
            TowerData Find(string id) => stage.Towers.First(t => t.id == id);
            var input = FindFirstObjectByType<WorldClickInput>();
            var actions = FindFirstObjectByType<TowerActionsView>();

            // 판매 값 = 쓴 골드 x 0.6
            BuildSlot a = stage.Map.slots[0];
            TowerData archerData = Find("skeleton_archer");
            stage.TryBuild(a, archerData);
            TowerBase archer = a.Tower;
            stage.TryUpgrade(archer, TowerUpgradePath.Gold);
            int spent = archerData.buildCost + archerData.GetGoldUpgradeCost(1);
            Check("gold-spent", archer.GoldSpent == spent && stage.SellValue(archer) == Mathf.RoundToInt(spent * 0.6f), "spent=" + archer.GoldSpent + " value=" + stage.SellValue(archer));

            // 버튼: 한 번 누르면 "확인", 한 번 더 누르면 판다
            input.Select(a);
            yield return null;
            Check("sell-button-shown", actions.SellChoice != null && actions.SellChoice.gameObject.activeInHierarchy);
            actions.SellChoice.button.onClick.Invoke();
            yield return null;
            Check("sell-first-click-arms", a.Tower == archer);
            if (shot != "") Capture(shot.Replace(".png", "_sell.png"), null, 1920, 1080);
            int gold = stage.Gold, refund = stage.SellValue(archer);
            actions.SellChoice.button.onClick.Invoke();
            yield return null;
            Check("sell-second-click", a.IsEmpty && stage.Gold == gold + refund && archer == null, "gold+" + (stage.Gold - gold));

            // 골렘 제단을 팔면 골렘도 사라진다
            BuildSlot g = stage.Map.slots[4];
            stage.TryBuild(g, Find("golem_altar"));
            yield return new WaitForSeconds(1.5f);
            Check("golem-out", FindObjectsByType<GolemUnit>(FindObjectsSortMode.None).Any(u => u.IsAlive));
            stage.TrySell(g.Tower);
            yield return new WaitForSeconds(0.5f);
            Check("sell-golem-dismissed", g.IsEmpty && !FindObjectsByType<GolemUnit>(FindObjectsSortMode.None).Any(u => u.IsAlive));

            // 장비 떨어뜨리기: 땅에 떨어졌다가 위쪽 바로 날아가서 사라진다 (개수는 바로 는다)
            EquipmentData shield = stage.Stage.loot.First(e => e != null);
            stage.DevSetEquipment(shield, 0, 0);
            stage.DevAddLoot(shield, 3);
            Check("drop-spawned", FindObjectsByType<LootDrop>(FindObjectsSortMode.None).Length == 3 && stage.GetEquipmentCount(shield) == 3);
            yield return new WaitForSeconds(0.3f);
            if (shot != "") Capture(shot.Replace(".png", "_drop.png"), null, 1920, 1080);
            yield return new WaitForSeconds(2f);
            Check("drop-flew-to-hud", FindObjectsByType<LootDrop>(FindObjectsSortMode.None).Length == 0);

            // 덱 바꾸기: 웨이브 1이 끝난 뒤 준비 시간에만, 판당 3번
            var view = FindFirstObjectByType<BattleDeckView>();
            Check("deck-change-not-before-wave1", !stage.CanChangeDeck && view != null && !view.bar.activeSelf);
            stage.TryBuild(g, Find("golem_altar"));
            GameSpeed.SetSpeed(8f);
            stage.StartNextWave();
            for (float t = 0f; stage.State == StageState.Wave && t < 120f; t += Time.deltaTime) yield return null;
            GameSpeed.SetSpeed(2f);
            yield return null;
            Check("deck-change-after-wave1", stage.State == StageState.Prep && stage.CanChangeDeck && stage.DeckChangesLeft == 3 && view.bar.activeSelf);
            Check("deck-same-not-counted", !stage.TryChangeDeck(new List<TowerData>(stage.Towers)) && stage.DeckChangesLeft == 3);
            if (shot != "") Capture(shot.Replace(".png", "_battlebar.png"), null, 1920, 1080);   // 웨이브 사이: 덱 바꾸기 + 봉인 해제 막대
            if (shot != "")
            {
                view.Open();
                yield return null;
                Capture(shot.Replace(".png", "_deckchange.png"), null, 1920, 1080);
                view.panel.Close();
            }
            // 12/15 밤: 봉인 해제(장비) 버튼도 같은 막대에, 웨이브 사이에만. 열면 이번 판 장비 수로 보인다
            Check("battle-mod-button", view.modButton != null && view.modButton.gameObject.activeInHierarchy && view.modPanel != null);
            view.OpenMods();
            yield return null;
            Check("battle-mod-open", view.modPanel.IsOpen && view.modPanel.stockText.text.StartsWith("이번 판"), view.modPanel.stockText.text);
            if (shot != "") Capture(shot.Replace(".png", "_battlemods.png"), null, 1920, 1080);
            view.modPanel.Close();
            TowerData golemData = Find("golem_altar");
            var newDeck = stage.Towers.Where(t => t != golemData).ToList();
            Check("deck-change", stage.TryChangeDeck(newDeck) && stage.DeckChangesLeft == 2 && !stage.Towers.Contains(golemData)
                && !stage.TryBuild(stage.Map.slots[5], golemData) && g.Tower != null, "left=" + stage.DeckChangesLeft);
            stage.TryChangeDeck(new List<TowerData>(newDeck) { golemData });
            stage.TryChangeDeck(newDeck);
            Check("deck-change-limit", stage.DeckChangesLeft == 0 && !stage.CanChangeDeck && !stage.TryChangeDeck(new List<TowerData>(newDeck) { golemData }));
            Log("sell summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done sell");
        }

        // ---------- lobby: 로비 → 덱 편성 → 출전 (기획서 3.1, 14 "덱 4종 외 건설 불가") ----------
        IEnumerator LobbyLab()
        {
            string shot = SessionState.GetString(ShotKey, "");
            var lobby = FindFirstObjectByType<LobbyUI>();
            yield return new WaitForSeconds(0.3f);
            // 12/15 밤: 진짜 로비 = 타이틀 → 게임 시작 → 스테이지 지도
            Check("lobby-title-first", lobby.titleScreen != null && lobby.titleScreen.activeSelf && !lobby.MapShown);
            if (shot != "") Capture(shot.Replace(".png", "_title.png"), null, 1920, 1080);
            if (shot != "") Capture(shot.Replace(".png", "_title_720.png"), null, 1280, 720);
            lobby.gameStartButton.onClick.Invoke();
            yield return null;
            Check("lobby-map-open", lobby.MapShown && !lobby.titleScreen.activeSelf);
            yield return new WaitForSeconds(0.2f);
            // 깃발(이름표·후광)이 위아래 막대에 가리지 않는다
            Canvas.ForceUpdateCanvases();
            var c4 = new Vector3[4];
            ((RectTransform)lobby.mapScreen.transform.Find("TopBar")).GetWorldCorners(c4);
            float topBarY = c4[0].y;
            ((RectTransform)lobby.mapScreen.transform.Find("BottomBar")).GetWorldCorners(c4);
            float bottomBarY = c4[1].y;
            string blocked = "";
            foreach (LobbyUI.StageNodeView nd in lobby.stageNodes)
            {
                ((RectTransform)nd.nameText.transform.parent).GetWorldCorners(c4);
                if (c4[0].y < bottomBarY) blocked += nd.nameText.text + " plate ";
                ((RectTransform)nd.selectedFrame.transform).GetWorldCorners(c4);
                if (c4[1].y > topBarY) blocked += nd.nameText.text + " glow ";
            }
            Check("lobby-flags-clear", blocked == "", blocked);
            if (shot != "") Capture(shot.Replace(".png", "_lobby.png"), null, 1920, 1080);
            if (shot != "") Capture(shot.Replace(".png", "_lobby_720.png"), null, 1280, 720);   // 12/15 밤 점검: 작은 창
            Check("lobby-roster", lobby.roster.Length == 8, "towers=" + string.Join(",", lobby.roster.Select(t => t.id)));

            // 시연용: 클리어 기록이 없어도 스테이지 5개 모두 출전할 수 있다.
            PlayerProfile clears = SaveService.Profile;
            clears.clearedStages.Clear();
            // 12/15: 스테이지 칸 5개를 눌러 고른다 (칸마다 대표 병종 그림)
            Check("lobby-stages-5", lobby.stages.Length == 5 && lobby.stageNodes.Length == 5 && lobby.stageNodes.All(nd => nd != null && nd.button != null && nd.portrait != null && nd.portrait.sprite != null));
            lobby.stageNodes[1].button.onClick.Invoke();
            Check("lobby-node-click", lobby.SelectedIndex == 1 && lobby.stageNodes[1].selectedFrame.activeSelf && !lobby.stageNodes[0].selectedFrame.activeSelf, "selected=" + lobby.SelectedIndex);
            foreach (StageData demoStage in lobby.stages)
            {
                lobby.SelectStage(System.Array.IndexOf(lobby.stages, demoStage));
                Check("lobby-demo-stage" + demoStage.stageNumber + "-open", lobby.startButton.interactable
                    && LobbyUI.IsUnlocked(demoStage, clears) && demoStage.startGold == StageData.DemoStartGold, lobby.infoText.text);
            }
            if (shot != "") Capture(shot.Replace(".png", "_lobby_open.png"), null, 1920, 1080);
            clears.clearedStages.Add(1);
            lobby.SelectStage(1);
            Check("lobby-stage2-open", lobby.startButton.interactable && lobby.stageTitleText.text.Contains("2"), lobby.stageTitleText.text);
            lobby.SelectStage(0);
            // 마왕 연구 (12/14): 장비 연구 8줄 + 마왕의 계약 (테스트 결제)
            PlayerProfile rp = SaveService.Profile;
            rp.research.Clear();
            Check("lobby-research-open-button", lobby.researchButton != null && lobby.researchButton.interactable && lobby.warehouseButton.interactable);
            EquipmentRules.SetCount(rp, "shield", 9);
            lobby.researchButton.onClick.Invoke();
            yield return null;
            TowerData golemForResearch = lobby.roster.First(t => t.id == "golem_altar");
            Check("research-open", ResearchOverlay.IsOpen && ResearchOverlay.RowCount == 8, "rows=" + ResearchOverlay.RowCount);
            Check("research-golem", ResearchOverlay.DevResearch(golemForResearch) && ResearchOverlay.DevResearch(golemForResearch)
                && ResearchRules.TowerLevel(rp, golemForResearch) == 2 && EquipmentRules.Count(rp, "shield") == 1 && !ResearchOverlay.DevResearch(golemForResearch));
            ResearchOverlay.Grant(ResearchRules.GoldContract);
            ResearchOverlay.Grant(ResearchRules.DeckContract);
            ResearchOverlay.Grant(ResearchRules.DeckContract);
            Check("research-contract", ResearchRules.StartGoldBonus(rp) == 30 && ResearchRules.ExtraDeckChanges(rp) == 1
                && rp.purchases.Count(x => x.productId.StartsWith("contract_")) == 2);
            yield return null;
            if (shot != "") Capture(shot.Replace(".png", "_research.png"), null, 1920, 1080);
            if (shot != "") Capture(shot.Replace(".png", "_research_720.png"), null, 1280, 720);
            ResearchOverlay.Close();
            rp.research.Clear();
            rp.purchases.RemoveAll(x => x.productId.StartsWith("contract_"));
            EquipmentRules.SetCount(rp, "shield", 0);

            // 역침공: 준비 중 버튼 → 설명 창
            Check("invasion-button", lobby.invasionButton != null && lobby.invasionPopup != null && !lobby.invasionPopup.activeSelf);
            lobby.invasionButton.onClick.Invoke();
            Check("invasion-popup", lobby.invasionPopup.activeSelf);
            if (shot != "") Capture(shot.Replace(".png", "_invasion.png"), null, 1920, 1080);
            if (shot != "") Capture(shot.Replace(".png", "_invasion_720.png"), null, 1280, 720);
            lobby.invasionPopup.SetActive(false);

            // 타이틀로 → 다시 게임 시작
            lobby.backToTitleButton.onClick.Invoke();
            yield return null;
            bool backOk = lobby.titleScreen.activeSelf && !lobby.MapShown;
            lobby.gameStartButton.onClick.Invoke();
            yield return null;
            Check("lobby-back-to-title", backOk && lobby.MapShown);

            // 봉인 해제 화면: 방패 12개 → 골렘 제단 C 풀기 → 2개 남음 (테스트 중엔 저장 안 됨)
            PlayerProfile profile = SaveService.Profile;
            profile.unlockedMods.Clear();
            profile.warehouse.Clear();
            EquipmentRules.SetCount(profile, "shield", 12);
            lobby.OpenMods();
            yield return null;
            ModPanel mods = lobby.modPanel;
            ModRow[] rows = mods.list.GetComponentsInChildren<ModRow>(false);
            TowerData golemTower = lobby.roster.First(t => t.id == "golem_altar");
            ModRow golemRow = rows.FirstOrDefault(r => r.Tower == golemTower);
            ModRow archerRow = rows.FirstOrDefault(r => r.Tower.id == "skeleton_archer");
            Check("mods-open", mods.IsOpen && rows.Length == lobby.roster.Length && golemRow != null && golemRow.button.interactable
                && archerRow != null && !archerRow.button.interactable, "rows=" + rows.Length);
            // 12/15: 줄이 상자 밖으로 넘치지 않는다 (타워 8종이 되며 마지막 줄이 화면 밖으로 나갔었다)
            Canvas.ForceUpdateCanvases();
            var listCorners = new Vector3[4];
            var rowCorners = new Vector3[4];
            mods.list.GetWorldCorners(listCorners);
            ((RectTransform)rows[rows.Length - 1].transform).GetWorldCorners(rowCorners);
            Check("mods-rows-fit", rowCorners[0].y >= listCorners[0].y - 0.5f, "rowBottom=" + rowCorners[0].y.ToString("0.#") + " listBottom=" + listCorners[0].y.ToString("0.#"));
            if (shot != "") Capture(shot.Replace(".png", "_mods.png"), null, 1920, 1080);
            if (shot != "") Capture(shot.Replace(".png", "_mods_720.png"), null, 1280, 720);
            Check("mods-unlock", mods.Unlock(golemTower) && EquipmentRules.Count(profile, "shield") == 2 && EquipmentRules.IsUnlocked(profile, golemTower)
                && !golemRow.button.interactable && !mods.Unlock(golemTower), "shield=" + EquipmentRules.Count(profile, "shield"));
            mods.Close();

            lobby.OpenDeck(true);
            yield return null;
            DeckPanel deck = lobby.deckPanel;
            int cards = deck.grid.GetComponentsInChildren<DeckCard>(false).Length;
            int playable = lobby.roster.Count(DeckRules.IsPlayable);
            Check("deck-open", deck.IsOpen && cards == lobby.roster.Length, "cards=" + cards);
            Check("deck-default-complete", deck.CanConfirm && deck.Deck.Count == Mathf.Min(4, playable), "deck=" + string.Join(",", deck.Deck.Select(t => t.id)));
            // 마왕 간부 칸: 스테이지 1만 지켰으면 악마의 눈만 열려 있다 (없음 → 악마의 눈 → 없음)
            Check("deck-general-slot", deck.generalButton != null && deck.generalButton.gameObject.activeSelf && deck.generals.Length == 3);
            deck.generalButton.onClick.Invoke();
            GeneralData firstGeneral = deck.SelectedGeneral;
            deck.generalButton.onClick.Invoke();
            Check("deck-general-cycle", firstGeneral != null && firstGeneral.id == "demon_eye" && deck.SelectedGeneral == null, firstGeneral != null ? firstGeneral.id : "none");
            deck.generalButton.onClick.Invoke();
            if (shot != "")
            {
                DeckCard golemCard = deck.grid.GetComponentsInChildren<DeckCard>(false).FirstOrDefault(c => c.Data.id == "golem_altar");
                if (golemCard) golemCard.OnPointerEnter(null);   // 오른쪽 설명 칸에 골렘 제단 (제물 문구 확인)
                Capture(shot.Replace(".png", "_deck.png"), null, 1920, 1080);
                Capture(shot.Replace(".png", "_deck_720.png"), null, 1280, 720);
            }
            TowerData locked = lobby.roster.FirstOrDefault(t => !DeckRules.IsPlayable(t));
            // 12/16: 저장된 덱은 편집기에서 직접 해 본 판으로 바뀔 수 있다 (해골 궁수가 없을 수도) → 덱에 실제로 있는 탑으로 검사
            TowerData archerT = lobby.roster.First(t => t.id == "skeleton_archer");
            TowerData inDeck = deck.Deck.Contains(archerT) ? archerT : deck.Deck[0];
            Check("deck-locked-refused", locked == null || !deck.Toggle(locked), locked != null ? locked.id : "-");
            Check("deck-remove", deck.Toggle(inDeck) && !deck.Deck.Contains(inDeck) && !deck.CanConfirm, inDeck.id);
            if (shot != "") Capture(shot.Replace(".png", "_deck_missing.png"), null, 1920, 1080);
            Check("deck-add", deck.Toggle(inDeck) && deck.Deck.Contains(inDeck) && deck.CanConfirm, inDeck.id);
            // 12/15 밤: 시너지는 덱에만 있어도 켜진다 → 묘지 + 궁수가 둘 다 덱에 있으면 죽음의 군단이 "켜짐"
            //   빠진 쪽은 다른 탑과 잠깐 바꿔 넣고, 사진을 찍은 뒤 원래 덱으로 되돌린다
            TowerData cryptT = lobby.roster.First(t => t.id == "undead_crypt");
            var need = new[] { cryptT, archerT }.Where(t => !deck.Deck.Contains(t)).ToList();
            var spare = deck.Deck.Where(t => t != cryptT && t != archerT).Take(need.Count).ToList();
            if (spare.Count == need.Count)
            {
                for (int i = 0; i < need.Count; i++) { deck.Toggle(spare[i]); deck.Toggle(need[i]); }
                yield return null;
                Check("deck-synergy-on-shown", deck.stageInfoText.text.Contains("켜짐"), "swapped=" + need.Count);
                if (shot != "")
                {
                    DeckCard cryptCard = deck.grid.GetComponentsInChildren<DeckCard>(false).FirstOrDefault(c => c.Data.id == "undead_crypt");
                    if (cryptCard) cryptCard.OnPointerEnter(null);
                    Capture(shot.Replace(".png", "_deck_synergy.png"), null, 1920, 1080);
                }
                for (int i = need.Count - 1; i >= 0; i--) { deck.Toggle(need[i]); deck.Toggle(spare[i]); }
            }
            List<string> chosen = DeckRules.ToIds(deck.Deck);
            deck.Confirm();

            for (float t = 0f; StageManager.Instance == null && t < 10f; t += Time.unscaledDeltaTime) yield return null;
            yield return null;
            StageManager stage = StageManager.Instance;
            Check("game-loaded", stage != null);
            if (stage == null) { Log("done lobby"); yield break; }
            Check("game-demo-start-gold", stage.Gold == StageData.DemoStartGold, "gold=" + stage.Gold);
            Check("game-towers=deck", stage.Towers.Select(t => t.id).SequenceEqual(chosen), "towers=" + string.Join(",", stage.Towers.Select(t => t.id)));
            Check("game-general-deck-only", stage.General != null && stage.General.id == "demon_eye" && !stage.CanPlaceGeneral
                && !stage.BuildOptions.Contains(stage.GeneralPlace), stage.General != null ? stage.General.id : "none");
            BuildSlot slot = stage.Map.slots[0];
            Check("build-locked-refused", locked == null || !stage.TryBuild(slot, locked));
            stage.AddGold(1000);
            Check("build-deck-ok", stage.TryBuild(slot, inDeck), inDeck.id);
            // 덱에서 뺀 타워: 덱을 [궁수]로 바꾼 것처럼 판정 (지금은 고를 수 있는 3종을 모두 가져가야 해서 직접 확인)
            stage.Towers.Remove(lobby.roster.First(t => t.id == "golem_altar"));
            Check("build-out-of-deck-refused", !stage.TryBuild(stage.Map.slots[1], lobby.roster.First(t => t.id == "golem_altar")));
            Log("lobby summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done lobby");
        }

        // ---------- 웨이브 끝 규칙 (기획서 14.2): 웨이브가 끝난 순간 살아 있는 소환 유닛·제물 효과·상태이상 = 0 ----------
        int waveEndChecks, waveEndFails;

        void OnWaveEnded()
        {
            StageManager stage = StageManager.Instance;
            int golems = GolemUnit.Active.Count(g => g != null && g.IsAlive);
            int slimes = FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None).Count(s => !s.Gone);
            int effects = stage.Humans.Count(h => h != null && h.Status.ActiveMask != 0);
            bool ok = golems == 0 && slimes == 0 && WaveScope.Count == 0 && effects == 0;
            waveEndChecks++;
            string line = "waveEnd wave=" + stage.WaveIndex + " golems=" + golems + " slimes=" + slimes + " scoped=" + WaveScope.Count + " statusHumans=" + effects;
            if (ok) Log(line + " ok");
            else { waveEndFails++; Debug.LogError("[Playtest] " + line + " FAIL"); }
        }

        // ---------- status: 상태이상 규칙 (StatusEffects) + 실제 인간에게 걸었을 때 움직임·피해 ----------
        int statusChecks, statusFails;

        void Check(string name, bool ok, string detail = "")
        {
            statusChecks++;
            string line = "status " + name + (detail != "" ? " " + detail : "");
            if (ok) Log(line + " PASS");
            else { statusFails++; Debug.LogError("[Playtest] " + line + " FAIL"); }
        }

        IEnumerator StatusLab(StageManager stage)
        {
            // 1) 규칙만 (시간을 직접 흘린다)
            var s = new StatusEffects();
            Check("slow-apply", s.Apply(StatusKind.Slow, 0.3f, 2f) && Mathf.Approximately(s.Strength(StatusKind.Slow), 0.3f));
            Check("weaker-ignored", !s.Apply(StatusKind.Slow, 0.2f, 5f) && Mathf.Approximately(s.Strength(StatusKind.Slow), 0.3f) && Mathf.Approximately(s.TimeLeft(StatusKind.Slow), 2f));
            Check("same-refresh", s.Apply(StatusKind.Slow, 0.3f, 4f) && Mathf.Approximately(s.TimeLeft(StatusKind.Slow), 4f));
            Check("same-shorter-keeps-time", !s.Apply(StatusKind.Slow, 0.3f, 1f) && Mathf.Approximately(s.TimeLeft(StatusKind.Slow), 4f));
            Check("stronger-replaces", s.Apply(StatusKind.Slow, 0.5f, 1f) && Mathf.Approximately(s.Strength(StatusKind.Slow), 0.5f) && Mathf.Approximately(s.TimeLeft(StatusKind.Slow), 1f));
            Check("kinds-together", s.Apply(StatusKind.Poison, 3f, 4f) && s.Apply(StatusKind.Vulnerable, 0.15f, 4f) && s.Has(StatusKind.Slow) && s.Has(StatusKind.Poison) && s.Has(StatusKind.Vulnerable));
            s.Tick(1.01f);
            Check("expire", !s.Has(StatusKind.Slow) && s.Strength(StatusKind.Slow) == 0f && s.Has(StatusKind.Poison));
            Check("bind-apply", s.Apply(StatusKind.Bind, 1f, 1.2f, 2f));
            s.Tick(1.3f);
            Check("bind-ends-immune", !s.Has(StatusKind.Bind) && s.BindImmune);
            Check("bind-immune-refuses", !s.Apply(StatusKind.Bind, 1f, 1.2f, 2f));
            s.Tick(2.01f);
            Check("immunity-ends", !s.BindImmune && s.Apply(StatusKind.Bind, 1f, 1.2f, 2f));

            // 2) 실제 인간: 같은 병종 셋(그냥 / 둔화 50% / 속박)을 나란히 걷게 하고 1초 동안 간 거리를 비교
            var kinds = new List<HumanData>();
            foreach (WaveData w in stage.Stage.waves)
                foreach (SpawnGroup g in w.groups)
                    if (g.human != null && !kinds.Contains(g.human)) kinds.Add(g.human);
            HumanData walker = kinds.FirstOrDefault(k => !k.ranged) ?? kinds[0];
            HumanData armored = kinds.OrderByDescending(k => k.armor).ThenByDescending(k => k.maxHp).First();
            PathRoute route = stage.Map.routes[0];
            HumanUnit Spawn(HumanData d)
            {
                HumanUnit h = Instantiate(stage.humanPrefab);
                h.name = "status_" + d.id;
                h.Init(d, route, stage);
                h.DevAdvance(2f);
                return h;
            }
            HumanUnit plain = Spawn(walker), slowed = Spawn(walker), bound = Spawn(walker);
            yield return null;
            float p0 = plain.Progress, s0 = slowed.Progress, b0 = bound.Progress;
            slowed.ApplyStatus(StatusKind.Slow, 0.5f, 10f);
            bool bindOk = bound.ApplyStatus(StatusKind.Bind, 1f, 1.2f, 2f);
            Check("tint-slow", slowed.body.color != Color.white, "color=" + slowed.body.color);
            yield return new WaitForSeconds(1f);
            float dp = plain.Progress - p0, ds = slowed.Progress - s0, db = bound.Progress - b0;
            Check("slow-half-speed", dp > 0.1f && Mathf.Abs(ds / dp - 0.5f) < 0.06f, "plain=" + dp.ToString("F3") + " slowed=" + ds.ToString("F3"));
            Check("bind-stops", bindOk && db < 0.001f && bound.IsBound, "bound=" + db.ToString("F3"));
            yield return new WaitForSeconds(0.5f);   // 1.5초: 속박 풀림, 면역 중
            Check("bind-released-walks", !bound.IsBound && bound.Progress - b0 > 0.01f && bound.body.color == Color.white);
            Check("bind-immune-human", !bound.ApplyStatus(StatusKind.Bind, 1f, 1.2f, 2f));
            yield return new WaitForSeconds(2f);     // 3.5초: 면역 끝
            Check("bind-again-after-immunity", bound.ApplyStatus(StatusKind.Bind, 1f, 1.2f, 2f));

            // 3) 피해: 독(방어 무시) 3 x 4초 = 12, 받는 피해 +15%가 같이 걸리면 13.8 → 13, 직접 피해는 방어를 뺀 뒤 1.15배
            HumanUnit poisoned = Spawn(armored), weakened = Spawn(armored), direct = Spawn(armored);
            int hp1 = poisoned.Hp, hp2 = weakened.Hp;
            poisoned.ApplyStatus(StatusKind.Poison, 3f, 4f);
            weakened.ApplyStatus(StatusKind.Poison, 3f, 4f);
            weakened.ApplyStatus(StatusKind.Vulnerable, 0.15f, 4f);
            int armor = armored.armor;
            int hp3 = direct.Hp;
            direct.TakeDamage(10);
            int plainHit = hp3 - direct.Hp;
            direct.TakeDamage(10, ignoreArmor: true);
            int pierceHit = hp3 - plainHit - direct.Hp;
            direct.ApplyStatus(StatusKind.Vulnerable, 0.15f, 10f);
            int before = direct.Hp;
            direct.TakeDamage(10);
            int vulnHit = before - direct.Hp;
            Check("armor", plainHit == Mathf.Max(1, 10 - armor), "armor=" + armor + " hit=" + plainHit);
            Check("ignore-armor", pierceHit == 10, "hit=" + pierceHit);
            Check("vulnerable-direct", vulnHit == Mathf.RoundToInt(Mathf.Max(1, 10 - armor) * 1.15f), "hit=" + vulnHit);
            Check("tint-poison", poisoned.body.color != Color.white);
            yield return new WaitForSeconds(4.5f);
            Check("poison-12", hp1 - poisoned.Hp == 12, "lost=" + (hp1 - poisoned.Hp));
            Check("poison-vulnerable-13", hp2 - weakened.Hp == 13, "lost=" + (hp2 - weakened.Hp));
            Check("effects-cleared", poisoned.Status.ActiveMask == 0 && weakened.Status.ActiveMask == 0 && poisoned.body.color == Color.white);

            foreach (HumanUnit h in new[] { plain, slowed, bound, poisoned, weakened, direct })
                if (h != null && h.IsAlive) h.TakeDamage(99999);
            Log("status summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done status");
        }

        // ---------- golemlab: 골렘 제단 자리를 바꿔 가며 인간이 골렘에게 붙는 모습·궁수 화살을 기록 ----------
        // 실제 슬롯 전부 + 세로로 걷는 길 옆 임시 자리마다: 제단 하나 → 골렘이 서면 그 길 3칸 앞에서 인간 8명 출발
        // → 다 끝나면 제단을 치우고 다음 자리. 웨이브는 시작하지 않고, 골렘을 지나친 인간은 바로 치운다(성 체력 그대로).
        class LabStat
        {
            public int blocks, engages, faceBad, vertical, shots, shotBackward, shotSteep, shotOtherRoute, golemPunches, golemFaceBad, passed;
            public int passInsideGolem, passThroughFighter;   // 막히지 않고 지나가던 인간이 골렘 발밑 / 싸우는 인간 발밑을 밟고 지나간 수
            public float sumEngageDist, maxEngageDist, minGap = 99f, maxWait;
        }

        readonly LabStat lab = new LabStat();
        readonly List<HumanUnit> labHumans = new List<HumanUnit>();
        readonly Dictionary<HumanUnit, PathRoute> labRoute = new Dictionary<HumanUnit, PathRoute>();
        readonly Dictionary<HumanUnit, float> labBlockTime = new Dictionary<HumanUnit, float>();
        readonly HashSet<HumanUnit> labEngaged = new HashSet<HumanUnit>();
        readonly HashSet<Projectile> labArrows = new HashSet<Projectile>();
        readonly HashSet<HumanUnit> labInsideGolem = new HashSet<HumanUnit>();
        readonly HashSet<HumanUnit> labThroughFighter = new HashSet<HumanUnit>();
        bool labGolemWasPunching;
        int labScene, labBlockShots, labArrowShots, labPassShots;

        IEnumerator GolemLab(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            stage.AddGold(100000);
            TowerData altarData = stage.Stage.towers.FirstOrDefault(t => t != null && t.prefab != null && t.id == "golem_altar");
            var kinds = new List<HumanData>();
            foreach (WaveData w in stage.Stage.waves)
                foreach (SpawnGroup g in w.groups)
                    if (g.human != null && !kinds.Contains(g.human)) kinds.Add(g.human);
            HumanData Kind(string id) => kinds.FirstOrDefault(k => k.id == id) ?? kinds[0];
            HumanData[] order = { Kind("clubman"), Kind("shieldman"), Kind("archer"), Kind("clubman"), Kind("footman"), Kind("shieldman"), Kind("archer"), Kind("clubman") };
            Log("lab kinds=" + string.Join(",", kinds.Select(k => k.id)) + " routes=" + stage.Map.routes.Length + " slots=" + stage.Map.slots.Length);

            var places = new List<(string name, Vector2 pos, BuildSlot slot)>();
            foreach (BuildSlot s in stage.Map.slots) places.Add((s.name, s.transform.position, s));
            int v = 0;
            foreach (Vector2 p in VerticalSideSpots(stage)) places.Add(("Vert" + (++v), p, null));

            foreach (var place in places)
            {
                labScene++;
                BuildSlot slot = place.slot;
                if (slot == null)
                {
                    slot = new GameObject("LabSlot").AddComponent<BuildSlot>();
                    slot.transform.position = place.pos;
                }
                if (altarData == null || !stage.TryBuild(slot, altarData)) { Log("lab build failed at " + place.name); continue; }
                var altar = (GolemAltarTower)slot.Tower;
                for (float w = 0f; (altar.Golem == null || !altar.Golem.IsAlive) && w < 6f; w += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(0.5f);
                Vector2 rally = altar.RallyPoint;
                List<PathRoute> routes = stage.Map.routes.Where(r => r != null && r.DistanceTo(rally) < 0.3f).ToList();
                Log("lab scene=" + labScene + " at=" + place.name + " slot=" + F(place.pos) + " rally=" + F(rally)
                    + " routes=" + string.Join("+", routes.Select(r => r.name)) + " golem=" + (altar.Golem != null));
                labBlockShots = labArrowShots = labPassShots = 0;

                float t = 0f, nextSpawn = 0f;
                int spawned = 0;
                while (t < 40f)
                {
                    if (spawned < order.Length && t >= nextSpawn && routes.Count > 0)
                    {
                        PathRoute r = routes[spawned % routes.Count];
                        HumanUnit h = Instantiate(stage.humanPrefab);
                        h.name = "lab_" + order[spawned].id;
                        h.Init(order[spawned], r, stage);
                        h.DevAdvance(Mathf.Max(0f, Along(r, rally) - 3f));
                        labHumans.Add(h);
                        labRoute[h] = r;
                        spawned++;
                        nextSpawn += 0.9f;
                    }
                    LabWatch(altar, rally, shot);
                    if (spawned == order.Length && labHumans.All(h => h == null || !h.IsAlive)) break;
                    t += Time.deltaTime;
                    yield return null;
                }
                while (burstRunning) yield return null;

                foreach (HumanUnit h in labHumans) if (h != null && h.IsAlive) h.TakeDamage(99999);
                labHumans.Clear();
                labRoute.Clear();
                Destroy(altar.gameObject);
                slot.SetTower(null);
                if (place.slot == null) Destroy(slot.gameObject);
                yield return new WaitForSeconds(0.6f);
            }

            float avg = lab.engages > 0 ? lab.sumEngageDist / lab.engages : 0f;
            Log("lab summary scenes=" + labScene + " blocks=" + lab.blocks + " engages=" + lab.engages
                + " faceBad=" + lab.faceBad + " vertical=" + lab.vertical + " engageDist avg=" + avg.ToString("F2") + " max=" + lab.maxEngageDist.ToString("F2")
                + " waitMax=" + lab.maxWait.ToString("F2") + " minGap=" + lab.minGap.ToString("F2") + " passedFullGolem=" + lab.passed
                + " passInsideGolem=" + lab.passInsideGolem + " passThroughFighter=" + lab.passThroughFighter);
            Log("lab summary golemPunches=" + lab.golemPunches + " golemFaceBad=" + lab.golemFaceBad
                + " shots=" + lab.shots + " shotBackward=" + lab.shotBackward + " shotSteep=" + lab.shotSteep + " shotOtherRoute=" + lab.shotOtherRoute);
            Log("done golemlab");
        }

        void LabWatch(GolemAltarTower altar, Vector2 rally, string shot)
        {
            GolemUnit golem = altar.Golem;
            foreach (HumanUnit h in labHumans)
            {
                if (h == null || !h.IsAlive) continue;
                GolemUnit g = h.Blocker;
                Vector2 hp = h.transform.position;

                if (g != null && !labBlockTime.ContainsKey(h))
                {
                    labBlockTime[h] = Time.time;
                    lab.blocks++;
                    Vector2 rel = hp - (Vector2)g.transform.position;
                    Log("lab block s=" + labScene + " " + h.Data.id + " walk=" + h.Facing + " rel=" + F(rel) + " d=" + rel.magnitude.ToString("F2"));
                    if (shot != "" && !burstRunning && labBlockShots < 1)
                    {
                        labBlockShots++;
                        StartCoroutine(ZoomBurst(shot, "s" + labScene.ToString("00") + "_blk", g.transform.position + new Vector3(0f, 0.35f, 0f), 14, 0.1f));
                    }
                }

                // 근접병의 첫 공격 시작: 골렘과의 거리·각도, 바라보는 방향
                if (g != null && !h.Data.ranged && h.anim.Current == h.Data.attack && labEngaged.Add(h))
                {
                    Vector2 rel = hp - (Vector2)g.transform.position;
                    bool faceOk = h.body.flipX == (rel.x > 0f);
                    bool vertical = Mathf.Abs(rel.y) > Mathf.Abs(rel.x);
                    float wait = Time.time - labBlockTime[h];
                    lab.engages++;
                    lab.sumEngageDist += rel.magnitude;
                    lab.maxEngageDist = Mathf.Max(lab.maxEngageDist, rel.magnitude);
                    lab.maxWait = Mathf.Max(lab.maxWait, wait);
                    if (!faceOk) lab.faceBad++;
                    if (vertical) lab.vertical++;
                    Log("lab engage s=" + labScene + " " + h.Data.id + " rel=" + F(rel) + " d=" + rel.magnitude.ToString("F2")
                        + " faceOk=" + faceOk + " vertical=" + vertical + " wait=" + wait.ToString("F2"));
                }

                // 궁수가 시위를 놓기 직전: 쏘는 장면 연속 사진
                if (h.Data.ranged && h.ShootingGolem && h.anim.Current == h.Data.attack && h.anim.FrameIndex >= 10
                    && shot != "" && !burstRunning && labArrowShots < 1 && golem != null)
                {
                    labArrowShots++;
                    Vector3 mid = (h.transform.position + golem.transform.position) * 0.5f + new Vector3(0f, 0.3f, 0f);
                    StartCoroutine(ZoomBurst(shot, "s" + labScene.ToString("00") + "_arr", mid, 12, 0.035f, 1.5f));
                }

                // 막히지 않고 걷는 인간이 골렘 몸(발밑 타원 가로 0.5, 세로 0.25)이나 싸우는 인간 발밑(0.22 x 0.1)을 밟고 지나가는지
                if (g == null && !h.ShootingGolem && golem != null && golem.IsAlive)
                {
                    Vector2 rg = hp - (Vector2)golem.transform.position;
                    if ((rg.x / 0.5f) * (rg.x / 0.5f) + (rg.y / 0.25f) * (rg.y / 0.25f) < 1f && labInsideGolem.Add(h))
                    {
                        lab.passInsideGolem++;
                        Log("lab passInside s=" + labScene + " " + h.Data.id + " rel=" + F(rg));
                    }
                    foreach (HumanUnit f in golem.Blocked)
                    {
                        if (f == null || f == h || !f.IsAlive || !f.InPlace) continue;
                        Vector2 rf = hp - (Vector2)f.transform.position;
                        if ((rf.x / 0.22f) * (rf.x / 0.22f) + (rf.y / 0.1f) * (rf.y / 0.1f) < 1f && labThroughFighter.Add(h))
                        {
                            lab.passThroughFighter++;
                            Log("lab passFighter s=" + labScene + " " + h.Data.id + " over " + f.Data.id + " relGolem=" + F(rg) + " full=" + !golem.CanBlock);
                        }
                    }
                    if (rg.magnitude < 0.9f && golem.BlockedCount > 0 && shot != "" && !burstRunning && labPassShots < 1)
                    {
                        labPassShots++;
                        StartCoroutine(ZoomBurst(shot, "s" + labScene.ToString("00") + "_pas", golem.transform.position + new Vector3(0f, 0.35f, 0f), 12, 0.12f, 1.3f));
                    }
                }

                // 골렘을 지나친 인간은 치운다 (막히지 못하고 지나간 수도 센다)
                if (g == null && !h.ShootingGolem && labRoute.TryGetValue(h, out PathRoute r) && Along(r, hp) > Along(r, rally) + 1.6f)
                {
                    if (!labBlockTime.ContainsKey(h) && golem != null && golem.IsAlive) lab.passed++;
                    h.TakeDamage(99999);
                }
            }

            // 같은 골렘에게 막혀 싸우는 인간끼리 가장 가까운 거리 (겹쳐 서는지)
            if (golem != null)
            {
                var fighting = golem.Blocked.Where(h => h != null && h.IsAlive && labEngaged.Contains(h)).ToList();
                for (int i = 0; i < fighting.Count; i++)
                    for (int j = i + 1; j < fighting.Count; j++)
                        lab.minGap = Mathf.Min(lab.minGap, Vector2.Distance(fighting[i].transform.position, fighting[j].transform.position));

                // 골렘이 주먹을 시작할 때 때리는 상대를 보고 있는지
                if (golem.Punching && !labGolemWasPunching && golem.PunchTarget != null)
                {
                    lab.golemPunches++;
                    bool ok = golem.FacingLeft == (golem.PunchTarget.transform.position.x < golem.transform.position.x);
                    if (!ok) lab.golemFaceBad++;
                }
                labGolemWasPunching = golem.Punching;
            }

            // 새로 생긴 인간 화살: 나가는 방향이 궁수가 보는 쪽인지, 너무 가파른지, 다른 길의 골렘을 쐈는지
            foreach (Projectile p in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
            {
                if (!labArrows.Add(p)) continue;
                HumanUnit archer = labHumans.Where(h => h != null && h.IsAlive && h.Data.ranged)
                    .OrderBy(h => ((Vector2)h.transform.position - (Vector2)p.transform.position).sqrMagnitude).FirstOrDefault();
                if (archer == null || Vector2.Distance(archer.transform.position, p.transform.position) > 0.6f) continue;
                lab.shots++;
                Vector2 dir = p.transform.right;
                float facing = archer.body.flipX ? -1f : 1f;
                bool backward = dir.x * facing < -0.05f;
                bool steep = Mathf.Abs(dir.y) > 0.7f;
                bool otherRoute = labRoute.TryGetValue(archer, out PathRoute ar) && golem != null && ar.DistanceTo(golem.transform.position) > 0.5f;
                if (backward) lab.shotBackward++;
                if (steep) lab.shotSteep++;
                if (otherRoute) lab.shotOtherRoute++;
                Log("lab shot s=" + labScene + " from=" + F(p.transform.position) + " dir=" + F(dir) + " facing=" + facing
                    + " backward=" + backward + " steep=" + steep + " otherRoute=" + otherRoute);
            }
        }

        // 거의 세로로 걷는 길 구간(화면 안) 옆 1.1칸 풀밭 자리: 골렘이 그 구간 위에 서도록 (위·아래에서 다가오는 경우 확인용)
        static List<Vector2> VerticalSideSpots(StageManager stage)
        {
            var list = new List<Vector2>();
            foreach (PathRoute r in stage.Map.routes)
                for (int i = 0; i < r.Count - 1; i++)
                {
                    Vector2 a = r.GetPoint(i), b = r.GetPoint(i + 1), d = b - a;
                    if (d.magnitude < 0.5f || Mathf.Abs(d.y) < Mathf.Abs(d.x) * 2f) continue;
                    Vector2 mid = (a + b) * 0.5f;
                    if (Mathf.Abs(mid.x) > 9f || Mathf.Abs(mid.y) > 5f) continue;
                    foreach (float sx in new[] { 1.1f, -1.1f })
                    {
                        Vector2 p = mid + new Vector2(sx, 0f);
                        Vector2 c = stage.Map.ClosestPathPoint(p, out _);
                        if ((c - mid).magnitude > 0.35f) continue;
                        if (!list.Any(q => (q - p).sqrMagnitude < 1f)) list.Add(p);
                        break;
                    }
                }
            return list;
        }

        // 한 곳을 1배속으로 확대해 연속 촬영 (HUD 없이 640x400, 화면 높이 size*2칸)
        IEnumerator ZoomBurst(string shot, string tag, Vector2 center, int count, float interval, float size = 1.1f)
        {
            burstRunning = true;
            float before = GameSpeed.Speed;
            GameSpeed.SetSpeed(1f);
            for (int i = 0; i < count; i++)
            {
                Capture(shot.Replace(".png", "_" + tag + "_" + i.ToString("00") + ".png"), null, 640, 400, center, size);
                yield return new WaitForSeconds(interval);
            }
            GameSpeed.SetSpeed(before);
            burstRunning = false;
        }

        static string F(Vector2 v) => "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + ")";

        // ---------- sizes: 새 화풍 크기 비교 ----------
        const string NewShieldmanPath = "Assets/_Project/Art/Test/Shieldman_NewStyle.png";

        IEnumerator SizeCompare(StageManager stage)
        {
            string shot = SessionState.GetString(ShotKey, "");
            if (shot == "") shot = System.IO.Path.GetFullPath("Temp/sizes.png");
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(NewShieldmanPath);
            var humanPrefab = AssetDatabase.LoadAssetAtPath<HumanUnit>("Assets/_Project/Prefabs/Human.prefab");
            if (sprite == null) { Log("done sizes: no sprite at " + NewShieldmanPath); yield break; }

            // 실제 타워 3개: 궁수(U자 안쪽), 골렘 제단(아래 길 위쪽), 슬라임 둥지(아래 길 바깥)
            BuildNear(stage, "skeleton_archer", new Vector2(-4.84f, 0.47f));
            BuildNear(stage, "golem_altar", new Vector2(0.94f, -0.86f));
            BuildNear(stage, "slime_nest", new Vector2(5.63f, -3.13f));
            yield return new WaitForSeconds(4f);   // 골렘이 길 위 자리에 나타날 때까지 (게임 시간)

            PathRoute route = stage.Map.routes[0];
            GolemUnit golem = GolemUnit.Active.FirstOrDefault(g => g != null && g.IsAlive);
            float s0 = golem ? Along(route, golem.transform.position) : RouteLength(route) * 0.6f;
            Vector2 gp = golem ? (Vector2)golem.transform.position : PointAt(route, s0, out _);
            PointAt(route, s0, out Vector2 dir);
            Vector2 side = new Vector2(-dir.y, dir.x);
            SpriteRenderer look = humanPrefab ? humanPrefab.body : null;

            var placed = new List<Transform>
            {
                // 골렘 앞에서 막힌 3명
                PlaceStatic(sprite, look, gp - dir * 0.62f + side * 0.22f, dir.x < 0f),
                PlaceStatic(sprite, look, gp - dir * 0.70f - side * 0.24f, dir.x < 0f),
                PlaceStatic(sprite, look, gp - dir * 1.15f + side * 0.02f, dir.x < 0f),
            };
            // 뒤따르는 행렬 5명 (0.75칸 간격, 길 안에서 좌우로 조금씩)
            float[] lane = { 0.18f, -0.2f, 0.05f, -0.12f, 0.22f };
            for (int i = 0; i < lane.Length; i++) placed.Add(PlaceOnRoute(sprite, look, route, s0 - 1.9f - i * 0.75f, lane[i]));
            // 위쪽 길을 내려오는 2명 (왼쪽 아래로 걸으니 왼쪽을 본다)
            placed.Add(PlaceOnRoute(sprite, look, route, 2.4f, 0.15f));
            placed.Add(PlaceOnRoute(sprite, look, route, 3.2f, -0.15f));

            foreach (float scale in new[] { 1f, 0.85f })
            {
                foreach (Transform t in placed) t.localScale = Vector3.one * scale;
                yield return null;
                Capture(shot.Replace(".png", "_" + Mathf.RoundToInt(scale * 100) + ".png"), null, 1920, 1080);
            }
            Log("done sizes golem=" + (golem != null) + " placed=" + placed.Count);
        }

        static void BuildNear(StageManager stage, string towerId, Vector2 near)
        {
            TowerData data = stage.Stage.towers.FirstOrDefault(t => t != null && t.prefab != null && t.id == towerId);
            BuildSlot slot = stage.Map.slots.Where(s => s != null && s.IsEmpty)
                .OrderBy(s => ((Vector2)s.transform.position - near).sqrMagnitude).FirstOrDefault();
            if (data == null || slot == null) { Log("sizes: cannot build " + towerId); return; }
            if (!stage.TryBuild(slot, data)) Log("sizes: build failed " + towerId + " gold=" + stage.Gold);
        }

        static Transform PlaceOnRoute(Sprite sprite, SpriteRenderer look, PathRoute route, float s, float laneOffset)
        {
            Vector2 p = PointAt(route, s, out Vector2 dir);
            return PlaceStatic(sprite, look, p + new Vector2(-dir.y, dir.x) * laneOffset, dir.x < 0f);
        }

        // 인간 몸과 같은 정렬(발 기준 y 정렬) + 같은 그림자
        static Transform PlaceStatic(Sprite sprite, SpriteRenderer look, Vector2 pos, bool faceLeft)
        {
            var root = new GameObject("SizeTest_Shieldman").transform;
            root.position = pos;
            var body = new GameObject("Body").AddComponent<SpriteRenderer>();
            body.transform.SetParent(root, false);
            body.sprite = sprite;
            body.flipX = faceLeft;
            if (look)
            {
                body.sortingLayerID = look.sortingLayerID;
                body.sortingOrder = look.sortingOrder;
                body.sharedMaterial = look.sharedMaterial;
            }
            FxSprites.AddShadow(root, new Vector2(0.48f, 0.17f), 0.32f);
            return root;
        }

        static float RouteLength(PathRoute r)
        {
            float length = 0f;
            for (int i = 0; i < r.Count - 1; i++) length += Vector2.Distance(r.GetPoint(i), r.GetPoint(i + 1));
            return length;
        }

        // 길 위에서 p와 가장 가까운 곳이 출발점에서 몇 칸인지
        static float Along(PathRoute r, Vector2 p)
        {
            float best = float.MaxValue, at = 0f, walked = 0f;
            for (int i = 0; i < r.Count - 1; i++)
            {
                Vector2 a = r.GetPoint(i), ab = (Vector2)r.GetPoint(i + 1) - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) { best = d; at = walked + ab.magnitude * t; }
                walked += ab.magnitude;
            }
            return at;
        }

        // 출발점에서 s칸 간 곳과 그곳의 진행 방향
        static Vector2 PointAt(PathRoute r, float s, out Vector2 dir)
        {
            s = Mathf.Max(0f, s);
            for (int i = 0; i < r.Count - 1; i++)
            {
                Vector2 a = r.GetPoint(i), b = r.GetPoint(i + 1);
                float length = Vector2.Distance(a, b);
                if (s <= length || i == r.Count - 2)
                {
                    dir = (b - a).normalized;
                    return a + (b - a) * Mathf.Clamp01(length > 0f ? s / length : 0f);
                }
                s -= length;
            }
            dir = Vector2.right;
            return r.Count > 0 ? (Vector2)r.GetPoint(r.Count - 1) : Vector2.zero;
        }

        // 슬롯마다 사거리 안에 들어오는 길의 길이를 재서, 많이 덮는 슬롯부터 짓는다
        //   archers: 해골 궁수만 / mixed: 골렘 제단·슬라임 둥지·해골 궁수를 섞어서
        void PrepareBuildOrder()
        {
            StageManager stage = StageManager.Instance;
            archer = stage.Stage.towers.FirstOrDefault(t => t != null && t.prefab != null && t.id == "skeleton_archer");
            if (archer == null) { Log("no buildable tower"); return; }
            buildPlan = new List<TowerData> { archer };
            if (mode == "mixed")
            {
                TowerData slime = stage.Stage.towers.FirstOrDefault(t => t != null && t.prefab != null && t.id == "slime_nest");
                TowerData golem = stage.Stage.towers.FirstOrDefault(t => t != null && t.prefab != null && t.id == "golem_altar");
                if (slime == null || golem == null) Log("summon towers are still locked");
                else buildPlan = new List<TowerData> { golem, archer, slime, archer, golem, slime, archer, archer, slime, archer };
            }
            // mages: 마법사 탑을 궁수와 번갈아 (12/14 새 마법사 그림이 쏘는 모습 확인)
            if (mode == "mages")
            {
                TowerData mage = LoadTower("mage");   // 1스테이지 덱에 없어서 덱에 넣는다
                if (mage == null) Log("mage tower is missing");
                else
                {
                    stage.DevSetDeck(new List<TowerData>(stage.Towers) { mage });
                    buildPlan = new List<TowerData> { mage, archer, mage, archer, mage, archer, mage, archer, mage, archer };
                }
            }

            var samples = new List<Vector2>();
            foreach (PathRoute route in stage.Map.routes)
                for (int i = 0; i < route.Count - 1; i++)
                {
                    Vector2 a = route.GetPoint(i), b = route.GetPoint(i + 1);
                    int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.5f);
                    for (int k = 0; k < n; k++) samples.Add(Vector2.Lerp(a, b, k / (float)n));
                }
            float r2 = archer.range * archer.range;
            buildOrder = stage.Map.slots
                .OrderByDescending(s => samples.Count(p => (p - (Vector2)s.transform.position).sqrMagnitude <= r2))
                .ToList();
        }

        void BuildWhatWeCan(StageManager stage)
        {
            if (buildPlan.Count == 0) return;
            foreach (BuildSlot slot in buildOrder)
            {
                if (!slot.IsEmpty) continue;
                TowerData next = buildPlan[builtCount % buildPlan.Count];
                if (stage.Gold < next.buildCost) return;
                if (stage.TryBuild(slot, next))
                {
                    builtCount++;
                    Log("built " + next.id + " at " + slot.name + " wave=" + stage.WaveIndex);
                }
            }
        }

        // 마법사 탑: 쏘는 순간 한 장 (확대: 탑 주변), 쏜 횟수는 끝날 때 로그에
        bool mageShotTaken;
        void WatchMages(StageManager stage, string shot)
        {
            if (shot == "" || mageShotTaken) return;
            foreach (MageTower m in FindObjectsByType<MageTower>(FindObjectsSortMode.None))
            {
                if (!m.Casting || m.caster == null) continue;
                mageShotTaken = true;
                Log("mage cast shot at " + m.transform.position + " faceLeft=" + m.caster.flipX);
                Capture(shot.Replace(".png", "_cast.png"));
                Capture(shot.Replace(".png", "_cast_zoom.png"), null, 960, 600, (Vector2)m.transform.position + new Vector2(0f, 0.3f), 1.6f);
                return;
            }
        }

        // 소환 타워가 실제로 일하는지 숫자로 남긴다 (막은 인간 수, 둔화된 인간 수, 골렘 쓰러짐, 슬라임 수)
        void WatchSummons(StageManager stage, string shot)
        {
            foreach (GolemUnit g in GolemUnit.Active)
            {
                maxBlocked = Mathf.Max(maxBlocked, g.BlockedCount);
                if (!g.IsAlive && deadGolems.Add(g.GetInstanceID())) golemDeaths++;
                if (shot != "" && !blockShotTaken && g.BlockedCount >= 2)
                {
                    blockShotTaken = true;
                    Capture(shot.Replace(".png", "_block.png"));
                }
            }
            foreach (SlimeUnit s in FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None)) slimesSeen.Add(s.GetInstanceID());
            if (shot != "" && !leapShotTaken && FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None).Any(sl => sl.IsLeaping))
            {
                leapShotTaken = true;
                Capture(shot.Replace(".png", "_leap.png"));
            }
            if (shot != "" && !rangedShotTaken && stage.Humans.Any(h => h != null && h.ShootingGolem))
            {
                rangedShotTaken = true;
                Capture(shot.Replace(".png", "_ranged.png"));
            }
            if (shot != "" && !beamShotTaken && GameObject.Find("SummonBeam") != null)
            {
                beamShotTaken = true;
                Capture(shot.Replace(".png", "_beam.png"));
            }
            int slowed = stage.Humans.Count(h => h != null && h.IsAlive && h.SlowPercent > 0f);
            maxSlowed = Mathf.Max(maxSlowed, slowed);
            if (shot != "" && !slimeShotTaken && slowed >= 2)
            {
                slimeShotTaken = true;
                Capture(shot.Replace(".png", "_slime.png"));
            }
        }

        void Update()
        {
            StageManager stage = StageManager.Instance;
            if (stage == null || mode == "sizes" || mode == "golemlab" || mode == "status" || mode == "lobby" || mode == "evolve" || mode == "equip" || mode == "sell" || mode == "artref" || mode == "artref_empty" || mode == "summons" || LabModes.Contains(mode)) return;

            if (stage.State != lastState || stage.WaveIndex != lastWave)
            {
                Log("state=" + stage.State + " wave=" + stage.WaveIndex + "/" + stage.WaveCount
                    + " castle=" + stage.CastleHp + " gold=" + stage.Gold + " t=" + Time.time.ToString("F1")
                    + " golems=" + GolemUnit.Active.Count(g => g != null && g.IsAlive) + " slimes=" + FindObjectsByType<SlimeUnit>(FindObjectsSortMode.None).Count(sl => !sl.Gone));
                lastState = stage.State;
                lastWave = stage.WaveIndex;
            }

            if (stage.IsOver)
            {
                Log("done result=" + stage.State + " wave=" + stage.WaveIndex + "/" + stage.WaveCount + " castle=" + stage.CastleHp
                    + " gold=" + stage.Gold + " gameSec=" + Time.time.ToString("F0") + " realSec=" + (Time.realtimeSinceStartup - startRealTime).ToString("F1"));
                Log("summons maxBlocked=" + maxBlocked + " maxSlowed=" + maxSlowed + " golemDeaths=" + golemDeaths + " slimes=" + slimesSeen.Count
                    + " kills=" + stage.Kills + " leaks=" + stage.Leaks);
                Log("slime blasts=" + slimeBlasts + " misses=" + slimeMisses + " hits=" + slimeHits
                    + " hitRate=" + (slimeBlasts > 0 ? (1f - slimeMisses / (float)slimeBlasts).ToString("P0") : "-"));
                Log("waveEnd checks=" + waveEndChecks + " fails=" + waveEndFails);
                enabled = false;
                return;
            }

            // 화면 확인용 사진: 광고 화면, 부활 창, 상점 (-playtestShot 이 있을 때 한 번씩)
            string shotPath = SessionState.GetString(ShotKey, "");
            if (shotPath != "")
            {
                if (!adShotTaken && GameSpeed.Held && stage.State == StageState.Prep)
                {
                    adShotTaken = true;
                    Capture(shotPath.Replace(".png", "_ad.png"));
                }
                if (!reviveShotTaken && stage.State == StageState.ReviveOffer)
                {
                    reviveShotTaken = true;
                    Capture(shotPath.Replace(".png", "_revive.png"));
                }
                if (!shopShotTaken && stage.State == StageState.Wave && !GameSpeed.Held)
                {
                    shopShotTaken = true;
                    Capture(shotPath.Replace(".png", "_shop.png"), () => ShopOverlay.Open());
                    ShopOverlay.CloseIfOpen();
                }
                int alive = stage.Humans.Count(h => h != null && h.IsAlive);
                if (stage.State == StageState.Wave && !GameSpeed.Held && alive >= 7
                    && ((battleShots == 0 && stage.WaveIndex >= 2) || (battleShots == 1 && stage.WaveIndex >= 5)))
                {
                    battleShots++;
                    Log("battle shot " + battleShots + " wave=" + stage.WaveIndex + " humans=" + alive);
                    Capture(shotPath.Replace(".png", "_battle" + battleShots + ".png"), null, 1920, 1080);
                }
                // 방패병이 쓰러지며 방패를 떨어뜨린 장면 (떨어지고 0.3초쯤 뒤)
                if (!lootShotTaken && stage.State == StageState.Wave && !GameSpeed.Held)
                {
                    LootDrop drop = FindFirstObjectByType<LootDrop>();
                    if (drop != null && lootSeenAt < 0f) lootSeenAt = Time.time;
                    if (drop != null && lootSeenAt >= 0f && Time.time - lootSeenAt > 0.3f)
                    {
                        lootShotTaken = true;
                        Log("loot shot wave=" + stage.WaveIndex);
                        Capture(shotPath.Replace(".png", "_loot.png"), null, 1920, 1080);
                    }
                }
                // 골렘이 인간을 막고 싸우는 장면 (웨이브 3 이상, 막힌 인간 2명 이상)
                int blocked = stage.Humans.Count(h => h != null && h.IsAlive && h.Blocker != null);
                if (!fightShotTaken && stage.State == StageState.Wave && !GameSpeed.Held && stage.WaveIndex >= 3 && blocked >= 2 && alive >= 5)
                {
                    fightShotTaken = true;
                    Log("fight shot wave=" + stage.WaveIndex + " humans=" + alive + " blocked=" + blocked);
                    Capture(shotPath.Replace(".png", "_fight.png"), null, 1920, 1080);
                }
            }

            // 광고가 떠 있는 동안은 기다린다
            if (GameSpeed.Held && stage.State != StageState.ReviveOffer) return;

            // 성 체력 0 → 보상형 광고로 부활 (광고가 없으면 잠시 기다렸다가 포기)
            if (stage.State == StageState.ReviveOffer)
            {
                if (reviveRequested) return;
                if (reviveWaitStart < 0f) reviveWaitStart = Time.realtimeSinceStartup;
                if (AdService.IsRewardedReady)
                {
                    reviveRequested = true;
                    Log("revive offer → watch ad");
                    AdService.ShowRewarded("revive", earned =>
                    {
                        Log("revive ad earned=" + earned);
                        if (earned) stage.Revive("ad"); else stage.GiveUp();
                    });
                }
                else if (Time.realtimeSinceStartup - reviveWaitStart > 8f)
                {
                    reviveRequested = true;
                    Log("revive offer → no ad, give up");
                    stage.GiveUp();
                }
                return;
            }

            // idle 모드: 시작 전 준비 시간에 "광고 보고 골드 +100"
            if (mode == "idle" && !goldAdDone && stage.State == StageState.Prep && stage.WaveIndex == 0)
            {
                if (AdService.IsRewardedReady)
                {
                    goldAdDone = true;
                    AdService.ShowRewarded("gold", earned =>
                    {
                        Log("gold ad earned=" + earned);
                        if (earned) stage.GrantAdGold();
                    });
                    return;
                }
                if (Time.realtimeSinceStartup - startRealTime < 6f) return;
                goldAdDone = true;
            }

            string shot = SessionState.GetString(ShotKey, "");

            // 시작 전에 건설 메뉴가 열린 장면 한 장 (슬롯 3 선택 + 첫 버튼에 마우스를 올린 상태)
            if (shot != "" && !menuShotTaken && stage.WaveIndex == 0)
            {
                menuShotTaken = true;
                var input = FindFirstObjectByType<WorldClickInput>();
                var menu = FindFirstObjectByType<BuildMenuView>();
                Capture(shot.Replace(".png", "_menu.png"), () =>
                {
                    input.Select(stage.Map.slots[2]);
                    if (menu && menu.options.Length > 0) menu.options[0].OnPointerEnter(null);
                    Canvas.ForceUpdateCanvases();
                });
                input.Select(null);
            }

            if (mode == "archers" || mode == "mixed" || mode == "mages") BuildWhatWeCan(stage);
            WatchMages(stage, shot);
            WatchSummons(stage, shot);

            // 세로 길을 걷는 앞모습·뒷모습이 화면 안에 들어왔을 때 병종마다 한 장씩 (방향 전환 확인용, 위치는 로그에)
            if (shot != "" && dirShots.Count < NewStyleIds.Length * 2)
            {
                foreach (HumanUnit h in stage.Humans)
                {
                    if (h == null || !h.IsAlive || h.Blocker != null || Mathf.Abs(h.transform.position.y) > 4.6f) continue;
                    bool up = h.Facing == HumanUnit.WalkFacing.Up && h.Data.walkUp != null;
                    bool down = h.Facing == HumanUnit.WalkFacing.Down && h.Data.walkDown != null;
                    if (!up && !down) continue;
                    string kind = h.Data.id + "_" + (up ? "up" : "down");
                    if (!dirShots.Add(kind)) continue;
                    Vector3 p = h.transform.position;
                    Log("dirshot " + kind + " pos=(" + p.x.ToString("F2") + "," + p.y.ToString("F2") + ") clip=" + h.anim.Current.name + " flip=" + h.body.flipX);
                    Capture(shot.Replace(".png", "_" + kind + ".png"), null, 1920, 1080);
                    break;
                }
            }

            // 새 화풍 병종이 아래 길을 걷는 동안 1배속으로 연속 10장, 병종마다 한 번 (발이 미끄러지는지 확인용)
            if (shot != "" && !burstRunning && walkBursts.Count < NewStyleIds.Length)
            {
                HumanUnit walker = stage.Humans.FirstOrDefault(h => h != null && h.IsAlive && NewStyleIds.Contains(h.Data.id)
                    && !walkBursts.Contains(h.Data.id) && h.Blocker == null && !h.ShootingGolem && h.Progress > 12.5f && h.Progress < 16f);
                if (walker != null)
                {
                    walkBursts.Add(walker.Data.id);
                    StartCoroutine(WalkBurst(walker, shot));
                }
            }

            // 새 화풍 근접병이 골렘을 때리기 시작할 때 1배속으로 연속 사진, 병종마다 한 번 (공격 동작·기준점 확인용)
            if (shot != "" && !burstRunning && attackBursts.Count < NewStyleIds.Length)
            {
                HumanUnit fighter = stage.Humans.FirstOrDefault(h => h != null && h.IsAlive && NewStyleIds.Contains(h.Data.id)
                    && !attackBursts.Contains(h.Data.id) && h.Blocker != null && h.anim.Current == h.Data.attack && h.anim.FrameIndex <= 1);
                if (fighter != null)
                {
                    attackBursts.Add(fighter.Data.id);
                    StartCoroutine(Burst(fighter, shot, "atk", 12, 1f / 16f));
                }
            }
            if (stage.State == StageState.Prep) stage.StartNextWave();

            // 웨이브 2에서 적이 여럿 걷고 있을 때 한 장 찍기 (-playtestShot <png 경로>)
            if (shot != "" && !waveShotTaken && stage.State == StageState.Wave && stage.WaveIndex == 2
                && stage.Humans.Count >= 5 && stage.Humans.Any(h => h.Progress > 12f))
            {
                waveShotTaken = true;
                Capture(shot);
            }

            // 화살이 여러 발 날아가는 순간 한 장 (궁수 애니메이션·화살 그림 확인용)
            if (shot != "" && !arrowShotTaken && stage.State == StageState.Wave && stage.WaveIndex >= 3
                && FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length >= 3)
            {
                arrowShotTaken = true;
                Capture(shot.Replace(".png", "_arrows.png"));
            }

            // 해골 궁수가 화살을 막 놓은 순간 망루를 가까이 (화살이 활에서 나가는지, 크기가 궁수에 맞는지). 오른쪽·왼쪽을 볼 때 한 장씩
            if (shot != "" && arrowCloseShots < 2 && stage.State == StageState.Wave)
            {
                foreach (TowerArcher a in FindObjectsByType<TowerArcher>(FindObjectsSortMode.None))
                {
                    if ((arrowCloseShots == 0) == a.FacingLeft) continue;   // 첫 장은 오른쪽, 둘째 장은 왼쪽을 보는 궁수
                    // 이 궁수가 이번 프레임에 막 놓은 화살 = 화살촉이 이 궁수의 활 손잡이에서 nockLead만큼 나가 있는 것
                    Vector2 grip = a.BowGrip;
                    Projectile fresh = FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                        .FirstOrDefault(p => Vector2.Distance(p.transform.position, grip) < a.nockLead + 0.01f);
                    if (fresh == null) continue;
                    arrowCloseShots++;
                    Log("arrow close shot " + arrowCloseShots + " facingLeft=" + a.FacingLeft + " arrowPos=" + ((Vector2)fresh.transform.position).ToString("0.000")
                        + " archerPos=" + ((Vector2)a.transform.position).ToString("0.000") + " scale=" + fresh.transform.lossyScale.x.ToString("0.000"));
                    Capture(shot.Replace(".png", "_arrowclose" + arrowCloseShots + ".png"), null, 1280, 720, (Vector2)a.transform.position + Vector2.up * 0.2f, 0.45f);
                    break;
                }
            }

            if (defend && stage.State == StageState.Wave && Time.time >= nextHit)
            {
                nextHit = Time.time + 0.25f;
                HumanUnit front = null;
                foreach (HumanUnit h in stage.Humans)
                    if (h.IsAlive && (front == null || h.Progress > front.Progress)) front = h;
                if (front) front.TakeDamage(12);
            }
        }

        IEnumerator WalkBurst(HumanUnit h, string shot) => Burst(h, shot, "walk", 10, 1f / 30f);

        // 한 유닛을 1배속으로 연속 촬영 (사진 이름 shot_{kind}_{id}{i}.png, 위치·프레임은 로그에)
        IEnumerator Burst(HumanUnit h, string shot, string kind, int count, float interval)
        {
            burstRunning = true;
            string id = h.Data.id;
            float before = GameSpeed.Speed;
            GameSpeed.SetSpeed(1f);
            for (int i = 0; i < count && h != null && h.IsAlive; i++)
            {
                Vector3 p = h.transform.position;
                Log(kind + " " + id + " " + i + " pos=(" + p.x.ToString("F3") + "," + p.y.ToString("F3") + ") clip=" + h.anim.Current.name
                    + " frame=" + h.anim.FrameIndex + " fps=" + h.anim.Current.fps.ToString("F1") + " flip=" + h.body.flipX);
                Capture(shot.Replace(".png", "_" + kind + "_" + id + i + ".png"), null, 1920, 1080);
                yield return new WaitForSeconds(interval);
            }
            GameSpeed.SetSpeed(before);
            burstRunning = false;
        }

        static void Log(string message) => Debug.Log("[Playtest] " + message);

        // 12/15: 사진 찍을 때마다 칸을 넘친 글자를 찾아 로그로 남긴다 (Jua에 "…"가 없어 넘치면 말없이 잘린다)
        static readonly HashSet<string> overflowSeen = new HashSet<string>();

        static void ReportOverflow(string shotPath)
        {
            foreach (TMPro.TMP_Text t in FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
                t.ForceMeshUpdate();
                bool cut = t.isTextOverflowing || (t.textInfo != null && t.firstOverflowCharacterIndex >= 0);
                if (!cut) continue;
                string where = t.name;
                for (Transform p = t.transform.parent; p != null && p.parent != null; p = p.parent) where = p.name + "/" + where;
                if (!overflowSeen.Add(where)) continue;
                string text = t.GetParsedText().Replace("\n", " ");
                Debug.Log("[Playtest] text overflow " + System.IO.Path.GetFileName(shotPath) + " " + where + " size=" + t.fontSize.ToString("0.#")
                          + " '" + (text.Length > 60 ? text.Substring(text.Length - 60) : text) + "'");
            }
        }

        // 배치 모드에는 화면이 없으므로 카메라를 1280x720(기본) 텍스처에 그려 PNG로 저장한다(HUD 포함).
        //   center를 주면 HUD 없이 그 지점을 orthoSize(화면 높이의 절반, 칸) 크기로 확대해서 찍는다.
        static void Capture(string path, System.Action beforeRender = null, int width = 1280, int height = 720, Vector2? center = null, float orthoSize = 5.625f)
        {
            Camera cam = Camera.main;
            bool hud = center == null;
            var canvases = hud ? new List<Canvas>(FindObjectsByType<Canvas>(FindObjectsSortMode.None)) : new List<Canvas>();
            foreach (Canvas c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            var rt = new RenderTexture(width, height, 24);
            float size = cam.orthographicSize;
            Vector3 camHome = cam.transform.position;
            if (center != null) cam.transform.position = new Vector3(center.Value.x, center.Value.y, camHome.z);
            cam.orthographicSize = orthoSize;   // 배치 모드 화면 비율과 무관하게 실제 16:9 구도로
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            beforeRender?.Invoke();
            if (hud) ReportOverflow(path);
            // beforeRender에서 새로 생긴 화면(상점 등)도 사진에 들어가게, 가까울수록 위에 그려지도록 정렬 순서대로 거리 배치
            // 12/15: 카메라 화면 모드에서는 화면(UI)도 스프라이트와 정렬 순서로 겨룬다 → 실제 게임(맨 위 오버레이)처럼 보이게 잠깐 +1000
            var orders = new Dictionary<Canvas, int>();
            foreach (Canvas c in hud ? FindObjectsByType<Canvas>(FindObjectsSortMode.None) : new Canvas[0])
            {
                if (!canvases.Contains(c)) canvases.Add(c);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f - Mathf.Clamp(c.sortingOrder, 0, 1000) * 0.0005f;
                if (c.isRootCanvas) { orders[c] = c.sortingOrder; c.sortingOrder += 1000; }
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.orthographicSize = size;
            cam.transform.position = camHome;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            foreach (Canvas c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            foreach (var kv in orders) if (kv.Key != null) kv.Key.sortingOrder = kv.Value;
            Destroy(tex);
            Destroy(rt);
            Log("shot saved " + path);
        }
    }
}
#endif
