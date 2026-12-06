Shader "PartyIsland/Waterfall"
{
    // 弯曲瀑布水流材质：高速双层白色水流条纹、顶端翻涌浪冠、底端白沫冲击、边缘羽化无硬框，随水帘波浪摆动。
    Properties
    {
        _MainTex ("Flow Texture", 2D) = "white" {}
        _FoamTex ("Foam Streaks", 2D) = "white" {}
        _WaterColor ("Water Color", Color) = (0.24, 0.82, 0.98, 0.82)
        _FoamColor ("Foam Color", Color) = (0.96, 0.99, 1, 0.96)
        _Speed ("Flow Speed", Float) = 2.2
        _StreakScale ("Streak Scale", Float) = 2.6
        _EdgeSoftness ("Horizontal Softness", Float) = 0.16
        _FoamBias ("Foam Coverage", Float) = 0.25
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+1" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _FoamTex;
            fixed4 _WaterColor, _FoamColor;
            float _Speed, _StreakScale, _EdgeSoftness, _FoamBias;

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
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 p = v.vertex.xyz;
                float midWeight = sin(saturate(v.uv.y) * 3.14159265);
                float ripple = sin(v.uv.y * 12.0 + _Time.y * 7.5 + v.uv.x * 5.0) * 0.045;
                p += v.normal * (ripple * midWeight);
                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _Speed;
                float wobble = sin(uv.y * 10.0 + _Time.y * 4.2 + uv.x * 6.0) * 0.025;

                // v=1 为顶部溢流口，v=0 为底部入水潭，随 +t 向上卷动偏移实现水流向下坠落
                float2 uvA = float2(uv.x * _StreakScale + wobble, uv.y * 1.4 + t * 0.55);
                float2 uvB = float2(uv.x * (_StreakScale * 1.45) - wobble * 1.3, uv.y * 2.1 + t * 0.92);

                fixed wA = tex2D(_MainTex, uvA).r;
                fixed fA = tex2D(_FoamTex, uvA).r;
                fixed fB = tex2D(_FoamTex, uvB).g;

                float streaks = saturate((fA * 0.65 + fB * 0.65 + wA * 0.35) + _FoamBias);
                float crestFoam = smoothstep(0.78, 0.97, uv.y) * (0.55 + 0.45 * fA);
                float plungeFoam = smoothstep(0.24, 0.0, uv.y) * (0.65 + 0.35 * fB);
                float ribbon = smoothstep(0.45, 0.88, streaks);
                float foamMask = saturate(max(ribbon * 0.85, max(crestFoam, plungeFoam)));

                // 左右柔和羽化 + 顶部轻微收束
                float softX = smoothstep(0.0, _EdgeSoftness, uv.x) * smoothstep(0.0, _EdgeSoftness, 1.0 - uv.x);
                float softTop = smoothstep(1.0, 0.96, uv.y);

                fixed3 col = lerp(_WaterColor.rgb, _FoamColor.rgb, foamMask);
                col += fixed3(0.10, 0.14, 0.16) * (wA * 0.5);
                float alpha = saturate(lerp(_WaterColor.a, _FoamColor.a, foamMask)) * softX * lerp(0.88, 1.0, softTop);

                fixed4 c = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
