using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 12/14 타워 8종 (Docs/GDD_v2.3.md 1장, 6장): 새 타워 5종(마법사·해골 투석기·독버섯·언데드 묘지·거미 둥지)의
    // 수치와 임시 도형 프리팹을 만들고, 8종 모두의 진화 A/B와 장비 개조 C를 넣는다. 뱀파이어는 지운다 (언데드로 통일).
    //   - 새 5종 수치는 매번 기획서 값으로 덮어쓴다 (조정은 여기서). 궁수·슬라임·골렘 기본 수치는 건드리지 않는다.
    //   - 임시 도형 프리팹은 진짜 그림이 오면 바꾼다 (Docs/TowerAbilities_v1.md). 타워 코드는 그대로 쓴다.
    //   - 언데드 하수인 프리팹 (Prefabs/Units/Minion): 그림은 죽은 인간 것을 실행 중에 넣는다.
    // 메뉴: Tools > 타워 8종 데이터·임시 프리팹 만들기 / 배치: -executeMethod DemonCastle.EditorTools.TowerCatalogBuilder.Build
    public static class TowerCatalogBuilder
    {
        const string Dir = "Assets/_Project/Data/Towers";
        const string TowerPrefabDir = "Assets/_Project/Prefabs/Towers";
        const string UnitPrefabDir = "Assets/_Project/Prefabs/Units";
        internal const float Bottom = -0.36f;   // 탑 그림 바닥 (슬롯 중심 아래 0.36칸, 해골 궁수 망루와 같은 높이)
        static readonly Color Outline = SB.C("#3A2430");

        // 배치용: 타워 만들기 + 로비·전투 덱 화면 다시 만들기 (새 타워가 덱 카드에 보이게)
        public static void BuildAndRefreshScenes()
        {
            Build();
            LobbyBuilder.Build();
            GameDeckBuilder.Build();
        }

        [MenuItem("Tools/타워 8종 데이터·임시 프리팹 만들기")]
        public static void Build()
        {
            SB.MakeSprites();
            SB.EnsureFolder(TowerPrefabDir);
            SB.EnsureFolder(UnitPrefabDir);

            TowerData mage = Data("Tower_Mage", "mage", "마법사", TowerRole.Attack, t =>
            {
                t.description = "2초마다 마법탄을 쏜다. 방어를 무시하고, 정예에게는 50% 더 아프다.";
                t.buildCost = 100; t.upgradeCosts = new[] { 90, 130, 180 };
                t.range = 3.2f; t.attackInterval = 2f; t.damage = 30; t.aoeRadius = 0f;
                t.ignoreArmor = true; t.eliteBonus = 0.5f;
                t.goldUpgrade = Upgrade("강화 마법탄", TowerUpgradeStat.Damage, 8f);
                t.placeholderColor = SB.C("#6A5ACD");
            });
            TowerData catapult = Data("Tower_SkullCatapult", "skull_catapult", "해골 투석기", TowerRole.Attack, t =>
            {
                t.description = "3초마다 해골 병사를 던진다. 떨어진 자리 주변 인간 모두에게 피해를 준다.";
                t.buildCost = 90; t.upgradeCosts = new[] { 80, 120, 165 };
                t.range = 3.8f; t.attackInterval = 3f; t.damage = 20; t.aoeRadius = 1f;
                t.ignoreArmor = false;
                t.goldUpgrade = Upgrade("무거운 해골", TowerUpgradeStat.Damage, 6f);
                t.placeholderColor = SB.C("#C8B48A");
            });
            TowerData mushroom = Data("Tower_PoisonMushroom", "poison_mushroom", "독버섯", TowerRole.Attack, t =>
            {
                t.description = "2초마다 주변에 독 안개를 뿜는다. 독에 걸린 인간은 4초 동안 방어를 무시하는 피해를 입고, 받는 피해가 15% 늘어난다.";
                t.buildCost = 75; t.upgradeCosts = new[] { 65, 105, 155 };
                t.range = 1.8f; t.attackInterval = 2f; t.damage = 0;   // 12/15 사용자: 사거리 2.2 → 3, 2.5초 → 2초. 12/15 밤 사용자: 너무 넓다 → 60% (3 → 1.8)
                t.ignoreArmor = true; t.poisonDps = 3f; t.poisonDuration = 4f; t.damageTakenBonus = 0.15f;
                t.goldUpgrade = Upgrade("넓은 포자", TowerUpgradeStat.Range, 0.25f);   // 12/15 밤: 사거리와 같이 60% (0.4 → 0.25)
                t.placeholderColor = SB.C("#B04A7A");
            });
            TowerData crypt = Data("Tower_UndeadCrypt", "undead_crypt", "언데드 묘지", TowerRole.Summon, t =>
            {
                // 12/15 유령불 방식 (사용자 기획): 평소엔 회색 불, 인간이 오면 하늘색으로 켜지고 최대 3명을 불태운다
                t.description = "인간이 다가오면 묘비 위 유령불이 켜지고, 3초마다 최대 3명에게 불을 붙인다 (6초 동안 초당 1.5 피해). 불이 붙은 채 죽은 인간은 우리 편 하수인으로 일어나 길을 거꾸로 걸으며 인간을 막는다.";
                t.buildCost = 95; t.upgradeCosts = new[] { 85, 125, 175 };
                t.range = 3f; t.attackInterval = 3f; t.damage = 0;
                t.maxSummons = 3; t.blockCount = 1; t.minionRatio = 0.5f; t.minionLifetime = 15f;
                t.canSacrifice = true;
                t.goldUpgrade = Upgrade("망자의 힘", TowerUpgradeStat.MinionPower, 0.1f);
                t.placeholderColor = SB.C("#7FB8D8");
            });
            TowerData spider = Data("Tower_SpiderNest", "spider_nest", "거미 둥지", TowerRole.Special, t =>
            {
                t.description = "3초마다 인간 하나를 고치로 감는다 (최대 2). 고치 속 인간은 움직이지 못하고 천천히 먹힌다. 고치에서 죽으면 장비 확정, 골드 2배.";
                t.buildCost = 95; t.upgradeCosts = new[] { 85, 125, 175 };
                t.range = 3f; t.attackInterval = 3f; t.damage = 0;
                t.maxSummons = 2; t.drainPercent = 0.04f;
                t.canSacrifice = false;
                t.goldUpgrade = Upgrade("빨리 먹기", TowerUpgradeStat.DrainRate, 0.02f);
                t.placeholderColor = SB.C("#6B5B73");
            });

            // 뱀파이어는 없앴다 (12/14, 언데드로 통일)
            if (AssetDatabase.LoadAssetAtPath<TowerData>(Dir + "/Tower_Vampire.asset") != null)
                AssetDatabase.DeleteAsset(Dir + "/Tower_Vampire.asset");

            foreach (string name in new[] { "Tower_SlimeNest", "Tower_GolemAltar" })
            {
                var summon = AssetDatabase.LoadAssetAtPath<TowerData>(Dir + "/" + name + ".asset");
                if (summon == null || summon.canSacrifice) continue;
                summon.canSacrifice = true;
                EditorUtility.SetDirty(summon);
            }

            // 임시 도형 프리팹
            GolemUnit minion = MakeMinionPrefab();
            mage.prefab = MakeMagePrefab();
            catapult.prefab = MakeCatapultPrefab();
            mushroom.prefab = MakeMushroomPrefab();
            crypt.prefab = MakeCryptPrefab(minion);
            spider.prefab = MakeSpiderPrefab();
            foreach (TowerData t in new[] { mage, catapult, mushroom, crypt, spider }) EditorUtility.SetDirty(t);

            SetEvolutions();
            SetMods();
            AssetDatabase.SaveAssets();
            Debug.Log("[Towers] 타워 8종 데이터·임시 프리팹 준비 완료");
        }

        static TowerData Data(string file, string id, string displayName, TowerRole role, System.Action<TowerData> set)
        {
            string path = Dir + "/" + file + ".asset";
            var t = AssetDatabase.LoadAssetAtPath<TowerData>(path);
            if (t == null)
            {
                t = ScriptableObject.CreateInstance<TowerData>();
                AssetDatabase.CreateAsset(t, path);
            }
            t.id = id; t.displayName = displayName; t.role = role;
            set(t);
            EditorUtility.SetDirty(t);
            return t;
        }

        // Lv3 진화 갈래 (기획서 v2.3 6장). 매번 덮어쓴다 (수치 조정은 여기서).
        [MenuItem("Tools/타워 Lv3 진화 데이터 넣기")]
        public static void SetEvolutions()
        {
            Evolve("Tower_SkeletonArcher",
                new TowerEvolution { displayName = "속사 궁수", description = "화살을 훨씬 빨리 쏜다.\n공격 간격 -40%", intervalMultiplier = 0.6f },
                new TowerEvolution { displayName = "관통 화살", description = "방패를 뚫는 무거운 화살.\n피해 +50%, 방어 무시", damageMultiplier = 1.5f, ignoreArmor = true });
            Evolve("Tower_SlimeNest",
                new TowerEvolution { displayName = "끈끈한 점액", description = "터지면 더 끈적하게 붙는다.\n둔화 +20%p, 둔화 시간 +1초", slowBonus = 0.2f, slowDurationBonus = 1f },
                new TowerEvolution { displayName = "산성 슬라임", description = "터진 자리에 산성 점액이 남는다.\n맞은 인간에게 독 초당 4, 3초 (방어 무시)", poisonDps = 4f, poisonDuration = 3f });
            Evolve("Tower_GolemAltar",
                new TowerEvolution { displayName = "철벽 골렘", description = "더 크고 단단한 골렘.\n막는 인간 +2명, 체력 +50%", blockBonus = 2, summonHpMultiplier = 1.5f },
                new TowerEvolution { displayName = "분쇄 골렘", description = "주먹이 더 세고 빠르다.\n주먹 피해 +60%, 주먹 간격 -20%", damageMultiplier = 1.6f, intervalMultiplier = 0.8f });
            Evolve("Tower_Mage",
                new TowerEvolution { displayName = "집중 마력", description = "같은 인간을 계속 때리면 점점 세진다.\n피해 +20%씩, 최대 +80%", focusStep = 0.2f, focusMax = 0.8f },
                new TowerEvolution { displayName = "연쇄 번개", description = "맞은 인간 옆으로 번개가 튕긴다.\n2명에게 더, 튕길 때마다 피해 -40%", chainCount = 2, chainFalloff = 0.4f });
            Evolve("Tower_SkullCatapult",
                new TowerEvolution { displayName = "거대 해골", description = "더 큰 해골을 던진다.\n폭발 반경 +0.4칸, 피해 +30%", blastRadiusBonus = 0.4f, damageMultiplier = 1.3f },
                new TowerEvolution { displayName = "해골 3연발", description = "해골 3개를 한꺼번에 흩뿌린다.\n해골마다 피해 60%", projectileCount = 3, damageMultiplier = 0.6f });
            Evolve("Tower_PoisonMushroom",
                new TowerEvolution { displayName = "맹독", description = "훨씬 독한 포자.\n독 피해 2배, 6초 지속", poisonMultiplier = 2f, poisonDurationBonus = 2f },
                new TowerEvolution { displayName = "약화 포자", description = "몸을 무르게 하는 포자를 넓게 뿜는다.\n받는 피해 +30%, 범위 +0.3칸", vulnerableBonus = 0.15f, rangeBonus = 0.3f });   // 12/15 밤: 0.5 → 0.3 (60%)
            Evolve("Tower_UndeadCrypt",
                new TowerEvolution { displayName = "망자의 무리", description = "더 많은 망자가 일어난다.\n하수인 최대 5", maxSummonBonus = 2 },
                new TowerEvolution { displayName = "죽음의 기사", description = "강한 하수인 하나만 일으킨다.\n하수인 1명, 체력 150%, 30초, 정예도 살림", maxSummonOverride = 1, minionHpRatioOverride = 1.5f, minionLifetimeOverride = 30f, raiseElite = true });
            Evolve("Tower_SpiderNest",
                new TowerEvolution { displayName = "되감기", description = "가장 앞선 인간을 길 뒤로 끌고 와서 감는다.\n2칸 끌어오기", pullBack = 2f },
                new TowerEvolution { displayName = "처형", description = "약해진 고치는 바로 먹어 치운다.\n고치 체력 30% 이하면 처치 (장비 확정, 골드 2배)", executeThreshold = 0.3f });
            AssetDatabase.SaveAssets();
            Debug.Log("[Towers] Lv3 진화 데이터 넣기 완료");
        }

        // 장비 개조 = Lv3 세 번째 갈래 C (기획서 v2.3 7.3, 12/14 다시 짝지음). 매번 덮어쓴다.
        //   방패: 골렘·언데드 / 검: 슬라임·독버섯 / 활: 마법사·거미 / 총: 궁수·투석기
        //   봉인 해제 10개(한 번, 계정에 영구), 개조 3개(그 판에서만)
        const string EquipDir = "Assets/_Project/Data/Equipment";
        [MenuItem("Tools/타워 장비 개조 데이터 넣기")]
        public static void SetMods()
        {
            EquipmentData shield = Equipment("Equip_Shield", "shield", "방패", new Color(0.55f, 0.6f, 0.7f));
            EquipmentData gun = Equipment("Equip_Gun", "gun", "총", new Color(0.36f, 0.36f, 0.36f));
            EquipmentData sword = Equipment("Equip_Sword", "sword", "검", new Color(0.78f, 0.8f, 0.86f));
            EquipmentData bow = Equipment("Equip_Bow", "bow", "활", new Color(0.62f, 0.45f, 0.28f));
            Mod("Tower_GolemAltar", shield, new TowerEvolution { displayName = "방패 골렘", description = "인간의 방패를 들고 버틴다.\n받는 피해 -40%, 막는 인간 +1명", summonDamageTakenMultiplier = 0.6f, blockBonus = 1 });
            Mod("Tower_UndeadCrypt", shield, new TowerEvolution { displayName = "방패 하수인", description = "하수인이 방패를 들고 일어난다.\n막는 인간 2명, 받는 피해 -30%", blockBonus = 1, summonDamageTakenMultiplier = 0.7f });
            Mod("Tower_SkeletonArcher", gun, new TowerEvolution { displayName = "총잡이 해골", description = "빼앗은 총으로 멀리서 저격한다.\n사거리 +1.5칸, 피해 x1.8, 공격 간격 +40%", rangeBonus = 1.5f, damageMultiplier = 1.8f, intervalMultiplier = 1.4f });
            Mod("Tower_SkullCatapult", gun, new TowerEvolution { displayName = "화약 해골", description = "화약을 채운 해골이 터진다.\n폭발 반경 +0.5칸, 피해 x1.3", blastRadiusBonus = 0.5f, damageMultiplier = 1.3f });
            Mod("Tower_SlimeNest", sword, new TowerEvolution { displayName = "칼날 슬라임", description = "몸에 칼날을 품고 터진다.\n폭발 피해 x1.5, 폭발 반경 +0.4칸", damageMultiplier = 1.5f, blastRadiusBonus = 0.4f });
            Mod("Tower_PoisonMushroom", sword, new TowerEvolution { displayName = "독칼 포자", description = "칼날 같은 포자.\n독에 걸린 인간의 방어 -2", armorShred = 2 });
            Mod("Tower_Mage", bow, new TowerEvolution { displayName = "마력 화살", description = "활에 마력을 실어 쏜다.\n사거리 +1칸, 맨 뒤 인간을 먼저 노린다", rangeBonus = 1f, targetLast = true });
            Mod("Tower_SpiderNest", bow, new TowerEvolution { displayName = "원거리 실", description = "멀리까지 실을 쏜다.\n사거리 +1.5칸, 맨 뒤 인간을 먼저 감는다", rangeBonus = 1.5f, targetLast = true });
            AssetDatabase.SaveAssets();
            Debug.Log("[Towers] 장비 개조 데이터 넣기 완료");
        }

        static EquipmentData Equipment(string file, string id, string displayName, Color color)
        {
            string path = EquipDir + "/" + file + ".asset";
            var e = AssetDatabase.LoadAssetAtPath<EquipmentData>(path);
            if (e != null) return e;
            e = ScriptableObject.CreateInstance<EquipmentData>();
            e.id = id;
            e.displayName = displayName;
            e.placeholderColor = color;
            AssetDatabase.CreateAsset(e, path);
            return e;
        }

        static void Mod(string name, EquipmentData item, TowerEvolution mod)
        {
            var t = AssetDatabase.LoadAssetAtPath<TowerData>(Dir + "/" + name + ".asset");
            if (t == null) { Debug.LogWarning("[Towers] 없음: " + name); return; }
            t.equipmentMod = mod;
            t.modEquipment = item;
            t.modUnlockCost = 10;
            t.modCost = 3;
            EditorUtility.SetDirty(t);
        }

        static void Evolve(string name, TowerEvolution a, TowerEvolution b)
        {
            var t = AssetDatabase.LoadAssetAtPath<TowerData>(Dir + "/" + name + ".asset");
            if (t == null) { Debug.LogWarning("[Towers] 없음: " + name); return; }
            t.evolutionA = a;
            t.evolutionB = b;
            EditorUtility.SetDirty(t);
        }

        static TowerUpgradeData Upgrade(string name, TowerUpgradeStat stat, float bonus) =>
            new TowerUpgradeData { displayName = name, stat = stat, bonus = bonus };

        // ---------- 임시 도형 프리팹 (화풍 규칙: 얇은 어두운 보라갈색 테두리, 위가 밝게) ----------

        // 도형 하나 + 뒤에 테두리. order는 테두리가 order*2-1, 채움이 order*2
        internal static SpriteRenderer Part(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color color, int order, float rotation = 0f, bool outline = true)
        {
            if (outline)
            {
                SpriteRenderer o = SB.AddSprite(parent, name + "_Line", sprite, pos, size + new Vector2(0.07f, 0.07f), Outline, order * 2 - 1);
                o.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            }
            SpriteRenderer sr = SB.AddSprite(parent, name, sprite, pos, size, color, order * 2);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            return sr;
        }

        internal static GameObject Root(string name)
        {
            var root = new GameObject(name);
            root.AddComponent<SortingGroup>();
            return root;
        }

        internal static T Save<T>(GameObject root, string path) where T : Component
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<T>();
        }

        // 받침 돌 (모든 임시 탑 공통): 바닥에 납작한 회색 돌
        internal static void Plinth(Transform t, float width)
        {
            Part(t, "Plinth", SB.square, new Vector2(0f, Bottom + 0.07f), new Vector2(width, 0.14f), SB.C("#7A7486"), 1);
        }

        // 마법사: 보라 돌탑 + 고깔 지붕 + 수정 구슬 (쏠 때 번쩍)
        static TowerBase MakeMagePrefab()
        {
            GameObject root = Root("Tower_Mage");
            var tower = root.AddComponent<MageTower>();
            Transform t = root.transform;
            Plinth(t, 0.72f);
            Part(t, "Body", SB.square, new Vector2(0f, Bottom + 0.4f), new Vector2(0.46f, 0.56f), SB.C("#5B4B8A"), 2);
            Part(t, "Window", SB.square, new Vector2(0f, Bottom + 0.42f), new Vector2(0.12f, 0.18f), SB.C("#2A1F44"), 3, 0f, false);
            Part(t, "Roof", SB.triangle, new Vector2(0f, Bottom + 0.86f), new Vector2(0.44f, 0.7f), SB.C("#6A5ACD"), 4, 90f);
            SpriteRenderer orb = Part(t, "Orb", SB.circle, new Vector2(0f, Bottom + 1.16f), new Vector2(0.22f, 0.22f), SB.C("#D7B8FF"), 5);
            tower.orb = orb.transform;
            tower.muzzleOffset = new Vector2(0f, Bottom + 1.16f);
            return Save<MageTower>(root, TowerPrefabDir + "/Tower_Mage.prefab");
        }

        // 해골 투석기: 나무 받침 + 바퀴 + 기둥 + 돌아가는 팔(끝에 해골)
        static TowerBase MakeCatapultPrefab()
        {
            GameObject root = Root("Tower_SkullCatapult");
            var tower = root.AddComponent<CatapultTower>();
            Transform t = root.transform;
            Part(t, "WheelL", SB.circle, new Vector2(-0.28f, Bottom + 0.1f), new Vector2(0.22f, 0.22f), SB.C("#4A3424"), 1);
            Part(t, "WheelR", SB.circle, new Vector2(0.28f, Bottom + 0.1f), new Vector2(0.22f, 0.22f), SB.C("#4A3424"), 1);
            Part(t, "Base", SB.square, new Vector2(0f, Bottom + 0.2f), new Vector2(0.82f, 0.16f), SB.C("#8B6B4A"), 2);
            Part(t, "Post", SB.square, new Vector2(0f, Bottom + 0.4f), new Vector2(0.12f, 0.34f), SB.C("#7A5A3A"), 3);
            Transform arm = SB.Child(t, "Arm");
            arm.localPosition = new Vector2(0f, Bottom + 0.54f);
            Part(arm, "Stick", SB.square, new Vector2(0f, 0.28f), new Vector2(0.09f, 0.6f), SB.C("#A07A50"), 4);
            Transform skull = SB.Child(arm, "Skull");
            skull.localPosition = new Vector2(0f, 0.62f);
            Part(skull, "Head", SB.circle, Vector2.zero, new Vector2(0.26f, 0.24f), SB.C("#EFE6CF"), 5);
            Part(skull, "EyeL", SB.circle, new Vector2(-0.055f, 0.01f), new Vector2(0.06f, 0.07f), Outline, 6, 0f, false);
            Part(skull, "EyeR", SB.circle, new Vector2(0.055f, 0.01f), new Vector2(0.06f, 0.07f), Outline, 6, 0f, false);
            tower.arm = arm;
            tower.loadedSkull = skull.gameObject;
            tower.launchOffset = new Vector2(0f, Bottom + 1.16f);
            return Save<CatapultTower>(root, TowerPrefabDir + "/Tower_SkullCatapult.prefab");
        }

        // 독버섯: 크림색 기둥 + 자주색 갓 + 흰 점 (뿜을 때 갓이 납작)
        static TowerBase MakeMushroomPrefab()
        {
            GameObject root = Root("Tower_PoisonMushroom");
            var tower = root.AddComponent<MushroomTower>();
            Transform t = root.transform;
            Part(t, "Small", SB.circle, new Vector2(0.3f, Bottom + 0.12f), new Vector2(0.24f, 0.16f), SB.C("#8E3A63"), 1);
            Part(t, "Stalk", SB.square, new Vector2(0f, Bottom + 0.24f), new Vector2(0.22f, 0.48f), SB.C("#EFE3C8"), 2);
            Transform cap = SB.Child(t, "Cap");
            cap.localPosition = new Vector2(0f, Bottom + 0.58f);
            Part(cap, "Dome", SB.circle, Vector2.zero, new Vector2(0.86f, 0.52f), SB.C("#B04A7A"), 3);
            Part(cap, "Spot1", SB.circle, new Vector2(-0.2f, 0.06f), new Vector2(0.12f, 0.1f), SB.C("#F4E6F0"), 4, 0f, false);
            Part(cap, "Spot2", SB.circle, new Vector2(0.16f, 0.12f), new Vector2(0.1f, 0.08f), SB.C("#F4E6F0"), 4, 0f, false);
            Part(cap, "Spot3", SB.circle, new Vector2(0.04f, -0.06f), new Vector2(0.08f, 0.07f), SB.C("#F4E6F0"), 4, 0f, false);
            tower.cap = cap;
            return Save<MushroomTower>(root, TowerPrefabDir + "/Tower_PoisonMushroom.prefab");
        }

        // 언데드 묘지: 흙더미 + 둥근 묘비 + 하늘색 불꽃
        static TowerBase MakeCryptPrefab(GolemUnit minion)
        {
            GameObject root = Root("Tower_UndeadCrypt");
            var tower = root.AddComponent<UndeadCryptTower>();
            Transform t = root.transform;
            Part(t, "Mound", SB.circle, new Vector2(0f, Bottom + 0.08f), new Vector2(0.86f, 0.26f), SB.C("#5E4A3C"), 1);
            Part(t, "Stone", SB.square, new Vector2(0f, Bottom + 0.36f), new Vector2(0.5f, 0.5f), SB.C("#8A8F99"), 2);
            Part(t, "StoneTop", SB.circle, new Vector2(0f, Bottom + 0.6f), new Vector2(0.5f, 0.4f), SB.C("#9AA0AA"), 2);
            Part(t, "CrossV", SB.square, new Vector2(0f, Bottom + 0.48f), new Vector2(0.06f, 0.24f), SB.C("#4E525C"), 3, 0f, false);
            Part(t, "CrossH", SB.square, new Vector2(0f, Bottom + 0.52f), new Vector2(0.18f, 0.06f), SB.C("#4E525C"), 3, 0f, false);
            Part(t, "Flame", SB.circle, new Vector2(0f, Bottom + 0.96f), new Vector2(0.18f, 0.26f), SB.C("#8CD9FF"), 4);
            tower.minionPrefab = minion;
            tower.flameOffset = new Vector2(0f, Bottom + 0.96f);
            return Save<UndeadCryptTower>(root, TowerPrefabDir + "/Tower_UndeadCrypt.prefab");
        }

        // 거미 둥지: 흰 거미줄 원 + 다리 8개 + 보라 몸통 + 붉은 눈
        static TowerBase MakeSpiderPrefab()
        {
            GameObject root = Root("Tower_SpiderNest");
            var tower = root.AddComponent<SpiderNestTower>();
            Transform t = root.transform;
            Vector2 c = new Vector2(0f, Bottom + 0.46f);
            Part(t, "Web", SB.ring, c, new Vector2(0.95f, 0.95f), new Color(0.95f, 0.95f, 1f, 0.55f), 1, 0f, false);
            for (int i = 0; i < 4; i++)
                Part(t, "Thread" + i, SB.square, c, new Vector2(0.95f, 0.02f), new Color(0.95f, 0.95f, 1f, 0.5f), 1, i * 45f, false);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    float ang = side < 0 ? 180f - (i * 25f - 35f) : i * 25f - 35f;
                    Vector2 dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                    Part(t, "Leg" + side + i, SB.square, c + dir * 0.22f, new Vector2(0.34f, 0.04f), SB.C("#3B2E45"), 2, ang, false);
                }
            Part(t, "Body", SB.circle, c + new Vector2(0f, -0.04f), new Vector2(0.36f, 0.4f), SB.C("#4A3A55"), 3);
            Part(t, "Head", SB.circle, c + new Vector2(0f, 0.2f), new Vector2(0.22f, 0.2f), SB.C("#5E4A6B"), 4);
            Part(t, "EyeL", SB.circle, c + new Vector2(-0.045f, 0.22f), new Vector2(0.05f, 0.05f), SB.C("#FF5A5A"), 5, 0f, false);
            Part(t, "EyeR", SB.circle, c + new Vector2(0.045f, 0.22f), new Vector2(0.05f, 0.05f), SB.C("#FF5A5A"), 5, 0f, false);
            tower.spinneretOffset = c + new Vector2(0f, 0.2f);
            return Save<SpiderNestTower>(root, TowerPrefabDir + "/Tower_SpiderNest.prefab");
        }

        // 언데드 하수인: 막는 유닛(GolemUnit). 몸 그림은 일어날 때 죽은 인간의 걷기·공격 그림으로 바뀐다
        static GolemUnit MakeMinionPrefab()
        {
            var root = new GameObject("Minion");
            var unit = root.AddComponent<GolemUnit>();
            SpriteRenderer body = SB.AddSprite(root.transform, "Body", SB.circle, Vector2.zero, Vector2.one, Color.white, 0);
            unit.body = body.gameObject.AddComponent<SpriteAnimator>();
            unit.isMinion = true;
            unit.blockRadius = 0.5f;
            unit.bodyHalfWidth = 0.22f;
            unit.punchReach = 0.1f;
            unit.aimHeight = 0.3f;
            unit.barHeight = 0.7f;
            unit.shadowSize = new Vector2(0.48f, 0.17f);
            var bar = SB.Child(root.transform, "HpBar");
            bar.localPosition = new Vector3(0f, 0.7f, 0f);
            SB.AddSprite(bar, "Back", SB.square, Vector2.zero, new Vector2(unit.hpBarWidth + 0.04f, 0.1f), new Color(0.1f, 0.13f, 0.17f), 50);
            var fill = SB.AddSprite(bar, "Fill", SB.square, Vector2.zero, new Vector2(unit.hpBarWidth, 0.07f), SB.C("#8CD9FF"), 51);
            unit.hpBar = bar;
            unit.hpFill = fill.transform;
            return Save<GolemUnit>(root, UnitPrefabDir + "/Minion.prefab");
        }
    }
}
