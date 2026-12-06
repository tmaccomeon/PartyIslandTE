Shader "PartyIsland/NightGlow"
{
    Properties
    {
        _Color ("Off Color", Color) = (0.7, 0.78, 0.86, 1)
        _GlowColor ("Glow Color", Color) = (1, 0.85, 0.38, 1)
        _Glow ("Glow", Range(0, 1)) = 0
        _Boost ("Boost", Range(0.5, 4)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color, _GlowColor;
            float _Glow, _Boost;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half shade = 0.65 + 0.35 * saturate(dot(normalize(i.worldNormal), normalize(float3(0.4, 0.8, 0.35))));
                half3 col = lerp(_Color.rgb * shade, _GlowColor.rgb * _Boost, saturate(_Glow));
                fixed4 c = fixed4(col, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
