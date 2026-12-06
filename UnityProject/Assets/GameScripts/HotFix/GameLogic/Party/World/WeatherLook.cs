using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 一种天气的画面和声音参数（只在画面层用，不进规则）。
    /// 晴天的数值和 PartyWorldView.BuildEnvironment 里现在写死的环境一致（天空色取自《美术方向与界面规范》主色板）。
    /// </summary>
    public struct WeatherLook
    {
        // ---- 天空（PartyWeatherSky.shader）----
        public Color SkyTop;            // 天顶颜色
        public Color SkyHorizon;        // 地平线颜色
        public Color CloudColor;        // 云的亮面颜色
        public float CloudAmount;       // 云量 0（无云）~1（阴天铺满）
        public float CloudDarkness;     // 云底变暗的程度 0~1（乌云）
        public float SunDisc;           // 太阳圆盘可见度 0~1

        // ---- 光照 ----
        public Color SunColor;          // 太阳光颜色
        public float SunIntensity;      // 太阳光强度（晴天 1.15）
        public float ShadowStrength;    // 阴影浓度（晴天 0.55；阴雨天影子变淡）
        public Color AmbientSky;        // 三色环境光：天
        public Color AmbientEquator;    // 三色环境光：水平方向
        public Color AmbientGround;     // 三色环境光：地

        // ---- 雾（线性雾）----
        public Color FogColor;
        public float FogDensity;        // 浓度 0~1：0 对应起止 45/190 米（晴天），1 对应 12/70 米；用 FogStart/FogEnd 换算

        // ---- 降水和地面 ----
        public float RainAmount;        // 雨量 0~1（乘以画质档位的最大发射率）
        public float SplashAmount;      // 地面水花 0~1
        public float Wetness;           // 地面湿润度 0~1（地面变暗、变亮滑）
        public float RainbowAlpha;      // 彩虹不透明度 0~1
        public float Wind;              // 风 0~1（雨丝倾斜、风声音量）
        public Color WaterTint;         // 海面颜色的倍数（晴天是白色 = 不变；阴雨天把海压暗压灰，不然亮蓝的海和灰天对不上）

        // ---- 声音（各循环的目标音量 0~1，再乘以设置里的音效音量）----
        public float RainLightVolume;
        public float RainHeavyVolume;
        public float BirdsVolume;
        public float WindVolume;

        public float FogStart => Mathf.Lerp(45f, 12f, FogDensity);
        public float FogEnd => Mathf.Lerp(190f, 70f, FogDensity);

        /// <summary>两组参数按 t（0~1）线性插值。</summary>
        public static WeatherLook Lerp(WeatherLook a, WeatherLook b, float t)
        {
            t = Mathf.Clamp01(t);
            WeatherLook r;
            r.SkyTop = Color.Lerp(a.SkyTop, b.SkyTop, t);
            r.SkyHorizon = Color.Lerp(a.SkyHorizon, b.SkyHorizon, t);
            r.CloudColor = Color.Lerp(a.CloudColor, b.CloudColor, t);
            r.CloudAmount = Mathf.Lerp(a.CloudAmount, b.CloudAmount, t);
            r.CloudDarkness = Mathf.Lerp(a.CloudDarkness, b.CloudDarkness, t);
            r.SunDisc = Mathf.Lerp(a.SunDisc, b.SunDisc, t);
            r.SunColor = Color.Lerp(a.SunColor, b.SunColor, t);
            r.SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t);
            r.ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t);
            r.AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t);
            r.AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t);
            r.AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t);
            r.FogColor = Color.Lerp(a.FogColor, b.FogColor, t);
            r.FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t);
            r.RainAmount = Mathf.Lerp(a.RainAmount, b.RainAmount, t);
            r.SplashAmount = Mathf.Lerp(a.SplashAmount, b.SplashAmount, t);
            r.Wetness = Mathf.Lerp(a.Wetness, b.Wetness, t);
            r.RainbowAlpha = Mathf.Lerp(a.RainbowAlpha, b.RainbowAlpha, t);
            r.Wind = Mathf.Lerp(a.Wind, b.Wind, t);
            r.WaterTint = Color.Lerp(a.WaterTint, b.WaterTint, t);
            r.RainLightVolume = Mathf.Lerp(a.RainLightVolume, b.RainLightVolume, t);
            r.RainHeavyVolume = Mathf.Lerp(a.RainHeavyVolume, b.RainHeavyVolume, t);
            r.BirdsVolume = Mathf.Lerp(a.BirdsVolume, b.BirdsVolume, t);
            r.WindVolume = Mathf.Lerp(a.WindVolume, b.WindVolume, t);
            return r;
        }
    }

    /// <summary>某一档画质下天气效果的粒子数量和开关。</summary>
    public struct WeatherQuality
    {
        public int RainMaxParticles;     // 雨丝粒子上限
        public float RainRate;           // 雨量为 1 时每秒发射多少条雨丝
        public bool Splash;              // 是否有地面水花
        public int SplashMaxParticles;
        public float SplashRate;         // 水花为 1 时每秒多少个
        public float CloudLayers;        // 天空着色器的云层数：2 = 两层，1 = 只画一层（省一次贴图采样）
        public bool Rainbow;             // 是否显示彩虹
        public bool WetGround;           // 是否改地面材质做湿润感
        public bool LightningLight;      // 闪电时是否同时把太阳光打亮（否则只提亮天空）
        public float RainBoxRadius;      // 雨跟着镜头的范围半径（米）
    }

    /// <summary>每种天气的参数表、插值、三档画质。</summary>
    public static class WeatherLooks
    {
        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        /// <summary>下标是 (int)WeatherKind。</summary>
        public static readonly WeatherLook[] Table = Build();

        static WeatherLook[] Build()
        {
            var table = new WeatherLook[PartyWeather.KindCount];

            // 晴：夏日午后，和现有场景完全一致。
            table[(int)WeatherKind.Sunny] = new WeatherLook
            {
                SkyTop = Hex(0x3E8BEF), SkyHorizon = Hex(0xBFE9FF), CloudColor = Hex(0xFFFFFF),
                CloudAmount = 0.28f, CloudDarkness = 0.08f, SunDisc = 1f,
                SunColor = new Color(1f, 0.96f, 0.86f), SunIntensity = 0.94f, ShadowStrength = 0.50f,
                AmbientSky = new Color(0.64f, 0.76f, 0.92f), AmbientEquator = new Color(0.58f, 0.62f, 0.62f), AmbientGround = new Color(0.38f, 0.43f, 0.36f),
                FogColor = new Color(0.81f, 0.93f, 1f), FogDensity = 0f,
                RainAmount = 0f, SplashAmount = 0f, Wetness = 0f, RainbowAlpha = 0f, Wind = 0.15f, WaterTint = Color.white,
                RainLightVolume = 0f, RainHeavyVolume = 0f, BirdsVolume = 0.55f, WindVolume = 0.08f,
            };

            // 多云：天空发白，光变柔，影子变淡，仍然明快不发灰。
            table[(int)WeatherKind.Cloudy] = new WeatherLook
            {
                SkyTop = Hex(0x6F9FD8), SkyHorizon = Hex(0xD3E6F2), CloudColor = Hex(0xF4F8FC),
                CloudAmount = 0.68f, CloudDarkness = 0.22f, SunDisc = 0.35f,
                SunColor = new Color(0.98f, 0.96f, 0.92f), SunIntensity = 0.9f, ShadowStrength = 0.35f,
                AmbientSky = new Color(0.76f, 0.82f, 0.92f), AmbientEquator = new Color(0.68f, 0.71f, 0.72f), AmbientGround = new Color(0.44f, 0.48f, 0.43f),
                FogColor = new Color(0.82f, 0.89f, 0.94f), FogDensity = 0.2f,
                RainAmount = 0f, SplashAmount = 0f, Wetness = 0f, RainbowAlpha = 0f, Wind = 0.35f, WaterTint = new Color(0.8f, 0.85f, 0.9f),
                RainLightVolume = 0f, RainHeavyVolume = 0f, BirdsVolume = 0.3f, WindVolume = 0.25f,
            };

            // 小雨：灰蓝的天，细雨，地面开始变湿。
            table[(int)WeatherKind.LightRain] = new WeatherLook
            {
                SkyTop = Hex(0x6E8FB5), SkyHorizon = Hex(0xBCCEDC), CloudColor = Hex(0xDDE6EE),
                CloudAmount = 0.88f, CloudDarkness = 0.4f, SunDisc = 0f,
                SunColor = new Color(0.9f, 0.93f, 0.96f), SunIntensity = 0.7f, ShadowStrength = 0.2f,
                AmbientSky = new Color(0.68f, 0.75f, 0.85f), AmbientEquator = new Color(0.62f, 0.66f, 0.69f), AmbientGround = new Color(0.4f, 0.44f, 0.42f),
                FogColor = new Color(0.74f, 0.81f, 0.87f), FogDensity = 0.45f,
                RainAmount = 0.5f, SplashAmount = 0.45f, Wetness = 0.6f, RainbowAlpha = 0f, Wind = 0.4f, WaterTint = new Color(0.62f, 0.7f, 0.79f),
                RainLightVolume = 0.7f, RainHeavyVolume = 0f, BirdsVolume = 0f, WindVolume = 0.3f,
            };

            // 雷阵雨：最暗的一档，但暗部仍带蓝紫色，不死黑；大雨，风大。
            table[(int)WeatherKind.Thunderstorm] = new WeatherLook
            {
                SkyTop = Hex(0x3F5273), SkyHorizon = Hex(0x8496AC), CloudColor = Hex(0xAEB9C8),
                CloudAmount = 1f, CloudDarkness = 0.72f, SunDisc = 0f,
                SunColor = new Color(0.78f, 0.84f, 0.95f), SunIntensity = 0.38f, ShadowStrength = 0.1f,
                AmbientSky = new Color(0.52f, 0.59f, 0.74f), AmbientEquator = new Color(0.48f, 0.52f, 0.6f), AmbientGround = new Color(0.32f, 0.35f, 0.38f),
                FogColor = new Color(0.54f, 0.61f, 0.7f), FogDensity = 0.75f,
                RainAmount = 1f, SplashAmount = 1f, Wetness = 1f, RainbowAlpha = 0f, Wind = 0.9f, WaterTint = new Color(0.4f, 0.47f, 0.6f),
                RainLightVolume = 0.25f, RainHeavyVolume = 0.85f, BirdsVolume = 0f, WindVolume = 0.6f,
            };

            // 雨后彩虹：天放晴，空气通透，地面还湿着，天边挂彩虹。
            table[(int)WeatherKind.Rainbow] = new WeatherLook
            {
                SkyTop = Hex(0x4C95EE), SkyHorizon = Hex(0xCDEBFB), CloudColor = Hex(0xFFFFFF),
                CloudAmount = 0.4f, CloudDarkness = 0.12f, SunDisc = 0.9f,
                SunColor = new Color(1f, 0.95f, 0.84f), SunIntensity = 0.90f, ShadowStrength = 0.45f,
                AmbientSky = new Color(0.65f, 0.76f, 0.90f), AmbientEquator = new Color(0.58f, 0.62f, 0.62f), AmbientGround = new Color(0.38f, 0.43f, 0.36f),
                FogColor = new Color(0.83f, 0.93f, 0.99f), FogDensity = 0.1f,
                RainAmount = 0f, SplashAmount = 0f, Wetness = 0.45f, RainbowAlpha = 0.6f, Wind = 0.2f, WaterTint = new Color(0.97f, 0.99f, 1f),
                RainLightVolume = 0f, RainHeavyVolume = 0f, BirdsVolume = 0.5f, WindVolume = 0.1f,
            };
            return table;
        }

        public static WeatherLook Of(WeatherKind kind)
        {
            int i = (int)kind;
            if (i < 0) i = 0;
            if (i >= Table.Length) i = Table.Length - 1;
            return Table[i];
        }

        /// <summary>按规则层给的（当前、下一个、千分比进度）插值。进度先做平滑（两头慢中间快），再线性混合。</summary>
        public static WeatherLook Evaluate(WeatherKind current, WeatherKind next, int blendPermil)
        {
            if (blendPermil <= 0 || current == next) return Of(current);
            if (blendPermil >= 1000) return Of(next);
            float t = blendPermil / 1000f;
            float smooth = t * t * (3f - 2f * t);
            WeatherLook a = Of(current), b = Of(next);
            WeatherLook look = WeatherLook.Lerp(a, b, smooth);

            // 两处不按直线走，免得过渡看着假：
            // 1) 雨停得比天亮得快、下得比天黑得慢——雨量和水花在过渡的中段完成变化；
            float rainT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, t));
            look.RainAmount = Mathf.Lerp(a.RainAmount, b.RainAmount, rainT);
            look.SplashAmount = Mathf.Lerp(a.SplashAmount, b.SplashAmount, rainT);
            // 2) 地面湿得快干得慢：变湿跟着雨走，变干拖到最后。
            look.Wetness = b.Wetness >= a.Wetness
                ? Mathf.Lerp(a.Wetness, b.Wetness, rainT)
                : Mathf.Lerp(a.Wetness, b.Wetness, t * t);
            return look;
        }

        public static WeatherLook Evaluate(WeatherSample sample)
        {
            return Evaluate(sample.Current, sample.Next, sample.BlendPermil);
        }

        /// <summary>
        /// 三档画质。下标和 PartySettings.Quality 一致：0 = 流畅（低），1 = 均衡（中），2 = 精致（高）。
        /// </summary>
        public static WeatherQuality Quality(int level)
        {
            WeatherQuality q;
            if (level <= 0)
            {
                q.RainMaxParticles = 420; q.RainRate = 260f;
                q.Splash = false; q.SplashMaxParticles = 0; q.SplashRate = 0f;
                q.CloudLayers = 1f; q.Rainbow = true; q.WetGround = false; q.LightningLight = false;
                q.RainBoxRadius = 9f;
            }
            else if (level == 1)
            {
                q.RainMaxParticles = 1100; q.RainRate = 700f;
                q.Splash = true; q.SplashMaxParticles = 110; q.SplashRate = 150f;
                q.CloudLayers = 2f; q.Rainbow = true; q.WetGround = true; q.LightningLight = true;
                q.RainBoxRadius = 12f;
            }
            else
            {
                q.RainMaxParticles = 2600; q.RainRate = 1600f;
                q.Splash = true; q.SplashMaxParticles = 300; q.SplashRate = 400f;
                q.CloudLayers = 2f; q.Rainbow = true; q.WetGround = true; q.LightningLight = true;
                q.RainBoxRadius = 16f;
            }
            return q;
        }
    }
}
