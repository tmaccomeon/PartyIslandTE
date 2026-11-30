Shader "PartyIsland/Rain"
{
    // 雨丝粒子用的着色器（内置渲染管线）。配合粒子系统的 Stretched Billboard（拉伸广告牌）：
    // 贴图是一条竖着的柔边条纹，粒子沿速度方向拉长后就是雨丝。地面水花（序列帧图集）也可以用它。
    // 颜色 = 贴图 × 粒子颜色 × _Color；离镜头太近的雨丝淡出，免得糊在脸上。
    // 已在 Unity 2022.3.62f1（内置管线，D3D11）编译并在打包程序里运行过；移动端和 WebGL 未试。
    //
    // 属性含义：
    //   _MainTex    条纹贴图（weather_rain_streak.png，64×256，白色 + 透明度）或水花图集（weather_splash_atlas.png）
    //   _Color      整体颜色和不透明度（雨丝建议偏蓝的白，A 0.3~0.6）
    //   _DstBlend   混合方式：10（OneMinusSrcAlpha）= 半透明，白天亮背景下看得清，默认；1（One）= 加法，暗背景下更亮
    //   _NearFade   近处淡出：x = 完全透明的距离（米），y = 完全显示的距离（米）
    // 雾：半透明模式下正常受雾影响；加法模式下雾色会被加上去一点，雨在近处、雾在远处，实际影响很小。
    Properties
    {
        _MainTex ("Streak Texture", 2D) = "white" {}
        _Color ("Color", Color) = (0.86, 0.93, 1, 0.5)
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (10 alpha, 1 additive)", Float) = 10
        _NearFade ("Near Fade (x start, y end)", Vector) = (0.6, 2.2, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha [_DstBlend]
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float4 _NearFade;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                float eyeDepth = -UnityObjectToViewPos(v.vertex.xyz).z;
                float fade = saturate((eyeDepth - _NearFade.x) / max(_NearFade.y - _NearFade.x, 0.001));
                o.color = v.color * _Color;
                o.color.a *= fade;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
