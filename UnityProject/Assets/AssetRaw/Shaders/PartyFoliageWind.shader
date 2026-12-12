Shader "PartyIsland/FoliageWind"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo", 2D) = "white" {}
        _SwayAmp ("Sway Amplitude", Range(0, 0.35)) = 0.085
        _SwaySpeed ("Sway Speed", Range(0.2, 5.0)) = 1.65
        _SwayBaseY ("Sway Base World Y", Float) = 0.0
        _SwayTopY ("Sway Top World Y", Float) = 4.0
        _RimStrength ("Leaf Translucent Rim", Range(0, 0.6)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 200

        CGINCLUDE
        #include "UnityCG.cginc"
        float _SwayAmp, _SwaySpeed, _SwayBaseY, _SwayTopY;
        float _PartyWindStrength;

        float4 ApplyFoliageWind(float4 localPos)
        {
            float3 wp = mul(unity_ObjectToWorld, localPos).xyz;
            float wind = _PartyWindStrength > 0.001 ? _PartyWindStrength : 0.42;
            float span = max(0.25, _SwayTopY - _SwayBaseY);
            float hFactor = saturate((wp.y - _SwayBaseY) / span);
            hFactor = hFactor * hFactor * (1.35 - 0.35 * hFactor);
            float phase = _Time.y * _SwaySpeed + wp.x * 0.45 + wp.z * 0.37;
            float gust = sin(phase) + 0.45 * cos(phase * 1.9 + wp.x * 0.2);
            float3 worldDelta = float3(
                gust * _SwayAmp * wind * hFactor,
                0.0,
                cos(phase * 0.88 + 1.4) * _SwayAmp * 0.72 * wind * hFactor);
            wp += worldDelta;
            return mul(unity_WorldToObject, float4(wp, 1.0));
        }
        ENDCG

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            half _RimStrength;
            half4 _PartyShadowTint;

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
                v.vertex = ApplyFoliageWind(v.vertex);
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
                half3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                half3 N = normalize(i.worldNormal);
                half3 L = normalize(_WorldSpaceLightPos0.xyz);
                half3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);

                half ndl = dot(N, L);
                half wrapLit = smoothstep(-0.30h, 0.56h, ndl);
                half directTerm = wrapLit * atten;

                half3 shadowTint = dot(_PartyShadowTint.rgb, half3(1, 1, 1)) > 0.01h
                    ? _PartyShadowTint.rgb
                    : half3(0.64h, 0.69h, 0.90h);
                half3 shAmbient = ShadeSH9(half4(N, 1.0h));

                half3 directCol = _LightColor0.rgb * (0.72h * directTerm);
                half3 ambientCol = shAmbient * lerp(shadowTint * 1.18h, half3(1.0h, 1.0h, 1.0h), saturate(directTerm * 0.72h + 0.28h));
                half3 litCol = albedo * (directCol + ambientCol);

                half fresnel = pow(1.0h - saturate(dot(N, V)), 2.8h);
                litCol += albedo * (_RimStrength * fresnel * (0.45h + 0.55h * directTerm));

                fixed4 c = fixed4(litCol, 1.0h);
                UNITY_APPLY_FOG(i.fogCoord, c);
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

            struct v2fShadow
            {
                V2F_SHADOW_CASTER;
            };

            v2fShadow vertShadow(appdata_base v)
            {
                v2fShadow o;
                v.vertex = ApplyFoliageWind(v.vertex);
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
