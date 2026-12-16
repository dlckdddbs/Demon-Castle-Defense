using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 자동 플레이 테스트 실행기. PlaytestDriver(런타임)가 Game 씬을 끝까지 진행하면 플레이 모드를 끝낸다.
    // 메뉴: Tools > 자동 플레이 테스트 > ...
    // 배치: -executeMethod DemonCastle.EditorTools.PlaytestRunner.RunBatch -playtestMode defend|idle   (-quit 없이)
    [InitializeOnLoad]
    public static class PlaytestRunner
    {
        const string BatchKey = "DC_PlaytestBatch";
        const string DeadlineKey = "DC_PlaytestDeadline";
        const string ErrorKey = "DC_PlaytestErrors";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";
        const string LobbyScene = "Assets/_Project/Scenes/Lobby.unity";

        static PlaytestRunner()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Watch;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && !SessionState.GetBool(BatchKey, false))
                    SessionState.EraseString(PlaytestDriver.ModeKey);
            };
        }

        [MenuItem("Tools/자동 플레이 테스트/막기 (앞의 적에게 피해)")]
        static void MenuDefend() => Begin("defend", false);

        [MenuItem("Tools/자동 플레이 테스트/구경 (아무것도 안 함)")]
        static void MenuIdle() => Begin("idle", false);

        [MenuItem("Tools/자동 플레이 테스트/궁수로 막기 (실제 타워)")]
        static void MenuArchers() => Begin("archers", false);

        // 골렘 제단을 슬롯마다 옮겨 가며 인간 8명씩 보내고, 붙는 거리·방향·화살을 Console에 기록 (웨이브 없음)
        [MenuItem("Tools/자동 플레이 테스트/골렘 전투 (자리 바꿔 가며)")]
        static void MenuGolemLab() => Begin("golemlab", false);

        // 상태이상 규칙(둔화·속박·독·받는 피해 증가)을 숫자로 확인 (웨이브 없음)
        [MenuItem("Tools/자동 플레이 테스트/상태이상 규칙")]
        static void MenuStatus() => Begin("status", false);

        // 로비 → 덱 편성(고르기·빼기·준비 중 거부) → 출전 → Game 씬에서 덱 밖 타워 건설 거부
        [MenuItem("Tools/자동 플레이 테스트/로비·덱 편성")]
        static void MenuLobby() => Begin("lobby", false);

        [MenuItem("Tools/자동 플레이 테스트/일시정지·로비 귀환·간부 배치 차단")]
        static void MenuPause() => Begin("pause", false);

        [MenuItem("Tools/자동 플레이 테스트/발표 점검 (스테이지 재진입 반복)")]
        static void MenuPresentation() => Begin("presentation", false);

        // 궁수·슬라임·골렘 Lv3 → 진화 A/B, 진화한 채로 웨이브 1
        [MenuItem("Tools/자동 플레이 테스트/Lv3 진화")]
        static void MenuEvolve() => Begin("evolve", false);

        // 장비 보유(15, 넘치면 골드), 전투 중 봉인 해제, 장비 개조 C, 지면 이번 판에 주운 것만 사라짐
        [MenuItem("Tools/자동 플레이 테스트/장비 개조")]
        static void MenuEquip() => Begin("equip", false);

        // 타워 판매(두 번 클릭), 장비 떨어뜨리기 연출, 웨이브 사이 덱 바꾸기 (판당 3번)
        [MenuItem("Tools/자동 플레이 테스트/판매, 덱 바꾸기, 장비 떨어뜨리기")]
        static void MenuSell() => Begin("sell", false);

        // 12/14 새 타워 5종 능력과 진화 A/B/C
        [MenuItem("Tools/자동 플레이 테스트/새 타워 능력")]
        static void MenuTowers() => Begin("towers", false);

        [MenuItem("Tools/자동 플레이 테스트/스테이지·간부·시너지·연구")]
        static void MenuContent() => Begin("content", false);

        [MenuItem("Tools/자동 플레이 테스트/밸런스 (스테이지 5개 × 덱 3개)")]
        static void MenuBalance() => Begin("balance", false);

        // 사진은 프로젝트 폴더 Temp/sizes_100.png, Temp/sizes_85.png
        [MenuItem("Tools/자동 플레이 테스트/새 화풍 크기 비교 (사진 2장)")]
        static void MenuSizes() => Begin("sizes", false);

        public static void RunBatch()
        {
            string mode = "defend";
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-playtestMode") mode = args[i + 1];
                if (args[i] == "-playtestShot") SessionState.SetString(PlaytestDriver.ShotKey, args[i + 1]);
            }
            Begin(mode, true);
        }

        static void Begin(string mode, bool batch)
        {
            if (!batch && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetString(PlaytestDriver.ModeKey, mode);
            SessionState.SetBool(BatchKey, batch);
            SessionState.SetInt(ErrorKey, 0);
            float timeout = mode == "golemlab" ? 1500f : mode == "balance" ? 900f : 300f;
            SessionState.SetFloat(DeadlineKey, (float)EditorApplication.timeSinceStartup + timeout);
            EditorSceneManager.OpenScene(mode == "lobby" ? LobbyScene : GameScene, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static bool Active => !string.IsNullOrEmpty(SessionState.GetString(PlaytestDriver.ModeKey, ""));

        static void OnLog(string message, string stackTrace, LogType type)
        {
            if (!Active) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                SessionState.SetInt(ErrorKey, SessionState.GetInt(ErrorKey, 0) + 1);
            if (message.StartsWith("[Playtest] done")) EditorApplication.delayCall += () => Finish(0);   // done 줄이 로그에 먼저 남도록 한 프레임 뒤에
        }

        static void Watch()
        {
            if (!Active) return;
            if (EditorApplication.timeSinceStartup > SessionState.GetFloat(DeadlineKey, float.MaxValue))
            {
                Debug.LogWarning("[Playtest] 시간 초과");
                Finish(2);
            }
        }

        static void Finish(int code)
        {
            int errors = SessionState.GetInt(ErrorKey, 0);
            bool batch = SessionState.GetBool(BatchKey, false);
            SessionState.EraseString(PlaytestDriver.ModeKey);
            SessionState.EraseBool(BatchKey);
            Debug.Log("[Playtest] finished code=" + code + " errors=" + errors);
            if (batch) EditorApplication.Exit(errors > 0 ? 1 : code);
            else EditorApplication.ExitPlaymode();
        }
    }
}
