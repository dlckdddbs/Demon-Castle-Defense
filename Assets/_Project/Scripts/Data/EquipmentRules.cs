using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 장비 규칙 (Docs/GDD_v2.2.md 7장). 전투(StageManager)와 로비(봉인 해제 화면)가 같은 규칙을 쓴다.
    //   - 보유: 종류마다 최대 Cap개. 가득 찬 상태로 주우면 1개당 OverflowGold 골드로 바뀐다.
    //   - 다음 판으로 가져간다 (PlayerProfile.warehouse). 판을 이기면 남은 장비 전부(최대 Cap),
    //     지면 "이번 판에 주운 것"만 사라진다 = 가지고 들어간 수와 지금 수 중 작은 쪽만 남는다.
    //   - 봉인 해제: 타워의 장비 개조(Lv3 C 갈래)를 modUnlockCost개로 한 번 풀면 계정에 영구. 전투 중·로비 둘 다 가능.
    //   - 장비 개조: 봉인이 풀린 타워를 Lv3에서 modCost개로 개조 (그 판에서만).
    public static class EquipmentRules
    {
        public const int Cap = 15;
        public const int OverflowGold = 10;

        public static int KeepAfterRun(int carriedIn, int now, bool cleared) =>
            cleared ? Mathf.Clamp(now, 0, Cap) : Mathf.Clamp(Mathf.Min(carriedIn, now), 0, Cap);

        public static int Count(PlayerProfile profile, string itemId)
        {
            foreach (ItemCount c in profile.warehouse)
                if (c.itemId == itemId) return c.count;
            return 0;
        }

        public static void SetCount(PlayerProfile profile, string itemId, int count)
        {
            count = Mathf.Clamp(count, 0, Cap);
            foreach (ItemCount c in profile.warehouse)
                if (c.itemId == itemId) { c.count = count; return; }
            profile.warehouse.Add(new ItemCount { itemId = itemId, count = count });
        }

        public static bool IsUnlocked(PlayerProfile profile, TowerData tower) =>
            tower != null && profile.unlockedMods.Contains(tower.id);

        // 로비에서 봉인 해제: 보유 장비에서 바로 뺀다
        public static bool CanUnlockInLobby(PlayerProfile profile, TowerData tower) =>
            tower != null && tower.HasMod && DeckRules.IsPlayable(tower) && !IsUnlocked(profile, tower) && Count(profile, tower.modEquipment.id) >= tower.modUnlockCost;

        public static bool UnlockInLobby(PlayerProfile profile, TowerData tower)
        {
            if (!CanUnlockInLobby(profile, tower)) return false;
            SetCount(profile, tower.modEquipment.id, Count(profile, tower.modEquipment.id) - tower.modUnlockCost);
            profile.unlockedMods.Add(tower.id);
            return true;
        }

        // 타워들이 쓰는 장비 종류 (화면에 보유 수를 보여 줄 때)
        public static List<EquipmentData> UsedBy(IEnumerable<TowerData> towers)
        {
            var list = new List<EquipmentData>();
            foreach (TowerData t in towers)
                if (t != null && t.HasMod && DeckRules.IsPlayable(t) && !list.Contains(t.modEquipment)) list.Add(t.modEquipment);
            return list;
        }
    }
}
