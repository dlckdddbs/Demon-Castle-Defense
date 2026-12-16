using System.Collections.Generic;

namespace DemonCastle
{
    // Build Settings의 씬 이름. Login은 10강(게스트 로그인) 때 맨 앞에 추가한다.
    public static class SceneNames
    {
        public const string Login = "Login";
        public const string Lobby = "Lobby";
        public const string Game = "Game";
    }

    // 로비에서 고른 스테이지를 Game 씬으로 넘기는 통로
    public static class StageSession
    {
        public static StageData Current;
        // 로비에서 확정한 방어 덱 (기획서 3.1). 비어 있으면 스테이지 기본 타워로 (Game 씬을 바로 열 때·자동 테스트)
        public static List<TowerData> Deck;
        // 덱 편성에서 고른 마왕 간부 (기획서 v2.3 8장). 없으면 간부 없이
        public static GeneralData General;
        // 12/15: 방금 스테이지를 지켜 냈다 → 로비로 돌아가면 다음 스테이지 칸을 골라 둔다
        public static bool JustCleared;
        public static bool ReturnToMap;
    }
}
