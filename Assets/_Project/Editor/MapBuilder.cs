using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 스테이지 1 배경 그림 적용 (임시 버전).
    //   - Art/Maps/Stage01_Background.png (1664x936, 원본에서 16:9로 가장자리만 자름)를 화면 20x11.25칸에 깐다.
    //   - 그림 속 돌 원 12개 = 타워 자리, 흙길 2개(위 굴/아래 굴 → 성 앞에서 합쳐짐) = 인간 경로, 성문 = 도착점.
    //   - 좌표는 배경 그림에서 자동으로 찾은 값 (scratchpad map_analyze.ps1 결과).
    //   - 웨이브마다 나오는 굴: 1 = 위, 2 = 아래, 3부터 양쪽.
    // 메뉴: Tools > 배경 맵 적용 (스테이지 1)
    // 배치: -executeMethod DemonCastle.EditorTools.MapBuilder.Build
    public static class MapBuilder
    {
        const string BackgroundPath = "Assets/_Project/Art/Maps/Stage01_Background.png";
        const string MapPrefab = "Assets/_Project/Prefabs/Stage01_Map.prefab";
        const string StagePath = "Assets/_Project/Data/Stages/Stage_01.asset";
        const float BackgroundPpu = 1664f / 20f;   // 그림 가로 = 화면 20칸
        const float RouteWidth = 0.85f;            // 흙길 폭 (칸)

        static readonly Vector2[] TopRoute =
        {
            new(-8.8f, 2.84f), new(-8.53f, 2.43f), new(-8.56f, 2.17f), new(-7.21f, 1.88f), new(-5.91f, 1.12f), new(-5.34f, 0.95f),
            new(-4.52f, 1.05f), new(-3.17f, 1.76f), new(-2.26f, 1.93f), new(-1.78f, 1.87f), new(-1.3f, 1.71f), new(0f, 0.83f),
            new(0.62f, 0.67f), new(1.39f, 0.77f), new(2.4f, 1.28f), new(2.98f, 1.48f), new(3.41f, 1.54f), new(3.99f, 1.48f),
            new(4.71f, 1.17f), new(6.35f, 0.17f), new(7.07f, -0.38f), new(8.65f, -0.18f), new(8.99f, 0.19f), new(9.11f, 0.48f),
        };

        static readonly Vector2[] BottomRoute =
        {
            new(-7.66f, -1.89f), new(-7.43f, -2.36f), new(-7.45f, -2.65f), new(-6.25f, -2.68f), new(-5.29f, -2.53f), new(-4.38f, -2.26f),
            new(-2.74f, -1.51f), new(-1.83f, -1.38f), new(-0.91f, -1.57f), new(0.53f, -2.32f), new(0.96f, -2.47f), new(1.83f, -2.56f),
            new(2.84f, -2.49f), new(4.04f, -2.19f), new(4.52f, -1.9f), new(5.48f, -1.13f), new(6.35f, -0.81f), new(7.07f, -0.38f),
            new(8.65f, -0.18f), new(8.99f, 0.19f), new(9.11f, 0.48f),
        };

        // 돌 원 가운데 (그림 위쪽 줄부터)
        static readonly Vector2[] Slots =
        {
            new(-1.97f, 2.72f), new(-5.44f, 2.07f), new(1.12f, 1.86f), new(5.53f, 2.03f), new(-1.25f, 0.01f), new(-4.63f, -0.7f),
            new(3.32f, -0.29f), new(1.5f, -1.41f), new(-1.74f, -2.54f), new(6.33f, -2.27f), new(-4.01f, -3.14f), new(2.36f, -3.32f),
        };

        static readonly Vector2 CastleGate = new(9.11f, 0.48f);

        [MenuItem("Tools/배경 맵 적용 (스테이지 1)")]
        public static void Build()
        {
            Sprite background = ImportBackground();
            UpdateMap(background);
            AssignWaveRoutes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Map] 배경 맵 적용 완료");
        }

        static Sprite ImportBackground()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(BackgroundPath);
            if (importer == null) { AssetDatabase.ImportAsset(BackgroundPath); importer = (TextureImporter)AssetImporter.GetAtPath(BackgroundPath); }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = BackgroundPpu;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        }

        static void UpdateMap(Sprite background)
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

            // 타워 자리 = 돌 원. 기본 원판은 끄고, 테두리는 마우스를 올렸을 때만 보이게
            for (int i = 0; i < map.slots.Length && i < Slots.Length; i++)
            {
                BuildSlot slot = map.slots[i];
                slot.transform.localPosition = Slots[i];
                SetActive(slot.transform, "Base", false);
                if (slot.ring)
                {
                    slot.ring.transform.localScale = new Vector3(1.08f, 0.62f, 1f);
                    slot.idleColor = new Color(1f, 0.85f, 0.4f, 0f);
                    slot.hoverColor = new Color(1f, 0.88f, 0.45f, 0.9f);
                    slot.selectedColor = new Color(1f, 0.95f, 0.6f, 1f);
                    slot.ring.color = slot.idleColor;
                }
                slot.GetComponent<CircleCollider2D>().radius = 0.5f;
            }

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
