using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 群岛扩建视觉搭建：西侧“阳光海滨嘉年华岛”与北侧“天空浮岛与热气球观景港”。
    /// 所有可站立碰撞均严格对齐 PartyArchipelagoLevel，水体/瀑布/热带植物仅做表现增强。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        Transform archipelagoRoot;
        Material westConveyorMaterial;
        Material beachLagoonMat;

        void BuildArchipelago()
        {
            archipelagoRoot = new GameObject("Archipelago").transform;
            archipelagoRoot.SetParent(root, false);

            // 主城西路延拓至西桥口（避开 (-15, 1) 树，且不与 path-west 重叠）
            Decal("path-west-bridge", -16.0f, -1.6f, -9.82f, 0.2f, "path");

            BuildArchipelagoBlocks();
            BuildWestBeachCarnival();
            BuildNorthSkyHarbor();
            BuildSouthMallIsland();
            BuildHomeIsland();
            BuildSprintTrackIsland();
            BuildDrivingIsland();
            BuildRainbowPiano();
        }

        GameObject ArchMesh(string name, Mesh mesh, Vector3 pos, string matName, float yaw = 0f, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(archipelagoRoot, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            Material m = assets.GetMaterial(matName);
            r.sharedMaterial = m != null ? m : assets.GetMaterial("white");
            if (!shadows)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        void SandIsland(Vector3 min, Vector3 max, string topMat = "sand", float lipMinX = 0.25f, float lipMaxX = 0.25f, float lipMinZ = 0.25f, float lipMaxZ = 0.25f, float topLift = 0f)
        {
            Vector3 size = max - min;
            var center = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
            float turfCenterX = ((min.x - lipMinX) + (max.x + lipMaxX)) * 0.5f;
            float turfCenterZ = ((min.z - lipMinZ) + (max.z + lipMaxZ)) * 0.5f;
            float turfSizeX = size.x + lipMinX + lipMaxX;
            float turfSizeZ = size.z + lipMinZ + lipMaxZ;
            ArchMesh("arch-top", PartyMeshes.Box(new Vector3(turfSizeX, 0.36f, turfSizeZ), 3f), new Vector3(turfCenterX, max.y - 0.18f + topLift, turfCenterZ), topMat);
            ArchMesh("arch-cliff", PartyMeshes.Frustum(new Vector3(size.x + 0.05f, 2.5f, size.z + 0.05f), new Vector2(0.92f, 0.88f)), center + Vector3.up * (max.y - 1.6f), "dirt");
            ArchMesh("arch-root", PartyMeshes.Frustum(new Vector3(size.x * 0.88f, 2.4f, size.z * 0.85f), new Vector2(0.58f, 0.54f)), center + Vector3.up * (max.y - 4.1f), "stone");
        }

        void SkyFloatingIsland(Vector3 min, Vector3 max)
        {
            Vector3 size = max - min;
            var center = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
            ArchMesh("sky-turf", PartyMeshes.Box(new Vector3(size.x + 0.12f, 0.38f, size.z + 0.12f), 3f), center + Vector3.up * (max.y - 0.19f), "grass");
            ArchMesh("sky-earth", PartyMeshes.Box(new Vector3(size.x, size.y - 0.38f, size.z), 3f), center + Vector3.up * (min.y + (size.y - 0.38f) * 0.5f), "dirt");
            // 倒锥岩石底盘：悬空感明确，正下方投影落在开阔深蓝海面上
            ArchMesh("sky-belly", PartyMeshes.Frustum(new Vector3(size.x * 0.90f, 3.6f, size.z * 0.90f), new Vector2(0.18f, 0.18f)), center + Vector3.up * (min.y - 1.8f), "stone");
            if (size.x > 10f)
            {
                float sx = size.x * 0.32f, sz = size.z * 0.32f;
                for (int c = 0; c < 4; c++)
                {
                    float ox = (c % 2 == 0 ? -sx : sx), oz = (c < 2 ? -sz : sz);
                    ArchMesh("sky-spire-" + c, PartyMeshes.Frustum(new Vector3(4.2f, 2.5f, 4.2f), new Vector2(0.14f, 0.14f)),
                        new Vector3(center.x + ox, min.y - 1.25f, center.z + oz), c % 2 == 0 ? "dirt" : "stone");
                }
            }
        }

        void SpawnPalm(Vector3 pos, float yaw, float height = 4.5f, float lean = 0.8f)
        {
            string palmKey = ((int)Mathf.Abs(pos.x + pos.z) % 2 == 0) ? "opt_palm_a" : "opt_palm_b";
            Transform optPalm = SpawnFit(palmKey, pos, yaw, new Vector3(height * 0.78f, height, height * 0.78f));
            if (optPalm != null)
            {
                optPalm.SetParent(archipelagoRoot, true);
                ApplyFoliageWind(optPalm, 0.09f, 1.75f);
                RegisterInteractiveProp(InteractKind.PropHarvestTree, "摇椰树", "海滨椰子树", pos, optPalm, 2.6f, 2.5f);
                return;
            }
            var holder = new GameObject("palm-tree").transform;
            holder.SetParent(archipelagoRoot, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject trunk = ArchMesh("trunk", ParkMeshes.PalmTrunk(height, lean), Vector3.zero, "wood");
            trunk.transform.SetParent(holder, false);
            GameObject crown = ArchMesh("crown", ParkMeshes.PalmCrown(height, lean), Vector3.zero, "grass");
            crown.transform.SetParent(holder, false);
            ApplyFoliageWind(crown.transform, 0.11f, 1.85f);
            RegisterInteractiveProp(InteractKind.PropHarvestTree, "摇椰树", "海滨椰子树", pos, holder, 2.6f, 2.5f);
        }

        void SpawnParasol(Vector3 pos, float yaw, string colorMat)
        {
            var holder = new GameObject("beach-parasol").transform;
            holder.SetParent(archipelagoRoot, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject pole = ArchMesh("pole", ParkMeshes.Cone(0.055f, 0.045f, 2.25f, 8), Vector3.zero, "white");
            pole.transform.SetParent(holder, false);
            GameObject canopy = ArchMesh("canopy", ParkMeshes.BeachParasolCanopy(1.5f, 0.52f, 10), new Vector3(0f, 1.95f, 0f), colorMat);
            canopy.transform.SetParent(holder, false);
            GameObject towel = ArchMesh("towel", PartyMeshes.Box(new Vector3(1.1f, 0.04f, 2.1f), 1f), new Vector3(0.65f, 0.02f, 0.2f), colorMat == "coral" ? "gold" : "mint", 0f, false);
            towel.transform.SetParent(holder, false);
            Vector3 towelWorld = holder.TransformPoint(new Vector3(0.65f, 0f, 0.2f));
            RegisterInteractiveProp(InteractKind.PropBeachTowel, "躺下", "沙滩躺巾", new Vector3(towelWorld.x, 0f, towelWorld.z), towel.transform, 2.5f, 0.95f, 1, false, yaw);
        }

        void SpawnWaterfallPair(string tag, Vector3 basePos, float yaw, float width, float height, float archOut, Vector3 basinPos, Vector3 basinSize)
        {
            GameObject inner = ArchMesh(tag + "-core", ParkMeshes.WaterfallChute(width, height, archOut), basePos, "park_waterfall", yaw, false);
            inner.GetComponent<Renderer>().material.mainTextureScale = Vector2.one;
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            ArchMesh(tag + "-veil", ParkMeshes.WaterfallChute(width * 0.92f, height, archOut + 0.14f), basePos + fwd * 0.06f, "park_waterfall_foam", yaw, false);

            ArchMesh(tag + "-basin-rim", ParkMeshes.RoundedBox(basinSize + new Vector3(0.75f, -0.02f, 0.75f), 0.1f), basinPos - Vector3.up * 0.04f, "stone_top");
            GameObject basinWater = ArchMesh(tag + "-basin", ParkMeshes.PoolWater(basinSize.x, basinSize.z, 0.6f), basinPos + Vector3.up * 0.03f, "basin_water", 0f, false);
            Material bm = basinWater.GetComponent<Renderer>().material;
            bm.SetVector("_PoolBounds", new Vector4(basinPos.x, basinPos.z, basinSize.x * 0.5f, basinSize.z * 0.5f));

            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            parkWaterfalls.Add(new WaterfallSpot
            {
                Position = new Vector3(basePos.x + fwd.x * archOut, basePos.y + 0.05f, basePos.z + fwd.z * archOut),
                Tangent = right,
                HalfWidth = width * 0.42f
            });
        }

        void BuildArchipelagoBlocks()
        {
            foreach (ArchipelagoBlock b in PartyArchipelagoLevel.Blocks)
            {
                Vector3 min = b.Box.Min.ToVector3(), max = b.Box.Max.ToVector3();
                Vector3 center = (min + max) * 0.5f, size = max - min;
                switch (b.Kind)
                {
                    case ArchipelagoBlockKind.SandGround:
                        if (min.x > -45f) SandIsland(min, max, "sand", 0f, 0.25f, 0.25f, 0f, 0f);
                        else SandIsland(min, max, "sand", 0.25f, 0f, 0.25f, 0.25f, 0f);
                        break;
                    case ArchipelagoBlockKind.BeachPlaza:
                        SandIsland(min, max, "path", 0f, 0.25f, 0f, 0.25f, 0.012f);
                        break;
                    case ArchipelagoBlockKind.Bridge:
                        GameObject br = ArchMesh("arch-bridge", PartyMeshes.Box(size, 2f), center + Vector3.up * 0.018f, "park_bridge_planks");
                        br.GetComponent<Renderer>().material.mainTextureScale = new Vector2(Mathf.Max(1f, size.x / 2f), Mathf.Max(1f, size.z / 2f));
                        break;
                    case ArchipelagoBlockKind.Rail:
                        ArchMesh("arch-rail", ParkMeshes.Railing(Mathf.Max(size.x, size.z), size.y, 1.6f),
                            new Vector3(center.x, min.y, center.z), "wood", size.z > size.x ? 90f : 0f);
                        break;
                    case ArchipelagoBlockKind.Conveyor:
                        float cz = center.z, len = size.x, w = size.z;
                        ArchMesh("west-conveyor-bed", PartyMeshes.Box(new Vector3(len, 0.08f, w + 0.24f)), new Vector3(center.x, -0.045f, cz), "dark");
                        GameObject belt = ArchMesh("west-conveyor-belt", PartyMeshes.Quad(), new Vector3(center.x, 0.02f, cz), "conveyor", -90f, false);
                        belt.transform.localScale = new Vector3(w, 1f, len);
                        westConveyorMaterial = belt.GetComponent<Renderer>().material;
                        westConveyorMaterial.mainTextureScale = new Vector2(1f, len / 2f);
                        ArchMesh("west-conveyor-rail-s", PartyMeshes.Box(new Vector3(len + 0.3f, 0.2f, 0.16f)), new Vector3(center.x, 0.1f, min.z - 0.1f), "mint");
                        ArchMesh("west-conveyor-rail-n", PartyMeshes.Box(new Vector3(len + 0.3f, 0.2f, 0.16f)), new Vector3(center.x, 0.1f, max.z + 0.1f), "mint");
                        break;
                    case ArchipelagoBlockKind.Stage:
                        ArchMesh("west-stage", ParkMeshes.RoundedBox(size, 0.08f), center, "coral");
                        ArchMesh("west-stage-trim", PartyMeshes.Box(new Vector3(size.x + 0.15f, 0.12f, size.z + 0.15f)), new Vector3(center.x, max.y - 0.065f, center.z), "gold");
                        break;
                    case ArchipelagoBlockKind.LagoonFloor:
                        // 连续平滑海床在 BuildWestBeachCarnival 中统一生成并关闭阴影，避免台阶直角切线穿帮
                        break;
                    case ArchipelagoBlockKind.Reef:
                        ArchMesh("west-reef", ParkMeshes.RoundedBox(size, 0.24f, 3f), center, "stone");
                        if (max.y > 1f)
                            ArchMesh("west-reef-cap", ParkMeshes.RoundedBox(new Vector3(size.x + 0.2f, 0.35f, size.z + 0.2f), 0.15f), new Vector3(center.x, max.y - 0.12f, center.z), "grass");
                        break;
                    case ArchipelagoBlockKind.SkyDeck:
                        SkyFloatingIsland(min, max);
                        break;
                    case ArchipelagoBlockKind.SkyStep:
                        ArchMesh("arch-step", ParkMeshes.RoundedBox(size, 0.06f), center, "stone_top");
                        break;
                    case ArchipelagoBlockKind.Tower:
                        ArchMesh("north-tower-base", ParkMeshes.RoundedBox(size, 0.12f), center, "stone");
                        break;
                    case ArchipelagoBlockKind.MallGround:
                        Island(min, max, 0.35f, 0.35f, 0.35f, 0.35f);
                        break;
                    case ArchipelagoBlockKind.SprintGround:
                    case ArchipelagoBlockKind.DriveGround:
                        Island(min, max, 0.35f, 0.35f, 0.35f, 0.35f);
                        break;
                }
            }
        }

        static Mesh CreateSlopedLagoonSeabed()
        {
            const int nx = 24, nz = 4;
            int cols = nx + 1, rows = nz + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[nx * nz * 6];
            for (int iz = 0; iz <= nz; iz++)
            {
                float z = Mathf.Lerp(-12.4f, 12.4f, iz / (float)nz);
                for (int ix = 0; ix <= nx; ix++)
                {
                    float x = Mathf.Lerp(-63.4f, -43.8f, ix / (float)nx);
                    float tShallow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-55.0f, -43.8f, x));
                    float y = Mathf.Lerp(-1.58f, -0.15f, tShallow);
                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(x * 0.25f, z * 0.25f);
                }
            }
            int ti = 0;
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int v00 = iz * cols + ix;
                    int v10 = v00 + 1;
                    int v01 = (iz + 1) * cols + ix;
                    int v11 = v01 + 1;
                    tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v11;
                    tris[ti++] = v00; tris[ti++] = v11; tris[ti++] = v10;
                }
            }
            var mesh = new Mesh { name = "WestLagoonSandSlope" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void BuildWestBeachCarnival()
        {
            // 连续缓坡金色海床（关闭投影与接影，消除泳湾水下 90° 硬直台阶与方向光阴影边界）
            ArchMesh("west-lagoon-sand-slope", CreateSlopedLagoonSeabed(), Vector3.zero, "sand", 0f, false);

            // 海滨泳湾半透明海水平面 (x -63..-44, z -12..12, y=-0.04)，能清澈看到下方金色沙滩与潜水游泳的角色！
            GameObject lagoonWater = ArchMesh("west-lagoon-water", ParkMeshes.PoolWater(19f, 24f, 0.75f), new Vector3(-53.5f, -0.04f, 0f), "beach_lagoon_water", 0f, false);
            beachLagoonMat = lagoonWater.GetComponent<Renderer>().material;

            // 沙滩球场（东南沙地 x -41..-27, z -17..-7；东西边线收短避开四角重叠）
            ArchMesh("beach-court-n", PartyMeshes.Box(new Vector3(11f, 0.03f, 0.24f)), new Vector3(-34f, 0.02f, -7.2f), "arena_line", 0f, false);
            ArchMesh("beach-court-s", PartyMeshes.Box(new Vector3(11f, 0.03f, 0.24f)), new Vector3(-34f, 0.02f, -15.8f), "arena_line", 0f, false);
            ArchMesh("beach-court-w", PartyMeshes.Box(new Vector3(0.24f, 0.03f, 8.36f)), new Vector3(-39.5f, 0.02f, -11.5f), "arena_line", 0f, false);
            ArchMesh("beach-court-e", PartyMeshes.Box(new Vector3(0.24f, 0.03f, 8.36f)), new Vector3(-28.5f, 0.02f, -11.5f), "arena_line", 0f, false);
            ArchMesh("beach-net-post-n", ParkMeshes.Cone(0.08f, 0.08f, 1.95f, 8), new Vector3(-34f, 0f, -7.2f), "white");
            ArchMesh("beach-net-post-s", ParkMeshes.Cone(0.08f, 0.08f, 1.95f, 8), new Vector3(-34f, 0f, -15.8f), "white");
            ArchMesh("beach-net-tape", PartyMeshes.Box(new Vector3(0.08f, 0.16f, 8.6f)), new Vector3(-34f, 1.82f, -11.5f), "coral", 0f, false);

            // 嘉年华拱门、舞台两侧旗帜与摊位账篷
            Transform archRed = SpawnFit("opt_arch_red", new Vector3(-25.2f, 0f, 0f), 90f, new Vector3(4.2f, 4.4f, 1.8f));
            Transform westBanner1 = SpawnFit("opt_heroic_holidays_banner_v1", new Vector3(-37.2f, 0.5f, 15.0f), 0f, new Vector3(1.2f, 3.0f, 0.5f));
            Transform westBanner2 = SpawnFit("opt_heroic_holidays_banner_v2", new Vector3(-28.8f, 0.5f, 15.0f), 0f, new Vector3(1.2f, 3.0f, 0.5f));
            Transform tent4 = SpawnFit("opt_carnival_tent_4", new Vector3(-28.5f, 0f, 7.2f), -135f, new Vector3(3.2f, 3.3f, 3.2f));
            Transform tent5 = SpawnFit("opt_carnival_tent_5", new Vector3(-39.5f, 0f, 6.8f), 145f, new Vector3(3.2f, 3.3f, 3.2f));
            Transform stall2 = SpawnFit("opt_stall2", new Vector3(-26.2f, 0f, 15.2f), -90f, new Vector3(2.1f, 2.5f, 3.2f));
            Transform stall3 = SpawnFit("opt_stall3", new Vector3(-40.5f, 0f, 15.2f), 90f, new Vector3(2.1f, 2.5f, 3.2f));
            Transform ticketOff = SpawnFit("opt_ticketoffice", new Vector3(-26.8f, 0f, -5.8f), -45f, new Vector3(2.4f, 2.6f, 2.2f));
            if (ticketOff != null) RegisterInteractiveProp(InteractKind.PropTicketOffice, "领取", "嘉年华售票亭", new Vector3(-26.8f, 0f, -5.8f), ticketOff, 3.0f, 2.25f);
            Transform arcade1 = SpawnFit("opt_arcademachine01", new Vector3(-35.2f, 0.5f, 16.5f), 0f, new Vector3(1.1f, 1.8f, 1.1f));
            if (arcade1 != null) RegisterInteractiveProp(InteractKind.PropArcade, "打地鼠", "萌宠街机", new Vector3(-35.2f, 0.5f, 16.5f), arcade1, 2.7f, 2.02f);
            Transform arcade2 = SpawnFit("opt_arcademachine02", new Vector3(-31.2f, 0.5f, 16.5f), 0f, new Vector3(1.1f, 1.8f, 1.1f));
            if (arcade2 != null) RegisterInteractiveProp(InteractKind.PropArcade, "打地鼠", "萌宠街机", new Vector3(-31.2f, 0.5f, 16.5f), arcade2, 2.7f, 2.02f);
            Transform wPicnic1 = SpawnFit("opt_prop_picnictable", new Vector3(-36.5f, 0f, -2.5f), 0f, new Vector3(2.0f, 1.0f, 1.5f));
            if (wPicnic1 != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "海滨野餐桌", new Vector3(-36.5f, 0f, -2.5f), wPicnic1, 2.6f, 1.25f, 10, false, 0f);
            Transform wPicnic2 = SpawnFit("opt_prop_picnictable", new Vector3(-40.2f, 0f, -2.5f), 0f, new Vector3(2.0f, 1.0f, 1.5f));
            if (wPicnic2 != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "海滨野餐桌", new Vector3(-40.2f, 0f, -2.5f), wPicnic2, 2.6f, 1.25f, 10, false, 0f);
            Transform wBench1 = SpawnFit("opt_bench", new Vector3(-42.5f, 0f, 3.8f), 90f, new Vector3(1.8f, 0.95f, 0.8f));
            if (wBench1 != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "海滨长椅", new Vector3(-42.5f, 0f, 3.8f), wBench1, 2.4f, 1.15f, 0, false, 90f);
            Transform wBench2 = SpawnFit("opt_bench", new Vector3(-42.5f, 0f, -3.8f), 90f, new Vector3(1.8f, 0.95f, 0.8f));
            if (wBench2 != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "海滨长椅", new Vector3(-42.5f, 0f, -3.8f), wBench2, 2.4f, 1.15f, 0, false, 90f);
            if (archRed != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "嘉年华红拱门", new Vector3(-25.2f, 0f, 0f), archRed, 3.4f, 3.2f);
            if (westBanner1 != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "嘉年华舞台彩旗", new Vector3(-37.2f, 0.5f, 15.0f), westBanner1, 2.4f, 2.6f);
            if (westBanner2 != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "嘉年华舞台彩旗", new Vector3(-28.8f, 0.5f, 15.0f), westBanner2, 2.4f, 2.6f);
            if (tent4 != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "海滨嘉年华帐篷", new Vector3(-28.5f, 0f, 7.2f), tent4, 3.1f, 2.6f);
            if (tent5 != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "海滨嘉年华帐篷", new Vector3(-39.5f, 0f, 6.8f), tent5, 3.1f, 2.6f);
            if (stall2 != null) RegisterInteractiveProp(InteractKind.PropMallShop, "逛摊", "海滨玩具摊", new Vector3(-26.2f, 0f, 15.2f), stall2, 3.0f, 2.4f, 2);
            if (stall3 != null) RegisterInteractiveProp(InteractKind.PropMallShop, "逛摊", "海滨萌宠摊", new Vector3(-40.5f, 0f, 15.2f), stall3, 3.0f, 2.4f, 3);

            // 海滨沙滩可拾取彩虹贝壳（使用真实 opt_shell 贝壳模型，拾取进背包后可去南岛商场高价卖出）
            Vector3[] beachShells = { new Vector3(-43.2f, 0f, -8.5f), new Vector3(-43.2f, 0f, -1.5f), new Vector3(-43.2f, 0f, 8.5f) };
            for (int i = 0; i < beachShells.Length; i++)
            {
                Vector3 sp = beachShells[i];
                Transform shellTr = SpawnFit("opt_shell", sp, i * 48f + 15f, new Vector3(0.65f, 0.36f, 0.65f));
                if (shellTr != null) shellTr.SetParent(archipelagoRoot, true);
                else shellTr = ArchMesh("beach-shell-" + i, ParkMeshes.RoundedBox(new Vector3(0.55f, 0.22f, 0.48f), 0.09f), sp + Vector3.up * 0.11f, i % 2 == 0 ? "coral" : "gold", i * 38f, false).transform;
                RegisterInteractiveProp(InteractKind.PropHarvestShell, "捡起", "海边彩虹贝壳", sp, shellTr, 2.4f, 0.95f);
            }

            // 棕榈树与沙滩遮阳伞
            SpawnPalm(new Vector3(-46.5f, 0f, 15.5f), 30f, 4.8f, 0.9f);
            SpawnPalm(new Vector3(-56.5f, 0f, 16.2f), -40f, 5.2f, 0.8f);
            SpawnPalm(new Vector3(-62.5f, 0f, 15.5f), 110f, 4.4f, 0.7f);
            SpawnPalm(new Vector3(-47.5f, 0f, -16.0f), -25f, 4.9f, 0.85f);
            SpawnPalm(new Vector3(-58.0f, 0f, -15.8f), 65f, 4.6f, 0.75f);
            SpawnPalm(new Vector3(-26.5f, 0f, -16.5f), -70f, 4.5f, 0.8f);

            SpawnParasol(new Vector3(-48.0f, 0f, 13.8f), 15f, "coral");
            SpawnParasol(new Vector3(-53.5f, 0f, 14.0f), -20f, "gold");
            SpawnParasol(new Vector3(-59.0f, 0f, 13.8f), 40f, "mint");
            SpawnParasol(new Vector3(-48.5f, 0f, -14.2f), 165f, "mint");
            SpawnParasol(new Vector3(-54.5f, 0f, -14.2f), 195f, "coral");

            // 礁石防浪堤与亮面海滨岩石（明快浅石色调融于日光海水与沙岸）
            ArchMesh("west-reef-boulder-0", ParkMeshes.RoundedBox(new Vector3(2.8f, 1.9f, 2.4f), 0.35f, 2f), new Vector3(-64.2f, 0.75f, -7.5f), "stone_top", 22f);
            ArchMesh("west-reef-boulder-1", ParkMeshes.RoundedBox(new Vector3(2.4f, 1.6f, 2.2f), 0.32f, 2f), new Vector3(-64.2f, 0.65f, 1.5f), "stone", -18f);
            ArchMesh("west-reef-boulder-2", ParkMeshes.RoundedBox(new Vector3(2.2f, 1.4f, 1.9f), 0.28f, 2f), new Vector3(-64.1f, 4.75f, 5.2f), "stone_top", 15f);
            ArchMesh("west-reef-boulder-3", ParkMeshes.RoundedBox(new Vector3(2.2f, 1.4f, 1.9f), 0.28f, 2f), new Vector3(-64.1f, 4.75f, 9.8f), "stone", -25f);
            ArchMesh("west-reef-rim-l", ParkMeshes.RoundedBox(new Vector3(1.8f, 0.9f, 1.6f), 0.25f, 2f), new Vector3(-62.5f, 0.18f, 5.4f), "stone_top", 35f);
            ArchMesh("west-reef-rim-r", ParkMeshes.RoundedBox(new Vector3(1.8f, 0.9f, 1.6f), 0.25f, 2f), new Vector3(-62.5f, 0.18f, 9.6f), "stone_top", -35f);

            // 弯曲瀑布直接落入西岛深水泳湾 (-63.25 -> -61.65, z=7.5)
            ArchMesh("west-wf-core", ParkMeshes.WaterfallChute(2.8f, 4.25f, 1.55f), new Vector3(-63.25f, -0.02f, 7.5f), "park_waterfall", 90f, false);
            ArchMesh("west-wf-veil", ParkMeshes.WaterfallChute(2.55f, 4.25f, 1.68f), new Vector3(-63.18f, -0.02f, 7.5f), "park_waterfall_foam", 90f, false);
            GameObject westBasin = ArchMesh("west-wf-basin", ParkMeshes.PoolWater(1.8f, 3.0f, 0.5f), new Vector3(-61.55f, -0.015f, 7.5f), "basin_water", 0f, false);
            westBasin.GetComponent<Renderer>().material.SetVector("_PoolBounds", new Vector4(-61.55f, 7.5f, 0.9f, 1.5f));
            parkWaterfalls.Add(new WaterfallSpot { Position = new Vector3(-61.6f, 0.08f, 7.5f), Tangent = Vector3.forward, HalfWidth = 1.25f });

            // 浮标（随海浪晃动，避开中央浮台与瀑布雾气确保四只清晰漂浮在开阔水域）+ 海岸帆船 + 气球簇
            float[,] buoySpots = { { -50.2f, 7.2f }, { -50.2f, -7.2f }, { -57.8f, -6.2f }, { -56.8f, 4.8f } };
            for (int i = 0; i < buoySpots.GetLength(0); i++)
            {
                var pos = new Vector3(buoySpots[i, 0], 0.02f, buoySpots[i, 1]);
                Transform buoy = SpawnParkModel(ParkAssetList.Buoy, pos, i * 45f, null, 0.55f);
                parkBuoys.Add(buoy);
                parkBuoyOrigins.Add(pos);
            }
            Transform westBoat = SpawnFit("opt_rowboat", new Vector3(-69.5f, -3.22f, -15.5f), 32f, new Vector3(4.8f, 2.1f, 2.3f))
                ?? SpawnFit("opt_boat003", new Vector3(-69.5f, -3.22f, -15.5f), 32f, new Vector3(5.0f, 2.4f, 2.4f));
            if (westBoat != null) RegisterInteractiveProp(InteractKind.PropBoat, "鸣笛", "西湾帆船", new Vector3(-69.5f, -2.4f, -15.5f), westBoat, 5.2f, 0.95f);
            Transform westBalloon = SpawnFit("prop_balloons_pink", new Vector3(-37.2f, 0.5f, 12.6f), 20f, new Vector3(1.2f, 2.2f, 1.2f));
            if (westBalloon != null)
            {
                TrackBalloon(westBalloon);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "嘉年华粉色气球", new Vector3(-37.2f, 0.5f, 12.6f), westBalloon, 2.4f, 2.1f);
            }
            Transform westBalloon2 = SpawnFit("prop_balloons_blue", new Vector3(-28.8f, 0.5f, 12.6f), -20f, new Vector3(1.2f, 2.2f, 1.2f));
            if (westBalloon2 != null)
            {
                TrackBalloon(westBalloon2);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "嘉年华蓝色气球", new Vector3(-28.8f, 0.5f, 12.6f), westBalloon2, 2.4f, 2.1f);
            }
        }

        void BuildNorthSkyHarbor()
        {
            // 北岛天梯导轨柱与标志（平台实体已在 BuildEnvironment 中生成）
            foreach (float ex in new[] { -3.1f, -0.7f })
                foreach (float ez in new[] { 43.9f, 46.3f })
                    ArchMesh("sky-elev-guide", PartyMeshes.Box(new Vector3(0.16f, 4.4f, 0.16f)), new Vector3(ex, 3.7f, ez), "gold");

            // 迎宾蓝拱门 & 热气球港湾设施 (下层平台 y = 2.0)
            Transform northArch = SpawnFit("opt_arch_blue", new Vector3(0f, 2.0f, 28.8f), 0f, new Vector3(4.0f, 4.1f, 1.6f));
            if (northArch != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "天空港湾拱门", new Vector3(0f, 2.0f, 28.8f), northArch, 3.4f, 3.0f);
            Transform northKiosk = SpawnFit("opt_sm_kiosk", new Vector3(-10.5f, 2.0f, 34.0f), 90f, new Vector3(2.8f, 2.6f, 2.4f));
            if (northKiosk != null) RegisterInteractiveProp(InteractKind.PropTicketOffice, "领取", "港湾售货亭", new Vector3(-10.5f, 2.0f, 34.0f), northKiosk, 2.9f, 2.15f);
            Transform nBench1 = SpawnFit("opt_bench", new Vector3(9.5f, 2.0f, 34.0f), -90f, new Vector3(1.8f, 0.95f, 0.8f));
            if (nBench1 != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "云端长椅", new Vector3(9.5f, 2.0f, 34.0f), nBench1, 2.4f, 1.15f, 0, false, -90f);
            Transform nBench2 = SpawnFit("opt_bench", new Vector3(9.5f, 2.0f, 39.0f), -90f, new Vector3(1.8f, 0.95f, 0.8f));
            if (nBench2 != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "云端长椅", new Vector3(9.5f, 2.0f, 39.0f), nBench2, 2.4f, 1.15f, 0, false, -90f);
            Transform nf1 = SpawnFit("opt_autumn_flower_01", new Vector3(-5.5f, 2.0f, 31.5f), 0f, new Vector3(1.2f, 0.7f, 1.2f));
            if (nf1 != null) RegisterInteractiveProp(InteractKind.PropHarvestFlower, "采摘", "云端小花", new Vector3(-5.5f, 2.0f, 31.5f), nf1, 2.3f, 0.9f);
            Transform nf2 = SpawnFit("opt_autumn_flower_02", new Vector3(5.5f, 2.0f, 31.5f), 45f, new Vector3(1.2f, 0.7f, 1.2f));
            if (nf2 != null) RegisterInteractiveProp(InteractKind.PropHarvestFlower, "采摘", "云端小花", new Vector3(5.5f, 2.0f, 31.5f), nf2, 2.3f, 0.9f);

            // 北岛下层广场与上层观景台实体路灯柱（与 NightLights 发光灯球严格对齐）
            Vector4[] northLamps =
            {
                new Vector4(-5.2f, 2.0f, 33.5f, 45f),
                new Vector4(5.6f, 2.0f, 33.5f, -45f),
                new Vector4(-5.2f, 2.0f, 42.5f, 135f),
                new Vector4(7.2f, 2.0f, 42.5f, -135f),
                new Vector4(-4.8f, 5.2f, 51.5f, 45f),
                new Vector4(7.6f, 5.2f, 51.5f, -45f)
            };
            for (int i = 0; i < northLamps.Length; i++)
            {
                var lp = new Vector3(northLamps[i].x, northLamps[i].y, northLamps[i].z);
                Transform lamp = SpawnFit("opt_sm_lamppost", lp, northLamps[i].w, new Vector3(0.65f, 2.5f, 0.65f));
                if (lamp != null) RegisterInteractiveProp(InteractKind.PropLamp, "开关灯", "北岛路灯", lp, lamp, 2.3f, 2.72f);
            }

            // 停泊在天空港湾周围的热气球（明确高于平台底盘并加栓绳）
            Vector4[] skyBalloons =
            {
                new Vector4(-11.5f, 11.4f, 39.5f, 2.0f),
                new Vector4(16.2f, 12.2f, 37.5f, 2.0f),
                new Vector4(10.8f, 13.8f, 55.5f, 5.2f),
                new Vector4(-6.8f, 13.4f, 53.5f, 5.2f)
            };
            for (int i = 0; i < skyBalloons.Length; i++)
            {
                var pos = new Vector3(skyBalloons[i].x, skyBalloons[i].y, skyBalloons[i].z);
                float deckY = skyBalloons[i].w;
                Transform hb = SpawnFit("opt_hotairballoon", pos, i * 52f, new Vector3(5.2f, 7.2f, 5.2f), false);
                if (hb != null) TrackBalloon(hb);
                float anchorX = pos.x;
                float ropeH = Mathf.Max(1.0f, pos.y - 3.6f - deckY);
                GameObject rope = ArchMesh("sky-balloon-rope-" + i, ParkMeshes.Rope(0.03f), new Vector3(anchorX, deckY + ropeH, pos.z), ParkAssetList.Rope, 0f, false);
                rope.transform.localScale = new Vector3(1f, ropeH, 1f);
                RegisterInteractiveProp(InteractKind.PropBalloonRide, "乘气球", "天空热气球", new Vector3(anchorX, deckY, pos.z), hb, 3.1f, 2.0f);
            }

            // 两侧伴生浮空迷你绿洲（统一草顶+石锥造型）
            SkyFloatingIsland(new Vector3(-22f, 2.8f, 45f), new Vector3(-16.5f, 4.0f, 50.5f));
            SkyFloatingIsland(new Vector3(16.5f, 3.6f, 46.5f), new Vector3(22.5f, 4.8f, 52.5f));

            // 全岛制高点：北岛全景灯塔（站于 y = 8.4 高台顶，顶高约 15m！）
            var lhBase = new Vector3(2.0f, 8.4f, 56.0f);
            Transform lhBody = ArchMesh("lighthouse-body", ParkMeshes.LighthouseBody(1.38f, 0.82f, 5.4f), lhBase, "white").transform;
            ArchMesh("lighthouse-stripe", ParkMeshes.Cone(1.23f, 1.06f, 1.6f, 12), lhBase + Vector3.up * 1.8f, "coral");
            ArchMesh("lighthouse-lantern", ParkMeshes.Cone(0.75f, 0.75f, 1.05f, 10), lhBase + Vector3.up * 5.75f, "gold", 0f, false);
            ArchMesh("lighthouse-cap", ParkMeshes.Cone(0.95f, 0.05f, 0.85f, 10), lhBase + Vector3.up * 6.80f, "coral");
            RegisterInteractiveProp(InteractKind.PropLighthouse, "点亮", "观景灯塔", lhBase, lhBody, 3.6f, 3.2f);

            // 上层天池与天空瀑布（x=2.5, z=46.05 从 y=5.2 倾泻至下层广场水潭 y=2.06, z=44.5）
            Vector3 springPos = new Vector3(2.5f, 5.24f, 47.6f);
            ArchMesh("sky-spring-rim", ParkMeshes.RoundedBox(new Vector3(3.1f, 0.14f, 3.1f), 0.1f), new Vector3(2.5f, 5.18f, 47.6f), "stone_top");
            GameObject spWater = ArchMesh("sky-spring-water", ParkMeshes.PoolWater(2.5f, 2.6f, 0.5f), springPos, "basin_water", 0f, false);
            spWater.GetComponent<Renderer>().material.SetVector("_PoolBounds", new Vector4(2.5f, 47.6f, 1.25f, 1.3f));
            RegisterInteractiveProp(InteractKind.PropFountainWish, "许愿", "天池许愿泉", new Vector3(2.5f, 5.2f, 47.6f), spWater.transform, 3.2f, 1.5f);

            SpawnWaterfallPair("sky-wf", new Vector3(2.5f, 2.02f, 46.02f), 180f, 2.2f, 3.22f, 1.35f,
                new Vector3(2.5f, 2.04f, 44.55f), new Vector3(3.2f, 0.14f, 2.5f));
            Transform northRock1 = SpawnFit("opt_rock_pile_01", new Vector3(0.2f, 2.0f, 45.1f), 20f, new Vector3(1.5f, 1.1f, 1.4f));
            if (northRock1 != null) RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "云端晶石", new Vector3(0.2f, 2.0f, 45.1f), northRock1, 2.3f, 1.1f, hasSolidCollider: true);
            Transform northRock2 = SpawnFit("opt_rock_pile_02", new Vector3(4.8f, 2.0f, 45.1f), -40f, new Vector3(1.5f, 1.1f, 1.4f));
            if (northRock2 != null) RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "云端晶石", new Vector3(4.8f, 2.0f, 45.1f), northRock2, 2.3f, 1.1f, hasSolidCollider: true);
        }
    }
}
