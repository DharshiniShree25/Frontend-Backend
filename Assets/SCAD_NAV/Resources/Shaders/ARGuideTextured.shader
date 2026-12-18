// Mobile-friendly lit textured shader for 3D Hopper and Eleven AR guide models.
// Bundled under Resources/Shaders so Unity always includes it in Android release builds.
Shader "SCADNav/ARGuideTextured"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 150
        Cull Back
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ALPHATEST_ON
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
            };

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed _Cutoff;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                #ifdef _ALPHATEST_ON
                clip(tex.a - _Cutoff);
                #endif
                float3 n = normalize(i.worldNormal);
                float3 lightDir = normalize(float3(0.35, 0.85, 0.40));
                float ndotl = saturate(dot(n, lightDir) * 0.5 + 0.5);
                fixed3 lit = tex.rgb * (0.55 + 0.45 * ndotl);
                return fixed4(lit, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
