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
        void BuildArenaProps()
        {
            var crownGo = new GameObject("arena-star-crown");
            crownGo.transform.SetParent(root, false);
            crownVisual = crownGo.transform;
            GameObject baseBand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(baseBand.GetComponent<Collider>());
            baseBand.transform.SetParent(crownVisual, false);
            baseBand.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            baseBand.transform.localScale = new Vector3(0.68f, 0.11f, 0.68f);
            baseBand.GetComponent<Renderer>().sharedMaterial = assets.GetMaterial("gold");
            for (int p = 0; p < 5; p++)
            {
                float ang = p * Mathf.PI * 2f / 5f;
                var peak = new GameObject("peak-" + p);
                peak.transform.SetParent(crownVisual, false);
                peak.transform.localPosition = new Vector3(Mathf.Sin(ang) * 0.27f, 0.16f, Mathf.Cos(ang) * 0.27f);
                peak.AddComponent<MeshFilter>().sharedMesh = ParkMeshes.Cone(0.11f, 0.02f, 0.26f, 8);
                peak.AddComponent<MeshRenderer>().sharedMaterial = assets.GetMaterial("gold");
            }
            GameObject crownGem = MeshObject("crown-gem", PartyMeshes.Box(new Vector3(0.16f, 0.16f, 0.16f)), new Vector3(0f, 0.24f, 0f), "coral", false);
            crownGem.transform.SetParent(crownVisual, false);
            crownGem.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            crownGo.SetActive(false);

            GameObject ring = MeshObject("crown-ring", PartyMeshes.Quad(), Vector3.zero, "ring", false);
            crownRing = ring.transform;
            crownRing.localScale = Vector3.one * 1.9f;
            crownRingMat = ring.GetComponent<Renderer>().material;
            crownRingMat.color = new Color(1f, 0.82f, 0.18f, 0.72f);
            ring.SetActive(false);

            var board = new GameObject("arena-turf-board");
            board.transform.SetParent(root, false);
            turfBoardRoot = board.transform;
            Material whiteMat = assets.GetMaterial("white");
            for (int i = 0; i < PartySim.TurfCount; i++)
            {
                int col = i % PartySim.TurfCols;
                int row = i / PartySim.TurfCols;
                GameObject tile = MeshObject("turf-tile-" + i, PartyMeshes.Box(new Vector3(1.84f, 0.03f, 1.84f)),
                    new Vector3(5f + col * 2f, 0.038f, -11f + row * 2f), "white", true);
                tile.transform.SetParent(turfBoardRoot, false);
                Renderer r = tile.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var mat = whiteMat != null ? new Material(whiteMat) : new Material(Shader.Find("Standard"));
                mat.color = new Color(0.95f, 0.92f, 0.84f, 1f);
                r.sharedMaterial = mat;
                turfTiles[i] = tile.transform;
                turfTileMats[i] = mat;
            }
            board.SetActive(false);
        }

        void TriggerTurfFlipVisual(int tileIdx)
        {
            if (tileIdx >= 0 && tileIdx < PartySim.TurfCount) turfBounce[tileIdx] = 1f;
        }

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
            for (int i = 0; i < platforms.Count; i++)
            {
                Vector3 p = platformPositions[i].Sample(alpha) + new Vector3(platforms[i].localScale.x * 0.5f, 0f, platforms[i].localScale.z * 0.5f);
                if (i == 0 && p.y < -0.485f) p.y = -0.485f;
                platforms[i].localPosition = p;
            }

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

            if (crownVisual != null)
            {
                bool showCrown = sim.CurrentMode == PartyMiniGameMode.CrownHold && sim.Phase == PartyGamePhase.Playing;
                if (crownVisual.gameObject.activeSelf != showCrown) crownVisual.gameObject.SetActive(showCrown);
                if (crownRing != null)
                {
                    bool showRing = showCrown && sim.CrownHolderId == 0;
                    if (crownRing.gameObject.activeSelf != showRing) crownRing.gameObject.SetActive(showRing);
                }
                if (showCrown)
                {
                    Vector3 crownPos;
                    if (sim.CrownHolderId != 0 && actors.TryGetValue(sim.CrownHolderId, out Actor holderActor))
                    {
                        crownPos = holderActor.Root.localPosition + holderActor.Facing * Vector3.forward * 0.14f + Vector3.up * (1.68f + Mathf.Sin(Time.time * 5.2f) * 0.05f);
                        crownVisual.localScale = Vector3.one * 0.58f;
                    }
                    else
                    {
                        crownPos = new Vector3(sim.CrownX.ToFloat(), 0.72f + Mathf.Sin(Time.time * 3.6f) * 0.14f, sim.CrownZ.ToFloat());
                        crownVisual.localScale = Vector3.one;
                        if (crownRing != null) crownRing.localPosition = new Vector3(crownPos.x, 0.05f, crownPos.z);
                    }
                    crownVisual.localPosition = crownPos;
                    crownVisual.Rotate(0f, 180f * deltaTime, 0f, Space.World);
                }
            }

            if (turfBoardRoot != null)
            {
                bool showTurf = sim.CurrentMode == PartyMiniGameMode.ColorTurf &&
                                (sim.Phase == PartyGamePhase.Playing || sim.Phase == PartyGamePhase.Results);
                if (turfBoardRoot.gameObject.activeSelf != showTurf) turfBoardRoot.gameObject.SetActive(showTurf);
                if (showTurf)
                {
                    var neutralColor = new Color(0.95f, 0.92f, 0.84f, 1f);
                    for (int i = 0; i < PartySim.TurfCount; i++)
                    {
                        int owner = sim.GetTurfOwner(i);
                        Color c = owner == 0 ? neutralColor : Color.Lerp(ColorFor(owner), Color.white, 0.18f);
                        if (turfTileMats[i] != null && turfTileMats[i].color != c) turfTileMats[i].color = c;
                        if (turfBounce[i] > 0f) turfBounce[i] = Mathf.MoveTowards(turfBounce[i], 0f, deltaTime * 4.5f);
                        if (turfTiles[i] != null)
                        {
                            float s = 1f + Mathf.Sin(turfBounce[i] * Mathf.PI) * 0.16f;
                            turfTiles[i].localScale = new Vector3(s, 1f + turfBounce[i] * 0.5f, s);
                        }
                    }
                }
            }
        }
    }
}
