Shader "PartyIsland/WorldStylized"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0, 1)) = 0.08
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _MacroScale ("Macro Noise Scale", Float) = 0.075
        _MacroStrength ("Macro Variation", Range(0, 0.4)) = 0.11
        _RimStrength ("Rim Strength", Range(0, 0.6)) = 0.16
        _RimColor ("Rim Color", Color) = (1, 0.97, 0.90, 1)
        _WetScale ("Wetness Multiplier", Range(0, 2)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 200

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color, _RimColor;
            half _Glossiness, _Metallic, _MacroStrength, _RimStrength, _WetScale;
            float _MacroScale;

            float _PartyWetness;
            half4 _PartyShadowTint;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 uv)
            {
                float2 i = floor(uv);
                float2 f = frac(uv);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_SHADOW_COORDS(3)
                UNITY_FOG_COORDS(4)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;

                // Subtle macro world variation breaks uniform tiling on grass/sand/path/cliff
                float n1 = valueNoise(i.worldPos.xz * _MacroScale);
                float n2 = valueNoise(i.worldPos.xz * (_MacroScale * 2.7) + float2(11.3, 7.1));
                float macro = (n1 * 0.68 + n2 * 0.32) - 0.5;
                half3 albedo = tex.rgb * (1.0h + macro * _MacroStrength);
                albedo *= lerp(half3(0.985h, 1.005h, 0.99h), half3(1.015h, 0.995h, 0.975h), saturate(n2));

                half wet = saturate(_PartyWetness * _WetScale);
                half3 N = normalize(i.worldNormal);
                half3 L = normalize(_WorldSpaceLightPos0.xyz);
                half3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                half3 H = normalize(L + V);

                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);

                half ndl = dot(N, L);
                half wrapLit = smoothstep(-0.22h, 0.58h, ndl);
                half directTerm = wrapLit * atten;

                half3 shadowTint = dot(_PartyShadowTint.rgb, half3(1, 1, 1)) > 0.01h
                    ? _PartyShadowTint.rgb
                    : half3(0.64h, 0.69h, 0.90h);
                half3 shAmbient = ShadeSH9(half4(N, 1.0h));

                half3 directCol = _LightColor0.rgb * (0.68h * directTerm);
                half3 ambientCol = shAmbient * lerp(shadowTint * 1.16h, half3(1.0h, 1.0h, 1.0h), saturate(directTerm * 0.72h + 0.28h));
                half3 litCol = albedo * (directCol + ambientCol);

                // Soft creamy rim highlight on edges
                half fresnel = pow(1.0h - saturate(dot(N, V)), 3.2h);
                litCol += _RimColor.rgb * (fresnel * _RimStrength * saturate(N.y * 0.55h + 0.45h)) * (0.35h + 0.65h * _LightColor0.rgb);

                // Crisp localized sky-mirroring rain puddles on stone/plaza (excluded from green grass) + wet sheen
                half greenness = tex.g - max(tex.r, tex.b);
                half nonGrass = 1.0h - smoothstep(0.03h, 0.11h, greenness);
                half upFace = saturate(N.y * 2.0h - 1.0h);

                float pn1 = valueNoise(i.worldPos.xz * 0.44 + float2(3.7, 9.1));
                float pn2 = valueNoise(i.worldPos.xz * 1.18 + float2(14.3, 5.7));
                half pn = pn1 * 0.70h + pn2 * 0.30h;

                half dampCollar = smoothstep(0.46h, 0.56h, pn) * upFace * nonGrass;
                half puddleMask = smoothstep(0.555h, 0.585h, pn) * upFace * nonGrass;

                // Concentric raindrop ripple rings inside puddles
                float2 cellId = floor(i.worldPos.xz * 0.65);
                float2 cellUv = frac(i.worldPos.xz * 0.65) - 0.5;
                float dropSeed = hash21(cellId);
                float dropT = frac(_Time.y * 0.95 + dropSeed);
                float2 dropCenter = (float2(hash21(cellId + 3.1), hash21(cellId + 7.4)) - 0.5) * 0.45;
                float2 dropDelta = cellUv - dropCenter;
                float dropDist = length(dropDelta);
                half ringBand = exp(-abs(dropDist - dropT * 0.44) * 28.0) * (1.0 - dropT);
                float2 gradDir = dropDelta / max(dropDist, 1e-4);
                half3 rippleN = normalize(N + half3(gradDir.x, 0.0h, gradDir.y) * (ringBand * 0.22h * puddleMask));

                // Wet darkening (wet grass deepens cleanly; stone damp rim & puddle mirror darken realistically)
                litCol *= lerp(1.0h, 0.78h - 0.18h * dampCollar - 0.34h * puddleMask, wet);

                half3 reflDir = reflect(-V, rippleN);
                half fresnelPuddle = 0.14h + 0.86h * pow(1.0h - saturate(dot(rippleN, V)), 3.0h);
                half skyFactor = saturate(reflDir.y * 1.8h + 0.15h);
                half3 stormSkyCol = lerp(half3(0.44h, 0.56h, 0.70h), half3(0.22h, 0.33h, 0.50h), skyFactor) * max(0.38h, length(_LightColor0.rgb) * 0.85h + 0.28h);

                half puddleSpec = pow(saturate(dot(rippleN, H)), 140.0h) * (1.6h + 1.6h * puddleMask) * atten;
                half stoneSheen = pow(saturate(dot(N, H)), 36.0h) * (0.38h * nonGrass + 0.16h) * upFace * atten;
                half rippleGlint = ringBand * 0.42h * puddleMask;

                litCol = lerp(litCol, lerp(litCol * 0.62h, stormSkyCol, fresnelPuddle * 0.80h), puddleMask * wet);
                litCol += (_LightColor0.rgb * (puddleSpec + stoneSheen) + half3(0.76h, 0.88h, 1.00h) * rippleGlint) * wet;

                fixed4 finalCol = fixed4(litCol, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }

        Pass
        {
            Name "FORWARD_ADD"
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ZWrite Off

            CGPROGRAM
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            half _Glossiness, _WetScale;
            float _PartyWetness;

            struct v2fAdd
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_SHADOW_COORDS(3)
                UNITY_FOG_COORDS(4)
            };

            v2fAdd vertAdd(appdata_base v)
            {
                v2fAdd o;
                UNITY_INITIALIZE_OUTPUT(v2fAdd, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 fragAdd(v2fAdd i) : SV_Target
            {
                half3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                half3 N = normalize(i.worldNormal);
                half3 L = normalize(UnityWorldSpaceLightDir(i.worldPos));
                half3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);

                half ndl = smoothstep(-0.12h, 0.82h, dot(N, L));
                half3 col = albedo * _LightColor0.rgb * (ndl * atten * 0.90h);
                half3 H = normalize(L + V);
                half wet = saturate(_PartyWetness * _WetScale);
                half spec = pow(saturate(dot(N, H)), lerp(14.0h, 64.0h, max(_Glossiness, wet * 0.88h))) * (_Glossiness * 0.25h + 0.05h + wet * 0.75h) * atten;
                col += _LightColor0.rgb * spec;

                fixed4 c = fixed4(col, 0.0h);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            CGPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2fShadow
            {
                V2F_SHADOW_CASTER;
            };

            v2fShadow vertShadow(appdata_base v)
            {
                v2fShadow o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 fragShadow(v2fShadow i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
