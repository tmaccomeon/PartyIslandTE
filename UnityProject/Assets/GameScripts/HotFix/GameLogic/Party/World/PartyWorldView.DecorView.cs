using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public sealed partial class PartyWorldView
    {
        /// <summary>每个渲染帧：装饰物的动效——花草被角色碰得晃、气球漂、天空慢慢转。</summary>
        void RenderDecor(float deltaTime)
        {
            for (int i = 0; i < swayers.Count; i++)
            {
                Vector3 p = swayers[i].localPosition;
                Vector2 state = swayState[i];
                foreach (Actor actor in actors.Values)
                {
                    if (!actor.IsPlayer) continue;
                    float dx = p.x - actor.LastShown.x, dz = p.z - actor.LastShown.z;
                    float sqr = dx * dx + dz * dz;
                    if (sqr > 0.7f || Mathf.Abs(actor.LastShown.y - p.y) > 0.6f) continue;
                    float push = (0.7f - sqr) * 260f * deltaTime;
                    state.y += push;
                }
                state.y += -state.x * 90f * deltaTime - state.y * 5f * deltaTime;
                state.x += state.y * deltaTime;
                state.x = Mathf.Clamp(state.x, -0.6f, 0.6f);
                swayState[i] = state;
                float wind = Mathf.Sin(Time.time * 1.3f + p.x * 0.7f + p.z * 0.4f) * 3f;
                Vector3 euler = swayers[i].localEulerAngles;
                swayers[i].localRotation = Quaternion.Euler(state.x * 45f + wind, euler.y, wind * 0.6f);
            }

            // 天空（云）慢慢转：角度由世界帧号算出，各端看到的一样。太阳圆盘不跟着转，始终在主光的反方向。
            double skySeconds = (client.Sync.World.Frame + PartyWeatherSource.PreviewFrameOffset + (double)Mathf.Clamp01(renderAlpha)) / PartyWeather.FramesPerSecond;
            skyRotation = (float)((skySeconds * 0.6) % 360.0);
            if (skyRotation < 0f) skyRotation += 360f;
            if (RenderSettings.skybox != null) RenderSettings.skybox.SetFloat("_Rotation", skyRotation);
            for (int i = 0; i < balloons.Count; i++)
            {
                if (balloons[i] == null) continue;
                Vector3 p = balloons[i].localPosition;
                float baseY = i < balloonBaseY.Count ? balloonBaseY[i] : p.y;
                p.y = baseY + Mathf.Sin(Time.time * 1.15f + i * 1.7f) * 0.14f;
                balloons[i].localPosition = p;
            }
        }
    }
}
