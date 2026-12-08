using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 에테르 AI 그림 적용.
    //   Art/Sprites, Art/Anims의 PNG는 화면 크기의 2배로 저장되어 있다(1칸 = 64px → PPU 128).
    //   시트 자르기(정렬·날아가는 화살 분리)는 저장소의 Tools/cut_archer.ps1 (다운로드 폴더 원본 → Art 폴더)로 미리 한다.
    //   - 건설 메뉴 아이콘
    //   - 해골 궁수 타워 = 망루 + 궁수 2명(대기/공격 애니메이션, 각자 쏨)
    //   - 화살 그림
    // 메뉴: Tools > 그림 적용 (에테르 AI)
    // 배치: -executeMethod DemonCastle.EditorTools.ArtBuilder.Build
    public static class ArtBuilder
    {
        const string SpriteDir = "Assets/_Project/Art/Sprites";
        const string ArcherAnimDir = "Assets/_Project/Art/Anims/SkeletonArcher";
        const string ArcherPrefab = "Assets/_Project/Prefabs/Towers/Tower_SkeletonArcher.prefab";
        const string ArrowPrefab = "Assets/_Project/Prefabs/Arrow.prefab";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";

        // cut_archer.ps1 출력값: 궁수 프레임 안에서 발 가운데 위치, 화살이 나가는 위치(활을 당겼을 때 화살촉)
        static readonly Vector2 ArcherPivot = new Vector2(0.415f, 0.011f);
        static readonly Vector2 ArcherMuzzle = new Vector2(0.387f, 0.322f);

        // 망루 그림 기준 배치 (타워 중심 = 슬롯 중심)
        //   망루 = 새 화풍 GPT 그림 (Tools/cut_tower.ps1, 122x177px = 1080p 화면에서 약 92x133px).
        //   나무 바닥은 망루 바닥에서 0.70~1.36칸 (난간 포함), 가운데 1.10칸 → 발은 바닥 앞쪽 1.02칸에 세운다.
        const float BuildingBottom = -0.36f;     // 망루 바닥 (배경의 돌 원 아래쪽 테두리쯤)
        const float ArcherFeetY = 0.66f;          // 망루 위 나무 바닥 (= 망루 바닥 + 1.02)
        const float ArcherSpacing = 0.22f;        // 가운데에서 좌우로 (나무 바닥 폭 ±0.43칸 안)

        [MenuItem("Tools/그림 적용 (에테르 AI)")]
        public static void Build()
        {
            ApplyImportSettings();
            SpriteAnimData idle, attack;
            MakeArcherAnims(out idle, out attack);
            AssignIcons();
            UpdateArrowPrefab();
            UpdateArcherPrefab(idle, attack);
            EnlargeMenuIcons();
            AssetDatabase.SaveAssets();
            Debug.Log("[Art] 그림 적용 완료");
        }

        // ---------- 가져오기 설정 ----------

        static void ApplyImportSettings()
        {
            foreach (string file in Directory.GetFiles(SpriteDir, "*.png"))
            {
                string path = file.Replace('\\', '/');
                bool arrow = Path.GetFileNameWithoutExtension(path) == "Projectile_Arrow";
                // 화살은 화살촉(오른쪽 끝)이 기준점: 날아가며 회전해도 촉이 대상에 닿는다
                Import(path, arrow ? SpriteAlignment.RightCenter : SpriteAlignment.BottomCenter, Vector2.zero, 256);
            }
            foreach (string file in Directory.GetFiles(ArcherAnimDir, "*.png"))
                Import(file.Replace('\\', '/'), SpriteAlignment.Custom, ArcherPivot, 128);
        }

        internal static void Import(string path, SpriteAlignment alignment, Vector2 pivot, int maxSize)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 128f;
            importer.filterMode = FilterMode.Bilinear;     // 2배 해상도를 부드럽게 줄여 보여 줌
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = maxSize;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)alignment;
            if (alignment == SpriteAlignment.Custom) settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/" + name + ".png");

        // ---------- 애니메이션 ----------

        static void MakeArcherAnims(out SpriteAnimData idle, out SpriteAnimData attack)
        {
            idle = Anim("Anim_Archer_Idle", "Archer_Idle_", 8f, true, -1);
            attack = Anim("Anim_Archer_Attack", "Archer_Attack_", 16f, false, 7);   // 7번 = 시위를 놓는 프레임
        }

        static SpriteAnimData Anim(string assetName, string framePrefix, float fps, bool loop, int eventFrame)
        {
            Sprite[] frames = Directory.GetFiles(ArcherAnimDir, framePrefix + "*.png")
                .Select(f => f.Replace('\\', '/')).OrderBy(f => f)
                .Select(f => AssetDatabase.LoadAssetAtPath<Sprite>(f)).Where(s => s != null).ToArray();
            if (frames.Length == 0) Debug.LogError("[Art] 프레임이 없습니다: " + framePrefix);

            // 다시 실행하면 프레임·속도를 새 값으로 덮어쓴다 (에셋 GUID는 유지)
            string path = ArcherAnimDir + "/" + assetName + ".asset";
            var anim = AssetDatabase.LoadAssetAtPath<SpriteAnimData>(path);
            if (anim == null)
            {
                anim = ScriptableObject.CreateInstance<SpriteAnimData>();
                AssetDatabase.CreateAsset(anim, path);
            }
            anim.frames = frames;
            anim.fps = fps;
            anim.loop = loop;
            anim.eventFrame = eventFrame;
            EditorUtility.SetDirty(anim);
            return anim;
        }

        // ---------- 아이콘 ----------

        static void AssignIcons()
        {
            SetIcon("Tower_SkeletonArcher", "Tower_ArcherTower");
            SetIcon("Tower_GolemAltar", "Tower_GolemAltar");
        }

        static void SetIcon(string towerAsset, string sprite)
        {
            var data = AssetDatabase.LoadAssetAtPath<TowerData>("Assets/_Project/Data/Towers/" + towerAsset + ".asset");
            Sprite icon = Load(sprite);
            if (data == null || icon == null) { Debug.LogWarning("[Art] 아이콘 지정 실패: " + towerAsset); return; }
            data.icon = icon;
            EditorUtility.SetDirty(data);
        }

        // ---------- 프리팹 ----------

        static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.GetChild(i).gameObject);
        }

        // 임시 도형(막대 + 삼각형) → 화살 그림
        static void UpdateArrowPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ArrowPrefab);
            ClearChildren(root.transform);
            SB.AddSprite(root.transform, "Sprite", Load("Projectile_Arrow"), Vector2.zero, Vector2.one, Color.white, 40);
            PrefabUtility.SaveAsPrefabAsset(root, ArrowPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 망루 + 궁수 2명. 타워 전체가 한 덩어리로 인간과 위아래 순서를 정하도록 SortingGroup을 붙인다.
        static void UpdateArcherPrefab(SpriteAnimData idle, SpriteAnimData attack)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ArcherPrefab);
            var tower = root.GetComponent<ArcherTower>();
            ClearChildren(root.transform);

            if (!root.GetComponent<SortingGroup>()) root.AddComponent<SortingGroup>();

            SB.AddSprite(root.transform, "Building", Load("Tower_ArcherTower"), new Vector2(0f, BuildingBottom), Vector2.one, Color.white, 0);
            tower.archers = new[]
            {
                MakeArcher(root.transform, "ArcherL", -ArcherSpacing, true, idle, attack),
                MakeArcher(root.transform, "ArcherR", ArcherSpacing, false, idle, attack),
            };
            if (tower.arrowPrefab == null) tower.arrowPrefab = AssetDatabase.LoadAssetAtPath<Projectile>(ArrowPrefab);

            PrefabUtility.SaveAsPrefabAsset(root, ArcherPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static TowerArcher MakeArcher(Transform parent, string name, float x, bool faceLeft, SpriteAnimData idle, SpriteAnimData attack)
        {
            SpriteRenderer sr = SB.AddSprite(parent, name, idle.frames[0], new Vector2(x, ArcherFeetY), Vector2.one, Color.white, 1);
            sr.flipX = faceLeft;   // 처음엔 바깥쪽을 보고 서 있다
            var animator = sr.gameObject.AddComponent<SpriteAnimator>();
            animator.startAnim = idle;
            var archer = sr.gameObject.AddComponent<TowerArcher>();
            archer.body = animator;
            archer.idle = idle;
            archer.attack = attack;
            archer.muzzleOffset = ArcherMuzzle;
            return archer;
        }

        // 건설 메뉴 아이콘 자리를 그림에 맞게 조금 키운다
        static void EnlargeMenuIcons()
        {
            Scene scene = SceneManager.GetSceneByPath(GameScene);
            bool wasLoaded = scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Additive);
            foreach (GameObject go in scene.GetRootGameObjects())
                foreach (BuildOption option in go.GetComponentsInChildren<BuildOption>(true))
                {
                    var rt = option.icon.rectTransform;
                    rt.sizeDelta = new Vector2(54f, 54f);
                    rt.anchoredPosition = new Vector2(0f, 6f);
                    option.icon.preserveAspect = true;
                    EditorUtility.SetDirty(option.icon);
                }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
