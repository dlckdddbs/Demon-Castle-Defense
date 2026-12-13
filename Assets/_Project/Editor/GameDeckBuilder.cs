using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using SB = DemonCastle.EditorTools.SkeletonBuilder;

namespace DemonCastle.EditorTools
{
    // Game 씬에 "웨이브 사이 덱 바꾸기"(기획서 v2.2 5.2)를 넣는다: 아래 막대(지금 덱 4칸 + 덱 바꾸기 버튼)와
    // 덱 편성 화면(로비와 같은 LobbyBuilder.BuildDeckPanel). 여러 번 눌러도 예전 것을 지우고 다시 만든다.
    // Game 씬을 SkeletonBuilder로 처음부터 다시 만들었다면 이것도 다시 실행한다.
    public static class GameDeckBuilder
    {
        const string GameScene = "Assets/_Project/Scenes/Game.unity";

        [MenuItem("Tools/전투 덱 바꾸기 화면 넣기")]
        public static void Build()
        {
            SB.MakeSprites();
            SB.SetupFont();
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var hud = Object.FindFirstObjectByType<HudView>(FindObjectsInactive.Include);
            if (hud == null) { Debug.LogError("[GameDeck] Game 씬에 HudView가 없다"); return; }
            Transform canvas = hud.GetComponentInParent<Canvas>(true).rootCanvas.transform;

            foreach (BattleDeckView old in canvas.GetComponentsInChildren<BattleDeckView>(true)) Object.DestroyImmediate(old.gameObject);
            foreach (DeckPanel old in canvas.GetComponentsInChildren<DeckPanel>(true)) Object.DestroyImmediate(old.gameObject);

            // 아래 막대: "침공 시작" 버튼(왼쪽 아래 20~260) 오른쪽
            var root = SB.UIObject(canvas, "BattleDeck");
            SB.Anchor(root, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(276f, 20f), new Vector2(436f, 60f));
            var view = root.gameObject.AddComponent<BattleDeckView>();
            var bar = SB.Panel(root, "Bar", new Color(0.08f, 0.06f, 0.11f, 0.88f));
            SB.Stretch(bar);
            view.bar = bar.gameObject;
            view.icons = new Image[DeckRules.Size];
            for (int i = 0; i < DeckRules.Size; i++)
            {
                var box = SB.Panel(bar, "Slot" + i, SB.C("#2B2236"));
                SB.Anchor(box, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f + i * 54f, 0f), new Vector2(50f, 50f));
                box.GetComponent<Image>().raycastTarget = false;
                var iconRt = SB.UIObject(box, "Icon");
                SB.Anchor(iconRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
                var icon = iconRt.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                view.icons[i] = icon;
            }
            view.changeButton = SB.Button(bar, "ChangeButton", "덱 바꾸기", 22, SB.C("#4B3470"), out TMP_Text label, out _);
            SB.Anchor((RectTransform)view.changeButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(206f, 50f));
            label.textWrappingMode = TextWrappingModes.Normal;
            label.lineSpacing = -16f;
            view.changeLabel = label;
            var colors = view.changeButton.colors;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.7f);
            view.changeButton.colors = colors;

            view.panel = LobbyBuilder.BuildDeckPanel(canvas);
            view.panel.transform.SetAsLastSibling();   // 다른 HUD 위에
            view.roster = LobbyBuilder.LoadRoster();

            EditorUtility.SetDirty(view);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[GameDeck] 전투 덱 바꾸기 화면 넣기 완료 (타워 " + view.roster.Length + "종)");
        }
    }
}
