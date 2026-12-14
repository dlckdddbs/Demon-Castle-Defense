using System.Collections.Generic;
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
    //   시트 자르기는 저장소의 Tools/cut_skeleton_archer.ps1 (해골 궁수, 12/8 새 화풍)과 Tools/cut_tower.ps1 (망루)로 미리 한다.
    //   (옛 도트 궁수·화살은 Tools/cut_archer.ps1. 화살 그림 Projectile_Arrow.png는 아직 그때 것)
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
        const string AltarPrefab = "Assets/_Project/Prefabs/Towers/Tower_GolemAltar.prefab";
        const string AltarAnimDir = "Assets/_Project/Art/Anims/GolemAltar";

        // 12/14 골렘 제단 = GPT가 망루 옆(맵 안)에 지은 계단식 돌 제단에서 배경만 흰색으로 지운 그림
        //   (다운로드 "새하얀 배경 속 작은 청록 수정 제단.png", 맵 안 원본 "감시탑 옆 작은 수정 제단.png").
        //   망루와 같은 세로 배율(약 1.14배)로 줄이고 폭만 약 7% 더 좁혔다 (사용자: "폭도 좀 줄여줘" → 15%는 "너무 줄였다"):
        //   → 12/14 "조금만 키워줘"로 전체 10% 키움: cut_tower.ps1 -name Tower_GolemAltar -width 200 -tall 1.076 -centerBase -purple -noDirt
        //   (202x143px = 1080p에서 152x107px, 돌 제단 폭 약 133px). 움직이는 그림이 없어서 한 장을 대기·소환 애니메이션 양쪽에 쓰고, 소환 빛은 코드(빛줄기)가 낸다.
        //   제단은 모서리가 앞을 보는 마름모 바닥이라, 그림 맨 아래(앞 모서리)를 자리 가운데보다 조금 아래에 두면 바닥 가운데가 자리 가운데에 온다.
        const float AltarBottom = -0.32f;   // 10% 키우면서 앞 모서리가 그만큼 앞으로 나와 0.02 내림 (바닥 가운데 = 자리 가운데)
        static readonly Vector2 AltarCrystal = new Vector2(-0.039f, AltarBottom + 0.89f);   // 수정 가운데 (빛줄기가 나가는 곳)

        // 12/14 마법사 탑 = GPT가 슬라임 둥지 옆(맵 안)에 지은 뿔 달린 두 단 돌탑에서 배경만 흰색으로 지운 그림
        //   (다운로드 "흰 배경의 작은 뿔 마법사 탑.png", 맵 안 원본 "슬라임 옆 보랏빛 마법탑.png", 1672x941 안에 117x123px).
        //   망루와 같은 배율(맵 안 크기 x1.13): cut_tower.ps1 -name Tower_Mage -width 136 -centerBase -purple -noDirt -holes 400
        //   (138x144px = 1080p에서 104x108px). 그림 맨 아래(아래 돌 단 앞 끝)를 망루 돌 벽 아래 끝과 같은 높이에 둔다.
        // 마법사 = GPT "상아 뿔과 분홍 구슬의 임프 마법사.png" (보라 두건 임프, 해골 궁수와 같은 화풍) →
        //   cut_tower.ps1 -name Unit_MageImp -width 57 -centerBase -holes 400 (59x70px = 1080p에서 44x53px. 처음 38x45px(-width 49)는
        //   "너무 작게 나온다"고 해서 15% 키움. 해골 궁수 34x39px보다 큰 건 혼자 서고 두건 끝이 뾰족해서).
        //   발 = 꼭대기 원판 가운데보다 조금 앞 (그림 바닥에서 94px).
        //   지팡이 구슬 = 마법사 발에서 (0.172, 0.377)칸 (분홍 픽셀 가운데를 잰 값).
        const string MagePrefab = "Assets/_Project/Prefabs/Towers/Tower_Mage.prefab";
        const float MageBottom = -0.36f;
        static readonly Vector2 MageFeet = new Vector2(0f, MageBottom + 0.72f);
        static readonly Vector2 MageOrb = new Vector2(0.172f, 0.377f);

        // 12/14 슬라임 둥지 = 제미나이가 망루·제단 옆(맵 안)에 그린 "돌 그릇에 담겨 흘러넘치는 큰 슬라임"을 GPT가 흰 배경으로 지운 그림
        //   (다운로드 "하얀 바탕의 작은 슬라임 둥지.png", 맵 안 원본 "Gemini_Generated_Image_lw34gklw34gklw34.png").
        //   몸이 게임 풀색과 같은 연두라 Tools/recolor_slime.ps1 -hueShift 16 -satK 0.88 -valK 0.78 로 진한 초록으로 (눈·해골·돌은 그대로.
        //   돌 그릇은 재 보니 제단 돌과 같은 회갈색(색상 35°, 채도 0.25)이라 그대로) →
        //   cut_tower.ps1 -name Tower_SlimeNest -width 184 -holes 400 (186x140px = 1080p에서 140x105px, 망루와 같은 배율 x1.13).
        //   그릇 위로 솟은 몸만 Tools/split_jelly.ps1 로 오려 Tower_SlimeNest_Jelly.png (144x87px, 기준점 = 몸 아래 가운데,
        //   통째 그림의 아래 가운데에서 (-0.0078, 0.4141)칸) → 코드가 이것만 늘이고 눌러 움직인다 (SlimeNestTower.AnimateJelly).
        //   그림 맨 아래(흘러내린 방울)보다 7px 위가 그릇 바닥 앞 끝이라, 그릇 바닥 가운데가 자리 가운데에 오게 -0.33.
        const string NestPrefab = "Assets/_Project/Prefabs/Towers/Tower_SlimeNest.prefab";
        const string NestAnimDir = "Assets/_Project/Art/Anims/SlimeNest";
        const float NestBottom = -0.33f;
        static readonly Vector2 NestJelly = new Vector2(-0.0078f, NestBottom + 0.4141f);
        //   아기 슬라임이 나오는 곳 = 몸 꼭대기 (몸이 1.17배 솟았을 때 꼭대기 바로 아래)
        static readonly Vector2 NestMouth = new Vector2(0.02f, NestBottom + 1.08f);
        const string ArrowPrefab = "Assets/_Project/Prefabs/Arrow.prefab";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";

        // Tools/cut_skeleton_archer.ps1 출력값 (12/8 새 화풍 해골 궁수, 1080p에서 키 42px):
        //   궁수 프레임 안에서 발 가운데 위치(서 있기·쏘기 같은 캔버스), 화살이 나가는 위치(가장 당긴 화살촉, 발 기준 칸)
        static readonly Vector2 ArcherPivot = new Vector2(0.357f, 0.030f);
        static readonly Vector2 ArcherMuzzle = new Vector2(0.238f, 0.258f);

        // 망루 그림 기준 배치 (타워 중심 = 슬롯 중심)
        //   망루 = 새 화풍 GPT 그림 "정면 해골 망루" (12/8 킹덤 러쉬 분석 뒤 새 8장 규칙, 다운로드 타워 만들기\5_망루_GPT정면.png,
        //   Tools/cut_tower.ps1 -width 142 -centerBase -purple -front -warm -warmLift 0 -warmGain 0.78,
        //   144x170px = 1080p에서 건물 폭 약 103px, 키 약 98px). 돌 기초 가운데가 그림 가운데.
        //   나무 바닥은 망루 바닥에서 0.73~0.87칸으로 얇다 → 발을 바닥 앞 끝보다 낮게 세워서 앞 난간이 허리 아래를 가리게 한다
        //   (바닥 위에 세우면 거의 전신이 난간 위로 올라와 난간에 붙은 것처럼 보임).
        //   Tower_ArcherTower_Front.png = 나무 바닥보다 앞(아래)의 앞 난간만 오린 것 → 궁수 위에 그린다.
        //   왼쪽 궁수가 뒤(조금 위), 오른쪽이 앞.
        // 12/14 망루 = 제미나이가 맵 안에 지은 탑(돌 한 단 올린 높은 버전)에서 배경만 흰색으로 지운 그림
        //   (다운로드 "새하얀 캔버스 위 보라 깃발 성탑-1.png", 1672x941 안에 143x176px).
        //   한 단이 높아진 만큼 전체를 낮은 버전보다 약 10% 줄이고 폭은 5% 더 줄였다 (사용자: "옆에 살짝 뚱뚱"):
        //   cut_tower.ps1 -width 160 -tall 1.053 -centerBase -purple -front -deckFrac 0.6 -deckSat 0.45 -deckMin 90 -noDirt
        //   (162x202px = 1080p에서 돌 건물 폭 약 85px, 키 약 99px, 돌·깃발 포함 122x152px).
        //   그림 맨 아래는 바닥 돌멩이라 돌 벽 아래 끝(예전 망루 바닥 -0.36 = 돌 원 아래쪽 테두리쯤)보다 약 0.13칸 아래에 둔다.
        const float BuildingBottom = -0.49f;     // 그림 맨 아래 (바닥 돌멩이 아래 끝)
        const float ArcherScale = 0.9f;          // 바닥이 좁으면 줄인다 (화살 나가는 위치도 같이 줄어든다). 12/14 높은 망루가 좁아져 둘이 꽉 차 보여 90%로
        //   발 = 나무 바닥 가장 낮은 곳(그림 바닥에서 0.77칸) + 0.04(왼쪽) / +0(오른쪽) = 앞 톱니 돌 위로 골반부터 보이게
        //   (12/14 사용자 요청 "최소 골반 위까지". 낮은 버전에서 바닥보다 0.055·0.095 아래에 뒀더니 머리·어깨만 보였다).
        static readonly Vector2 ArcherLFeet = new Vector2(-0.15f, BuildingBottom + 0.81f);
        static readonly Vector2 ArcherRFeet = new Vector2(0.15f, BuildingBottom + 0.77f);

        [MenuItem("Tools/그림 적용 (에테르 AI)")]
        public static void Build()
        {
            ApplyImportSettings();
            SpriteAnimData idle, attack;
            MakeArcherAnims(out idle, out attack);
            AssignIcons();
            UpdateArrowPrefab();
            UpdateArcherPrefab(idle, attack);
            UpdateAltarPrefab();
            UpdateMagePrefab();
            UpdateNestPrefab();
            UpdateSummonUnits();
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
                bool arrow = Path.GetFileNameWithoutExtension(path).StartsWith("Projectile_");
                // 화살·총알(12/15)은 앞 끝(오른쪽 끝)이 기준점: 날아가며 회전해도 끝이 대상에 닿는다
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
            idle = Anim("Anim_Archer_Idle", "Archer_Idle_", 12f, true, -1);           // 28장 = 숨 한 번 2.3초
            attack = Anim("Anim_Archer_Attack", "Archer_Attack_", 16f, false, 10);   // 15장 0.94초, 10번 = 시위를 놓는 프레임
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
            SetIcon("Tower_Mage", "Tower_Mage");
            SetIcon("Tower_SlimeNest", "Tower_SlimeNest");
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

        // 골렘 제단: 예전 도트 제단(SummonBuilder가 만든 Altar_Idle/Summon 프레임)을 새 그림 한 장으로 바꾼다.
        //   소환 애니메이션은 같은 그림 12장(12fps, 6번째에 골렘 소환) = 예전과 같은 박자. 수정이 번쩍이는 대신 코드 빛줄기만 나간다.
        static void UpdateAltarPrefab()
        {
            Sprite art = Load("Tower_GolemAltar");
            if (art == null) { Debug.LogError("[Art] 제단 그림이 없습니다: Tower_GolemAltar"); return; }
            SpriteAnimData idle = StillAnim("Anim_AltarNew_Idle", art, 1, 6f, true, -1);
            SpriteAnimData summon = StillAnim("Anim_AltarNew_Summon", art, 12, 12f, false, 6);

            GameObject root = PrefabUtility.LoadPrefabContents(AltarPrefab);
            var tower = root.GetComponent<GolemAltarTower>();
            if (!root.GetComponent<SortingGroup>()) root.AddComponent<SortingGroup>();
            tower.body.transform.localPosition = new Vector3(0f, AltarBottom, 0f);
            tower.body.GetComponent<SpriteRenderer>().sprite = art;
            tower.body.startAnim = idle;
            tower.idle = idle;
            tower.summon = summon;
            tower.crystalOffset = AltarCrystal;

            // 땅 그림자: 망루와 같은 방식 (맵 빛이 왼쪽 위 → 오른쪽 아래로 조금 민다). 제단이 낮고 넓어서 납작하게.
            var so = new SerializedObject(tower);
            so.FindProperty("shadowSize").vector2Value = new Vector2(1.65f, 0.66f);
            so.FindProperty("shadowX").floatValue = 0.12f;
            so.FindProperty("shadowY").floatValue = AltarBottom + 0.22f;
            so.FindProperty("shadowAlpha").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, AltarPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 마법사 탑: 임시 도형(보라 탑 + 고깔 + 구슬)을 지우고 새 돌탑 그림 + 탑 위 마법사 한 명.
        //   마법사 움직임(숨쉬기, 쏠 때 몸 펴기, 구슬 빛)은 MageTower 코드가 낸다 (Ether 그림이 나오기 전까지).
        //   TowerCatalogBuilder를 다시 돌리면 임시 도형으로 돌아가므로 이 단계(그림 적용)를 그 뒤에 다시 돌린다.
        static void UpdateMagePrefab()
        {
            Sprite art = Load("Tower_Mage"), imp = Load("Unit_MageImp");
            if (art == null || imp == null) { Debug.LogError("[Art] 마법사 탑 그림이 없습니다: Tower_Mage / Unit_MageImp"); return; }

            GameObject root = PrefabUtility.LoadPrefabContents(MagePrefab);
            var tower = root.GetComponent<MageTower>();
            ClearChildren(root.transform);
            if (!root.GetComponent<SortingGroup>()) root.AddComponent<SortingGroup>();
            SB.AddSprite(root.transform, "Building", art, new Vector2(0f, MageBottom), Vector2.one, Color.white, 0);
            tower.caster = SB.AddSprite(root.transform, "Mage", imp, MageFeet, Vector2.one, Color.white, 1);
            tower.casterOrb = MageOrb;
            tower.orb = null;
            tower.muzzleOffset = MageFeet + MageOrb;

            // 땅 그림자: 망루와 같은 방식 (가운데를 돌 벽 아래 끝쯤, 오른쪽 아래로 조금). 아래 돌 단 폭 약 1칸
            var so = new SerializedObject(tower);
            so.FindProperty("shadowSize").vector2Value = new Vector2(1.55f, 0.62f);
            so.FindProperty("shadowX").floatValue = 0.12f;
            so.FindProperty("shadowY").floatValue = MageBottom + 0.05f;
            so.FindProperty("shadowAlpha").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, MagePrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 슬라임 둥지: 예전 도트 둥지(SummonBuilder가 만든 Nest_ 프레임)를 새 그림 한 장 + 움직이는 몸(Jelly)으로 바꾼다.
        //   소환 애니메이션은 같은 그림 12장(12fps, 6번째에 아기 슬라임) = 1초. 몸 움직임은 SlimeNestTower 코드가 낸다.
        //   SummonBuilder를 다시 돌리면 예전 도트 둥지로 돌아가므로 이 단계(그림 적용)를 그 뒤에 다시 돌린다.
        static void UpdateNestPrefab()
        {
            Sprite art = Load("Tower_SlimeNest"), jellyArt = Load("Tower_SlimeNest_Jelly");
            if (art == null || jellyArt == null) { Debug.LogError("[Art] 슬라임 둥지 그림이 없습니다: Tower_SlimeNest / Tower_SlimeNest_Jelly"); return; }
            SpriteAnimData idle = StillAnim(NestAnimDir, "Anim_NestNew_Idle", art, 1, 6f, true, -1);
            SpriteAnimData summon = StillAnim(NestAnimDir, "Anim_NestNew_Summon", art, 12, 12f, false, 6);

            GameObject root = PrefabUtility.LoadPrefabContents(NestPrefab);
            var tower = root.GetComponent<SlimeNestTower>();
            if (!root.GetComponent<SortingGroup>()) root.AddComponent<SortingGroup>();
            tower.body.transform.localPosition = new Vector3(0f, NestBottom, 0f);
            tower.body.GetComponent<SpriteRenderer>().sprite = art;
            tower.body.startAnim = idle;
            tower.idle = idle;
            tower.summon = summon;
            tower.mouthOffset = NestMouth;

            Transform old = root.transform.Find("Jelly");
            if (old) Object.DestroyImmediate(old.gameObject);
            tower.jelly = SB.AddSprite(root.transform, "Jelly", jellyArt, NestJelly, Vector2.one, Color.white, 1).transform;

            // 땅 그림자: 망루·제단과 같은 방식. 그릇이 넓고 낮아서 납작하게
            var so = new SerializedObject(tower);
            so.FindProperty("shadowSize").vector2Value = new Vector2(1.75f, 0.66f);
            so.FindProperty("shadowX").floatValue = 0.1f;
            so.FindProperty("shadowY").floatValue = NestBottom + 0.2f;
            so.FindProperty("shadowAlpha").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, NestPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // ---------- 소환 유닛: 골렘·슬라임 (12/14 새 화풍) ----------
        // 골렘 = GPT "두 발로 선 돌 골렘.png"(예전 골렘 디자인을 따라 새 화풍으로 다시 그린 것)의 분홍빛 살구색 돌만
        //   제단 돌 색(회갈색)으로 옮긴 그림: Tools/recolor_stone.ps1 (색상 340~40° → 40°, 채도 x0.72, 밝기 x1.04.
        //   이끼·청록 눈과 심장·짙은 외곽선은 그대로) → cut_tower.ps1 -name Summon_Golem -width 124 -centerBase -holes 400 (겨드랑이 흰 배경)
        //   (126x109px = 1080p에서 92x81px. 예전 도트 골렘 91x78px와 폭이 같아 막기 자리 수치 GolemUnit.bodyHalfWidth 0.42 그대로).
        // 슬라임 = GPT "오른쪽을 노려보는 초록 슬라임.png" → Tools/recolor_slime.ps1 -hueShift 22 -satK 0.96 -valK 0.75
        //   (12/14 둥지 몸 색에 맞춤: 초록 평균 색상 73→93°, 밝기 0.81→0.61, 둥지는 95°/0.59) → cut_tower.ps1 -name Summon_Slime -width 62 -centerBase
        //   (12/14 외곽선이 얇은 "황금 눈의 초록 슬라임.png"에서 외곽선 진한 이 그림으로 바꿈. 터짐 물방울(예전 도트)은 이미 둥지와 같은 초록이라 그대로)
        //   (64x45px, 프리팹 1.2배 = 1080p에서 58x40px. 예전 도트 슬라임 58x36px).
        // 움직이는 그림(Ether)이 나오기 전까지 한 장으로 쓴다:
        //   골렘 주먹 = 예전 도트 주먹 프레임을 빼고 코드가 몸을 내밀어 때린다 (GolemUnit.Punch).
        //   슬라임 뛰기·대기 = 코드가 통통 띄우고 출렁이게 (SlimeUnit.Wobble), 덮치기 = 같은 그림을 포물선으로 날림.
        //   슬라임 터짐 = 새 슬라임 3프레임 뒤 예전 도트 물방울 터짐 14번부터 (예전 도트 슬라임 몸인 10~13번을 뺌, 터지는 박자는 같음).
        // SummonBuilder(2단계 적용)나 HumanBuilder를 다시 돌리면 예전 도트 그림으로 돌아가므로 이 단계(그림 적용)를 그 뒤에 다시 돌린다.
        const string GolemPrefab = "Assets/_Project/Prefabs/Units/Golem.prefab";
        const string SlimePrefab = "Assets/_Project/Prefabs/Units/Slime.prefab";
        const string GolemAnimDir = "Assets/_Project/Art/Anims/Golem";
        const string SlimeAnimDir = "Assets/_Project/Art/Anims/Slime";

        static void UpdateSummonUnits()
        {
            Sprite golemArt = Load("Summon_Golem"), slimeArt = Load("Summon_Slime");
            if (golemArt == null || slimeArt == null) { Debug.LogError("[Art] 소환 유닛 그림이 없습니다: Summon_Golem / Summon_Slime"); return; }

            GameObject root = PrefabUtility.LoadPrefabContents(GolemPrefab);
            var golem = root.GetComponent<GolemUnit>();
            SpriteAnimData golemIdle = StillAnim(GolemAnimDir, "Anim_GolemNew_Idle", golemArt, 1, 6f, true, -1);
            golem.body.GetComponent<SpriteRenderer>().sprite = golemArt;
            golem.body.startAnim = golemIdle;
            golem.idle = golemIdle;
            golem.attack = null;       // 예전 도트 주먹 → 코드 주먹
            golem.barHeight = 0.9f;    // 새 그림 키 0.84칸 (예전 0.81칸) 위로 같은 간격
            PrefabUtility.SaveAsPrefabAsset(root, GolemPrefab);
            PrefabUtility.UnloadPrefabContents(root);

            root = PrefabUtility.LoadPrefabContents(SlimePrefab);
            var slime = root.GetComponent<SlimeUnit>();
            SpriteAnimData still = StillAnim(SlimeAnimDir, "Anim_SlimeNew_Still", slimeArt, 1, 6f, true, -1);
            var burstFrames = new List<Sprite> { slimeArt, slimeArt, slimeArt };
            foreach (int cell in new[] { 14, 15, 16, 17, 18, 20, 22, 24, 26, 28, 30, 32, 34, 35 })
            {
                var frame = AssetDatabase.LoadAssetAtPath<Sprite>(SlimeAnimDir + "/Slime_Burst_" + cell.ToString("00") + ".png");
                if (frame == null) { Debug.LogError("[Art] 슬라임 터짐 프레임이 없습니다: " + cell); continue; }
                burstFrames.Add(frame);
            }
            SpriteAnimData burst = StillAnim(SlimeAnimDir, "Anim_SlimeNew_Burst", slimeArt, 1, 16f, false, 3);   // 3 = 14번 (펑)
            burst.frames = burstFrames.ToArray();
            EditorUtility.SetDirty(burst);
            slime.body.GetComponent<SpriteRenderer>().sprite = slimeArt;
            slime.body.startAnim = still;
            slime.idle = still;
            slime.move = still;
            slime.leap = still;
            slime.burst = burst;
            PrefabUtility.SaveAsPrefabAsset(root, SlimePrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 그림 한 장을 count번 이어 붙인 애니메이션 (다시 실행하면 덮어씀, 에셋 GUID 유지)
        static SpriteAnimData StillAnim(string assetName, Sprite sprite, int count, float fps, bool loop, int eventFrame) =>
            StillAnim(AltarAnimDir, assetName, sprite, count, fps, loop, eventFrame);

        static SpriteAnimData StillAnim(string dir, string assetName, Sprite sprite, int count, float fps, bool loop, int eventFrame)
        {
            string path = dir + "/" + assetName + ".asset";
            var anim = AssetDatabase.LoadAssetAtPath<SpriteAnimData>(path);
            if (anim == null)
            {
                anim = ScriptableObject.CreateInstance<SpriteAnimData>();
                AssetDatabase.CreateAsset(anim, path);
            }
            anim.frames = Enumerable.Repeat(sprite, count).ToArray();
            anim.fps = fps;
            anim.loop = loop;
            anim.eventFrame = eventFrame;
            EditorUtility.SetDirty(anim);
            return anim;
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
                MakeArcher(root.transform, "ArcherL", ArcherLFeet, 1, true, idle, attack),
                MakeArcher(root.transform, "ArcherR", ArcherRFeet, 2, false, idle, attack),
            };
            Sprite front = Load("Tower_ArcherTower_Front");
            if (front) SB.AddSprite(root.transform, "BuildingFront", front, new Vector2(0f, BuildingBottom), Vector2.one, Color.white, 3);

            // 땅 그림자: 그림의 흙을 지운 대신(cut_tower -noDirt) 맵의 나무·바위처럼 주변 풀이 짙어지게 깐다.
            //   맵의 빛이 왼쪽 위라 오른쪽 아래로 조금 민다. 기초(폭 약 1.05칸)보다 넓게 해서 옆과 아래로 흐려지는 부분이 보이게.
            var so = new SerializedObject(tower);
            //   가운데를 돌 벽 아래 끝쯤에 둬야 탑 밑동 옆과 아래로 보인다 (그림 바닥 가까이 두면 탑 아래 얇은 띠만 보였다).
            so.FindProperty("shadowSize").vector2Value = new Vector2(1.6f, 0.66f);
            so.FindProperty("shadowX").floatValue = 0.14f;
            so.FindProperty("shadowY").floatValue = BuildingBottom + 0.17f;
            so.FindProperty("shadowAlpha").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (tower.arrowPrefab == null) tower.arrowPrefab = AssetDatabase.LoadAssetAtPath<Projectile>(ArrowPrefab);

            PrefabUtility.SaveAsPrefabAsset(root, ArcherPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static TowerArcher MakeArcher(Transform parent, string name, Vector2 feet, int order, bool faceLeft, SpriteAnimData idle, SpriteAnimData attack)
        {
            SpriteRenderer sr = SB.AddSprite(parent, name, idle.frames[0], feet, Vector2.one * ArcherScale, Color.white, order);
            sr.flipX = faceLeft;   // 처음엔 바깥쪽을 보고 서 있다
            var animator = sr.gameObject.AddComponent<SpriteAnimator>();
            animator.startAnim = idle;
            var archer = sr.gameObject.AddComponent<TowerArcher>();
            archer.body = animator;
            archer.idle = idle;
            archer.attack = attack;
            archer.muzzleOffset = ArcherMuzzle * ArcherScale;   // 월드 좌표라 크기만큼 줄인다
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
