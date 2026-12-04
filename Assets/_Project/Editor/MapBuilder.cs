using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 스테이지 1 배경 맵 (배경 v2: 돌 원 없는 풀밭).
    //   - Art/Maps/Stage01_Background.png (1920x1080, 원본에서 16:9로 자르고 줄임)를 화면 20x11.25칸에 깐다.
    //   - 흙길 2개(위 굴/아래 굴 → 성 앞에서 합쳐짐) = 인간 경로, 성문 = 도착점 (그림에서 자동으로 찾은 좌표)
    //   - 타워 자리: 예전 배경에서 오려 낸 돌 원(Art/Maps/Slot_StoneCircle.png)을 임시 표시로 쓴다.
    //
    // 타워 자리 옮기기: Stage01_Map 프리팹을 열고 Slots 아래 Slot01~ 을 이동 도구(W)로 끌면 된다.
    //   복제(Ctrl+D)로 늘리거나 지워도 StageMap이 자식 슬롯을 자동으로 모은다. 선택하면 궁수 사거리 원이 보인다.
    //   "배경 맵 적용"은 옮긴 자리를 건드리지 않고, "타워 자리 기본 배치로 되돌리기"만 아래 기본 좌표로 되돌린다.
    // 배치: -executeMethod DemonCastle.EditorTools.MapBuilder.BuildAndResetSlots
    //
    // 새 화풍 테스트 배경(넓은 1갈래 U자 길): "배경 맵 적용 (테스트: 넓은 1갈래 길)" / -executeMethod ...MapBuilder.BuildTest
    // 새 화풍 예시 배경(숲 4갈래): "배경 맵 적용 (새 화풍 예시: 숲 4갈래)" / -executeMethod ...MapBuilder.BuildForest4
    //   타워 자리는 각 배경 좌표로 옮겨지고 개수도 맞춘다. 원래 배경으로 돌아갈 때는 "타워 자리 기본 배치로 되돌리기"를 쓴다.
    public static class MapBuilder
    {
        const string BackgroundPath = "Assets/_Project/Art/Maps/Stage01_Background.png";
        const string TestBackgroundPath = "Assets/_Project/Art/Maps/StageTest_Background.png";   // 1672x941 원본을 1920x1080으로 확대
        const string Forest4BackgroundPath = "Assets/_Project/Art/Maps/StageForest4_Background.png";   // 2752x1536 원본을 1920x1080으로 줄이고 워터마크 제거
        const string SlotMarkerPath = "Assets/_Project/Art/Maps/Slot_StoneCircle.png";
        const string MapPrefab = "Assets/_Project/Prefabs/Stage01_Map.prefab";
        const string StagePath = "Assets/_Project/Data/Stages/Stage_01.asset";
        const float BackgroundPpu = 1920f / 20f;    // 그림 가로 = 화면 20칸
        const float SlotMarkerPpu = 1672f / 20f;    // 돌 원은 예전 배경(1672px = 20칸) 크기 그대로
        const float RouteWidth = 0.8f;              // 흙길 폭 (칸)

        static readonly Vector2[] TopRoute =
        {
            new(-8.67f, 3.15f), new(-8.42f, 2.15f), new(-7.17f, 1.85f), new(-6f, 1.13f), new(-5.33f, 0.93f), new(-4.58f, 1.02f),
            new(-3.12f, 1.79f), new(-2.38f, 1.93f), new(-1.83f, 1.88f), new(-1.33f, 1.73f), new(-1f, 1.55f), new(0.04f, 0.79f),
            new(0.62f, 0.63f), new(0.96f, 0.63f), new(1.46f, 0.76f), new(2.83f, 1.42f), new(3.25f, 1.51f), new(3.67f, 1.52f),
            new(4.12f, 1.44f), new(4.62f, 1.24f), new(5.96f, 0.36f), new(6.46f, 0.11f), new(7.08f, -0.37f), new(7.33f, -0.42f),
            new(8f, -0.28f), new(8.62f, -0.26f), new(9.02f, 0.73f),
        };

        static readonly Vector2[] BottomRoute =
        {
            new(-7.65f, -1.9f), new(-7.46f, -2.69f), new(-6.75f, -2.75f), new(-6.08f, -2.73f), new(-5.12f, -2.53f), new(-4.04f, -2.17f),
            new(-2.92f, -1.61f), new(-1.92f, -1.43f), new(-0.96f, -1.58f), new(0.46f, -2.34f), new(1.12f, -2.56f), new(1.88f, -2.63f),
            new(3.12f, -2.5f), new(3.75f, -2.37f), new(4.21f, -2.18f), new(5.67f, -1.08f), new(6.46f, -0.85f), new(7.08f, -0.37f),
            new(7.33f, -0.42f), new(8f, -0.28f), new(8.62f, -0.26f), new(9.02f, 0.73f),
        };

        // 기본 타워 자리: 두 길의 양쪽에 고르게, 길 중심에서 1.05~1.3칸 (풀밭 위, 서로 겹치지 않게)
        static readonly Vector2[] DefaultSlots =
        {
            new(-5.5f, 2.2f), new(0.4f, 1.9f), new(6f, 1.6f),                           // 위 길 바깥쪽
            new(-7.3f, 0.7f), new(-3.2f, 0.5f), new(3.4f, 0.3f),                        // 위 길 안쪽
            new(-5.2f, -1.3f), new(1f, -1.4f), new(-0.8f, -0.2f),                       // 아래 길 안쪽, 두 길 사이 가운데
            new(-1.9f, -2.7f), new(3.5f, -3.5f), new(7.7f, -1.6f),                      // 아래 길 바깥쪽, 합류 지점
        };

        static readonly Vector2 CastleGate = new(9.02f, 0.73f);

        // ---------- 테스트 배경: 위쪽 숲에서 내려와 왼쪽에서 U자로 돌아 오른쪽 성문으로 (길 폭 약 1.7칸) ----------
        static readonly Vector2[] TestRoute =
        {
            new(-1.91f, 6.1f), new(-2.01f, 4.68f), new(-2.17f, 3.97f), new(-2.32f, 3.57f), new(-2.7f, 3.05f), new(-3.31f, 2.6f),
            new(-3.88f, 2.33f), new(-4.76f, 1.99f), new(-5.08f, 1.96f), new(-5.76f, 1.65f), new(-6.62f, 1.06f), new(-7.27f, 0.24f),
            new(-7.61f, -0.64f), new(-7.65f, -1.07f), new(-7.57f, -1.51f), new(-7.16f, -2.17f), new(-6.71f, -2.48f), new(-5.83f, -2.84f),
            new(-4.78f, -2.98f), new(-2.16f, -2.86f), new(-0.01f, -2.42f), new(2.8f, -2.06f), new(5.23f, -1.41f), new(7.32f, -1.28f),
            new(8.5f, -0.86f),
        };

        // U자 안쪽 6곳(두 구간을 함께 맡음) + 아래 길 바깥 4곳 + 위 길 양옆 2곳
        static readonly Vector2[] TestSlots =
        {
            new(-4.84f, 0.47f), new(-2.66f, -0.94f), new(-3.1f, 0.95f), new(0.94f, -0.86f), new(4.84f, -0.39f), new(5.63f, 0.94f),
            new(-1.88f, -4.38f), new(1.25f, -4.22f), new(5.63f, -3.13f), new(7.34f, -2.42f),
            new(0f, 4.14f), new(-4.84f, 3.44f),
        };

        static readonly Vector2 TestGate = new(8.5f, -0.86f);

        // ---------- 숲 4갈래 배경 (새 화풍 예시): 왼쪽 위·위·다리·아래 4곳에서 들어와 두 번 합쳐진 뒤 오른쪽 성문으로 ----------
        //   길 폭 약 0.8칸. 좌표는 그림의 흙길 가운데를 자동으로 따라가서 뽑았다 (화면 밖 시작점 포함).
        static readonly Vector2[] ForestTail =
        {
            new(3.8f, 0f), new(4.79f, 0.14f), new(5.62f, 0.18f), new(6.04f, 0.09f), new(8.8f, -0.05f),
        };

        static readonly Vector2[] ForestUpper =     // 왼쪽 위 길·위 길이 합쳐진 뒤 성 앞 합류점까지
        {
            new(-3.25f, 2.17f), new(-2.92f, 1.91f), new(-2.08f, 1.7f), new(-1.25f, 1.69f), new(0f, 1.8f), new(1.67f, 1.57f),
            new(2.5f, 1.25f), new(2.92f, 0.93f),
        };

        static readonly Vector2[] ForestLower =     // 다리 길·아래 길이 합쳐진 뒤 성 앞 합류점까지
        {
            new(-2.54f, -1.54f), new(-1.88f, -1.2f), new(-1.46f, -1.16f), new(0.21f, -1.39f), new(1.46f, -1.39f), new(1.88f, -1.32f),
            new(2.71f, -1.12f), new(3.12f, -0.9f),
        };

        static readonly Vector2[] ForestLeftIn =
        {
            new(-10.31f, 3.14f), new(-7.08f, 2.98f), new(-6.67f, 2.9f), new(-5.42f, 2.39f), new(-4.58f, 2.38f),
        };

        static readonly Vector2[] ForestTopIn =
        {
            new(-3.33f, 5.94f), new(-3.25f, 5.31f), new(-2.71f, 4.06f), new(-2.79f, 3.44f), new(-3.2f, 2.81f),
        };

        static readonly Vector2[] ForestBridgeIn =  // 화면 왼쪽 → 다리 위 → 다리 끝에서 오른쪽 위로
        {
            new(-10.31f, -3.35f), new(-9.84f, -3.28f), new(-9.06f, -2.6f), new(-8.12f, -2.21f), new(-7.34f, -2.06f), new(-7.08f, -2.13f),
            new(-6.67f, -2.04f), new(-5.42f, -1.54f), new(-4.17f, -1.46f), new(-3.33f, -1.65f),
        };

        static readonly Vector2[] ForestBottomIn =
        {
            new(-1.92f, -5.94f), new(-1.97f, -5.3f), new(-1.7f, -4.36f), new(-1.67f, -3.74f), new(-1.87f, -3.11f), new(-2.05f, -2.8f),
            new(-2.24f, -2.49f), new(-2.59f, -2.18f),
        };

        // 숲 사이 빈 풀밭 13곳: 위쪽 길들 사이 4 + 가운데 4 + 아래쪽 4 + 성 앞 1
        static readonly Vector2[] ForestSlots =
        {
            new(-4.22f, 3.67f), new(-1.02f, 2.58f), new(1.25f, 2.73f), new(3.44f, 1.88f),
            new(-5.94f, 0.39f), new(-2.66f, -0.39f), new(2.69f, -0.03f), new(-7.03f, -0.86f),
            new(-5.31f, -2.27f), new(-0.23f, -2.5f), new(2.27f, -2.5f), new(4.45f, -1.02f),
            new(5.63f, 1.02f),
        };

        static readonly Vector2 ForestGate = new(8.8f, -0.05f);

        enum Layout { Stage1, Test, Forest4 }

        [MenuItem("Tools/배경 맵 적용 (스테이지 1)")]
        public static void Build() => Apply(false, Layout.Stage1);

        [MenuItem("Tools/타워 자리 기본 배치로 되돌리기")]
        public static void ResetSlots() => Apply(true, Layout.Stage1);

        public static void BuildAndResetSlots() => Apply(true, Layout.Stage1);

        [MenuItem("Tools/배경 맵 적용 (테스트: 넓은 1갈래 길)")]
        public static void BuildTest() => Apply(true, Layout.Test);

        [MenuItem("Tools/배경 맵 적용 (새 화풍 예시: 숲 4갈래)")]
        public static void BuildForest4() => Apply(true, Layout.Forest4);

        static void Apply(bool resetSlots, Layout layout)
        {
            string path = layout == Layout.Test ? TestBackgroundPath : layout == Layout.Forest4 ? Forest4BackgroundPath : BackgroundPath;
            Sprite background = ImportSprite(path, BackgroundPpu, 2048);
            Sprite marker = ImportSprite(SlotMarkerPath, SlotMarkerPpu, 256);
            UpdateMap(background, marker, resetSlots, layout);
            AssignWaveRoutes(layout);
            AssetDatabase.SaveAssets();
            Debug.Log("[Map] 배경 맵 적용 완료 (" + layout + ")" + (resetSlots ? " (타워 자리 기본 배치)" : ""));
        }

        static Vector2[] Join(params Vector2[][] parts)
        {
            var all = new List<Vector2>();
            foreach (Vector2[] p in parts) all.AddRange(p);
            return all.ToArray();
        }

        static Sprite ImportSprite(string path, float ppu, int maxSize)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = maxSize;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void UpdateMap(Sprite background, Sprite marker, bool resetSlots, Layout layout)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(MapPrefab);
            var map = root.GetComponent<StageMap>();

            // 배경: 그림 + 화면비가 달라 가장자리가 보일 때를 위한 어두운 숲색 바탕
            Transform fill = root.transform.Find("BackgroundFill") ?? root.transform.Find("Background");
            fill.name = "BackgroundFill";
            fill.GetComponent<SpriteRenderer>().color = SB.C("#1C3320");
            fill.GetComponent<SpriteRenderer>().sortingOrder = -101;
            Transform art = root.transform.Find("BackgroundArt");
            if (art == null) art = SB.AddSprite(root.transform, "BackgroundArt", background, Vector2.zero, Vector2.one, Color.white, -100).transform;
            art.GetComponent<SpriteRenderer>().sprite = background;

            // 기본 도형 길·성·깃발 그림은 끄고 위치만 쓴다
            SetActive(root.transform, "PathVisual", false);
            SetActive(root.transform, "SpawnFlag", false);
            Transform castle = root.transform.Find("Castle");
            castle.localPosition = layout == Layout.Test ? TestGate : layout == Layout.Forest4 ? ForestGate : CastleGate;
            foreach (Transform child in castle) child.gameObject.SetActive(false);

            // 길: 스테이지 1 = 2개, 테스트 = 1개, 숲 = 4개. 이번 배치에 없는 길 오브젝트는 지운다.
            Transform oldRoute = root.transform.Find("Route");
            if (oldRoute) oldRoute.name = "Route1_Top";
            Transform t = root.transform;
            map.routes = layout switch
            {
                Layout.Test => new[] { MakeRoute(t, "Route1_Top", TestRoute) },
                Layout.Forest4 => new[]
                {
                    MakeRoute(t, "Route1_Left", Join(ForestLeftIn, ForestUpper, ForestTail)),
                    MakeRoute(t, "Route2_Top", Join(ForestTopIn, ForestUpper, ForestTail)),
                    MakeRoute(t, "Route3_Bridge", Join(ForestBridgeIn, ForestLower, ForestTail)),
                    MakeRoute(t, "Route4_Bottom", Join(ForestBottomIn, ForestLower, ForestTail)),
                },
                _ => new[] { MakeRoute(t, "Route1_Top", TopRoute), MakeRoute(t, "Route2_Bottom", BottomRoute) },
            };
            foreach (PathRoute r in root.GetComponentsInChildren<PathRoute>(true))
                if (System.Array.IndexOf(map.routes, r) < 0) Object.DestroyImmediate(r.gameObject);

            // 타워 자리: 돌 원 표시 + 마우스를 올리면 밝아지는 테두리
            Vector2[] defaults = layout == Layout.Test ? TestSlots : layout == Layout.Forest4 ? ForestSlots : DefaultSlots;
            BuildSlot[] slots = root.GetComponentsInChildren<BuildSlot>(true);
            if (resetSlots && slots.Length > 0)
            {
                // 자리 수를 기본 좌표 수에 맞춘다 (모자라면 마지막 자리를 복제, 남으면 지움)
                Transform parent = slots[0].transform.parent;
                for (int i = slots.Length; i < defaults.Length; i++)
                {
                    GameObject copy = Object.Instantiate(slots[slots.Length - 1].gameObject, parent);
                    copy.name = "Slot" + (i + 1).ToString("00");
                }
                for (int i = defaults.Length; i < slots.Length; i++) Object.DestroyImmediate(slots[i].gameObject);
                slots = root.GetComponentsInChildren<BuildSlot>(true);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                BuildSlot slot = slots[i];
                if (resetSlots && i < defaults.Length) slot.transform.localPosition = defaults[i];

                Transform baseT = slot.transform.Find("Base");
                if (baseT)
                {
                    baseT.gameObject.SetActive(true);
                    var sr = baseT.GetComponent<SpriteRenderer>();
                    sr.sprite = marker;
                    sr.color = Color.white;
                    sr.sortingOrder = -20;
                    baseT.localScale = Vector3.one;
                    baseT.localPosition = Vector3.zero;
                }
                if (slot.ring)
                {
                    slot.ring.transform.localScale = new Vector3(1.18f, 0.7f, 1f);
                    slot.idleColor = new Color(1f, 0.85f, 0.4f, 0f);
                    slot.hoverColor = new Color(1f, 0.88f, 0.45f, 0.9f);
                    slot.selectedColor = new Color(1f, 0.95f, 0.6f, 1f);
                    slot.ring.color = slot.idleColor;
                }
                slot.GetComponent<CircleCollider2D>().radius = 0.5f;
            }
            map.slots = slots;

            PrefabUtility.SaveAsPrefabAsset(root, MapPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void SetActive(Transform parent, string name, bool active)
        {
            Transform t = parent.Find(name);
            if (t) t.gameObject.SetActive(active);
        }

        static PathRoute MakeRoute(Transform root, string name, Vector2[] points)
        {
            Transform t = root.Find(name);
            if (t == null) t = SB.Child(root, name);
            for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);

            var route = t.GetComponent<PathRoute>();
            if (route == null) route = t.gameObject.AddComponent<PathRoute>();
            route.width = RouteWidth;
            route.points = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                Transform p = SB.Child(t, "P" + i.ToString("00"));
                p.localPosition = points[i];
                route.points[i] = p;
            }
            return route;
        }

        // 웨이브 1 = 위 굴, 2 = 아래 굴, 3부터 양쪽 (-1 = 한 명씩 번갈아). 테스트 배경은 길이 하나라 모두 0.
        // 숲 4갈래: 1 = 왼쪽 위, 2 = 위·다리, 3 = 4갈래 번갈아 + 아래, 4부터 4갈래 번갈아.
        static void AssignWaveRoutes(Layout layout)
        {
            var stage = AssetDatabase.LoadAssetAtPath<StageData>(StagePath);
            if (stage == null) { Debug.LogError("[Map] Stage_01이 없습니다"); return; }
            var plan = layout == Layout.Forest4
                ? new List<int[]>
                {
                    new[] { 0 },
                    new[] { 1, 2 },
                    new[] { -1, 3 },
                    new[] { -1, -1, -1 },
                    new[] { -1, -1, -1 },
                }
                : new List<int[]>
                {
                    new[] { 0 },
                    new[] { 1, 1 },
                    new[] { -1, 0 },
                    new[] { -1, 1, 0 },
                    new[] { -1, -1, -1 },
                };
            for (int w = 0; w < stage.waves.Count; w++)
            {
                int[] routes = layout == Layout.Test ? new[] { 0 } : w < plan.Count ? plan[w] : new[] { -1 };
                List<SpawnGroup> groups = stage.waves[w].groups;
                for (int g = 0; g < groups.Count; g++) groups[g].route = routes[Mathf.Min(g, routes.Length - 1)];
            }
            EditorUtility.SetDirty(stage);
        }
    }
}
