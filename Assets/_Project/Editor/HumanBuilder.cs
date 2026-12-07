using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 인간(적) 그림 적용: 몽둥이병·검병·방패병·궁수 걷기/공격 애니메이션 + 골렘 주먹 애니메이션.
    //   - 프레임은 Tools/cut_humans.ps1(예전 픽셀아트), cut_sheets.ps1(골렘 공격), cut_newstyle.ps1(새 화풍: 방패병·몽둥이병·궁수)로 자른 것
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
            // 새 화풍 (Tools/cut_newstyle.ps1 출력). 기준점 x = 한 바퀴 동안 땅에 닿은 발 위치의 평균, 공격은 걷기와 같은 x
            ("Humans/Shieldman", "Shieldman_NewWalk_", new Vector2(0.369f, 0.036f)),
            ("Humans/Shieldman", "Shieldman_FrontWalk_", new Vector2(0.469f, 0.049f)),
            ("Humans/Shieldman", "Shieldman_BackWalk_", new Vector2(0.517f, 0.048f)),
            ("Humans/Shieldman", "Shieldman_NewAttack_", new Vector2(0.400f, 0.031f)),
            ("Humans/Clubman", "Clubman_NewWalk_", new Vector2(0.445f, 0.037f)),
            ("Humans/Clubman", "Clubman_FrontWalk_", new Vector2(0.469f, 0.052f)),
            ("Humans/Clubman", "Clubman_BackWalk_", new Vector2(0.545f, 0.053f)),
            ("Humans/Clubman", "Clubman_NewAttack_", new Vector2(0.463f, 0.034f)),
            ("Humans/Archer", "Archer_NewWalk_", new Vector2(0.451f, 0.050f)),
            ("Humans/Archer", "Archer_FrontWalk_", new Vector2(0.462f, 0.049f)),
            ("Humans/Archer", "Archer_BackWalk_", new Vector2(0.545f, 0.051f)),
            ("Humans/Archer", "Archer_NewAttack_", new Vector2(0.397f, 0.046f)),
        };

        // 새 화풍 병종 하나 (2026-12-05 Ether 시트, 42px). 파일 이름 = {unit}_NewWalk_ / _FrontWalk_ / _BackWalk_ / _NewAttack_ + 시트 칸 번호.
        //   옆 걷기 fps = 속도 / stride (stride = 디딘 발이 프레임마다 뒤로 가는 거리, 칸) → 발이 땅에서 미끄러지지 않는다.
        //   앞·뒤 걷기는 한 바퀴 시간을 옆 걷기와 같게 해서 방향이 바뀌어도 걸음 박자가 같다.
        //   stand = 서 있는 자세(공격 시트 칸) → 골렘에게 막혀 기다릴 때. 공격 첫 프레임과 같아서 튀지 않는다.
        class NewStyle
        {
            public string unit;
            public int[] side, front, back;
            public float stride, speed;
            public int stand;
            public int[] attack;
            public int hit;   // 공격에서 피해가 들어가는(화살이 나가는) 프레임의 순번
        }

        static int[] Cells(int from, int count) => Enumerable.Range(from, count).ToArray();

        static readonly NewStyle ShieldNew = new NewStyle
        {
            unit = "Shieldman",
            side = Cells(18, 16), front = Cells(13, 14), back = Cells(18, 16),
            stride = 0.01439f,
            // 무겁고 느린 방패병. 0.85 → 0.65 → 0.45 (12/5): 42px로 작아지면서 같은 속도에 걸음이 빨라져서 예전 박자(약 0.5초)로 되돌림
            speed = 0.45f,
            stand = 1,   // 공격 시트 0번은 땅선이 달라서 1번이 서 있는 자세
            // 준비 1~7 → 밀기 8, 9, 10(방패가 닿는 순간 = 8번째) → 버티기 11~13 → 돌아오기 8, 7, 2, 1 (시트에 없어서 거꾸로 재생)
            attack = new[] { 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 8, 7, 2, 1 },
            hit = 8,
        };

        static readonly NewStyle ClubNew = new NewStyle
        {
            unit = "Clubman",
            side = Cells(19, 16), front = Cells(10, 13), back = new[] { 13, 14, 15, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27 },
            stride = 0.01813f,
            // 가볍고 빠른 농민병. 1.15 → 0.80 (12/5): 방패병과 같은 비율(×0.69)로 줄임. 1.15면 다리가 60fps로 돌았다
            speed = 0.80f,
            stand = 0,
            // 서기 0 → 몽둥이를 머리 뒤로 3~11 → 내려침 14 → 맞는 순간 15(8번째) → 버팀 16~21 → 돌아옴 23~27 → 서기 30
            attack = new[] { 0, 3, 5, 7, 9, 11, 14, 15, 16, 17, 19, 21, 23, 25, 27, 30 },
            hit = 7,
        };

        static readonly NewStyle ArcherNew = new NewStyle
        {
            unit = "Archer",
            side = Cells(13, 15), front = new[] { 18, 19, 20, 21, 22, 23, 25, 26, 27, 28, 29, 30 }, back = new[] { 4, 5, 6, 7, 8, 9, 11, 12, 13, 14, 15, 16 },
            stride = 0.01658f,
            // 1.0 → 0.69 (12/5): 방패병과 같은 비율(×0.69)로 줄임
            speed = 0.69f,
            stand = 0,
            // 서기 0 → 화살 꺼내기 3~6 → 걸기 8, 10 → 당기기 12~16 → 겨누기 20, 23 → 쏨 25(13번째) → 서기로 27~34
            attack = new[] { 0, 3, 4, 5, 6, 8, 10, 12, 14, 16, 20, 23, 25, 27, 30, 34 },
            hit = 12,
        };

        // 새 그림 확인용: 모든 무리를 방패병으로 (false = 웨이브에 적힌 병종). 12/5 몽둥이병·궁수가 들어와서 끔
        const bool ShieldmanOnly = false;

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
            ApplyNewStyle(club, ClubNew);

            HumanData sword = HumanAsset("Human_Footman", null);
            sword.displayName = "검병";
            SetAnims(sword, "Swordsman", Swing, 8, 4, 1f);

            HumanData shield = HumanAsset("Human_Shieldman", null);
            shield.displayName = "방패병";
            SetAnims(shield, "Shieldman", Bash, 8, 5, 1.1f);
            ApplyNewStyle(shield, ShieldNew);

            HumanData archer = HumanAsset("Human_Archer", null);
            archer.displayName = "궁수";
            archer.ranged = true;          // 골렘에게 막히지 않고 멀리서 쏜다
            archer.attackRange = 2.2f;
            SetAnims(archer, "Archer", Bow, 10, 3, 1.2f);
            ApplyNewStyle(archer, ArcherNew);   // 화살은 HumanUnit.bowOffset(0.2, 0.28)에서 나간다 = 새 그림의 활(0.21, 0.27)과 같은 자리

            // ---------- 웨이브: 처음 두 웨이브는 마을 사람(몽둥이병)부터 ----------
            var stage = AssetDatabase.LoadAssetAtPath<StageData>(StagePath);
            if (stage != null && stage.waves.Count >= 2)
            {
                stage.waves[0].groups[0].human = club;
                stage.waves[1].groups[0].human = club;
                EditorUtility.SetDirty(stage);
            }
            if (stage != null)
            {
                stage.onlyHuman = ShieldmanOnly ? shield : null;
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

        // 새 화풍 시트가 잘려 있으면 걷기(옆·앞·뒤)·대기·공격과 이동 속도를 그것으로 바꾼다. 아직 없는 병종은 예전 그림 그대로.
        // 앞·뒤 걷기가 없으면 HumanUnit이 옆 걷기로 대신한다.
        static void ApplyNewStyle(HumanData h, NewStyle s)
        {
            string folder = "Humans/" + s.unit;
            if (Frame(folder, s.unit + "_NewWalk_", s.side[0]) == null) return;

            // 걷기 fps = 이동 속도 / 프레임당 발 이동 (둔화 때는 HumanUnit이 재생도 같이 늦춘다)
            h.moveSpeed = s.speed;
            float sideFps = s.speed / s.stride;
            float cyclesPerSec = sideFps / s.side.Length;
            h.walk = Anim(folder, "Anim_" + s.unit + "_Walk", s.unit + "_NewWalk_", s.side, sideFps, true, -1);
            h.walkDown = Frame(folder, s.unit + "_FrontWalk_", s.front[0]) != null
                ? Anim(folder, "Anim_" + s.unit + "_WalkDown", s.unit + "_FrontWalk_", s.front, cyclesPerSec * s.front.Length, true, -1)
                : null;
            h.walkUp = Frame(folder, s.unit + "_BackWalk_", s.back[0]) != null
                ? Anim(folder, "Anim_" + s.unit + "_WalkUp", s.unit + "_BackWalk_", s.back, cyclesPerSec * s.back.Length, true, -1)
                : null;
            if (Frame(folder, s.unit + "_NewAttack_", s.attack[0]) == null) return;
            h.idle = Anim(folder, "Anim_" + s.unit + "_Idle", s.unit + "_NewAttack_", new[] { s.stand }, 1f, true, -1);
            h.attack = Anim(folder, "Anim_" + s.unit + "_Attack", s.unit + "_NewAttack_", s.attack, 16f, false, s.hit);
            Debug.Log($"[Human] {s.unit}: 속도 {s.speed}, 옆 걷기 {sideFps:F1}fps (한 바퀴 {1f / cyclesPerSec:F2}초)");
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
