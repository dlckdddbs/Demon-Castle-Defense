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
    }
}
