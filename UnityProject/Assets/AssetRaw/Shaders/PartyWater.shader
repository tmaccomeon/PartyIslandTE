Shader "PartyIsland/Water"
{
    // 卡通海面：两层波纹贴图反向滚动；靠近岛（_IslandCenter/_IslandHalf 描述的矩形）的地方变浅并有一圈泡沫。
    Properties
    {
        _MainTex ("Waves", 2D) = "white" {}
        _Deep ("Deep Color", Color) = (0.12, 0.5, 0.84, 1)
        _Shallow ("Shallow Color", Color) = (0.39, 0.82, 0.95, 1)
        _Foam ("Foam Color", Color) = (0.95, 0.99, 1, 1)
        _Tiling ("Tiling", Float) = 0.06
        _Speed ("Speed", Float) = 0.6
        _IslandA ("Island A (cx, cz, hx, hz)", Vector) = (0, 0, 16, 12)
        _IslandB ("Island B (cx, cz, hx, hz)", Vector) = (27, 0, 3, 4)
        _IslandC ("Island C (cx, cz, hx, hz)", Vector) = (54, 0, 20, 20)
        _ShoreWidth ("Shore Width", Float) = 5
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
            fixed4 _Deep, _Shallow, _Foam;
            float _Tiling, _Speed, _ShoreWidth;
            float4 _IslandA, _IslandB, _IslandC;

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
                world.y += sin(world.x * 0.35 + _Time.y * 1.3) * 0.08 + sin(world.z * 0.27 + _Time.y * 1.1) * 0.08;
                o.world = world;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float boxDistance(float2 p, float4 box)
            {
                float2 d = abs(p - box.xy) - box.zw;
                return length(max(d, 0)) + min(max(d.x, d.y), 0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.world.xz * _Tiling;
                float t = _Time.y * _Speed * 0.05;
                fixed3 a = tex2D(_MainTex, uv + float2(t, t * 0.6)).rgb;
                fixed3 b = tex2D(_MainTex, uv * 1.7 - float2(t * 0.8, t)).rgb;
                float wave = saturate((a.r + b.r) * 0.5 + (a.g - 0.5) * 0.4);

                float dist = min(min(boxDistance(i.world.xz, _IslandA), boxDistance(i.world.xz, _IslandB)), boxDistance(i.world.xz, _IslandC));
                float shore = saturate(1 - dist / _ShoreWidth);
                fixed3 col = lerp(_Deep.rgb, _Shallow.rgb, saturate(shore * 0.9 + wave * 0.35));
                float foamLine = smoothstep(0.55, 0.9, wave) * 0.35;
                float ripple = sin(dist * 2.2 - _Time.y * 1.6) * 0.5 + 0.5;
                float shoreFoam = smoothstep(0.86, 1.0, shore) * (0.35 + 0.35 * ripple) + smoothstep(0.3, 0.7, shore) * smoothstep(0.86, 1, ripple) * 0.22;
                col = lerp(col, _Foam.rgb, saturate(foamLine + shoreFoam));
                fixed4 c = fixed4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
