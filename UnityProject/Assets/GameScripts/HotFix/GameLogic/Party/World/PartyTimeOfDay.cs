using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public enum TimeOfDayPreset
    {
        Auto = -1,
        Day = 0,
        Sunset = 1,
        Night = 2,
        Dawn = 3
    }

    public struct TimeOfDayLook
    {
        public float Phase;
        public string Label;
        public float Daylight;
        public float Sunset;
        public float Night;
        public float LampGlow;
        public Vector3 SunDir;
        public Vector3 MoonDir;
        public Vector3 MainLightDir;
        public Color SkyTop;
        public Color SkyHorizon;
        public Color LightColor;
        public float LightIntensity;
        public float ShadowStrength;
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;
        public Color FogColor;
        public Color WaterTint;
        public Color WaterSpecColor;
    }

    /// <summary>
    /// 确定性昼夜推演与昼夜光影参数表：
    /// 正常游玩按世界帧推演（默认从明亮午后白天 0.26 起步，完整一昼夜 7200 帧 ≈ 4 分钟）；
    /// 也支持通过环境面板、T 键或 --time N 锁定为白天 / 黄昏 / 夜晚 / 黎明。
    /// </summary>
    public static class PartyTimeOfDay
    {
        public const int CycleFrames = 7200;
        public const float DefaultStartPhase = 0.26f;

        struct Stop
        {
            public float Phase;
            public float Daylight;
            public float Sunset;
            public float Night;
            public float LampGlow;
            public Color SkyTop;
            public Color SkyHorizon;
            public Color LightColor;
            public float LightIntensity;
            public float ShadowStrength;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public Color FogColor;
            public Color WaterTint;
            public Color WaterSpecColor;
        }

        static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        static readonly Stop[] Stops =
        {
            // 0.00 / 1.00 凌晨转拂晓前夕
            new Stop
            {
                Phase = 0.00f, Daylight = 0.16f, Sunset = 0.22f, Night = 0.80f, LampGlow = 0.85f,
                SkyTop = Hex(0x101E42), SkyHorizon = Hex(0x3F4670),
                LightColor = new Color(0.75f, 0.72f, 0.90f), LightIntensity = 0.42f, ShadowStrength = 0.24f,
                AmbientSky = new Color(0.22f, 0.26f, 0.42f), AmbientEquator = new Color(0.18f, 0.20f, 0.30f), AmbientGround = new Color(0.10f, 0.11f, 0.17f),
                FogColor = Hex(0x283354), WaterTint = new Color(0.40f, 0.46f, 0.62f), WaterSpecColor = new Color(0.80f, 0.84f, 0.98f)
            },
            // 0.06 黎明朝霞
            new Stop
            {
                Phase = 0.06f, Daylight = 0.56f, Sunset = 0.68f, Night = 0.18f, LampGlow = 0.30f,
                SkyTop = Hex(0x476EB5), SkyHorizon = Hex(0xF7B889),
                LightColor = new Color(1.00f, 0.78f, 0.56f), LightIntensity = 0.74f, ShadowStrength = 0.38f,
                AmbientSky = new Color(0.55f, 0.56f, 0.72f), AmbientEquator = new Color(0.56f, 0.48f, 0.46f), AmbientGround = new Color(0.28f, 0.26f, 0.24f),
                FogColor = Hex(0xDFBFA8), WaterTint = new Color(0.84f, 0.82f, 0.84f), WaterSpecColor = new Color(1.00f, 0.82f, 0.60f)
            },
            // 0.15~0.40 明亮白天（太阳与晴天预设一致）
            new Stop
            {
                Phase = 0.16f, Daylight = 1.00f, Sunset = 0.00f, Night = 0.00f, LampGlow = 0.00f,
                SkyTop = Hex(0x3E8BEF), SkyHorizon = Hex(0xBFE9FF),
                LightColor = new Color(1.00f, 0.96f, 0.86f), LightIntensity = 0.94f, ShadowStrength = 0.50f,
                AmbientSky = new Color(0.64f, 0.76f, 0.92f), AmbientEquator = new Color(0.58f, 0.62f, 0.62f), AmbientGround = new Color(0.38f, 0.43f, 0.36f),
                FogColor = new Color(0.81f, 0.93f, 1.00f), WaterTint = Color.white, WaterSpecColor = new Color(1.00f, 0.97f, 0.86f)
            },
            new Stop
            {
                Phase = 0.41f, Daylight = 1.00f, Sunset = 0.00f, Night = 0.00f, LampGlow = 0.00f,
                SkyTop = Hex(0x3E8BEF), SkyHorizon = Hex(0xBFE9FF),
                LightColor = new Color(1.00f, 0.95f, 0.84f), LightIntensity = 0.94f, ShadowStrength = 0.50f,
                AmbientSky = new Color(0.64f, 0.76f, 0.92f), AmbientEquator = new Color(0.58f, 0.62f, 0.62f), AmbientGround = new Color(0.38f, 0.43f, 0.36f),
                FogColor = new Color(0.81f, 0.93f, 1.00f), WaterTint = Color.white, WaterSpecColor = new Color(1.00f, 0.96f, 0.84f)
            },
            // 0.52 绚丽日落黄昏
            new Stop
            {
                Phase = 0.52f, Daylight = 0.46f, Sunset = 1.00f, Night = 0.08f, LampGlow = 0.38f,
                SkyTop = Hex(0x3D4E87), SkyHorizon = Hex(0xF59A5B),
                LightColor = new Color(1.00f, 0.58f, 0.30f), LightIntensity = 0.72f, ShadowStrength = 0.38f,
                AmbientSky = new Color(0.52f, 0.46f, 0.64f), AmbientEquator = new Color(0.56f, 0.40f, 0.35f), AmbientGround = new Color(0.24f, 0.20f, 0.20f),
                FogColor = Hex(0xC98D74), WaterTint = new Color(0.82f, 0.70f, 0.68f), WaterSpecColor = new Color(1.00f, 0.72f, 0.42f)
            },
            // 0.62 暮色渐沉（入夜过渡）
            new Stop
            {
                Phase = 0.62f, Daylight = 0.08f, Sunset = 0.28f, Night = 0.88f, LampGlow = 0.92f,
                SkyTop = Hex(0x0D1838), SkyHorizon = Hex(0x28345E),
                LightColor = new Color(0.62f, 0.72f, 0.96f), LightIntensity = 0.40f, ShadowStrength = 0.26f,
                AmbientSky = new Color(0.18f, 0.24f, 0.40f), AmbientEquator = new Color(0.15f, 0.18f, 0.30f), AmbientGround = new Color(0.09f, 0.11f, 0.18f),
                FogColor = Hex(0x182547), WaterTint = new Color(0.35f, 0.42f, 0.58f), WaterSpecColor = new Color(0.75f, 0.84f, 1.00f)
            },
            // 0.68~0.90 璀璨星月黑夜（路灯与灯塔亮起）
            new Stop
            {
                Phase = 0.68f, Daylight = 0.00f, Sunset = 0.00f, Night = 1.00f, LampGlow = 1.00f,
                SkyTop = Hex(0x060D22), SkyHorizon = Hex(0x122040),
                LightColor = new Color(0.58f, 0.72f, 0.96f), LightIntensity = 0.36f, ShadowStrength = 0.25f,
                AmbientSky = new Color(0.14f, 0.20f, 0.34f), AmbientEquator = new Color(0.10f, 0.14f, 0.24f), AmbientGround = new Color(0.07f, 0.09f, 0.15f),
                FogColor = Hex(0x0E1B36), WaterTint = new Color(0.30f, 0.38f, 0.52f), WaterSpecColor = new Color(0.76f, 0.86f, 1.00f)
            },
            new Stop
            {
                Phase = 0.90f, Daylight = 0.00f, Sunset = 0.00f, Night = 1.00f, LampGlow = 1.00f,
                SkyTop = Hex(0x060D22), SkyHorizon = Hex(0x122040),
                LightColor = new Color(0.58f, 0.72f, 0.96f), LightIntensity = 0.36f, ShadowStrength = 0.25f,
                AmbientSky = new Color(0.14f, 0.20f, 0.34f), AmbientEquator = new Color(0.10f, 0.14f, 0.24f), AmbientGround = new Color(0.07f, 0.09f, 0.15f),
                FogColor = Hex(0x0E1B36), WaterTint = new Color(0.30f, 0.38f, 0.52f), WaterSpecColor = new Color(0.76f, 0.86f, 1.00f)
            },
            // 1.00 闭环回 0.00
            new Stop
            {
                Phase = 1.00f, Daylight = 0.16f, Sunset = 0.22f, Night = 0.80f, LampGlow = 0.85f,
                SkyTop = Hex(0x101E42), SkyHorizon = Hex(0x3F4670),
                LightColor = new Color(0.75f, 0.72f, 0.90f), LightIntensity = 0.42f, ShadowStrength = 0.24f,
                AmbientSky = new Color(0.22f, 0.26f, 0.42f), AmbientEquator = new Color(0.18f, 0.20f, 0.30f), AmbientGround = new Color(0.10f, 0.11f, 0.17f),
                FogColor = Hex(0x283354), WaterTint = new Color(0.40f, 0.46f, 0.62f), WaterSpecColor = new Color(0.80f, 0.84f, 0.98f)
            }
        };

        public static string PresetName(int overrideValue)
        {
            switch (overrideValue)
            {
                case (int)TimeOfDayPreset.Day: return "白天";
                case (int)TimeOfDayPreset.Sunset: return "黄昏";
                case (int)TimeOfDayPreset.Night: return "夜晚";
                case (int)TimeOfDayPreset.Dawn: return "黎明";
                default: return "自动";
            }
        }

        public static float PhaseFor(int worldFrame, int timeOverride)
        {
            switch (timeOverride)
            {
                case (int)TimeOfDayPreset.Day: return 0.26f;
                case (int)TimeOfDayPreset.Sunset: return 0.52f;
                case (int)TimeOfDayPreset.Night: return 0.78f;
                case (int)TimeOfDayPreset.Dawn: return 0.06f;
            }
            float raw = (float)((worldFrame % CycleFrames + CycleFrames) % CycleFrames) / CycleFrames;
            return Mathf.Repeat(DefaultStartPhase + raw, 1f);
        }

        public static TimeOfDayLook Evaluate(int worldFrame, int timeOverride)
        {
            float phase = PhaseFor(worldFrame, timeOverride);
            Stop a = Stops[0], b = Stops[Stops.Length - 1];
            float blend = 0f;
            for (int i = 0; i < Stops.Length - 1; i++)
            {
                if (phase >= Stops[i].Phase && phase <= Stops[i + 1].Phase)
                {
                    a = Stops[i];
                    b = Stops[i + 1];
                    float span = Mathf.Max(0.0001f, b.Phase - a.Phase);
                    blend = Mathf.SmoothStep(0f, 1f, (phase - a.Phase) / span);
                    break;
                }
            }

            // 太阳轨迹：在白天 DefaultStartPhase=0.26 时接近原太阳方向 (0.44, 0.72, 0.55)
            float sunAngle = (phase - 0.02f) * Mathf.PI * 2f;
            Vector3 sunDir = new Vector3(
                Mathf.Cos(sunAngle) * 0.52f + 0.34f,
                Mathf.Sin(sunAngle) * 0.78f,
                Mathf.Cos(sunAngle * 0.5f) * 0.42f + 0.35f).normalized;

            // 月亮轨迹：夜晚稳定悬于东北方夜空，明月与北岛灯塔同框且完全避开顶部 UI
            float moonAngle = (phase - 0.55f) * Mathf.PI * 2f;
            Vector3 moonDir = new Vector3(
                0.68f + Mathf.Cos(moonAngle) * 0.08f,
                Mathf.Clamp(0.21f + Mathf.Sin(moonAngle) * 0.05f, 0.16f, 0.27f),
                0.68f).normalized;

            float night = Mathf.Lerp(a.Night, b.Night, blend);
            Vector3 dayLightDir = sunDir.y > 0.14f ? sunDir : new Vector3(sunDir.x, 0.14f, sunDir.z).normalized;
            Vector3 mainLight = Vector3.Slerp(dayLightDir, moonDir, night).normalized;

            string label = night >= 0.6f ? "夜晚" : (phase >= 0.45f && phase < 0.62f ? "黄昏" : (phase < 0.12f ? "黎明" : "白天"));

            return new TimeOfDayLook
            {
                Phase = phase,
                Label = label,
                Daylight = Mathf.Lerp(a.Daylight, b.Daylight, blend),
                Sunset = Mathf.Lerp(a.Sunset, b.Sunset, blend),
                Night = night,
                LampGlow = Mathf.Lerp(a.LampGlow, b.LampGlow, blend),
                SunDir = sunDir,
                MoonDir = moonDir,
                MainLightDir = mainLight,
                SkyTop = Color.Lerp(a.SkyTop, b.SkyTop, blend),
                SkyHorizon = Color.Lerp(a.SkyHorizon, b.SkyHorizon, blend),
                LightColor = Color.Lerp(a.LightColor, b.LightColor, blend),
                LightIntensity = Mathf.Lerp(a.LightIntensity, b.LightIntensity, blend),
                ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, blend),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, blend),
                AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, blend),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, blend),
                FogColor = Color.Lerp(a.FogColor, b.FogColor, blend),
                WaterTint = Color.Lerp(a.WaterTint, b.WaterTint, blend),
                WaterSpecColor = Color.Lerp(a.WaterSpecColor, b.WaterSpecColor, blend)
            };
        }
    }
}
