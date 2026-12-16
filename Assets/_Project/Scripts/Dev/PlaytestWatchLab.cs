#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DemonCastle
{
    // 12/15 watch: 실제 판을 자동으로 두면서 (2배속) 일정 간격으로 화면을 찍고, 어색한 장면을 숫자로도 남긴다.
    //   -watchDeck 1~3 (BalanceDecks), -watchStage 1~5, -watchEvery 2.5 (게임 초)
    //   -watchWave 1~7, -watchSeconds 22, -watchSpeed 1: 출현 구간만 실제 속도로 관찰
    //   기록: 인간이 길 가운데서 얼마나 벗어나 걷는지(한 줄로 몰리는지), 겹쳐 선 인간, 이유 없이 멈춘 인간, 길 밖 소환 유닛
    public partial class PlaytestDriver
    {
        IEnumerator WatchLab()
        {
            DontDestroyOnLoad(gameObject);
            string shot = SessionState.GetString(ShotKey, "");
            int deckIndex = Mathf.Clamp(ParseInt(CommandArg("-watchDeck"), 1), 1, BalanceDecks.Length) - 1;
            int stageNumber = ParseInt(CommandArg("-watchStage"), 2);
            int sourceWave = ParseInt(CommandArg("-watchWave"), 0);
            float.TryParse(CommandArg("-watchSeconds"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float seconds);
            float.TryParse(CommandArg("-watchSpeed"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float speed);
            if (speed <= 0f) speed = 2f;
            float every = 2.5f;
            float.TryParse(CommandArg("-watchEvery"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float e);
            if (e > 0f) every = e;

            StageData s = AssetDatabase.FindAssets("t:StageData", new[] { "Assets/_Project/Data/Stages" })
                .Select(g => AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(x => x != null && x.stageNumber == stageNumber);
            if (s != null && sourceWave > 0 && sourceWave <= s.waves.Count)
            {
                StageData observed = Object.Instantiate(s);
                observed.waves = new List<WaveData> { s.waves[sourceWave - 1] };
                s = observed;
            }
            List<TowerData> deck = BalanceDecks[deckIndex].Select(LoadTower).ToList();
            SaveService.Profile.research.Clear();
            StageSession.Current = s;
            StageSession.Deck = new List<TowerData>(deck);
            GeneralData general = LoadGeneral(BalanceGenerals[deckIndex]);
            StageSession.General = general != null && s != null && general.unlockStage < s.stageNumber ? general : null;
            StageManager old = StageManager.Instance;
            SceneManager.LoadScene(SceneNames.Game);
            for (float t = 0f; (StageManager.Instance == null || StageManager.Instance == old) && t < 10f; t += Time.unscaledDeltaTime) yield return null;
            yield return null;
            StageManager stage = StageManager.Instance;
            Log("watch deck=D" + (deckIndex + 1) + " stage=" + stageNumber + " sourceWave=" + sourceWave + " every=" + every + " speed=" + speed);

            List<Vector2> samples = PathSamples(stage.Map);
            int built = 0, shots = 0;
            float think = 0f, nextShot = 0f, sampleTimer = 0f;
            int previousRemaining = -1;
            float waveStart = 0f, lastSpawnTime = -1f;
            var lastPos = new Dictionary<HumanUnit, Vector2>();
            var stillFor = new Dictionary<HumanUnit, float>();
            float limit = Time.time + (seconds > 0f ? seconds : 900f);
            int lateralSamples = 0, centreHuggers = 0, stackedTotal = 0, stuckTotal = 0;
            float lateralSum = 0f;
            while (!stage.IsOver && Time.time < limit)
            {
                if (stage.State == StageState.ReviveOffer) { stage.GiveUp(); break; }
                Time.timeScale = speed;
                think -= Time.deltaTime;
                if (think <= 0f)
                {
                    think = 0.5f;
                    PlaceGeneral(stage, samples);
                    bool spent = true;
                    while (spent) spent = SpendOnce(stage, deck, samples, ref built);
                    if (stage.State == StageState.Prep)
                    {
                        previousRemaining = stage.Stage.waves[stage.WaveIndex].groups.Sum(g => g.count);
                        waveStart = Time.time;
                        lastSpawnTime = -1f;
                        stage.StartNextWave();
                    }
                }

                if (stage.State == StageState.Wave && previousRemaining > stage.RemainingSpawns)
                {
                    float elapsed = Time.time - waveStart;
                    Log($"watch spawn t={elapsed:F2} count={previousRemaining - stage.RemainingSpawns} gap={(lastSpawnTime < 0f ? 0f : elapsed - lastSpawnTime):F2} remaining={stage.RemainingSpawns}");
                    previousRemaining = stage.RemainingSpawns;
                    lastSpawnTime = elapsed;
                }

                // 멈춘 인간: 걷는 중이어야 하는데 (막히지 않음, 묶이지 않음, 고치 아님, 원거리 아님) 1.5초 넘게 거의 안 움직임 (0.5초마다 비교)
                sampleTimer -= Time.deltaTime;
                if (sampleTimer <= 0f)
                {
                    sampleTimer = 0.5f;
                    foreach (HumanUnit h in stage.Humans)
                    {
                        if (h == null || !h.IsAlive) continue;
                        Vector2 p = h.transform.position;
                        bool free = h.Blocker == null && !h.IsBound && !h.IsCocooned && !h.Data.ranged && h.SlowPercent < 0.5f;
                        if (lastPos.TryGetValue(h, out Vector2 q) && free && (p - q).sqrMagnitude < 0.05f * 0.05f) stillFor[h] = (stillFor.TryGetValue(h, out float f) ? f : 0f) + 0.5f;
                        else stillFor[h] = 0f;
                        lastPos[h] = p;
                    }
                }

                if (Time.time >= nextShot && stage.State == StageState.Wave && stage.Humans.Count > 0)
                {
                    nextShot = Time.time + every;
                    var alive = stage.Humans.Where(h => h != null && h.IsAlive).ToList();
                    // 길 가운데에서 옆으로 벗어난 거리 (막혀서 싸우는 인간은 뺀다)
                    var walking = alive.Where(h => h.Blocker == null).ToList();
                    var lat = walking.Select(h => stage.Map.routes.Min(r => r.DistanceTo(h.transform.position))).ToList();
                    lateralSamples += lat.Count;
                    lateralSum += lat.Sum();
                    centreHuggers += lat.Count(x => x < 0.08f);
                    // 거의 같은 자리에 겹쳐 선 인간 쌍
                    int stacked = 0;
                    for (int i = 0; i < alive.Count; i++)
                        for (int j = i + 1; j < alive.Count; j++)
                            if (((Vector2)alive[i].transform.position - (Vector2)alive[j].transform.position).sqrMagnitude < 0.12f * 0.12f) stacked++;
                    stackedTotal += stacked;
                    var stuck = alive.Where(h => stillFor.TryGetValue(h, out float f) && f > 1.5f).ToList();
                    stuckTotal += stuck.Count;
                    // 소환 유닛이 길에서 멀리 있는지
                    var offRoad = GolemUnit.Active.Where(g => g != null && g.IsAlive)
                        .Select(g => (g.isMinion ? "minion" : "golem") + "@" + stage.Map.routes.Min(r => r.DistanceTo(g.transform.position)).ToString("F2"))
                        .Where(x => float.Parse(x.Split('@')[1], System.Globalization.CultureInfo.InvariantCulture) > 0.45f).ToList();
                    Log("watch t=" + Time.time.ToString("F1") + " wave=" + stage.WaveIndex + " humans=" + alive.Count
                        + " lat avg=" + (lat.Count > 0 ? lat.Average() : 0f).ToString("F2") + " max=" + (lat.Count > 0 ? lat.Max() : 0f).ToString("F2")
                        + " stacked=" + stacked + " stuck=" + stuck.Count + (stuck.Count > 0 ? "(" + string.Join(",", stuck.Select(h => h.Data.id + "@" + F((Vector2)h.transform.position))) + ")" : "")
                        + (offRoad.Count > 0 ? " offRoad=" + string.Join(",", offRoad) : ""));
                    if (shot != "") Capture(shot.Replace(".png", "_w" + (shots++).ToString("000") + ".png"), null, 1280, 720);
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Log("watch summary result=" + stage.State + " castle=" + stage.CastleHp + " shots=" + shots
                + " lateralAvg=" + (lateralSamples > 0 ? lateralSum / lateralSamples : 0f).ToString("F2")
                + " centreHuggers=" + centreHuggers + "/" + lateralSamples + " stacked=" + stackedTotal + " stuck=" + stuckTotal);
            Log("done watch");
        }

        static int ParseInt(string s, int fallback) => int.TryParse(s, out int v) ? v : fallback;
    }
}
#endif
