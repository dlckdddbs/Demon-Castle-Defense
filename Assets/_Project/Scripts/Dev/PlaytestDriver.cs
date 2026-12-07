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
            if (mode == "golemlab") { GameSpeed.SetSpeed(4f); StartCoroutine(GolemLab(StageManager.Instance)); }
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
            if (stage == null || mode == "sizes" || mode == "golemlab") return;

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
            // beforeRender에서 새로 생긴 화면(상점 등)도 사진에 들어가게, 가까울수록 위에 그려지도록 정렬 순서대로 거리 배치
            foreach (Canvas c in hud ? FindObjectsByType<Canvas>(FindObjectsSortMode.None) : new Canvas[0])
            {
                if (!canvases.Contains(c)) canvases.Add(c);
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f - Mathf.Clamp(c.sortingOrder, 0, 1000) * 0.0005f;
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
            Destroy(tex);
            Destroy(rt);
            Log("shot saved " + path);
        }
    }
}
#endif
