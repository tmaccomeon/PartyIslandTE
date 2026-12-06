using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 一种天气的画面和声音参数（只在画面层用，不进规则）。
    /// 晴天的数值和白天午后一致，并可通过 CombineWithTime 与昼夜周期平滑融合。
    /// </summary>
    public struct WeatherLook
    {
        // ---- 天空（PartyWeatherSky.shader）----
        public Color SkyTop;
        public Color SkyHorizon;
        public Color CloudColor;
        public float CloudAmount;
        public float CloudDarkness;
        public float SunDisc;

        // ---- 光照 ----
        public Color SunColor;
        public float SunIntensity;
        public float ShadowStrength;
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;

        // ---- 雾（线性雾）----
        public Color FogColor;
        public float FogDensity;

        // ---- 降水和地面 ----
        public float RainAmount;
        public float SplashAmount;
        public float Wetness;
        public float RainbowAlpha;
        public float Wind;
        public Color WaterTint;

        // ---- 声音 ----
        public float RainLightVolume;
        public float RainHeavyVolume;
        public float BirdsVolume;
        public float WindVolume;

        public float FogStart => Mathf.Lerp(45f, 10f, FogDensity);
        public float FogEnd => Mathf.Lerp(190f, 58f, FogDensity);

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

    public struct WeatherQuality
    {
        public int RainMaxParticles;
        public float RainRate;
        public bool Splash;
        public int SplashMaxParticles;
        public float SplashRate;
        public float CloudLayers;
        public bool Rainbow;
        public bool WetGround;
        public bool LightningLight;
        public float RainBoxRadius;
    }

    /// <summary>每种天气的参数表、昼夜合成与三档画质。</summary>
    public static class WeatherLooks
    {
        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        public static readonly WeatherLook[] Table = Build();

        static WeatherLook[] Build()
        {
            var table = new WeatherLook[PartyWeather.KindCount];

            // 晴天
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

            // 多云
            table[(int)WeatherKind.Cloudy] = new WeatherLook
            {
                SkyTop = Hex(0x6B95C9), SkyHorizon = Hex(0xC5DAE8), CloudColor = Hex(0xEDF3F9),
                CloudAmount = 0.70f, CloudDarkness = 0.28f, SunDisc = 0.35f,
                SunColor = new Color(0.95f, 0.95f, 0.92f), SunIntensity = 0.82f, ShadowStrength = 0.32f,
                AmbientSky = new Color(0.68f, 0.75f, 0.85f), AmbientEquator = new Color(0.60f, 0.64f, 0.68f), AmbientGround = new Color(0.40f, 0.44f, 0.42f),
                FogColor = new Color(0.76f, 0.84f, 0.90f), FogDensity = 0.24f,
                RainAmount = 0f, SplashAmount = 0f, Wetness = 0f, RainbowAlpha = 0f, Wind = 0.35f, WaterTint = new Color(0.76f, 0.82f, 0.88f),
                RainLightVolume = 0f, RainHeavyVolume = 0f, BirdsVolume = 0.3f, WindVolume = 0.25f,
            };

            // 小雨：真正的阴天雨景，厚云压低、远景雾气与地面湿滑水花明显。
            table[(int)WeatherKind.LightRain] = new WeatherLook
            {
                SkyTop = Hex(0x3B526E), SkyHorizon = Hex(0x7A90A6), CloudColor = Hex(0x9EAEC0),
                CloudAmount = 0.92f, CloudDarkness = 0.62f, SunDisc = 0f,
                SunColor = new Color(0.78f, 0.85f, 0.94f), SunIntensity = 0.42f, ShadowStrength = 0.14f,
                AmbientSky = new Color(0.42f, 0.49f, 0.59f), AmbientEquator = new Color(0.38f, 0.43f, 0.49f), AmbientGround = new Color(0.24f, 0.28f, 0.30f),
                FogColor = new Color(0.50f, 0.58f, 0.66f), FogDensity = 0.58f,
                RainAmount = 0.68f, SplashAmount = 0.72f, Wetness = 0.75f, RainbowAlpha = 0f, Wind = 0.55f, WaterTint = new Color(0.48f, 0.56f, 0.65f),
                RainLightVolume = 0.75f, RainHeavyVolume = 0.12f, BirdsVolume = 0f, WindVolume = 0.35f,
            };

            // 雷阵雨：深沉暴风雨云层、大雨倾盆、浓重雨雾、湿滑反光地面。
            table[(int)WeatherKind.Thunderstorm] = new WeatherLook
            {
                SkyTop = Hex(0x1B273B), SkyHorizon = Hex(0x435368), CloudColor = Hex(0x647386),
                CloudAmount = 1f, CloudDarkness = 0.88f, SunDisc = 0f,
                SunColor = new Color(0.65f, 0.74f, 0.92f), SunIntensity = 0.22f, ShadowStrength = 0.06f,
                AmbientSky = new Color(0.28f, 0.34f, 0.44f), AmbientEquator = new Color(0.24f, 0.29f, 0.36f), AmbientGround = new Color(0.16f, 0.19f, 0.23f),
                FogColor = new Color(0.31f, 0.38f, 0.46f), FogDensity = 0.85f,
                RainAmount = 1f, SplashAmount = 1f, Wetness = 1f, RainbowAlpha = 0f, Wind = 0.95f, WaterTint = new Color(0.30f, 0.37f, 0.47f),
                RainLightVolume = 0.30f, RainHeavyVolume = 0.92f, BirdsVolume = 0f, WindVolume = 0.68f,
            };

            // 雨后彩虹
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

        public static WeatherLook Evaluate(WeatherKind current, WeatherKind next, int blendPermil)
        {
            if (blendPermil <= 0 || current == next) return Of(current);
            if (blendPermil >= 1000) return Of(next);
            float t = blendPermil / 1000f;
            float smooth = t * t * (3f - 2f * t);
            WeatherLook a = Of(current), b = Of(next);
            WeatherLook look = WeatherLook.Lerp(a, b, smooth);

            float rainT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.85f, t));
            look.RainAmount = Mathf.Lerp(a.RainAmount, b.RainAmount, rainT);
            look.SplashAmount = Mathf.Lerp(a.SplashAmount, b.SplashAmount, rainT);
            look.Wetness = b.Wetness >= a.Wetness
                ? Mathf.Lerp(a.Wetness, b.Wetness, rainT)
                : Mathf.Lerp(a.Wetness, b.Wetness, t * t);
            return look;
        }

        public static WeatherLook Evaluate(WeatherSample sample) =>
            Evaluate(sample.Current, sample.Next, sample.BlendPermil);

        /// <summary>把实时天气参数与昼夜周期（白天/黄昏/夜晚/黎明）合成为最终环境光影。</summary>
        public static WeatherLook CombineWithTime(WeatherLook weather, TimeOfDayLook time)
        {
            WeatherLook dayRef = Table[(int)WeatherKind.Sunny];
            float stormWeight = Mathf.Clamp01(weather.CloudDarkness * 1.05f);
            float nightWeight = time.Night;
            float warmWeight = time.Sunset * (1f - stormWeight * 0.72f);

            // 天空色按昼夜底色与暴风雨阴暗度调制
            Color skyTop = Mul(weather.SkyTop, Ratio(time.SkyTop, dayRef.SkyTop));
            Color skyHorizon = Mul(weather.SkyHorizon, Ratio(time.SkyHorizon, dayRef.SkyHorizon));
            weather.SkyTop = Color.Lerp(skyTop, time.SkyTop * 0.55f, nightWeight * stormWeight * 0.65f);
            weather.SkyHorizon = Color.Lerp(skyHorizon, time.SkyHorizon * 0.65f, nightWeight * stormWeight * 0.65f);
            weather.CloudColor = Color.Lerp(
                Color.Lerp(weather.CloudColor, new Color(1.0f, 0.74f, 0.54f), warmWeight * 0.68f),
                weather.CloudColor * new Color(0.24f, 0.30f, 0.44f),
                nightWeight * 0.92f);
            weather.CloudDarkness = Mathf.Clamp01(weather.CloudDarkness + nightWeight * 0.38f);

            // 主光与环境光：白天完整保留天气压暗，黄昏染色，夜晚切月光暗蓝色调
            Color daySunScale = Ratio(time.LightColor, dayRef.SunColor);
            float intensityRatio = Mathf.Clamp(time.LightIntensity / Mathf.Max(0.05f, dayRef.SunIntensity), 0.18f, 1.15f);
            weather.SunColor = Mul(weather.SunColor, daySunScale);
            weather.SunIntensity *= intensityRatio;
            weather.ShadowStrength *= Mathf.Lerp(1f, time.ShadowStrength / 0.50f, nightWeight * 0.8f + warmWeight * 0.5f);

            weather.AmbientSky = Color.Lerp(Mul(weather.AmbientSky, Ratio(time.AmbientSky, dayRef.AmbientSky)), time.AmbientSky * 0.72f, nightWeight * stormWeight * 0.55f);
            weather.AmbientEquator = Color.Lerp(Mul(weather.AmbientEquator, Ratio(time.AmbientEquator, dayRef.AmbientEquator)), time.AmbientEquator * 0.72f, nightWeight * stormWeight * 0.55f);
            weather.AmbientGround = Color.Lerp(Mul(weather.AmbientGround, Ratio(time.AmbientGround, dayRef.AmbientGround)), time.AmbientGround * 0.75f, nightWeight * stormWeight * 0.55f);

            weather.FogColor = Mul(weather.FogColor, Ratio(time.FogColor, dayRef.FogColor));
            weather.WaterTint = Mul(weather.WaterTint, time.WaterTint);
            weather.RainbowAlpha *= time.Daylight;
            weather.BirdsVolume *= Mathf.Clamp01(time.Daylight * 1.15f);
            return weather;
        }

        static Color Ratio(Color target, Color reference) =>
            new Color(
                target.r / Mathf.Max(0.05f, reference.r),
                target.g / Mathf.Max(0.05f, reference.g),
                target.b / Mathf.Max(0.05f, reference.b), 1f);

        static Color Mul(Color a, Color b) =>
            new Color(Mathf.Clamp01(a.r * b.r), Mathf.Clamp01(a.g * b.g), Mathf.Clamp01(a.b * b.b), a.a);

        public static WeatherQuality Quality(int level)
        {
            WeatherQuality q;
            if (level <= 0)
            {
                q.RainMaxParticles = 700; q.RainRate = 480f;
                q.Splash = false; q.SplashMaxParticles = 0; q.SplashRate = 0f;
                q.CloudLayers = 1f; q.Rainbow = true; q.WetGround = false; q.LightningLight = false;
                q.RainBoxRadius = 11f;
            }
            else if (level == 1)
            {
                q.RainMaxParticles = 1800; q.RainRate = 1250f;
                q.Splash = true; q.SplashMaxParticles = 180; q.SplashRate = 220f;
                q.CloudLayers = 2f; q.Rainbow = true; q.WetGround = true; q.LightningLight = true;
                q.RainBoxRadius = 15f;
            }
            else
            {
                q.RainMaxParticles = 3600; q.RainRate = 2600f;
                q.Splash = true; q.SplashMaxParticles = 420; q.SplashRate = 560f;
                q.CloudLayers = 2f; q.Rainbow = true; q.WetGround = true; q.LightningLight = true;
                q.RainBoxRadius = 20f;
            }
            return q;
        }
    }
}
