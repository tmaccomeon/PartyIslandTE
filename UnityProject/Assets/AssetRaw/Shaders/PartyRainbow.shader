Shader "PartyIsland/Rainbow"
{
    // 半透明彩虹弧（内置渲染管线）。用在一块竖着的四边形上：宽是高的 2 倍，UV 铺满 0~1，
    // 圆心在底边中点（uv = 0.5, 0），弧顶碰到上边。按到圆心的距离取七色带，内外边缘和落地处柔和淡出。
    // 不写深度、不受雾影响（它本来就在很远处，雾会把它吃掉），会被前面的不透明物体挡住。
    // 已在 Unity 2022.3.62f1（内置管线，D3D11）编译并在打包程序里运行过；移动端和 WebGL 未试。
    //
    // 属性含义：
    //   _MainTex    彩虹渐变条（weather_rainbow_ramp.png，256×16；U=0 是内圈的紫，U=1 是外圈的红；Wrap 用 Clamp）
    //   _Alpha      整体不透明度 0~1（WeatherView 按天气设置，0 时脚本会直接隐藏物体）
    //   _Inner      色带内半径（0~1，1 = 四边形的高）
    //   _Outer      色带外半径（要大于 _Inner，不超过 1）
    //   _EdgeSoft   内外边缘的柔和宽度（占色带宽度的比例，0.05~0.5）
    //   _GroundFade 落地处淡出的高度（占四边形高度的比例）
    //   _Brightness 颜色亮度倍数
    Properties
    {
        [NoScaleOffset] _MainTex ("Rainbow Ramp", 2D) = "white" {}
        _Alpha ("Alpha", Range(0, 1)) = 0.75
        _Inner ("Inner Radius", Range(0, 1)) = 0.78
        _Outer ("Outer Radius", Range(0, 1)) = 0.98
        _EdgeSoft ("Edge Softness", Range(0.01, 0.5)) = 0.22
        _GroundFade ("Ground Fade Height", Range(0.01, 1)) = 0.35
        _Brightness ("Brightness", Range(0.5, 2)) = 1.1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half _Alpha, _Inner, _Outer, _EdgeSoft, _GroundFade, _Brightness;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 以底边中点为圆心：横向 -1~1，纵向 0~1。
                float2 p = float2((i.uv.x - 0.5) * 2.0, i.uv.y);
                float r = length(p);
                float t = (r - _Inner) / max(_Outer - _Inner, 0.001);
                float band = saturate(t);
                fixed4 ramp = tex2D(_MainTex, float2(band, 0.5));
                half edge = smoothstep(0.0, _EdgeSoft, t) * smoothstep(0.0, _EdgeSoft, 1.0 - t);
                half ground = smoothstep(0.0, _GroundFade, i.uv.y);
                fixed4 c;
                c.rgb = ramp.rgb * _Brightness;
                c.a = saturate(ramp.a * edge * ground * _Alpha);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
