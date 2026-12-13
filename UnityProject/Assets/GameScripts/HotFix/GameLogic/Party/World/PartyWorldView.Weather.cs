using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public sealed partial class PartyWorldView
    {
        Light sun;
        float renderAlpha;
        Vector3[] groundMin, groundMax;
        readonly System.Collections.Generic.List<int> parkShelterIndices = new System.Collections.Generic.List<int>();
        readonly System.Collections.Generic.List<int> parkShelterGroups = new System.Collections.Generic.List<int>();

        /// <summary>天气的画面和声音（天空、光、雾、雨、彩虹、雷电）。只读帧号，不影响规则。</summary>
        public WeatherView Weather { get; private set; }

        void BuildWeather()
        {
            Weather = new WeatherView(root, assets, sun, Audio) { GroundHeightAt = GroundHeight };
            // 室内避雨区 0：6 号岛梦幻家园小屋（40.75..53.25, -43.25..-30.75）
            Weather.Shelters.Add(new WeatherView.WeatherShelter
            {
                MinX = 40.75f, MaxX = 53.25f, MinZ = -43.25f, MaxZ = -30.75f, RoofY = 3.65f, ClipAbove = false
            });
            parkShelterIndices.Clear();
            parkShelterGroups.Clear();
            for (int i = 0; i < PartyParkLevel.Blocks.Length; i++)
            {
                ParkBlock b = PartyParkLevel.Blocks[i];
                if (b.Kind != ParkBlockKind.Roof) continue;
                parkShelterIndices.Add(Weather.Shelters.Count);
                parkShelterGroups.Add(b.Group);
                Weather.Shelters.Add(new WeatherView.WeatherShelter
                {
                    MinX = b.Box.Min.X.ToFloat() - 0.15f,
                    MaxX = b.Box.Max.X.ToFloat() + 0.15f,
                    MinZ = b.Box.Min.Z.ToFloat() - 0.15f,
                    MaxZ = b.Box.Max.Z.ToFloat() + 0.15f,
                    RoofY = b.Box.Max.Y.ToFloat() + 0.15f,
                    ClipAbove = false
                });
            }
        }

        /// <summary>每个渲染帧：按当前世界帧号算天气并更新画面。时间表来自规则配置（登录时已校验各端哈希一致）。</summary>
        void RenderWeather(float alpha, float deltaTime)
        {
            if (Weather == null) return;
            bool hasMe = TryGetActorPosition(client.PlayerId, out Vector3 focus);
            if (Weather.Shelters.Count > 0)
            {
                WeatherView.WeatherShelter s0 = Weather.Shelters[0];
                bool insideHome = hasMe && focus.x >= 40.8f && focus.x <= 53.2f && focus.z >= -43.2f && focus.z <= -30.8f && focus.y < 3.6f;
                s0.ClipAbove = HomeCameraActive || IsHomeIndoorCutaway || insideHome;
                Weather.Shelters[0] = s0;

                int indoor = hasMe && parkOccluders != null ? ParkOcclusionMath.IndoorGroup(parkOccluders, focus.x, focus.y + 0.8f, focus.z) : -1;
                for (int i = 0; i < parkShelterIndices.Count; i++)
                {
                    int idx = parkShelterIndices[i];
                    int grp = parkShelterGroups[i];
                    WeatherView.WeatherShelter sp = Weather.Shelters[idx];
                    sp.ClipAbove = (indoor == grp) || IsParkRoofFaded(grp);
                    Weather.Shelters[idx] = sp;
                }
            }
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
                int n3 = PartyArchipelagoLevel.Blocks.Length;
                var mins = new System.Collections.Generic.List<Vector3>(n1 + n2 + n3);
                var maxs = new System.Collections.Generic.List<Vector3>(n1 + n2 + n3);
                for (int i = 0; i < n1; i++)
                {
                    PartyBlockKind k = PartyLevel.Blocks[i].Kind;
                    if (k == PartyBlockKind.Tree || k == PartyBlockKind.Fence) continue;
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
                for (int i = 0; i < n3; i++)
                {
                    ArchipelagoBlockKind k = PartyArchipelagoLevel.Blocks[i].Kind;
                    if (k == ArchipelagoBlockKind.Rail || k == ArchipelagoBlockKind.PropSolid) continue;
                    mins.Add(PartyArchipelagoLevel.Blocks[i].Box.Min.ToVector3());
                    maxs.Add(PartyArchipelagoLevel.Blocks[i].Box.Max.ToVector3());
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
