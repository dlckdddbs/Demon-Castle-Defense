using UnityEditor;
using UnityEngine;
using SB = DemonCastle.EditorTools.SkeletonBuilder;
using TC = DemonCastle.EditorTools.TowerCatalogBuilder;

namespace DemonCastle.EditorTools
{
    // 마왕 간부 3명 (기획서 v2.3 8장, 12/14 사용자 결정) 데이터와 임시 도형 프리팹.
    //   악마의 눈  : 주변 3.5칸 타워 공격력 +20%            (스테이지 1을 지켜 내면)
    //   강령술사   : 주변 3.5칸 소환 유닛 체력 +30%, 다시 소환 -20% (스테이지 2)
    //   흑기사     : 가까운 길에 나가 인간 2명을 막고 싸운다, 쓰러지면 15초 뒤 다시 (스테이지 3)
    // 그림은 임시 도형 (전용 그림이 오면 prefab만 바꾼다). 흑기사 유닛은 방패병 그림을 어둡게 칠해 쓴다.
    // 메뉴: Tools > 마왕 간부 넣기 / 배치: -executeMethod DemonCastle.EditorTools.GeneralCatalogBuilder.Build
    public static class GeneralCatalogBuilder
    {
        const string Dir = "Assets/_Project/Data/Generals";
        const string PrefabDir = "Assets/_Project/Prefabs/Generals";

        [MenuItem("Tools/마왕 간부 넣기")]
        public static void Build()
        {
            SB.MakeSprites();
            SB.EnsureFolder(Dir);
            SB.EnsureFolder(PrefabDir);
            var minion = AssetDatabase.LoadAssetAtPath<GolemUnit>("Assets/_Project/Prefabs/Units/Minion.prefab");
            var look = AssetDatabase.LoadAssetAtPath<HumanData>("Assets/_Project/Data/Humans/Human_Shieldman.asset");

            GeneralData eye = Asset("General_DemonEye");
            eye.id = "demon_eye";
            eye.displayName = "악마의 눈";
            eye.description = "탑 위에 떠 있는 커다란 눈. 주변 타워가 더 정확하게, 더 세게 쏜다.";
            eye.kind = GeneralKind.TowerDamage;
            eye.unlockStage = 1;
            eye.auraRadius = 3.5f;   // 기획서 2.5칸 ★ → 이 맵은 자리끼리 멀어 2.5면 타워 1개뿐 (12/14 임시)
            eye.towerDamageBonus = 0.2f;
            eye.placeholderColor = SB.C("#E0605A");
            eye.prefab = MakeEyePrefab(minion);
            EditorUtility.SetDirty(eye);

            GeneralData necro = Asset("General_Necromancer");
            necro.id = "necromancer";
            necro.displayName = "강령술사";
            necro.description = "해골 지팡이를 든 마법사. 주변 소환 유닛이 더 튼튼하고, 더 빨리 다시 나온다.";
            necro.kind = GeneralKind.SummonHp;
            necro.unlockStage = 2;
            necro.auraRadius = 3.5f;
            necro.summonHpBonus = 0.3f;
            necro.respawnBonus = 0.2f;
            necro.placeholderColor = SB.C("#7FD6A0");
            necro.prefab = MakeNecroPrefab(minion);
            EditorUtility.SetDirty(necro);

            GeneralData knight = Asset("General_BlackKnight");
            knight.id = "black_knight";
            knight.displayName = "흑기사";
            knight.description = "마왕의 검. 가장 가까운 길로 나가 인간을 막고 벤다.";
            knight.kind = GeneralKind.Fighter;
            knight.unlockStage = 3;
            knight.auraRadius = 1.2f;
            knight.fighterHp = 240;
            knight.fighterDamage = 14;
            knight.fighterBlock = 2;
            knight.fighterInterval = 1.1f;
            knight.fighterRespawn = 15f;
            knight.fighterLook = look;
            knight.fighterTint = new Color(0.42f, 0.36f, 0.6f);
            knight.placeholderColor = SB.C("#9C8CE0");
            knight.prefab = MakeKnightPrefab(minion);
            EditorUtility.SetDirty(knight);

            AssetDatabase.SaveAssets();
            Debug.Log("[Generals] 마왕 간부 3명 준비 완료");
        }

        static GeneralData Asset(string file)
        {
            string path = Dir + "/" + file + ".asset";
            var g = AssetDatabase.LoadAssetAtPath<GeneralData>(path);
            if (g != null) return g;
            g = ScriptableObject.CreateInstance<GeneralData>();
            AssetDatabase.CreateAsset(g, path);
            return g;
        }

