using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DemonCastle.EditorTools
{
    // 전투 씬 전체를 재생성하지 않고 설정 창과 건설 메뉴만 갱신한다.
    public static class BattleControlsBuilder
    {
        [MenuItem("Tools/전투 설정 창 적용 (기존 씬 유지)")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game.unity", OpenSceneMode.Single);
            ApplyToScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[BattleControls] 설정 창과 타워 전용 건설 메뉴 적용 완료");
        }

        internal static void ApplyToScene(Scene scene)
        {
            HudView hud = null;
            BuildMenuView menu = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (hud == null) hud = root.GetComponentInChildren<HudView>(true);
                if (menu == null) menu = root.GetComponentInChildren<BuildMenuView>(true);
            }
            if (hud == null) throw new System.InvalidOperationException("Game 씬에 HudView가 없습니다.");
            if (hud.pausePanel == null)
                hud.pausePanel = PausePanel.Create(hud.GetComponentInParent<Canvas>(true).rootCanvas.transform, hud.waveText.font);
            hud.pausePanel.gameObject.SetActive(false);
            EditorUtility.SetDirty(hud);

            if (menu == null || menu.ring == null) return;
            int count = DeckRules.Size + (GeneralData.BattleEnabled ? 1 : 0);
            BuildOption[] old = menu.options;
            var options = new BuildOption[count];
            float radius = old.Length > 0 ? ((RectTransform)old[0].transform).anchoredPosition.magnitude : 110f;
            for (int i = 0; i < count; i++)
            {
                float angle = (90f + i * 360f / count) * Mathf.Deg2Rad;
                Vector2 position = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                options[i] = i < old.Length ? old[i] : Phase1Builder.MakeOption(menu.ring, "Option" + (i + 1), position);
                ((RectTransform)options[i].transform).anchoredPosition = position;
            }
            for (int i = count; i < old.Length; i++) Object.DestroyImmediate(old[i].gameObject);
            menu.options = options;
            EditorUtility.SetDirty(menu);
        }
    }
}
