// Unity built-in shader source. Copyright (c) 2016 Unity Technologies. MIT license (see license.txt)

// Simplified Diffuse shader. Differences from regular Diffuse one:
// - no Main Color
// - fully supports only 1 directional light. Other lights can affect it, but it will be per-vertex/SH.

Shader "Mobile/Diffuse" {
Properties {
    _MainTex ("Base (RGB)", 2D) = "white" {}
}
SubShader {
    Tags { "RenderType"="Opaque" }
    LOD 200

CGPROGRAM
   #pragma multi_compile _ LOD_FADE_CROSSFADE
   #pragma surface surf Lambert noforwardadd
   #pragma target 3.0
sampler2D _MainTex;

struct Input {
    float4 screenPos;
    float2 uv_MainTex;
};

void surf (Input IN, inout SurfaceOutput o) {
    #ifdef LOD_FADE_CROSSFADE
    float2 vpos = IN.screenPos.xy / IN.screenPos.w * _ScreenParams.xy;
    UnityApplyDitherCrossFade(vpos);
    #endif
    fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
    o.Albedo = c.rgb;
    o.Alpha = c.a;
}
ENDCG
}

Fallback "Mobile/VertexLit"
}