        static GeneralTower Begin(string name, GolemUnit minion, out Transform t)
        {
            GameObject root = TC.Root(name);
            var tower = root.AddComponent<GeneralTower>();
            tower.fighterPrefab = minion;
            t = root.transform;
            // 주변 효과 범위 원 (바닥에 옅게, 크기·색은 GeneralTower.Init이 정한다)
            Sprite thin = SB.MakeSprite("RangeRing", 256, (x, y, s) =>
            {
                float d = SB.Dist(x, y, s);
                return d <= s * 0.5f && d >= s * 0.5f - 4f;
            });
            SpriteRenderer aura = SB.AddSprite(t, "Aura", thin, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.35f), -8);
            tower.auraRing = aura;
            return tower;
        }

        const float B = TC.Bottom;

        // 악마의 눈: 검은 돌기둥 위에 떠 있는 붉은 눈알
        static TowerBase MakeEyePrefab(GolemUnit minion)
        {
            GeneralTower tower = Begin("General_DemonEye", minion, out Transform t);
            TC.Plinth(t, 0.6f);
            TC.Part(t, "Pillar", SB.square, new Vector2(0f, B + 0.36f), new Vector2(0.26f, 0.46f), SB.C("#3B3046"), 2);
            TC.Part(t, "Claw", SB.triangle, new Vector2(0f, B + 0.66f), new Vector2(0.46f, 0.2f), SB.C("#4A3A58"), 3, 90f);
            TC.Part(t, "Eye", SB.circle, new Vector2(0f, B + 0.98f), new Vector2(0.5f, 0.5f), SB.C("#F4E6D8"), 4);
            TC.Part(t, "Iris", SB.circle, new Vector2(0f, B + 0.96f), new Vector2(0.26f, 0.26f), SB.C("#E0605A"), 5, 0f, false);
            TC.Part(t, "Pupil", SB.square, new Vector2(0f, B + 0.96f), new Vector2(0.06f, 0.2f), SB.C("#1A1018"), 6, 0f, false);
            return TC.Save<GeneralTower>(tower.gameObject, PrefabDir + "/General_DemonEye.prefab");
        }

        // 강령술사: 초록 두건을 쓴 로브 (삼각형) + 해골 지팡이
        static TowerBase MakeNecroPrefab(GolemUnit minion)
        {
            GeneralTower tower = Begin("General_Necromancer", minion, out Transform t);
            TC.Plinth(t, 0.6f);
            TC.Part(t, "Robe", SB.triangle, new Vector2(0f, B + 0.42f), new Vector2(0.62f, 0.56f), SB.C("#2E4A3A"), 2, 90f);
            TC.Part(t, "Hood", SB.circle, new Vector2(0f, B + 0.78f), new Vector2(0.3f, 0.3f), SB.C("#3C6A4E"), 3);
            TC.Part(t, "Face", SB.circle, new Vector2(0f, B + 0.76f), new Vector2(0.16f, 0.16f), SB.C("#1A1018"), 4, 0f, false);
            TC.Part(t, "EyeL", SB.circle, new Vector2(-0.035f, B + 0.77f), new Vector2(0.04f, 0.04f), SB.C("#7FD6A0"), 5, 0f, false);
            TC.Part(t, "EyeR", SB.circle, new Vector2(0.035f, B + 0.77f), new Vector2(0.04f, 0.04f), SB.C("#7FD6A0"), 5, 0f, false);
            TC.Part(t, "Staff", SB.square, new Vector2(0.3f, B + 0.5f), new Vector2(0.05f, 0.78f), SB.C("#6B4A2E"), 3);
            TC.Part(t, "Skull", SB.circle, new Vector2(0.3f, B + 0.92f), new Vector2(0.16f, 0.15f), SB.C("#E8E2D0"), 4);
            return TC.Save<GeneralTower>(tower.gameObject, PrefabDir + "/General_Necromancer.prefab");
        }

        // 흑기사: 검은 천막(막사) + 보라 깃발. 기사는 길로 나가 싸운다
        static TowerBase MakeKnightPrefab(GolemUnit minion)
        {
            GeneralTower tower = Begin("General_BlackKnight", minion, out Transform t);
            TC.Plinth(t, 0.72f);
            TC.Part(t, "Tent", SB.triangle, new Vector2(0f, B + 0.4f), new Vector2(0.7f, 0.56f), SB.C("#2B2433"), 2, 90f);
            TC.Part(t, "Door", SB.triangle, new Vector2(0f, B + 0.27f), new Vector2(0.22f, 0.28f), SB.C("#120C16"), 3, 90f, false);
            TC.Part(t, "Pole", SB.square, new Vector2(0.24f, B + 0.74f), new Vector2(0.04f, 0.6f), SB.C("#6B4A2E"), 3);
            TC.Part(t, "Flag", SB.square, new Vector2(0.37f, B + 0.94f), new Vector2(0.24f, 0.16f), SB.C("#9C8CE0"), 4);
            TC.Part(t, "Sword", SB.square, new Vector2(-0.2f, B + 0.62f), new Vector2(0.05f, 0.4f), SB.C("#C8C8D8"), 4, 20f);
            return TC.Save<GeneralTower>(tower.gameObject, PrefabDir + "/General_BlackKnight.prefab");
        }
    }
}
