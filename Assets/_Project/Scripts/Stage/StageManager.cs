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
        public int LootCount { get; private set; }   // 이번 판에 획득한 미사용 장비 합계
        public bool IsOver => State == StageState.Victory || State == StageState.Defeat;

        // 지금 맵 위에 살아 있는 인간들 (타워 조준용)
        public IReadOnlyList<HumanUnit> Humans => humans;
        public int RemainingSpawns { get; private set; }   // 이번 웨이브에서 아직 나오지 않은 인간 수
        public int Kills { get; private set; }             // 이번 판 처치 수
        public int Leaks { get; private set; }             // 이번 판 성에 도착한 수
        public bool ReviveUsed { get; private set; }       // 부활은 판당 1회
        public bool GoldAdUsed { get; private set; }       // 골드 광고도 판당 1회

        public event Action Changed;

        readonly List<HumanUnit> humans = new List<HumanUnit>();
        readonly Dictionary<EquipmentData, int> equipment = new Dictionary<EquipmentData, int>();
        Transform unitsRoot;
        int spawningGroups;

        void Awake()
        {
            Instance = this;
            GameSpeed.ResetAll();

            Stage = StageSession.Current != null ? StageSession.Current : defaultStage;
            StageSession.Current = Stage;
            Map = Instantiate(Stage.mapPrefab, mapRoot).GetComponent<StageMap>();
            unitsRoot = new GameObject("Units").transform;
            if (humanPrefab == null) Debug.LogError("[Stage] humanPrefab이 비어 있습니다. Tools > 1단계 적용 메뉴를 실행하세요.");

            CastleHp = Stage.castleHp;
            Gold = Stage.startGold;
            State = StageState.Prep;
            GameEvents.Track(GameEvents.StageStart, "stage=" + Stage.stageNumber);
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
                Gold += unit.Data.goldReward;
                Popup("+" + unit.Data.goldReward, unit.transform.position + Vector3.up * 0.3f, goldPopupColor);
                EquipmentData item = unit.Data.dropItem;
                float chance = unit.Data.dropChance;
                if (item != null && (chance >= 1f || UnityEngine.Random.value < chance))
                {
                    equipment[item] = GetEquipmentCount(item) + 1;
                    LootCount++;
                    Popup(item.displayName + " +1", unit.transform.position + Vector3.up * 0.65f, item.placeholderColor);
                }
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
            Instantiate(floatingTextPrefab, position, Quaternion.identity).Show(message, color);
        }

        // 빈 슬롯에 타워 건설. 골드가 모자라거나 판이 끝났으면 false (기획서 4.1: 전투 중에도 건설 가능)
        public bool TryBuild(BuildSlot slot, TowerData data)
        {
            if (IsOver || slot == null || !slot.IsEmpty || data == null || data.prefab == null) return false;
            if (!TrySpendGold(data.buildCost)) return false;

            TowerBase tower = Instantiate(data.prefab, slot.transform.position, Quaternion.identity, slot.transform);
            tower.name = data.id;
            tower.Init(data, slot);
            slot.SetTower(tower);
            GameEvents.Track(GameEvents.TowerBuild, "tower=" + data.id + " slot=" + slot.name + " wave=" + WaveIndex);
            Changed?.Invoke();
            return true;
        }

        public int GetEquipmentCount(EquipmentData item) =>
            item != null && equipment.TryGetValue(item, out int count) ? count : 0;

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
            if (path == TowerUpgradePath.Gold) Gold -= data.GetGoldUpgradeCost(level);
            else
            {
                equipment[data.upgradeEquipment] -= data.EquipmentUpgradeCost;
                LootCount -= data.EquipmentUpgradeCost;
            }

            tower.ApplyUpgrade(data.GetUpgrade(path, level));
            Changed?.Invoke();
            return true;
        }

        void OnWaveFinished()
        {
            if (State != StageState.Wave) return;
            // TODO(2~3단계): 소환 유닛과 제물 효과를 여기서 전부 정리
            if (WaveIndex >= WaveCount) EndStage(true);
            else SetState(StageState.Prep);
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
            AdService.NotifyRunEnded();
            if (cleared)
            {
                SaveService.Profile.MarkCleared(Stage.stageNumber);
                SaveService.Save();
            }
            GameEvents.Track(cleared ? GameEvents.StageClear : GameEvents.StageFail,
                "stage=" + Stage.stageNumber + " wave=" + WaveIndex + "/" + WaveCount + " castle=" + CastleHp);
            SetState(cleared ? StageState.Victory : StageState.Defeat);
        }

        void SetState(StageState state)
        {
            State = state;
            Changed?.Invoke();
        }

        // 결과 화면 버튼. 전면 광고는 판과 판 사이에서만 (11강 2.4)
        public void GoToLobby() => AdService.ShowInterstitialBetweenRuns(() => SceneManager.LoadScene(SceneNames.Lobby));
        public void Retry() => AdService.ShowInterstitialBetweenRuns(() => SceneManager.LoadScene(SceneNames.Game));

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
