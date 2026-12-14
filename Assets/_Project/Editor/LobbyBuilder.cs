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
    // 로비 씬을 새로 짓는다 (12/13): 강 다리 배경을 어둡게 깔고, 계정·마석·상점 / 스테이지 카드(지금 덱) / 메뉴(덱 편성·장비 창고·마왕 연구)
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

        static void BuildLobby(Transform canvas, LobbyUI lobby)
        {
            // 배경: 게임 맵을 어둡게
            var bg = SB.UIObject(canvas, "Background");
            SB.Stretch(bg);
            var bgImage = bg.gameObject.AddComponent<Image>();
            bgImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
            bgImage.color = bgImage.sprite != null ? Color.white : SB.C("#1E1428");
            bgImage.raycastTarget = false;
            var shade = SB.Panel(canvas, "Shade", new Color(0.05f, 0.02f, 0.08f, 0.66f));
            SB.Stretch(shade);
            shade.GetComponent<Image>().raycastTarget = false;

            // 위: 계정 / 마석·상점
            var top = SB.Panel(canvas, "TopBar", new Color(0f, 0f, 0f, 0.35f));
            SB.Anchor(top, TopLeft, TopRight, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 104f));
            top.GetComponent<Image>().raycastTarget = false;
            lobby.userText = SB.Text(canvas, "User", "손님", 22, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineLeft);
            SB.Anchor(lobby.userText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(20f, -14f), new Vector2(460f, 34f));
            lobby.logoutButton = SB.Button(canvas, "LogoutButton", "로그아웃", 20, SB.C("#4A3A44"), out _, out _);
            SB.Anchor((RectTransform)lobby.logoutButton.transform, TopLeft, TopLeft, TopLeft, new Vector2(20f, -54f), new Vector2(130f, 40f));
            lobby.gemsText = SB.Text(canvas, "Gems", "마석 0", 26, SB.C("#D7B4FF"), TextAlignmentOptions.MidlineRight);
            SB.Anchor(lobby.gemsText.rectTransform, TopRight, TopRight, TopRight, new Vector2(-20f, -14f), new Vector2(240f, 34f));
            lobby.shopButton = SB.Button(canvas, "ShopButton", "마석 상점", 22, SB.C("#6B3FA0"), out _, out _);
            SB.Anchor((RectTransform)lobby.shopButton.transform, TopRight, TopRight, TopRight, new Vector2(-20f, -54f), new Vector2(170f, 44f));

            var title = SB.Text(canvas, "Title", "마왕성 방어전", 64, SB.C("#FFD166"), TextAlignmentOptions.Center);
            SB.Anchor(title.rectTransform, Mid, Mid, Mid, new Vector2(0f, 228f), new Vector2(900f, 84f));
            var subtitle = SB.Text(canvas, "Subtitle", "Demon Castle Defense", 24, SB.C("#C9B8E8"), TextAlignmentOptions.Center);
            SB.Anchor(subtitle.rectTransform, Mid, Mid, Mid, new Vector2(0f, 178f), new Vector2(900f, 34f));

            // 가운데: 스테이지 카드 (이름, 기록, 지금 덱, 출전 준비)
            var card = SB.Panel(canvas, "StageCard", new Color(0.11f, 0.08f, 0.15f, 0.93f));
            SB.Anchor(card, Mid, Mid, Mid, new Vector2(0f, 4f), new Vector2(580f, 262f));
            lobby.stageTitleText = SB.Text(card, "StageTitle", "스테이지 1", 32, Color.white, TextAlignmentOptions.Center);
            SB.Anchor(lobby.stageTitleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(540f, 44f));
            lobby.infoText = SB.Text(card, "Info", "", 19, SB.C("#E0D6C8"), TextAlignmentOptions.Center);
            SB.Anchor(lobby.infoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(540f, 28f));
            var deckLabel = SB.Text(card, "DeckLabel", "지금 덱", 18, SB.C("#C9B8E8"), TextAlignmentOptions.MidlineRight);
            SB.Anchor(deckLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-196f, -124f), new Vector2(90f, 30f));
            lobby.deckIcons = new Image[DeckRules.Size];
            for (int i = 0; i < DeckRules.Size; i++)
            {
                var box = SB.Panel(card, "DeckSlot" + i, SB.C("#2B2236"));
                SB.Anchor(box, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-108f + i * 72f, -96f), new Vector2(62f, 62f));
                lobby.deckIcons[i] = IconImage(box, "Icon", 52f);
            }
            lobby.startButton = SB.Button(card, "StartButton", "출전 준비", 30, SB.C("#7A2E2E"), out _, out _);
            SB.Anchor((RectTransform)lobby.startButton.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(280f, 64f));

            // 스테이지 고르기 (12/14): 카드 양옆 화살표. 앞 스테이지를 지켜 내야 다음이 열린다
            lobby.prevStageButton = SB.Button(card, "PrevStage", "<", 40, SB.C("#3A2E4A"), out _, out _);
            SB.Anchor((RectTransform)lobby.prevStageButton.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(56f, 96f));
            lobby.nextStageButton = SB.Button(card, "NextStage", ">", 40, SB.C("#3A2E4A"), out _, out _);
            SB.Anchor((RectTransform)lobby.nextStageButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(56f, 96f));
            lobby.infoText.enableAutoSizing = true;
            lobby.infoText.fontSizeMin = 13f;
            lobby.infoText.fontSizeMax = 19f;

            // 아래: 메뉴
            lobby.deckButton = MenuButton(canvas, "DeckButton", "덱 편성", "", SB.C("#4B3470"), -348f);
            lobby.warehouseButton = MenuButton(canvas, "WarehouseButton", "봉인 해제", "보유 장비", SB.C("#2F5560"), -116f);
            lobby.warehouseLabel = lobby.warehouseButton.GetComponentInChildren<TMP_Text>();
            lobby.researchButton = MenuButton(canvas, "ResearchButton", "마왕 연구", "장비 연구, 마왕의 계약", SB.C("#6A2E4A"), 116f);
            lobby.invasionButton = MenuButton(canvas, "InvasionButton", "역침공", "준비 중", SB.C("#3A3342"), 348f);
            lobby.invasionPopup = BuildInvasionPopup(canvas);

            lobby.versionText = SB.Text(canvas, "Version", "v", 18, SB.C("#8A7F99"), TextAlignmentOptions.BottomRight);
            SB.Anchor(lobby.versionText.rectTransform, BottomRight, BottomRight, BottomRight, new Vector2(-16f, 10f), new Vector2(200f, 28f));
        }

        // 역침공 안내 (기획서 v2.3, 나중 기능): 버튼을 누르면 어떤 모드인지 설명만 보여 준다
        static GameObject BuildInvasionPopup(Transform canvas)
        {
            var dim = SB.Panel(canvas, "InvasionPopup", new Color(0f, 0f, 0f, 0.6f));
            SB.Stretch(dim);
            var box = SB.Panel(dim, "Box", new Color(0.1f, 0.07f, 0.12f, 0.98f));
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

        static Button MenuButton(Transform parent, string name, string label, string note, Color color, float x)
        {
            string text = string.IsNullOrEmpty(note) ? label : label + "\n<size=62%><color=#B8AFC4>" + note + "</color></size>";
            var button = SB.Button(parent, name, text, 26, color, out TMP_Text labelText, out _);
            labelText.textWrappingMode = TextWrappingModes.Normal;
            labelText.lineSpacing = -18f;
            SB.Anchor((RectTransform)button.transform, Mid, Mid, Mid, new Vector2(x, -206f), new Vector2(214f, 66f));
            var colors = button.colors;
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.75f);
            button.colors = colors;
            return button;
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
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.lineSpacing = -6f;
            t.enableAutoSizing = true;   // 12/14: 시너지·간부 줄이 늘어 넘치면 글자를 줄인다
            t.fontSizeMin = 13f;
            t.fontSizeMax = size;
            return t;
        }

        // ---------- 덱 편성 화면 ----------

        internal static DeckPanel BuildDeckPanel(Transform canvas)
        {
            var dim = SB.Panel(canvas, "DeckPanel", new Color(0f, 0f, 0f, 0.72f));
            SB.Stretch(dim);
            var panel = dim.gameObject.AddComponent<DeckPanel>();
            var box = SB.Panel(dim, "Box", new Color(0.08f, 0.06f, 0.11f, 0.98f));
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

        static ModPanel BuildModPanel(Transform canvas)
        {
            var dim = SB.Panel(canvas, "ModPanel", new Color(0f, 0f, 0f, 0.72f));
            SB.Stretch(dim);
            var panel = dim.gameObject.AddComponent<ModPanel>();
            var box = SB.Panel(dim, "Box", new Color(0.08f, 0.06f, 0.11f, 0.98f));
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
            layout.spacing = 6f;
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
            frame.sizeDelta = new Vector2(1052f, 70f);
            var row = frame.gameObject.AddComponent<ModRow>();
            row.frame = frame.GetComponent<Image>();

            var iconBack = SB.Panel(frame, "IconBack", new Color(0f, 0f, 0f, 0.25f));
            SB.Anchor(iconBack, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(60f, 60f));
            iconBack.GetComponent<Image>().raycastTarget = false;
            row.icon = IconImage(iconBack, "Icon", 54f);

            row.titleText = SB.Text(frame, "Title", "타워", 20, Color.white, TextAlignmentOptions.MidlineLeft);
            SB.Anchor(row.titleText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(82f, -4f), new Vector2(760f, 26f));
            row.bodyText = SB.Text(frame, "Body", "", 15, SB.C("#E0D6C8"), TextAlignmentOptions.TopLeft);
            row.bodyText.textWrappingMode = TextWrappingModes.Normal;
            row.bodyText.overflowMode = TextOverflowModes.Ellipsis;
            row.bodyText.lineSpacing = -8f;
            SB.Anchor(row.bodyText.rectTransform, TopLeft, TopLeft, TopLeft, new Vector2(82f, -30f), new Vector2(780f, 38f));

            row.button = SB.Button(frame, "UnlockButton", "봉인 해제", 19, SB.C("#2F5560"), out TMP_Text label, out _);
            SB.Anchor((RectTransform)row.button.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(168f, 56f));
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
