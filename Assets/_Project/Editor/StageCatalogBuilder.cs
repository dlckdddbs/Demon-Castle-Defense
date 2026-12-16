using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 12/14 스테이지 5개 (맵은 강과 다리 하나를 같이 쓴다). 스테이지마다 웨이브, 인간 구성, 시작 골드, 성 체력이 다르다.
    //   1 첫 침입      : 몽둥이병으로 시작해 검병·방패병·궁수를 차례로 소개한다
    //   2 숲길의 검    : 검병이 많다 → 검 모으기, 정예 첫 등장
    //   3 궁수 부대    : 궁수병·총병 등장 → 활·총, 골렘을 멀리서 쏜다
    //   4 총병 진군    : 총병이 많고 정예가 섞인다
    //   5 왕국의 정예  : 7웨이브, 정예 방패병 무리
    // 시연용: 시작 골드 2000, 모든 스테이지 개방, 2~5는 웨이브마다 일반병 4명 추가.
    // 간부 보상은 GeneralData.unlockStage.
    // 웨이브는 짧은 무리와 한 명씩 이어지는 대열을 섞는다.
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
            first.startGold = StageData.DemoStartGold;
            first.humanHpScale = 1f;
            first.waves = new List<WaveData>
            {
                W(Burst(club, 3, 0f), G(club, 5, 0.95f, 2.4f), Burst(club, 4, 8.2f)),
                W(Burst(club, 4, 0f), G(club, 8, 0.82f, 2.2f), G(shield, 4, 1.7f, 5.1f)),
                W(Burst(foot, 4, 0f), G(foot, 8, 0.78f, 2.4f), Burst(foot, 4, 9.3f), G(archer, 6, 1.3f, 4.1f)),
                W(Burst(foot, 4, 0f), G(foot, 9, 0.85f, 1.8f), Burst(foot, 4, 10f),
                    G(shield, 5, 1.9f, 2.7f), G(archer, 6, 1.25f, 5f)),
                W(Burst(foot, 4, 0f), G(foot, 10, 0.85f, 1.8f), Burst(foot, 4, 10.4f), Burst(foot, 4, 14.4f),
                    G(shield, 6, 1.75f, 3f), G(archer, 6, 1.4f, 4.6f)),
            };
            EditorUtility.SetDirty(first);

            Stage(2, "숲길의 검", 20, 1.2f, new[] { eSword, eShield, eBow },
                W(Burst(club, 4, 0f), G(club, 5, 0.95f, 2.2f), Burst(club, 3, 8f)),
                W(Burst(club, 4, 0f), G(foot, 8, 0.9f, 2.2f), G(shield, 2, 2.4f, 6f),
                    Burst(foot, 4, 10.5f), Burst(club, 4, 13.1f)),
                W(Burst(foot, 4, 0f), G(foot, 12, 0.65f, 1.5f), G(shield, 8, 1.5f, 3f),
                    Burst(club, 4, 5f), Burst(foot, 4, 9f), Burst(foot, 4, 12.8f), Burst(club, 4, 15.8f)),
                W(Burst(foot, 4, 0f), G(foot, 14, 0.69f, 1.6f), G(shield, 6, 1.8f, 3.8f),
                    Burst(archer, 4, 6f), G(archer, 6, 1.6f, 7f), Burst(foot, 4, 8.8f), Burst(foot, 4, 14f)),
                W(Burst(foot, 4, 0f), G(foot, 14, 0.67f, 1.75f), G(shield, 7, 1.85f, 3f),
                    Burst(spear, 4, 4.4f), G(archer, 7, 1.7f, 6f), Burst(foot, 4, 10.6f), G(spear, 4, 1.15f, 11f)),
                W(Burst(foot, 4, 0f), G(foot, 17, 0.74f, 1.5f), G(shield, 10, 1.52f, 2f),
                    Burst(archer, 4, 5.5f), G(archer, 6, 1.62f, 7.1f), G(elite, 1, 1f, 14f), Burst(foot, 4, 15.1f)));
            Stage(3, "궁수 부대", 20, 1.4f, new[] { eBow, eGun, eSword, eShield },
                W(Burst(foot, 4, 0f), G(foot, 6, 0.9f, 2f), G(archer, 6, 1.45f, 3.5f)),
                W(Burst(archer, 4, 0f), G(archer, 8, 1.05f, 2f), G(shield, 8, 1.55f, 2.5f), Burst(foot, 4, 11f)),
                W(Burst(foot, 4, 0f), G(foot, 12, 0.72f, 1.8f), Burst(archer, 4, 4f),
                    G(gunner, 6, 1.7f, 6f), G(archer, 4, 1.36f, 8.5f), Burst(foot, 4, 10.8f)),
                W(Burst(shield, 4, 0f), Burst(foot, 4, 2.8f), G(shield, 8, 1.5f, 3f), Burst(archer, 4, 5f),
                    G(archer, 6, 1.5f, 6f), G(foot, 8, 0.95f, 9.2f), G(gunner, 4, 2f, 10f)),
                W(Burst(foot, 4, 0f), G(foot, 13, 0.73f, 1.5f), Burst(spear, 4, 4.2f), G(archer, 6, 1.45f, 4.8f),
                    G(gunner, 6, 1.6f, 7f), G(spear, 4, 1.4f, 10f), Burst(foot, 4, 12f), G(elite, 1, 1f, 14.2f)),
                W(Burst(foot, 4, 0f), G(foot, 16, 0.72f, 1.6f), Burst(archer, 4, 3.4f), G(gunner, 10, 1.55f, 4.8f),
                    G(archer, 6, 1.3f, 7f), G(elite, 2, 3f, 12f), Burst(foot, 4, 14f)));
            Stage(4, "총병 진군", 20, 1.65f, new[] { eGun, eShield, eSword, eBow },
                W(Burst(foot, 4, 0f), G(foot, 8, 0.85f, 2f), G(gunner, 6, 1.7f, 4f)),
                W(Burst(shield, 3, 0f), G(shield, 6, 1.4f, 2.5f), Burst(foot, 4, 4.2f),
                    G(gunner, 9, 1.48f, 5.3f), Burst(foot, 3, 8.8f)),
                W(Burst(foot, 4, 0f), G(foot, 10, 0.78f, 1.6f), G(archer, 8, 1.4f, 4.5f),
                    Burst(spear, 4, 4.8f), G(spear, 4, 1.6f, 9f), Burst(foot, 4, 11f)),
                W(Burst(club, 4, 0f), G(club, 12, 0.67f, 1.9f), Burst(gunner, 4, 4.8f), G(gunner, 12, 1.15f, 5.5f),
                    Burst(club, 4, 9.2f), G(elite, 2, 3f, 12f), Burst(foot, 4, 12.8f)),
                W(Burst(foot, 4, 0f), G(foot, 14, 0.72f, 1.5f), G(shield, 8, 1.6f, 2.1f), G(gunner, 10, 1.48f, 5.6f),
                    Burst(gunner, 4, 6.4f), Burst(foot, 4, 12f), G(elite, 2, 3f, 13.1f)),
                W(Burst(foot, 4, 0f), G(foot, 17, 0.74f, 1.5f), Burst(archer, 4, 3.5f), G(gunner, 10, 1.52f, 5f),
                    Burst(gunner, 3, 6.5f), G(archer, 5, 1.6f, 8f), G(elite, 3, 2.6f, 12.9f), Burst(foot, 4, 14.2f)));
            Stage(5, "왕국의 정예", 20, 1.85f, new[] { eShield, eGun, eSword, eBow },
                W(Burst(foot, 4, 0f), G(foot, 10, 0.83f, 1.5f), G(shield, 6, 1.65f, 3.1f)),
                W(Burst(archer, 4, 0f), G(archer, 8, 1.3f, 2.4f), G(gunner, 10, 1.46f, 3f), Burst(foot, 4, 12.8f)),
                W(Burst(foot, 4, 0f), G(foot, 16, 0.75f, 1.8f), G(shield, 6, 1.6f, 4.8f),
                    G(elite, 2, 3.3f, 7.6f), Burst(spear, 4, 8.6f), Burst(foot, 4, 14.8f)),
                W(Burst(shield, 4, 0f), G(shield, 7, 1.44f, 1.6f), Burst(foot, 4, 3.6f), G(gunner, 7, 1.43f, 5.9f),
                    G(foot, 11, 0.76f, 6.5f), Burst(gunner, 3, 7.6f), G(elite, 2, 2.8f, 10.9f), Burst(foot, 4, 14.6f)),
                W(Burst(foot, 4, 0f), G(foot, 16, 0.71f, 1.5f), Burst(archer, 4, 3.8f), G(gunner, 10, 1.45f, 5.6f),
                    G(archer, 5, 1.35f, 8.2f), Burst(foot, 4, 13.8f), G(elite, 3, 2.45f, 14f)),
                W(Burst(foot, 4, 0f), G(foot, 16, 0.71f, 1.5f), G(shield, 8, 1.53f, 3.2f), Burst(spear, 4, 4.2f),
                    G(gunner, 6, 1.62f, 9.2f), G(spear, 4, 1.35f, 9.7f), G(elite, 4, 2.5f, 11.9f), Burst(foot, 4, 13.6f)),
                W(G(elite, 2, 1.6f, 0f), Burst(foot, 4, 1f), G(foot, 20, 0.7f, 2.7f), Burst(gunner, 4, 5f),
                    G(gunner, 12, 1.22f, 5.7f), G(elite, 2, 1.75f, 8.7f), Burst(foot, 4, 9.4f),
                    G(elite, 2, 2.5f, 15.1f), Burst(foot, 4, 16.5f)));
            AssetDatabase.SaveAssets();
            Debug.Log("[Stages] 스테이지 5개 준비 완료");
        }

        static HumanData H(string file) => AssetDatabase.LoadAssetAtPath<HumanData>(HumanDir + "/" + file + ".asset");
        static EquipmentData E(string file) => AssetDatabase.LoadAssetAtPath<EquipmentData>(EquipDir + "/" + file + ".asset");
        static WaveData W(params SpawnGroup[] groups) => SB.Wave(groups);
        static SpawnGroup G(HumanData h, int count, float interval, float delay) => SB.Group(h, count, interval, delay);
        static SpawnGroup Burst(HumanData h, int count, float delay) => G(h, count, 0.26f, delay);

        // 병종별 대열을 하나의 시간표로 묶는다. 작은 무리 3~6명, 큰 묶음 10~20명 뒤에 잠깐 쉰다.
        // 시드가 스테이지·웨이브마다 달라 박자가 반복되지 않고, 데이터를 다시 만들어도 같은 구성이 된다.
        static void ArrangeDemoWave(WaveData wave, int seed, int routeCount)
        {
            var planned = new List<SpawnGroup>();
            foreach (SpawnGroup group in wave.groups)
                for (int i = 0; i < group.count; i++)
                {
                    SpawnGroup unit = G(group.human, 1, 0.4f, group.startDelay + i * group.interval);
                    unit.route = group.route >= 0 ? group.route : i % routeCount;
                    planned.Add(unit);
                }
            planned.Sort((a, b) => a.startDelay.CompareTo(b.startDelay));

            // 추가 일반병 4명도 대열 중간에 나누어 넣는다.
            HumanData extra = wave.groups.Exists(g => g.human == foot) ? foot : club;
            int originalCount = planned.Count;
            for (int i = 0; i < 4; i++)
            {
                SpawnGroup unit = G(extra, 1, 0.4f, 0f);
                unit.route = i % routeCount;
                planned.Insert((i + 1) * originalCount / 5 + i, unit);
            }

            var random = new System.Random(seed);
            var scheduled = new List<SpawnGroup>();
            int cursor = 0, previousBatchSize = 0;
            float time = 0f;
            while (cursor < planned.Count)
            {
                int remaining = planned.Count - cursor;
                int batchSize = remaining;
                if (remaining > 20)
                {
                    var sizes = new List<int>();
                    for (int size = 10; size <= 20; size++)
                    {
                        int rest = remaining - size;
                        if (size != previousBatchSize && rest >= 10 && (rest > 20 || rest != size)) sizes.Add(size);
                    }
                    batchSize = sizes[random.Next(sizes.Count)];
                }
                previousBatchSize = batchSize;
                int inBatch = 0;
                while (inBatch < batchSize)
                {
                    int left = batchSize - inBatch;
                    int squadSize = left <= 6 ? left : random.Next(3, 7);
                    if (left > 6 && left - squadSize < 3) squadSize = left - 3;
                    float interval = SpawnDelay(random, 0.3f, 0.5f);
                    for (int i = 0; i < squadSize; i++)
                    {
                        SpawnGroup unit = planned[cursor++];
                        SpawnGroup last = scheduled.Count > 0 ? scheduled[scheduled.Count - 1] : null;
                        if (i > 0 && last.human == unit.human && last.route == unit.route) last.count++;
                        else
                        {
                            SpawnGroup group = G(unit.human, 1, interval, time);
                            group.route = unit.route;
                            scheduled.Add(group);
                        }
                        if (i < squadSize - 1) time = Mathf.Round((time + interval) * 100f) / 100f;
                    }
                    inBatch += squadSize;
                    if (inBatch < batchSize) time += SpawnDelay(random, 0.8f, 1.5f);
                }
                // 다른 병종도 이 휴식 구간에 끼어들지 않도록 전체 출현 시간을 함께 밀어 둔다.
                if (cursor < planned.Count) time += SpawnDelay(random, 3.2f, 4.8f);
            }
            wave.groups = scheduled;
        }

        static float SpawnDelay(System.Random random, float min, float max) =>
            Mathf.Round((min + (max - min) * (float)random.NextDouble()) * 100f) / 100f;

        static void Stage(int number, string name, int castleHp, float hpScale, EquipmentData[] loot, params WaveData[] waves)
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
            s.startGold = StageData.DemoStartGold;
            s.humanHpScale = hpScale;   // 난이도: 인간 체력 배율 (balance 자동 플레이로 맞춤)
            s.towers = new List<TowerData>(first.towers);
            s.loot = new List<EquipmentData>(loot);
            s.extractionLimits = new List<ExtractionLimit>();
            foreach (EquipmentData e in loot) s.extractionLimits.Add(new ExtractionLimit { item = e, limit = 7 });
            s.waves = new List<WaveData>(waves);
            StageMap map = s.mapPrefab != null ? s.mapPrefab.GetComponent<StageMap>() : null;
            int routeCount = Mathf.Max(1, map != null ? map.RouteCount : 1);
            for (int i = 0; i < s.waves.Count; i++) ArrangeDemoWave(s.waves[i], number * 100 + i, routeCount);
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
