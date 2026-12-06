Shader "PartyIsland/Water"
{
    // 卡通写实海面：三层波浪顶点起伏、双层交叉扰动法线、菲涅尔天空反射、太阳高光闪烁、浅水焦散、以及围绕 5 座岛屿的动态双层浪沫。
    Properties
    {
        _MainTex ("Waves", 2D) = "white" {}
        _FoamTex ("Foam", 2D) = "white" {}
        _Deep ("Deep Color", Color) = (0.09, 0.44, 0.80, 1)
        _Shallow ("Shallow Color", Color) = (0.31, 0.83, 0.94, 1)
        _Foam ("Foam Color", Color) = (0.96, 0.99, 1, 1)
        _SkyColor ("Sky Color", Color) = (0.68, 0.88, 1, 1)
        _SpecColor ("Sun Specular", Color) = (1, 0.97, 0.86, 1)
        _SunDir ("Sun Dir", Vector) = (0.44, 0.72, 0.55, 0)
        _Tiling ("Tiling", Float) = 0.055
        _Speed ("Speed", Float) = 0.65
        _IslandA ("Island A (cx, cz, hx, hz)", Vector) = (0, 0, 16, 12)
        _IslandB ("Island B (cx, cz, hx, hz)", Vector) = (27, 0, 3, 4)
        _IslandC ("Island C (cx, cz, hx, hz)", Vector) = (54, 0, 20, 20)
        _IslandD ("Island D (cx, cz, hx, hz)", Vector) = (-45, 0, 21, 20)
        _IslandE ("Island E (cx, cz, hx, hz)", Vector) = (4, 45, 20, 17)
        _ShoreWidth ("Shore Width", Float) = 6.5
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

            sampler2D _MainTex;
            sampler2D _FoamTex;
            fixed4 _Deep, _Shallow, _Foam, _SkyColor, _SpecColor;
            float4 _SunDir;
            float _Tiling, _Speed, _ShoreWidth;
            float4 _IslandA, _IslandB, _IslandC, _IslandD, _IslandE;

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
                float p1 = world.x * 0.28 + world.z * 0.14 + t * 1.45;
                float p2 = world.z * 0.34 - world.x * 0.12 - t * 1.15;
                float p3 = (world.x + world.z) * 0.52 + t * 1.95;
                world.y += sin(p1) * 0.09 + sin(p2) * 0.08 + sin(p3) * 0.04;
                float dx = cos(p1) * 0.025 - cos(p2) * 0.010 + cos(p3) * 0.020;
                float dz = cos(p1) * 0.012 + cos(p2) * 0.027 + cos(p3) * 0.020;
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

            float sampleWave(float2 uv, float t)
            {
                fixed3 a = tex2D(_MainTex, uv + float2(t, t * 0.62)).rgb;
                fixed3 b = tex2D(_MainTex, uv * 1.73 - float2(t * 0.85, -t * 0.45)).rgb;
                return (a.r + b.r) * 0.5 + (a.g - b.g) * 0.28;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.world.xz * _Tiling;
                float t = _Time.y * _Speed * 0.055;
                float hC = sampleWave(uv, t);
                float hX = sampleWave(uv + float2(0.035, 0), t);
                float hZ = sampleWave(uv + float2(0, 0.035), t);

                float3 n = normalize(float3((hC - hX) * 2.2 - i.slope.x, 1.0, (hC - hZ) * 2.2 - i.slope.y));
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 l = normalize(_SunDir.xyz + float3(0.001, 0.001, 0.001));
                float3 halfVec = normalize(l + v);

                float dA = boxDistance(i.world.xz, _IslandA);
                float dB = boxDistance(i.world.xz, _IslandB);
                float dC = boxDistance(i.world.xz, _IslandC);
                float dD = boxDistance(i.world.xz, _IslandD);
                float dE = boxDistance(i.world.xz, _IslandE);
                float dist = min(min(min(dA, dB), min(dC, dD)), dE);

                float shore = saturate(1.0 - dist / max(0.5, _ShoreWidth));
                float fresnel = pow(1.0 - saturate(dot(n, v)), 3.2);

                // 基础深浅渐变 + 浅海日光焦散网纹
                fixed3 baseCol = lerp(_Deep.rgb, _Shallow.rgb, saturate(pow(shore, 0.85) * 0.92 + saturate(hC) * 0.22));
                fixed c1 = tex2D(_MainTex, i.world.xz * 0.14 + float2(t * 1.6, -t * 1.1)).r;
                fixed c2 = tex2D(_MainTex, i.world.xz * 0.19 - float2(t * 1.2, t * 1.4)).g;
                float caustics = pow(saturate(c1 * c2 * 2.3), 2.5) * smoothstep(0.18, 0.85, shore);
                baseCol += _Shallow.rgb * caustics * 0.35;

                // 天空菲涅尔反射与太阳高光闪烁
                baseCol = lerp(baseCol, _SkyColor.rgb, fresnel * 0.42);
                float specBroad = pow(saturate(dot(n, halfVec)), 52.0) * 0.42;
                float specSharp = pow(saturate(dot(n, halfVec)), 190.0) * 0.95;
                baseCol += _SpecColor.rgb * (specBroad + specSharp);

                // 近岸双层拍岸浪花 + 远海碎浪高光
                float foamNoise = tex2D(_FoamTex, i.world.xz * 0.16 + float2(t * 1.2, t * 0.7)).r;
                float ripple = sin(dist * 2.1 - _Time.y * 2.1 + foamNoise * 2.2) * 0.5 + 0.5;
                float innerSurf = smoothstep(0.82, 0.98, shore) * (0.48 + 0.42 * saturate(foamNoise * 1.25));
                float outerBand = smoothstep(0.28, 0.78, shore) * smoothstep(0.76, 0.98, ripple) * (0.28 + 0.32 * foamNoise);
                float crestFoam = smoothstep(0.76, 0.94, hC * 0.7 + foamNoise * 0.45) * 0.22;
                float totalFoam = saturate(innerSurf + outerBand + crestFoam);

                fixed3 col = lerp(baseCol, _Foam.rgb, totalFoam);
                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
