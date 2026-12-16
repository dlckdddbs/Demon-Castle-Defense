#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DemonCastle
{
    // 스테이지 1~5 × 해골 궁수를 포함한 덱 3개를 일반 전투 규칙으로 플레이한다.
    //   자동 플레이: 웨이브 수에 맞춰 타워 수를 늘리고(길을 가장 많이 덮는 자리부터), 남는 골드로 가장 낮은 레벨 타워를 강화,
    //               Lv3이면 진화 A. 쓸 골드가 없으면 다음 웨이브. 성이 무너지면 부활 없이 포기.
    //   -balanceTactics 1: 전투에서 모은 장비와 제물을 사용한다. -balanceSpeed 2: 배속을 낮춰 재현한다.
    public partial class PlaytestDriver
    {
        static readonly string[][] BalanceDecks =
        {
            new[] { "skeleton_archer", "mage", "golem_altar", "slime_nest" },          // 추천형 (공격 2 + 소환 2)
            new[] { "skeleton_archer", "poison_mushroom", "golem_altar", "slime_nest" }, // 둔화와 광역 독
            new[] { "skeleton_archer", "undead_crypt", "mage", "slime_nest" },         // 하수인 중심 길막
        };
        static readonly string[] BalanceGenerals = { "demon_eye", "necromancer", "black_knight" };

        IEnumerator BalanceLab()
        {
            DontDestroyOnLoad(gameObject);
            string shot = SessionState.GetString(ShotKey, "");
            StageData[] stages = AssetDatabase.FindAssets("t:StageData", new[] { "Assets/_Project/Data/Stages" })
                .Select(g => AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null).OrderBy(s => s.stageNumber).ToArray();
            SlotReport(StageManager.Instance);
            PlayerProfile profile = SaveService.Profile;
            string savedProfile = JsonUtility.ToJson(profile);
            var results = new List<string>();
            // 골라 돌리기: -balanceOnly 1-5,3-4 (덱-스테이지), -balanceHp 3 (인간 체력 배율 덮어쓰기, 에셋은 그대로)
            string only = CommandArg("-balanceOnly");
            bool tactics = CommandArg("-balanceTactics") == "1";
            bool noGeneral = CommandArg("-balanceNoGeneral") == "1";   // 시연: 이전 클리어 없이 바로 출전
            float speed = Mathf.Clamp(ParseInt(CommandArg("-balanceSpeed"), 12), 1, 16);
            float.TryParse(CommandArg("-balanceHp"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hpOverride);
            try
            {
                profile.research.Clear();
                for (int d = 0; d < BalanceDecks.Length; d++)
                {
                    List<TowerData> deck = BalanceDecks[d].Select(LoadTower).ToList();
                    GeneralData general = LoadGeneral(BalanceGenerals[d]);
                    foreach (StageData s in stages)
                    {
                        if (only != "" && !only.Split(',').Contains((d + 1) + "-" + s.stageNumber)) continue;
                        profile.warehouse.Clear();
                        profile.unlockedMods.Clear();
                        Random.InitState(491 + s.stageNumber);
                        float keepHp = s.humanHpScale;
                        if (hpOverride > 0f) s.humanHpScale = hpOverride;
                        StageSession.Current = s;
                        StageSession.Deck = new List<TowerData>(deck);
                        StageSession.General = !noGeneral && general != null && general.unlockStage < s.stageNumber ? general : null;
                        StageManager old = StageManager.Instance;
                        SceneManager.LoadScene(SceneNames.Game);
                        for (float t = 0f; (StageManager.Instance == null || StageManager.Instance == old) && t < 10f; t += Time.unscaledDeltaTime) yield return null;
                        yield return null;
                        StageManager stage = StageManager.Instance;
                        string label = "D" + (d + 1) + " S" + s.stageNumber + (StageSession.General != null ? " +" + StageSession.General.id : "");
                        bool wantShot = shot != "" && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
                        var waveLeaks = new List<int>();
                        yield return AutoPlay(stage, deck, waveLeaks, speed, tactics, label,
                            wantShot ? shot.Replace(".png", $"_d{d + 1}s{s.stageNumber}.png") : "");
                        string line = label + " " + (stage.State == StageState.Victory ? "CLEAR" : "FAIL ")
                            + " castle=" + Mathf.Max(0, stage.CastleHp) + "/" + s.castleHp + " leaks=" + stage.Leaks
                            + " waves=" + string.Join(",", waveLeaks) + " reached=" + stage.WaveIndex + "/" + stage.WaveCount
                            + " towers=" + stage.Map.slots.Count(x => x.Tower != null && !(x.Tower is GeneralTower))
                            + " levels=" + string.Join("", stage.Map.slots.Where(x => x.Tower != null && !(x.Tower is GeneralTower)).Select(x => x.Tower.Level))
                            + $" gold={stage.Gold} loot={stage.LootCount} tactics={tactics}";
                        s.humanHpScale = keepHp;
                        Log("balance " + line);
                        results.Add(line);
                    }
                }
            }
            finally { JsonUtility.FromJsonOverwrite(savedProfile, profile); }
            Log("balance summary\n" + string.Join("\n", results));
            Log("done balance");
        }

        static string CommandArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return "";
        }

        // 길 위 0.5칸 간격 점들
        static List<Vector2> PathSamples(StageMap map)
        {
            var samples = new List<Vector2>();
            foreach (PathRoute route in map.routes)
                for (int i = 0; i < route.Count - 1; i++)
                {
                    Vector2 a = route.GetPoint(i), b = route.GetPoint(i + 1);
                    int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.5f);
                    for (int k = 0; k < n; k++) samples.Add(Vector2.Lerp(a, b, k / (float)n));
                }
            return samples;
        }

        static int Coverage(List<Vector2> samples, Vector2 at, float range) => samples.Count(p => (p - at).sqrMagnitude <= range * range);

        // 타워 자리 분석: 자리마다 길까지 거리, 사거리별로 덮는 길(0.5칸 점 수), 길의 어디쯤(앞 0 ~ 끝 1), 2.5칸 안 이웃 자리 수
        void SlotReport(StageManager stage)
        {
            List<Vector2> samples = PathSamples(stage.Map);
            PathRoute route = stage.Map.routes[0];
            float total = Along(route, route.GetPoint(route.Count - 1));
            var sb = new StringBuilder("slot report (path points=" + samples.Count + ", length=" + total.ToString("F1") + ")\n");
            sb.Append("slot   dist  r2.2 r3.0 r3.8  along  near2.5\n");
            foreach (BuildSlot s in stage.Map.slots)
            {
                Vector2 p = s.transform.position;
                int near = stage.Map.slots.Count(o => o != s && Vector2.Distance(o.transform.position, p) <= 2.5f);
                sb.Append(s.name.PadRight(7)).Append(route.DistanceTo(p).ToString("F2").PadLeft(5))
                  .Append(Coverage(samples, p, 2.2f).ToString().PadLeft(5)).Append(Coverage(samples, p, 3f).ToString().PadLeft(5)).Append(Coverage(samples, p, 3.8f).ToString().PadLeft(5))
                  .Append((Along(route, p) / total).ToString("F2").PadLeft(7)).Append(near.ToString().PadLeft(8)).Append('\n');
            }
            Log(sb.ToString());
        }

        IEnumerator AutoPlay(StageManager stage, List<TowerData> deck, List<int> waveLeaks, float speed,
            bool tactics, string label, string shotPath)
        {
            List<Vector2> samples = PathSamples(stage.Map);
            int built = 0;
            int leaksBefore = 0, peakHumans = 0, peakMinions = 0, lastSacrifice = 0;
            bool shotTaken = false;
            float think = 0f, waveStart = 0f;
            float limit = Time.time + 1500f;   // 게임 시간 25분이면 멈춘 것으로 본다
            GameSpeed.SetSpeed(speed);
            void RecordWave()
            {
                int leaks = stage.Leaks - leaksBefore;
                waveLeaks.Add(leaks);
                Log($"balance wave {label} W{stage.WaveIndex} seconds={Time.time - waveStart:F1} " +
                    $"peak={peakHumans} minions={peakMinions} leaks={leaks} castle={stage.CastleHp} gold={stage.Gold} loot={stage.LootCount}");
                leaksBefore = stage.Leaks;
                peakHumans = peakMinions = 0;
            }
            stage.WaveEnded += RecordWave;
            while (!stage.IsOver && Time.time < limit)
            {
                if (stage.State == StageState.ReviveOffer) { stage.GiveUp(); break; }
                peakHumans = Mathf.Max(peakHumans, stage.Humans.Count);
                if (shotPath != "" && !shotTaken && stage.WaveIndex >= 3 && stage.State == StageState.Wave && stage.Humans.Count >= 20)
                {
                    shotTaken = true;
                    Capture(shotPath, null, 1920, 1080);
                }
                think -= Time.deltaTime;
                if (think <= 0f)
                {
                    think = 0.25f;
                    peakMinions = Mathf.Max(peakMinions, GolemUnit.Active.Count(u => u != null && u.IsAlive && u.isMinion));
                    if (tactics && stage.State == StageState.Prep && stage.WaveIndex > 0)
                    {
                        foreach (TowerData data in deck)
                            if (stage.TryUnlockMod(data)) Log($"balance gear {label} W{stage.WaveIndex} unlock={data.id}");
                        TowerBase focus = stage.Map.slots.Select(slot => slot.Tower)
                            .Where(tower => tower != null && (stage.CanEquipMod(tower) || stage.CanEvolve(tower) || stage.CanUpgrade(tower, TowerUpgradePath.Gold)))
                            .OrderByDescending(stage.CanEquipMod)
                            .ThenByDescending(tower => stage.IsModUnlocked(tower.Data))
                            .ThenByDescending(tower => tower.Level)
                            .ThenBy(tower => tower.Data.buildCost)
                            .FirstOrDefault();
                        if (focus != null) UpgradeTower(stage, focus, true);
                    }
                    if (tactics && stage.WaveIndex >= 3 && stage.WaveIndex > lastSacrifice && TryCrowdSacrifice(stage, label))
                        lastSacrifice = stage.WaveIndex;
                    PlaceGeneral(stage, samples);
                    bool spent = true;
                    while (spent) spent = SpendOnce(stage, deck, samples, ref built, tactics);
                    if (stage.State == StageState.Prep)
                    {
                        waveStart = Time.time;
                        stage.StartNextWave();
                    }
                }
                yield return null;
            }
            stage.WaveEnded -= RecordWave;
            if (stage.WaveIndex > waveLeaks.Count) RecordWave();
            yield return null;
        }

        static bool TryCrowdSacrifice(StageManager stage, string label)
        {
            if (stage.State != StageState.Wave || stage.Humans.Count < 9) return false;
            if (stage.WaveIndex % 2 == 0)
            {
                foreach (BuildSlot slot in stage.Map.slots)
                {
                    if (!(slot.Tower is GolemAltarTower altar)) continue;
                    if (altar.Golem != null && altar.Golem.Hp > altar.Golem.MaxHp / 2) continue;
                    int targets = CountEnemiesAround(stage, altar.RallyPoint, 2.6f);
                    if (targets < 7 || !stage.TrySacrifice(altar)) continue;
                    Log($"balance sacrifice {label} W{stage.WaveIndex} golem targets={targets}");
                    return true;
                }
            }
            foreach (BuildSlot slot in stage.Map.slots)
            {
                if (!(slot.Tower is SlimeNestTower nest)) continue;
                if (!SlimeNestTower.FindCluster(nest.transform.position, nest.SacrificeRange, SlimeNestTower.GiantRadius, out Vector2 at)) continue;
                int targets = CountEnemiesAround(stage, at, SlimeNestTower.GiantRadius);
                if (targets < 7 || !stage.TrySacrifice(nest)) continue;
                Log($"balance sacrifice {label} W{stage.WaveIndex} slime targets={targets}");
                return true;
            }
            return false;
        }

        static int CountEnemiesAround(StageManager stage, Vector2 center, float radius) =>
            stage.Humans.Count(h => h != null && h.IsAlive && ((Vector2)h.transform.position - center).sqrMagnitude <= radius * radius);

        // 간부: 준비 시간에 한 번. 눈·강령술사는 이웃 자리가 가장 많은 곳, 흑기사는 길에 가장 가까운 곳
        static void PlaceGeneral(StageManager stage, List<Vector2> samples)
        {
            if (!stage.CanPlaceGeneral) return;
            var free = stage.Map.slots.Where(s => s.IsEmpty).ToList();
            if (free.Count == 0) return;
            BuildSlot best = stage.General.kind == GeneralKind.Fighter
                ? free.OrderBy(s => stage.Map.routes[0].DistanceTo(s.transform.position)).First()
                : free.OrderByDescending(s => stage.Map.slots.Count(o => o != s && Vector2.Distance(o.transform.position, s.transform.position) <= stage.General.auraRadius)).First();
            stage.TryBuild(best, stage.GeneralPlace);
        }

        // 골드를 한 번 쓴다 (지으면 true). 웨이브마다 타워 수 목표: 3 + 웨이브 (최대 자리 수)
        static bool SpendOnce(StageManager stage, List<TowerData> deck, List<Vector2> samples, ref int built, bool useEquipment = false)
        {
            int towers = stage.Map.slots.Count(s => s.Tower != null && !(s.Tower is GeneralTower));
            int target = Mathf.Min(stage.Map.slots.Length, 3 + stage.WaveIndex);
            BuildSlot free = null;
            TowerData next = deck[built % deck.Count];
            if (towers < target)
            {
                free = stage.Map.slots.Where(s => s.IsEmpty)
                    .OrderByDescending(s => Coverage(samples, s.transform.position, next.range)).FirstOrDefault();
                if (free != null)
                {
                    if (stage.Gold < next.buildCost) return false;   // 모을 때까지 기다린다
                    if (stage.TryBuild(free, next)) { built++; return true; }
                }
            }
            // 강화: 레벨이 가장 낮은 타워부터 (Lv3이면 진화 A)
            TowerBase low = stage.Map.slots.Where(s => s.Tower != null && !(s.Tower is GeneralTower)).Select(s => s.Tower)
                .Where(t => t.Level < t.Data.MaxLevel || t.CanEvolveNow).OrderBy(t => t.Level).FirstOrDefault();
            return low != null && UpgradeTower(stage, low, useEquipment);
        }

        static bool UpgradeTower(StageManager stage, TowerBase tower, bool useEquipment)
        {
            if (tower.CanEvolveNow)
            {
                if (useEquipment && stage.TryEquipMod(tower))
                {
                    Log($"balance gear S{stage.Stage.stageNumber} W{stage.WaveIndex} equip={tower.Data.id}");
                    return true;
                }
                int branch = tower is ArcherTower && stage.Stage.stageNumber >= 2 ? TowerData.BranchB : TowerData.BranchA;
                return stage.TryEvolve(tower, branch);
            }
            return stage.TryUpgrade(tower, TowerUpgradePath.Gold);
        }
    }
}
#endif
