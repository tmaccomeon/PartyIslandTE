Shader "PartyIsland/LightBeam"
{
    Properties
    {
        _Color ("Beam Color", Color) = (1, 0.88, 0.50, 0.42)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 viewDir : TEXCOORD2;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = _WorldSpaceCameraPos - worldPos;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float ndotv = abs(dot(normalize(i.worldNormal), normalize(i.viewDir)));
                float edgeFade = pow(saturate(ndotv), 1.45);
                float axialFade = pow(saturate(1.0 - i.uv.y), 1.35) * smoothstep(0.0, 0.04, i.uv.y);
                float alpha = saturate(_Color.a * i.color.a * edgeFade * axialFade * 2.25);
                return fixed4(_Color.rgb * i.color.rgb, alpha);
            }
            ENDCG
        }
    }
}
