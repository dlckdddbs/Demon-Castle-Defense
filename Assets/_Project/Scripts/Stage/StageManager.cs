using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
#endif

namespace DemonCastle
{
    // ReviveOffer: 성 체력이 0이 된 순간. 부활(광고/마석)하거나 포기할 때까지 게임이 멈춘다.
    public enum StageState { Prep, Wave, ReviveOffer, Victory, Defeat }

    // 한 판의 흐름: 준비 → 웨이브 → (반복) → 결과 (기획서 2장, 13.2 StageManager)
    public class StageManager : MonoBehaviour
    {
        public static StageManager Instance { get; private set; }

        public StageData defaultStage;   // Game 씬을 바로 재생했을 때 쓸 스테이지
        public Transform mapRoot;
        public HumanUnit humanPrefab;
        public FloatingText floatingTextPrefab;
        public Color goldPopupColor = new Color(1f, 0.82f, 0.3f);

        [Header("보상형 광고 · 마석")]
        public int reviveHp = 10;                // 부활하면 회복되는 성 체력
        public const int ReviveGemCost = 30;     // 마석으로 부활할 때 비용
        public const int GoldAdReward = 100;     // 준비 시간에 광고 보고 받는 골드

        public StageData Stage { get; private set; }
        public StageMap Map { get; private set; }
        public StageState State { get; private set; }
        public int CastleHp { get; private set; }
        public int Gold { get; private set; }
        public int WaveIndex { get; private set; }   // 지금까지 시작한 웨이브 수 (0 = 시작 전)
        public int WaveCount => Stage.waves.Count;
        public int LootCount { get { int n = 0; foreach (int c in equipment.Values) n += c; return n; } }   // 지금 가진 장비 합계 (가지고 들어온 것 + 주운 것 - 쓴 것)
        public bool IsOver => State == StageState.Victory || State == StageState.Defeat;

        // 지금 맵 위에 살아 있는 인간들 (타워 조준용)
        public IReadOnlyList<HumanUnit> Humans => humans;
        public int RemainingSpawns { get; private set; }   // 이번 웨이브에서 아직 나오지 않은 인간 수
        public int Kills { get; private set; }             // 이번 판 처치 수
        public int Leaks { get; private set; }             // 이번 판 성에 도착한 수
        public int CocoonKills { get; private set; }       // 이번 판 거미 고치 속에서 죽은 수
        public bool ReviveUsed { get; private set; }       // 부활은 판당 1회
        public bool GoldAdUsed { get; private set; }       // 골드 광고도 판당 1회

        public event Action Changed;
        // 웨이브가 끝나 소환 유닛·제물 효과를 모두 치운 직후 (소환 타워가 쿨다운을 비우는 데 쓴다)
        public event Action WaveEnded;
        // 이번 판에 지을 수 있는 타워 = 로비에서 고른 덱 (기획서 3.1). 덱 없이 Game 씬을 바로 열면 스테이지 기본 타워
        public List<TowerData> Towers { get; private set; }

        readonly List<HumanUnit> humans = new List<HumanUnit>();
        // 이번 판 장비 (장비 id → 개수). 시작할 때 계정 보유 장비를 가지고 들어온다 (EquipmentRules)
        readonly Dictionary<string, int> equipment = new Dictionary<string, int>();
        readonly Dictionary<string, int> carriedIn = new Dictionary<string, int>();
        Transform unitsRoot;
        int spawningGroups;

