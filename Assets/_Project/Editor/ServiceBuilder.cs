using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 기말 필수 요소: Login 씬, Firebase 설정 파일, 부활 창·골드 광고 버튼(Game), 계정 영역·상점 버튼(Lobby).
    // 이미 있는 것은 다시 만들지 않는다.
    // 메뉴: Tools > 기말 필수 적용 (로그인·광고·결제)
    // 배치: -executeMethod DemonCastle.EditorTools.ServiceBuilder.Build [-firebaseKey <키> -firebaseDb <주소>]
    public static class ServiceBuilder
    {
        const string ResourcesDir = "Assets/_Project/Resources";
        const string ConfigPath = ResourcesDir + "/FirebaseConfig.asset";
        const string LoginScene = "Assets/_Project/Scenes/Login.unity";
        const string LobbyScene = "Assets/_Project/Scenes/Lobby.unity";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";

        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);

        [MenuItem("Tools/기말 필수 적용 (로그인·광고·결제)")]
        public static void Build()
        {
            SB.MakeSprites();
            SB.SetupFont();
            MakeConfig();
            MakeLoginScene();
            EditScene(GameScene, AddGameUI);
            EditScene(LobbyScene, AddLobbyUI);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(LoginScene, true),
                new EditorBuildSettingsScene(LobbyScene, true),
                new EditorBuildSettingsScene(GameScene, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[Service] 로그인·광고·결제 화면 연결 완료");
        }

        // Firebase 설정 파일. 배치 인자로 키를 받으면 채운다 (Inspector에서 직접 넣어도 된다)
        static void MakeConfig()
        {
            SB.EnsureFolder(ResourcesDir);
            var config = AssetDatabase.LoadAssetAtPath<FirebaseConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<FirebaseConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            string key = Arg("-firebaseKey"), db = Arg("-firebaseDb");
            if (!string.IsNullOrEmpty(key)) config.apiKey = key.Trim();
            if (!string.IsNullOrEmpty(db)) config.databaseUrl = db.Trim().TrimEnd('/');
            EditorUtility.SetDirty(config);
            Debug.Log("[Service] Firebase 설정: " + (config.IsSet ? "입력됨" : "비어 있음 (Inspector에서 넣어야 로그인 가능)"));
        }

        static string Arg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        // ---------- Login 씬 ----------

        static void MakeLoginScene()
        {
            if (File.Exists(LoginScene)) { Debug.Log("[Service] Login 씬이 이미 있어 건너뜁니다"); return; }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SB.MakeCamera(SB.C("#1E1428"));
            SB.MakeEventSystem();
            Canvas canvas = SB.MakeCanvas("LoginCanvas");
            var login = canvas.gameObject.AddComponent<LoginUI>();

            var title = SB.Text(canvas.transform, "Title", "마왕성 방어전", 72, SB.C("#FFD166"), TextAlignmentOptions.Center);
            SB.Anchor(title.rectTransform, Mid, Mid, Mid, new Vector2(0f, 170f), new Vector2(900f, 100f));
            var subtitle = SB.Text(canvas.transform, "Subtitle", "Demon Castle Defense", 28, SB.C("#C9B8E8"), TextAlignmentOptions.Center);
            SB.Anchor(subtitle.rectTransform, Mid, Mid, Mid, new Vector2(0f, 100f), new Vector2(900f, 40f));

            login.startButton = SB.Button(canvas.transform, "StartButton", "게스트로 시작", 32, SB.C("#7A2E2E"), out login.startLabel, out _);
            SB.Anchor((RectTransform)login.startButton.transform, Mid, Mid, Mid, new Vector2(0f, -10f), new Vector2(400f, 84f));
            login.statusText = SB.Text(canvas.transform, "Status", "", 22, SB.C("#E0D6C8"), TextAlignmentOptions.Center);
            SB.Anchor(login.statusText.rectTransform, Mid, Mid, Mid, new Vector2(0f, -90f), new Vector2(1000f, 36f));
            login.offlineButton = SB.Button(canvas.transform, "OfflineButton", "로그인 없이 하기", 22, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)login.offlineButton.transform, Mid, Mid, Mid, new Vector2(0f, -150f), new Vector2(260f, 50f));
            var hint = SB.Text(canvas.transform, "Hint", "게스트 로그인: 같은 브라우저에서는 다시 접속해도 같은 손님으로 이어서 플레이", 18, SB.C("#8A7F99"), TextAlignmentOptions.Center);
            SB.Anchor(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1000f, 30f));
            login.versionText = SB.Text(canvas.transform, "Version", "v", 20, SB.C("#8A7F99"), TextAlignmentOptions.BottomRight);
            SB.Anchor(login.versionText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(200f, 30f));

            EditorSceneManager.SaveScene(scene, LoginScene);
        }

        // ---------- Game 씬: 골드 광고 버튼, 부활 창 ----------

        static void AddGameUI(Scene scene)
        {
            var hud = FindInScene<HudView>(scene);
            if (hud == null) { Debug.LogError("[Service] Game 씬에 HUD가 없습니다"); return; }
            Transform canvas = hud.transform;

            if (hud.goldAdButton == null)
            {
                hud.goldAdButton = SB.Button(canvas, "GoldAdButton", "광고 보고 골드 +100", 22, SB.C("#2F6A8A"), out _, out _);
                SB.Anchor((RectTransform)hud.goldAdButton.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(20f, 92f), new Vector2(240f, 52f));
                hud.goldAdButton.gameObject.SetActive(false);
            }

            if (hud.revivePanel == null)
            {
                RectTransform dim = SB.Panel(canvas, "Revive", new Color(0f, 0f, 0f, 0.6f));
                SB.Stretch(dim);
                Transform result = canvas.Find("Result");
                if (result) dim.SetSiblingIndex(result.GetSiblingIndex());   // 결과 화면보다 아래, 나머지보다 위
                var panel = dim.gameObject.AddComponent<RevivePanel>();

                RectTransform box = SB.Panel(dim, "Box", SB.C("#2A1E1E", 0.97f));
                SB.Anchor(box, Mid, Mid, Mid, Vector2.zero, new Vector2(580f, 400f));
                var title = SB.Text(box, "Title", "마왕성이 무너지기 직전!", 40, SB.C("#FF9A8A"), TextAlignmentOptions.Center);
                SB.Anchor(title.rectTransform, Mid, Mid, Mid, new Vector2(0f, 145f), new Vector2(540f, 56f));
                panel.infoText = SB.Text(box, "Info", "", 22, SB.C("#E0D6C8"), TextAlignmentOptions.Center);
                SB.Anchor(panel.infoText.rectTransform, Mid, Mid, Mid, new Vector2(0f, 92f), new Vector2(540f, 32f));

                panel.adButton = SB.Button(box, "AdButton", "광고 보고 부활", 26, SB.C("#2F6A8A"), out _, out _);
                SB.Anchor((RectTransform)panel.adButton.transform, Mid, Mid, Mid, new Vector2(0f, 25f), new Vector2(400f, 60f));
                panel.gemButton = SB.Button(box, "GemButton", "마석 30개로 부활", 24, SB.C("#6B3FA0"), out panel.gemLabel, out _);
                SB.Anchor((RectTransform)panel.gemButton.transform, Mid, Mid, Mid, new Vector2(0f, -50f), new Vector2(400f, 60f));
                panel.giveUpButton = SB.Button(box, "GiveUpButton", "포기하기", 22, SB.C("#5A3A2E"), out _, out _);
                SB.Anchor((RectTransform)panel.giveUpButton.transform, Mid, Mid, Mid, new Vector2(0f, -135f), new Vector2(200f, 50f));

                hud.revivePanel = panel;
                dim.gameObject.SetActive(false);
            }
            EditorUtility.SetDirty(hud);
        }

        // ---------- Lobby 씬: 계정 영역, 마석, 상점, 로그아웃 ----------

        static void AddLobbyUI(Scene scene)
        {
            var lobby = FindInScene<LobbyUI>(scene);
            if (lobby == null) { Debug.LogError("[Service] Lobby 씬에 LobbyUI가 없습니다"); return; }
            Transform canvas = lobby.transform;
            Vector2 topLeft = new Vector2(0f, 1f), topRight = new Vector2(1f, 1f);

            if (lobby.userText == null)
            {
                lobby.userText = SB.Text(canvas, "User", "손님", 24, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
                SB.Anchor(lobby.userText.rectTransform, topLeft, topLeft, topLeft, new Vector2(20f, -16f), new Vector2(420f, 36f));
            }
            if (lobby.logoutButton == null)
            {
                lobby.logoutButton = SB.Button(canvas, "LogoutButton", "로그아웃", 20, SB.C("#4A3A44"), out _, out _);
                SB.Anchor((RectTransform)lobby.logoutButton.transform, topLeft, topLeft, topLeft, new Vector2(20f, -58f), new Vector2(130f, 40f));
            }
            if (lobby.gemsText == null)
            {
                lobby.gemsText = SB.Text(canvas, "Gems", "마석 0", 26, SB.C("#D7B4FF"), TextAlignmentOptions.MidlineRight);
                SB.Anchor(lobby.gemsText.rectTransform, topRight, topRight, topRight, new Vector2(-20f, -16f), new Vector2(240f, 36f));
            }
            if (lobby.shopButton == null)
            {
                lobby.shopButton = SB.Button(canvas, "ShopButton", "마석 상점", 22, SB.C("#6B3FA0"), out _, out _);
                SB.Anchor((RectTransform)lobby.shopButton.transform, topRight, topRight, topRight, new Vector2(-20f, -58f), new Vector2(170f, 44f));
            }
            EditorUtility.SetDirty(lobby);
        }

        // ---------- 공통 ----------

        static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        static void EditScene(string path, System.Action<Scene> edit)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool wasLoaded = scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            edit(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
