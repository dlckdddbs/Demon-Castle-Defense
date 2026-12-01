using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 2단계: 소환 타워 (슬라임 둥지, 골렘 제단) 적용.
    //   - Art/Anims/{Slime, Golem, SlimeNest, GolemAltar} 프레임 (Tools/cut_sheets.ps1로 자름) 가져오기 설정
    //   - 애니메이션 데이터, 프리팹 (둥지·슬라임·제단·골렘), 타워·인간 수치, 건설 메뉴 잠금 해제
    // 메뉴: Tools > 2단계 적용 (소환 타워)
    // 배치: -executeMethod DemonCastle.EditorTools.SummonBuilder.Build
    public static class SummonBuilder
    {
        const string AnimRoot = "Assets/_Project/Art/Anims";
        const string TowerPrefabDir = "Assets/_Project/Prefabs/Towers";
        const string UnitPrefabDir = "Assets/_Project/Prefabs/Units";
        const string DataDir = "Assets/_Project/Data";

        // cut_sheets.ps1 출력: 각 시트의 0번 프레임 발 가운데
        static readonly (string folder, string prefix, Vector2 pivot)[] FrameSets =
        {
            ("Slime", "Slime_Move_", new Vector2(0.490f, 0.015f)),
            ("Slime", "Slime_Burst_", new Vector2(0.498f, 0.273f)),   // 제자리 폭발 (예전 옆으로 날아가는 Slime_Attack_ 대신)
            ("Golem", "Golem_Idle_", new Vector2(0.496f, 0.012f)),
            ("Golem", "Golem_Move_", new Vector2(0.482f, 0.028f)),
            ("SlimeNest", "Nest_", new Vector2(0.500f, 0.007f)),
            ("GolemAltar", "Altar_Idle_", new Vector2(0.498f, 0.008f)),
            ("GolemAltar", "Altar_Summon_", new Vector2(0.500f, 0.008f)),
        };

        const float BuildingBottom = -0.36f;   // 해골 궁수 망루와 같은 높이 (배경 돌 원 위)

        [MenuItem("Tools/2단계 적용 (소환 타워)")]
        public static void Build()
        {
            SB.MakeSprites();
            SB.EnsureFolder(UnitPrefabDir);
            ImportFrames();

            // ---------- 애니메이션 ----------
            var slimeIdle = Anim("Slime", "Anim_Slime_Idle", "Slime_Move_", new[] { 0, 1, 2, 3, 4, 5, 4, 3, 2, 1 }, 10f, true, -1);
            var slimeMove = Anim("Slime", "Anim_Slime_Move", "Slime_Move_", new[] { 0, 2, 4, 6, 7, 8, 9, 10, 11, 12, 14, 16 }, 14f, true, -1);
            var slimeLeap = Anim("Slime", "Anim_Slime_Leap", "Slime_Move_", new[] { 6, 7, 8, 9, 10 }, 14f, false, -1);   // 덮칠 때 공중 자세 (끝 프레임 유지)
            var slimeBurst = Anim("Slime", "Anim_Slime_Burst", "Slime_Burst_", new[] { 10, 12, 13, 14, 15, 16, 17, 18, 20, 22, 24, 26, 28, 30, 32, 34, 35 }, 16f, false, 3);   // 3 = 14번 (펑)
            var golemIdle = Anim("Golem", "Anim_Golem_Idle", "Golem_Idle_", new[] { 0, 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33 }, 8f, true, -1);
            Anim("Golem", "Anim_Golem_Move", "Golem_Move_", new[] { 6, 8, 10, 12, 14, 16, 18, 20, 22 }, 10f, true, -1);   // 나중에 (방어 지점 옮기기 등)
            var nestIdle = Anim("SlimeNest", "Anim_Nest_Idle", "Nest_", new[] { 0, 1, 2, 3, 2, 1 }, 6f, true, -1);
            var nestSummon = Anim("SlimeNest", "Anim_Nest_Summon", "Nest_", new[] { 4, 6, 8, 10, 12, 14, 16, 18, 20, 23, 27, 31 }, 12f, false, 5);   // 5 = 14번 (입이 가장 크게)
            var altarIdle = Anim("GolemAltar", "Anim_Altar_Idle", "Altar_Idle_", new[] { 0, 4, 9, 13, 18, 22, 27, 31 }, 6f, true, -1);
            var altarSummon = Anim("GolemAltar", "Anim_Altar_Summon", "Altar_Summon_", new[] { 0, 6, 10, 12, 13, 14, 15, 16, 17, 19, 22, 28 }, 12f, false, 6);   // 6 = 15번 (수정이 번쩍)

            // ---------- 프리팹 ----------
            SlimeUnit slime = MakeSlimePrefab(slimeIdle, slimeMove, slimeLeap, slimeBurst);
            GolemUnit golem = MakeGolemPrefab(golemIdle);
            SlimeNestTower nest = MakeNestPrefab(nestIdle, nestSummon, slime);
            GolemAltarTower altar = MakeAltarPrefab(altarIdle, altarSummon, golem);

            // ---------- 수치·잠금 해제 ----------
            var slimeData = AssetDatabase.LoadAssetAtPath<TowerData>(DataDir + "/Towers/Tower_SlimeNest.asset");
            slimeData.prefab = nest;
            slimeData.icon = Frame("SlimeNest", "Nest_", 0);
            slimeData.description = "입을 벌려 작은 슬라임을 낳는다. 슬라임은 인간에게 뛰어들어 터지며 주변을 느리게 만든다.";
            slimeData.buildCost = 80;
            slimeData.range = 3f; slimeData.damage = 18; slimeData.summonInterval = 4f; slimeData.maxSummons = 2;
            slimeData.summonMoveSpeed = 1.8f; slimeData.aoeRadius = 0.8f; slimeData.slowPercent = 0.3f; slimeData.slowDuration = 2f;
            EditorUtility.SetDirty(slimeData);

            var golemData = AssetDatabase.LoadAssetAtPath<TowerData>(DataDir + "/Towers/Tower_GolemAltar.asset");
            golemData.prefab = altar;
            golemData.description = "가장 가까운 길에 골렘을 불러 인간을 3명까지 막는다. 쓰러지면 12초 뒤 다시 소환한다.";
            golemData.buildCost = 90;
            golemData.range = 2.5f; golemData.damage = 10; golemData.summonHp = 150; golemData.blockCount = 3;
            golemData.summonAttackInterval = 1f; golemData.respawnDelay = 12f;
            EditorUtility.SetDirty(golemData);

            SetHumanAttack("Human_Footman", 4, 1f);
            SetHumanAttack("Human_Shieldman", 5, 1.1f);
            SetHumanAttack("Human_Archer", 3, 1f);

            AssetDatabase.SaveAssets();
            Debug.Log("[Summon] 2단계 소환 타워 적용 완료");
        }

        // ---------- 그림 ----------

        static void ImportFrames()
        {
            foreach (var set in FrameSets)
                foreach (string file in System.IO.Directory.GetFiles(AnimRoot + "/" + set.folder, set.prefix + "*.png"))
                    ArtBuilder.Import(file.Replace('\\', '/'), SpriteAlignment.Custom, set.pivot, 256);
        }

        static Sprite Frame(string folder, string prefix, int cell) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(AnimRoot + "/" + folder + "/" + prefix + cell.ToString("00") + ".png");

        static SpriteAnimData Anim(string folder, string assetName, string prefix, int[] cells, float fps, bool loop, int eventFrame)
        {
            Sprite[] frames = cells.Select(c => Frame(folder, prefix, c)).ToArray();
            if (frames.Any(f => f == null)) Debug.LogError("[Summon] 없는 프레임: " + assetName);

            string path = AnimRoot + "/" + folder + "/" + assetName + ".asset";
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

        static SpriteAnimator AddAnimatedBody(Transform parent, SpriteAnimData startAnim, Vector2 localPos, int order)
        {
            SpriteRenderer sr = SB.AddSprite(parent, "Body", startAnim.frames[0], localPos, Vector2.one, Color.white, order);
            var animator = sr.gameObject.AddComponent<SpriteAnimator>();
            animator.startAnim = startAnim;
            return animator;
        }

        static T Save<T>(GameObject root, string path) where T : Component
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<T>();
        }

        // ---------- 소환 유닛 ----------

        static SlimeUnit MakeSlimePrefab(SpriteAnimData idle, SpriteAnimData move, SpriteAnimData leap, SpriteAnimData burst)
        {
            var root = new GameObject("Slime");
            var unit = root.AddComponent<SlimeUnit>();
            const float scale = 1.2f;   // 20px로 자른 그림이 길 위에서 작아 보여 24px로 (폭발 그림 폭 ≈ 피해 반경 0.8칸)
            unit.body = AddAnimatedBody(root.transform, idle, Vector2.zero, 0);
            unit.body.transform.localScale = Vector3.one * scale;
            unit.idle = idle;
            unit.move = move;
            unit.leap = leap;
            unit.burst = burst;
            unit.leapRange = 1.4f;
            return Save<SlimeUnit>(root, UnitPrefabDir + "/Slime.prefab");
        }

        static GolemUnit MakeGolemPrefab(SpriteAnimData idle)
        {
            var root = new GameObject("Golem");
            var unit = root.AddComponent<GolemUnit>();
            unit.body = AddAnimatedBody(root.transform, idle, Vector2.zero, 0);
            unit.idle = idle;
            unit.blockRadius = 0.6f;
            // 주먹 애니메이션은 HumanBuilder가 만든다 (있으면 다시 만들 때도 유지)
            unit.attack = AssetDatabase.LoadAssetAtPath<SpriteAnimData>(AnimRoot + "/Golem/Anim_Golem_Attack.asset");

            var bar = SB.Child(root.transform, "HpBar");
            bar.localPosition = new Vector3(0f, 0.92f, 0f);
            SB.AddSprite(bar, "Back", SB.square, Vector2.zero, new Vector2(unit.hpBarWidth + 0.04f, 0.1f), new Color(0.1f, 0.13f, 0.17f), 50);
            var fill = SB.AddSprite(bar, "Fill", SB.square, Vector2.zero, new Vector2(unit.hpBarWidth, 0.07f), SB.C("#4FD6C8"), 51);
            unit.hpBar = bar;
            unit.hpFill = fill.transform;
            return Save<GolemUnit>(root, UnitPrefabDir + "/Golem.prefab");
        }

        // ---------- 타워 ----------

        static SlimeNestTower MakeNestPrefab(SpriteAnimData idle, SpriteAnimData summon, SlimeUnit slime)
        {
            var root = new GameObject("Tower_SlimeNest");
            root.AddComponent<SortingGroup>();
            var tower = root.AddComponent<SlimeNestTower>();
            tower.body = AddAnimatedBody(root.transform, idle, new Vector2(0f, BuildingBottom), 0);
            tower.idle = idle;
            tower.summon = summon;
            tower.slimePrefab = slime;
            tower.mouthOffset = new Vector2(0.1f, 0.26f);
            return Save<SlimeNestTower>(root, TowerPrefabDir + "/Tower_SlimeNest.prefab");
        }

        static GolemAltarTower MakeAltarPrefab(SpriteAnimData idle, SpriteAnimData summon, GolemUnit golem)
        {
            var root = new GameObject("Tower_GolemAltar");
            root.AddComponent<SortingGroup>();
            var tower = root.AddComponent<GolemAltarTower>();
            tower.body = AddAnimatedBody(root.transform, idle, new Vector2(0f, BuildingBottom), 0);
            tower.idle = idle;
            tower.summon = summon;
            tower.golemPrefab = golem;
            tower.crystalOffset = new Vector2(0f, 0.33f);
            tower.beamSprite = SB.square;
            tower.glowSprite = SB.circle;
            return Save<GolemAltarTower>(root, TowerPrefabDir + "/Tower_GolemAltar.prefab");
        }

        static void SetHumanAttack(string asset, int damage, float interval)
        {
            var human = AssetDatabase.LoadAssetAtPath<HumanData>(DataDir + "/Humans/" + asset + ".asset");
            if (human == null) { Debug.LogWarning("[Summon] 인간 데이터 없음: " + asset); return; }
            human.attackDamage = damage;
            human.attackInterval = interval;
            EditorUtility.SetDirty(human);
        }
    }
}
