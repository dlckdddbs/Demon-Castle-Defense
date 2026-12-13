using System.Collections.Generic;
using UnityEngine;

namespace DemonCastle
{
    // 웨이브가 끝나면 사라져야 하는 것 (소환 유닛, 나중에 제물 유닛·점액 지대·거미줄 등)
    public interface IWaveScoped
    {
        void EndWithWave();
    }

    // 기획서 5.1: 웨이브가 끝나면 일반·제물 소환 유닛과 임시 제물 효과를 모두 없앤다. 타워·골드·장비는 그대로.
    //   소환 유닛은 생길 때 Add, 사라질 때 Remove 한다. StageManager가 웨이브 끝에 EndAll을 부른다.
    //   소환 타워(골렘 제단·슬라임 둥지)는 ResummonDelay 뒤에 새 유닛을 다시 부른다 → 다음 웨이브는 새 체력·새 마릿수로 시작.
    public static class WaveScope
    {
        public const float ResummonDelay = 1f;   // 웨이브 끝에 사라진 뒤 다시 부르기까지 (초)

        static readonly List<IWaveScoped> items = new List<IWaveScoped>();

        public static int Count => items.Count;

        public static void Add(IWaveScoped item)
        {
            if (item != null && !items.Contains(item)) items.Add(item);
        }

        public static void Remove(IWaveScoped item) => items.Remove(item);

        public static void Reset() => items.Clear();

        // 등록된 것을 모두 끝낸다. 끝낸 수를 돌려준다.
        public static int EndAll()
        {
            var copy = new List<IWaveScoped>(items);
            items.Clear();
            int ended = 0;
            foreach (IWaveScoped item in copy)
            {
                if (item is Object obj && obj == null) continue;   // 이미 지워진 것
                item.EndWithWave();
                ended++;
            }
            return ended;
        }
    }
}
