Shader "PartyIsland/WeatherSky"
{
    // 天气与昼夜天空盒（内置渲染管线，赋给 RenderSettings.skybox）：
    // 上下渐变的天空 + 晴天全景底图混合（阴雨和黑夜自动隐去）+ 夜晚闪烁星空与明月 +
    // 两层滚动云 + 太阳圆盘/黄昏光晕 + 闪电提亮。
    Properties
    {
        _SkyTop ("Sky Top", Color) = (0.243, 0.545, 0.937, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.749, 0.914, 1, 1)
        _GroundColor ("Below Horizon", Color) = (0.56, 0.83, 0.96, 1)
        _HorizonPower ("Horizon Power", Range(0.2, 2)) = 0.6
        [NoScaleOffset] _CloudTex ("Cloud Noise (R, G)", 2D) = "black" {}
        [NoScaleOffset] _SkyTex ("Panoramic Sky", 2D) = "black" {}
        _SkyTexAmount ("Panoramic Sky Amount", Range(0, 1)) = 0.55
        _CloudColor ("Cloud Color", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud Shade", Color) = (0.33, 0.38, 0.47, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.28
        _CloudDarkness ("Cloud Darkness", Range(0, 1)) = 0.08
        _CloudSoftness ("Cloud Softness", Range(0.02, 0.5)) = 0.14
        _CloudScale ("Cloud Scale", Float) = 0.35
        _CloudOffset ("Cloud Offset (xy layer 1, zw layer 2)", Vector) = (0, 0, 0, 0)
        _SunDir ("Sun Direction", Vector) = (0.44, 0.72, 0.55, 0)
        _SunColor ("Sun Color", Color) = (1, 0.98, 0.88, 1)
        _SunSize ("Sun Size", Range(0.0002, 0.02)) = 0.0025
        _SunAmount ("Sun Amount", Range(0, 1)) = 1
        _MoonDir ("Moon Direction", Vector) = (-0.38, 0.62, 0.56, 0)
        _Daylight ("Daylight", Range(0, 1)) = 1
        _NightAmount ("Night Amount", Range(0, 1)) = 0
        _Flash ("Lightning Flash", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (0.85, 0.9, 1, 1)
        _Exposure ("Exposure", Range(0, 2)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile __ PARTY_SKY_ONE_LAYER
            #include "UnityCG.cginc"

            sampler2D _CloudTex;
            sampler2D _SkyTex;
            fixed4 _SkyTop, _SkyHorizon, _GroundColor;
            fixed4 _CloudColor, _CloudShade, _SunColor, _FlashColor;
            half _HorizonPower, _CloudAmount, _CloudDarkness, _CloudSoftness, _SkyTexAmount;
            half _SunAmount, _Daylight, _NightAmount, _Flash, _Exposure;
            float _CloudScale, _SunSize, _Rotation;
            float4 _CloudOffset, _SunDir, _MoonDir;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                float3 world : TEXCOORD1;
            };

            float3 RotateAroundY(float3 p, float degrees)
            {
                float rad = degrees * UNITY_PI / 180.0;
                float s = sin(rad);
                float c = cos(rad);
                return float3(c * p.x - s * p.z, p.y, s * p.x + c * p.z);
            }

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float starLayer(float2 uv, float density, float t)
            {
                float2 grid = floor(uv * density);
                float2 f = frac(uv * density) - 0.5;
                float r = hash12(grid);
                if (r < 0.88) return 0.0;
                float2 offset = (float2(hash12(grid + 17.3), hash12(grid + 49.1)) - 0.5) * 0.55;
                float dist = length(f - offset);
                float twinkle = 0.65 + 0.35 * sin(t * (1.8 + r * 3.5) + r * 42.0);
                float size = lerp(0.06, 0.13, (r - 0.88) / 0.12);
                return smoothstep(size, 0.0, dist) * twinkle;
            }

            v2f vert(appdata v)
            {
                v2f o;
                float3 rotated = RotateAroundY(v.vertex.xyz, _Rotation);
                o.pos = UnityObjectToClipPos(float4(rotated, 1.0));
                o.dir = v.vertex.xyz;
                o.world = rotated;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 w = normalize(i.world);
                float h = d.y;

                // 渐变天空：地平线以上过渡到天顶，以下过渡到地面底色。
                half up = pow(saturate(h) + 0.0001, _HorizonPower);
                half3 col = lerp(_SkyHorizon.rgb, _SkyTop.rgb, up);
                col = lerp(col, _GroundColor.rgb, saturate(-h * 5.0));

                // 晴天全景底图仅在白天明朗时段柔和叠底；黄昏、黎明、阴雨与夜晚彻底让位给自然天空与云层。
                float longitude = atan2(d.z, d.x) / (2.0 * UNITY_PI) + 0.5 + _Rotation / 360.0;
                float latitude = asin(saturate(h)) / UNITY_PI + 0.5;
                half3 photoSky = tex2D(_SkyTex, float2(longitude, latitude)).rgb;
                half photoFade = saturate(1.0 - max(0.0, _CloudAmount - 0.32) / 0.42) * smoothstep(0.62, 0.96, _Daylight);
                col = lerp(col, photoSky, _SkyTexAmount * photoFade * smoothstep(-0.08, 0.08, h));

                // 云密度提前算出来，供太阳、月亮和星星遮挡共用（增大水平投影偏置消除近地平线多层叠影）。
                float2 uv = d.xz / (max(h, 0.0) + 0.38) * _CloudScale;
                half n = tex2D(_CloudTex, uv + _CloudOffset.xy).r;
            #ifndef PARTY_SKY_ONE_LAYER
                float2 uv2 = float2(uv.x * 0.80 - uv.y * 0.60, uv.x * 0.60 + uv.y * 0.80) * 1.73 + _CloudOffset.zw;
                half n2 = tex2D(_CloudTex, uv2).g;
                n = n * 0.62 + n2 * 0.38;
            #endif
                half threshold = lerp(0.9, -0.25, _CloudAmount);
                half horizonFade = smoothstep(0.05, 0.28, h);
                half density = smoothstep(threshold, threshold + _CloudSoftness, n) * horizonFade * step(0.001, _CloudAmount);
                half thick = smoothstep(threshold, threshold + 0.45, n) * (0.55 + 0.45 * n);
                half3 cloud = lerp(_CloudColor.rgb, _CloudShade.rgb, saturate(thick * _CloudDarkness * 1.6));
                cloud = lerp(cloud, _SkyTop.rgb * 1.15 + half3(0.03, 0.05, 0.10), _NightAmount * 0.85);

                // 夜晚星空与明月（仅在入夜后渐显，黄昏不漏星月）
                if (_NightAmount > 0.28 && h > 0.0)
                {
                    float2 skyUv = w.xz / (h + 0.35);
                    float s1 = starLayer(skyUv, 18.0, _Time.y);
                    float s2 = starLayer(skyUv + 7.4, 34.0, _Time.y);
                    half starVis = smoothstep(0.35, 0.85, _NightAmount);
                    float starMask = starVis * smoothstep(0.03, 0.26, h) * (1.0 - density * 0.96);
                    col += (s1 * 1.0 + s2 * 0.65) * starMask * half3(0.86, 0.93, 1.0);

                    float md = dot(w, normalize(_MoonDir.xyz));
                    float moonDisc = smoothstep(0.99940, 0.99958, md);
                    float moonGlow = pow(saturate(md) + 0.0001, 320.0) * 0.45 + pow(saturate(md) + 0.0001, 48.0) * 0.14;
                    half moonVis = smoothstep(0.42, 0.82, _NightAmount);
                    half moonMask = moonVis * (1.0 - density * 0.35);
                    col += half3(0.99, 0.985, 0.95) * (moonDisc * 1.25 + moonGlow * 0.72) * moonMask;
                }

                // 太阳：圆盘 + 光晕（受白天与无云遮挡调制）。
                float sd = dot(w, normalize(_SunDir.xyz));
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, sd);
                half glow = pow(saturate(sd) + 0.0001, 48.0) * 0.45 + pow(saturate(sd) + 0.0001, 6.0) * 0.14;
                half sun = (disc + glow) * _SunAmount * _Daylight * (1.0 - density * 0.92);
                col = lerp(col, _SunColor.rgb, saturate(sun));

                col = lerp(col, cloud, density);

                // 闪电：整体向冷白闪电色靠拢，雷暴云底发光。
                col = lerp(col, _FlashColor.rgb, saturate(_Flash * (0.38 + 0.42 * density)));

                col *= _Exposure;
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
