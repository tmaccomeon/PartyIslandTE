using System;
using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 天气与昼夜的取值点（只在画面层）：
    /// - ShotLockOverride: --shots-* 导演切镜覆写 (-2 = 不覆写，-1~4 = 覆写天气)。
    /// - LocalWeatherOverride: 玩家在 HUD 环境面板或快捷键 Y 切换的本地预览天气 (-2 = 跟随服务器，-1 = 自动，0~4 = 锁定天气)。
    /// - TimeOverride: 玩家在 HUD / T 键 / --time N 选择的时段 (-1 = 随世界帧昼夜流转，0 = 白天，1 = 黄昏，2 = 夜晚，3 = 黎明)。
    /// </summary>
    public static class PartyWeatherSource
    {
        public static int ShotLockOverride = -2;
        public static int LocalWeatherOverride = -2;
        public static int ServerWeatherOverride = -2;
        public static bool HasServerEnvironment;
        public static int TimeOverride = -1;
        public static int PreviewFrameOffset;

        public static int EffectiveUiWeather =>
            ShotLockOverride >= -1 ? ShotLockOverride :
            (LocalWeatherOverride >= -1 ? LocalWeatherOverride :
            (HasServerEnvironment ? ServerWeatherOverride : -1));

        public static int LockFor(PartySim sim)
        {
            if (ShotLockOverride >= -1) return ShotLockOverride;
            if (LocalWeatherOverride >= -1) return LocalWeatherOverride;
            if (HasServerEnvironment && ServerWeatherOverride >= -1) return ServerWeatherOverride;
            return sim != null ? sim.WeatherLock : -1;
        }

        public static void Reset()
        {
            ShotLockOverride = -2;
            LocalWeatherOverride = -2;
            ServerWeatherOverride = -2;
            HasServerEnvironment = false;
            TimeOverride = -1;
            PreviewFrameOffset = 0;
        }
    }

    /// <summary>
    /// 天气与昼夜的画面和声音（只在画面层）。
    /// 驱动天空、日月星辰、太阳/月光、雾、双层高密度雨幕与风吹雨雾、地面水花涟漪、彩虹、3D 天空闪电及延迟雷声。
    /// </summary>
    public sealed class WeatherView
    {
        public float FogDistanceScale = 1f;
        public float FlashScale = 1f;
        public int QualityLevel = 2;
        public bool Muted;
        public Vector3 IslandCenter = Vector3.zero;
        public float SeaLevel = -3.1f;
        public Func<Vector3, float> GroundHeightAt;
        public float DefaultGroundY = 0f;

        public struct WeatherShelter
        {
            public float MinX, MaxX, MinZ, MaxZ, RoofY;
            public bool ClipAbove;
        }
        public readonly List<WeatherShelter> Shelters = new List<WeatherShelter>();

        public static bool IsPointInShelters(IReadOnlyList<WeatherShelter> shelters, Vector3 p, float roofMargin = 0.45f, float xzMargin = 0f)
        {
            if (shelters == null) return false;
            for (int i = 0; i < shelters.Count; i++)
            {
                WeatherShelter s = shelters[i];
                if (p.x >= s.MinX - xzMargin && p.x <= s.MaxX + xzMargin &&
                    p.z >= s.MinZ - xzMargin && p.z <= s.MaxZ + xzMargin &&
                    (s.ClipAbove || p.y <= s.RoofY + roofMargin))
                    return true;
            }
            return false;
        }

        public bool IsPointSheltered(Vector3 p, float roofMargin = 0.45f, float xzMargin = 0f) =>
            IsPointInShelters(Shelters, p, roofMargin, xzMargin);

        public bool IsCutawayShelteredXZ(float x, float z, float xzMargin = 0f)
        {
            for (int i = 0; i < Shelters.Count; i++)
            {
                WeatherShelter s = Shelters[i];
                if (s.ClipAbove && x >= s.MinX - xzMargin && x <= s.MaxX + xzMargin && z >= s.MinZ - xzMargin && z <= s.MaxZ + xzMargin)
                    return true;
            }
            return false;
        }

        public bool IsShelteredXZ(float x, float z)
        {
            for (int i = 0; i < Shelters.Count; i++)
            {
                WeatherShelter s = Shelters[i];
                if (x >= s.MinX && x <= s.MaxX && z >= s.MinZ && z <= s.MaxZ) return true;
            }
            return false;
        }

        public WeatherLook Look { get; private set; }
        public WeatherSample Sample { get; private set; }
        public TimeOfDayLook TimeLook { get; private set; }
        public int Frame { get; private set; }
        public float Flash { get; private set; }
        public int RainParticleCount => (rain != null ? rain.particleCount : 0) + (nearRain != null ? nearRain.particleCount : 0);
        public int SplashParticleCount => splash != null ? splash.particleCount : 0;

        const float RainAbove = 14f;
        const float RainFallSpeed = 24f;
        const float RainbowDistance = 170f;
        const float RainbowRadius = 62f;
        const float CloudDriftPerSecond = 0.006f;

        static readonly int SkyTopId = Shader.PropertyToID("_SkyTop");
        static readonly int SkyHorizonId = Shader.PropertyToID("_SkyHorizon");
        static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        static readonly int CloudColorId = Shader.PropertyToID("_CloudColor");
        static readonly int CloudAmountId = Shader.PropertyToID("_CloudAmount");
        static readonly int CloudDarknessId = Shader.PropertyToID("_CloudDarkness");
        static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");
        static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int SunAmountId = Shader.PropertyToID("_SunAmount");
        static readonly int DaylightId = Shader.PropertyToID("_Daylight");
        static readonly int NightAmountId = Shader.PropertyToID("_NightAmount");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        static readonly int WetnessGlobalId = Shader.PropertyToID("_PartyWetness");
        static readonly int RainAmountGlobalId = Shader.PropertyToID("_PartyRainAmount");
        static readonly int ShadowTintGlobalId = Shader.PropertyToID("_PartyShadowTint");
        static readonly int WindStrengthGlobalId = Shader.PropertyToID("_PartyWindStrength");
        static readonly int DeepId = Shader.PropertyToID("_Deep");
        static readonly int MidId = Shader.PropertyToID("_Mid");
        static readonly int ShallowId = Shader.PropertyToID("_Shallow");
        static readonly int FoamId = Shader.PropertyToID("_Foam");
        static readonly int SpecColorId = Shader.PropertyToID("_SpecColor");
        static readonly int LowPolyDeepColorId = Shader.PropertyToID("_DeepColor");
        static readonly int LowPolyShoreColorId = Shader.PropertyToID("_ShoreColor");
        static readonly int WaterSkyColorId = Shader.PropertyToID("_SkyColor");

        static readonly string[] WetMaterialNames =
        {
            "grass", "path", "sand", "stone", "stone_top", "dirt", "wood",
            "park_rock", "park_pool_edge", "park_wall_3", "park_wall_4", "park_wall_5",
            "park_roof_3", "park_roof_4", "park_roof_5"
        };

        struct WetMaterial
        {
            public Material Material;
            public Color Color;
            public float Glossiness;
            public bool HasGloss;
            public float Metallic;
            public bool HasMetallic;
        }

        struct PendingThunder
        {
            public float Delay;
            public int Variant;
            public float Volume;
        }

        readonly PartyCatalog assets;
        readonly PartyAudio audio;
        readonly GameObject root;
        readonly Light sun;
        readonly Material previousSkybox;
        readonly Material sky, rainMaterial, splashMaterial, rainbowMaterial, boltMaterial;
        readonly ParticleSystem rain, nearRain, splash, rainMist;
        readonly GameObject rainbow;
        readonly LineRenderer bolt;
        readonly List<WetMaterial> wetMaterials = new List<WetMaterial>();
        readonly Material water;
        readonly Color waterDeep, waterMid, waterShallow, waterFoam;
        readonly bool lowPolyWater, hasMidWater;
        readonly List<PendingThunder> pendingThunder = new List<PendingThunder>();

        int lastFrame = int.MinValue;
        int appliedQuality = -1;
        WeatherQuality quality;
        float flashTimer = 99f, flashStrength, splashDebt, farRainDebt, nearRainDebt, mistDebt, boltTimer = 99f;
        ParticleSystem.Particle[] particleScratch = new ParticleSystem.Particle[3600];
        bool disposed;

        public WeatherView(Transform parent, PartyCatalog assets, Light sun, PartyAudio audio)
        {
            this.assets = assets;
            this.sun = sun;
            this.audio = audio;
            root = new GameObject("Weather");
            root.transform.SetParent(parent, false);

            previousSkybox = RenderSettings.skybox;
            Material skyAsset = assets.GetMaterial("weather_sky");
            if (skyAsset != null)
            {
                sky = new Material(skyAsset);
                RenderSettings.skybox = sky;
            }

            Material rainAsset = assets.GetMaterial("weather_rain");
            if (rainAsset != null)
            {
                rainMaterial = new Material(rainAsset);
                rainMaterial.SetColor(ColorId, new Color(0.76f, 0.85f, 0.95f, 0.52f));
                rain = BuildRain("RainFar", rainMaterial, 30f, 0.018f, 0.032f, 2.2f, 0.055f, 2200);
                nearRain = BuildRain("RainNear", rainMaterial, 12f, 0.012f, 0.022f, 1.8f, 0.048f, 1200);
            }
            Material splashAsset = assets.GetMaterial("weather_splash");
            if (splashAsset != null)
            {
                splashMaterial = new Material(splashAsset);
                splashMaterial.SetColor(ColorId, new Color(0.92f, 0.97f, 1f, 0.95f));
                splash = BuildSplash(splashMaterial);
            }
            Material mistAsset = assets.GetMaterial("fx_water_mist") ?? assets.GetMaterial("fx_smoke");
            if (mistAsset != null) rainMist = BuildMist(mistAsset);

            Material rainbowAsset = assets.GetMaterial("weather_rainbow");
            if (rainbowAsset != null)
            {
                rainbowMaterial = new Material(rainbowAsset);
                rainbow = BuildRainbow(rainbowMaterial);
            }

            Material boltAsset = assets.GetMaterial("fx_trail") ?? assets.GetMaterial("fx_glow") ?? assets.GetMaterial("white");
            if (boltAsset != null)
            {
                boltMaterial = new Material(boltAsset);
                bolt = BuildLightningBolt(boltMaterial);
            }

            Material waterAsset = assets.GetMaterial("water");
            if (waterAsset != null && waterAsset.HasProperty(DeepId) && waterAsset.HasProperty(ShallowId) && waterAsset.HasProperty(FoamId))
            {
                water = waterAsset;
                waterDeep = water.GetColor(DeepId);
                hasMidWater = water.HasProperty(MidId);
                waterMid = hasMidWater ? water.GetColor(MidId) : Color.Lerp(waterDeep, waterShallow, 0.4f);
                waterShallow = water.GetColor(ShallowId);
                waterFoam = water.GetColor(FoamId);
            }
            else if (waterAsset != null && waterAsset.HasProperty(ColorId) && waterAsset.HasProperty(LowPolyShoreColorId))
            {
                water = waterAsset;
                lowPolyWater = true;
                waterShallow = water.GetColor(ColorId);
                waterDeep = water.HasProperty(LowPolyDeepColorId) ? water.GetColor(LowPolyDeepColorId) : waterShallow * 0.55f;
                waterFoam = water.GetColor(LowPolyShoreColorId);
            }

            for (int i = 0; i < WetMaterialNames.Length; i++)
            {
                Material material = assets.GetMaterial(WetMaterialNames[i]);
                if (material == null || !material.HasProperty(ColorId)) continue;
                bool hasGloss = material.HasProperty(GlossinessId);
                bool hasMetallic = material.HasProperty(MetallicId);
                wetMaterials.Add(new WetMaterial
                {
                    Material = material, Color = material.color,
                    HasGloss = hasGloss, Glossiness = hasGloss ? material.GetFloat(GlossinessId) : 0f,
                    HasMetallic = hasMetallic, Metallic = hasMetallic ? material.GetFloat(MetallicId) : 0f
                });
            }
        }

        public void Update(int worldFrame, float fraction, PartyWeatherSegment[] schedule, int lockKind, Camera camera, float dt)
        {
            if (disposed) return;
            if (appliedQuality != QualityLevel) ApplyQuality();

            int frame = worldFrame + PartyWeatherSource.PreviewFrameOffset;
            WeatherSample sample = PartyWeather.WeatherAt(frame, schedule, lockKind);
            TimeOfDayLook timeLook = PartyTimeOfDay.Evaluate(frame, PartyWeatherSource.TimeOverride);
            WeatherLook look = WeatherLooks.CombineWithTime(WeatherLooks.Evaluate(sample), timeLook);
            Frame = frame;
            Sample = sample;
            TimeLook = timeLook;
            Look = look;

            UpdateThunder(frame, schedule, lockKind, camera, dt);
            float flash = Flash;
            float lightningFlash = quality.LightningLight ? flash : 0f;

            // ---- 天空与主光源方向（白天追日，黑夜追月） ----
            Vector3 sunDir = timeLook.SunDir;
            Vector3 mainLightDir = timeLook.MainLightDir;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-mainLightDir, Vector3.up);
                sun.color = Color.Lerp(look.SunColor, new Color(0.85f, 0.92f, 1f), lightningFlash * 0.75f);
                sun.intensity = look.SunIntensity + lightningFlash * 1.45f;
                sun.shadowStrength = look.ShadowStrength;
            }
            if (sky != null)
            {
                double seconds = (frame + (double)Mathf.Clamp01(fraction)) / PartyWeather.FramesPerSecond;
                float drift = (float)((seconds * CloudDriftPerSecond) % 1.0);
                float drift2 = (float)((seconds * CloudDriftPerSecond * 1.7) % 1.0);
                if (drift < 0f) drift += 1f;
                if (drift2 < 0f) drift2 += 1f;
                sky.SetVector(CloudOffsetId, new Vector4(0.8f * drift, 0.6f * drift, 0.8f * drift2, 0.6f * drift2));
                sky.SetColor(SkyTopId, look.SkyTop);
                sky.SetColor(SkyHorizonId, look.SkyHorizon);
                sky.SetColor(GroundColorId, Color.Lerp(look.FogColor, look.SkyTop, 0.25f));
                sky.SetColor(CloudColorId, look.CloudColor);
                sky.SetFloat(CloudAmountId, look.CloudAmount);
                sky.SetFloat(CloudDarknessId, look.CloudDarkness);
                sky.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                if (sky.HasProperty(MoonDirId)) sky.SetVector(MoonDirId, new Vector4(timeLook.MoonDir.x, timeLook.MoonDir.y, timeLook.MoonDir.z, 0f));
                sky.SetColor(SunColorId, Color.Lerp(look.SunColor, new Color(1f, 0.86f, 0.56f), 0.45f));
                sky.SetFloat(SunAmountId, look.SunDisc);
                if (sky.HasProperty(DaylightId)) sky.SetFloat(DaylightId, timeLook.Daylight);
                if (sky.HasProperty(NightAmountId)) sky.SetFloat(NightAmountId, timeLook.Night);
                sky.SetFloat(FlashId, flash);
            }

            // ---- 环境光与雾 ----
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.AmbientSky + new Color(0.55f, 0.68f, 0.95f) * (lightningFlash * 0.35f);
            RenderSettings.ambientEquatorColor = look.AmbientEquator + new Color(0.50f, 0.60f, 0.85f) * (lightningFlash * 0.26f);
            RenderSettings.ambientGroundColor = look.AmbientGround + new Color(0.28f, 0.34f, 0.48f) * (lightningFlash * 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(look.FogColor, new Color(0.75f, 0.84f, 0.98f), flash * 0.38f);
            RenderSettings.fogStartDistance = look.FogStart * FogDistanceScale;
            RenderSettings.fogEndDistance = look.FogEnd * FogDistanceScale;

            // ---- 地面湿润与雨量全局量 ----
            float wet = quality.WetGround ? look.Wetness : 0f;
            Shader.SetGlobalFloat(WetnessGlobalId, wet);
            Shader.SetGlobalFloat(RainAmountGlobalId, look.RainAmount);
            Color dayShadow = new Color(0.62f, 0.68f, 0.90f, 1f);
            Color sunsetShadow = new Color(0.66f, 0.50f, 0.72f, 1f);
            Color nightShadow = new Color(0.28f, 0.34f, 0.56f, 1f);
            Color rainShadow = new Color(0.46f, 0.54f, 0.68f, 1f);
            Color shadowTint = Color.Lerp(Color.Lerp(dayShadow, sunsetShadow, timeLook.Sunset * 0.85f), nightShadow, timeLook.Night);
            shadowTint = Color.Lerp(shadowTint, rainShadow, look.CloudDarkness * 0.55f);
            Shader.SetGlobalColor(ShadowTintGlobalId, shadowTint);
            Shader.SetGlobalFloat(WindStrengthGlobalId, Mathf.Lerp(0.38f, 1.55f, look.Wind));
            float nightAmbientShade = Mathf.Lerp(1f, 0.86f, timeLook.Night * 0.7f);
            for (int i = 0; i < wetMaterials.Count; i++)
            {
                WetMaterial w = wetMaterials[i];
                Color c = w.Color * Mathf.Lerp(1f, 0.68f, wet) * nightAmbientShade;
                c.a = w.Color.a;
                w.Material.color = c;
                if (w.HasGloss) w.Material.SetFloat(GlossinessId, Mathf.Lerp(w.Glossiness, Mathf.Max(w.Glossiness, 0.90f), wet));
                if (w.HasMetallic) w.Material.SetFloat(MetallicId, Mathf.Lerp(w.Metallic, Mathf.Max(w.Metallic, 0.24f), wet));
            }

            // ---- 海面颜色随昼夜与风雨实时调校 ----
            if (water != null)
            {
                Color tint = Color.Lerp(look.WaterTint, Color.white, flash * 0.48f);
                if (lowPolyWater)
                {
                    water.SetColor(ColorId, Tinted(waterShallow, tint));
                    if (water.HasProperty(LowPolyDeepColorId)) water.SetColor(LowPolyDeepColorId, Tinted(waterDeep, tint));
                    water.SetColor(LowPolyShoreColorId, Tinted(waterFoam, Color.Lerp(tint, Color.white, 0.45f)));
                }
                else
                {
                    water.SetColor(DeepId, Tinted(waterDeep, tint));
                    if (hasMidWater) water.SetColor(MidId, Tinted(waterMid, tint));
                    water.SetColor(ShallowId, Tinted(waterShallow, tint));
                    water.SetColor(FoamId, Tinted(waterFoam, Color.Lerp(tint, Color.white, 0.42f)));
                    if (water.HasProperty(SunDirId)) water.SetVector(SunDirId, new Vector4(mainLightDir.x, mainLightDir.y, mainLightDir.z, 0f));
                    if (water.HasProperty(WaterSkyColorId))
                    {
                        Color daySkyRef = Color.Lerp(look.SkyHorizon, look.SkyTop, 0.30f);
                        Color nightSkyRef = look.SkyTop * 0.82f;
                        water.SetColor(WaterSkyColorId, Color.Lerp(daySkyRef, nightSkyRef, timeLook.Night * 0.75f));
                    }
                    if (water.HasProperty(NightAmountId)) water.SetFloat(NightAmountId, timeLook.Night);
                    if (water.HasProperty(SpecColorId))
                    {
                        Color spec = Color.Lerp(timeLook.WaterSpecColor, new Color(0.85f, 0.92f, 1f), flash * 0.5f);
                        spec *= Mathf.Lerp(1f, 0.45f, timeLook.Night * 0.65f);
                        water.SetColor(SpecColorId, spec);
                    }
                }
            }

            if (rainMaterial != null)
                rainMaterial.SetColor(ColorId, Color.Lerp(new Color(0.76f, 0.85f, 0.95f, 0.52f), new Color(0.52f, 0.64f, 0.80f, 0.40f), timeLook.Night));
            UpdateRain(look, camera, dt);
            UpdateRainbow(look, sunDir);
            UpdateLightningBolt(camera, dt);

            if (audio != null)
            {
                if (Muted) audio.SetWeather(0f, 0f, 0f, 0f, 0f);
                else audio.SetWeather(look.RainLightVolume, look.RainHeavyVolume, look.BirdsVolume * 0.7f, look.WindVolume, look.RainAmount);
            }
        }

        static Color Tinted(Color c, Color tint) => new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (sky != null)
            {
                if (RenderSettings.skybox == sky) RenderSettings.skybox = previousSkybox;
                UnityEngine.Object.Destroy(sky);
            }
            if (rainMaterial != null) UnityEngine.Object.Destroy(rainMaterial);
            if (splashMaterial != null) UnityEngine.Object.Destroy(splashMaterial);
            if (rainbowMaterial != null) UnityEngine.Object.Destroy(rainbowMaterial);
            if (boltMaterial != null) UnityEngine.Object.Destroy(boltMaterial);
            for (int i = 0; i < wetMaterials.Count; i++)
            {
                WetMaterial w = wetMaterials[i];
                if (w.Material == null) continue;
                w.Material.color = w.Color;
                if (w.HasGloss) w.Material.SetFloat(GlossinessId, w.Glossiness);
                if (w.HasMetallic) w.Material.SetFloat(MetallicId, w.Metallic);
            }
            if (water != null)
            {
                if (lowPolyWater)
                {
                    water.SetColor(ColorId, waterShallow);
                    if (water.HasProperty(LowPolyDeepColorId)) water.SetColor(LowPolyDeepColorId, waterDeep);
                    water.SetColor(LowPolyShoreColorId, waterFoam);
                }
                else
                {
                    water.SetColor(DeepId, waterDeep);
                    if (hasMidWater) water.SetColor(MidId, waterMid);
                    water.SetColor(ShallowId, waterShallow);
                    water.SetColor(FoamId, waterFoam);
                    if (water.HasProperty(NightAmountId)) water.SetFloat(NightAmountId, 0f);
                }
            }
            Shader.SetGlobalFloat(WetnessGlobalId, 0f);
            Shader.SetGlobalFloat(RainAmountGlobalId, 0f);
            Shader.SetGlobalColor(ShadowTintGlobalId, new Color(0.64f, 0.69f, 0.90f, 1f));
            Shader.SetGlobalFloat(WindStrengthGlobalId, 0.42f);
            if (audio != null) audio.SetWeather(0f, 0f, 0f, 0f, 0f);
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }

        void ApplyQuality()
        {
            appliedQuality = QualityLevel;
            quality = PlatformProfiles.Current.GetWeatherQuality(QualityLevel);
            if (sky != null)
            {
                if (quality.CloudLayers < 1.5f) sky.EnableKeyword("PARTY_SKY_ONE_LAYER");
                else sky.DisableKeyword("PARTY_SKY_ONE_LAYER");
            }
            if (rain != null)
            {
                ParticleSystem.MainModule main = rain.main;
                main.maxParticles = Mathf.Max(1, quality.RainMaxParticles);
                ParticleSystem.ShapeModule shape = rain.shape;
                shape.scale = new Vector3(quality.RainBoxRadius * 2f, quality.RainBoxRadius * 2f, 0.1f);
            }
            if (nearRain != null)
            {
                ParticleSystem.MainModule main = nearRain.main;
                main.maxParticles = Mathf.Max(1, quality.RainMaxParticles / 2);
            }
            if (splash != null)
            {
                ParticleSystem.MainModule main = splash.main;
                main.maxParticles = Mathf.Max(1, quality.SplashMaxParticles);
                if (!quality.Splash) splash.Clear();
            }
        }

        ParticleSystem BuildRain(string name, Material material, float boxSize, float minSize, float maxSize, float lenScale, float velScale, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.87f, 0.96f, 0.34f), new Color(0.95f, 0.98f, 1f, 0.62f));
            main.gravityModifier = 0f;
            main.maxParticles = maxParticles;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(boxSize, boxSize, 0.1f);
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0f;
            velocity.y = -RainFallSpeed;
            velocity.z = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = lenScale;
            renderer.velocityScale = velScale;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        ParticleSystem BuildMist(Material material)
        {
            var go = new GameObject("RainMist");
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            main.startColor = new Color(0.55f, 0.66f, 0.78f, 0.16f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 48;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 6f, 26f);
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var mistGrad = new Gradient();
            mistGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.22f), new GradientAlphaKey(1f, 0.70f), new GradientAlphaKey(0f, 1f) });
            col.color = mistGrad;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        ParticleSystem BuildSplash(Material material)
        {
            var go = new GameObject("RainSplash");
            go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.44f;
            main.startSpeed = 0f;
            main.startSize = 0.85f;
            main.gravityModifier = 0f;
            main.maxParticles = 420;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 4;
            sheet.numTilesY = 1;
            sheet.cycleCount = 1;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        LineRenderer BuildLightningBolt(Material material)
        {
            var go = new GameObject("LightningBolt");
            go.transform.SetParent(root.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 10;
            lr.startWidth = 0.72f;
            lr.endWidth = 0.16f;
            lr.material = material;
            if (lr.material != null && lr.material.HasProperty("_Usedepth")) lr.material.SetFloat("_Usedepth", 0f);
            lr.startColor = new Color(0.82f, 0.92f, 1f, 0.98f);
            lr.endColor = new Color(0.60f, 0.80f, 1f, 0.85f);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }

        void TriggerBolt(Camera camera)
        {
            if (bolt == null || camera == null) return;
            Vector3 fwd = camera.transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 strikeAt = camera.transform.position + fwd * UnityEngine.Random.Range(42f, 68f) + right * UnityEngine.Random.Range(-28f, 28f);
            strikeAt.y = -3.1f;
            Vector3 skyTop = strikeAt + Vector3.up * 54f + right * UnityEngine.Random.Range(-10f, 10f);
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                Vector3 pt = Vector3.Lerp(skyTop, strikeAt, t);
                if (i > 0 && i < 9)
                    pt += right * UnityEngine.Random.Range(-3.2f, 3.2f) + fwd * UnityEngine.Random.Range(-2.0f, 2.0f);
                bolt.SetPosition(i, pt);
            }
            boltTimer = 0.24f;
            bolt.enabled = true;
        }

        void UpdateLightningBolt(Camera camera, float dt)
        {
            if (bolt == null) return;
            if (boltTimer <= 0f)
            {
                if (bolt.enabled) bolt.enabled = false;
                return;
            }
            boltTimer -= dt;
            float a = Mathf.Clamp01(boltTimer / 0.24f);
            bolt.startColor = new Color(0.84f, 0.93f, 1f, a);
            bolt.endColor = new Color(0.62f, 0.82f, 1f, a * 0.85f);
            if (boltTimer <= 0f) bolt.enabled = false;
        }

        void ClipShelteredParticles(ParticleSystem ps, float roofMargin, float xzMargin = 0f)
        {
            if (ps == null || Shelters.Count == 0) return;
            int cap = Mathf.Max(particleScratch.Length, ps.main.maxParticles);
            if (particleScratch.Length < cap) particleScratch = new ParticleSystem.Particle[cap];
            int count = ps.GetParticles(particleScratch);
            if (count <= 0) return;
            int alive = 0;
            for (int i = 0; i < count; i++)
            {
                if (IsPointSheltered(particleScratch[i].position, roofMargin, xzMargin)) continue;
                particleScratch[alive++] = particleScratch[i];
            }
            if (alive != count) ps.SetParticles(particleScratch, alive);
        }

        void DriveRainSystem(ParticleSystem ps, Vector3 pos, float halfExtent, float rate, ref float debt, float life, float wx, float wz, float dt, bool isMist = false)
        {
            if (ps == null) return;
            ps.transform.position = pos;
            ParticleSystem.MainModule m = ps.main;
            if (!isMist) m.startLifetime = life;
            if (!isMist)
            {
                ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
                v.x = wx;
                v.y = -RainFallSpeed;
                v.z = wz;
            }
            ClipShelteredParticles(ps, isMist ? 1.4f : 0.55f, isMist ? 2.6f : 0f);
            if (rate <= 0.01f) { debt = 0f; return; }
            debt += rate * Mathf.Min(dt, 0.1f);
            int maxBurst = isMist ? 8 : 300;
            int count = Mathf.Min((int)debt, maxBurst);
            debt -= (int)debt;
            float roofMargin = isMist ? 1.4f : 0.55f;
            float xzMargin = isMist ? 2.6f : 0f;
            for (int i = 0; i < count; i++)
            {
                float rx = UnityEngine.Random.Range(-halfExtent, halfExtent);
                float rz = UnityEngine.Random.Range(-halfExtent, halfExtent);
                float py = isMist ? pos.y + UnityEngine.Random.Range(-1.8f, 1.8f) : pos.y - UnityEngine.Random.Range(0f, 1.4f);
                var p = new Vector3(pos.x + rx, py, pos.z + rz);
                if (Shelters.Count > 0)
                {
                    if (IsPointSheltered(p, roofMargin, xzMargin) || IsCutawayShelteredXZ(p.x, p.z, xzMargin)) continue;
                    if (!isMist && IsCutawayShelteredXZ(p.x + wx * life * 0.45f, p.z + wz * life * 0.45f, 0f)) continue;
                }
                var emit = new ParticleSystem.EmitParams { position = p, applyShapeToPosition = false };
                ps.Emit(emit, 1);
            }
        }

        void UpdateRain(WeatherLook look, Camera camera, float dt)
        {
            if (camera == null) return;
            Transform cam = camera.transform;
            Vector3 forward = cam.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            Vector3 center = cam.position + forward * (quality.RainBoxRadius * 0.55f);
            float top = cam.position.y + RainAbove;
            float life = Mathf.Clamp((top - (DefaultGroundY - 0.8f)) / RainFallSpeed, 0.45f, 1.8f);
            float windFactor = Mathf.Max(look.Wind, look.RainAmount * 0.55f);
            float wx = windFactor * 11.2f * 0.62f;
            float wz = windFactor * 11.2f * -0.78f;

            DriveRainSystem(rain, new Vector3(center.x, top, center.z), quality.RainBoxRadius, quality.RainRate * look.RainAmount, ref farRainDebt, life, wx, wz, dt);
            DriveRainSystem(nearRain, new Vector3(cam.position.x + forward.x * 10.5f, cam.position.y + 9.5f, cam.position.z + forward.z * 10.5f), 6f, quality.RainRate * 0.55f * look.RainAmount, ref nearRainDebt, life, wx, wz, dt);
            DriveRainSystem(rainMist, new Vector3(center.x, Mathf.Max(DefaultGroundY + 2.4f, cam.position.y - 1.5f), center.z), 13f, look.RainAmount > 0.25f ? 14f * look.RainAmount : 0f, ref mistDebt, 1.8f, wx, wz, dt, true);

            if (splash != null && quality.Splash && look.SplashAmount > 0.01f)
            {
                splashDebt += quality.SplashRate * look.SplashAmount * dt;
                int count = Mathf.Min((int)splashDebt, 36);
                splashDebt -= (int)splashDebt;
                float radius = quality.RainBoxRadius * 0.7f;
                for (int i = 0; i < count; i++)
                {
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
                    Vector3 p = new Vector3(center.x + offset.x, 0f, center.z + offset.y);
                    if (IsShelteredXZ(p.x, p.z)) continue;
                    p.y = (GroundHeightAt != null ? GroundHeightAt(p) : DefaultGroundY) + 0.05f;
                    var emit = new ParticleSystem.EmitParams
                    {
                        position = p,
                        startSize = UnityEngine.Random.Range(0.26f, 0.46f),
                        startColor = new Color(0.78f, 0.87f, 0.96f, UnityEngine.Random.Range(0.36f, 0.58f))
                    };
                    splash.Emit(emit, 1);
                }
            }
            else
            {
                splashDebt = 0f;
            }
        }

        GameObject BuildRainbow(Material material)
        {
            var go = new GameObject("Rainbow");
            go.transform.SetParent(root.transform, false);
            var mesh = new Mesh { name = "RainbowQuad" };
            mesh.vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 1f, 0f), new Vector3(1f, 1f, 0f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.transform.localScale = new Vector3(RainbowRadius, RainbowRadius, 1f);
            go.SetActive(false);
            return go;
        }

        void UpdateRainbow(WeatherLook look, Vector3 sunDir)
        {
            if (rainbow == null) return;
            bool show = quality.Rainbow && look.RainbowAlpha > 0.02f;
            if (rainbow.activeSelf != show) rainbow.SetActive(show);
            if (!show) return;
            Vector3 away = new Vector3(-sunDir.x, 0f, -sunDir.z);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
            Vector3 position = IslandCenter + away * RainbowDistance;
            position.y = SeaLevel;
            rainbow.transform.position = position;
            rainbow.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            rainbowMaterial.SetFloat(AlphaId, look.RainbowAlpha);
        }

        void UpdateThunder(int frame, PartyWeatherSegment[] schedule, int lockKind, Camera camera, float dt)
        {
            if (lastFrame == int.MinValue)
            {
                int last = PartyWeather.LastThunderFrame(frame);
                ThunderStrike recent = PartyWeather.ThunderAt(last, schedule, lockKind);
                int delay = PartyWeather.ThunderDelayFrames(recent.DistancePermil);
                if (recent.Strike && last < frame && frame - last < delay) QueueThunder(recent, (delay - (frame - last)) / (float)PartyWeather.FramesPerSecond);
                lastFrame = frame - 1;
            }
            if (frame < lastFrame) lastFrame = frame - 1;
            int from = Mathf.Max(lastFrame + 1, frame - 60);
            for (int f = from; f <= frame; f++)
            {
                ThunderStrike strike = PartyWeather.ThunderAt(f, schedule, lockKind);
                if (!strike.Strike) continue;
                flashStrength = strike.IntensityPermil / 1000f;
                flashTimer = (frame - f) / (float)PartyWeather.FramesPerSecond - dt;
                if (frame - f <= 3) TriggerBolt(camera ?? Camera.main);
                float delaySeconds = PartyWeather.ThunderDelayFrames(strike.DistancePermil) / (float)PartyWeather.FramesPerSecond;
                QueueThunder(strike, Mathf.Max(0f, delaySeconds - Mathf.Max(0f, flashTimer)));
            }
            lastFrame = frame;

            flashTimer += dt;
            float t = Mathf.Max(0f, flashTimer);
            float first = Mathf.Exp(-t * 9f);
            float second = t > 0.14f ? 0.6f * Mathf.Exp(-(t - 0.14f) * 11f) : 0f;
            float level = t < 1.5f ? Mathf.Max(first, second) * flashStrength * FlashScale : 0f;
            Flash = Mathf.Clamp01(level);

            for (int i = pendingThunder.Count - 1; i >= 0; i--)
            {
                PendingThunder p = pendingThunder[i];
                p.Delay -= dt;
                if (p.Delay > 0f)
                {
                    pendingThunder[i] = p;
                    continue;
                }
                pendingThunder.RemoveAt(i);
                if (!Muted && audio != null) audio.PlayThunder(p.Variant, p.Volume);
            }
        }

        void QueueThunder(ThunderStrike strike, float delaySeconds)
        {
            if (pendingThunder.Count >= 4) return;
            int variant = strike.DistancePermil < 334 ? 0 : (strike.DistancePermil < 667 ? 1 : 2);
            float volume = Mathf.Lerp(0.45f, 1f, strike.IntensityPermil / 1000f);
            pendingThunder.Add(new PendingThunder { Delay = delaySeconds, Variant = variant, Volume = volume });
        }
    }
}
