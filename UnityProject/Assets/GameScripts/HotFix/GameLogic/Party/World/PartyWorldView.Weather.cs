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
