Shader "Hidden/PartyIsland/PostProcess"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _BloomTex ("Bloom Texture", 2D) = "black" {}
        _BloomThreshold ("Bloom Threshold", Float) = 0.96
        _BloomKnee ("Bloom Knee", Float) = 0.24
        _BloomIntensity ("Bloom Intensity", Float) = 0.34
        _Vibrance ("Vibrance", Float) = 0.14
        _WarmLift ("Warm Lift", Color) = (1.03, 1.01, 0.98, 1)
        _ShadowGrade ("Shadow Grade", Color) = (0.96, 0.97, 1.03, 1)
        _Vignette ("Vignette", Float) = 0.14
        _PhotoWarmth ("Photo Warmth", Float) = 0.0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        sampler2D _BloomTex;
        float _BloomThreshold, _BloomKnee, _BloomIntensity;
        float _Vibrance, _Vignette, _PhotoWarmth;
        fixed4 _WarmLift, _ShadowGrade;

        struct v2f
        {
            float4 pos : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        v2f vert(appdata_img v)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            o.uv = v.texcoord.xy;
            return o;
        }
        ENDCG

        // Pass 0: Prefilter bright highlights with soft knee
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPrefilter

            fixed4 fragPrefilter(v2f i) : SV_Target
            {
                half3 c = tex2D(_MainTex, i.uv).rgb;
                half br = max(c.r, max(c.g, c.b));
                half knee = _BloomThreshold * _BloomKnee + 1e-4h;
                half soft = br - _BloomThreshold + knee;
                soft = clamp(soft, 0.0h, 2.0h * knee);
                soft = soft * soft / (4.0h * knee + 1e-4h);
                half contrib = max(soft, br - _BloomThreshold) / max(br, 1e-4h);
                return half4(c * saturate(contrib), 1.0h);
            }
            ENDCG
        }

        // Pass 1: 4-tap downsample blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDownsample

            fixed4 fragDownsample(v2f i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy;
                half3 c = tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb;
                c += tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb;
                c += tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb;
                c += tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb;
                return half4(c * 0.25h, 1.0h);
            }
            ENDCG
        }

        // Pass 2: Tent upsample blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUpsample

            fixed4 fragUpsample(v2f i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * 1.5;
                half3 c = tex2D(_MainTex, i.uv).rgb * 0.32h;
                c += tex2D(_MainTex, i.uv + float2(-d.x, 0.0)).rgb * 0.17h;
                c += tex2D(_MainTex, i.uv + float2( d.x, 0.0)).rgb * 0.17h;
                c += tex2D(_MainTex, i.uv + float2(0.0, -d.y)).rgb * 0.17h;
                c += tex2D(_MainTex, i.uv + float2(0.0,  d.y)).rgb * 0.17h;
                return half4(c, 1.0h);
            }
            ENDCG
        }

        // Pass 3: Creamy-Pastel Composite, ACES Soft Highlight Rolloff & Vignette
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite

            fixed4 fragComposite(v2f i) : SV_Target
            {
                half3 baseCol = tex2D(_MainTex, i.uv).rgb;
                half3 bloomCol = tex2D(_BloomTex, i.uv).rgb;
                half3 col = baseCol + bloomCol * _BloomIntensity;

                // Soft Vibrance: gently lift muted pastel hues without clipping saturated tones
                half luma = dot(col, half3(0.2126h, 0.7152h, 0.0722h));
                half maxc = max(col.r, max(col.g, col.b));
                half minc = min(col.r, min(col.g, col.b));
                half sat = maxc - minc;
                col = lerp(luma.xxx, col, 1.0h + _Vibrance * (1.0h - saturate(sat * 1.45h)));

                // Creamy highlight & gentle cool shadow grade
                col *= lerp(_ShadowGrade.rgb, _WarmLift.rgb, smoothstep(0.14h, 0.86h, saturate(luma)));

                // Gentle ACES filmic rolloff ONLY in bright highlights (preserves sweet bright midtones)
                half3 aces = (col * (2.51h * col + 0.03h)) / (col * (2.43h * col + 0.59h) + 0.14h);
                col = lerp(col, saturate(aces * 1.08h), smoothstep(0.66h, 1.38h, luma) * 0.42h);

                // Optional Polaroid golden photo warmth
                if (_PhotoWarmth > 0.001h)
                {
                    half3 warmTone = col * half3(1.05h, 1.02h, 0.96h) + half3(0.025h, 0.016h, 0.005h);
                    col = lerp(col, warmTone, saturate(_PhotoWarmth));
                }

                // Subtle soft-edge vignette
                float2 centered = (i.uv - 0.5) * float2(1.12, 1.0);
                float dist2 = dot(centered, centered);
                half vig = 1.0h - saturate(dist2 * 1.65) * _Vignette;
                col *= vig;

                return half4(saturate(col), 1.0h);
            }
            ENDCG
        }
    }
}
