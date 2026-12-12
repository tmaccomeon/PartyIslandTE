using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public sealed partial class PartyWorldView
    {
        Light sun;
        float renderAlpha;
        Vector3[] groundMin, groundMax;

        /// <summary>天气的画面和声音（天空、光、雾、雨、彩虹、雷电）。只读帧号，不影响规则。</summary>
        public WeatherView Weather { get; private set; }

        void BuildWeather()
        {
            Weather = new WeatherView(root, assets, sun, Audio) { GroundHeightAt = GroundHeight };
        }

        /// <summary>每个渲染帧：按当前世界帧号算天气并更新画面。时间表来自规则配置（登录时已校验各端哈希一致）。</summary>
        void RenderWeather(float alpha, float deltaTime)
        {
            if (Weather == null) return;
            Weather.QualityLevel = PartySettings.Quality;
            Weather.FlashScale = PartySettings.Shake ? 1f : 0.35f;      // 关了“镜头震动”的人多半也不喜欢强闪
            Weather.Muted = MuteWorld;
            Weather.Update(client.Sync.World.Frame, alpha, sim.Config.WeatherSchedule, PartyWeatherSource.LockFor(sim), Camera, deltaTime);
            if (PostProcess != null)
            {
                TimeOfDayLook tl = Weather.TimeLook;
                WeatherLook wl = Weather.Look;
                PostProcess.QualityLevel = PartySettings.Quality;
                PostProcess.Enabled = true;
                float bloom = Mathf.Lerp(0.32f, 0.50f, tl.Sunset) + tl.Night * 0.42f;
                float thresh = Mathf.Lerp(0.96f, 0.88f, tl.Sunset) - tl.Night * 0.16f - wl.RainAmount * 0.04f;
                PostProcess.BloomIntensity = Mathf.Clamp(bloom, 0.20f, 0.82f);
                PostProcess.BloomThreshold = Mathf.Clamp(thresh, 0.72f, 1.02f);
                PostProcess.Vibrance = Mathf.Lerp(0.15f, 0.09f, wl.Wetness * 0.55f + tl.Night * 0.25f);
                PostProcess.WarmLift = Color.Lerp(
                    Color.Lerp(new Color(1.03f, 1.01f, 0.98f, 1f), new Color(1.06f, 0.98f, 0.92f, 1f), tl.Sunset),
                    new Color(0.97f, 0.99f, 1.04f, 1f),
                    tl.Night * 0.85f);
                PostProcess.ShadowGrade = Color.Lerp(
                    Color.Lerp(new Color(0.96f, 0.97f, 1.03f, 1f), new Color(1.01f, 0.95f, 1.02f, 1f), tl.Sunset),
                    new Color(0.92f, 0.94f, 1.04f, 1f),
                    tl.Night);
                PostProcess.Vignette = Mathf.Lerp(0.11f, 0.20f, tl.Night * 0.7f + wl.RainAmount * 0.35f);
                PostProcess.PhotoWarmth = PhotoCameraActive ? 0.22f : 0f;
            }
        }

        /// <summary>
        /// 某个水平位置上最高的地面（地形块的顶面）；不在任何地形块上就是海面。只给水花定高度用。
        /// 用的是 PartyLevel 的同一份地形数据，只读。
        /// </summary>
        float GroundHeight(Vector3 p)
        {
            if (groundMin == null)
            {
                int n1 = PartyLevel.Blocks.Length;
                int n2 = PartyParkLevel.Blocks.Length;
                var mins = new System.Collections.Generic.List<Vector3>(n1 + n2);
                var maxs = new System.Collections.Generic.List<Vector3>(n1 + n2);
                for (int i = 0; i < n1; i++)
                {
                    mins.Add(PartyLevel.Blocks[i].Box.Min.ToVector3());
                    maxs.Add(PartyLevel.Blocks[i].Box.Max.ToVector3());
                }
                for (int i = 0; i < n2; i++)
                {
                    ParkBlockKind k = PartyParkLevel.Blocks[i].Kind;
                    if (k == ParkBlockKind.Rail || k == ParkBlockKind.Frame || k == ParkBlockKind.Roof) continue;
                    mins.Add(PartyParkLevel.Blocks[i].Box.Min.ToVector3());
                    maxs.Add(PartyParkLevel.Blocks[i].Box.Max.ToVector3());
                }
                groundMin = mins.ToArray();
                groundMax = maxs.ToArray();
            }
            float best = -3.1f;
            for (int i = 0; i < groundMin.Length; i++)
            {
                if (p.x < groundMin[i].x || p.x > groundMax[i].x || p.z < groundMin[i].z || p.z > groundMax[i].z) continue;
                if (groundMax[i].y > best) best = groundMax[i].y;
            }
            return best;
        }
    }
}