        void Awake()
        {
            Instance = this;
            GameSpeed.ResetAll();
            WaveScope.Reset();
            GeneralTower.Placed.Clear();

            Stage = StageSession.Current != null ? StageSession.Current : defaultStage;
            StageSession.Current = Stage;
            Towers = StageSession.Deck != null && StageSession.Deck.Count > 0 ? new List<TowerData>(StageSession.Deck) : new List<TowerData>(Stage.towers);
            Map = Instantiate(Stage.mapPrefab, mapRoot).GetComponent<StageMap>();
            unitsRoot = new GameObject("Units").transform;
            if (humanPrefab == null) Debug.LogError("[Stage] humanPrefab이 비어 있습니다. Tools > 1단계 적용 메뉴를 실행하세요.");

            foreach (ItemCount c in SaveService.Profile.warehouse)
            {
                if (string.IsNullOrEmpty(c.itemId) || c.count <= 0) continue;
                carriedIn[c.itemId] = Mathf.Min(c.count, EquipmentRules.Cap);
                equipment[c.itemId] = carriedIn[c.itemId];
            }
            CastleHp = Stage.castleHp;
            Gold = Stage.startGold + ResearchRules.StartGoldBonus(SaveService.Profile);   // 마왕의 계약: 시작 골드
            DeckChangesLeft = DeckChangesPerRun + ResearchRules.ExtraDeckChanges(SaveService.Profile);   // 마왕의 계약: 덱 바꾸기 +1
            SetupGeneral(StageSession.General);
            State = StageState.Prep;
            GameEvents.Track(GameEvents.GameStart, "stage=" + Stage.stageNumber + " general=" + (StageSession.General != null ? StageSession.General.id : "none"));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // HUD의 "침공 시작" 버튼
        public void StartNextWave()
        {
            if (State != StageState.Prep || WaveIndex >= WaveCount) return;
            WaveIndex++;
            SetState(StageState.Wave);
            StartCoroutine(RunWave(Stage.waves[WaveIndex - 1]));
        }

        // 그룹들은 동시에 출발하고(각자 startDelay 뒤), 다 나온 뒤 맵에 남은 인간이 없으면 웨이브 종료
        IEnumerator RunWave(WaveData wave)
        {
            spawningGroups = 0;
            RemainingSpawns = 0;
            foreach (SpawnGroup group in wave.groups)
            {
                if (group.human == null || group.count <= 0) continue;
                spawningGroups++;
                RemainingSpawns += group.count;
                StartCoroutine(SpawnGroupRoutine(group));
            }
            Changed?.Invoke();

            // 부활 여부를 고르는 동안에는 웨이브를 끝내지 않는다
            while (spawningGroups > 0 || humans.Count > 0 || State == StageState.ReviveOffer) yield return null;
            OnWaveFinished();
        }

        IEnumerator SpawnGroupRoutine(SpawnGroup group)
        {
            if (group.startDelay > 0f) yield return new WaitForSeconds(group.startDelay);
            for (int i = 0; i < group.count; i++)
            {
                int route = group.route >= 0 ? group.route : i % Mathf.Max(1, Map.RouteCount);
                Spawn(Stage.onlyHuman != null ? Stage.onlyHuman : group.human, route);
                if (i < group.count - 1) yield return new WaitForSeconds(group.interval);
            }
            spawningGroups--;
        }

        void Spawn(HumanData data, int route)
        {
            if (humanPrefab == null) { RemainingSpawns--; return; }
            HumanUnit unit = Instantiate(humanPrefab, unitsRoot);
            unit.name = data.id;
            unit.Init(data, Map.GetRoute(route), this);
            humans.Add(unit);
            RemainingSpawns--;
            Changed?.Invoke();
        }

        // HumanUnit이 죽거나 성에 도착하면 부른다
        public void OnHumanRemoved(HumanUnit unit, bool killed)
        {
            humans.Remove(unit);
            if (killed)
            {
                Kills++;
                // 거미 고치 속에서 죽으면 골드 2배 + 장비 확정 (기획서 v2.3 1.2)
                bool cocoon = unit.DiedInCocoon;
                int reward = unit.Data.goldReward * (cocoon ? 2 : 1);
                Gold += reward;
                Popup("+" + reward, unit.transform.position + Vector3.up * 0.3f, goldPopupColor);
                if (cocoon) CocoonKills++;
                EquipmentData item = unit.Data.dropItem;
                float chance = cocoon ? 1f : unit.Data.dropChance;
                if (item != null && (chance >= 1f || UnityEngine.Random.value < chance))
                    AddLoot(item, unit.transform.position + Vector3.up * 0.65f);
            }
            else
            {
                Leaks++;
                DamageCastle(unit.Data.castleDamage);
            }
            Changed?.Invoke();
        }

        public void Popup(string message, Vector3 position, Color color)
        {
            if (floatingTextPrefab == null) return;
            ObjectPool.Get(floatingTextPrefab, position, Quaternion.identity).Show(message, color);   // 돌려 쓴다 (ObjectPool)
        }

        // 빈 슬롯에 타워 건설. 골드가 모자라거나 판이 끝났으면 false (기획서 4.1: 전투 중에도 건설 가능)
        public bool TryBuild(BuildSlot slot, TowerData data)
        {
            if (IsOver || slot == null || !slot.IsEmpty || data == null || data.prefab == null) return false;
            if (!GeneralData.BattleEnabled && data.prefab is GeneralTower) return false;
            bool general = data == GeneralPlace;
            if (general ? !CanPlaceGeneral : !Towers.Contains(data)) return false;   // 덱에서 뺀 타워는 이 스테이지에서 지을 수 없다
            if (!TrySpendGold(data.buildCost)) return false;

            TowerBase tower = Instantiate(data.prefab, slot.transform.position, Quaternion.identity, slot.transform);
            tower.name = data.id;
            tower.Init(data, slot);
            tower.AddGoldSpent(data.buildCost);
            slot.SetTower(tower);
            Fx.Dust(slot.transform.position + Vector3.down * 0.2f, 0.6f, Fx.Dirt, 8, 0.5f);   // 12/15 짓기 먼지
            GameEvents.Track(GameEvents.TowerBuild, "tower=" + data.id + " slot=" + slot.name + " wave=" + WaveIndex);
            if (general) Buffs.RefreshSummons();
            Changed?.Invoke();
            return true;
        }

        // 이 판에 가지고 들어온 수 (결과 창 보상 요약, 12/16)
        public int GetCarriedIn(EquipmentData item) => item != null && carriedIn.TryGetValue(item.id, out int c) ? c : 0;

        public int GetEquipmentCount(EquipmentData item) =>
            item != null && equipment.TryGetValue(item.id, out int count) ? count : 0;

        // ---------- 장비 (EquipmentRules) ----------

        // 주운 장비: 종류마다 최대 15개, 가득 찼으면 골드로
        void AddLoot(EquipmentData item, Vector3 at)
        {
            int have = GetEquipmentCount(item);
            if (have >= EquipmentRules.Cap)
            {
                Gold += EquipmentRules.OverflowGold;
                LootDrop.Spawn(item, at + Vector3.down * 0.45f, false);
                Popup(item.displayName + " 가득 +" + EquipmentRules.OverflowGold + "골드", at, goldPopupColor);
                return;
            }
            equipment[item.id] = have + 1;
            Popup(item.displayName + " +1", at, item.placeholderColor);
            LootDrop.Spawn(item, at + Vector3.down * 0.45f, true);
        }

        // 쓴 만큼 계정 보유 수도 바로 줄인다 (가지고 들어온 장비로 봉인을 풀고 창을 닫아 버리는 일을 막는다)
        void SpendEquipment(EquipmentData item, int amount)
        {
            if (item == null) return;
            equipment[item.id] = Mathf.Max(0, GetEquipmentCount(item) - amount);
            PlayerProfile profile = SaveService.Profile;
            int saved = EquipmentRules.Count(profile, item.id);
            if (saved > equipment[item.id])
            {
                EquipmentRules.SetCount(profile, item.id, equipment[item.id]);
                carriedIn[item.id] = Mathf.Min(carriedIn.TryGetValue(item.id, out int c) ? c : 0, equipment[item.id]);
                SaveService.Save();
            }
        }

        bool Playing => State == StageState.Prep || State == StageState.Wave;

        public bool IsModUnlocked(TowerData data) => EquipmentRules.IsUnlocked(SaveService.Profile, data);

        // 봉인 해제 (전투 중): 장비 modUnlockCost개, 계정에 영구
        public bool CanUnlockMod(TowerData data) =>
            Playing && data != null && data.HasMod && !IsModUnlocked(data) && GetEquipmentCount(data.modEquipment) >= data.modUnlockCost;

        public bool TryUnlockMod(TowerData data)
        {
            if (!CanUnlockMod(data)) return false;
            SaveService.Profile.unlockedMods.Add(data.id);
            SpendEquipment(data.modEquipment, data.modUnlockCost);
            SaveService.Save();
            GameEvents.Track(GameEvents.ModUnlock, "tower=" + data.id + " where=battle wave=" + WaveIndex);
            Changed?.Invoke();
            return true;
        }

        // 장비 개조 (Lv3 C 갈래): 봉인이 풀린 타워에 장비 modCost개
        public bool CanEquipMod(TowerBase tower) =>
            Playing && tower != null && tower.Slot != null && tower.Slot.Tower == tower && tower.CanEvolveNow
            && tower.Data.HasMod && IsModUnlocked(tower.Data) && GetEquipmentCount(tower.Data.modEquipment) >= tower.Data.modCost;

        public bool TryEquipMod(TowerBase tower)
        {
            if (!CanEquipMod(tower)) return false;
            SpendEquipment(tower.Data.modEquipment, tower.Data.modCost);
            tower.ApplyEvolution(TowerData.BranchMod);
            Fx.LevelUp(tower.transform.position);
            GameEvents.Track(GameEvents.TowerEvolve, "tower=" + tower.Data.id + " branch=C wave=" + WaveIndex);
            Changed?.Invoke();
            return true;
        }

#if UNITY_EDITOR
        // 자동 테스트용
        public void DevSetEquipment(EquipmentData item, int count, int carried) { equipment[item.id] = count; carriedIn[item.id] = carried; Changed?.Invoke(); }
        public void DevEndStage(bool cleared) => EndStage(cleared);
        public void DevSetDeck(IList<TowerData> deck) { Towers = new List<TowerData>(deck); Changed?.Invoke(); }
        // 인간을 내보내지 않는 웨이브: DevEndWave를 부르고 맵의 인간이 다 사라질 때까지 열려 있다 (12/16 제물 테스트: 웨이브 중에만 바칠 수 있음)
        bool devHoldWave;
        public void DevStartEmptyWave()
        {
            if (State != StageState.Prep || WaveIndex >= WaveCount) return;
            WaveIndex++;
            devHoldWave = true;
            SetState(StageState.Wave);
            StartCoroutine(RunDevWave());
        }
        public void DevEndWave() => devHoldWave = false;
        IEnumerator RunDevWave()
        {
            while (devHoldWave || humans.Count > 0 || State == StageState.ReviveOffer) yield return null;
            OnWaveFinished();
        }
#if UNITY_EDITOR
        // 자동 테스트: 웨이브 없이 인간 하나를 길 위 distance 지점에 세운다 (타워가 보는 목록에도 들어간다)
        public HumanUnit DevSpawn(HumanData data, int route, float distance)
        {
            HumanUnit unit = Instantiate(humanPrefab, unitsRoot);
            unit.name = data.id;
            unit.Init(data, Map.GetRoute(route), this);
            unit.DevAdvance(distance);
            humans.Add(unit);
            return unit;
        }
#endif
        public void DevAddLoot(EquipmentData item, int count) { for (int i = 0; i < count; i++) AddLoot(item, Vector3.zero); Changed?.Invoke(); }
#endif

        public bool CanUpgrade(TowerBase tower, TowerUpgradePath path)
        {
            if (State != StageState.Prep && State != StageState.Wave) return false;
            if (tower == null || tower.Slot == null || tower.Slot.Tower != tower) return false;
            TowerData data = tower.Data;
            if (data.GetUpgrade(path, tower.Level) == null) return false;

            return path == TowerUpgradePath.Gold
                ? Gold >= data.GetGoldUpgradeCost(tower.Level)
                : GetEquipmentCount(data.upgradeEquipment) >= data.EquipmentUpgradeCost;
        }

        public bool TryUpgrade(TowerBase tower, TowerUpgradePath path)
        {
            if (!CanUpgrade(tower, path)) return false;
            TowerData data = tower.Data;
            int level = tower.Level;
            if (path == TowerUpgradePath.Gold) { Gold -= data.GetGoldUpgradeCost(level); tower.AddGoldSpent(data.GetGoldUpgradeCost(level)); }
            else SpendEquipment(data.upgradeEquipment, data.EquipmentUpgradeCost);

            tower.ApplyUpgrade(data.GetUpgrade(path, level));
            Fx.LevelUp(tower.transform.position);   // 12/15 강화 빛
            Changed?.Invoke();
            return true;
        }

        // Lv3 진화 (기획서 5.2): 둘 중 하나, 값은 그 레벨의 골드 강화 값
        public bool CanEvolve(TowerBase tower)
        {
            if (State != StageState.Prep && State != StageState.Wave) return false;
            if (tower == null || tower.Slot == null || tower.Slot.Tower != tower || !tower.CanEvolveNow || !tower.Data.HasEvolutions) return false;
            return Gold >= tower.Data.GetGoldUpgradeCost(tower.Level);
        }

        // ---------- 타워 판매 (쓴 골드의 60%, 장비는 돌려주지 않음) ----------
        public const float SellRate = 0.6f;

        public int SellValue(TowerBase tower) => tower == null ? 0 : Mathf.RoundToInt(tower.GoldSpent * SellRate);

        public bool CanSell(TowerBase tower) =>
            !IsOver && State != StageState.ReviveOffer && tower != null && tower.Slot != null && tower.Slot.Tower == tower
            && (!(tower is GeneralTower) || State == StageState.Prep);   // 간부는 준비 시간에만 거둔다 (옮기기)

        public bool TrySell(TowerBase tower)
        {
            if (!CanSell(tower)) return false;
            int refund = SellValue(tower);
            BuildSlot slot = tower.Slot;
            Gold += refund;
            slot.SetTower(null);
            Fx.Dust(slot.transform.position + Vector3.down * 0.2f, 0.7f, Fx.Dirt, 9, 0.55f);   // 12/15 팔기: 먼지 + 돌 조각
            Fx.Debris(slot.transform.position + Vector3.up * 0.2f, Fx.StoneChip, Fx.Dirt, 4, 1.2f);
            if (refund > 0) Popup("+" + refund, slot.transform.position + Vector3.up * 0.5f, goldPopupColor);
            GameEvents.Track(GameEvents.TowerSell, "tower=" + tower.Data.id + " level=" + tower.Level + " refund=" + refund + " wave=" + WaveIndex);
            Destroy(tower.gameObject);   // 골렘·슬라임은 타워의 OnDestroy가 함께 치운다
            Changed?.Invoke();
            return true;
        }

        // ---------- 제물 (12/16): 웨이브 중에만. 골드는 돌려주지 않는다 ----------
        public bool CanSacrifice(TowerBase tower) => SacrificeBlocker(tower) == null;

        public string SacrificeBlocker(TowerBase tower)
        {
            if (tower == null || tower.Data == null || !tower.Data.canSacrifice || !tower.HasSacrifice) return "제물로 바칠 수 없다";
            if (IsOver || State != StageState.Wave) return "웨이브 중에만 바칠 수 있다";
            if (tower.Slot == null || tower.Slot.Tower != tower) return "제물로 바칠 수 없다";
            return tower.SacrificeBlocker();
        }

        public bool TrySacrifice(TowerBase tower)
        {
            if (!CanSacrifice(tower)) return false;
            BuildSlot slot = tower.Slot;
            bool freeNow = tower.BeginSacrifice();
            if (freeNow) slot.SetTower(null);
            GameEvents.Track(GameEvents.TowerSacrifice, "tower=" + tower.Data.id + " level=" + tower.Level + " wave=" + WaveIndex);
            Destroy(tower.gameObject);   // 일반 골렘·슬라임은 타워의 OnDestroy가 함께 치운다
            Changed?.Invoke();
            return true;
        }

        // ---------- 마왕 간부 (기획서 v2.3 8장) ----------
        // 덱 편성에서 고른 간부 1명. 준비 시간에 빈 타워 자리에 세운다 (건설 메뉴 맨 끝 칸, 골드 0).
        // 옮기기 = 준비 시간에 거두기(판매 버튼, 0골드) 뒤 다시 세우기. 웨이브 중에는 세우지도 거두지도 못한다.
        public GeneralData General { get; private set; }
        public TowerData GeneralPlace { get; private set; }   // 건설 메뉴에 보이는 간부 칸 (이번 판에만 쓰는 임시 데이터)
        public GeneralTower PlacedGeneral => GeneralTower.Placed.Count > 0 ? GeneralTower.Placed[0] : null;
        public bool CanPlaceGeneral => GeneralData.BattleEnabled && GeneralPlace != null && !IsOver && State == StageState.Prep && PlacedGeneral == null;

        // 건설 메뉴에 보일 것: 덱 타워 + (세울 수 있으면) 간부
        public List<TowerData> BuildOptions
        {
            get
            {
                var list = new List<TowerData>(Towers);
                if (CanPlaceGeneral) list.Add(GeneralPlace);
                return list;
            }
        }

        public void SetupGeneral(GeneralData general)
        {
            General = general != null && general.prefab != null ? general : null;
            GeneralPlace = null;
            if (General == null) return;
            var d = ScriptableObject.CreateInstance<TowerData>();
            d.name = "General_" + General.id;
            d.id = "general_" + General.id;
            d.displayName = General.displayName;
            d.description = General.description + "\n" + General.EffectText;
            d.role = TowerRole.Special;
            d.prefab = General.prefab;
            d.buildCost = 0;
            d.upgradeCosts = new int[0];
            d.range = General.auraRadius;
            d.icon = General.icon;
            d.placeholderColor = General.placeholderColor;
            GeneralPlace = d;
        }

        // ---------- 웨이브 사이 덱 바꾸기 (기획서 v2.2 5.2) ----------
        public const int DeckChangesPerRun = 3;
        public int DeckChangesLeft { get; private set; } = DeckChangesPerRun;
        public int DeckChangesMax => DeckChangesPerRun + ResearchRules.ExtraDeckChanges(SaveService.Profile);

        // 웨이브가 하나 이상 끝난 뒤의 준비 시간에만 (마지막 웨이브가 끝나면 판이 끝나므로 없음)
        public bool CanChangeDeck => !IsOver && State == StageState.Prep && WaveIndex >= 1 && WaveIndex < WaveCount && DeckChangesLeft > 0;

        public WaveData NextWave => WaveIndex < WaveCount ? Stage.waves[WaveIndex] : null;

        public bool TryChangeDeck(IList<TowerData> newDeck)
        {
            if (!CanChangeDeck || newDeck == null) return false;
            var list = new List<TowerData>();
            foreach (TowerData t in newDeck)
            {
                if (t == null || list.Contains(t)) continue;
                if (!DeckRules.IsPlayable(t)) return false;
                list.Add(t);
            }
            if (list.Count == 0 || list.Count > DeckRules.Size) return false;
            var removed = new List<string>();
            var added = new List<string>();
            foreach (TowerData t in Towers) if (!list.Contains(t)) removed.Add(t.id);
            foreach (TowerData t in list) if (!Towers.Contains(t)) added.Add(t.id);
            if (removed.Count == 0 && added.Count == 0) return false;   // 바뀐 게 없으면 횟수를 쓰지 않는다

            Towers = list;   // 이미 지은 타워는 그대로 둔다. 새로 짓기만 덱을 따른다
            DeckChangesLeft--;
            GameEvents.Track(GameEvents.DeckChange, "wave=" + WaveIndex + " out=" + string.Join("+", removed) + " in=" + string.Join("+", added) + " left=" + DeckChangesLeft);
            Changed?.Invoke();
            return true;
        }

        public bool TryEvolve(TowerBase tower, int branch)
        {
            if (!CanEvolve(tower) || (branch != 0 && branch != 1)) return false;
            int evolveCost = tower.Data.GetGoldUpgradeCost(tower.Level);
            Gold -= evolveCost;
            tower.AddGoldSpent(evolveCost);
            tower.ApplyEvolution(branch);
            Fx.LevelUp(tower.transform.position);
            GameEvents.Track(GameEvents.TowerEvolve, "tower=" + tower.Data.id + " branch=" + (branch == 0 ? "A" : "B") + " wave=" + WaveIndex);
            Changed?.Invoke();
            return true;
        }

        void OnWaveFinished()
        {
            if (State != StageState.Wave) return;
            // 기획서 5.1: 웨이브가 끝나면 일반·제물 소환 유닛과 임시 제물 효과를 모두 없앤다 (타워·골드·장비는 그대로).
            // 제물로 바친 타워는 되살리지 않는다. 남아 있는 소환 타워는 곧바로 새 유닛을 다시 부른다.
            WaveScope.EndAll();
            WaveEnded?.Invoke();
            if (WaveIndex >= WaveCount) EndStage(true);
            else
            {
                SetState(StageState.Prep);
                // 전면 광고: 마지막 웨이브를 앞둔 준비 시간에 한 번 (광고 제거를 샀거나 광고가 없으면 그냥 진행, AdService)
                if (WaveIndex == WaveCount - 1) AdService.ShowBeforeFinalWave(null);
            }
        }

        public void DamageCastle(int amount)
        {
            if (IsOver || State == StageState.ReviveOffer) return;
            CastleHp = Mathf.Max(0, CastleHp - amount);
            Changed?.Invoke();
            if (CastleHp > 0) return;

            if (ReviveUsed) { EndStage(false); return; }
            GameSpeed.Hold();                    // 부활 창이 떠 있는 동안 멈춤
            SetState(StageState.ReviveOffer);
        }

        // 보상형 광고(끝까지 봄) 또는 마석으로 부활
        public void Revive(string method)
        {
            if (State != StageState.ReviveOffer) return;
            ReviveUsed = true;
            CastleHp = reviveHp;
            GameSpeed.Release();
            GameEvents.Track(GameEvents.Revive, "method=" + method + " wave=" + WaveIndex);
            SetState(StageState.Wave);
        }

        public void GiveUp()
        {
            if (State != StageState.ReviveOffer) return;
            GameSpeed.Release();
            EndStage(false);
        }

        // 준비 시간의 "광고 보고 골드 +100"
        public void GrantAdGold()
        {
            if (GoldAdUsed || IsOver) return;
            GoldAdUsed = true;
            AddGold(GoldAdReward);
        }

        public void AddGold(int amount)
        {
            Gold += amount;
            Changed?.Invoke();
        }

        public bool TrySpendGold(int amount)
        {
            if (Gold < amount) return false;
            Gold -= amount;
            Changed?.Invoke();
            return true;
        }

        void EndStage(bool cleared)
        {
            if (IsOver) return;
            StopAllCoroutines();
            PlayerProfile profile = SaveService.Profile;
            if (cleared) profile.MarkCleared(Stage.stageNumber);
            StageSession.JustCleared = cleared;
            // 장비: 이기면 남은 것 전부(최대 15), 지면 이번 판에 주운 것만 사라진다
            var ids = new HashSet<string>(equipment.Keys);
            ids.UnionWith(carriedIn.Keys);
            foreach (string id in ids)
            {
                int carried = carriedIn.TryGetValue(id, out int c) ? c : 0;
                int now = equipment.TryGetValue(id, out int n) ? n : 0;
                EquipmentRules.SetCount(profile, id, EquipmentRules.KeepAfterRun(carried, now, cleared));
            }
            SaveService.Save();
            // 한 판에 한 번 (위 IsOver 검사). 수업 지표의 game_over (result, stage)
            GameEvents.Track(GameEvents.GameOver,
                "result=" + (cleared ? "clear" : "fail") + " stage=" + Stage.stageNumber + " wave=" + WaveIndex + " waves=" + WaveCount + " castle=" + CastleHp);
            SetState(cleared ? StageState.Victory : StageState.Defeat);
        }

        void SetState(StageState state)
        {
            State = state;
            Changed?.Invoke();
        }

        // 결과 창과 일시정지 창에서 공통으로 사용한다. 중도 귀환은 기존 패배 정산 규칙을 따른다.
        public void GoToLobby()
        {
            if (!IsOver) EndStage(false);
            GameSpeed.ResetAll();
            StageSession.ReturnToMap = true;
            SceneManager.LoadScene(SceneNames.Lobby);
        }
        public void Retry() => SceneManager.LoadScene(SceneNames.Game);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 개발용 단축키: K = 성 체력 -5, G = 골드 +100
        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.kKey.wasPressedThisFrame) DamageCastle(5);
            if (kb.gKey.wasPressedThisFrame) AddGold(100);
        }
#endif
    }
}
