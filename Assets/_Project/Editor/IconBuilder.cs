using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DemonCastle.EditorTools
{
    // 아이콘이 없는 타워(임시 도형 5종)와 마왕 간부를 프리팹 그대로 찍어 아이콘으로 쓴다 (12/14).
    // 덱 편성·건설 메뉴·마왕 연구에서 색 네모 대신 탑 모양이 보이게. 진짜 그림이 오면 그 그림을 icon에 넣으면 된다.
    // 그림을 찍어야 해서 -nographics 없이 돌린다:
    //   -batchmode -executeMethod DemonCastle.EditorTools.IconBuilder.Build -quit
    public static class IconBuilder
    {
        const string Dir = "Assets/_Project/Art/Placeholder/Icons";
        const int Size = 160;

        [MenuItem("Tools/임시 타워·간부 아이콘 찍기")]
        public static void Build()
        {
            SkeletonBuilder.EnsureFolder(Dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lightGo = new GameObject("Light");
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
            var cam = new GameObject("IconCamera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);

            int made = 0;
            foreach (TowerData t in Load<TowerData>("Assets/_Project/Data/Towers"))
            {
                if (t.prefab == null) continue;
                string path = Dir + "/Icon_" + t.id + ".png";
                if (t.icon != null && AssetDatabase.GetAssetPath(t.icon) != path) continue;   // 진짜 그림 아이콘은 그대로
                t.icon = Shoot(cam, t.prefab.gameObject, path);
                EditorUtility.SetDirty(t);
                made++;
            }
            foreach (GeneralData g in Load<GeneralData>("Assets/_Project/Data/Generals"))
            {
                if (g.prefab == null) continue;
                string path = Dir + "/Icon_general_" + g.id + ".png";
                if (g.icon != null && AssetDatabase.GetAssetPath(g.icon) != path) continue;
                g.icon = Shoot(cam, g.prefab.gameObject, path);
                EditorUtility.SetDirty(g);
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Icons] 임시 아이콘 " + made + "개 찍음");
        }

        static T[] Load<T>(string dir) where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { dir })
                .Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(x => x != null).ToArray();

        static Sprite Shoot(Camera cam, GameObject prefab, string path)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.position = Vector3.zero;
            // 간부의 범위 원, 그림자는 빼고 찍는다
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
                if (child.name == "Aura" || child.name == "Shadow") child.gameObject.SetActive(false);
            var renderers = go.GetComponentsInChildren<SpriteRenderer>(false);
            Bounds b = renderers[0].bounds;
            foreach (SpriteRenderer r in renderers) b.Encapsulate(r.bounds);
            cam.transform.position = new Vector3(b.center.x, b.center.y, -10f);
            cam.orthographicSize = Mathf.Max(b.extents.x, b.extents.y) * 1.08f;

            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
