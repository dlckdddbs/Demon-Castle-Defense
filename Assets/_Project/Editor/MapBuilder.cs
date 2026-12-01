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
    public static class MapBuilder
    {
        const string BackgroundPath = "Assets/_Project/Art/Maps/Stage01_Background.png";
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

        [MenuItem("Tools/배경 맵 적용 (스테이지 1)")]
        public static void Build() => Apply(false);

        [MenuItem("Tools/타워 자리 기본 배치로 되돌리기")]
        public static void ResetSlots() => Apply(true);

        public static void BuildAndResetSlots() => Apply(true);

        static void Apply(bool resetSlots)
        {
            Sprite background = ImportSprite(BackgroundPath, BackgroundPpu, 2048);
            Sprite marker = ImportSprite(SlotMarkerPath, SlotMarkerPpu, 256);
            UpdateMap(background, marker, resetSlots);
            AssignWaveRoutes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Map] 배경 맵 적용 완료" + (resetSlots ? " (타워 자리 기본 배치)" : ""));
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

        static void UpdateMap(Sprite background, Sprite marker, bool resetSlots)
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
            castle.localPosition = CastleGate;
            foreach (Transform child in castle) child.gameObject.SetActive(false);

            // 길 2개
            Transform oldRoute = root.transform.Find("Route");
            if (oldRoute) oldRoute.name = "Route1_Top";
            map.routes = new[]
            {
                MakeRoute(root.transform, "Route1_Top", TopRoute),
                MakeRoute(root.transform, "Route2_Bottom", BottomRoute),
            };

            // 타워 자리: 돌 원 표시 + 마우스를 올리면 밝아지는 테두리
            BuildSlot[] slots = root.GetComponentsInChildren<BuildSlot>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                BuildSlot slot = slots[i];
                if (resetSlots && i < DefaultSlots.Length) slot.transform.localPosition = DefaultSlots[i];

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

        // 웨이브 1 = 위 굴, 2 = 아래 굴, 3부터 양쪽 (-1 = 한 명씩 번갈아)
        static void AssignWaveRoutes()
        {
            var stage = AssetDatabase.LoadAssetAtPath<StageData>(StagePath);
            if (stage == null) { Debug.LogError("[Map] Stage_01이 없습니다"); return; }
            var plan = new List<int[]>
            {
                new[] { 0 },
                new[] { 1, 1 },
                new[] { -1, 0 },
                new[] { -1, 1, 0 },
                new[] { -1, -1, -1 },
            };
            for (int w = 0; w < stage.waves.Count; w++)
            {
                int[] routes = w < plan.Count ? plan[w] : new[] { -1 };
                List<SpawnGroup> groups = stage.waves[w].groups;
                for (int g = 0; g < groups.Count; g++) groups[g].route = routes[Mathf.Min(g, routes.Length - 1)];
            }
            EditorUtility.SetDirty(stage);
        }
    }
}
