using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DemonCastle.EditorTools
{
    // 0단계 뼈대를 만든다: 임시 그림, 데이터, 스테이지 1 맵 프리팹, Lobby/Game 씬.
    // 이미 있는 파일은 건드리지 않는다(직접 고친 값이 덮어써지지 않게).
    // 메뉴: Tools > 뼈대 만들기 (없는 것만)
    // 배치: Unity -batchmode -quit -projectPath . -executeMethod DemonCastle.EditorTools.SkeletonBuilder.Build
    public static class SkeletonBuilder
    {
        const string Root = "Assets/_Project";
        const string ArtDir = Root + "/Art/Placeholder";
        const string DataDir = Root + "/Data";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string FontPath = Root + "/Fonts/Jua/Jua-Regular UI SDF.asset";

        const float PathWidth = 1.1f;
        const float SlotSize = 1.2f;

        // 스테이지 1: 왼쪽 깃발 → 구불구불한 길 → 오른쪽 마왕성 (참고 이미지 구성)
        internal static readonly Vector2[] RoutePoints =
        {
            new(-10.8f, 2.4f), new(-5.0f, 2.4f), new(-2.5f, 3.4f), new(1.5f, 3.4f), new(3.0f, 1.5f),
            new(1.0f, -0.8f), new(-2.0f, -2.2f), new(0.5f, -3.6f), new(4.5f, -3.0f), new(6.5f, -0.8f), new(8.0f, 0.0f),
        };

        internal static readonly Vector2[] SlotPoints =
        {
            new(-7.6f, 3.9f), new(-7.0f, 0.9f), new(-3.4f, 1.4f), new(-0.4f, 1.9f), new(3.9f, 3.2f), new(3.4f, -1.0f),
            new(-3.7f, -1.1f), new(-3.3f, -3.5f), new(-1.2f, -4.6f), new(2.0f, -1.9f), new(5.7f, 1.3f), new(7.3f, -2.6f),
        };

        internal static Sprite square, circle, ring, triangle, uiSprite;
        internal static TMP_FontAsset font;

        [MenuItem("Tools/뼈대 만들기 (없는 것만)")]
        public static void Build()
        {
            ProjectSetup.Apply();
            EnsureFolders();
            MakeSprites();
            SetupFont();
            SetupSorting();

            StageData stage = MakeData();
            if (stage.mapPrefab == null)
            {
                stage.mapPrefab = MakeMapPrefab();
                EditorUtility.SetDirty(stage);
            }
            AssetDatabase.SaveAssets();

            MakeGameScene(stage);
            MakeLobbyScene(stage);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SceneDir + "/Lobby.unity", true),
                new EditorBuildSettingsScene(SceneDir + "/Game.unity", true),
            };
            RemoveSampleScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[Skeleton] 뼈대 만들기 완료");
        }

        // ---------- 폴더, 그림, 폰트, 정렬 ----------

        internal static void EnsureFolders()
        {
            foreach (string dir in new[] { ArtDir, DataDir + "/Equipment", DataDir + "/Humans", DataDir + "/Towers", DataDir + "/Stages", PrefabDir, SceneDir })
                EnsureFolder(dir);
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        internal static void MakeSprites()
        {
            square = MakeSprite("Square", 32, (x, y, s) => true);
            circle = MakeSprite("Circle", 64, (x, y, s) => Dist(x, y, s) <= s * 0.5f);
            ring = MakeSprite("Ring", 64, (x, y, s) => { float d = Dist(x, y, s); return d <= s * 0.5f && d >= s * 0.5f - 6f; });
            triangle = MakeSprite("Triangle", 32, (x, y, s) => Mathf.Abs(y + 0.5f - s * 0.5f) <= (s - (x + 0.5f)) * 0.5f);
            uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        }

        internal static float Dist(int x, int y, int size)
        {
            float c = size * 0.5f, dx = x + 0.5f - c, dy = y + 0.5f - c;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // 흰색 도형 PNG를 만들고 1유닛 크기 스프라이트로 가져온다. 색은 SpriteRenderer에서 입힌다.
        internal static Sprite MakeSprite(string name, int size, Func<int, int, int, bool> inside)
        {
            string path = ArtDir + "/" + name + ".png";
            if (!File.Exists(path))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        pixels[y * size + x] = inside(x, y, size) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);

                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = size;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // 모든 TMP 글자의 기본 폰트를 Jua(한글)로
        internal static void SetupFont()
        {
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) { Debug.LogError("[Skeleton] Jua 폰트를 찾지 못했습니다: " + FontPath); return; }

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings == null) { Debug.LogWarning("[Skeleton] TMP Settings가 없습니다"); return; }
            var so = new SerializedObject(settings);
            var prop = so.FindProperty("m_defaultFontAsset");
            if (prop == null) { Debug.LogWarning("[Skeleton] TMP 기본 폰트 항목을 찾지 못했습니다"); return; }
            prop.objectReferenceValue = font;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 비스듬한 시점: 화면 아래쪽(y가 작은) 스프라이트가 앞에 그려지게
        internal static void SetupSorting()
        {
            var renderer2D = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/Renderer2D.asset");
            if (renderer2D == null) { Debug.LogWarning("[Skeleton] Renderer2D.asset이 없습니다"); return; }
            var so = new SerializedObject(renderer2D);
            var mode = so.FindProperty("m_TransparencySortMode");
            var axis = so.FindProperty("m_TransparencySortAxis");
            if (mode == null || axis == null) { Debug.LogWarning("[Skeleton] 정렬 설정 항목을 찾지 못했습니다"); return; }
            mode.intValue = (int)TransparencySortMode.CustomAxis;
            axis.vector3Value = new Vector3(0f, 1f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- 데이터 (임시 수치, 데이터 파일에서 바로 조정) ----------

        internal static StageData MakeData()
        {
            var shield = Asset<EquipmentData>(DataDir + "/Equipment/Equip_Shield.asset", e =>
            {
                e.id = "shield"; e.displayName = "방패"; e.placeholderColor = C("#8FA3B8");
            });
            Asset<EquipmentData>(DataDir + "/Equipment/Equip_Gun.asset", e =>
            {
                e.id = "gun"; e.displayName = "총"; e.placeholderColor = C("#5B5B5B");
            });

            var footman = Asset<HumanData>(DataDir + "/Humans/Human_Footman.asset", h =>
            {
                h.id = "footman"; h.displayName = "보병"; h.maxHp = 30; h.moveSpeed = 1.1f; h.goldReward = 5;
                h.placeholderColor = C("#C94B3B");
            });
            var shieldman = Asset<HumanData>(DataDir + "/Humans/Human_Shieldman.asset", h =>
            {
                h.id = "shieldman"; h.displayName = "방패병"; h.maxHp = 55; h.armor = 3; h.moveSpeed = 0.85f; h.goldReward = 8;
                h.dropItem = shield; h.dropChance = 0.5f; h.placeholderColor = C("#7D8FA6");
            });
            var archer = Asset<HumanData>(DataDir + "/Humans/Human_Archer.asset", h =>
            {
                h.id = "archer"; h.displayName = "원거리병"; h.maxHp = 25; h.moveSpeed = 1.0f; h.goldReward = 7; h.ranged = true;
                h.placeholderColor = C("#3E8E4F");
            });

            var skeleton = Asset<TowerData>(DataDir + "/Towers/Tower_SkeletonArcher.asset", t =>
            {
                t.id = "skeleton_archer"; t.displayName = "해골 궁수"; t.role = TowerRole.Attack;
                t.description = "일정 시간마다 화살을 쏜다. Lv3에서 연사형과 관통형 중 하나를 고른다.";
                t.buildCost = 70; t.upgradeCosts = new[] { 55, 90, 140 };
                t.range = 3.5f; t.attackInterval = 1.2f; t.damage = 9; t.placeholderColor = C("#E8E2D0");
            });
            var slime = Asset<TowerData>(DataDir + "/Towers/Tower_SlimeNest.asset", t =>
            {
                t.id = "slime_nest"; t.displayName = "슬라임 둥지"; t.role = TowerRole.Summon;
                t.description = "5초마다 슬라임을 낳는다. 슬라임은 인간에게 달려가 자폭하며 둔화를 건다.";
                t.buildCost = 90; t.upgradeCosts = new[] { 70, 110, 160 };
                t.range = 3f; t.summonInterval = 5f; t.maxSummons = 2; t.respawnDelay = 0f; t.placeholderColor = C("#8BD346");
            });
            var golem = Asset<TowerData>(DataDir + "/Towers/Tower_GolemAltar.asset", t =>
            {
                t.id = "golem_altar"; t.displayName = "골렘 제단"; t.role = TowerRole.Summon;
                t.description = "골렘을 소환해 가장 가까운 길을 막는다. 쓰러지면 12초 뒤 다시 소환한다.";
                t.buildCost = 100; t.upgradeCosts = new[] { 80, 120, 170 };
                t.range = 2.5f; t.summonInterval = 1f; t.maxSummons = 1; t.respawnDelay = 12f; t.placeholderColor = C("#8A8F98");
            });

            return Asset<StageData>(DataDir + "/Stages/Stage_01.asset", s =>
            {
                s.stageNumber = 1; s.displayName = "첫 침입"; s.castleHp = 20; s.startGold = StageData.DemoStartGold;
                s.towers = new List<TowerData> { skeleton, slime, golem };
                s.loot = new List<EquipmentData> { shield };
                s.extractionLimits = new List<ExtractionLimit> { new ExtractionLimit { item = shield, limit = 7 } };
                s.waves = new List<WaveData>
                {
                    Wave(Group(footman, 6, 1.2f, 0f)),
                    Wave(Group(footman, 8, 1.0f, 0f), Group(shieldman, 2, 2.5f, 4f)),
                    Wave(Group(footman, 8, 1.0f, 0f), Group(archer, 3, 2.0f, 3f)),
                    Wave(Group(footman, 10, 0.9f, 0f), Group(shieldman, 4, 2.0f, 3f), Group(archer, 3, 2.0f, 6f)),
                    Wave(Group(footman, 12, 0.8f, 0f), Group(shieldman, 5, 1.8f, 2f), Group(archer, 5, 1.5f, 5f)),
                };
            });
        }

        internal static T Asset<T>(string path, Action<T> init) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        internal static WaveData Wave(params SpawnGroup[] groups) => new WaveData { groups = new List<SpawnGroup>(groups) };

        internal static SpawnGroup Group(HumanData human, int count, float interval, float delay) =>
            new SpawnGroup { human = human, count = count, interval = interval, startDelay = delay };

        internal static Color C(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            c.a = alpha;
            return c;
        }

        // ---------- 스테이지 1 맵 프리팹 (기본 도형) ----------

        internal static GameObject MakeMapPrefab()
        {
            string path = PrefabDir + "/Stage01_Map.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            var root = new GameObject("Stage01_Map");
            var map = root.AddComponent<StageMap>();

            AddSprite(root.transform, "Background", square, Vector2.zero, new Vector2(26f, 15f), C("#4A7A3D"), -100);

            var pathVisual = Child(root.transform, "PathVisual");
            Color sand = C("#D9B98A");
            for (int i = 0; i < RoutePoints.Length - 1; i++)
            {
                Vector2 a = RoutePoints[i], b = RoutePoints[i + 1];
                var seg = AddSprite(pathVisual, "Segment" + i, square, (a + b) * 0.5f, new Vector2(Vector2.Distance(a, b), PathWidth), sand, -60);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < RoutePoints.Length; i++)
                AddSprite(pathVisual, "Joint" + i, circle, RoutePoints[i], Vector2.one * PathWidth, sand, -60);

            var routeTransform = Child(root.transform, "Route");
            var route = routeTransform.gameObject.AddComponent<PathRoute>();
            route.width = PathWidth;
            route.points = new Transform[RoutePoints.Length];
            for (int i = 0; i < RoutePoints.Length; i++)
            {
                var p = Child(routeTransform, "P" + i.ToString("00"));
                p.localPosition = RoutePoints[i];
                route.points[i] = p;
            }
            map.routes = new[] { route };

            var slots = Child(root.transform, "Slots");
            map.slots = new BuildSlot[SlotPoints.Length];
            for (int i = 0; i < SlotPoints.Length; i++)
            {
                var s = Child(slots, "Slot" + (i + 1).ToString("00"));
                s.localPosition = SlotPoints[i];
                AddSprite(s, "Base", circle, Vector2.zero, Vector2.one * SlotSize, C("#6B5E50"), -20);
                var ringRenderer = AddSprite(s, "Ring", ring, Vector2.zero, Vector2.one * SlotSize, Color.white, -19);
                var col = s.gameObject.AddComponent<CircleCollider2D>();
                col.radius = SlotSize * 0.5f;
                var slot = s.gameObject.AddComponent<BuildSlot>();
                slot.ring = ringRenderer;
                slot.SetSelected(false);
                map.slots[i] = slot;

                float d = route.DistanceTo(SlotPoints[i]);
                if (d < PathWidth * 0.5f + SlotSize * 0.5f + 0.1f)
                    Debug.LogWarning("[Skeleton] Slot" + (i + 1) + "이 길과 너무 가깝습니다: " + d.ToString("F2"));
            }

            var castle = Child(root.transform, "Castle");
            castle.localPosition = new Vector2(9.1f, 0.3f);
            AddSprite(castle, "Body", square, Vector2.zero, new Vector2(2.6f, 3.4f), C("#3B2F4A"), 0);
            AddSprite(castle, "TowerL", square, new Vector2(-0.95f, 1.9f), new Vector2(0.7f, 0.9f), C("#2E2440"), 0);
            AddSprite(castle, "TowerR", square, new Vector2(0.95f, 1.9f), new Vector2(0.7f, 0.9f), C("#2E2440"), 0);
            AddSprite(castle, "Gate", square, new Vector2(-1.0f, -0.6f), new Vector2(0.9f, 1.3f), C("#B04CFF"), 1);
            map.castle = castle;

            var flag = Child(root.transform, "SpawnFlag");
            flag.localPosition = new Vector2(-9.3f, 3.3f);
            AddSprite(flag, "Pole", square, new Vector2(0f, 0.2f), new Vector2(0.12f, 1.3f), C("#6B4A2B"), 0);
            AddSprite(flag, "Flag", triangle, new Vector2(0.36f, 0.6f), new Vector2(0.6f, 0.45f), C("#C0392B"), 1);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        internal static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        internal static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, Vector2 localPos, Vector2 size, Color color, int order)
        {
            var t = Child(parent, name);
            t.localPosition = localPos;
            t.localScale = new Vector3(size.x, size.y, 1f);
            var sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        // ---------- 씬 ----------

        internal static void MakeGameScene(StageData stage)
        {
            string path = SceneDir + "/Game.unity";
            if (File.Exists(path)) { Debug.Log("[Skeleton] Game 씬이 이미 있어 건너뜁니다"); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = MakeCamera(C("#2E4D2A"));
            cam.gameObject.AddComponent<CameraFit>();
            var lightGo = new GameObject("Global Light 2D");
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            var mapRoot = new GameObject("Map");
            var systems = new GameObject("Systems");
            var stageManager = systems.AddComponent<StageManager>();
            stageManager.defaultStage = stage;
            stageManager.mapRoot = mapRoot.transform;
            var click = systems.AddComponent<WorldClickInput>();
            click.cam = cam;

            MakeEventSystem();
            var canvas = MakeCanvas("HUD");
            var hud = canvas.gameObject.AddComponent<HudView>();
            Color barColor = C("#2A1E1E", 0.92f);
            Color buttonColor = C("#5A3A2E");

            // 상단 바: 성 체력 / 골드 / 장비 가방 / 웨이브 / 일시정지·배속
            var bar = Panel(canvas.transform, "TopBar", barColor);
            Anchor(bar, new(0f, 1f), new(1f, 1f), new(0.5f, 1f), Vector2.zero, new(0f, 56f));
            hud.castleText = Text(bar, "CastleHp", "성 20/20", 26, C("#FF9A8A"), TextAlignmentOptions.MidlineLeft);
            Anchor(hud.castleText.rectTransform, new(0f, 0f), new(0f, 1f), new(0f, 0.5f), new(20f, 0f), new(190f, 0f));
            hud.goldText = Text(bar, "Gold", "골드 250", 26, C("#FFD166"), TextAlignmentOptions.MidlineLeft);
            Anchor(hud.goldText.rectTransform, new(0f, 0f), new(0f, 1f), new(0f, 0.5f), new(220f, 0f), new(170f, 0f));
            hud.lootText = Text(bar, "Loot", "장비 0", 26, C("#A8D8FF"), TextAlignmentOptions.MidlineLeft);
            Anchor(hud.lootText.rectTransform, new(0f, 0f), new(0f, 1f), new(0f, 0.5f), new(400f, 0f), new(150f, 0f));
            hud.waveText = Text(bar, "Wave", "웨이브 0/5", 28, Color.white, TextAlignmentOptions.Center);
            Anchor(hud.waveText.rectTransform, new(0.5f, 0f), new(0.5f, 1f), new(0.5f, 0.5f), Vector2.zero, new(240f, 0f));

            hud.pauseButton = Button(bar, "Pause", "II", 24, buttonColor, out hud.pauseLabel, out _);
            Anchor((RectTransform)hud.pauseButton.transform, new(1f, 0.5f), new(1f, 0.5f), new(1f, 0.5f), new(-144f, 0f), new(64f, 42f));
            hud.speed1Button = Button(bar, "Speed1", "1x", 24, buttonColor, out _, out hud.speed1Background);
            Anchor((RectTransform)hud.speed1Button.transform, new(1f, 0.5f), new(1f, 0.5f), new(1f, 0.5f), new(-80f, 0f), new(56f, 42f));
            hud.speed2Button = Button(bar, "Speed2", "2x", 24, buttonColor, out _, out hud.speed2Background);
            Anchor((RectTransform)hud.speed2Button.transform, new(1f, 0.5f), new(1f, 0.5f), new(1f, 0.5f), new(-16f, 0f), new(56f, 42f));

            // 왼쪽 아래: 침공 시작
            hud.nextWaveButton = Button(canvas.transform, "NextWave", "침공 시작", 28, C("#7A2E2E"), out hud.nextWaveLabel, out _);
            Anchor((RectTransform)hud.nextWaveButton.transform, Vector2.zero, Vector2.zero, Vector2.zero, new(20f, 20f), new(240f, 60f));

            // 결과 화면 (처음엔 숨김)
            var dim = Panel(canvas.transform, "Result", new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim);
            var result = dim.gameObject.AddComponent<ResultPanel>();
            var box = Panel(dim, "Box", barColor);
            Anchor(box, new(0.5f, 0.5f), new(0.5f, 0.5f), new(0.5f, 0.5f), Vector2.zero, new(520f, 360f));
            result.titleText = Text(box, "Title", "방어 성공!", 44, C("#FFD166"), TextAlignmentOptions.Center);
            Anchor(result.titleText.rectTransform, new(0.5f, 1f), new(0.5f, 1f), new(0.5f, 1f), new(0f, -24f), new(480f, 60f));
            result.detailText = Text(box, "Detail", "", 26, Color.white, TextAlignmentOptions.Center);
            Anchor(result.detailText.rectTransform, new(0.5f, 0.5f), new(0.5f, 0.5f), new(0.5f, 0.5f), new(0f, 10f), new(480f, 130f));
            result.lobbyButton = Button(box, "LobbyButton", "로비로", 28, buttonColor, out _, out _);
            Anchor((RectTransform)result.lobbyButton.transform, new(0.5f, 0f), new(0.5f, 0f), new(0.5f, 0f), new(-115f, 28f), new(200f, 60f));
            result.retryButton = Button(box, "RetryButton", "다시 하기", 28, C("#7A2E2E"), out _, out _);
            Anchor((RectTransform)result.retryButton.transform, new(0.5f, 0f), new(0.5f, 0f), new(0.5f, 0f), new(115f, 28f), new(200f, 60f));
            hud.resultPanel = result;
            dim.gameObject.SetActive(false);

            EditorSceneManager.SaveScene(scene, path);
        }

        internal static void MakeLobbyScene(StageData stage)
        {
            string path = SceneDir + "/Lobby.unity";
            if (File.Exists(path)) { Debug.Log("[Skeleton] Lobby 씬이 이미 있어 건너뜁니다"); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            MakeCamera(C("#1E1428"));
            MakeEventSystem();
            var canvas = MakeCanvas("LobbyCanvas");
            var lobby = canvas.gameObject.AddComponent<LobbyUI>();
            lobby.stages = new[] { stage };

            Vector2 mid = new(0.5f, 0.5f);
            var title = Text(canvas.transform, "Title", "마왕성 방어전", 72, C("#FFD166"), TextAlignmentOptions.Center);
            Anchor(title.rectTransform, mid, mid, mid, new(0f, 170f), new(900f, 100f));
            var subtitle = Text(canvas.transform, "Subtitle", "Demon Castle Defense", 28, C("#C9B8E8"), TextAlignmentOptions.Center);
            Anchor(subtitle.rectTransform, mid, mid, mid, new(0f, 100f), new(900f, 40f));

            lobby.startButton = Button(canvas.transform, "StartButton", "스테이지 1 시작", 34, C("#7A2E2E"), out _, out _);
            Anchor((RectTransform)lobby.startButton.transform, mid, mid, mid, new(0f, -10f), new(360f, 84f));
            lobby.infoText = Text(canvas.transform, "Info", "", 24, C("#E0D6C8"), TextAlignmentOptions.Center);
            Anchor(lobby.infoText.rectTransform, mid, mid, mid, new(0f, -100f), new(900f, 40f));
            lobby.versionText = Text(canvas.transform, "Version", "v", 20, C("#8A7F99"), TextAlignmentOptions.BottomRight);
            Anchor(lobby.versionText.rectTransform, new(1f, 0f), new(1f, 0f), new(1f, 0f), new(-16f, 12f), new(200f, 30f));

            EditorSceneManager.SaveScene(scene, path);
        }

        internal static void RemoveSampleScene()
        {
            const string sample = "Assets/Scenes/SampleScene.unity";
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(sample) != null) AssetDatabase.DeleteAsset(sample);
            if (AssetDatabase.IsValidFolder("Assets/Scenes") && AssetDatabase.FindAssets("", new[] { "Assets/Scenes" }).Length == 0)
                AssetDatabase.DeleteAsset("Assets/Scenes");
        }

        internal static Camera MakeCamera(Color background)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.625f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            go.AddComponent<UniversalAdditionalCameraData>();
            go.AddComponent<AudioListener>();
            return cam;
        }

        internal static void MakeEventSystem()
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        internal static Canvas MakeCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        // ---------- UI 도우미 ----------

        internal static RectTransform UIObject(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static RectTransform Panel(Transform parent, string name, Color color)
        {
            var rt = UIObject(parent, name);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = uiSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            return rt;
        }

        internal static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions alignment)
        {
            var rt = UIObject(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = alignment;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        internal static Button Button(Transform parent, string name, string label, float size, Color color, out TMP_Text labelText, out Image background)
        {
            var rt = Panel(parent, name, color);
            background = rt.GetComponent<Image>();
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            var text = Text(rt, "Label", label, size, Color.white, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            labelText = text;
            return button;
        }

        internal static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        internal static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
