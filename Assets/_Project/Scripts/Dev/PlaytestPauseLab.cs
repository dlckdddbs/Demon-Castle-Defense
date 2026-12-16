#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace DemonCastle
{
    public partial class PlaytestDriver
    {
        IEnumerator PauseLab(StageManager stage)
        {
            DontDestroyOnLoad(gameObject);
            string shot = SessionState.GetString(ShotKey, "");
            PlayerProfile profile = SaveService.Profile;
            string savedProfile = JsonUtility.ToJson(profile);
            try
            {
                yield return null;
                var hud = FindFirstObjectByType<HudView>();
                Check("pause-panel-in-scene", hud != null && hud.pausePanel != null && !hud.pausePanel.IsOpen);
                stage.DevSetDeck(BalanceDecks[0].Select(LoadTower).ToList());
                BuildSlot slot = stage.Map.slots[0];
                int gold = stage.Gold;
                foreach (string id in BalanceGenerals)
                {
                    GeneralData general = LoadGeneral(id);
                    stage.SetupGeneral(general);
                    Check("general-deck-only-" + id, stage.General == general && !stage.CanPlaceGeneral
                        && !stage.BuildOptions.Contains(stage.GeneralPlace) && !stage.TryBuild(slot, stage.GeneralPlace)
                        && slot.IsEmpty && stage.Gold == gold);
                }
                // 건설 후보에 섞여 들어가더라도 간부를 배치할 수 없어야 한다.
                TowerData alias = Object.Instantiate(stage.GeneralPlace);
                stage.Towers.Add(alias);
                Check("general-direct-build-refused", !stage.TryBuild(slot, alias) && slot.IsEmpty);
                stage.Towers.Remove(alias);
                Object.Destroy(alias);

                var menu = FindFirstObjectByType<BuildMenuView>();
                menu.Show(slot.transform.position, stage.BuildOptions, stage.Gold);
                Check("build-menu-towers-only", menu.options.Length == DeckRules.Size
                    && menu.options.Where(o => o.gameObject.activeSelf).All(o => !(o.Data.prefab is GeneralTower)));
                if (shot != "") Capture(shot.Replace(".png", "_build.png"), null, 1280, 720);
                menu.Hide();

                GameSpeed.SetSpeed(2f);
                stage.StartNextWave();
                yield return new WaitForSecondsRealtime(0.35f);
                HumanUnit human = stage.Humans.First();
                hud.pauseButton.onClick.Invoke();
                yield return null;
                Check("pause-opens-settings", hud.pausePanel.IsOpen && GameSpeed.Paused && Mathf.Approximately(Time.timeScale, 0f));
                Vector3 frozenPosition = human.transform.position;
                int remaining = stage.RemainingSpawns;
                var pointer = new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Check("pause-blocks-map-input", hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(hud.pausePanel.transform));
                yield return new WaitForSecondsRealtime(0.4f);
                Check("pause-freezes-units-and-spawns", human.transform.position == frozenPosition && stage.RemainingSpawns == remaining);
                if (shot != "")
                {
                    Capture(shot.Replace(".png", "_pause.png"), null, 1280, 720);
                    Capture(shot.Replace(".png", "_pause1080.png"), null, 1920, 1080);
                }

                hud.pausePanel.continueButton.onClick.Invoke();
                Check("continue-restores-speed", !hud.pausePanel.IsOpen && !GameSpeed.Paused
                    && Mathf.Approximately(GameSpeed.Speed, 2f) && Mathf.Approximately(Time.timeScale, 2f));
                yield return new WaitForSecondsRealtime(0.2f);
                Check("continue-resumes-movement", human.transform.position != frozenPosition);

                EquipmentData item = stage.Stage.loot[0];
                stage.DevSetEquipment(item, 8, 5);
                int[] clearedBefore = profile.clearedStages.ToArray();
                hud.pauseButton.onClick.Invoke();
                Check("pause-can-reopen", hud.pausePanel.IsOpen && GameSpeed.Paused);
                hud.pausePanel.lobbyButton.onClick.Invoke();
                for (float t = 0f; FindFirstObjectByType<LobbyUI>() == null && t < 10f; t += Time.unscaledDeltaTime) yield return null;
                yield return null;
                LobbyUI lobby = FindFirstObjectByType<LobbyUI>();
                Check("pause-return-to-lobby-map", SceneManager.GetActiveScene().name == SceneNames.Lobby && lobby != null && lobby.MapShown);
                Check("lobby-not-paused", !GameSpeed.Paused && !GameSpeed.Held && Mathf.Approximately(Time.timeScale, 1f));
                Check("leave-does-not-clear-stage", profile.clearedStages.SequenceEqual(clearedBefore));
                Check("leave-keeps-carried-equipment", EquipmentRules.Count(profile, item.id) == 5);
                if (shot != "") Capture(shot.Replace(".png", "_lobby.png"), null, 1280, 720);
            }
            finally { JsonUtility.FromJsonOverwrite(savedProfile, profile); }
            Log("pause summary checks=" + statusChecks + " fails=" + statusFails);
            Log("done pause");
        }
    }
}
#endif
