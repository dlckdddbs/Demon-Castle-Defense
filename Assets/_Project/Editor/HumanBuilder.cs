using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 인간(적) 그림 적용: 몽둥이병·검병·방패병·궁수 걷기/공격 애니메이션 + 골렘 주먹 애니메이션.
    //   - 프레임은 Tools/cut_humans.ps1, cut_sheets.ps1(골렘 공격)로 자른 것
    //   - 몽둥이병(가장 약한 병종) 데이터를 새로 만들고, 웨이브 1·2의 첫 무리를 몽둥이병으로 바꾼다
    // 메뉴: Tools > 인간 그림 적용
    // 배치: -executeMethod DemonCastle.EditorTools.HumanBuilder.Build
    public static class HumanBuilder
    {
        const string AnimRoot = "Assets/_Project/Art/Anims";
        const string HumanDir = "Assets/_Project/Data/Humans";
        const string HumanPrefab = "Assets/_Project/Prefabs/Human.prefab";
        const string GolemPrefab = "Assets/_Project/Prefabs/Units/Golem.prefab";
        const string StagePath = "Assets/_Project/Data/Stages/Stage_01.asset";

        // cut_humans.ps1 / cut_sheets.ps1 출력 (각 시트 0번 프레임의 발 가운데)
        static readonly (string folder, string prefix, Vector2 pivot)[] FrameSets =
        {
            ("Humans/Clubman", "Clubman_Walk_", new Vector2(0.532f, 0.023f)),
            ("Humans/Clubman", "Clubman_Attack_", new Vector2(0.435f, 0.007f)),
            ("Humans/Swordsman", "Swordsman_Walk_", new Vector2(0.499f, 0.011f)),
            ("Humans/Swordsman", "Swordsman_Attack_", new Vector2(0.387f, 0.006f)),
            ("Humans/Shieldman", "Shieldman_Walk_", new Vector2(0.510f, 0.018f)),
            ("Humans/Shieldman", "Shieldman_Attack_", new Vector2(0.416f, 0.007f)),
            ("Humans/Archer", "Archer_Walk_", new Vector2(0.495f, 0.011f)),
            ("Humans/Archer", "Archer_Attack_", new Vector2(0.317f, 0.008f)),   // 날아가는 화살을 지운 뒤 (게임이 화살을 쏜다)
            ("Golem", "Golem_Attack_", new Vector2(0.523f, 0.044f)),
        };

        static readonly int[] Walk = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };          // 6프레임 걸음 2번
        static readonly int[] Swing = { 0, 3, 5, 7, 9, 11, 13, 14, 15, 16, 17, 19, 21, 24, 27, 31 };   // 8번째 = 15 (맞는 순간)
        static readonly int[] Bash = { 0, 2, 4, 6, 7, 8, 9, 10, 11, 12, 13, 14, 16, 19, 23, 28 };      // 8번째 = 11 (방패로 밀침)
        static readonly int[] Bow = { 0, 3, 5, 7, 9, 11, 13, 15, 17, 18, 19, 20, 22, 25, 29, 33 };     // 10번째 = 19 (시위를 놓음)

        [MenuItem("Tools/인간 그림 적용")]
        public static void Build()
        {
            foreach (var set in FrameSets)
                foreach (string file in System.IO.Directory.GetFiles(AnimRoot + "/" + set.folder, set.prefix + "*.png"))
                    ArtBuilder.Import(file.Replace('\\', '/'), SpriteAlignment.Custom, set.pivot, 256);

            // ---------- 인간 ----------
            HumanData club = HumanAsset("Human_Clubman", h =>
            {
                h.id = "clubman"; h.maxHp = 22; h.armor = 0; h.moveSpeed = 1.15f; h.castleDamage = 1; h.goldReward = 4;
                h.placeholderColor = new Color(0.55f, 0.45f, 0.35f);
            });
            club.displayName = "몽둥이병";
            SetAnims(club, "Clubman", Swing, 8, 3, 1f);

            HumanData sword = HumanAsset("Human_Footman", null);
            sword.displayName = "검병";
            SetAnims(sword, "Swordsman", Swing, 8, 4, 1f);

            HumanData shield = HumanAsset("Human_Shieldman", null);
            shield.displayName = "방패병";
            SetAnims(shield, "Shieldman", Bash, 8, 5, 1.1f);

            HumanData archer = HumanAsset("Human_Archer", null);
            archer.displayName = "궁수";
            archer.ranged = true;          // 골렘에게 막히지 않고 멀리서 쏜다
            archer.attackRange = 2.2f;
            SetAnims(archer, "Archer", Bow, 10, 3, 1.2f);

            // ---------- 웨이브: 처음 두 웨이브는 마을 사람(몽둥이병)부터 ----------
            var stage = AssetDatabase.LoadAssetAtPath<StageData>(StagePath);
            if (stage != null && stage.waves.Count >= 2)
            {
                stage.waves[0].groups[0].human = club;
                stage.waves[1].groups[0].human = club;
                EditorUtility.SetDirty(stage);
            }

            // ---------- 프리팹 ----------
            UpdateHumanPrefab();
            UpdateGolemPrefab();

            AssetDatabase.SaveAssets();
            Debug.Log("[Human] 인간 그림 적용 완료");
        }

        static HumanData HumanAsset(string name, System.Action<HumanData> initIfNew)
        {
            string path = HumanDir + "/" + name + ".asset";
            var h = AssetDatabase.LoadAssetAtPath<HumanData>(path);
            if (h == null)
            {
                h = ScriptableObject.CreateInstance<HumanData>();
                initIfNew?.Invoke(h);
                AssetDatabase.CreateAsset(h, path);
            }
            EditorUtility.SetDirty(h);
            return h;
        }

        static void SetAnims(HumanData h, string unit, int[] attackCells, int hitIndex, int damage, float interval)
        {
            string folder = "Humans/" + unit;
            h.walk = Anim(folder, "Anim_" + unit + "_Walk", unit + "_Walk_", Walk, 10f, true, -1);
            h.attack = Anim(folder, "Anim_" + unit + "_Attack", unit + "_Attack_", attackCells, 16f, false, hitIndex);
            h.idle = Anim(folder, "Anim_" + unit + "_Idle", unit + "_Attack_", new[] { 0 }, 1f, true, -1);   // 막혀서 기다릴 때: 공격 준비 자세
            h.attackDamage = damage;
            h.attackInterval = interval;
        }

        static Sprite Frame(string folder, string prefix, int cell) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(AnimRoot + "/" + folder + "/" + prefix + cell.ToString("00") + ".png");

        static SpriteAnimData Anim(string folder, string assetName, string prefix, int[] cells, float fps, bool loop, int eventFrame)
        {
            Sprite[] frames = cells.Select(c => Frame(folder, prefix, c)).ToArray();
            if (frames.Any(f => f == null)) Debug.LogError("[Human] 없는 프레임: " + assetName);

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

        // 인간 프리팹의 몸(원)에 애니메이터를 붙인다. 그림이 없는 병종은 지금처럼 원으로 보인다.
        static void UpdateHumanPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HumanPrefab);
            var unit = root.GetComponent<HumanUnit>();
            var animator = unit.body.GetComponent<SpriteAnimator>();
            if (animator == null) animator = unit.body.gameObject.AddComponent<SpriteAnimator>();
            unit.anim = animator;
            unit.arrowPrefab = AssetDatabase.LoadAssetAtPath<Projectile>("Assets/_Project/Prefabs/Arrow.prefab");   // 인간 궁수 → 골렘
            PrefabUtility.SaveAsPrefabAsset(root, HumanPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void UpdateGolemPrefab()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(GolemPrefab);
            var golem = root.GetComponent<GolemUnit>();
            golem.attack = Anim("Golem", "Anim_Golem_Attack", "Golem_Attack_",
                new[] { 0, 3, 5, 7, 9, 11, 13, 14, 15, 16, 17, 19, 21, 24, 28, 32 }, 16f, false, 7);   // 7번째 = 14 (내려찍음)
            PrefabUtility.SaveAsPrefabAsset(root, GolemPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
