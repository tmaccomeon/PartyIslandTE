using System;
using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 天气的取值点（只在画面层）。规则函数 PartyWeather.WeatherAt 需要“锁定值”这个参数：
    /// 正常游玩时直接读 sim.WeatherLock（由服务端 --weather N 选项写进世界状态并经快照同步，各端一致）；
    /// 仅 --shots-weather 自动截图导演切镜时通过 ShotLockOverride 临时覆写（-2 表示不覆写）。
    /// </summary>
    public static class PartyWeatherSource
    {
        /// <summary>自动截图导演切镜时的临时天气覆写：-2 = 不覆写（读 sim.WeatherLock），-1~4 = 覆写值。</summary>
        public static int ShotLockOverride = -2;

        /// <summary>
        /// 只给自动截图用的预览偏移：画面层算天气时把世界帧号加上它（比如跳到“多云→小雨”的过渡段去截图）。
        /// 平时恒为 0。它不进规则，也不该在正常游玩时设置（设了以后本机看到的天气就和别人不一样了）。
        /// </summary>
        public static int PreviewFrameOffset;

        /// <summary>这个世界当前的天气锁定值。</summary>
        public static int LockFor(PartySim sim) => ShotLockOverride >= -1 ? ShotLockOverride : (sim != null ? sim.WeatherLock : -1);

        public static void Reset()
        {
            ShotLockOverride = -2;
            PreviewFrameOffset = 0;
        }
    }

    /// <summary>
    /// 天气的画面和声音（只在画面层）。每个渲染帧调用一次 Update：用规则层的纯函数 PartyWeather.WeatherAt 算出当前天气，
    /// 再设置天空材质、太阳光、环境光、雾，驱动雨和水花粒子（跟着镜头）、彩虹、闪电闪光和延迟的雷声，
    /// 并把雨声/鸟叫/风声的目标音量交给 PartyAudio（声音都走 PartyAudio 的通道，音量以 GameModule.Audio 为准）。
    /// 自己不保存任何影响规则的状态，随时可以销毁重建。云的滚动位置由帧号算出，所以各端看到的云也一样。
    ///
    /// 资源都从 PartyCatalog 按名字取（目录由 FlowLoad 经 GameModule.Resource 载入、PartyGame.OnDestroy 成对释放），
    /// 这里不做任何加载；缺哪个就跳过哪一部分，不报错：
    ///   材质 weather_sky / weather_rain / weather_splash / weather_rainbow
    ///   声音 weather_rain_light / weather_rain_heavy / weather_birds / weather_wind（循环）、weather_thunder（3 个变体：近、中、远）
    /// 地面湿润：改这些共享材质的颜色和光滑度（Standard 着色器），Dispose 时还原。
    /// </summary>
    public sealed class WeatherView
    {
        /// <summary>航拍拉远时的雾效距离倍率（默认 1.0）。</summary>
        public float FogDistanceScale = 1f;
        /// <summary>闪电闪光的强度倍数。设置里关了“镜头震动”时调低，0 = 不闪（雷声照常）。</summary>
        public float FlashScale = 1f;
        /// <summary>画质档位，和 PartySettings.Quality 一致（0 流畅 / 1 均衡 / 2 精致）；具体数量由 IPlatformProfile.GetWeatherQuality 决定。</summary>
        public int QualityLevel = 2;
        /// <summary>不出声（登录前的预览画面）。</summary>
        public bool Muted;
        /// <summary>彩虹围绕的中心（岛中央）和海平面高度。</summary>
        public Vector3 IslandCenter = Vector3.zero;
        public float SeaLevel = -3.1f;
        /// <summary>某个水平位置的地面高度，水花落在这个高度上。不给就用 DefaultGroundY。</summary>
        public Func<Vector3, float> GroundHeightAt;
        public float DefaultGroundY = 0f;

        /// <summary>当前画面用的参数。</summary>
        public WeatherLook Look { get; private set; }
        public WeatherSample Sample { get; private set; }
        /// <summary>算天气用的帧号（世界帧号 + 预览偏移）。</summary>
        public int Frame { get; private set; }
        /// <summary>闪电当前的亮度 0~1（截图自查时用来挑闪的那一帧）。</summary>
        public float Flash { get; private set; }
        public int RainParticleCount => rain != null ? rain.particleCount : 0;
        public int SplashParticleCount => splash != null ? splash.particleCount : 0;

        const float RainAbove = 7f;            // 雨从镜头上方多高落下
        const float RainFallSpeed = 17f;       // 米/秒
        const float RainbowDistance = 170f;    // 彩虹离岛中心多远（镜头远裁剪面是 300）
        const float RainbowRadius = 62f;       // 从岛上看弧顶仰角约 20°，平视也能看全
        const float CloudDriftPerSecond = 0.006f;   // 云每秒滚动多少个贴图周期（按帧号算，各端一致）

        static readonly int SkyTopId = Shader.PropertyToID("_SkyTop");
        static readonly int SkyHorizonId = Shader.PropertyToID("_SkyHorizon");
        static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        static readonly int CloudColorId = Shader.PropertyToID("_CloudColor");
        static readonly int CloudAmountId = Shader.PropertyToID("_CloudAmount");
        static readonly int CloudDarknessId = Shader.PropertyToID("_CloudDarkness");
        static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");
        static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int SunAmountId = Shader.PropertyToID("_SunAmount");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int RotationId = Shader.PropertyToID("_Rotation");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        static readonly int WetnessGlobalId = Shader.PropertyToID("_PartyWetness");
        static readonly int DeepId = Shader.PropertyToID("_Deep");
        static readonly int ShallowId = Shader.PropertyToID("_Shallow");
        static readonly int FoamId = Shader.PropertyToID("_Foam");
        static readonly int LowPolyDeepColorId = Shader.PropertyToID("_DeepColor");
        static readonly int LowPolyShoreColorId = Shader.PropertyToID("_ShoreColor");
        static readonly int WaterSkyColorId = Shader.PropertyToID("_SkyColor");
        static readonly string[] WetMaterialNames = { "grass", "path", "sand", "stone", "stone_top", "dirt" };

        struct WetMaterial
        {
            public Material Material;
            public Color Color;
            public float Glossiness;
            public bool HasGloss;
        }

        struct PendingThunder
        {
            public float Delay;        // 还有几秒响
            public int Variant;
            public float Volume;
        }

        readonly PartyCatalog assets;
        readonly PartyAudio audio;
        readonly GameObject root;
        readonly Light sun;
        readonly Material previousSkybox;
        readonly Material sky, rainMaterial, splashMaterial, rainbowMaterial;
        readonly ParticleSystem rain, splash;
        readonly GameObject rainbow;
        readonly List<WetMaterial> wetMaterials = new List<WetMaterial>();
        // 海面（PartyIsland/Water，不受光照）：按天气把三种颜色乘一个倍数，Dispose 时还原
        readonly Material water;
        readonly Color waterDeep, waterShallow, waterFoam;
        readonly bool lowPolyWater;
        readonly List<PendingThunder> pendingThunder = new List<PendingThunder>();

        int lastFrame = int.MinValue;
        int appliedQuality = -1;
        WeatherQuality quality;
        float flashTimer = 99f, flashStrength, splashDebt;
        bool disposed;

        public WeatherView(Transform parent, PartyCatalog assets, Light sun, PartyAudio audio)
        {
            this.assets = assets;
            this.sun = sun;
            this.audio = audio;
            root = new GameObject("Weather");
            root.transform.SetParent(parent, false);

            // 天空：用材质的副本，不改资源本身。原来的天空盒记下来，销毁时还原。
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
                rainMaterial.SetColor(ColorId, new Color(0.9f, 0.95f, 1f, 0.9f));
                rain = BuildRain(rainMaterial);
            }
            Material splashAsset = assets.GetMaterial("weather_splash");
            if (splashAsset != null)
            {
                splashMaterial = new Material(splashAsset);
                splashMaterial.SetColor(ColorId, new Color(1f, 1f, 1f, 1f));
                splash = BuildSplash(splashMaterial);
            }
            Material rainbowAsset = assets.GetMaterial("weather_rainbow");
            if (rainbowAsset != null)
            {
                rainbowMaterial = new Material(rainbowAsset);
                rainbow = BuildRainbow(rainbowMaterial);
            }

            Material waterAsset = assets.GetMaterial("water");
            if (waterAsset != null && waterAsset.HasProperty(DeepId) && waterAsset.HasProperty(ShallowId) && waterAsset.HasProperty(FoamId))
            {
                water = waterAsset;
                waterDeep = water.GetColor(DeepId);
                waterShallow = water.GetColor(ShallowId);
                waterFoam = water.GetColor(FoamId);
            }
            else if (waterAsset != null && waterAsset.HasProperty(ColorId) && waterAsset.HasProperty(LowPolyShoreColorId))
            {
                // LowPolyWaterV2 移动端材质：没有自写着色器的 _Deep/_Shallow/_Foam  Trio，
                // 用 _Color 作浅水色、_DeepColor（若 shader 暴露）或变暗的 _Color 作深水色、_ShoreColor 作岸边泡沫色。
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
                wetMaterials.Add(new WetMaterial
                {
                    Material = material, Color = material.color,
                    HasGloss = hasGloss, Glossiness = hasGloss ? material.GetFloat(GlossinessId) : 0f
                });
            }
        }

        /// <summary>
        /// 每个渲染帧调用。worldFrame 是当前世界帧号，fraction 是这一帧到下一帧的插值进度（只用来让云滚得顺）；
        /// schedule 和 lockKind 来自规则参数（各端一致）。dt 用渲染帧间隔，只影响淡入淡出这些纯画面的东西。
        /// </summary>
        public void Update(int worldFrame, float fraction, PartyWeatherSegment[] schedule, int lockKind, Camera camera, float dt)
        {
            if (disposed) return;
            if (appliedQuality != QualityLevel) ApplyQuality();

            int frame = worldFrame + PartyWeatherSource.PreviewFrameOffset;
            WeatherSample sample = PartyWeather.WeatherAt(frame, schedule, lockKind);
            WeatherLook look = WeatherLooks.Evaluate(sample);
            Frame = frame;
            Sample = sample;
            Look = look;

            UpdateThunder(frame, schedule, lockKind, dt);
            float flash = Flash;

            // ---- 天空 ----
            // 太阳圆盘的方向 = 主光的反方向，是真实的世界方向；天空盒的 _Rotation 只转云（见着色器），所以三者始终一致。
            Vector3 sunDir = sun != null ? -sun.transform.forward : new Vector3(0.44f, 0.72f, 0.55f);
            if (sky != null)
            {
                // 云的滚动：帧号的函数。先对一个整周期取余再转浮点，帧号很大时也不丢精度。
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
                sky.SetColor(SunColorId, Color.Lerp(look.SunColor, new Color(1f, 0.93f, 0.62f), 0.55f));      // 圆盘比光的颜色更暖一点，在浅蓝的天上才看得清
                sky.SetFloat(SunAmountId, look.SunDisc);
                sky.SetFloat(FlashId, flash);
            }

            // ---- 光照和雾 ----
            float lightFlash = quality.LightningLight ? flash : 0f;
            if (sun != null)
            {
                sun.color = Color.Lerp(look.SunColor, new Color(0.9f, 0.94f, 1f), lightFlash * 0.7f);
                sun.intensity = look.SunIntensity + lightFlash * 1.1f;
                sun.shadowStrength = look.ShadowStrength;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.AmbientSky + Color.white * (lightFlash * 0.25f);
            RenderSettings.ambientEquatorColor = look.AmbientEquator + Color.white * (lightFlash * 0.2f);
            RenderSettings.ambientGroundColor = look.AmbientGround + Color.white * (lightFlash * 0.1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(look.FogColor, Color.white, flash * 0.35f);
            RenderSettings.fogStartDistance = look.FogStart * FogDistanceScale;
            RenderSettings.fogEndDistance = look.FogEnd * FogDistanceScale;

            // ---- 地面湿润 ----
            float wet = quality.WetGround ? look.Wetness : 0f;
            Shader.SetGlobalFloat(WetnessGlobalId, wet);      // 以后自写的地面着色器可以直接读这个全局量
            for (int i = 0; i < wetMaterials.Count; i++)
            {
                WetMaterial w = wetMaterials[i];
                Color c = w.Color * Mathf.Lerp(1f, 0.8f, wet);
                c.a = w.Color.a;
                w.Material.color = c;
                if (w.HasGloss) w.Material.SetFloat(GlossinessId, Mathf.Lerp(w.Glossiness, Mathf.Max(w.Glossiness, 0.72f), wet));
            }

            if (water != null)
            {
                Color tint = Color.Lerp(look.WaterTint, Color.white, flash * 0.5f);
                if (lowPolyWater)
                {
                    water.SetColor(ColorId, Tinted(waterShallow, tint));
                    if (water.HasProperty(LowPolyDeepColorId)) water.SetColor(LowPolyDeepColorId, Tinted(waterDeep, tint));
                    water.SetColor(LowPolyShoreColorId, Tinted(waterFoam, Color.Lerp(tint, Color.white, 0.5f)));
                }
                else
                {
                    water.SetColor(DeepId, Tinted(waterDeep, tint));
                    water.SetColor(ShallowId, Tinted(waterShallow, tint));
                    water.SetColor(FoamId, Tinted(waterFoam, Color.Lerp(tint, Color.white, 0.5f)));
                    if (water.HasProperty(SunDirId)) water.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                    if (water.HasProperty(WaterSkyColorId)) water.SetColor(WaterSkyColorId, look.SkyHorizon);
                }
            }

            UpdateRain(look, camera, dt);
            UpdateRainbow(look, sunDir);

            if (audio != null)
            {
                if (Muted) audio.SetWeather(0f, 0f, 0f, 0f, 0f);
                else audio.SetWeather(look.RainLightVolume, look.RainHeavyVolume, look.BirdsVolume * 0.7f, look.WindVolume, look.RainAmount);
            }
        }

        static Color Tinted(Color c, Color tint) => new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);

        /// <summary>销毁所有物体，把天空盒、地面材质、海面颜色还原。</summary>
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
            for (int i = 0; i < wetMaterials.Count; i++)
            {
                WetMaterial w = wetMaterials[i];
                if (w.Material == null) continue;
                w.Material.color = w.Color;
                if (w.HasGloss) w.Material.SetFloat(GlossinessId, w.Glossiness);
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
                    water.SetColor(ShallowId, waterShallow);
                    water.SetColor(FoamId, waterFoam);
                }
            }
            Shader.SetGlobalFloat(WetnessGlobalId, 0f);
            if (audio != null) audio.SetWeather(0f, 0f, 0f, 0f, 0f);
            if (root != null) UnityEngine.Object.Destroy(root);
        }

        // ------------------------------------------------------------ 画质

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
            if (splash != null)
            {
                ParticleSystem.MainModule main = splash.main;
                main.maxParticles = Mathf.Max(1, quality.SplashMaxParticles);
                if (!quality.Splash) splash.Clear();
            }
        }

        // ------------------------------------------------------------ 雨和水花

        ParticleSystem BuildRain(Material material)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(root.transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);      // 发射面朝下（Box 的 xy 面水平铺开）
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;      // 镜头移动时已落下的雨不跟着平移
            main.startLifetime = 1f;                                          // 每帧按镜头高度重算，保证落到地面
            main.startSpeed = 0f;                                             // 速度全由下面的 velocityOverLifetime 给
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.55f), new Color(1f, 1f, 1f, 1f));
            main.gravityModifier = 0f;
            main.maxParticles = 2600;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 32f, 0.1f);
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0f;
            velocity.y = -RainFallSpeed;
            velocity.z = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;         // 沿速度方向拉长成雨丝
            renderer.lengthScale = 2f;
            renderer.velocityScale = 0.07f;                                   // 17 米/秒 → 大约 1.2 米长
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
            main.startLifetime = 0.4f;
            main.startSpeed = 0f;
            main.startSize = 0.4f;
            main.gravityModifier = 0f;
            main.maxParticles = 160;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;                                         // 位置要贴地，由脚本逐个发射
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 4;
            sheet.numTilesY = 1;
            sheet.cycleCount = 1;                                             // 生命期内 4 帧从头播到尾
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;   // 平躺在地上的圈
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void UpdateRain(WeatherLook look, Camera camera, float dt)
        {
            if (camera == null) return;
            Transform cam = camera.transform;
            Vector3 forward = cam.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            // 雨区的中心放在镜头前方一点（第三人称镜头看的是前面的角色）
            Vector3 center = cam.position + forward * (quality.RainBoxRadius * 0.55f);

            if (rain != null)
            {
                float top = cam.position.y + RainAbove;
                rain.transform.position = new Vector3(center.x, top, center.z);
                // 寿命按“从发射面落到地面以下一点”算，镜头抬高时雨照样落到地上；太高时封顶，免得粒子数不够用
                ParticleSystem.MainModule main = rain.main;
                main.startLifetime = Mathf.Clamp((top - (DefaultGroundY - 0.6f)) / RainFallSpeed, 0.4f, 1.6f);
                ParticleSystem.EmissionModule emission = rain.emission;
                emission.rateOverTime = quality.RainRate * look.RainAmount;
                ParticleSystem.VelocityOverLifetimeModule velocity = rain.velocityOverLifetime;
                velocity.x = look.Wind * 4.5f * 0.8f;                        // 风把雨吹斜（方向和云的滚动方向一致）
                velocity.y = -RainFallSpeed;
                velocity.z = look.Wind * 4.5f * 0.6f;
            }

            if (splash != null && quality.Splash && look.SplashAmount > 0.01f)
            {
                splashDebt += quality.SplashRate * look.SplashAmount * dt;
                int count = Mathf.Min((int)splashDebt, 24);
                splashDebt -= (int)splashDebt;
                float radius = quality.RainBoxRadius * 0.65f;      // 水花集中在镜头前面看得见的一片
                for (int i = 0; i < count; i++)
                {
                    // 这里用引擎的随机数没问题：水花只是画面，不影响规则。
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
                    Vector3 p = new Vector3(center.x + offset.x, 0f, center.z + offset.y);
                    p.y = (GroundHeightAt != null ? GroundHeightAt(p) : DefaultGroundY) + 0.04f;
                    var emit = new ParticleSystem.EmitParams
                    {
                        position = p,
                        startSize = UnityEngine.Random.Range(0.5f, 0.9f),
                        startColor = new Color(1f, 1f, 1f, UnityEngine.Random.Range(0.7f, 1f))
                    };
                    splash.Emit(emit, 1);
                }
            }
            else
            {
                splashDebt = 0f;
            }
        }

        // ------------------------------------------------------------ 彩虹

        GameObject BuildRainbow(Material material)
        {
            var go = new GameObject("Rainbow");
            go.transform.SetParent(root.transform, false);
            // 一块宽 2、高 1 的四边形，底边中点在原点，UV 铺满（着色器按这个比例画半圆弧）。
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
            bool show = quality.Rainbow && look.RainbowAlpha > 0.01f;
            if (rainbow.activeSelf != show) rainbow.SetActive(show);
            if (!show) return;
            // 彩虹总在太阳的对面：从岛中心朝背离太阳的水平方向推出去，立在海面上，正面朝着岛。
            Vector3 away = new Vector3(-sunDir.x, 0f, -sunDir.z);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
            Vector3 position = IslandCenter + away * RainbowDistance;
            position.y = SeaLevel;
            rainbow.transform.position = position;
            rainbow.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            rainbowMaterial.SetFloat(AlphaId, look.RainbowAlpha);
        }

        // ------------------------------------------------------------ 雷电

        void UpdateThunder(int frame, PartyWeatherSegment[] schedule, int lockKind, float dt)
        {
            if (lastFrame == int.MinValue)
            {
                // 刚创建（比如中途加入）：如果最近一次雷的闪光已过、雷声还没到，把雷声补上；闪光不补。
                int last = PartyWeather.LastThunderFrame(frame);
                ThunderStrike recent = PartyWeather.ThunderAt(last, schedule, lockKind);
                int delay = PartyWeather.ThunderDelayFrames(recent.DistancePermil);
                if (recent.Strike && last < frame && frame - last < delay) QueueThunder(recent, (delay - (frame - last)) / (float)PartyWeather.FramesPerSecond);
                lastFrame = frame - 1;
            }
            // 帧号倒退（回放拖动）或者一下跳了很多帧（追帧、截图预览偏移）时不补播，只看最近的 2 秒。
            if (frame < lastFrame) lastFrame = frame - 1;
            int from = Mathf.Max(lastFrame + 1, frame - 60);
            for (int f = from; f <= frame; f++)
            {
                ThunderStrike strike = PartyWeather.ThunderAt(f, schedule, lockKind);
                if (!strike.Strike) continue;
                flashStrength = strike.IntensityPermil / 1000f;
                flashTimer = (frame - f) / (float)PartyWeather.FramesPerSecond - dt;      // 下面马上会加回 dt：打雷的那个渲染帧正好是最亮的
                float delaySeconds = PartyWeather.ThunderDelayFrames(strike.DistancePermil) / (float)PartyWeather.FramesPerSecond;
                QueueThunder(strike, Mathf.Max(0f, delaySeconds - Mathf.Max(0f, flashTimer)));     // 雷声在闪光之后 0.5~2 秒
            }
            lastFrame = frame;

            // 闪光：主闪之后 0.14 秒再补一下弱的（闪电常见的“连闪”），各自快速衰减。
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
            // 近的用带“咔嚓”的近雷，远的用只有滚动声的远雷；越远越轻。
            int variant = strike.DistancePermil < 334 ? 0 : (strike.DistancePermil < 667 ? 1 : 2);
            float volume = Mathf.Lerp(0.45f, 1f, strike.IntensityPermil / 1000f);
            pendingThunder.Add(new PendingThunder { Delay = delaySeconds, Variant = variant, Volume = volume });
        }
    }
}
