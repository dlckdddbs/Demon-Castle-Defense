using System;
using UnityEngine;

namespace DemonCastle
{
    // 일시정지와 1x/2x 배속. 전투 시간은 Time.timeScale을 따르고, UI는 unscaled 시간을 쓴다.
    // Hold/Release: 광고나 부활 창처럼 "플레이어가 아닌 쪽"이 잠깐 멈출 때 쓴다. 풀리면 원래 배속·일시정지 상태로 돌아간다.
    public static class GameSpeed
    {
        public static float Speed { get; private set; } = 1f;
        public static bool Paused { get; private set; }
        public static bool Held => holds > 0;
        public static event Action Changed;

        static int holds;

        public static void SetSpeed(float speed) { Speed = speed; Restore(); }
        public static void SetPaused(bool paused) { Paused = paused; Restore(); }
        public static void TogglePause() => SetPaused(!Paused);
        public static void ResetAll() { Speed = 1f; Paused = false; holds = 0; Restore(); }

        public static void Hold() { holds++; Restore(); }
        public static void Release() { holds = Mathf.Max(0, holds - 1); Restore(); }

        public static void Restore()
        {
            Time.timeScale = Paused || holds > 0 ? 0f : Speed;
            Changed?.Invoke();
        }
    }
}
