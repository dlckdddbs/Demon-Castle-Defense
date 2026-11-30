using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 1단계에 필요한 프리팹을 만들고 Game 씬에 연결한다. 이미 있는 프리팹·UI는 다시 만들지 않는다.
    // 메뉴: Tools > 1단계 적용 (인간·웨이브) / Tools > 1단계 적용 (건설·궁수)
    // 배치: -executeMethod DemonCastle.EditorTools.Phase1Builder.Build / .BuildCombat
    public static class Phase1Builder
    {
        const string PrefabDir = "Assets/_Project/Prefabs";
        const string HumanPrefabPath = PrefabDir + "/Human.prefab";
        const string ArrowPrefabPath = PrefabDir + "/Arrow.prefab";
        const string FloatingTextPath = PrefabDir + "/FloatingText.prefab";
        const string ArcherPrefabPath = PrefabDir + "/Towers/Tower_SkeletonArcher.prefab";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";
        const string OutlineMaterialPath = "Assets/_Project/Fonts/Jua/Jua-Regular UI SDF Outline.mat";

        // ---------- ①② 인간·웨이브 ----------

        [MenuItem("Tools/1단계 적용 (인간·웨이브)")]
        public static void Build()
        {
            SB.MakeSprites();
            HumanUnit human = MakeHumanPrefab();

            var shieldman = AssetDatabase.LoadAssetAtPath<HumanData>("Assets/_Project/Data/Humans/Human_Shieldman.asset");
            if (shieldman != null && Mathf.Approximately(shieldman.placeholderSize, 0.5f))
            {
                shieldman.placeholderSize = 0.62f;   // 방패병은 조금 크게
                EditorUtility.SetDirty(shieldman);
            }
            AssetDatabase.SaveAssets();

            EditGameScene(scene =>
            {
                var stage = FindInScene<StageManager>(scene);
                if (stage) { stage.humanPrefab = human; EditorUtility.SetDirty(stage); }
            });
            Debug.Log("[Phase1] 인간 프리팹과 Game 씬 연결 완료");
        }

        static HumanUnit MakeHumanPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<HumanUnit>(HumanPrefabPath);
            if (existing != null) return existing;

            var root = new GameObject("Human");
            var unit = root.AddComponent<HumanUnit>();
            unit.body = SB.AddSprite(root.transform, "Body", SB.circle, Vector2.zero, new Vector2(0.5f, 0.5f), Color.white, 0);

            var bar = SB.Child(root.transform, "HpBar");
            bar.localPosition = new Vector3(0f, 0.4f, 0f);
            SB.AddSprite(bar, "Back", SB.square, Vector2.zero, new Vector2(unit.hpBarWidth + 0.04f, 0.1f), new Color(0.17f, 0.1f, 0.1f), 50);
            var fill = SB.AddSprite(bar, "Fill", SB.square, Vector2.zero, new Vector2(unit.hpBarWidth, 0.07f), new Color(0.88f, 0.28f, 0.24f), 51);
            unit.hpBar = bar;
            unit.hpFill = fill.transform;

            return SavePrefab(root, HumanPrefabPath).GetComponent<HumanUnit>();
        }

        // ---------- ③④⑤ 건설 메뉴·해골 궁수·처치 골드 ----------

        [MenuItem("Tools/1단계 적용 (건설·궁수)")]
        public static void BuildCombat()
        {
            SB.MakeSprites();
            SB.SetupFont();
            Sprite rangeRing = SB.MakeSprite("RangeRing", 256, (x, y, s) =>
            {
                float d = SB.Dist(x, y, s);
                return d <= s * 0.5f && d >= s * 0.5f - 4f;
            });
            SB.EnsureFolder(PrefabDir + "/Towers");

            Projectile arrow = MakeArrowPrefab();
            ArcherTower archer = MakeArcherPrefab(arrow);
            FloatingText popup = MakeFloatingTextPrefab();

            var archerData = AssetDatabase.LoadAssetAtPath<TowerData>("Assets/_Project/Data/Towers/Tower_SkeletonArcher.asset");
            if (archerData != null && archerData.prefab == null)
            {
                archerData.prefab = archer;
                EditorUtility.SetDirty(archerData);
            }
            AssetDatabase.SaveAssets();

            EditGameScene(scene =>
            {
                var stage = FindInScene<StageManager>(scene);
                var hud = FindInScene<HudView>(scene);
                if (stage == null || hud == null) { Debug.LogError("[Phase1] Game 씬에 StageManager나 HUD가 없습니다"); return; }

                stage.floatingTextPrefab = popup;
                EditorUtility.SetDirty(stage);

                BuildMenuView menu = FindInScene<BuildMenuView>(scene);
                if (menu == null) menu = MakeBuildMenu(hud.transform);

                var controller = stage.GetComponent<BuildController>();
                if (controller == null) controller = stage.gameObject.AddComponent<BuildController>();
                controller.input = stage.GetComponent<WorldClickInput>();
                controller.menu = menu;
                controller.rangeFillSprite = SB.circle;
                controller.rangeRingSprite = rangeRing;
                EditorUtility.SetDirty(controller);
            });
            Debug.Log("[Phase1] 건설 메뉴, 해골 궁수, 처치 골드 연결 완료");
        }

        static Projectile MakeArrowPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Projectile>(ArrowPrefabPath);
            if (existing != null) return existing;

            var root = new GameObject("Arrow");
            root.AddComponent<Projectile>();
            Color shaft = SB.C("#EADBB5");
            SB.AddSprite(root.transform, "Shaft", SB.square, new Vector2(-0.06f, 0f), new Vector2(0.34f, 0.05f), shaft, 40);
            SB.AddSprite(root.transform, "Head", SB.triangle, new Vector2(0.15f, 0f), new Vector2(0.12f, 0.12f), shaft, 41);
            return SavePrefab(root, ArrowPrefabPath).GetComponent<Projectile>();
        }

        static ArcherTower MakeArcherPrefab(Projectile arrow)
        {
            var existing = AssetDatabase.LoadAssetAtPath<ArcherTower>(ArcherPrefabPath);
            if (existing != null) return existing;

            var root = new GameObject("Tower_SkeletonArcher");
            var tower = root.AddComponent<ArcherTower>();
            SB.AddSprite(root.transform, "Pedestal", SB.square, new Vector2(0f, -0.24f), new Vector2(0.95f, 0.42f), SB.C("#5C5248"), 0);
            SB.AddSprite(root.transform, "Body", SB.circle, new Vector2(0f, 0.12f), new Vector2(0.6f, 0.6f), SB.C("#E8E2D0"), 1);
            SB.AddSprite(root.transform, "EyeL", SB.square, new Vector2(-0.1f, 0.18f), new Vector2(0.08f, 0.1f), SB.C("#2A1E1E"), 2);
            SB.AddSprite(root.transform, "EyeR", SB.square, new Vector2(0.1f, 0.18f), new Vector2(0.08f, 0.1f), SB.C("#2A1E1E"), 2);

            var aim = SB.Child(root.transform, "Aim");
            aim.localPosition = new Vector2(0f, 0.12f);
            SB.AddSprite(aim, "Bow", SB.triangle, new Vector2(0.36f, 0f), new Vector2(0.26f, 0.34f), SB.C("#6B4423"), 3);
            var muzzle = SB.Child(aim, "Muzzle");
            muzzle.localPosition = new Vector2(0.45f, 0f);

            tower.aim = aim;
            tower.muzzle = muzzle;
            tower.arrowPrefab = arrow;
            return SavePrefab(root, ArcherPrefabPath).GetComponent<ArcherTower>();
        }

        static FloatingText MakeFloatingTextPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<FloatingText>(FloatingTextPath);
            if (existing != null) return existing;

            var root = new GameObject("FloatingText");
            var tmp = root.AddComponent<TextMeshPro>();
            if (SB.font != null) tmp.font = SB.font;
            var outline = AssetDatabase.LoadAssetAtPath<Material>(OutlineMaterialPath);
            if (outline != null) tmp.fontSharedMaterial = outline;
            tmp.text = "+5";
            tmp.fontSize = 4f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.sortingOrder = 60;
            tmp.rectTransform.sizeDelta = new Vector2(2f, 0.6f);
            var popup = root.AddComponent<FloatingText>();
            popup.text = tmp;
            return SavePrefab(root, FloatingTextPath).GetComponent<FloatingText>();
        }

        // 원형 메뉴: 위 하나, 왼쪽 아래 하나, 오른쪽 아래 하나
        static BuildMenuView MakeBuildMenu(Transform canvas)
        {
            var holder = SB.UIObject(canvas, "BuildMenu");
            SB.Stretch(holder);
            var result = canvas.Find("Result");
            if (result) holder.SetSiblingIndex(result.GetSiblingIndex());   // 결과 화면보다 아래에 그려지게
            var view = holder.gameObject.AddComponent<BuildMenuView>();

            var ring = SB.UIObject(holder, "Ring");
            Vector2 mid = new Vector2(0.5f, 0.5f);
            SB.Anchor(ring, mid, mid, mid, Vector2.zero, Vector2.zero);
            view.ring = ring;

            Vector2[] positions = { new Vector2(0f, 92f), new Vector2(-86f, -48f), new Vector2(86f, -48f) };
            view.options = new BuildOption[positions.Length];
            for (int i = 0; i < positions.Length; i++)
                view.options[i] = MakeOption(ring, "Option" + (i + 1), positions[i]);

            ring.gameObject.SetActive(false);
            return view;
        }

        static BuildOption MakeOption(Transform parent, string name, Vector2 position)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            var rt = SB.UIObject(parent, name);
            SB.Anchor(rt, mid, mid, mid, position, new Vector2(76f, 76f));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SB.circle;
            bg.color = SB.C("#2A1E1E", 0.95f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var option = rt.gameObject.AddComponent<BuildOption>();
            option.button = button;

            var iconRt = SB.UIObject(rt, "Icon");
            SB.Anchor(iconRt, mid, mid, mid, new Vector2(0f, 8f), new Vector2(42f, 42f));
            option.icon = iconRt.gameObject.AddComponent<Image>();
            option.icon.sprite = SB.circle;
            option.icon.raycastTarget = false;

            option.costText = SB.Text(rt, "Cost", "70", 20, SB.C("#FFD166"), TextAlignmentOptions.Center);
            SB.Anchor(option.costText.rectTransform, mid, mid, mid, new Vector2(0f, -22f), new Vector2(70f, 24f));

            var lockText = SB.Text(rt, "Lock", "2단계", 17, SB.C("#BDBDBD"), TextAlignmentOptions.Center);
            SB.Anchor(lockText.rectTransform, mid, mid, mid, new Vector2(0f, -22f), new Vector2(70f, 24f));
            option.lockBadge = lockText.gameObject;

            var pill = SB.Panel(rt, "NamePill", SB.C("#1A1212", 0.85f));
            SB.Anchor(pill, mid, mid, mid, new Vector2(0f, -54f), new Vector2(112f, 26f));
            option.nameText = SB.Text(pill, "Name", "해골 궁수", 16, Color.white, TextAlignmentOptions.Center);
            SB.Stretch(option.nameText.rectTransform);
            return option;
        }

        // ---------- 공통 ----------

        static GameObject SavePrefab(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        // Game 씬을 고치고 저장한다. 이미 열려 있으면 그대로, 아니면 추가로 열어서 고친 뒤 닫는다.
        static void EditGameScene(System.Action<Scene> edit)
        {
            Scene scene = SceneManager.GetSceneByPath(GameScene);
            bool wasLoaded = scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Additive);
            edit(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
