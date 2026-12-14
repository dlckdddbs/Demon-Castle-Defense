using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // JsonUtility는 Dictionary를 저장하지 못하므로 전부 리스트로 둔다 (10강 2.5).
    [Serializable] public class ItemCount { public string itemId; public int count; }
    [Serializable] public class StageItemCount { public int stage; public string itemId; public int count; }
    [Serializable] public class ResearchLevel { public string researchId; public int level; }
    [Serializable] public class PurchaseRecord { public string productId; public int priceWon; public int gems; public string time; }

    // 계정에 묶이는 영구 데이터 (기획서 부록 A + 기말 필수 요소). 전투 중 임시 상태는 넣지 않는다.
    [Serializable]
    public class PlayerProfile
    {
        public int version = 2;
        public List<int> clearedStages = new List<int>();
        public int gems;                                                   // 마석 (더미 결제로 얻는 유료 재화)
        public int adInterstitial;                                         // 본 광고 횟수
        public int adRewarded;
        public List<PurchaseRecord> purchases = new List<PurchaseRecord>();
        public List<ItemCount> warehouse = new List<ItemCount>();          // 보유 장비 (종류마다 최대 15, 다음 판으로 가져간다)
        public List<StageItemCount> extracted = new List<StageItemCount>(); // 스테이지별 누적 반출량
        public List<ResearchLevel> research = new List<ResearchLevel>();   // 마왕 연구
        public List<string> deck = new List<string>();                     // 방어 덱 (타워 id, 기획서 3.1)
        public string general = "";                                         // 데려갈 마왕 간부 id (기획서 v2.3 8장, 빈 칸 = 없음)
        public List<string> unlockedMods = new List<string>();             // 봉인 해제한 장비 개조 (타워 id, 기획서 v2.2)

        public bool IsCleared(int stage) => clearedStages.Contains(stage);

        public void MarkCleared(int stage)
        {
            if (!clearedStages.Contains(stage)) clearedStages.Add(stage);
        }
    }

    // 저장은 전부 여기를 거친다: 브라우저 저장소(PlayerPrefs) + 로그인했으면 Firebase dcd/profiles/{uid}
    public static class SaveService
    {
        static PlayerProfile cached;
        static string cachedKey;
        static bool pushing, pushAgain;

        // 손님마다 따로, 로그인 없이 하면 offline 칸
        static string Key => "dcd_profile_" + (AuthService.LoggedIn ? AuthService.Uid : "offline");

        public static PlayerProfile Profile
        {
            get
            {
                if (cached == null || cachedKey != Key) { cached = LoadLocal(); cachedKey = Key; }
                return cached;
            }
        }

        public static event Action ProfileChanged;

        // 자동 플레이 테스트 중에는 실제 저장을 막는다 (테스트 결과가 내 기록에 섞이지 않게)
        public static bool Suspended { get; set; }

        static PlayerProfile LoadLocal()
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
            ProfileChanged?.Invoke();
            if (Suspended) { Debug.Log("[Save] 테스트 중이라 저장하지 않음"); return; }
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Profile));
            PlayerPrefs.Save();
            PushToServer();
        }

        // 서버 저장은 하나씩. 저장 중에 또 바뀌면 끝난 뒤 최신 상태로 한 번 더 (10강 2.14 busy)
        static void PushToServer()
        {
            if (!RemoteStore.Available) return;
            if (pushing) { pushAgain = true; return; }
            pushing = true;
            CoroutineHost.Run(PushRoutine());
        }

        static IEnumerator PushRoutine()
        {
            do
            {
                pushAgain = false;
                yield return RemoteStore.Put("profiles", "", JsonUtility.ToJson(Profile));
            } while (pushAgain);
            pushing = false;
        }

        // 로그인 직후: 서버에 기록이 있으면 그걸로, 없으면(새 손님) 지금 기록을 올린다 → 다시 접속해도 이어서 플레이
        public static IEnumerator SyncOnLogin()
        {
            cached = null;
            bool ok = false;
            string body = null;
            yield return RemoteStore.Get("profiles", "", (success, text) => { ok = success; body = text; });

            if (ok && body != null && body.TrimStart().StartsWith("{"))
            {
                PlayerProfile server = null;
                try { server = JsonUtility.FromJson<PlayerProfile>(body); }
                catch (Exception e) { Debug.LogWarning("[Save] 서버 기록을 읽지 못함: " + e.Message); }
                if (server != null)
                {
                    cached = server;
                    cachedKey = Key;
                    PlayerPrefs.SetString(Key, body);
                    PlayerPrefs.Save();
                    ProfileChanged?.Invoke();
                    Debug.Log("[Save] 서버 기록을 불러왔습니다");
                    yield break;
                }
            }
            Save();   // 새 손님이거나 서버를 못 읽음 → 이 기기의 기록을 기준으로
        }
    }
}
