#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DemonCastle
{
    public partial class PlaytestDriver
    {
        IEnumerator EnterPresentationStage(int number)
        {
            LobbyUI lobby = FindFirstObjectByType<LobbyUI>();
            int index = System.Array.FindIndex(lobby.stages, s => s.stageNumber == number);
            lobby.SelectStage(index);
            lobby.startButton.onClick.Invoke();
            yield return null;
            DeckPanel deck = lobby.deckPanel;
            deck.UseRecommended();
            Check("presentation-deck-S" + number, deck.IsOpen && deck.CanConfirm && deck.Deck.Count == DeckRules.Size);
            deck.confirmButton.onClick.Invoke();
            float deadline = Time.realtimeSinceStartup + 10f;
            while (StageManager.Instance == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Check("presentation-enter-S" + number, SceneManager.GetActiveScene().name == SceneNames.Game
                && StageManager.Instance != null && StageManager.Instance.Stage.stageNumber == number);
        }

        IEnumerator WaitForPresentationLobby()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (FindFirstObjectByType<LobbyUI>() == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            LobbyUI lobby = FindFirstObjectByType<LobbyUI>();
            Check("presentation-lobby-ready", lobby != null && lobby.MapShown && StageManager.Instance == null
                && !GameSpeed.Paused && !GameSpeed.Held && Mathf.Approximately(Time.timeScale, 1f));
        }

        IEnumerator PresentationLab(StageManager initial)
        {
            DontDestroyOnLoad(gameObject);
            PlayerProfile profile = SaveService.Profile;
            string savedProfile = JsonUtility.ToJson(profile);
            try
            {
                yield return null;
                HudView hud = FindFirstObjectByType<HudView>();
                hud.pauseButton.onClick.Invoke();
                hud.pausePanel.lobbyButton.onClick.Invoke();
                yield return WaitForPresentationLobby();
                profile.research.Clear();
                profile.warehouse.Clear();
                profile.unlockedMods.Clear();
                profile.clearedStages.Clear();
                profile.deck.Clear();
                profile.general = "";

                int round = 0;
                foreach (int number in new[] { 1, 2, 3, 4, 5, 1, 5, 2, 4, 3 })
                {
                    string label = "R" + (++round) + " S" + number;
                    Log("presentation round " + label + " begin");
                    yield return EnterPresentationStage(number);
                    StageManager stage = StageManager.Instance;
                    hud = FindFirstObjectByType<HudView>();
                    Check("fresh-stage-" + label, stage.State == StageState.Prep && stage.WaveIndex == 0
                        && stage.CastleHp == stage.Stage.castleHp && stage.Gold == StageData.DemoStartGold
                        && stage.DeckChangesLeft == StageManager.DeckChangesPerRun && !stage.ReviveUsed && !stage.GoldAdUsed);
                    Check("fresh-clock-" + label, !GameSpeed.Paused && !GameSpeed.Held
                        && Mathf.Approximately(GameSpeed.Speed, 1f) && Mathf.Approximately(Time.timeScale, 1f));
                    Check("no-old-units-" + label, GolemUnit.Active.Count == 0 && WaveScope.Count == 0
                        && ObjectPool.FreeCount == 0 && FindObjectsByType<HumanUnit>(FindObjectsSortMode.None).Length == 0);
                    Check("single-hud-" + label, FindObjectsByType<HudView>(FindObjectsSortMode.None).Length == 1
                        && FindObjectsByType<PausePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1 && !hud.pausePanel.IsOpen);
                    Check("valid-scene-scripts-" + label, SceneManager.GetActiveScene().GetRootGameObjects()
                        .All(root => root.GetComponentsInChildren<Component>(true).All(c => c != null)));

                    BuildController controller = FindFirstObjectByType<BuildController>();
                    List<Vector2> samples = PathSamples(stage.Map);
                    foreach (string id in BalanceDecks[0])
                    {
                        TowerData tower = stage.Towers.First(t => t.id == id);
                        BuildSlot slot = stage.Map.slots.Where(s => s.IsEmpty)
                            .OrderByDescending(s => Coverage(samples, s.transform.position, tower.range)).First();
                        controller.input.Select(slot);
                        BuildOption option = controller.menu.options.First(o => o.gameObject.activeSelf && o.Data == tower);
                        option.button.onClick.Invoke();
                        Check("build-after-return-" + label + "-" + id, slot.Tower != null && slot.Tower.Data == tower);
                    }
                    GameSpeed.SetSpeed(4f);
                    hud.nextWaveButton.onClick.Invoke();
                    yield return new WaitForSeconds(12f);
                    Check("wave-runs-" + label, stage.WaveIndex == 1 && stage.State == StageState.Wave && stage.Humans.Count > 0);
                    if (round == 4)
                    {
                        float deadline = Time.realtimeSinceStartup + 20f;
                        while (stage.State == StageState.Wave && Time.realtimeSinceStartup < deadline) yield return null;
                        Check("wave-between-deck-available", stage.State == StageState.Prep && stage.CanChangeDeck);
                        if (stage.CanChangeDeck)
                        {
                            BattleDeckView view = FindFirstObjectByType<BattleDeckView>();
                            view.changeButton.onClick.Invoke();
                            yield return null;
                            string line = view.panel.detailText.text.Split('\n').First(s => s.StartsWith("적: "));
                            string[] entries = line.Substring(3).Split(',').Select(s => s.Trim()).ToArray();
                            string[] names = entries.Select(s => s.Substring(0, s.LastIndexOf(' '))).ToArray();
                            int shownTotal = entries.Sum(s => int.Parse(s.Substring(s.LastIndexOf(' ') + 1)));
                            Check("next-wave-summary-no-duplicates", view.panel.IsOpen && names.Length == names.Distinct().Count()
                                && shownTotal == stage.NextWave.groups.Sum(g => g.count));
                            view.panel.Close();
                            hud.nextWaveButton.onClick.Invoke();
                            yield return new WaitForSeconds(1f);
                        }
                    }
                    hud.pauseButton.onClick.Invoke();
                    HumanUnit human = stage.Humans.First();
                    Vector3 position = human.transform.position;
                    int remaining = stage.RemainingSpawns;
                    yield return new WaitForSecondsRealtime(0.2f);
                    Check("pause-after-return-" + label, hud.pausePanel.IsOpen && GameSpeed.Paused
                        && human.transform.position == position && stage.RemainingSpawns == remaining);
                    hud.pausePanel.continueButton.onClick.Invoke();
                    hud.pausePanel.continueButton.onClick.Invoke();
                    Check("resume-after-return-" + label, !hud.pausePanel.IsOpen && !GameSpeed.Paused && Mathf.Approximately(Time.timeScale, 4f));
                    hud.pauseButton.onClick.Invoke();
                    hud.pauseButton.onClick.Invoke();
                    Check("repeated-pause-click-" + label, hud.pausePanel.IsOpen
                        && FindObjectsByType<PausePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1);
                    hud.pausePanel.lobbyButton.onClick.Invoke();
                    yield return WaitForPresentationLobby();
                    Check("cleanup-after-return-" + label, GolemUnit.Active.Count == 0 && GeneralTower.Placed.Count == 0
                        && ObjectPool.FreeCount == 0 && FindObjectsByType<HumanUnit>(FindObjectsSortMode.None).Length == 0);
                    Check("abandon-does-not-clear-" + label, profile.clearedStages.Count == 0 && profile.warehouse.All(i => i.count == 0));
                    Log("presentation round " + label + " complete");
                }

                // 종료 직전 상태 전환: 설정 창이 부활 창이나 결과 창을 덮어서는 안 된다.
                yield return EnterPresentationStage(5);
                StageManager boundary = StageManager.Instance;
                hud = FindFirstObjectByType<HudView>();
                hud.pauseButton.onClick.Invoke();
                boundary.DamageCastle(boundary.CastleHp);
                yield return null;
                Check("revive-replaces-pause", !hud.pausePanel.IsOpen && !GameSpeed.Paused && GameSpeed.Held
                    && boundary.State == StageState.ReviveOffer && hud.revivePanel.gameObject.activeSelf);
                if (hud.pausePanel.IsOpen) hud.pausePanel.Continue();
                hud.revivePanel.giveUpButton.onClick.Invoke();
                yield return new WaitForSecondsRealtime(BattleBanner.EndBannerSeconds + 0.5f);
                Check("defeat-result-available", hud.resultPanel.gameObject.activeSelf && boundary.State == StageState.Defeat);
                hud.resultPanel.retryButton.onClick.Invoke();
                yield return null;
                yield return null;
                StageManager retried = StageManager.Instance;
                hud = FindFirstObjectByType<HudView>();
                Check("retry-after-abandon", retried != boundary && retried.Stage.stageNumber == 5 && retried.State == StageState.Prep
                    && retried.WaveIndex == 0 && retried.Gold == StageData.DemoStartGold && !GameSpeed.Paused && !GameSpeed.Held);
                hud.pauseButton.onClick.Invoke();
                retried.DevEndStage(true);
                yield return new WaitForSecondsRealtime(BattleBanner.EndBannerSeconds + 0.5f);
                Check("victory-replaces-pause", !hud.pausePanel.IsOpen && !GameSpeed.Paused && hud.resultPanel.gameObject.activeSelf);
                if (hud.pausePanel.IsOpen) hud.pausePanel.Continue();
                hud.resultPanel.lobbyButton.onClick.Invoke();
                yield return WaitForPresentationLobby();
                profile.clearedStages.Clear();

                // 실제 승리 이후에도 결과 창 → 로비 → 다음 스테이지 출전이 이어져야 한다.
                yield return EnterPresentationStage(1);
                StageManager final = StageManager.Instance;
                yield return AutoPlay(final, new List<TowerData>(final.Towers), new List<int>(), 8f, false, "presentation S1", "");
                Check("presentation-real-victory", final.State == StageState.Victory && profile.IsCleared(1));
                yield return new WaitForSecondsRealtime(BattleBanner.EndBannerSeconds + 0.5f);
                FindFirstObjectByType<HudView>().resultPanel.lobbyButton.onClick.Invoke();
                yield return WaitForPresentationLobby();
                Check("victory-selects-next-stage", FindFirstObjectByType<LobbyUI>().SelectedIndex == 1);
                yield return EnterPresentationStage(2);
                Check("next-stage-after-victory", StageManager.Instance.Stage.stageNumber == 2 && StageManager.Instance.WaveIndex == 0
                    && StageManager.Instance.Gold == StageData.DemoStartGold && Mathf.Approximately(Time.timeScale, 1f));
            }
            finally { JsonUtility.FromJsonOverwrite(savedProfile, profile); }
            Log("presentation summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done presentation");
        }
    }
}
#endif
