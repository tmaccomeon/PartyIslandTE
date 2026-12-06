Shader "PartyIsland/AvatarFace"
{
    Properties
    {
        _MainTex("Head Skin", 2D) = "white" {}
        _FaceTex("Face Overlay", 2D) = "transparent" {}
        _Color("Skin Tint", Color) = (1,1,1,1)
        _Glossiness("Smoothness", Range(0,1)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex;
        sampler2D _FaceTex;
        fixed4 _Color;
        half _Glossiness;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 skin = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed4 face = tex2D(_FaceTex, IN.uv_MainTex);
            o.Albedo = lerp(skin.rgb, face.rgb, saturate(face.a));
            o.Alpha = 1;
            o.Smoothness = _Glossiness;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
