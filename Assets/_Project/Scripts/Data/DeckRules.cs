using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DemonCastle
{
    // 방어 덱 규칙 (기획서 3.1): 전체 몬스터 타워 중 4종을 골라 스테이지에 가져간다. 덱에서 뺀 타워는 그 스테이지에서 지을 수 없다.
    // 임시 규칙 (12/13): 아직 그림·동작이 없는 타워(prefab 없음)는 고를 수 없고 "준비 중"으로 보인다.
    //   고를 수 있는 타워가 4종보다 적으면 그 수만큼 고르면 된다 (지금은 해골 궁수·슬라임 둥지·골렘 제단 3종이라 3칸).
    //   새 타워가 완성되면 자동으로 4칸을 다 채워야 출전할 수 있다.
    public static class DeckRules
    {
        public const int Size = 4;

        public static bool IsPlayable(TowerData t) => t != null && t.prefab != null;

        public static int RequiredSize(IEnumerable<TowerData> roster) => Mathf.Min(Size, roster.Count(IsPlayable));

        public static bool IsComplete(ICollection<TowerData> deck, IEnumerable<TowerData> roster) => deck.Count == RequiredSize(roster);

        // 추천 덱: 스테이지 기본 타워 → 나머지 고를 수 있는 타워 순서로 채운다
        public static List<TowerData> Recommended(StageData stage, IList<TowerData> roster)
        {
            var deck = new List<TowerData>();
            if (stage != null) foreach (TowerData t in stage.towers) TryAdd(deck, t, roster);
            foreach (TowerData t in roster) TryAdd(deck, t, roster);
            return deck;
        }

        // 저장된 id 목록 → 덱. 없는 타워·준비 중 타워·중복은 빼고, 모자라면 추천 덱으로 채운다
        public static List<TowerData> FromIds(IList<string> ids, StageData stage, IList<TowerData> roster)
        {
            var deck = new List<TowerData>();
            if (ids != null)
                foreach (string id in ids) TryAdd(deck, roster.FirstOrDefault(t => t != null && t.id == id), roster);
            if (deck.Count < RequiredSize(roster))
                foreach (TowerData t in Recommended(stage, roster)) TryAdd(deck, t, roster);
            return deck;
        }

        public static List<string> ToIds(IEnumerable<TowerData> deck) => deck.Where(t => t != null).Select(t => t.id).ToList();

        static void TryAdd(List<TowerData> deck, TowerData t, IList<TowerData> roster)
        {
            if (deck.Count >= Size || !IsPlayable(t) || deck.Contains(t) || !roster.Contains(t)) return;
            deck.Add(t);
        }
    }
}
