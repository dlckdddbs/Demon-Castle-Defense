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
    //   (옛 도트 궁수는 Tools/cut_archer.ps1. 화살 그림 Projectile_Arrow.png는 12/15 새 그림(GPT, 보라 깃): 흰 배경을 지우고
    //    136×37로 저장, 이 그림만 PPU 256 = 길이 0.5칸(1080p 화면 약 48px). 해골 궁수와 인간 궁수가 같이 쓴다)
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
        // 12/15 독버섯·언데드 묘지 = 제미나이가 마법사 탑·슬라임 둥지 옆(맵 안)에 그린 탑을 흰 배경으로 지운 그림
        //   (다운로드 "독버섯 탑 흰 배경.png" 133x144px, "언데드 묘지 흰 배경.png" 154x171px, 둘 다 1672x941 안).
        //   마법사 탑과 같은 배율(흰 배경 그림 x1.155 = 마법사 123px → 142px):
        //   cut_tower.ps1 -name Tower_PoisonMushroom -width 164 -centerBase -noDirt -holes 400 (166x168px = 1080p에서 125x126px)
        //   cut_tower.ps1 -name Tower_UndeadCrypt -width 192 -centerBase -noDirt -holes 400 (194x200px = 1080p에서 146x150px, 불 포함)
        //   독버섯 큰 갓 = split_jelly.ps1 -cx 89 -a 58 -yb 63 -seam 63 -half 62 → Tower_PoisonMushroom_Cap.png (124x64,
        //     기준점 = 갓 아래 가운데, 통째 그림 아래 가운데에서 (0.0469, 0.8125)칸). 몸(_Body)은 통째 그림에서 갓 자리를 비운 것.
        //   묘지 불 = split_flame.ps1 → _Body(불 자리 빈칸) + _Flame(하늘색) + _FlameOff(회색), 셋 다 같은 캔버스.
        //   통째 그림은 덱·상점 아이콘.
        const string MushroomPrefab = "Assets/_Project/Prefabs/Towers/Tower_PoisonMushroom.prefab";
        const string CryptPrefab = "Assets/_Project/Prefabs/Towers/Tower_UndeadCrypt.prefab";
        const float MushroomBottom = -0.36f;   // 마법사 탑처럼 그림 맨 아래(돌 받침 앞 끝)를 망루 돌 벽 아래 끝 높이에
        static readonly Vector2 MushroomCap = new Vector2(0.0469f, MushroomBottom + 0.8125f);
        const float CryptBottom = -0.38f;      // 그림 맨 아래가 앞 해골·풀이라 돌 받침 앞 끝이 망루 돌 벽 아래 끝에 오게 조금 더 내림
        static readonly Vector2 CryptFlame = new Vector2(0.063f, CryptBottom + 1.0f);   // 불 가운데 (불 범위 x 47..163, y 1..122px)
        const string ArrowPrefab = "Assets/_Project/Prefabs/Arrow.prefab";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";

        // Tools/cut_skeleton_archer.ps1 출력값 (12/8 새 화풍 해골 궁수, 1080p에서 키 42px):
        //   궁수 프레임 안에서 발 가운데 위치(서 있기·쏘기 같은 캔버스), 화살이 나가는 위치(가장 당긴 화살촉, 발 기준 칸)
        static readonly Vector2 ArcherPivot = new Vector2(0.357f, 0.030f);
        static readonly Vector2 ArcherMuzzle = new Vector2(0.238f, 0.258f);
        // 12/16 활 손잡이(손 가운데)는 화살촉보다 5px 뒤 (쏘기 f10: 손 x50, 활 앞 끝 x55) = 5/128칸. 화살은 손잡이에서 쏘는 방향으로 이만큼 내밀고 나간다
        const float ArcherNockLead = 5f / 128f;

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
            AssignEquipmentIcons();
            AssignGeneralIcons();
            UpdateArrowPrefab();
            UpdateArcherPrefab(idle, attack);
            UpdateAltarPrefab();
            UpdateMagePrefab();
            UpdateNestPrefab();
            UpdateMushroomPrefab();
            UpdateCryptPrefab();
            UpdateSummonUnits();
            EnlargeMenuIcons();
            MapBuilder.ApplySlotMarker();   // 12/16 빈 자리 = 깃발 흙 원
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
            SetIcon("Tower_PoisonMushroom", "Tower_PoisonMushroom");
            SetIcon("Tower_UndeadCrypt", "Tower_UndeadCrypt");
        }

        // 떨어지는 장비 아이콘 (12/15): Tools/draw_equip_icons.ps1이 인간이 든 무기를 본떠 그린 128x128 그림.
        //   떨어질 때 빙글 돌며 튀어 오르므로 기준점은 가운데. (없으면 LootDrop이 코드 임시 그림을 쓴다)
        const string EquipArtDir = "Assets/_Project/Art/Equipment";
        static void AssignEquipmentIcons()
        {
            foreach (string name in new[] { "Sword", "Shield", "Gun", "Bow" })
            {
                string png = EquipArtDir + "/Equip_" + name + ".png";
                if (!File.Exists(png)) { Debug.LogWarning("[Art] 장비 아이콘이 없습니다: " + png); continue; }
                Import(png, SpriteAlignment.Center, Vector2.zero, 128);
                var data = AssetDatabase.LoadAssetAtPath<EquipmentData>("Assets/_Project/Data/Equipment/Equip_" + name + ".asset");
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(png);
                if (data == null || icon == null) { Debug.LogWarning("[Art] 장비 아이콘 지정 실패: " + name); continue; }
                data.icon = icon;
                EditorUtility.SetDirty(data);
            }
        }

        // 장군 아이콘 (12/16 사용자 그림, Tools/cut_generals.ps1): 원 안 흰 바탕을 짙은 보라로, 악마 눈알은 1.15배
        static void AssignGeneralIcons()
        {
            foreach (GeneralData g in AssetDatabase.FindAssets("t:GeneralData", new[] { "Assets/_Project/Data/Generals" })
                         .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GeneralData>))
            {
                if (g == null) continue;
                string png = "Assets/_Project/Art/Generals/Icon_General_" + g.id + ".png";
                if (!File.Exists(png)) { Debug.LogWarning("[Art] 장군 아이콘이 없습니다: " + png); continue; }
                Import(png, SpriteAlignment.Center, Vector2.zero, 256);
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(png);
                if (icon == null) continue;
                g.icon = icon;
                EditorUtility.SetDirty(g);
            }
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

        // 독버섯: 임시 도형(기둥 + 자주 갓)을 지우고 몸 그림 + 움직이는 갓. 갓 움직임은 MushroomTower 코드가 낸다.
        //   TowerCatalogBuilder를 다시 돌리면 임시 도형으로 돌아가므로 이 단계(그림 적용)를 그 뒤에 다시 돌린다.
        static void UpdateMushroomPrefab()
        {
            Sprite body = Load("Tower_PoisonMushroom_Body"), cap = Load("Tower_PoisonMushroom_Cap");
            if (body == null || cap == null) { Debug.LogError("[Art] 독버섯 그림이 없습니다: Tower_PoisonMushroom_Body / _Cap"); return; }
            GameObject root = PrefabUtility.LoadPrefabContents(MushroomPrefab);
            var tower = root.GetComponent<MushroomTower>();
            ClearChildren(root.transform);
            if (!root.GetComponent<SortingGroup>()) root.AddComponent<SortingGroup>();
            SB.AddSprite(root.transform, "Building", body, new Vector2(0f, MushroomBottom), Vector2.one, Color.white, 0);
            tower.cap = SB.AddSprite(root.transform, "Cap", cap, MushroomCap, Vector2.one, Color.white, 1).transform;

            // 땅 그림자: 마법사 탑과 같은 방식 (둥근 돌 받침 폭 약 1칸)
            var so = new SerializedObject(tower);
            so.FindProperty("shadowSize").vector2Value = new Vector2(1.6f, 0.62f);
            so.FindProperty("shadowX").floatValue = 0.12f;
            so.FindProperty("shadowY").floatValue = MushroomBottom + 0.08f;
            so.FindProperty("shadowAlpha").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, MushroomPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 언데드 묘지: 임시 도형(흙더미 + 묘비 + 불꽃 원)을 지우고 몸 + 회색 불 + 하늘색 불 (+ 코드 빛).
        //   불 켜고 끄기·일렁임은 UndeadCryptTower 코드가 낸다. TowerCatalogBuilder 뒤에 다시 돌린다 (위와 같음).
        static void UpdateCryptPrefab()
        {
            Sprite body = Load("Tower_UndeadCrypt_Body"), on = Load("Tower_UndeadCrypt_Flame"), off = Load("Tower_UndeadCrypt_FlameOff");
            if (body == null || on == null || off == null) { Debug.LogError("[Art] 묘지 그림이 없습니다: Tower_UndeadCrypt_Body / _Flame / _FlameOff"); return; }
            GameObject root = PrefabUtility.LoadPrefabContents(CryptPrefab);
            var tower = root.GetComponent<UndeadCryptTower>();
            ClearChildren(root.transform);
            if (!root.GetComponent<SortingGroup>()) root.AddComponent<SortingGroup>();
            Vector2 at = new Vector2(0f, CryptBottom);
            SB.AddSprite(root.transform, "Building", body, at, Vector2.one, Color.white, 0);
            var glow = new GameObject("FlameGlow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = CryptFlame + new Vector2(0f, 0.08f);
            glow.sortingOrder = 1;
            glow.enabled = false;
            tower.flameGlow = glow;
            tower.flameOff = SB.AddSprite(root.transform, "FlameOff", off, at, Vector2.one, Color.white, 2);
            tower.flameOn = SB.AddSprite(root.transform, "FlameOn", on, at, Vector2.one, new Color(1f, 1f, 1f, 0f), 3);
            tower.flameOffset = CryptFlame;
            tower.glowSize = new Vector2(0.8f, 0.9f);   // 12/16 점검: 1.25 x 1.35는 묘비 둘레 번짐이 너무 컸다

            var so = new SerializedObject(tower);
            so.FindProperty("shadowSize").vector2Value = new Vector2(1.65f, 0.64f);
            so.FindProperty("shadowX").floatValue = 0.12f;
            so.FindProperty("shadowY").floatValue = CryptBottom + 0.1f;
            so.FindProperty("shadowAlpha").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CryptPrefab);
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
        // 12/16부터 위 두 그림으로 뽑은 에테르 움직임을 쓴다 (아래 SummonFrameSets). 위 한 장짜리 그림은 덱 카드·예전 기록용으로 남긴다.
        // SummonBuilder(2단계 적용)나 HumanBuilder를 다시 돌리면 예전 도트 그림으로 돌아가므로 이 단계(그림 적용)를 그 뒤에 다시 돌린다.
        const string GolemPrefab = "Assets/_Project/Prefabs/Units/Golem.prefab";
        const string SlimePrefab = "Assets/_Project/Prefabs/Units/Slime.prefab";
        const string GolemAnimDir = "Assets/_Project/Art/Anims/Golem";
        const string SlimeAnimDir = "Assets/_Project/Art/Anims/Slime";

        // ---------- 12/16 에테르 움직임 (Tools/cut_summons.ps1이 자른 프레임) ----------
        // 일반 골렘: 대기 36장(숨 쉬며 가슴 수정이 빛남) + 공격(두 팔을 머리 위로 들어 땅을 찍음. 주먹이 칸 밖으로 잘린 9~15번은 뺌)
        // 거대 골렘(제물): 제단이 무너지며 솟는 그림 → 걷기 → 두 주먹 내려찍기 (반경 피해, GolemUnit.slamRadius)
        // 슬라임: 이동 36장(두 번 뜀, 공중 6~13·18~25번에만 나아감) + 부풀기 3장 + 터짐 15장. 거대 슬라임(제물)은 같은 그림을 크게 자른 것
        // 기준점은 cut_summons.ps1이 출력한 값 (칸을 바꾸면 다시 적는다)
        const string GiantAnimDir = "Assets/_Project/Art/Anims/GiantGolem";
        const string GiantPrefab = "Assets/_Project/Prefabs/Units/GiantGolem.prefab";
        const string MinionAnimDir = "Assets/_Project/Art/Anims/Minion";
        static readonly (string dir, string prefix, Vector2 pivot)[] SummonFrameSets =
        {
            (GolemAnimDir, "GolemNew_Idle_", new Vector2(0.510f, 0.007f)),
            (GolemAnimDir, "GolemNew_Attack_", new Vector2(0.486f, 0.000f)),
            (GiantAnimDir, "Giant_Rise_", new Vector2(0.473f, 0.079f)),
            (GiantAnimDir, "Giant_Walk_", new Vector2(0.491f, 0.016f)),   // 12/16 새 시트 "거대 골렘 걷기"
            (GiantAnimDir, "Giant_Attack_", new Vector2(0.500f, 0.036f)),
            (SlimeAnimDir, "SlimeNew_Move_", new Vector2(0.502f, 0.031f)),
            (SlimeAnimDir, "SlimeNew_Swell_", new Vector2(0.500f, 0.052f)),
            (SlimeAnimDir, "SlimeNew_Burst_", new Vector2(0.497f, 0.246f)),
            (SlimeAnimDir, "GiantSlime_Move_", new Vector2(0.503f, 0.031f)),
            (SlimeAnimDir, "GiantSlime_Burst_", new Vector2(0.497f, 0.246f)),
            (MinionAnimDir, "Minion_Walk_", new Vector2(0.482f, 0.046f)),
            (MinionAnimDir, "Minion_Attack_", new Vector2(0.437f, 0.031f)),
        };
        // 제물 소환 그림 배치: 시트의 제단(1번 칸)이 게임 제단 그림과 같은 크기 (cut_summons.ps1 kRise = 0.2717)
        //   기준점 = 시트 제단 바닥 가운데 → 게임 제단 그림 안의 제단 가운데(그림 가운데보다 10px 왼쪽), 바닥 = AltarBottom
        //   끝 그림 거대 골렘 발 = 시트에서 제단보다 오른쪽 30px, 위 16px. 걷기·공격 그림은 끝 그림의 1.1배 (kGiant / kRise)
        const float RiseK = 0.2717f;
        static readonly Vector2 RiseOffset = new Vector2(-10f / 128f, AltarBottom);
        static readonly Vector2 GiantFeetOffset = new Vector2(30f * RiseK / 128f, 16f * RiseK / 128f);
        const float RiseGrow = (1.6f * 108f / 578f) / RiseK;

        static Sprite SummonFrame(string dir, string prefix, int cell) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(dir + "/" + prefix + cell.ToString("00") + ".png");

        static SpriteAnimData FramesAnim(string dir, string assetName, string prefix, IEnumerable<int> cells, float fps, bool loop, int eventFrame)
        {
            Sprite[] frames = cells.Select(c => SummonFrame(dir, prefix, c)).ToArray();
            if (frames.Any(f => f == null)) Debug.LogError("[Art] 없는 프레임: " + assetName);
            SpriteAnimData anim = StillAnim(dir, assetName, frames[0], 1, fps, loop, eventFrame);
            anim.frames = frames;
            EditorUtility.SetDirty(anim);
            return anim;
        }

        static void UpdateSummonUnits()
        {
            if (SummonFrame(GolemAnimDir, "GolemNew_Idle_", 0) == null || SummonFrame(SlimeAnimDir, "SlimeNew_Move_", 0) == null)
            { Debug.LogError("[Art] 골렘·슬라임 프레임이 없습니다: Tools/cut_summons.ps1을 먼저 실행"); return; }
            foreach (var set in SummonFrameSets)
                foreach (string file in Directory.GetFiles(set.dir, set.prefix + "*.png"))
                    Import(file.Replace('\\', '/'), SpriteAlignment.Custom, set.pivot, 512);

            // 일반 골렘: 공격 17장 16fps = 1.06초 (주먹 간격 1.2초보다 짧게), 7번(17번 칸)에 피해
            GameObject root = PrefabUtility.LoadPrefabContents(GolemPrefab);
            var golem = root.GetComponent<GolemUnit>();
            SpriteAnimData golemIdle = FramesAnim(GolemAnimDir, "Anim_GolemNew_Idle", "GolemNew_Idle_", Enumerable.Range(0, 36), 12f, true, -1);
            golem.body.GetComponent<SpriteRenderer>().sprite = golemIdle.frames[0];
            golem.body.startAnim = golemIdle;
            golem.idle = golemIdle;
            golem.attack = FramesAnim(GolemAnimDir, "Anim_GolemNew_Attack", "GolemNew_Attack_",
                new[] { 0, 2, 4, 6, 7, 8, 16, 17, 18, 20, 22, 24, 26, 28, 30, 32, 34 }, 16f, false, 7);
            golem.slamRadius = 0f;
            golem.barHeight = 0.98f;   // 숨 쉴 때 가장 큰 키 0.93칸 위
            PrefabUtility.SaveAsPrefabAsset(root, GolemPrefab);
            PrefabUtility.UnloadPrefabContents(root);

            // 거대 골렘 프리팹 = 골렘 프리팹 복사본 (체력바·그림자 짜임 같음) + 큰 그림, 내려찍기
            if (AssetDatabase.LoadAssetAtPath<GameObject>(GiantPrefab) == null) AssetDatabase.CopyAsset(GolemPrefab, GiantPrefab);
            root = PrefabUtility.LoadPrefabContents(GiantPrefab);
            root.name = "GiantGolem";
            var giant = root.GetComponent<GolemUnit>();
            // 대기 = 공격 끝(30~35번)을 앞뒤로 오가며 천천히 (숨쉬기)
            SpriteAnimData giantIdle = FramesAnim(GiantAnimDir, "Anim_Giant_Idle", "Giant_Attack_", new[] { 30, 31, 32, 33, 34, 35, 34, 33, 32, 31 }, 8f, true, -1);
            giant.body.GetComponent<SpriteRenderer>().sprite = giantIdle.frames[0];
            giant.body.startAnim = giantIdle;
            giant.idle = giantIdle;
            giant.walk = FramesAnim(GiantAnimDir, "Anim_Giant_Walk", "Giant_Walk_", Enumerable.Range(0, 36), 24f, true, -1);
            // 공격 24장 14fps = 1.7초, 12번(16번 칸 = 땅에 닿음)에 반경 피해. 주먹이 칸 위로 잘린 11~14번은 뺌
            giant.attack = FramesAnim(GiantAnimDir, "Anim_Giant_Attack", "Giant_Attack_",
                new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 16, 17, 18, 19, 20, 22, 24, 26, 28, 30, 32, 34 }, 14f, false, 12);
            giant.slamRadius = 1.2f;
            giant.bodyHalfWidth = 0.62f;
            giant.blockRadius = 0.75f;
            giant.aimHeight = 0.65f;
            giant.barHeight = 1.5f;
            giant.shadowSize = new Vector2(1.35f, 0.4f);
            PrefabUtility.SaveAsPrefabAsset(root, GiantPrefab);
            PrefabUtility.UnloadPrefabContents(root);

            root = PrefabUtility.LoadPrefabContents(AltarPrefab);
            var altar = root.GetComponent<GolemAltarTower>();
            altar.giantPrefab = AssetDatabase.LoadAssetAtPath<GolemUnit>(GiantPrefab);
            altar.riseAnim = FramesAnim(GiantAnimDir, "Anim_Giant_Rise", "Giant_Rise_", Enumerable.Range(1, 35), 14f, false, -1);   // 2.5초
            altar.riseOffset = RiseOffset;
            altar.giantOffset = GiantFeetOffset;
            altar.riseGrow = RiseGrow;
            PrefabUtility.SaveAsPrefabAsset(root, AltarPrefab);
            PrefabUtility.UnloadPrefabContents(root);

            // 슬라임: 이동 36장 24fps (재생 배율 1.3 → 두 번 뛰는 데 1.15초)
            root = PrefabUtility.LoadPrefabContents(SlimePrefab);
            var slime = root.GetComponent<SlimeUnit>();
            SpriteAnimData still = FramesAnim(SlimeAnimDir, "Anim_SlimeNew_Still", "SlimeNew_Move_", new[] { 0 }, 6f, true, -1);   // 한 장 = 코드가 출렁임
            slime.body.GetComponent<SpriteRenderer>().sprite = still.frames[0];
            slime.body.startAnim = still;
            slime.idle = still;
            slime.move = FramesAnim(SlimeAnimDir, "Anim_SlimeNew_Move", "SlimeNew_Move_", Enumerable.Range(0, 36), 24f, true, -1);
            slime.airFrom = 6; slime.airTo = 13; slime.airFrom2 = 18; slime.airTo2 = 25;
            slime.hopLift = 0.1f;
            slime.leap = FramesAnim(SlimeAnimDir, "Anim_SlimeNew_Leap", "SlimeNew_Move_", new[] { 8, 9, 10, 11 }, 12f, true, -1);
            // 터짐 = 부풀기 3장 + 터짐 15장 16fps, 3번(21번 칸 = 펑)에 피해 (예전과 같은 박자)
            SpriteAnimData burst = FramesAnim(SlimeAnimDir, "Anim_SlimeNew_Burst", "SlimeNew_Swell_", new[] { 15, 18, 20 }, 16f, false, 3);
            burst.frames = burst.frames.Concat(Enumerable.Range(21, 15).Select(c => SummonFrame(SlimeAnimDir, "SlimeNew_Burst_", c))).ToArray();
            EditorUtility.SetDirty(burst);
            slime.burst = burst;
            PrefabUtility.SaveAsPrefabAsset(root, SlimePrefab);
            PrefabUtility.UnloadPrefabContents(root);

            // 거대 슬라임 (제물): 웅크림 0~5 → 공중 8~11 → 착지 14~16 → 터짐 21~35 (0번에 피해)
            root = PrefabUtility.LoadPrefabContents(NestPrefab);
            var nest = root.GetComponent<SlimeNestTower>();
            nest.giantSquash = FramesAnim(SlimeAnimDir, "Anim_GiantSlime_Squash", "GiantSlime_Move_", Enumerable.Range(0, 6), 14f, false, -1);
            nest.giantFly = FramesAnim(SlimeAnimDir, "Anim_GiantSlime_Fly", "GiantSlime_Move_", new[] { 8, 9, 10, 11 }, 12f, true, -1);
            nest.giantLand = FramesAnim(SlimeAnimDir, "Anim_GiantSlime_Land", "GiantSlime_Move_", new[] { 14, 15, 16 }, 16f, false, -1);
            nest.giantBurst = FramesAnim(SlimeAnimDir, "Anim_GiantSlime_Burst", "GiantSlime_Burst_", Enumerable.Range(21, 15), 16f, false, 0);
            PrefabUtility.SaveAsPrefabAsset(root, NestPrefab);
            PrefabUtility.UnloadPrefabContents(root);

            // 언데드 하수인 (묘지): 해골 병사 (12/16 "언데드 걷기", "언데드 공ㅇ격"). 인간 유닛과 같은 크기 (HumanUnit.ArtScale)
            //   걷기 36장 30fps. 공격 22장 20fps = 1.1초, 10번(15번 칸 = 칼이 앞으로 뻗음)에 피해. 대기 = 공격 0번 (서 있는 자세)
            root = PrefabUtility.LoadPrefabContents(CryptPrefab);
            var crypt = root.GetComponent<UndeadCryptTower>();
            crypt.skeletonWalk = FramesAnim(MinionAnimDir, "Anim_Minion_Walk", "Minion_Walk_", Enumerable.Range(0, 36), 30f, true, -1);
            crypt.skeletonIdle = FramesAnim(MinionAnimDir, "Anim_Minion_Idle", "Minion_Attack_", new[] { 0 }, 6f, true, -1);
            crypt.skeletonAttack = FramesAnim(MinionAnimDir, "Anim_Minion_Attack", "Minion_Attack_",
                new[] { 0, 2, 4, 6, 7, 8, 9, 10, 11, 12, 15, 16, 18, 20, 22, 24, 25, 26, 27, 28, 29, 30 }, 20f, false, 10);
            PrefabUtility.SaveAsPrefabAsset(root, CryptPrefab);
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
            archer.nockLead = ArcherNockLead * ArcherScale;      // 활 손잡이 → 화살촉 (12/16)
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
