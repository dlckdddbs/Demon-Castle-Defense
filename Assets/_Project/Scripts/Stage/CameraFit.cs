using UnityEngine;

namespace DemonCastle
{
    // 화면 비율이 달라도 맵 전체(가로 20칸 x 세로 11.25칸)가 보이도록 카메라 크기를 맞춘다.
    [RequireComponent(typeof(Camera))]
    public class CameraFit : MonoBehaviour
    {
        public Vector2 viewSize = new Vector2(20f, 11.25f);

        Camera cam;
        int lastWidth, lastHeight;
        bool backdropDone;   // 맵은 카메라보다 늦게 생길 수 있어 생길 때까지 다시 시도

        void Awake()
        {
            cam = GetComponent<Camera>();
            Fit();
        }

        void Update()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight || !backdropDone) Fit();
        }

        void Fit()
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            cam.orthographicSize = Mathf.Max(viewSize.y * 0.5f, viewSize.x * 0.5f / aspect);
            FitBackdrop(aspect);
        }

        // 12/16 점검: 16:9가 아닌 창(21:9 양옆, 4:3 위아래)에서 맵 밖이 짙은 초록 단색 띠였다
        //   → 맵 뒤 바탕(BackgroundFill)에 같은 배경 그림을 화면을 덮을 만큼 키워 어둡게 깐다 (맵 가장자리가 이어져 보이게)
        static readonly Color BackdropTint = new Color(0.3f, 0.32f, 0.3f);   // 0.5는 맵과 비슷하게 밝아 이음매가 보였다 (12/16 사진)

        void FitBackdrop(float aspect)
        {
            StageMap map = FindFirstObjectByType<StageMap>();
            if (map == null) return;
            Transform art = map.transform.Find("BackgroundArt"), fill = map.transform.Find("BackgroundFill");
            SpriteRenderer artR = art != null ? art.GetComponent<SpriteRenderer>() : null, fillR = fill != null ? fill.GetComponent<SpriteRenderer>() : null;
            if (artR == null || fillR == null || artR.sprite == null) return;
            backdropDone = true;
            Vector2 mapSize = artR.bounds.size;
            float viewH = cam.orthographicSize * 2f, viewW = viewH * aspect;
            // 최소 1.4배: 4:3(20x15칸)·21:9(26.3x11.25칸) 창을 다 덮는다 (시험 사진은 화면 크기를 바꾸지 않고 찍어서 이것으로 확인)
            float k = Mathf.Max(1.4f, Mathf.Max(viewW / mapSize.x, viewH / mapSize.y) * 1.02f);
            fillR.sprite = artR.sprite;
            fillR.color = BackdropTint;
            fill.position = new Vector3(art.position.x, art.position.y, fill.position.z);
            fill.rotation = art.rotation;
            Vector3 parentScale = fill.parent != null ? fill.parent.lossyScale : Vector3.one;
            Vector3 artScale = art.lossyScale;
            fill.localScale = new Vector3(artScale.x * k / parentScale.x, artScale.y * k / parentScale.y, 1f);
        }
    }
}
