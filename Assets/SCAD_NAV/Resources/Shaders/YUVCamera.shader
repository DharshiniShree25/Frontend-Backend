// Converts the Camera2 YUV_420_888 frame (Y plane in _MainTex as R8, interleaved UV in _UVTex as RG16)
// to RGB for display on a UI RawImage. Full-range BT.601 (JFIF), which is what Android camera YUV uses.
Shader "SCADNav/YUVCamera"
{
    Properties
    {
        _MainTex ("Y plane", 2D) = "black" {}
        _UVTex ("UV plane", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _UVTex;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float y = tex2D(_MainTex, i.uv).r;
                float2 uv = tex2D(_UVTex, i.uv).rg - 0.5;
                float3 rgb = float3(
                    y + 1.402 * uv.y,
                    y - 0.344136 * uv.x - 0.714136 * uv.y,
                    y + 1.772 * uv.x);
                rgb = saturate(rgb);
                if (!IsGammaSpace()) rgb = GammaToLinearSpace(rgb);
                return fixed4(rgb, 1.0) * i.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
