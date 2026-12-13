using UnityEditor;
using UnityEngine;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 새 타워 4종(독버섯·거미 둥지·마법사·뱀파이어) 데이터만 만든다 (12/13 결정). 설계는 Docs/TowerDesign.md.
    //   - prefab이 비어 있어서 아직 지을 수 없다. Stage_01.towers(건설 메뉴 목록)에도 넣지 않는다 → 게임 화면은 그대로.
    //   - 나중에 덱 편성 화면이 Data/Towers의 타워를 모두 카드로 보여주면 된다.
    //   - 이미 있는 파일은 덮어쓰지 않는다 (인스펙터에서 고친 수치를 지키려고). 처음 값으로 되돌리려면 파일을 지우고 다시 실행.
    //   - 기획서대로 제물은 소환형 3종만: 슬라임 둥지·골렘 제단의 canSacrifice도 켠다.
    // 메뉴: Tools > 새 타워 4종 데이터 만들기 / 배치: -executeMethod DemonCastle.EditorTools.TowerCatalogBuilder.Build
    public static class TowerCatalogBuilder
    {
        const string Dir = "Assets/_Project/Data/Towers";

        [MenuItem("Tools/새 타워 4종 데이터 만들기")]
        public static void Build()
        {
            SB.Asset<TowerData>(Dir + "/Tower_PoisonMushroom.asset", t =>
            {
                t.id = "poison_mushroom"; t.displayName = "독버섯"; t.role = TowerRole.Attack;
                t.description = "2.5초마다 주변에 포자를 뿜는다. 독에 걸린 인간은 4초 동안 방어를 무시하는 피해를 입고, 받는 피해가 15% 늘어난다.";
                t.buildCost = 75; t.upgradeCosts = new[] { 65, 105, 155 };
                t.range = 2.2f; t.attackInterval = 2.5f; t.damage = 0;
                t.ignoreArmor = true; t.poisonDps = 3f; t.poisonDuration = 4f; t.damageTakenBonus = 0.15f;
                t.goldUpgrade = Upgrade("넓은 포자", TowerUpgradeStat.Range, 0.4f);
                t.placeholderColor = SB.C("#B04A7A");
            });
            SB.Asset<TowerData>(Dir + "/Tower_SpiderNest.asset", t =>
            {
                t.id = "spider_nest"; t.displayName = "거미 둥지"; t.role = TowerRole.Summon;
                t.description = "6초마다 길에 거미줄 함정을 깐다 (최대 2개). 처음 밟은 인간 3명을 1.2초 동안 묶는다.";
                t.buildCost = 95; t.upgradeCosts = new[] { 85, 125, 175 };
                t.range = 3f; t.summonInterval = 6f; t.maxSummons = 2; t.respawnDelay = 0f; t.aoeRadius = 0.8f;
                t.bindDuration = 1.2f; t.bindMaxTargets = 3; t.bindImmunity = 2f; t.trapLifetime = 10f;
                t.canSacrifice = true;
                t.goldUpgrade = Upgrade("넓은 거미줄", TowerUpgradeStat.BlastRadius, 0.2f);
                t.placeholderColor = SB.C("#6B5B73");
            });
            SB.Asset<TowerData>(Dir + "/Tower_Mage.asset", t =>
            {
                t.id = "mage"; t.displayName = "마법사"; t.role = TowerRole.Attack;
                t.description = "1.8초마다 마법탄을 쏜다. 떨어진 자리 주변에 방어를 무시하는 피해를 준다.";
                t.buildCost = 100; t.upgradeCosts = new[] { 90, 130, 180 };
                t.range = 3.2f; t.attackInterval = 1.8f; t.damage = 14; t.aoeRadius = 0.7f;
                t.ignoreArmor = true;
                t.goldUpgrade = Upgrade("강화 마법탄", TowerUpgradeStat.Damage, 5f);
                t.placeholderColor = SB.C("#6A5ACD");
            });
            SB.Asset<TowerData>(Dir + "/Tower_Vampire.asset", t =>
            {
                t.id = "vampire"; t.displayName = "뱀파이어"; t.role = TowerRole.Attack;
                t.description = "빠르게 물어뜯는다. 인간을 쓰러뜨릴 때마다 공격력이 0.5씩 오른다 (최대 20번, 스테이지 동안 유지).";
                t.buildCost = 110; t.upgradeCosts = new[] { 100, 140, 190 };
                t.range = 2.5f; t.attackInterval = 0.6f; t.damage = 6;
                t.stackDamage = 0.5f; t.maxStacks = 20;
                t.goldUpgrade = Upgrade("날카로운 송곳니", TowerUpgradeStat.Damage, 2f);
                t.placeholderColor = SB.C("#8B1E3F");
            });

            foreach (string name in new[] { "Tower_SlimeNest", "Tower_GolemAltar" })
            {
                var summon = AssetDatabase.LoadAssetAtPath<TowerData>(Dir + "/" + name + ".asset");
                if (summon == null || summon.canSacrifice) continue;
                summon.canSacrifice = true;
                EditorUtility.SetDirty(summon);
            }

            SetEvolutions();
            SetMods();
            AssetDatabase.SaveAssets();
            Debug.Log("[Towers] 새 타워 4종 데이터 준비 완료 (건설 메뉴에는 넣지 않음)");
        }

        // Lv3 진화 갈래 (기획서 5.2, Docs/TowerDesign.md). 매번 덮어쓴다 (수치 조정은 여기서).
        //   궁수·슬라임·골렘은 12/13 임시 결정, 새 4종은 TowerDesign.md 표 그대로 (효과는 그 타워 코드를 만들 때 연결)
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
            Evolve("Tower_PoisonMushroom",
                new TowerEvolution { displayName = "맹독", description = "독 피해 2배, 6초 지속" },
                new TowerEvolution { displayName = "약화 포자", description = "받는 피해 +30%, 범위 +0.5칸", rangeBonus = 0.5f });
            Evolve("Tower_SpiderNest",
                new TowerEvolution { displayName = "끈끈이", description = "함정 3개, 속박 1.8초" },
                new TowerEvolution { displayName = "독거미", description = "속박된 적에게 초당 4 독" });
            Evolve("Tower_Mage",
                new TowerEvolution { displayName = "연쇄 번개", description = "최대 4명에게 튕기고, 튕길 때마다 피해 -20%" },
                new TowerEvolution { displayName = "비전 폭발", description = "범위 +50%, 공격 간격 +30%", intervalMultiplier = 1.3f });
            Evolve("Tower_Vampire",
                new TowerEvolution { displayName = "피의 군주", description = "최대 40번까지 쌓인다" },
                new TowerEvolution { displayName = "흡혈 박쥐", description = "준 피해의 30%만큼 근처 골렘을 회복" });
            AssetDatabase.SaveAssets();
            Debug.Log("[Towers] Lv3 진화 데이터 넣기 완료");
        }

        // 장비 개조 = Lv3 세 번째 갈래 C (Docs/GDD_v2.2.md 7장). 매번 덮어쓴다.
        //   장비는 그 장비를 든 인간에게서 나온다: 방패(방패병), 검(검병), 활(궁수병), 총(총병, 다음 스테이지)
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
            Mod("Tower_SkeletonArcher", gun, new TowerEvolution { displayName = "총잡이 해골", description = "빼앗은 총으로 멀리서 저격한다.\n사거리 +1.5칸, 피해 x1.8, 공격 간격 +40%", rangeBonus = 1.5f, damageMultiplier = 1.8f, intervalMultiplier = 1.4f });
            Mod("Tower_SlimeNest", sword, new TowerEvolution { displayName = "칼날 슬라임", description = "몸에 칼날을 품고 터진다.\n폭발 피해 x1.5, 폭발 반경 +0.4칸", damageMultiplier = 1.5f, blastRadiusBonus = 0.4f });
            // 새 4종: 글과 장비만 (효과는 그 타워 코드를 만들 때 연결)
            Mod("Tower_SpiderNest", shield, new TowerEvolution { displayName = "방패 거미줄", description = "방패로 엮은 단단한 거미줄.\n속박이 풀린 뒤 면역 시간 -50%" });
            Mod("Tower_PoisonMushroom", sword, new TowerEvolution { displayName = "독칼 포자", description = "칼날 같은 포자.\n독에 걸린 인간의 방어 -2" });
            Mod("Tower_Mage", bow, new TowerEvolution { displayName = "마력 화살", description = "활에 마력을 실어 쏜다.\n사거리 +1칸, 맨 뒤 인간을 먼저 노린다", rangeBonus = 1f });
            Mod("Tower_Vampire", gun, new TowerEvolution { displayName = "은탄 사냥꾼", description = "인간의 은탄을 되쏜다.\n피해 x1.4, 체력이 낮은 인간을 먼저 노린다", damageMultiplier = 1.4f });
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
    }
}
