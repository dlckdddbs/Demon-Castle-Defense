using System;
using UnityEngine;

namespace DemonCastle
{
    // 일시정지와 1x/2x 배속. 전투 시간은 Time.timeScale을 따르고, UI는 unscaled 시간을 쓴다.
    // 11강 더미 광고도 timeScale로 게임을 멈추므로, 광고가 닫히면 Restore()로 배속을 되돌린다.
    public static class GameSpeed
    {
        public static float Speed { get; private set; } = 1f;
        public static bool Paused { get; private set; }
        public static event Action Changed;

        public static void SetSpeed(float speed) { Speed = speed; Restore(); }
        public static void SetPaused(bool paused) { Paused = paused; Restore(); }
        public static void TogglePause() => SetPaused(!Paused);
        public static void ResetAll() { Speed = 1f; Paused = false; Restore(); }

        public static void Restore()
        {
            Time.timeScale = Paused ? 0f : Speed;
            Changed?.Invoke();
        }
    }
}
