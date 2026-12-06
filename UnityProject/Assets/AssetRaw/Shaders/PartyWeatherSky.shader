Shader "PartyIsland/WeatherSky"
{
    // 天气天空盒（内置渲染管线，赋给 RenderSettings.skybox）：
    // 上下渐变的天空 + 两层滚动的云 + 太阳圆盘和光晕 + 闪电时整体提亮。
    // 只用一张贴图、顶点/片元着色器，没有几何着色器、计算着色器和循环，手机和 WebGL 可用。
    // 已在 Unity 2022.3.62f1（内置管线，D3D11）编译并在打包程序里运行过；移动端和 WebGL 未试。
    //
    // 属性含义（除贴图外都由 WeatherView 每帧按天气设置）：
    //   _SkyTop        天顶颜色
    //   _SkyHorizon    地平线颜色
    //   _GroundColor   地平线以下的颜色（镜头压低时能看到一点；一般设成雾色偏深）
    //   _HorizonPower  渐变曲线：越小，地平线的浅色往上铺得越高（0.3~1.5）
    //   _CloudTex      可平铺的云噪声（weather_cloud_noise.png；R = 第一层，G = 第二层；Wrap 必须是 Repeat）
    //   _CloudColor    云的亮面颜色
    //   _CloudShade    云的暗部颜色（厚的地方、乌云的颜色）
    //   _CloudAmount   云量 0（无云）~1（铺满）
    //   _CloudDarkness 云暗度 0~1：云厚处向 _CloudShade 靠拢的程度
    //   _CloudSoftness 云边缘柔和度（0.05 硬边卡通云 ~ 0.4 很糊）
    //   _CloudScale    云的大小（数越大云越碎）
    //   _CloudOffset   两层云的滚动偏移：xy 第一层，zw 第二层。由脚本按风速累加（不用 _Time，风速变化时云不会跳）
    //   _SunDir        指向太阳的方向（世界空间，单位向量；= -太阳光.transform.forward）
    //   _SunColor      太阳圆盘和光晕的颜色
    //   _SunSize       太阳圆盘大小（0.0005~0.01，约等于 1 - cos(半角)）
    //   _SunAmount     太阳可见度 0~1（阴雨天为 0）
    //   _Flash         闪电提亮 0~1（闪的那一刻置 1，随后快速衰减）
    //   _FlashColor    闪电提亮的颜色
    //   _Exposure      整体亮度倍数
    //   _Rotation      绕竖直轴旋转的角度（和内置天空盒同名，现有代码会读写它）
    // 关键字 PARTY_SKY_ONE_LAYER：只画一层云（低画质，省一次贴图采样）。
    Properties
    {
        _SkyTop ("Sky Top", Color) = (0.243, 0.545, 0.937, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.749, 0.914, 1, 1)
        _GroundColor ("Below Horizon", Color) = (0.56, 0.83, 0.96, 1)
        _HorizonPower ("Horizon Power", Range(0.2, 2)) = 0.6
        [NoScaleOffset] _CloudTex ("Cloud Noise (R, G)", 2D) = "black" {}
        [NoScaleOffset] _SkyTex ("Panoramic Sky", 2D) = "black" {}
        _SkyTexAmount ("Panoramic Sky Amount", Range(0, 1)) = 0.55
        _CloudColor ("Cloud Color", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud Shade", Color) = (0.33, 0.38, 0.47, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.28
        _CloudDarkness ("Cloud Darkness", Range(0, 1)) = 0.08
        _CloudSoftness ("Cloud Softness", Range(0.02, 0.5)) = 0.14
        _CloudScale ("Cloud Scale", Float) = 0.35
        _CloudOffset ("Cloud Offset (xy layer 1, zw layer 2)", Vector) = (0, 0, 0, 0)
        _SunDir ("Sun Direction", Vector) = (0.44, 0.72, 0.55, 0)
        _SunColor ("Sun Color", Color) = (1, 0.98, 0.88, 1)
        _SunSize ("Sun Size", Range(0.0002, 0.02)) = 0.0025
        _SunAmount ("Sun Amount", Range(0, 1)) = 1
        _Flash ("Lightning Flash", Range(0, 1)) = 0
        _FlashColor ("Flash Color", Color) = (0.85, 0.9, 1, 1)
        _Exposure ("Exposure", Range(0, 2)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile __ PARTY_SKY_ONE_LAYER
            #include "UnityCG.cginc"

            sampler2D _CloudTex;
            sampler2D _SkyTex;
            fixed4 _SkyTop, _SkyHorizon, _GroundColor;
            fixed4 _CloudColor, _CloudShade, _SunColor, _FlashColor;
            half _HorizonPower, _CloudAmount, _CloudDarkness, _CloudSoftness, _SkyTexAmount;
            half _SunAmount, _Flash, _Exposure;
            float _CloudScale, _SunSize, _Rotation;
            float4 _CloudOffset, _SunDir;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;      // 没转过的方向：取云用（_Rotation 转的是云和天空图案）
                float3 world : TEXCOORD1;    // 真实的世界方向：太阳用（太阳不跟着 _Rotation 转）
            };

            float3 RotateAroundY(float3 p, float degrees)
            {
                float rad = degrees * UNITY_PI / 180.0;
                float s = sin(rad);
                float c = cos(rad);
                return float3(c * p.x - s * p.z, p.y, s * p.x + c * p.z);
            }

            v2f vert(appdata v)
            {
                v2f o;
                float3 rotated = RotateAroundY(v.vertex.xyz, _Rotation);
                o.pos = UnityObjectToClipPos(float4(rotated, 1.0));
                o.dir = v.vertex.xyz;
                o.world = rotated;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;

                // 渐变天空：地平线以上按曲线从地平线色过渡到天顶色，以下很快过渡到地面色。
                half up = pow(saturate(h) + 0.0001, _HorizonPower);
                half3 col = lerp(_SkyHorizon.rgb, _SkyTop.rgb, up);
                col = lerp(col, _GroundColor.rgb, saturate(-h * 5.0));

                // 真实全景天空做底色；天气系统仍然叠加渐变色、云和太阳，因此阴雨天可以正常压暗。
                float longitude = atan2(d.z, d.x) / (2.0 * UNITY_PI) + 0.5 + _Rotation / 360.0;
                float latitude = asin(saturate(h)) / UNITY_PI + 0.5;
                half3 photoSky = tex2D(_SkyTex, float2(longitude, latitude)).rgb;
                col = lerp(col, photoSky, _SkyTexAmount * smoothstep(-0.08, 0.08, h));

                // 云：把视线投到头顶的一个平面上取噪声，靠近地平线淡出。
                float2 uv = d.xz / (max(h, 0.0) + 0.12) * _CloudScale;
                half n = tex2D(_CloudTex, uv + _CloudOffset.xy).r;
            #ifndef PARTY_SKY_ONE_LAYER
                half n2 = tex2D(_CloudTex, uv * 1.9 + _CloudOffset.zw).g;
                n = n * 0.65 + n2 * 0.35;
            #endif
                half threshold = lerp(0.9, -0.25, _CloudAmount);   // 云量 1 时阈值低于噪声最小值，铺满不留洞
                half horizonFade = smoothstep(0.0, 0.16, h);
                half density = smoothstep(threshold, threshold + _CloudSoftness, n) * horizonFade * step(0.001, _CloudAmount);
                half thick = smoothstep(threshold, threshold + 0.45, n) * (0.55 + 0.45 * n);   // 铺满时仍按噪声有深浅
                half3 cloud = lerp(_CloudColor.rgb, _CloudShade.rgb, saturate(thick * _CloudDarkness * 1.6));

                // 太阳：圆盘 + 一圈光晕，被云挡住时变弱。
                float sd = dot(normalize(i.world), normalize(_SunDir.xyz));
                float disc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.6, sd);
                half glow = pow(saturate(sd) + 0.0001, 48.0) * 0.45 + pow(saturate(sd) + 0.0001, 6.0) * 0.12;
                half sun = (disc + glow) * _SunAmount * (1.0 - density * 0.92);
                col = lerp(col, _SunColor.rgb, saturate(sun));

                col = lerp(col, cloud, density);

                // 闪电：整体向闪光色靠拢（不是直接相加，免得一片死白），云上更亮一些。
                col = lerp(col, _FlashColor.rgb, saturate(_Flash * (0.3 + 0.3 * density)));

                col *= _Exposure;
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
