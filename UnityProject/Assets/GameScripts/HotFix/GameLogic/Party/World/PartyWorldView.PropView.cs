using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 机关和可动物体的表现：移动平台（渡船、电梯）、弹簧板、传送带、金币。
    /// 每个逻辑帧在 CaptureProps 记录位置，每个渲染帧在 RenderProps 插值和动效。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        /// <summary>每个逻辑帧：平台位置和金币列表跟着逻辑走。</summary>
        void CaptureProps(bool snap)
        {
            IReadOnlyList<FixPlatform> logicPlatforms = sim.Physics.Platforms;
            for (int i = 0; i < logicPlatforms.Count; i++)
            {
                InterpolatedVector3 p = platformPositions[i];
                if (snap) p.Reset(logicPlatforms[i].Current.ToVector3());
                else p.Push(logicPlatforms[i].Current.ToVector3());
                platformPositions[i] = p;
            }

            scratch.Clear();
            foreach (int id in coins.Keys) scratch.Add(id);
            IReadOnlyList<PartyCoin> logicCoins = sim.Coins;
            for (int i = 0; i < logicCoins.Count; i++)
            {
                if (coins.ContainsKey(logicCoins[i].Id)) { scratch.Remove(logicCoins[i].Id); continue; }
                Transform coin = Spawn("coin-gold", new Vector3(logicCoins[i].X.ToFloat(), 0.5f, logicCoins[i].Z.ToFloat()), logicCoins[i].Id * 40f, 1.4f);
                GameObject coinGlow = MeshObject("coin-glow", PartyMeshes.Quad(), Vector3.zero, "glow", false);
                coinGlow.transform.SetParent(coin, false);
                coinGlow.transform.localPosition = new Vector3(0f, -0.2f, 0f);
                coinGlow.transform.localScale = Vector3.one * 0.9f;
                coinGlow.GetComponent<Renderer>().material.SetColor("_TintColor", new Color(1f, 0.8f, 0.2f, 0.35f));
                coins.Add(logicCoins[i].Id, coin);
            }
            for (int i = 0; i < scratch.Count; i++)
            {
                Object.Destroy(coins[scratch[i]].gameObject);
                coins.Remove(scratch[i]);
            }
        }

        /// <summary>每个渲染帧：平台插值、弹簧弹跳、传送带滚动、金币旋转。</summary>
        void RenderProps(float alpha, float deltaTime)
        {
            for (int i = 0; i < platforms.Count; i++) platforms[i].localPosition = platformPositions[i].Sample(alpha) + new Vector3(platforms[i].localScale.x * 0.5f, 0f, platforms[i].localScale.z * 0.5f);

            for (int i = 0; i < springs.Count; i++)
            {
                springKick[i] = Mathf.MoveTowards(springKick[i], 0f, deltaTime * 2.6f);
                float k = springKick[i];
                // 待机时轻微呼吸；被踩中时先压扁再弹高
                float breathe = 1f + Mathf.Sin(Time.time * 2.4f + i) * 0.05f;
                float kick = k > 0.75f ? -0.45f * (1f - (k - 0.75f) / 0.25f) - 0.0f : Mathf.Sin(k / 0.75f * Mathf.PI) * 0.95f;
                if (k > 0.75f) kick = -0.45f * Mathf.Sin((1f - k) / 0.25f * Mathf.PI * 0.5f);
                springs[i].localScale = new Vector3(1.7f * (1f - kick * 0.15f), 1.7f * breathe * (1f + kick), 1.7f * (1f - kick * 0.15f));
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f + i);
                springHalos[i].localScale = Vector3.one * (2.2f + pulse * 0.5f + k * 1.5f);
            }

            if (conveyorMaterial != null)
            {
                Vector2 offset = conveyorMaterial.mainTextureOffset;
                offset.y = (offset.y - conveyorSpeed * deltaTime) % 1f;
                conveyorMaterial.mainTextureOffset = offset;
                for (int i = 0; i < rollers.Count; i++) rollers[i].Rotate(0f, conveyorSpeed * 2f / 0.18f * Mathf.Rad2Deg * deltaTime, 0f, Space.Self);
            }
            if (westConveyorMaterial != null)
            {
                Vector2 offset = westConveyorMaterial.mainTextureOffset;
                offset.y = (offset.y - 2f * deltaTime) % 1f;
                westConveyorMaterial.mainTextureOffset = offset;
            }

            foreach (KeyValuePair<int, Transform> pair in coins)
            {
                pair.Value.Rotate(0f, 220f * deltaTime, 0f, Space.World);
                Vector3 p = pair.Value.localPosition;
                p.y = 0.45f + Mathf.Sin(Time.time * 3f + pair.Key) * 0.12f;
                pair.Value.localPosition = p;
            }
        }
    }
}
