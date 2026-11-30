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

        void Awake()
        {
            cam = GetComponent<Camera>();
            Fit();
        }

        void Update()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight) Fit();
        }

        void Fit()
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            cam.orthographicSize = Mathf.Max(viewSize.y * 0.5f, viewSize.x * 0.5f / aspect);
        }
    }
}
