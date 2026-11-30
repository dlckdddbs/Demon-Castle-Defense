using System;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // JsonUtility는 Dictionary를 저장하지 못하므로 전부 리스트로 둔다 (10강 2.5).
    [Serializable] public class ItemCount { public string itemId; public int count; }
    [Serializable] public class StageItemCount { public int stage; public string itemId; public int count; }
    [Serializable] public class ResearchLevel { public string researchId; public int level; }

    // 계정에 묶이는 영구 데이터 (기획서 부록 A). 전투 중 임시 상태는 여기에 넣지 않는다.
    [Serializable]
    public class PlayerProfile
    {
        public int version = 1;
        public List<int> clearedStages = new List<int>();
        public List<ItemCount> warehouse = new List<ItemCount>();        // 로비 창고
        public List<StageItemCount> extracted = new List<StageItemCount>(); // 스테이지별 누적 반출량
        public List<ResearchLevel> research = new List<ResearchLevel>();  // 마왕 연구

        public bool IsCleared(int stage) => clearedStages.Contains(stage);

        public void MarkCleared(int stage)
        {
            if (!clearedStages.Contains(stage)) clearedStages.Add(stage);
        }
    }

    // 저장은 전부 여기를 거친다. 지금은 PlayerPrefs, 10강 로그인 후에는 Firebase(scores처럼 내 uid 칸)로 바꾼다.
    public static class SaveService
    {
        const string Key = "profile_v1";
        static PlayerProfile cached;

        public static PlayerProfile Profile => cached ??= Load();

        // 자동 플레이 테스트 중에는 실제 저장을 막는다 (테스트 결과가 내 기록에 섞이지 않게)
        public static bool Suspended { get; set; }

        static PlayerProfile Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new PlayerProfile();
            try
            {
                return JsonUtility.FromJson<PlayerProfile>(json) ?? new PlayerProfile();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 불러오기 실패, 새 데이터로 시작: " + e.Message);
                return new PlayerProfile();
            }
        }

        public static void Save()
        {
            if (Suspended) { Debug.Log("[Save] 테스트 중이라 저장하지 않음"); return; }
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Profile));
            PlayerPrefs.Save();
        }
    }
}
