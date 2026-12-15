using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // 로비 씬을 새로 짓는다. 12/15 밤: 타이틀(게임 시작) + 스테이지 지도(깃발 5개, 위 막대 계정·마석·상점, 아래 막대 메뉴·스테이지 정보)
    // + 덱 편성 화면(DeckPanel, 처음엔 숨김). 예전 LobbyCanvas는 지우고 다시 만든다 (카메라·EventSystem은 그대로).
    // 메뉴: Tools > 로비 다시 만들기 (덱 편성 포함)
    // 배치: -executeMethod DemonCastle.EditorTools.LobbyBuilder.Build -quit
    public static class LobbyBuilder
    {
        const string LobbyScene = "Assets/_Project/Scenes/Lobby.unity";
        const string StagePath = "Assets/_Project/Data/Stages/Stage_01.asset";
        const string TowerDir = "Assets/_Project/Data/Towers";
        const string BackgroundPath = "Assets/_Project/Art/Maps/StageRiver_Background.png";

        // 덱 화면 카드 순서: 공격형 → 소환형
        static readonly string[] RosterOrder = { "skeleton_archer", "mage", "skull_catapult", "poison_mushroom", "slime_nest", "golem_altar", "undead_crypt", "spider_nest" };

        static readonly Vector2 Mid = new Vector2(0.5f, 0.5f);
        static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        static readonly Vector2 TopRight = new Vector2(1f, 1f);
        static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        static readonly Vector2 BottomRight = new Vector2(1f, 0f);

        [MenuItem("Tools/로비 다시 만들기 (덱 편성 포함)")]
        public static void Build()
        {
            SB.MakeSprites();
            SB.SetupFont();
            var scene = EditorSceneManager.OpenScene(LobbyScene, OpenSceneMode.Single);

            StageData[] stages = StageCatalogBuilder.LoadAll();   // 12/14: 스테이지 5개 (번호 순)
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var old = root.GetComponentInChildren<LobbyUI>(true);
                if (old == null) continue;
                Object.DestroyImmediate(old.gameObject);
            }
            if (Object.FindFirstObjectByType<Camera>() == null) SB.MakeCamera(SB.C("#1E1428"));
            if (Object.FindFirstObjectByType<EventSystem>() == null) SB.MakeEventSystem();

            Canvas canvas = SB.MakeCanvas("LobbyCanvas");
            var lobby = canvas.gameObject.AddComponent<LobbyUI>();
            lobby.stages = stages;
            lobby.roster = LoadRoster();
            lobby.generals = LoadGenerals();

            BuildLobby(canvas.transform, lobby);
            lobby.deckPanel = BuildDeckPanel(canvas.transform);
            lobby.modPanel = BuildModPanel(canvas.transform);

            EditorUtility.SetDirty(lobby);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Lobby] 로비 다시 만들기 완료 (타워 " + lobby.roster.Length + "종: " + string.Join(", ", lobby.roster.Select(t => t.id)) + ")");
        }

        // 마왕 간부 (기획서 v2.3 8장): 여는 스테이지 순
        internal static GeneralData[] LoadGenerals()
        {
            var list = AssetDatabase.FindAssets("t:GeneralData", new[] { "Assets/_Project/Data/Generals" })
                .Select(g => AssetDatabase.LoadAssetAtPath<GeneralData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(g => g != null).OrderBy(g => g.unlockStage).ToArray();
            return list;
        }

        internal static TowerData[] LoadRoster()
        {
            var all = AssetDatabase.FindAssets("t:TowerData", new[] { TowerDir })
                .Select(g => AssetDatabase.LoadAssetAtPath<TowerData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(t => t != null).ToList();
            int Order(TowerData t) { int i = System.Array.IndexOf(RosterOrder, t.id); return i < 0 ? 99 : i; }
            return all.OrderBy(Order).ThenBy(t => t.id).ToArray();
        }

        // ---------- 로비 ----------

        // 12/15 밤 임시 그림: 마왕성으로 가는 외길 (StageTest 배경). 진짜 지도·타이틀 그림이 오면 바꾼다
        const string MapArtPath = "Assets/_Project/Art/Maps/StageTest_Background.png";

        // 스테이지 깃발 자리: 지도 그림(1920x1080) 위 길 가운데를 0~1 비율로 (왼쪽 아래가 0,0).
        //   스테이지 1 = 위쪽 숲 입구 → 5 = 마왕성 문 앞 (인간이 성으로 다가올수록 어려워진다)
        static readonly Vector2[] MapFlags =
        {
            new Vector2(0.375f, 0.778f),
            new Vector2(0.182f, 0.583f),
            new Vector2(0.180f, 0.330f),   // 3·4는 아래 막대에 이름표가 닿지 않게 길 위쪽으로
            new Vector2(0.530f, 0.290f),
            new Vector2(0.833f, 0.407f),
        };

        // 12/15 밤 사용자: 게임 화면 위에 얹은 로비가 아니라 진짜 로비 = 타이틀 → 게임 시작 → 스테이지 지도
        static void BuildLobby(Transform canvas, LobbyUI lobby)
        {
            BuildTitle(canvas, lobby);
            BuildMap(canvas, lobby);
            lobby.invasionPopup = BuildInvasionPopup(canvas);
        }

        // ---------- 타이틀 ----------

        static void BuildTitle(Transform canvas, LobbyUI lobby)
        {
            var root = SB.UIObject(canvas, "TitleScreen");
            SB.Stretch(root);
            lobby.titleScreen = root.gameObject;

            // 배경 (임시): 지도 그림의 마왕성 쪽을 크게 잘라 어둡게 깐다
            var bg = SB.UIObject(root, "Background");
            var raw = bg.gameObject.AddComponent<RawImage>();
            raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(MapArtPath);
            raw.uvRect = new Rect(0.42f, 0.22f, 0.58f, 0.58f);
            raw.color = raw.texture != null ? Color.white : SB.C("#1E1428");
            raw.raycastTarget = false;
            Envelope(bg);
            var shade = SB.Panel(root, "Shade", new Color(0.06f, 0.02f, 0.1f, 0.88f));   // Linear 색 공간: 0.72는 밝기가 56%나 남아 풀밭처럼 보였다 → 0.88 (약 38%)
            SB.Stretch(shade);
            shade.GetComponent<Image>().raycastTarget = false;

            var titleShadow = SB.Text(root, "TitleShadow", "마왕성 방어전", 84, new Color(0.08f, 0.02f, 0.1f, 0.9f), TextAlignmentOptions.Center);
            SB.Anchor(titleShadow.rectTransform, Mid, Mid, Mid, new Vector2(4f, 145f), new Vector2(1000f, 110f));
            var title = SB.Text(root, "Title", "마왕성 방어전", 84, SB.C("#FFD166"), TextAlignmentOptions.Center);
            SB.Anchor(title.rectTransform, Mid, Mid, Mid, new Vector2(0f, 150f), new Vector2(1000f, 110f));
            var subtitle = SB.Text(root, "Subtitle", "Demon Castle Defense", 26, SB.C("#C9B8E8"), TextAlignmentOptions.Center);
            SB.Anchor(subtitle.rectTransform, Mid, Mid, Mid, new Vector2(0f, 82f), new Vector2(900f, 36f));

            lobby.gameStartButton = SB.Button(root, "GameStartButton", "게임 시작", 38, SB.C("#8E2F2F"), out _, out _);
            SB.Anchor((RectTransform)lobby.gameStartButton.transform, Mid, Mid, Mid, new Vector2(0f, -40f), new Vector2(320f, 84f));
            lobby.progressText = SB.Text(root, "Progress", "", 20, SB.C("#E8DDF5"), TextAlignmentOptions.Center);
            SB.Anchor(lobby.progressText.rectTransform, Mid, Mid, Mid, new Vector2(0f, -116f), new Vector2(700f, 30f));

            lobby.titleUserText = SB.Text(root, "User", "", 18, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(lobby.titleUserText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(20f, -14f), new Vector2(560f, 30f));
            lobby.versionText = SB.Text(root, "Version", "v", 16, SB.C("#8A7F99"), TextAlignmentOptions.BottomRight);
            SB.Anchor(lobby.versionText.rectTransform, BottomRight, BottomRight, BottomRight, new Vector2(-14f, 10f), new Vector2(200f, 24f));
        }

        // 그림 비율(16:9)을 지키면서 화면을 덮는다 (창 비율이 달라도 깃발이 길 위에 그대로 있게)
        static void Envelope(RectTransform rt)
        {
            SB.Anchor(rt, Mid, Mid, Mid, Vector2.zero, new Vector2(1280f, 720f));
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 16f / 9f;
        }

        // ---------- 스테이지 지도 ----------

        static void BuildMap(Transform canvas, LobbyUI lobby)
        {
            var root = SB.UIObject(canvas, "MapScreen");
            SB.Stretch(root);
            lobby.mapScreen = root.gameObject;

            var bg = SB.UIObject(root, "Background");
            var bgImage = bg.gameObject.AddComponent<Image>();
            bgImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(MapArtPath);
            bgImage.color = bgImage.sprite != null ? Color.white : SB.C("#2E4A2A");
            bgImage.raycastTarget = false;
            Envelope(bg);

            // 스테이지 깃발: 지도 그림의 자식이라 그림과 같이 늘고 줄어든다
            lobby.stageNodes = new LobbyUI.StageNodeView[lobby.stages.Length];
            lobby.stagePosters = new HumanData[lobby.stages.Length];
            for (int i = 0; i < lobby.stages.Length; i++)
            {
                lobby.stageNodes[i] = StageMarker(bg, i, MapFlags[Mathf.Min(i, MapFlags.Length - 1)]);
                lobby.stagePosters[i] = StagePoster(lobby.stages[i].stageNumber);
            }

            // 위 막대: 타이틀로, 계정 / 지도 이름 / 마석, 상점 (불투명: Linear 색 공간이라 반투명은 거의 안 보인다)
            var top = SB.Panel(root, "TopBar", new Color(0.07f, 0.05f, 0.1f, 1f));
            SB.Anchor(top, TopLeft, TopRight, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 58f));
            Vector2 left = new Vector2(0f, 0.5f), right = new Vector2(1f, 0.5f);
            lobby.backToTitleButton = SB.Button(top, "BackToTitle", "타이틀로", 20, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)lobby.backToTitleButton.transform, left, left, left, new Vector2(10f, 0f), new Vector2(112f, 40f));
            lobby.userText = SB.Text(top, "User", "손님", 16, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(lobby.userText.rectTransform, left, left, left, new Vector2(134f, 0f), new Vector2(300f, 40f));
            lobby.logoutButton = SB.Button(top, "LogoutButton", "로그아웃", 16, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)lobby.logoutButton.transform, left, left, left, new Vector2(440f, 0f), new Vector2(96f, 36f));
            var mapTitle = SB.Text(top, "MapTitle", "스테이지 선택", 28, SB.C("#FFD166"), TextAlignmentOptions.Center);
            SB.Anchor(mapTitle.rectTransform, Mid, Mid, Mid, Vector2.zero, new Vector2(420f, 50f));
            lobby.gemsText = SB.Text(top, "Gems", "마석 0", 22, SB.C("#D7B4FF"), TextAlignmentOptions.MidlineRight);
            SB.Anchor(lobby.gemsText.rectTransform, right, right, right, new Vector2(-150f, 0f), new Vector2(170f, 40f));
            lobby.shopButton = SB.Button(top, "ShopButton", "마석 상점", 20, SB.C("#6B3FA0"), out _, out _);
            SB.Anchor((RectTransform)lobby.shopButton.transform, right, right, right, new Vector2(-10f, 0f), new Vector2(130f, 40f));

            // 아래 막대: 메뉴 4개 | 고른 스테이지 (이름, 기록·보상, 웨이브 수, 지금 덱, 출전 준비)
            var bottom = SB.Panel(root, "BottomBar", new Color(0.07f, 0.05f, 0.1f, 1f));
            SB.Anchor(bottom, BottomLeft, BottomRight, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 116f));
            lobby.deckButton = MapMenuButton(bottom, "DeckButton", "덱 편성", "시너지 확인", SB.C("#4B3470"), 0);
            lobby.warehouseButton = MapMenuButton(bottom, "WarehouseButton", "봉인 해제", "장비 개조", SB.C("#2F5560"), 1);
            lobby.warehouseLabel = lobby.warehouseButton.GetComponentInChildren<TMP_Text>();
            lobby.researchButton = MapMenuButton(bottom, "ResearchButton", "마왕 연구", "장비 연구, 계약", SB.C("#6A2E4A"), 2);
            lobby.invasionButton = MapMenuButton(bottom, "InvasionButton", "역침공", "준비 중", SB.C("#3A3342"), 3);

            var card = SB.Panel(bottom, "StageCard", new Color(0.13f, 0.09f, 0.17f, 1f));
            card.anchorMin = new Vector2(0f, 0.5f);
            card.anchorMax = new Vector2(1f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.offsetMin = new Vector2(612f, -50f);
            card.offsetMax = new Vector2(-12f, 50f);
            lobby.stageTitleText = SB.Text(card, "StageTitle", "스테이지 1", 22, Color.white, TextAlignmentOptions.MidlineLeft);
            SB.Anchor(lobby.stageTitleText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(14f, -4f), new Vector2(470f, 30f));
            lobby.infoText = SB.Text(card, "Info", "", 14, SB.C("#E0D6C8"), TextAlignmentOptions.TopLeft);
            SB.Anchor(lobby.infoText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(14f, -33f), new Vector2(470f, 34f));
            lobby.infoText.enableAutoSizing = true;
            lobby.infoText.fontSizeMin = 10f;
            lobby.infoText.fontSizeMax = 14f;
            lobby.infoText.lineSpacing = -6f;
            var deckLabel = SB.Text(card, "DeckLabel", "지금 덱", 14, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(deckLabel.rectTransform, BottomLeft, BottomLeft, BottomLeft, new Vector2(14f, 5f), new Vector2(56f, 34f));
            lobby.deckIcons = new Image[DeckRules.Size];
            for (int i = 0; i < DeckRules.Size; i++)
            {
                var box = SB.Panel(card, "DeckSlot" + i, SB.C("#2B2236"));
                SB.Anchor(box, BottomLeft, BottomLeft, BottomLeft, new Vector2(72f + i * 40f, 4f), new Vector2(36f, 36f));
                box.GetComponent<Image>().raycastTarget = false;
                lobby.deckIcons[i] = IconImage(box, "Icon", 30f);
            }
            lobby.startButton = SB.Button(card, "StartButton", "출전 준비", 26, SB.C("#7A2E2E"), out _, out _);
            SB.Anchor((RectTransform)lobby.startButton.transform, right, right, right, new Vector2(-10f, 0f), new Vector2(156f, 80f));
        }

        static Button MapMenuButton(Transform parent, string name, string label, string note, Color color, int index)
        {
            string text = label + "\n<size=62%><color=#B8AFC4>" + note + "</color></size>";
            var button = SB.Button(parent, name, text, 22, color, out TMP_Text labelText, out _);
            labelText.textWrappingMode = TextWrappingModes.Normal;
            labelText.lineSpacing = -14f;
            Vector2 left = new Vector2(0f, 0.5f);
            SB.Anchor((RectTransform)button.transform, left, left, left, new Vector2(12f + index * 148f, 0f), new Vector2(140f, 92f));
            var colors = button.colors;
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.75f);
            button.colors = colors;
            return button;
        }

        // 스테이지 칸 그림: 그 스테이지의 얼굴이 되는 병종 (이름과 맞춘다)
        static readonly string[] StagePosterNames = { "Human_Clubman", "Human_Footman", "Human_Archer", "Human_Gunman", "Human_EliteShieldman" };

        static HumanData StagePoster(int stageNumber)
        {
            int i = Mathf.Clamp(stageNumber - 1, 0, StagePosterNames.Length - 1);
            return AssetDatabase.LoadAssetAtPath<HumanData>("Assets/_Project/Data/Humans/" + StagePosterNames[i] + ".asset");
        }

        // 지도 위 스테이지 깃발 하나: 금빛 후광(고른 것), 그림자, 상태 색 테두리, 둥근 패 안 병종 그림, 번호 메달, 이름표, 다음 스테이지 화살표
        static LobbyUI.StageNodeView StageMarker(Transform map, int index, Vector2 uv)
        {
            var view = new LobbyUI.StageNodeView();
            var root = SB.UIObject(map, "StageNode" + (index + 1));
            SB.Anchor(root, uv, uv, Mid, Vector2.zero, new Vector2(150f, 150f));
            view.group = root.gameObject.AddComponent<CanvasGroup>();

            // 고른 깃발: 후광(첫 자식, LobbyUI가 숨 쉬게 한다) + 이름표 금테. 길이 노란 흙이라 후광만으로는 안 보였다
            var selected = SB.UIObject(root, "Selected");
            SB.Stretch(selected);
            Disc(selected, "Glow", new Color(1f, 0.95f, 0.7f, 0.9f), new Vector2(102f, 102f), Vector2.zero);
            var plateFrame = SB.Panel(selected, "PlateFrame", SB.C("#FFD166"));
            SB.Anchor(plateFrame, Mid, Mid, Mid, new Vector2(0f, -62f), new Vector2(158f, 50f));
            plateFrame.GetComponent<Image>().raycastTarget = false;
            view.selectedFrame = selected.gameObject;
            Disc(root, "Shadow", new Color(0f, 0f, 0f, 0.4f), new Vector2(72f, 22f), new Vector2(0f, -34f));
            Disc(root, "Edge", SB.C("#140E1C"), new Vector2(80f, 80f), Vector2.zero);   // 어두운 테: 금색 테두리가 노란 길에 묻히지 않게
            view.ring = Disc(root, "Ring", Color.white, new Vector2(72f, 72f), Vector2.zero);
            var inner = Disc(root, "Inner", SB.C("#2B2236"), new Vector2(60f, 60f), Vector2.zero);
            inner.gameObject.AddComponent<Mask>().showMaskGraphic = true;   // 병종 그림을 둥글게 자른다
            view.portrait = IconImage(inner.transform, "Portrait", 60f);
            ((RectTransform)view.portrait.transform).sizeDelta = new Vector2(92f, 108f);
            ((RectTransform)view.portrait.transform).anchoredPosition = new Vector2(0f, -12f);

            Disc(root, "MedalEdge", SB.C("#FFD166"), new Vector2(32f, 32f), new Vector2(26f, -24f));
            var medal = Disc(root, "Medal", SB.C("#1A1222"), new Vector2(27f, 27f), new Vector2(26f, -24f));
            view.numberText = SB.Text(medal.transform, "Number", (index + 1).ToString(), 17, Color.white, TextAlignmentOptions.Center);
            SB.Stretch(view.numberText.rectTransform);

            var plate = SB.Panel(root, "Plate", new Color(0.08f, 0.06f, 0.11f, 1f));
            SB.Anchor(plate, Mid, Mid, Mid, new Vector2(0f, -62f), new Vector2(150f, 42f));
            plate.GetComponent<Image>().raycastTarget = false;
            view.nameText = SB.Text(plate, "Name", "", 16, Color.white, TextAlignmentOptions.Center);
            SB.Anchor(view.nameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(144f, 22f));
            view.nameText.enableAutoSizing = true;
            view.nameText.fontSizeMin = 12f;
            view.nameText.fontSizeMax = 16f;
            view.stateText = SB.Text(plate, "State", "", 13, Color.white, TextAlignmentOptions.Center);
            SB.Anchor(view.stateText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(144f, 18f));

            // 다음에 할 스테이지 위 화살표 (어두운 그림자 + 금색 삼각형을 아래로. LobbyUI가 위아래로 튀게 한다)
            var next = SB.UIObject(root, "Next");
            SB.Anchor(next, Mid, Mid, Mid, new Vector2(0f, LobbyUI.NextMarkerY), new Vector2(40f, 40f));
            DownArrow(next, "Shadow", SB.C("#140E1C"), new Vector2(32f, 40f), new Vector2(0f, -1f));
            DownArrow(next, "Arrow", SB.C("#FFD166"), new Vector2(24f, 30f), new Vector2(0f, 2f));
            view.nextMarker = next;

            // 누르는 곳: 패 + 이름표 전체를 덮는 보이지 않는 판
            var hit = SB.UIObject(root, "Hit");
            SB.Anchor(hit, Mid, Mid, Mid, new Vector2(0f, -14f), new Vector2(150f, 140f));
            var hitImage = hit.gameObject.AddComponent<Image>();
            hitImage.color = new Color(1f, 1f, 1f, 0f);
            view.button = hit.gameObject.AddComponent<Button>();
            view.button.targetGraphic = hitImage;
            view.button.transition = Selectable.Transition.None;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>()) text.raycastTarget = false;
            view.pips = new Image[0];
            return view;
        }

        // 아래를 가리키는 삼각형 (SB.triangle은 오른쪽을 가리켜서 -90도 돌린다: 크기의 x가 세로 길이)
        static void DownArrow(Transform parent, string name, Color color, Vector2 size, Vector2 position)
        {
            var rt = SB.UIObject(parent, name);
            SB.Anchor(rt, Mid, Mid, Mid, position, new Vector2(size.y * 0.8f, size.x));
            rt.localRotation = Quaternion.Euler(0f, 0f, -90f);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = SB.triangle;
            image.color = color;
            image.raycastTarget = false;
        }

        static Image Disc(Transform parent, string name, Color color, Vector2 size, Vector2 position)
        {
            var rt = SB.UIObject(parent, name);
            SB.Anchor(rt, Mid, Mid, Mid, position, size);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = SB.circle;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
        // 역침공 안내 (기획서 v2.3, 나중 기능): 버튼을 누르면 어떤 모드인지 설명만 보여 준다
        static GameObject BuildInvasionPopup(Transform canvas)
        {
            var dim = SB.Panel(canvas, "InvasionPopup", new Color(0f, 0f, 0f, 0.82f));   // Linear 색 공간: 0.6은 뒤 로비가 거의 그대로 밝았다
            SB.Stretch(dim);
            var box = SB.Panel(dim, "Box", new Color(0.1f, 0.07f, 0.12f, 1f));
            SB.Anchor(box, Mid, Mid, Mid, Vector2.zero, new Vector2(620f, 360f));
            var title = SB.Text(box, "Title", "역침공  <size=60%><color=#B8AFC4>준비 중</color></size>", 34, SB.C("#FF9E8C"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(560f, 48f));
            var body = Paragraph(box, "Body", 20);
            body.text = "마왕성을 지켜 낸 뒤에는 거꾸로 쳐들어간다.\n\n"
                + "- 마왕 간부와 소환 유닛이 군대를 이뤄 인간 마을을 공격한다\n"
                + "- 마을마다 인간 방어 탑과 성벽이 있고, 무너뜨리면 장비와 마석을 얻는다\n"
                + "- 첫 버전은 직접 조작 없이 군대의 능력치로 계산하는 자동 전투\n\n"
                + "<color=#B8AFC4>지금은 준비 중인 확장 기능입니다.</color>";
            SB.Anchor(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(560f, 200f));
            var close = SB.Button(box, "Close", "닫기", 24, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(160f, 52f));
            dim.gameObject.SetActive(false);
            return dim.gameObject;
        }

        static Image IconImage(Transform parent, string name, float size)
        {
            var rt = SB.UIObject(parent, name);
            SB.Anchor(rt, Mid, Mid, Mid, Vector2.zero, new Vector2(size, size));
            var image = rt.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI Paragraph(Transform parent, string name, float size)
        {
            var t = SB.Text(parent, name, "", size, SB.C("#E8E0F0"), TextAlignmentOptions.TopLeft);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;   // Jua에 "…"가 없다
            t.lineSpacing = -6f;
            t.enableAutoSizing = true;   // 12/14: 시너지·간부 줄이 늘어 넘치면 글자를 줄인다
            t.fontSizeMin = 13f;
            t.fontSizeMax = size;
            return t;
        }

        // ---------- 덱 편성 화면 ----------

        internal static DeckPanel BuildDeckPanel(Transform canvas)
        {
            var dim = SB.Panel(canvas, "DeckPanel", new Color(0f, 0f, 0f, 0.86f));   // 12/15 밤: Linear 색 공간이라 0.72는 뒤가 밝게 보였다
            SB.Stretch(dim);
            var panel = dim.gameObject.AddComponent<DeckPanel>();
            var box = SB.Panel(dim, "Box", new Color(0.08f, 0.06f, 0.11f, 1f));
            SB.Anchor(box, Mid, Mid, Mid, Vector2.zero, new Vector2(1220f, 664f));

            panel.titleText = SB.Text(box, "Title", "방어 덱 편성", 30, SB.C("#FFD166"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(panel.titleText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(26f, -14f), new Vector2(520f, 46f));
            var hint = SB.Text(box, "Hint", "카드를 눌러 고르거나 뺀다. 덱에 없는 타워는 이번 스테이지에서 지을 수 없다", 17, SB.C("#A89CB8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(hint.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(330f, -16f), new Vector2(640f, 44f));
            panel.closeButton = SB.Button(box, "CloseButton", "닫기", 22, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)panel.closeButton.transform, TopRight, TopRight, TopRight, new Vector2(-20f, -16f), new Vector2(110f, 42f));

            // 왼쪽: 카드 (4열)
            var grid = SB.UIObject(box, "Grid");
            SB.Anchor(grid, TopLeft, TopLeft, TopLeft, new Vector2(24f, -74f), new Vector2(744f, 424f));
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(177f, 206f);
            layout.spacing = new Vector2(12f, 12f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 4;
            panel.grid = grid;
            panel.cardTemplate = BuildCardTemplate(grid);

            // 오른쪽: 스테이지 정보 / 타워 설명
            var info = SB.Panel(box, "StageInfo", SB.C("#211830"));
            SB.Anchor(info, TopLeft, TopLeft, TopLeft, new Vector2(788f, -74f), new Vector2(408f, 176f));
            panel.stageInfoText = Paragraph(info, "Text", 18);
            Inset(panel.stageInfoText.rectTransform, 14f, 10f);
            var detail = SB.Panel(box, "Detail", SB.C("#1B1426"));
            SB.Anchor(detail, TopLeft, TopLeft, TopLeft, new Vector2(788f, -262f), new Vector2(408f, 236f));
            panel.detailText = Paragraph(detail, "Text", 18);
            Inset(panel.detailText.rectTransform, 14f, 10f);

            // 아래: 고른 덱 칸, 개수, 추천 덱 / 출전
            var deckTitle = SB.Text(box, "DeckTitle", "고른 덱", 20, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(deckTitle.rectTransform, BottomLeft, BottomLeft, BottomLeft, new Vector2(26f, 132f), new Vector2(100f, 30f));
            panel.countText = SB.Text(box, "Count", "0 / 4", 20, Color.white, TextAlignmentOptions.MidlineLeft);
            SB.Anchor(panel.countText.rectTransform, BottomLeft, BottomLeft, BottomLeft, new Vector2(118f, 132f), new Vector2(680f, 30f));
            panel.countText.enableAutoSizing = true;
            panel.countText.fontSizeMin = 14f;
            panel.countText.fontSizeMax = 20f;
            panel.slotIcons = new Image[DeckRules.Size];
            panel.slotLabels = new TMP_Text[DeckRules.Size];
            for (int i = 0; i < DeckRules.Size; i++)
            {
                var slot = SB.Panel(box, "DeckSlot" + i, SB.C("#241B2E"));
                SB.Anchor(slot, BottomLeft, BottomLeft, BottomLeft, new Vector2(24f + i * 162f, 22f), new Vector2(150f, 106f));
                var icon = IconImage(slot, "Icon", 60f);
                ((RectTransform)icon.transform).anchoredPosition = new Vector2(0f, 14f);
                panel.slotIcons[i] = icon;
                var label = SB.Text(slot, "Label", "빈 칸", 17, Color.white, TextAlignmentOptions.Center);
                SB.Anchor(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(146f, 24f));
                panel.slotLabels[i] = label;
            }

            // 마왕 간부 칸 (12/14): 덱 4칸 오른쪽. 누를 때마다 열린 간부를 차례로 고른다
            var genSlot = SB.Panel(box, "GeneralSlot", SB.C("#33203A"));
            SB.Anchor(genSlot, BottomLeft, BottomLeft, BottomLeft, new Vector2(24f + DeckRules.Size * 162f, 22f), new Vector2(124f, 106f));
            panel.generalButton = genSlot.gameObject.AddComponent<Button>();
            panel.generalButton.targetGraphic = genSlot.GetComponent<Image>();
            var genIcon = IconImage(genSlot, "Icon", 52f);
            ((RectTransform)genIcon.transform).anchoredPosition = new Vector2(0f, 16f);
            genIcon.sprite = SB.circle;
            panel.generalIcon = genIcon;
            var genTitle = SB.Text(genSlot, "Title", "간부", 14, SB.C("#C9B8E8"), TextAlignmentOptions.TopLeft);
            SB.Anchor(genTitle.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(6f, -2f), new Vector2(60f, 20f));
            panel.generalLabel = SB.Text(genSlot, "Label", "간부 없음", 16, Color.white, TextAlignmentOptions.Center);
            SB.Anchor(panel.generalLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(120f, 24f));
            panel.generals = LoadGenerals();
            panel.recommendButton = SB.Button(box, "RecommendButton", "추천 덱", 24, SB.C("#4B3470"), out _, out _);
            SB.Anchor((RectTransform)panel.recommendButton.transform, BottomRight, BottomRight, BottomRight, new Vector2(-232f, 30f), new Vector2(180f, 64f));
            panel.confirmButton = SB.Button(box, "ConfirmButton", "출전!", 30, SB.C("#7A2E2E"), out TMP_Text confirmLabel, out _);
            SB.Anchor((RectTransform)panel.confirmButton.transform, BottomRight, BottomRight, BottomRight, new Vector2(-24f, 30f), new Vector2(196f, 64f));
            panel.confirmLabel = confirmLabel;
            var colors = panel.confirmButton.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            panel.confirmButton.colors = colors;

            dim.gameObject.SetActive(false);
            return panel;
        }

        // ---------- 봉인 해제 화면 (장비 개조, 기획서 v2.2) ----------

        internal static ModPanel BuildModPanel(Transform canvas)
        {
            var dim = SB.Panel(canvas, "ModPanel", new Color(0f, 0f, 0f, 0.86f));
            SB.Stretch(dim);
            var panel = dim.gameObject.AddComponent<ModPanel>();
            var box = SB.Panel(dim, "Box", new Color(0.08f, 0.06f, 0.11f, 1f));
            SB.Anchor(box, Mid, Mid, Mid, Vector2.zero, new Vector2(1100f, 664f));

            var title = SB.Text(box, "Title", "봉인 해제 : 장비 개조", 30, SB.C("#ADE6EA"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(title.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(26f, -14f), new Vector2(420f, 46f));
            var hint = SB.Text(box, "Hint", "전투에서 모은 장비로 타워의 Lv3 세 번째 갈래(C)를 푼다. 한 번 풀면 계속 쓴다", 17, SB.C("#A89CB8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(hint.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(330f, -16f), new Vector2(620f, 44f));
            panel.closeButton = SB.Button(box, "CloseButton", "닫기", 22, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)panel.closeButton.transform, TopRight, TopRight, TopRight, new Vector2(-20f, -16f), new Vector2(110f, 42f));
            panel.stockText = SB.Text(box, "Stock", "보유 장비", 20, SB.C("#FFD166"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(panel.stockText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(28f, -64f), new Vector2(1040f, 32f));

            var list = SB.UIObject(box, "List");
            SB.Anchor(list, TopLeft, TopLeft, TopLeft, new Vector2(24f, -104f), new Vector2(1052f, 540f));
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 5f;   // 12/15: 타워 8종 = 줄 8개가 540 안에 들어가게 (62 x 8 + 5 x 7 = 531). 70이면 마지막 줄이 상자 밖으로 나갔다
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            panel.list = list;
            panel.rowTemplate = BuildModRowTemplate(list);

            dim.gameObject.SetActive(false);
            return panel;
        }

        static ModRow BuildModRowTemplate(Transform list)
        {
            var frame = SB.Panel(list, "RowTemplate", SB.C("#2B2236"));
            frame.sizeDelta = new Vector2(1052f, 62f);
            var row = frame.gameObject.AddComponent<ModRow>();
            row.frame = frame.GetComponent<Image>();

            var iconBack = SB.Panel(frame, "IconBack", new Color(0f, 0f, 0f, 0.25f));
            SB.Anchor(iconBack, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(54f, 54f));
            iconBack.GetComponent<Image>().raycastTarget = false;
            row.icon = IconImage(iconBack, "Icon", 48f);

            row.titleText = SB.Text(frame, "Title", "타워", 19, Color.white, TextAlignmentOptions.MidlineLeft);
            SB.Anchor(row.titleText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(76f, -3f), new Vector2(760f, 24f));
            row.bodyText = SB.Text(frame, "Body", "", 14, SB.C("#E0D6C8"), TextAlignmentOptions.TopLeft);
            row.bodyText.textWrappingMode = TextWrappingModes.Normal;
            row.bodyText.overflowMode = TextOverflowModes.Truncate;   // Jua에 "…"가 없다
            row.bodyText.lineSpacing = -8f;
            SB.Anchor(row.bodyText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(76f, -27f), new Vector2(780f, 34f));

            row.button = SB.Button(frame, "UnlockButton", "봉인 해제", 19, SB.C("#2F5560"), out TMP_Text label, out _);
            SB.Anchor((RectTransform)row.button.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(168f, 50f));
            label.textWrappingMode = TextWrappingModes.Normal;
            label.lineSpacing = -14f;
            row.buttonLabel = label;
            var colors = row.button.colors;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.7f);
            row.button.colors = colors;

            frame.gameObject.SetActive(false);
            return row;
        }

        static DeckCard BuildCardTemplate(Transform grid)
        {
            var frame = SB.Panel(grid, "CardTemplate", SB.C("#2B2236"));
            var card = frame.gameObject.AddComponent<DeckCard>();
            card.frame = frame.GetComponent<Image>();
            card.button = frame.gameObject.AddComponent<Button>();
            card.button.targetGraphic = card.frame;

            var iconBack = SB.Panel(frame, "IconBack", new Color(0f, 0f, 0f, 0.25f));
            SB.Anchor(iconBack, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(112f, 112f));
            iconBack.GetComponent<Image>().raycastTarget = false;
            card.icon = IconImage(iconBack, "Icon", 100f);

            Vector2 top = new Vector2(0.5f, 1f);
            card.nameText = SB.Text(frame, "Name", "타워", 21, Color.white, TextAlignmentOptions.Center);
            SB.Anchor(card.nameText.rectTransform, top, top, top, new Vector2(0f, -126f), new Vector2(170f, 28f));
            card.costText = SB.Text(frame, "Cost", "0 골드", 17, SB.C("#FFD166"), TextAlignmentOptions.Center);
            SB.Anchor(card.costText.rectTransform, top, top, top, new Vector2(0f, -154f), new Vector2(170f, 24f));
            card.tagText = SB.Text(frame, "Tag", "공격", 15, SB.C("#C9B8E8"), TextAlignmentOptions.Center);
            SB.Anchor(card.tagText.rectTransform, top, top, top, new Vector2(0f, -178f), new Vector2(170f, 22f));

            var badge = SB.Panel(frame, "Selected", SB.C("#FFD166"));
            SB.Anchor(badge, TopRight, TopRight, TopRight, new Vector2(-6f, -6f), new Vector2(54f, 26f));
            badge.GetComponent<Image>().raycastTarget = false;
            var badgeText = SB.Text(badge, "Text", "출전", 15, SB.C("#2A1A08"), TextAlignmentOptions.Center);
            SB.Stretch(badgeText.rectTransform);
            card.selectedBadge = badge.gameObject;

            frame.gameObject.SetActive(false);
            return card;
        }

        static void Inset(RectTransform rt, float x, float y)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(x, y);
            rt.offsetMax = new Vector2(-x, -y);
        }
    }
}
