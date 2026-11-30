using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DemonCastle.EditorTools
{
    // Lobby/Game 씬을 1280x720 PNG로 찍는다(재생하지 않고 배치만 확인하는 용도). 씬은 저장하지 않는다.
    // 메뉴: Tools > 미리보기 PNG 저장  → Library/Previews 폴더
    // 배치: -executeMethod DemonCastle.EditorTools.PreviewCapture.CaptureAll -previewOut <폴더>
    public static class PreviewCapture
    {
        const int Width = 1280, Height = 720;

        [MenuItem("Tools/미리보기 PNG 저장")]
        public static void CaptureAll()
        {
            string dir = OutputDir();
            Directory.CreateDirectory(dir);
            Capture("Assets/_Project/Scenes/Lobby.unity", false, Path.Combine(dir, "preview_lobby.png"));
            Capture("Assets/_Project/Scenes/Game.unity", true, Path.Combine(dir, "preview_game.png"));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Debug.Log("[Preview] 저장 위치: " + Path.GetFullPath(dir));
        }

        static string OutputDir()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-previewOut") return args[i + 1];
            return "Library/Previews";
        }

        static void Capture(string scenePath, bool spawnMap, string outPath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            if (spawnMap)
            {
                var stage = Object.FindFirstObjectByType<StageManager>();
                if (stage && stage.defaultStage && stage.defaultStage.mapPrefab)
                    PrefabUtility.InstantiatePrefab(stage.defaultStage.mapPrefab, stage.mapRoot);
            }

            var cam = Camera.main;
            var rt = new RenderTexture(Width, Height, 24);
            cam.targetTexture = rt;
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());

            RenderTexture.active = previous;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
        }
    }
}
