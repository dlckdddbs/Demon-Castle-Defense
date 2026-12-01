#if UNITY_EDITOR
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
    public class PlaytestDriver : MonoBehaviour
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
        bool reviveRequested;
        float reviveWaitStart = -1f;
        TowerData archer;
        List<BuildSlot> buildOrder = new List<BuildSlot>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string mode = SessionState.GetString(ModeKey, "");
            if (string.IsNullOrEmpty(mode) || StageManager.Instance == null) return;
            SaveService.Suspended = true;
            DummyAds.AutoCloseForTests = true;
            var driver = new GameObject("PlaytestDriver").AddComponent<PlaytestDriver>();
            driver.mode = mode;
            driver.defend = mode == "defend";
        }

        void Start()
        {
            GameSpeed.SetSpeed(8f);
            startRealTime = Time.realtimeSinceStartup;
            if (mode == "archers") PrepareBuildOrder();
            Log("start mode=" + mode);
        }

        // 슬롯마다 사거리 안에 들어오는 길의 길이를 재서, 많이 덮는 슬롯부터 짓는다
        void PrepareBuildOrder()
        {
            StageManager stage = StageManager.Instance;
            archer = stage.Stage.towers.FirstOrDefault(t => t != null && t.prefab != null);
            if (archer == null) { Log("no buildable tower"); return; }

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
            if (archer == null) return;
            foreach (BuildSlot slot in buildOrder)
            {
                if (stage.Gold < archer.buildCost) return;
                if (slot.IsEmpty) stage.TryBuild(slot, archer);
            }
        }

        void Update()
        {
            StageManager stage = StageManager.Instance;
            if (stage == null) return;

            if (stage.State != lastState || stage.WaveIndex != lastWave)
            {
                Log("state=" + stage.State + " wave=" + stage.WaveIndex + "/" + stage.WaveCount
                    + " castle=" + stage.CastleHp + " gold=" + stage.Gold + " t=" + Time.time.ToString("F1"));
                lastState = stage.State;
                lastWave = stage.WaveIndex;
            }

            if (stage.IsOver)
            {
                Log("done result=" + stage.State + " wave=" + stage.WaveIndex + "/" + stage.WaveCount + " castle=" + stage.CastleHp
                    + " gold=" + stage.Gold + " gameSec=" + Time.time.ToString("F0") + " realSec=" + (Time.realtimeSinceStartup - startRealTime).ToString("F1"));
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

            if (mode == "archers") BuildWhatWeCan(stage);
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

            if (defend && stage.State == StageState.Wave && Time.time >= nextHit)
            {
                nextHit = Time.time + 0.25f;
                HumanUnit front = null;
                foreach (HumanUnit h in stage.Humans)
                    if (h.IsAlive && (front == null || h.Progress > front.Progress)) front = h;
                if (front) front.TakeDamage(12);
            }
        }

        static void Log(string message) => Debug.Log("[Playtest] " + message);

        // 배치 모드에는 화면이 없으므로 카메라를 1280x720 텍스처에 그려 PNG로 저장한다(HUD 포함).
        static void Capture(string path, System.Action beforeRender = null)
        {
            Camera cam = Camera.main;
            var canvases = new List<Canvas>(FindObjectsByType<Canvas>(FindObjectsSortMode.None));
            foreach (Canvas c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            var rt = new RenderTexture(1280, 720, 24);
            float size = cam.orthographicSize;
            cam.orthographicSize = 5.625f;   // 배치 모드 화면 비율과 무관하게 실제 16:9 구도로
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            beforeRender?.Invoke();
            // beforeRender에서 새로 생긴 화면(상점 등)도 사진에 들어가게, 가까울수록 위에 그려지도록 정렬 순서대로 거리 배치
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvases.Contains(c)) canvases.Add(c);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f - Mathf.Clamp(c.sortingOrder, 0, 1000) * 0.0005f;
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.orthographicSize = size;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            foreach (Canvas c in canvases) c.renderMode = RenderMode.ScreenSpaceOverlay;
            Destroy(tex);
            Destroy(rt);
            Log("shot saved " + path);
        }
    }
}
#endif
