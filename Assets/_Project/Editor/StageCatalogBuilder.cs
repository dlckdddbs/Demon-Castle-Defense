using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 12/14 스테이지 5개 (맵은 강과 다리 하나를 같이 쓴다). 스테이지마다 웨이브, 인간 구성, 시작 골드, 성 체력이 다르다.
    //   1 첫 침입      : 몽둥이병·검병·방패병·궁수병 (지금 그대로, 장비 목록만 검·활 추가)
    //   2 숲길의 검    : 검병이 많다 → 검 모으기, 정예 첫 등장
    //   3 궁수 부대    : 궁수병·총병 등장 → 활·총, 골렘을 멀리서 쏜다
    //   4 총병 진군    : 총병이 많고 정예가 섞인다
    //   5 왕국의 정예  : 7웨이브, 정예 방패병 무리
    // 클리어하면 다음 스테이지가 열린다 (로비). 간부 보상은 GeneralData.unlockStage.
    // 2~5는 매번 덮어쓴다 (밸런스 조정은 여기서). 1은 웨이브를 건드리지 않는다.
    // 메뉴: Tools > 스테이지 5개 만들기 / 배치: -executeMethod DemonCastle.EditorTools.StageCatalogBuilder.Build
    public static class StageCatalogBuilder
    {
        const string StageDir = "Assets/_Project/Data/Stages";
        const string HumanDir = "Assets/_Project/Data/Humans";
        const string EquipDir = "Assets/_Project/Data/Equipment";

        static HumanData club, foot, shield, archer, gunner, elite, spear;
        static EquipmentData eShield, eSword, eBow, eGun;

        [MenuItem("Tools/스테이지 5개 만들기")]
        public static void Build()
        {
            HumanCatalogBuilder.Build();
            // 12/14 사용자 요청으로 검병(옛 픽셀 그림) 자리를 몽둥이병으로 바꿨다가, 12/15 검병 새 그림이 들어와서 원래대로 검병.
            // 창병(12/15 새로)은 스테이지마다 검병 무리 하나를 나눠 들어간다 (전체 수는 그대로, 임시 ★)
            club = H("Human_Clubman"); foot = H("Human_Footman"); shield = H("Human_Shieldman");
            archer = H("Human_Archer"); gunner = H("Human_Gunman"); elite = H("Human_EliteShieldman"); spear = H("Human_Spearman");
            eShield = E("Equip_Shield"); eSword = E("Equip_Sword"); eBow = E("Equip_Bow"); eGun = E("Equip_Gun");

            var first = AssetDatabase.LoadAssetAtPath<StageData>(StageDir + "/Stage_01.asset");
            first.loot = new List<EquipmentData> { eShield, eSword, eBow };
            first.humanHpScale = 1f;
            EditorUtility.SetDirty(first);

            Stage(2, "숲길의 검", 20, 260, 1.3f, new[] { eSword, eShield, eBow },
                W(G(club, 8, 1.1f, 0f)),
                W(G(foot, 8, 1f, 0f), G(club, 4, 1f, 5f)),
                W(G(foot, 10, 0.9f, 0f), G(shield, 3, 2.2f, 4f)),
                W(G(foot, 10, 0.9f, 0f), G(archer, 4, 1.8f, 3f), G(shield, 3, 2f, 7f)),
                W(G(foot, 8, 0.8f, 0f), G(spear, 4, 1.4f, 4f), G(shield, 5, 1.8f, 3f), G(archer, 5, 1.6f, 6f)),
                W(G(foot, 14, 0.75f, 0f), G(shield, 6, 1.6f, 2f), G(archer, 6, 1.5f, 5f), G(elite, 1, 1f, 9f)));
            Stage(3, "궁수 부대", 20, 300, 1.6f, new[] { eBow, eGun, eSword, eShield },
                W(G(foot, 8, 1f, 0f), G(archer, 3, 1.8f, 3f)),
                W(G(archer, 8, 1.3f, 0f), G(shield, 5, 1.8f, 2f)),
                W(G(foot, 12, 0.85f, 0f), G(gunner, 3, 2f, 4f)),
                W(G(shield, 8, 1.5f, 0f), G(archer, 6, 1.4f, 2f), G(gunner, 3, 2f, 6f)),
                W(G(foot, 8, 0.8f, 0f), G(spear, 4, 1.4f, 4f), G(gunner, 5, 1.6f, 3f), G(elite, 1, 1f, 8f)),
                W(G(foot, 14, 0.75f, 0f), G(archer, 6, 1.4f, 2f), G(gunner, 5, 1.6f, 5f), G(elite, 2, 3f, 9f)));
            Stage(4, "총병 진군", 20, 350, 2f, new[] { eGun, eShield, eSword, eBow },
                W(G(foot, 10, 0.9f, 0f), G(gunner, 3, 2f, 3f)),
                W(G(shield, 6, 1.6f, 0f), G(gunner, 4, 1.8f, 3f)),
                W(G(foot, 9, 0.7f, 0f), G(spear, 5, 1.3f, 4f), G(archer, 5, 1.5f, 3f)),
                W(G(club, 12, 0.7f, 0f), G(gunner, 6, 1.5f, 3f), G(elite, 1, 1f, 7f)),
                W(G(foot, 14, 0.7f, 0f), G(shield, 6, 1.5f, 2f), G(gunner, 6, 1.5f, 5f), G(elite, 2, 3f, 9f)),
                W(G(foot, 16, 0.65f, 0f), G(archer, 6, 1.4f, 2f), G(gunner, 6, 1.4f, 5f), G(elite, 3, 2.5f, 9f)));
            Stage(5, "왕국의 정예", 20, 420, 2.3f, new[] { eShield, eGun, eSword, eBow },
                W(G(foot, 12, 0.8f, 0f), G(shield, 4, 1.8f, 3f)),
                W(G(archer, 6, 1.4f, 0f), G(gunner, 6, 1.5f, 3f)),
                W(G(elite, 3, 2.5f, 0f), G(foot, 12, 0.8f, 2f)),
                W(G(shield, 8, 1.4f, 0f), G(gunner, 8, 1.4f, 3f), G(elite, 2, 3f, 8f)),
                W(G(foot, 16, 0.65f, 0f), G(archer, 8, 1.3f, 2f), G(gunner, 6, 1.4f, 5f), G(elite, 3, 2.5f, 9f)),
                W(G(foot, 12, 0.6f, 0f), G(spear, 6, 1.2f, 4f), G(shield, 8, 1.3f, 2f), G(gunner, 8, 1.3f, 5f), G(elite, 4, 2.2f, 10f)),
                W(G(elite, 6, 2f, 0f), G(foot, 20, 0.55f, 3f), G(gunner, 8, 1.3f, 6f)));
            AssetDatabase.SaveAssets();
            Debug.Log("[Stages] 스테이지 5개 준비 완료");
        }

        static HumanData H(string file) => AssetDatabase.LoadAssetAtPath<HumanData>(HumanDir + "/" + file + ".asset");
        static EquipmentData E(string file) => AssetDatabase.LoadAssetAtPath<EquipmentData>(EquipDir + "/" + file + ".asset");
        static WaveData W(params SpawnGroup[] groups) => SB.Wave(groups);
        static SpawnGroup G(HumanData h, int count, float interval, float delay) => SB.Group(h, count, interval, delay);

        static void Stage(int number, string name, int castleHp, int gold, float hpScale, EquipmentData[] loot, params WaveData[] waves)
        {
            var first = AssetDatabase.LoadAssetAtPath<StageData>(StageDir + "/Stage_01.asset");
            string path = StageDir + "/Stage_" + number.ToString("00") + ".asset";
            var s = AssetDatabase.LoadAssetAtPath<StageData>(path);
            if (s == null)
            {
                s = ScriptableObject.CreateInstance<StageData>();
                AssetDatabase.CreateAsset(s, path);
            }
            s.stageNumber = number;
            s.displayName = name;
            s.mapPrefab = first.mapPrefab;
            s.castleHp = castleHp;
            s.startGold = gold;
            s.humanHpScale = hpScale;   // 난이도: 인간 체력 배율 (balance 자동 플레이로 맞춤)
            s.towers = new List<TowerData>(first.towers);
            s.loot = new List<EquipmentData>(loot);
            s.extractionLimits = new List<ExtractionLimit>();
            foreach (EquipmentData e in loot) s.extractionLimits.Add(new ExtractionLimit { item = e, limit = 7 });
            s.waves = new List<WaveData>(waves);
            s.onlyHuman = null;
            EditorUtility.SetDirty(s);
        }

        // 로비가 쓸 스테이지 목록 (번호 순)
        internal static StageData[] LoadAll()
        {
            var list = new List<StageData>();
            foreach (string guid in AssetDatabase.FindAssets("t:StageData", new[] { StageDir }))
            {
                var s = AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(guid));
                if (s != null) list.Add(s);
            }
            list.Sort((a, b) => a.stageNumber.CompareTo(b.stageNumber));
            return list.ToArray();
        }
    }
}
