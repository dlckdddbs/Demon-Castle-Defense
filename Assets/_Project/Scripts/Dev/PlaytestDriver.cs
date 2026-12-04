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
        List<TowerData> buildPlan = new List<TowerData>();   // 지을 타워 순서 (반복)
        int builtCount;
        // 소환 타워 확인용 기록
        int maxBlocked, maxSlowed, golemDeaths;
        readonly HashSet<int> deadGolems = new HashSet<int>();
        readonly HashSet<int> slimesSeen = new HashSet<int>();
        bool blockShotTaken, slimeShotTaken, beamShotTaken, leapShotTaken, rangedShotTaken, walkBurstTaken;
        bool upShotTaken, downShotTaken;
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
            if (mode == "archers" || mode == "mixed") PrepareBuildOrder();
            Log("start mode=" + mode);
            if (mode == "sizes") StartCoroutine(SizeCompare(StageManager.Instance));
        }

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
            if (stage == null || mode == "sizes") return;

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
                Log("summons maxBlocked=" + maxBlocked + " maxSlowed=" + maxSlowed + " golemDeaths=" + golemDeaths + " slimes=" + slimesSeen.Count
                    + " kills=" + stage.Kills + " leaks=" + stage.Leaks);
                Log("slime blasts=" + slimeBlasts + " misses=" + slimeMisses + " hits=" + slimeHits
                    + " hitRate=" + (slimeBlasts > 0 ? (1f - slimeMisses / (float)slimeBlasts).ToString("P0") : "-"));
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

            if (mode == "archers" || mode == "mixed") BuildWhatWeCan(stage);
            WatchSummons(stage, shot);

            // 세로 길을 걷는 앞모습·뒷모습이 화면 안에 들어왔을 때 한 장씩 (방향 전환 확인용, 위치는 로그에)
            if (shot != "" && (!upShotTaken || !downShotTaken))
            {
                foreach (HumanUnit h in stage.Humans)
                {
                    if (h == null || !h.IsAlive || h.Blocker != null || Mathf.Abs(h.transform.position.y) > 4.6f) continue;
                    bool up = h.Facing == HumanUnit.WalkFacing.Up && h.Data.walkUp != null && !upShotTaken;
                    bool down = h.Facing == HumanUnit.WalkFacing.Down && h.Data.walkDown != null && !downShotTaken;
                    if (!up && !down) continue;
                    string kind = up ? "up" : "down";
                    if (up) upShotTaken = true; else downShotTaken = true;
                    Vector3 p = h.transform.position;
                    Log("dirshot " + kind + " pos=(" + p.x.ToString("F2") + "," + p.y.ToString("F2") + ") clip=" + h.anim.Current.name + " flip=" + h.body.flipX);
                    Capture(shot.Replace(".png", "_" + kind + ".png"), null, 1920, 1080);
                    break;
                }
            }

            // 새 화풍 방패병이 아래 길을 걷는 동안 1배속으로 연속 10장 (발이 미끄러지는지 확인용)
            if (shot != "" && !walkBurstTaken)
            {
                HumanUnit walker = stage.Humans.FirstOrDefault(h => h != null && h.IsAlive && h.Data.id == "shieldman"
                    && h.Blocker == null && !h.ShootingGolem && h.Progress > 12.5f && h.Progress < 16f);
                if (walker != null)
                {
                    walkBurstTaken = true;
                    StartCoroutine(WalkBurst(walker, shot));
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

            if (defend && stage.State == StageState.Wave && Time.time >= nextHit)
            {
                nextHit = Time.time + 0.25f;
                HumanUnit front = null;
                foreach (HumanUnit h in stage.Humans)
                    if (h.IsAlive && (front == null || h.Progress > front.Progress)) front = h;
                if (front) front.TakeDamage(12);
            }
        }

        IEnumerator WalkBurst(HumanUnit h, string shot)
        {
            float before = GameSpeed.Speed;
            GameSpeed.SetSpeed(1f);
            for (int i = 0; i < 10 && h != null && h.IsAlive; i++)
            {
                Vector3 p = h.transform.position;
                Log("walk" + i + " pos=(" + p.x.ToString("F3") + "," + p.y.ToString("F3") + ") frame=" + h.anim.FrameIndex
                    + " fps=" + h.Data.walk.fps.ToString("F1") + " flip=" + h.body.flipX);
                Capture(shot.Replace(".png", "_walk" + i + ".png"), null, 1920, 1080);
                yield return new WaitForSeconds(1f / 30f);
            }
            GameSpeed.SetSpeed(before);
        }

        static void Log(string message) => Debug.Log("[Playtest] " + message);

        // 배치 모드에는 화면이 없으므로 카메라를 1280x720(기본) 텍스처에 그려 PNG로 저장한다(HUD 포함).
        static void Capture(string path, System.Action beforeRender = null, int width = 1280, int height = 720)
        {
            Camera cam = Camera.main;
            var canvases = new List<Canvas>(FindObjectsByType<Canvas>(FindObjectsSortMode.None));
            foreach (Canvas c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1f; }
            var rt = new RenderTexture(width, height, 24);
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
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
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
