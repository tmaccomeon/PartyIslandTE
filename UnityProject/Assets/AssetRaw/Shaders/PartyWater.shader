Shader "PartyIsland/Water"
{
    // 自然写实风卡通海面：多方向海浪起伏、三八度无缝噪波微波法线、菲涅尔天空反射、
    // 太阳/月光碎金高光、海浪次表面透光、比尔-朗伯自然近岸渐变与有机浪沫、雨滴涟漪。
    Properties
    {
        _MainTex ("Waves (Fallback)", 2D) = "white" {}
        _FoamTex ("Noise (R, G)", 2D) = "white" {}
        _Deep ("Deep Water Color", Color) = (0.042, 0.145, 0.255, 1)
        _Mid ("Mid Water Color", Color) = (0.075, 0.295, 0.395, 1)
        _Shallow ("Shallow Water Color", Color) = (0.175, 0.505, 0.535, 1)
        _Foam ("Foam Color", Color) = (0.88, 0.93, 0.95, 1)
        _SkyColor ("Sky Color", Color) = (0.68, 0.88, 1, 1)
        _SpecColor ("Sun Specular", Color) = (1, 0.97, 0.86, 1)
        _SunDir ("Sun Dir", Vector) = (0.44, 0.72, 0.55, 0)
        _Tiling ("Tiling", Float) = 0.055
        _Speed ("Speed", Float) = 0.65
        _NightAmount ("Night Amount", Range(0, 1)) = 0
        _IslandA ("Island A (cx, cz, hx, hz)", Vector) = (0, 0, 16, 12)
        _IslandB ("Island B (cx, cz, hx, hz)", Vector) = (27, 0, 3, 4)
        _IslandC ("Island C (cx, cz, hx, hz)", Vector) = (54, 0, 20, 20)
        _IslandD ("Island D (cx, cz, hx, hz)", Vector) = (-45, 0, 21, 20)
        _IslandE ("Island E (cx, cz, hx, hz)", Vector) = (0, 16, 2, 4)
        _IslandF ("Island F (cx, cz, hx, hz)", Vector) = (0, -36, 25.6, 19.4)
        _IslandG ("Island G (cx, cz, hx, hz)", Vector) = (-1.25, -16, 3.0, 4.8)
        _IslandH ("Island H (cx, cz, hx, hz)", Vector) = (43.0, -37.0, 14.5, 13.5)
        _IslandI ("Island I (cx, cz, hx, hz)", Vector) = (25.5, -34.0, 4.0, 2.8)
        _IslandJ ("Island J (cx, cz, hx, hz)", Vector) = (-54.0, -50.0, 26.0, 22.0)
        _IslandK ("Island K (cx, cz, hx, hz)", Vector) = (-25.0, -40.0, 3.5, 2.5)
        _IslandL ("Island L (cx, cz, hx, hz)", Vector) = (-42.0, -24.0, 2.5, 4.5)
        _IslandM ("Island M (cx, cz, hx, hz)", Vector) = (-70.0, 62.0, 46.0, 34.0)
        _IslandN ("Island N (cx, cz, hx, hz)", Vector) = (-33.0, 24.0, 3.5, 4.5)
        _ShoreWidth ("Shore Width", Float) = 4.8
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _FoamTex;
            fixed4 _Deep, _Mid, _Shallow, _Foam, _SkyColor, _SpecColor;
            float4 _SunDir;
            float _Tiling, _Speed, _ShoreWidth, _NightAmount;
            float _PartyRainAmount;
            float4 _IslandA, _IslandB, _IslandC, _IslandD, _IslandE, _IslandF, _IslandG, _IslandH, _IslandI;
            float4 _IslandJ, _IslandK, _IslandL, _IslandM, _IslandN;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 slope : TEXCOORD2;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float t = _Time.y;
                float swellAmp = 1.0 + saturate(_PartyRainAmount) * 0.45;
                float p1 = world.x * 0.24 + world.z * 0.13 + t * 1.25;
                float p2 = world.z * 0.31 - world.x * 0.15 - t * 1.05;
                float p3 = (world.x * 0.42 - world.z * 0.37) + t * 1.65;
                world.y += (sin(p1) * 0.08 + sin(p2) * 0.07 + sin(p3) * 0.035) * swellAmp;
                float dx = (cos(p1) * 0.022 - cos(p2) * 0.011 + cos(p3) * 0.015) * swellAmp;
                float dz = (cos(p1) * 0.012 + cos(p2) * 0.024 - cos(p3) * 0.013) * swellAmp;
                o.world = world;
                o.slope = float3(dx, dz, 0);
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float boxDistance(float2 p, float4 box)
            {
                float2 d = abs(p - box.xy) - box.zw;
                return length(max(d, 0)) + min(max(d.x, d.y), 0);
            }

            float2 rotate2D(float2 p, float cs, float sn)
            {
                return float2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);
            }

            // 基于 seamless cloud noise 的三八度不规则旋转 FBM，彻底消除网格与条纹平铺重复感
            float sampleRipple(float2 wp, float t)
            {
                float2 u1 = wp * 0.032 + float2(t * 0.028, t * 0.019);
                float2 u2 = rotate2D(wp * 0.059, 0.7986, 0.6018) - float2(t * 0.034, -t * 0.026);
                float2 u3 = rotate2D(wp * 0.113, 0.5878, -0.8090) + float2(-t * 0.029, t * 0.041);
                float n1 = tex2D(_FoamTex, u1).r;
                float n2 = tex2D(_FoamTex, u2).g;
                float n3 = tex2D(_FoamTex, u3).r;
                return n1 * 0.48 + n2 * 0.34 + n3 * 0.18;
            }

            // 下雨时海面落雨点扩开的同心微涟漪（双重偏移尺度 + 亮色环形微沫/高光确保远中景也清晰可见）
            void sampleRainPitter(float2 wp, float t, out float outHeight, out float outRing)
            {
                float2 p1 = wp * 0.68;
                float2 c1 = floor(p1);
                float2 f1 = frac(p1) - 0.5;
                float h1 = frac(sin(dot(c1, float2(127.1, 311.7))) * 43758.5453);
                float age1 = frac(t * 1.95 + h1);
                float d1 = length(f1 * 2.0);
                float env1 = exp(-abs(d1 - age1 * 0.95) * 7.5) * (1.0 - age1) * saturate(1.0 - d1);
                float wave1 = sin((d1 - age1 * 0.95) * 22.0) * env1;

                float2 p2 = wp * 1.32 + float2(13.7, 29.3);
                float2 c2 = floor(p2);
                float2 f2 = frac(p2) - 0.5;
                float h2 = frac(sin(dot(c2, float2(269.5, 183.3))) * 43758.5453);
                float age2 = frac(t * 2.35 + h2);
                float d2 = length(f2 * 2.0);
                float env2 = exp(-abs(d2 - age2 * 0.95) * 8.0) * (1.0 - age2) * saturate(1.0 - d2);
                float wave2 = sin((d2 - age2 * 0.95) * 24.0) * env2;

                outHeight = wave1 * 0.65 + wave2 * 0.55;
                outRing = saturate(env1 * 0.90 + env2 * 0.80);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float eps = 0.24;
                float hC = sampleRipple(i.world.xz, t);
                float hX = sampleRipple(i.world.xz + float2(eps, 0), t);
                float hZ = sampleRipple(i.world.xz + float2(0, eps), t);

                float rain = saturate(_PartyRainAmount);
                float nx = (hC - hX) * 4.2 - i.slope.x;
                float nz = (hC - hZ) * 4.2 - i.slope.y;
                float rainRingFoam = 0.0;
                if (rain > 0.01)
                {
                    float rC, rX, rZ, ringX, ringZ;
                    sampleRainPitter(i.world.xz, _Time.y, rC, rainRingFoam);
                    sampleRainPitter(i.world.xz + float2(0.06, 0), _Time.y, rX, ringX);
                    sampleRainPitter(i.world.xz + float2(0, 0.06), _Time.y, rZ, ringZ);
                    float rp = rain * 1.35;
                    nx += (rC - rX) * rp;
                    nz += (rC - rZ) * rp;
                }

                float3 n = normalize(float3(nx, 1.0, nz));
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 l = normalize(_SunDir.xyz + float3(0.001, 0.001, 0.001));
                float3 halfVec = normalize(l + v);

                float dA = boxDistance(i.world.xz, _IslandA);
                float dB = boxDistance(i.world.xz, _IslandB);
                float dC = boxDistance(i.world.xz, _IslandC);
                float dD = boxDistance(i.world.xz, _IslandD);
                float dE = boxDistance(i.world.xz, _IslandE);
                float dF = boxDistance(i.world.xz, _IslandF);
                float dG = boxDistance(i.world.xz, _IslandG);
                float dH = boxDistance(i.world.xz, _IslandH);
                float dI = boxDistance(i.world.xz, _IslandI);
                float dJ = boxDistance(i.world.xz, _IslandJ);
                float dK = boxDistance(i.world.xz, _IslandK);
                float dL = boxDistance(i.world.xz, _IslandL);
                float dM = boxDistance(i.world.xz, _IslandM);
                float dN = boxDistance(i.world.xz, _IslandN);
                float dist = min(min(min(min(dA, dB), min(dC, dD)), dE), min(min(dF, dG), min(dH, dI)));
                dist = min(dist, min(min(dJ, dK), min(dL, min(dM, dN))));

                // 有机近岸距离扰动：让浅海礁石边界自然弯折而非生硬方框
                float organic = tex2D(_FoamTex, i.world.xz * 0.045 + float2(t * 0.008, -t * 0.006)).r;
                float organic2 = tex2D(_FoamTex, i.world.xz * 0.11 - float2(t * 0.012, t * 0.010)).g;
                float distOrg = dist + (organic * 0.65 + organic2 * 0.35 - 0.5) * 2.1;

                // 三段比尔-朗伯自然海深渐层：深海蓝 -> 近岸青蓝 -> 浅滩碧绿
                float depthPos = max(distOrg, 0.0);
                float tMid = exp(-depthPos * 0.14);
                float tShallow = exp(-depthPos * 0.52);
                fixed3 waterCol = lerp(_Deep.rgb, _Mid.rgb, tMid);
                waterCol = lerp(waterCol, _Shallow.rgb, saturate(tShallow * 0.92 + saturate(hC - 0.45) * 0.10));

                // 轻微阳光透射波峰次表面绿光与柔和浅水焦散
                float sss = pow(saturate(dot(v, -l + n * 0.35)), 3.0) * (1.0 - _NightAmount * 0.85) * (1.0 - rain * 0.65);
                waterCol += _Shallow.rgb * sss * (0.14 + 0.12 * saturate(hC));
                float caustics = pow(saturate(organic * organic2 * 2.2), 2.4) * smoothstep(2.8, 0.0, depthPos) * (1.0 - _NightAmount * 0.75) * (1.0 - rain * 0.75);
                waterCol += _Shallow.rgb * caustics * 0.16;

                // Schlick 菲涅尔天空反射：平视天光映海，俯视显海深质感
                float NdotV = saturate(dot(n, v));
                float fresnel = 0.04 + 0.96 * pow(1.0 - NdotV, 4.0);
                float reflectStrength = lerp(0.54, 0.68, rain);
                waterCol = lerp(waterCol, _SkyColor.rgb, fresnel * reflectStrength);

                // 日光/月光水面闪烁高光
                float NdotH = saturate(dot(n, halfVec));
                float specScale = 1.0 - rain * 0.72;
                float specBroad = pow(NdotH, 90.0) * 0.32 * specScale;
                float specSharp = pow(NdotH, 360.0) * 1.15 * specScale;
                waterCol += _SpecColor.rgb * (specBroad + specSharp);

                if (rain > 0.01)
                {
                    half3 ringTint = lerp(half3(0.50, 0.62, 0.76), half3(0.80, 0.89, 0.98), 1.0 - _NightAmount * 0.48);
                    waterCol += ringTint * rainRingFoam * rain * 0.56;
                }

                // 细腻贴岸碎浪（仅在岸边约 2.1 米内被噪波打散，无塑料大白边或远海规律白条）
                float shoreMask = smoothstep(2.1, 0.05, distOrg);
                float breaker = sin(distOrg * 3.1 - _Time.y * 2.0 + organic * 3.8) * 0.5 + 0.5;
                float shoreline = smoothstep(0.55, 0.0, max(distOrg, 0.0)) * (0.42 + 0.48 * organic2);
                float rippleBand = shoreMask * smoothstep(0.68, 0.96, breaker * 0.75 + organic2 * 0.42) * 0.52;
                float foamAlpha = saturate((shoreline + rippleBand) * (0.55 + 0.45 * organic));

                fixed3 col = lerp(waterCol, _Foam.rgb, foamAlpha);
                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
