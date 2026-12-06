Shader "PartyIsland/PoolWater"
{
    // 半透明泳池/海滨泻湖水面：水底瓷砖与水下角色清晰可见，带动态日光焦散、深浅颜色过渡、菲涅尔高光与池边/礁石浪沫。
    Properties
    {
        _MainTex ("Caustics & Ripples", 2D) = "white" {}
        _FoamTex ("Foam Noise", 2D) = "white" {}
        _Shallow ("Shallow Color", Color) = (0.38, 0.94, 0.95, 1)
        _Deep ("Deep Color", Color) = (0.10, 0.58, 0.86, 1)
        _Foam ("Foam Color", Color) = (0.96, 0.99, 1, 1)
        _SkyColor ("Sky Color", Color) = (0.76, 0.92, 1, 1)
        _SpecColor ("Sun Specular", Color) = (1, 0.98, 0.90, 1)
        _SunDir ("Sun Dir", Vector) = (0.44, 0.72, 0.55, 0)
        _PoolBounds ("Bounds (cx, cz, hx, hz)", Vector) = (65, -12, 8, 7)
        _DeepEdgeX ("Deep Transition X", Float) = 64
        _DeepDir ("Deep Direction (+1/-1/0)", Float) = 1
        _MinAlpha ("Min Alpha (Look Down)", Float) = 0.42
        _MaxAlpha ("Max Alpha (Grazing)", Float) = 0.74
        _Tiling ("Tiling", Float) = 0.22
        _Speed ("Speed", Float) = 0.9
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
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
            fixed4 _Shallow, _Deep, _Foam, _SkyColor, _SpecColor;
            float4 _SunDir, _PoolBounds;
            float _DeepEdgeX, _DeepDir, _MinAlpha, _MaxAlpha, _Tiling, _Speed;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world.y += sin(world.x * 1.15 + _Time.y * 2.2) * 0.022 + cos(world.z * 0.95 - _Time.y * 1.8) * 0.022;
                o.world = world;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float sampleRipple(float2 uv, float t)
            {
                fixed3 a = tex2D(_MainTex, uv + float2(t, t * 0.65)).rgb;
                fixed3 b = tex2D(_MainTex, uv * 1.55 - float2(t * 0.72, -t * 0.58)).rgb;
                return (a.r + b.g) * 0.5;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.world.xz * _Tiling;
                float t = _Time.y * _Speed * 0.09;

                float rC = sampleRipple(uv, t);
                float rX = sampleRipple(uv + float2(0.04, 0), t);
                float rZ = sampleRipple(uv + float2(0, 0.04), t);
                float3 n = normalize(float3((rC - rX) * 2.4, 1.0, (rC - rZ) * 2.4));
                float3 v = normalize(_WorldSpaceCameraPos - i.world);
                float3 l = normalize(_SunDir.xyz + float3(0.001, 0.001, 0.001));
                float3 halfVec = normalize(l + v);

                // 深浅过渡：支持 X 向深浅渐变（游乐园池 +1 向东深；西岛海湾 -1 向西深；0 为均匀深浅）
                float depthT = 0.55;
                if (abs(_DeepDir) > 0.1)
                {
                    float delta = (i.world.x - _DeepEdgeX) * _DeepDir;
                    depthT = smoothstep(-2.4, 2.8, delta);
                }
                fixed3 col = lerp(_Shallow.rgb, _Deep.rgb, depthT);

                // 明亮的双层游动焦散光斑（_FoamTex 为 park_caustics，单通道 Voronoi 焦散网）
                fixed c1 = tex2D(_FoamTex, uv * 0.95 + float2(t * 1.4, -t * 0.9)).r;
                fixed c2 = tex2D(_FoamTex, uv * 1.35 - float2(t * 1.0, t * 1.2)).r;
                float caustic = saturate(pow(saturate(c1 + c2 * 0.85), 2.2) * 0.55);
                col += fixed3(0.28, 0.52, 0.54) * caustic * lerp(1.05, 0.72, depthT);

                // 天空菲涅尔 + 太阳碎光
                float fresnel = pow(1.0 - saturate(dot(n, v)), 2.6);
                col = lerp(col, _SkyColor.rgb, fresnel * 0.36);
                float spec = pow(saturate(dot(n, halfVec)), 96.0) * 0.92;
                col += _SpecColor.rgb * spec;

                // 池壁/岸边半透明浪花边
                float2 edge = _PoolBounds.zw - abs(i.world.xz - _PoolBounds.xy);
                float edgeDist = min(edge.x, edge.y);
                float foamNoise = tex2D(_MainTex, i.world.xz * 0.36 + float2(t * 1.5, -t * 0.9)).g;
                float wallFoam = (1.0 - smoothstep(0.0, 0.95, edgeDist)) * (0.40 + 0.55 * saturate(foamNoise * 1.25));
                float waveRing = (1.0 - smoothstep(0.0, 2.0, edgeDist)) * pow(sin(edgeDist * 4.8 - _Time.y * 2.8 + foamNoise * 2.2) * 0.5 + 0.5, 3.5) * 0.42;
                float foam = saturate(wallFoam + waveRing + spec * 0.35);

                col = lerp(col, _Foam.rgb, foam);
                float baseAlpha = lerp(_MinAlpha, _MaxAlpha, saturate(depthT * 0.55 + fresnel * 0.75));
                float alpha = saturate(lerp(baseAlpha, 0.92, foam));

                fixed4 c = fixed4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
