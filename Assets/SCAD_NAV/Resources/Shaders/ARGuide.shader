// Simple lit + emissive shader for 3D AR floor arrows and Hopper/Eleven guide models.
// Stored under Resources/Shaders so Unity always bundles it into Android release builds.
Shader "SCADNav/ARGuide"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        Cull Back
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
            };

            fixed4 _Color;
            fixed4 _EmissionColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 lightDir = normalize(float3(0.35, 0.85, 0.40));
                float ndotl = saturate(dot(n, lightDir) * 0.5 + 0.5);
                float rim = 1.0 - saturate(abs(n.y)) * 0.15;
                fixed3 lit = _Color.rgb * (0.48 + 0.52 * ndotl) * rim + _EmissionColor.rgb;
                return fixed4(lit, _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
