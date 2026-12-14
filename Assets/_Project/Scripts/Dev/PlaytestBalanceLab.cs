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
    // balance (12/14): 스테이지 1~5 × 덱 3개를 간단한 자동 플레이로 끝까지 (8배속). 연구·계약 없이, 간부는 열린 것만.
    //   자동 플레이: 웨이브 수에 맞춰 타워 수를 늘리고(길을 가장 많이 덮는 자리부터), 남는 골드로 가장 낮은 레벨 타워를 강화,
    //               Lv3이면 진화 A. 쓸 골드가 없으면 다음 웨이브. 성이 무너지면 부활 없이 포기.
    //   기록: 스테이지·덱마다 클리어 여부, 남은 성 체력, 웨이브별 새어 나간 수. 처음에 타워 자리 분석표도 남긴다.
    public partial class PlaytestDriver
    {
        static readonly string[][] BalanceDecks =
        {
            new[] { "skeleton_archer", "mage", "golem_altar", "slime_nest" },          // 추천형 (공격 2 + 소환 2)
            new[] { "skull_catapult", "poison_mushroom", "undead_crypt", "spider_nest" }, // 새 타워만
            new[] { "skeleton_archer", "skull_catapult", "golem_altar", "undead_crypt" }, // 시너지 2개 (막고 부수기, 죽음의 군단)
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
            SaveService.Profile.research.Clear();
            var results = new List<string>();
            // 골라 돌리기: -balanceOnly 1-5,3-4 (덱-스테이지), -balanceHp 3 (인간 체력 배율 덮어쓰기, 에셋은 그대로)
            string only = CommandArg("-balanceOnly");
            float.TryParse(CommandArg("-balanceHp"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float hpOverride);
            for (int d = 0; d < BalanceDecks.Length; d++)
            {
                List<TowerData> deck = BalanceDecks[d].Select(LoadTower).ToList();
                GeneralData general = LoadGeneral(BalanceGenerals[d]);
                foreach (StageData s in stages)
                {
                    if (only != "" && !only.Split(',').Contains((d + 1) + "-" + s.stageNumber)) continue;
                    float keepHp = s.humanHpScale;
                    if (hpOverride > 0f) s.humanHpScale = hpOverride;
                    StageSession.Current = s;
                    StageSession.Deck = new List<TowerData>(deck);
                    StageSession.General = general != null && general.unlockStage < s.stageNumber ? general : null;
                    StageManager old = StageManager.Instance;
                    SceneManager.LoadScene(SceneNames.Game);
                    for (float t = 0f; (StageManager.Instance == null || StageManager.Instance == old) && t < 10f; t += Time.unscaledDeltaTime) yield return null;
                    yield return null;
                    StageManager stage = StageManager.Instance;
                    GameSpeed.SetSpeed(8f);
                    string label = "D" + (d + 1) + " S" + s.stageNumber + (StageSession.General != null ? " +" + StageSession.General.id : "");
                    bool wantShot = shot != "" && d == 0 && s.stageNumber == 5 && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
                    var waveLeaks = new List<int>();
                    yield return AutoPlay(stage, deck, waveLeaks, wantShot ? shot.Replace(".png", "_stage5.png") : "");
                    string line = label + " " + (stage.State == StageState.Victory ? "CLEAR" : "FAIL ")
                        + " castle=" + Mathf.Max(0, stage.CastleHp) + "/" + s.castleHp + " leaks=" + stage.Leaks
                        + " waves=" + string.Join(",", waveLeaks) + " reached=" + stage.WaveIndex + "/" + stage.WaveCount
                        + " towers=" + stage.Map.slots.Count(x => x.Tower != null && !(x.Tower is GeneralTower))
                        + " levels=" + string.Join("", stage.Map.slots.Where(x => x.Tower != null && !(x.Tower is GeneralTower)).Select(x => x.Tower.Level));
                    s.humanHpScale = keepHp;
                    line += " hp=x" + (hpOverride > 0f ? hpOverride : keepHp).ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + " gold=" + stage.Gold;
                    Log("balance " + line);
                    results.Add(line);
                }
            }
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

        IEnumerator AutoPlay(StageManager stage, List<TowerData> deck, List<int> waveLeaks, string shotPath)
        {
            List<Vector2> samples = PathSamples(stage.Map);
            int built = 0;
            int leaksBefore = 0;
            int lastWave = 0;
            bool shotTaken = false;
            float think = 0f;
            float limit = Time.time + 1500f;   // 게임 시간 25분이면 멈춘 것으로 본다
            while (!stage.IsOver && Time.time < limit)
            {
                if (stage.State == StageState.ReviveOffer) { stage.GiveUp(); break; }
                Time.timeScale = 16f;   // 그림 없이(-nographics) 돌리면 프레임이 짧아 16배속도 판정이 촘촘하다
                if (stage.WaveIndex != lastWave && stage.State == StageState.Prep)
                {
                    waveLeaks.Add(stage.Leaks - leaksBefore);
                    leaksBefore = stage.Leaks;
                    lastWave = stage.WaveIndex;
                }
                if (shotPath != "" && !shotTaken && stage.WaveIndex >= 5 && stage.State == StageState.Wave && stage.Humans.Count >= 8)
                {
                    shotTaken = true;
                    Capture(shotPath, null, 1920, 1080);
                }
                think -= Time.deltaTime;
                if (think <= 0f)
                {
                    think = 0.25f;
                    PlaceGeneral(stage, samples);
                    bool spent = true;
                    while (spent) spent = SpendOnce(stage, deck, samples, ref built);
                    if (stage.State == StageState.Prep) stage.StartNextWave();
                }
                yield return null;
            }
            if (stage.WaveIndex > lastWave || stage.IsOver) waveLeaks.Add(stage.Leaks - leaksBefore);
            yield return null;
        }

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
        static bool SpendOnce(StageManager stage, List<TowerData> deck, List<Vector2> samples, ref int built)
        {
            int towers = stage.Map.slots.Count(s => s.Tower != null && !(s.Tower is GeneralTower));
            int target = Mathf.Min(stage.Map.slots.Length, 3 + stage.WaveIndex);
            BuildSlot free = null;
            TowerData next = deck[built % deck.Count];
            if (towers < target)
            {
                float r = next.role == TowerRole.Attack || next.role == TowerRole.Special ? next.range : 2.5f;
                free = stage.Map.slots.Where(s => s.IsEmpty).OrderByDescending(s => Coverage(samples, s.transform.position, r)).FirstOrDefault();
                if (free != null)
                {
                    if (stage.Gold < next.buildCost) return false;   // 모을 때까지 기다린다
                    if (stage.TryBuild(free, next)) { built++; return true; }
                }
            }
            // 강화: 레벨이 가장 낮은 타워부터 (Lv3이면 진화 A)
            TowerBase low = stage.Map.slots.Where(s => s.Tower != null && !(s.Tower is GeneralTower)).Select(s => s.Tower)
                .Where(t => t.Level < t.Data.MaxLevel || t.CanEvolveNow).OrderBy(t => t.Level).FirstOrDefault();
            if (low == null) return false;
            if (low.CanEvolveNow) return stage.CanEvolve(low) && stage.TryEvolve(low, TowerData.BranchA);
            return stage.CanUpgrade(low, TowerUpgradePath.Gold) && stage.TryUpgrade(low, TowerUpgradePath.Gold);
        }
    }
}
#endif
