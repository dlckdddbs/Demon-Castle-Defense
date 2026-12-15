using UnityEngine;

namespace DemonCastle
{
    // 12/15 그림 이펙트 (Resources/Fx): 제미나이 연기 뭉치 3개와 언데드 묘지 불꽃에서 떼어 낸 불꽃 (Tools/cut_fx.ps1).
    //   연기는 밝은 부분이 흰색인 흑백 그림이라 SpriteRenderer 색을 곱하면 그 색의 연기가 된다 (독 안개 보라, 흙먼지 갈색, 하수인 연기 푸른색).
    //   그림이 없으면 예전 코드 그림(FxSprites)으로 대신한다.
    public static class FxArt
    {
        static Sprite[] smoke;
        static Sprite ghostFlame, ghostTongue, mageBolt;
        static Material silhouette;
        static bool loaded;

        // 연기 뭉치 (가로 1칸, 가운데 기준). i = 0~2, 그 밖이면 아무거나
        public static Sprite Smoke(int i = -1)
        {
            Load();
            if (smoke == null || smoke.Length == 0) return FxSprites.Puff;
            if (i < 0 || i >= smoke.Length) i = Random.Range(0, smoke.Length);
            return smoke[i] != null ? smoke[i] : FxSprites.Puff;
        }

        // 유령불 (여러 갈래, 가로 1칸, 아래 가운데 기준: 놓은 자리에서 위로 타오른다)
        public static Sprite GhostFlame { get { Load(); return ghostFlame != null ? ghostFlame : FxSprites.Flame; } }

        // 마법탄 (12/16 사용자 그림, Tools/cut_bolt.ps1): 공이 오른쪽, 꼬리가 왼쪽. 가로 1칸, 기준점 = 공 가운데. 공 지름 = 가로의 0.52
        public static Sprite MageBolt { get { Load(); return mageBolt != null ? mageBolt : FxSprites.Orb; } }
        public static bool HasMageBolt { get { Load(); return mageBolt != null; } }

        // 유령불 한 갈래
        public static Sprite GhostTongue { get { Load(); return ghostTongue != null ? ghostTongue : FxSprites.Flame; } }

        // 스프라이트 모양을 한 색으로 칠하는 재질 (맞을 때 하얗게 번쩍). 셰이더가 없으면 null
        public static Material Silhouette
        {
            get
            {
                if (silhouette == null)
                {
                    Shader s = Resources.Load<Shader>("Fx/SpriteSilhouette");
                    if (s != null && s.isSupported) silhouette = new Material(s) { name = "FxSilhouette" };
                }
                return silhouette;
            }
        }

        // 불꽃 그림 높이 / 가로 (가로 1칸일 때의 키)
        public static float GhostFlameAspect => GhostFlame.bounds.size.y / Mathf.Max(0.01f, GhostFlame.bounds.size.x);
        public static float GhostTongueAspect => GhostTongue.bounds.size.y / Mathf.Max(0.01f, GhostTongue.bounds.size.x);

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            smoke = new Sprite[3];
            for (int i = 0; i < smoke.Length; i++) smoke[i] = Make("Smoke" + (i + 1), new Vector2(0.5f, 0.5f));
            ghostFlame = Make("GhostFlame", new Vector2(0.5f, 0f));
            ghostTongue = Make("GhostTongue", new Vector2(0.5f, 0f));
            mageBolt = Make("MageBolt", new Vector2(0.733f, 0.5f));
        }

        static Sprite Make(string name, Vector2 pivot)
        {
            Texture2D tex = Resources.Load<Texture2D>("Fx/" + name);
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, tex.width, 0, SpriteMeshType.FullRect);
            s.name = "Fx" + name;
            return s;
        }
    }
}
