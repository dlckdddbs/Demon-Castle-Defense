// 12/15 맞을 때 번쩍임: 그림의 밝은 면만 SpriteRenderer.color 쪽으로 _Amount만큼 덮는다.
// 어두운 외곽선은 그대로 둬서 실루엣이 흐려 보이지 않고 '번쩍 맞았다'로 읽힌다.
// Resources 폴더에 있어서 웹 빌드에도 들어간다 (FxArt.Silhouette).
Shader "DemonCastle/SpriteSilhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Amount ("Flash Amount", Range(0, 1)) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed _Amount;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                fixed lum = dot(t.rgb, fixed3(0.3, 0.59, 0.11));
                fixed k = _Amount * smoothstep(0.1, 0.32, lum);   // 외곽선(어두움)은 0, 면은 _Amount
                return fixed4(lerp(t.rgb, i.color.rgb, k), t.a * i.color.a);
            }
            ENDCG
        }
    }
}
