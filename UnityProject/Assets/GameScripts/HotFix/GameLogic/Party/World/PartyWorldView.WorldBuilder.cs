using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 静态场景搭建：小岛、道路、远景、装饰散布、机关底座。
    /// 场景按 PartyLevel 的同一份数据搭建，所以看到的地形和逻辑里的碰撞一定对得上。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        // ---- 场景 --------------------------------------------------------
        readonly List<Vector3> decorFootprints = new List<Vector3>();

        GameObject Cube(string name, Vector3 center, Vector3 size, string material)
        {
            return MeshObject(name, PartyMeshes.Box(size), center, material);
        }

        GameObject MeshObject(string name, Mesh mesh, Vector3 center, string material, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = assets.GetMaterial(material);
            if (!shadows)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return go;
        }

        /// <summary>一座岛：顶上是带外沿的草皮，下面是往里收的分层土崖，底部再收一截深色岩石（四边外沿独立控制防拼接闪烁）。</summary>
        void Island(Vector3 min, Vector3 max, float lipMinX = 0.35f, float lipMaxX = 0.35f, float lipMinZ = 0.35f, float lipMaxZ = 0.35f)
        {
            Vector3 size = max - min;
            var center = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
            float turfCenterX = ((min.x - lipMinX) + (max.x + lipMaxX)) * 0.5f;
            float turfCenterZ = ((min.z - lipMinZ) + (max.z + lipMaxZ)) * 0.5f;
            float turfSizeX = size.x + lipMinX + lipMaxX;
            float turfSizeZ = size.z + lipMinZ + lipMaxZ;
            MeshObject("island-turf", PartyMeshes.Box(new Vector3(turfSizeX, 0.4f, turfSizeZ)), new Vector3(turfCenterX, max.y - 0.2f, turfCenterZ), "grass");
            MeshObject("island-cliff", PartyMeshes.Frustum(new Vector3(size.x + 0.1f, 2.6f, size.z + 0.1f), new Vector2(0.9f, 0.86f)), center + Vector3.up * (max.y - 1.7f), "dirt");
            MeshObject("island-root", PartyMeshes.Frustum(new Vector3(size.x * 0.9f, 2.4f, size.z * 0.86f), new Vector2(0.55f, 0.5f)), center + Vector3.up * (max.y - 4.2f), "stone");
        }

        Transform Spawn(string model, Vector3 position, float yaw, Vector3 scale)
        {
            GameObject prefab = assets.GetModel(model);
            var holder = new GameObject(model).transform;
            holder.SetParent(root, false);
            holder.localPosition = position;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = scale;
            if (prefab != null)
            {
                GameObject instance = Object.Instantiate(prefab, holder, false);
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>()) Object.Destroy(collider);
            }
            return holder;
        }

        Transform Spawn(string model, Vector3 position, float yaw = 0f, float scale = 1f) => Spawn(model, position, yaw, Vector3.one * scale);

        /// <summary>按包围盒把第三方模型缩放到目标尺寸，并把底面中心对齐到 position；找不到模型时返回 null，调用方可回退到程序几何体。</summary>
        Transform SpawnFit(string model, Vector3 position, float yaw, Vector3 targetSize, bool alignBottom = true)
        {
            GameObject prefab = assets.GetModel(model);
            if (prefab == null) return null;
            GameObject item = Object.Instantiate(prefab, root, false);
            item.name = model;
            foreach (Collider collider in item.GetComponentsInChildren<Collider>(true)) Object.Destroy(collider);
            item.transform.localPosition = Vector3.zero;
            // 先在未旋转坐标系测包围盒，避免不同朝向时 AABB 斜对角线拉偏缩放比例。
            item.transform.localRotation = Quaternion.identity;
            if (!TryRenderBounds(item.transform, out Bounds rawBounds))
            {
                item.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                item.transform.localPosition = position;
                return item.transform;
            }
            float scale = Mathf.Min(targetSize.x / Mathf.Max(0.001f, rawBounds.size.x),
                Mathf.Min(targetSize.y / Mathf.Max(0.001f, rawBounds.size.y), targetSize.z / Mathf.Max(0.001f, rawBounds.size.z)));
            if (float.IsFinite(scale) && scale > 0.0001f) item.transform.localScale *= scale;
            item.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!TryRenderBounds(item.transform, out Bounds bounds)) return item.transform;
            Vector3 correction = position - bounds.center;
            if (alignBottom) correction.y = position.y - bounds.min.y;
            item.transform.localPosition += correction;
            return item.transform;
        }

        void Slab(FixBox box, string body, string top, float lip)
        {
            Vector3 min = box.Min.ToVector3(), max = box.Max.ToVector3();
            Vector3 center = (min + max) * 0.5f, size = max - min;
            float cap = Mathf.Min(0.25f, size.y * 0.5f);
            Cube("block", center - Vector3.up * cap * 0.5f, new Vector3(size.x, size.y - cap, size.z), body);
            Cube("block-top", new Vector3(center.x, max.y - cap * 0.5f, center.z), new Vector3(size.x + lip, cap, size.z + lip), top);
        }

        /// <summary>贴地的薄片（路、标线、广场），只是画面，不影响碰撞。</summary>
        void Decal(string name, float x0, float z0, float x1, float z1, string material, float y = 0.015f)
        {
            var size = new Vector3(Mathf.Abs(x1 - x0), 0.03f, Mathf.Abs(z1 - z0));
            MeshObject(name, PartyMeshes.Box(size, 2f), new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f), material, false);
        }

        /// <summary>区域之间的石板路、出生广场、小游戏场的入口拱门和边线、高台护栏。</summary>
        void BuildPathsAndLandmarks()
        {
            // 出生广场和通向各区的路（边界留 2cm 间隙，彻底消除共面闪烁）
            Decal("plaza", -3.5f, -3.5f, 3.5f, 3.5f, "path");
            Decal("path-north", -1f, 3.52f, 1f, 4.95f, "path");
            Decal("path-north2", -1f, 7.05f, 1f, 9f, "path");
            Decal("path-east", 3.52f, -1f, 15.6f, 1f, "path");
            Decal("path-west", -9.8f, -1f, -3.52f, 1f, "path");
            Decal("path-west2", -9.8f, -7f, -8.2f, -1.02f, "path");
            Decal("path-arena", 3.52f, -3.4f, 4.02f, -1.02f, "path");
            Decal("path-south", -2.4f, -11.95f, -0.1f, -3.52f, "path");
            Decal("pier", 24.2f, -1f, 26f, 1f, "path");

            // 小游戏场：红白边线和入口拱门
            FixBox arena = PartyLevel.ArenaArea;
            float x0 = arena.Min.X.ToFloat(), x1 = arena.Max.X.ToFloat(), z0 = arena.Min.Z.ToFloat(), z1 = arena.Max.Z.ToFloat();
            Decal("arena-line-n", x0, z1 - 0.35f, x1, z1, "arena_line", 0.05f);
            Decal("arena-line-w", x0, z0, x0 + 0.35f, z1 - 0.36f, "arena_line", 0.05f);
            float gate = (x0 + x1) * 0.5f;
            Cube("gate-post-l", new Vector3(gate - 2.2f, 1.6f, z1 + 0.2f), new Vector3(0.45f, 3.2f, 0.45f), "coral");
            Cube("gate-post-r", new Vector3(gate + 2.2f, 1.6f, z1 + 0.2f), new Vector3(0.45f, 3.2f, 0.45f), "coral");
            Cube("gate-beam", new Vector3(gate, 3.35f, z1 + 0.2f), new Vector3(5.3f, 0.7f, 0.55f), "gold");
            Cube("gate-stripe", new Vector3(gate, 3.35f, z1 + 0.2f), new Vector3(4.6f, 0.3f, 0.62f), "white");
            Transform gateCoin = Spawn("coin-gold", new Vector3(gate, 4.0f, z1 + 0.2f), 0f, 3.2f);
            Transform gateStarL = Spawn("star", new Vector3(gate - 2.2f, 3.3f, z1 + 0.2f), 0f, 2f);
            Transform gateStarR = Spawn("star", new Vector3(gate + 2.2f, 3.3f, z1 + 0.2f), 0f, 2f);
            Transform gateBalL = SpawnFit("prop_balloons_pink", new Vector3(gate - 3.15f, 0f, z1 + 0.25f), 15f, new Vector3(1.1f, 2.0f, 1.1f));
            Transform gateBalR = SpawnFit("prop_balloons_blue", new Vector3(gate + 3.15f, 0f, z1 + 0.25f), -15f, new Vector3(1.1f, 2.0f, 1.1f));
            if (gateCoin != null) RegisterInteractiveProp(InteractKind.PropToy, "互动", "竞技场大金币", new Vector3(gate, 0f, z1 + 0.2f), gateCoin, 2.6f, 2.8f);
            if (gateStarL != null) RegisterInteractiveProp(InteractKind.PropToy, "互动", "幸运星柱", new Vector3(gate - 2.2f, 0f, z1 + 0.2f), gateStarL, 2.3f, 2.5f);
            if (gateStarR != null) RegisterInteractiveProp(InteractKind.PropToy, "互动", "幸运星柱", new Vector3(gate + 2.2f, 0f, z1 + 0.2f), gateStarR, 2.3f, 2.5f);
            if (gateBalL != null)
            {
                TrackBalloon(gateBalL);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "粉色派对气球", new Vector3(gate - 3.15f, 0f, z1 + 0.25f), gateBalL, 2.4f, 2.1f);
            }
            if (gateBalR != null)
            {
                TrackBalloon(gateBalR);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "蓝色派对气球", new Vector3(gate + 3.15f, 0f, z1 + 0.25f), gateBalR, 2.4f, 2.1f);
            }

            // 高台顶上的护栏和观景点（补偿 fence-straight +0.42m 局部 Z 偏移，宝箱避开护栏）
            for (float x = -14.5f; x <= -10.5f; x += 1f) Spawn("fence-straight", new Vector3(x, 3f, -10.18f), 180f);
            for (float z = -10.5f; z <= -5.5f; z += 1f) Spawn("fence-straight", new Vector3(-15.02f, 3f, z), 90f);
            Transform platFlag = Spawn("flag", new Vector3(-14.3f, 3f, -5.4f), 0f, 2.4f);
            if (platFlag != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "高台瞭望旗", new Vector3(-14.3f, 3f, -5.4f), platFlag, 2.5f, 2.0f);
            Transform highChest = SpawnFit("opt_chest_a", new Vector3(-13.8f, 3f, -9.8f), 45f, new Vector3(1.15f, 0.95f, 0.95f))
                ?? Spawn("chest", new Vector3(-13.8f, 3f, -9.8f), 45f, 1.8f);
            if (highChest != null) RegisterInteractiveProp(InteractKind.PropChest, "打开", "高台宝箱", new Vector3(-13.8f, 3f, -9.8f), highChest, 2.6f, 1.45f);

            // 渡船码头的木栈桥装饰与立柱（退避渡船停靠边线消除穿插）
            SpawnFit("opt_dock001", new Vector3(15.25f, -0.40f, 0f), 90f, new Vector3(1.4f, 1.10f, 3.6f), false);
            SpawnFit("opt_dock001", new Vector3(24.75f, -0.40f, 0f), -90f, new Vector3(1.4f, 1.10f, 3.6f), false);
            Cube("pier-post", new Vector3(15.7f, 0.6f, 1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
            Cube("pier-post", new Vector3(15.7f, 0.6f, -1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
            Cube("pier-post", new Vector3(24.3f, 0.6f, 1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
            Cube("pier-post", new Vector3(24.3f, 0.6f, -1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
        }

        /// <summary>远景：海面上空缓缓漂浮的热气球装饰。</summary>
        void BuildFarScenery()
        {
            string[] colors = { "coral", "gold", "mint" };
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                Vector3 at = new Vector3(Mathf.Cos(angle) * (94f + i * 4f), 18.5f + (i % 3) * 4.0f, Mathf.Sin(angle) * (84f + i * 4f));
                Transform fitted = SpawnFit("opt_hotairballoon", at, i * 31f, new Vector3(4.8f, 6.6f, 4.8f), false);
                if (fitted != null)
                {
                    TrackBalloon(fitted);
                    continue;
                }
                GameObject balloon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(balloon.GetComponent<Collider>());
                balloon.name = "balloon";
                balloon.transform.SetParent(root, false);
                balloon.transform.localPosition = at;
                balloon.transform.localScale = new Vector3(2.2f, 2.7f, 2.2f);
                var renderer = balloon.GetComponent<Renderer>();
                renderer.sharedMaterial = assets.GetMaterial(colors[i % colors.Length]);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                TrackBalloon(balloon.transform);
            }
        }

        bool IsFree(float x, float z, float pad = 0.8f)
        {
            if (Mathf.Abs(x) < 4.2f && Mathf.Abs(z) < 4.2f) return false;
            if (Mathf.Abs(x) < 1.6f + pad && z > 3.2f && z < 10.5f) return false;
            if (x > 3.2f && x < 16.2f && Mathf.Abs(z) < 1.6f + pad) return false;
            if (x > -10.5f && x < -3.2f && Mathf.Abs(z) < 1.6f + pad) return false;
            if (x > -10.5f && x < -7.6f && z > -7.8f && z < -0.5f) return false;
            FixBox arena = PartyLevel.ArenaArea;
            if (x > arena.Min.X.ToFloat() - pad && x < arena.Max.X.ToFloat() + pad && z > arena.Min.Z.ToFloat() - pad && z < arena.Max.Z.ToFloat() + pad) return false;
            for (int i = 1; i < PartyLevel.Blocks.Length; i++)
            {
                FixBox b = PartyLevel.Blocks[i].Box;
                if (PartyLevel.Blocks[i].Kind == PartyBlockKind.Grass) continue;
                if (x > b.Min.X.ToFloat() - pad && x < b.Max.X.ToFloat() + pad && z > b.Min.Z.ToFloat() - pad && z < b.Max.Z.ToFloat() + pad) return false;
            }
            for (int i = 0; i < PartyLevel.Springs.Length; i++)
            {
                FixBox b = PartyLevel.Springs[i];
                if (x > b.Min.X.ToFloat() - pad && x < b.Max.X.ToFloat() + pad && z > b.Min.Z.ToFloat() - pad && z < b.Max.Z.ToFloat() + pad) return false;
            }
            for (int i = 0; i < decorFootprints.Count; i++)
            {
                Vector3 f = decorFootprints[i];
                float r = f.z + pad;
                if ((x - f.x) * (x - f.x) + (z - f.y) * (z - f.y) < r * r) return false;
            }
            return true;
        }

        void Scatter(string model, int count, float minX, float maxX, float minZ, float maxZ, float scale)
        {
            string[] flowerOpts = { "opt_autumn_flower_01", "opt_autumn_flower_02", "opt_autumn_flower_03", "opt_autumn_flower_04", "opt_autumn_flower_05", "opt_autumn_flower_06" };
            string[] grassOpts = { "opt_autumn_grass_01", "opt_autumn_grass_02" };
            string[] plantOpts = { "opt_potted02", "opt_potted03", "opt_autumn_flower_05" };
            for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)decorRandom.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)decorRandom.NextDouble());
                if (!IsFree(x, z)) continue;
                Vector3 pos = new Vector3(x, 0f, z);
                float yaw = (float)decorRandom.NextDouble() * 360f;
                float sMul = 0.82f + (float)decorRandom.NextDouble() * 0.42f;
                Transform item = null;
                if (model == "flowers" || model == "flowers-tall")
                    item = SpawnFit(flowerOpts[(i + tries) % flowerOpts.Length], pos, yaw, new Vector3(0.95f, model == "flowers-tall" ? 0.82f : 0.62f, 0.95f) * sMul);
                else if (model == "grass")
                    item = SpawnFit(grassOpts[i % grassOpts.Length], pos, yaw, new Vector3(0.95f, 0.56f, 0.95f) * sMul);
                else if (model == "mushrooms")
                    item = SpawnFit("opt_autumn_mushroom_01", pos, yaw, new Vector3(0.85f, 0.68f, 0.85f) * sMul);
                else if (model == "rocks")
                    item = SpawnFit(i % 2 == 0 ? "opt_rock_pile_01" : "opt_rock_pile_02", pos, yaw, new Vector3(1.15f, 0.78f, 1.15f) * sMul);
                else if (model == "plant")
                    item = SpawnFit(plantOpts[i % plantOpts.Length], pos, yaw, new Vector3(0.85f, 0.85f, 0.85f) * sMul);
                if (item == null) item = Spawn(model, pos, yaw, scale * sMul);
                if (model != "rocks" && model != "mushrooms")
                {
                    swayers.Add(item);          // 花草会被走过的角色碰得晃起来（纯画面效果）
                    swayState.Add(Vector2.zero);
                    ApplyFoliageWind(item, 0.045f, 2.1f);
                }
                if (item != null)
                {
                    if (model == "flowers" || model == "flowers-tall")
                        RegisterInteractiveProp(InteractKind.PropHarvestFlower, "采摘", "阳光小花", pos, item, 2.2f, 0.85f, 0, true);
                    else if (model == "mushrooms")
                        RegisterInteractiveProp(InteractKind.PropHarvestMushroom, "采摘", "森林小蘑菇", pos, item, 2.2f, 0.85f, 0, true);
                    else if (model == "rocks")
                        RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "闪亮晶石", pos, item, 2.2f, 0.90f, 0, true);
                    else if (model == "grass" || model == "plant")
                        RegisterInteractiveProp(InteractKind.PropHarvestFlower, "拨开", "青青草丛", pos, item, 2.1f, 0.80f, 0, true);
                }
                i++;
            }
        }

        Transform SpawnIfFree(string model, Vector2[] candidates, float yaw, Vector3 targetSize, float pad)
        {
            foreach (Vector2 c in candidates)
            {
                if (!IsFree(c.x, c.y, pad)) continue;
                Transform tr = SpawnFit(model, new Vector3(c.x, 0f, c.y), yaw, targetSize);
                decorFootprints.Add(new Vector3(c.x, c.y, pad + 0.6f));
                return tr;
            }
            return null;
        }

        /// <summary>主岛与海面精简点缀：严格落于实体草地、高台与海面，绝不悬空或遮挡路径。</summary>
        void BuildCarnivalDressing()
        {
            decorFootprints.Clear();
            BuildPetZone();
            // 西侧高台顶面（y=3）西南侧放置小嘉年华帐篷点缀，避开东侧(-10, -8)电梯口、宝箱和南侧围栏。
            Transform tent1 = SpawnFit("opt_carnival_tent_1", new Vector3(-11.8f, 3f, -9.4f), 35f, new Vector3(1.9f, 2.0f, 1.9f));
            if (tent1 != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "高台嘉年华帐篷", new Vector3(-11.8f, 3f, -9.4f), tent1, 2.7f, 2.1f);

            // 主岛安全草地角落（[-14, 14] x [-10, 10]）放置小摊与帐篷，全部通过 IsFree 避开道路/机关/竞技场。
            Transform tent2 = SpawnIfFree("opt_carnival_tent_2", new[] { new Vector2(-6.6f, 8.8f), new Vector2(-5.4f, 9.2f) }, 145f, new Vector3(2.4f, 2.5f, 2.4f), 1.3f);
            if (tent2 != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "北岸彩虹帐篷", new Vector3(tent2.localPosition.x, 0f, tent2.localPosition.z), tent2, 2.9f, 2.4f);
            Transform tent3 = SpawnIfFree("opt_carnival_tent_3", new[] { new Vector2(10.0f, 10.0f), new Vector2(8.8f, 10.0f) }, -140f, new Vector3(2.4f, 2.5f, 2.4f), 1.3f);
            if (tent3 != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "东岸派对帐篷", new Vector3(tent3.localPosition.x, 0f, tent3.localPosition.z), tent3, 2.9f, 2.4f);
            Transform stall1 = SpawnIfFree("opt_stall1", new[] { new Vector2(5.6f, 9.0f), new Vector2(7.0f, 8.6f) }, 180f, new Vector3(2.4f, 2.2f, 1.6f), 1.3f);
            if (stall1 != null) RegisterInteractiveProp(InteractKind.PropMallShop, "逛摊", "主城零食摊", new Vector3(stall1.localPosition.x, 0f, stall1.localPosition.z), stall1, 2.9f, 2.3f, 1);
            Transform picnicTr = SpawnIfFree("opt_prop_picnictable", new[] { new Vector2(-6.2f, -8.8f), new Vector2(-5.2f, -7.8f) }, 15f, new Vector3(1.9f, 1.1f, 1.4f), 1.1f);
            if (picnicTr != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "野餐桌", new Vector3(picnicTr.localPosition.x, 0f, picnicTr.localPosition.z), picnicTr, 2.5f, 1.35f, 10, false, 15f);

            // 广场外缘保留两盏小路灯（随灯柱同生同灭绝不悬空）、长椅与立式“换装镜”道具。
            Material plazaBulbBase = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            if (IsFree(-4.5f, -4.5f, 0.55f))
            {
                Transform lampL = SpawnFit("opt_sm_lamppost", new Vector3(-4.5f, 0f, -4.5f), 145f, new Vector3(0.65f, 2.5f, 0.65f));
                if (lampL != null)
                {
                    RegisterInteractiveProp(InteractKind.PropLamp, "开关灯", "广场南路灯", new Vector3(-4.5f, 0f, -4.5f), lampL, 2.3f, 2.72f);
                    AddGlowBulbAndHalo(root, "plaza-lampL-bulb", new Vector3(-4.5f, 2.38f, -4.5f), 1.35f, 0.44f, plazaBulbBase, 1.85f);
                }
                decorFootprints.Add(new Vector3(-4.5f, -4.5f, 0.8f));
            }
            if (IsFree(6.2f, 7.6f, 0.55f))
            {
                Transform lampR = SpawnFit("opt_sm_lamppost", new Vector3(6.2f, 0f, 7.6f), -35f, new Vector3(0.65f, 2.5f, 0.65f));
                if (lampR != null)
                {
                    RegisterInteractiveProp(InteractKind.PropLamp, "开关灯", "广场东路灯", new Vector3(6.2f, 0f, 7.6f), lampR, 2.3f, 2.72f);
                    AddGlowBulbAndHalo(root, "plaza-lampR-bulb", new Vector3(6.2f, 2.38f, 7.6f), 1.35f, 0.44f, plazaBulbBase, 1.85f);
                }
                decorFootprints.Add(new Vector3(6.2f, 7.6f, 0.8f));
            }
            if (IsFree(-5.8f, 3.6f, 0.75f))
            {
                Transform plazaBench = SpawnFit("opt_bench", new Vector3(-5.8f, 0f, 3.6f), 90f, new Vector3(1.65f, 0.95f, 0.7f));
                if (plazaBench != null) RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "广场长椅", new Vector3(-5.8f, 0f, 3.6f), plazaBench, 2.4f, 1.15f, 0, false, 90f);
                decorFootprints.Add(new Vector3(-5.8f, 3.6f, 1.2f));
            }
            {
                // 出生广场西缘“梦幻换装镜”：优先使用精美梳妆镜台模型（opt_dressingtable），缺失时回退程序镜框。
                Transform dresser = SpawnFit("opt_dressingtable", new Vector3(-4.45f, 0f, 3.8f), 145f, new Vector3(1.55f, 1.95f, 0.92f));
                if (dresser != null)
                {
                    dresser.name = "wardrobe-mirror";
                    RegisterInteractiveProp(InteractKind.PropWardrobeMirror, "换装", "梦幻换装镜", new Vector3(-4.45f, 0f, 3.8f), dresser, 1.95f, 2.15f);
                }
                else
                {
                    var mirrorHolder = new GameObject("wardrobe-mirror").transform;
                    mirrorHolder.SetParent(root, false);
                    mirrorHolder.localPosition = new Vector3(-4.45f, 0f, 3.8f);
                    mirrorHolder.localRotation = Quaternion.Euler(0f, 145f, 0f);
                    MeshObject("mirror-base", ParkMeshes.RoundedBox(new Vector3(1.18f, 0.14f, 0.54f), 0.04f), new Vector3(0f, 0.07f, 0f), "gold").transform.SetParent(mirrorHolder, false);
                    MeshObject("mirror-frame", ParkMeshes.RoundedBox(new Vector3(1.12f, 1.98f, 0.14f), 0.06f), new Vector3(0f, 1.06f, 0f), "gold").transform.SetParent(mirrorHolder, false);
                    MeshObject("mirror-crest", ParkMeshes.RoundedBox(new Vector3(0.68f, 0.18f, 0.18f), 0.04f), new Vector3(0f, 2.08f, 0f), "gold").transform.SetParent(mirrorHolder, false);
                    MeshObject("mirror-glass", PartyMeshes.Box(new Vector3(0.88f, 1.66f, 0.16f)), new Vector3(0f, 1.08f, 0f), "mint", false).transform.SetParent(mirrorHolder, false);
                    RegisterInteractiveProp(InteractKind.PropWardrobeMirror, "换装", "梦幻换装镜", new Vector3(-4.45f, 0f, 3.8f), mirrorHolder, 1.85f, 2.28f);
                }
                decorFootprints.Add(new Vector3(-4.45f, 3.8f, 0.95f));
            }

            // 东侧航道之外的海面小帆船，明确浮于水面且远离渡船航线与栈桥。
            Transform mainBoat = SpawnFit("opt_woodsailboat", new Vector3(30.5f, -3.22f, 15.2f), -35f, new Vector3(4.6f, 3.2f, 2.2f))
                ?? SpawnFit("opt_boat002", new Vector3(30.5f, -3.22f, 15.2f), -35f, new Vector3(4.2f, 2.0f, 2.0f));
            if (mainBoat != null) RegisterInteractiveProp(InteractKind.PropBoat, "鸣笛", "海面小帆船", new Vector3(30.5f, -0.35f, 15.2f), mainBoat, 4.6f, 0.85f);

            // 为主城东侧通道旁的「彩虹钢琴步道」预留完整安全空地（覆盖 x:11..14, z:1..8.5）
            decorFootprints.Add(new Vector3(12.2f, 4.8f, 4.2f));
        }

        void BuildEnvironment()
        {
            RenderSettings.skybox = assets.GetMaterial("sky");      // 兜底；有 weather_sky 材质时 WeatherView 会换成带太阳和云的天空
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.76f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.62f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.43f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.81f, 0.93f, 1f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 190f;

            // 太阳光存成字段：天气会改它的颜色和强度；天空里的太阳圆盘也按它的方向画。
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.86f);
            sun.intensity = 0.94f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.50f;
            sun.transform.rotation = Quaternion.Euler(46f, 38f, 0f);
            QualitySettings.shadowDistance = 60f;

            MeshObject("water", PartyMeshes.Grid(760f, 140), new Vector3(4f, -3.1f, 16f), "water", false);
            BuildFarScenery();
            BuildPathsAndLandmarks();

            for (int i = 0; i < PartyLevel.Blocks.Length; i++)
            {
                PartyBlock block = PartyLevel.Blocks[i];
                Vector3 min = block.Box.Min.ToVector3(), max = block.Box.Max.ToVector3();
                switch (block.Kind)
                {
                    case PartyBlockKind.Grass:
                        Island(min, max);
                        break;
                    case PartyBlockKind.Arena:
                        Cube("arena", new Vector3((min.x + max.x) * 0.5f, 0.008f, (min.z + max.z) * 0.5f), new Vector3(max.x - min.x, 0.024f, max.z - min.z), "sand");
                        break;
                    case PartyBlockKind.Stone:
                        Slab(block.Box, "stone", "stone_top", 0.1f);
                        break;
                    case PartyBlockKind.Conveyor:
                        {
                            float cz = (min.z + max.z) * 0.5f, length = max.x - min.x, width = max.z - min.z;
                            Cube("conveyor-bed", new Vector3((min.x + max.x) * 0.5f, -0.02f, cz), new Vector3(length + 0.5f, 0.06f, width + 0.5f), "dark");
                            // 带面：贴图的 V 方向沿传送方向，每帧滚动
                            GameObject belt = MeshObject("conveyor-belt", PartyMeshes.Quad(), new Vector3((min.x + max.x) * 0.5f, 0.02f, cz), "conveyor", false);
                            belt.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                            belt.transform.localScale = new Vector3(width, 1f, length);
                            conveyorMaterial = belt.GetComponent<Renderer>().material;
                            conveyorMaterial.mainTextureScale = new Vector2(1f, length / 2f);
                            conveyorSpeed = block.Box.SurfaceVelocity.X.ToFloat() / 2f;
                            Cube("conveyor-rail", new Vector3((min.x + max.x) * 0.5f, 0.12f, min.z - 0.12f), new Vector3(length + 0.5f, 0.24f, 0.2f), "hazard");
                            Cube("conveyor-rail", new Vector3((min.x + max.x) * 0.5f, 0.12f, max.z + 0.12f), new Vector3(length + 0.5f, 0.24f, 0.2f), "hazard");
                            foreach (float x in new[] { min.x - 0.1f, max.x + 0.1f })
                            {
                                GameObject roller = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                                Object.Destroy(roller.GetComponent<Collider>());
                                roller.name = "conveyor-roller";
                                roller.transform.SetParent(root, false);
                                roller.transform.localPosition = new Vector3(x, 0f, cz);
                                roller.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                                roller.transform.localScale = new Vector3(0.36f, width * 0.5f + 0.1f, 0.36f);
                                roller.GetComponent<Renderer>().sharedMaterial = assets.GetMaterial("gold");
                                rollers.Add(roller.transform);
                            }
                        }
                        break;
                    case PartyBlockKind.Tree:
                        {
                            Vector3 tPos = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
                            string[] optTrees = { "opt_campustreeb", "opt_pine01", "opt_sm_gentrees_01", "opt_pine02", "opt_tree01" };
                            Transform treeTr = SpawnFit(optTrees[i % optTrees.Length], tPos, i * 47f, new Vector3(2.8f, 4.1f, 2.8f))
                                ?? Spawn(i % 2 == 0 ? "tree-pine" : "tree", tPos, i * 47f, 1.7f);
                            treeModels.Add(treeTr);
                            ApplyFoliageWind(treeTr, 0.085f, 1.6f);
                            RegisterInteractiveProp(InteractKind.PropHarvestTree, "摇树", "小岛大树", tPos, null, 2.6f, 2.5f);
                        }
                        break;
                    case PartyBlockKind.Fence:
                        bool alongX = max.x - min.x > max.z - min.z;
                        Vector3 fPos = new Vector3(Mathf.Floor(min.x) + 0.5f, 0f, Mathf.Floor(min.z) + 0.5f);
                        if (SpawnFit("opt_colorfence", fPos, alongX ? 0f : 90f, new Vector3(1.02f, 0.48f, 0.24f)) == null)
                            Spawn("fence-straight", fPos, alongX ? 180f : 90f);
                        break;
                }
            }

            for (int i = 0; i < PartyLevel.Springs.Length; i++)
            {
                Vector3 min = PartyLevel.Springs[i].Min.ToVector3(), max = PartyLevel.Springs[i].Max.ToVector3();
                Cube("spring-pad", new Vector3((min.x + max.x) * 0.5f, min.y + 0.03f, (min.z + max.z) * 0.5f), new Vector3(max.x - min.x + 0.5f, 0.08f, max.z - min.z + 0.5f), "pad_stripes");
                GameObject halo = MeshObject("spring-halo", PartyMeshes.Quad(), new Vector3((min.x + max.x) * 0.5f, min.y + 0.09f, (min.z + max.z) * 0.5f), "ring", false);
                halo.transform.localScale = Vector3.one * 2.4f;
                springHalos.Add(halo.transform);
                springs.Add(Spawn("spring", new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f), 0f, 1.7f));
            }

            IReadOnlyList<FixPlatform> logicPlatforms = sim.Physics.Platforms;
            for (int i = 0; i < logicPlatforms.Count; i++)
            {
                Vector3 size = logicPlatforms[i].Size.ToVector3();
                Transform platform = Spawn(i == 0 ? "block-moving-large" : "block-moving-blue", Vector3.zero, 0f, new Vector3(size.x, size.y / 0.5f, size.z));
                foreach (Vector2 corner in new[] { new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.06f), new Vector2(0.06f, 0.94f), new Vector2(0.94f, 0.94f) })
                {
                    GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(post.GetComponent<Collider>());
                    post.transform.SetParent(platform, false);
                    post.transform.localScale = new Vector3(0.14f / size.x, 0.9f / (size.y / 0.5f), 0.14f / size.z);
                    post.transform.localPosition = new Vector3(corner.x - 0.5f, 0.5f + 0.45f / (size.y / 0.5f), corner.y - 0.5f);
                    post.GetComponent<Renderer>().sharedMaterial = assets.GetMaterial(i == 0 ? "coral" : "mint");
                }
                platforms.Add(platform);
                var position = new InterpolatedVector3();
                position.Reset(logicPlatforms[i].Current.ToVector3());
                platformPositions.Add(position);
            }

            FixBox arena = PartyLevel.ArenaArea;
            float ax0 = arena.Min.X.ToFloat(), ax1 = arena.Max.X.ToFloat(), az0 = arena.Min.Z.ToFloat(), az1 = arena.Max.Z.ToFloat();
            Transform flag1 = Spawn("flag", new Vector3(ax0 + 0.3f, 0f, az1 - 0.3f), 0f, 2.2f);
            Transform flag2 = Spawn("flag", new Vector3(ax0 + 0.3f, 0f, az0 + 0.5f), 0f, 2.2f);
            Transform flag3 = Spawn("flag", new Vector3(ax1 - 0.5f, 0f, az1 - 0.3f), 0f, 2.2f);
            Transform arenaSign = SpawnMallSignPost(new Vector3(ax0 - 0.32f, 0f, az1 + 0.65f), 200f, "竞技场玩法牌", "F / M 切换竞技玩法!", "gold", 0.72f);
            Transform arenaChest = SpawnFit("opt_chest_b", new Vector3(ax0 - 0.9f, 0f, az1 - 3f), 90f, new Vector3(1.1f, 0.9f, 0.9f))
                ?? Spawn("chest", new Vector3(ax0 - 0.9f, 0f, az1 - 3f), 90f, 1.6f);
            Spawn("coin-gold", new Vector3(ax0 - 0.9f, 1.15f, az1 - 3f), 30f, 1.5f);
            BuildArenaProps();

            Transform ladderTr = Spawn("ladder", new Vector3(-12f, 0f, 5.95f), 0f, new Vector3(1.6f, 1f, 1f));
            Transform barrel1 = Spawn("barrel", new Vector3(-14f, 1f, 7f), 0f, 1.6f);
            Transform barrel2 = Spawn("barrel", new Vector3(-13.9f, 1f, 8.1f), 30f, 1.6f);
            Transform starTr = Spawn("star", new Vector3(-12f, 2.5f, 9f), 0f, 2.2f);
            Transform jewelTr = Spawn("jewel", new Vector3(-12.5f, 3.4f, -8f), 0f, 2f);
            Transform hedge1 = SpawnFit("opt_hedge_01", new Vector3(-2f, 0f, 11f), 0f, new Vector3(1.15f, 1.05f, 1.05f))
                ?? Spawn("hedge", new Vector3(-2f, 0f, 11f), 0f, 2f);
            Transform hedge2 = SpawnFit("opt_hedge_02", new Vector3(2f, 0f, 11f), 0f, new Vector3(1.15f, 1.05f, 1.05f))
                ?? Spawn("hedge", new Vector3(2f, 0f, 11f), 0f, 2f);
            Spawn("poles", new Vector3(16f, -0.4f, 0f), 90f, 1.4f);
            Transform eastChest = SpawnFit("opt_chest_a", new Vector3(28.5f, 0f, 2.5f), -120f, new Vector3(1.2f, 0.95f, 0.95f))
                ?? Spawn("chest", new Vector3(28.5f, 0f, 2.5f), -120f, 1.8f);
            Transform eastRocks = SpawnFit("opt_rock_pile_01", new Vector3(24.8f, 0f, 3.2f), 15f, new Vector3(1.45f, 1.15f, 1.35f))
                ?? Spawn("rocks", new Vector3(24.8f, 0f, 3.2f), 0f, 1.6f);

            if (flag1 != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "竞技场彩旗", new Vector3(ax0 + 0.3f, 0f, az1 - 0.3f), flag1, 2.2f, 1.9f);
            if (flag2 != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "竞技场彩旗", new Vector3(ax0 + 0.3f, 0f, az0 + 0.5f), flag2, 2.2f, 1.9f);
            if (flag3 != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "竞技场彩旗", new Vector3(ax1 - 0.5f, 0f, az1 - 0.3f), flag3, 2.2f, 1.9f);
            if (arenaSign != null) RegisterInteractiveProp(InteractKind.PropArenaMode, "切换玩法", "竞技场玩法牌", new Vector3(ax0 - 0.32f, 0f, az1 + 0.65f), arenaSign, 2.2f, 1.62f);
            if (arenaChest != null) RegisterInteractiveProp(InteractKind.PropChest, "打开", "竞技场宝箱", new Vector3(ax0 - 0.9f, 0f, az1 - 3f), arenaChest, 2.6f, 1.5f);
            if (ladderTr != null) RegisterInteractiveProp(InteractKind.PropFlagSign, "查看", "趣味攀爬梯", new Vector3(-12f, 0f, 5.95f), ladderTr, 2.4f, 1.6f);
            if (barrel1 != null) RegisterInteractiveProp(InteractKind.PropBarrel, "敲桶", "惊喜木桶", new Vector3(-14f, 1f, 7f), barrel1, 2.3f, 1.3f);
            if (barrel2 != null) RegisterInteractiveProp(InteractKind.PropBarrel, "敲桶", "惊喜木桶", new Vector3(-13.9f, 1f, 8.1f), barrel2, 2.3f, 1.3f);
            if (starTr != null) RegisterInteractiveProp(InteractKind.PropToy, "许愿", "幸运大星星", new Vector3(-12f, 2.5f, 9f), starTr, 2.5f, 1.5f);
            if (jewelTr != null) RegisterInteractiveProp(InteractKind.PropHarvestGem, "采集", "高台宝石", new Vector3(-12.5f, 3f, -8f), jewelTr, 2.6f, 1.6f);
            if (hedge1 != null) RegisterInteractiveProp(InteractKind.PropHarvestFlower, "拨开", "北门绿篱", new Vector3(-2f, 0f, 11f), hedge1, 2.2f, 1.1f, 0, true, hasSolidCollider: true);
            if (hedge2 != null) RegisterInteractiveProp(InteractKind.PropHarvestFlower, "拨开", "北门绿篱", new Vector3(2f, 0f, 11f), hedge2, 2.2f, 1.1f, 0, true, hasSolidCollider: true);
            if (eastChest != null) RegisterInteractiveProp(InteractKind.PropChest, "打开", "东岸小岛宝箱", new Vector3(28.5f, 0f, 2.5f), eastChest, 2.8f, 1.5f);
            if (eastRocks != null) RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "东岛晶石堆", new Vector3(24.8f, 0f, 3.2f), eastRocks, 2.3f, 1.1f, 0, true, hasSolidCollider: true);

            BuildCarnivalDressing();

            Scatter("flowers", 12, -14.8f, 14.8f, -10.8f, 10.8f, 1.3f);
            Scatter("flowers-tall", 6, -14.8f, 14.8f, -10.8f, 10.8f, 1.2f);
            Scatter("grass", 16, -15f, 15f, -11f, 11f, 1.2f);
            Scatter("mushrooms", 4, -14.8f, 14.8f, -10.8f, 10.8f, 1.2f);
            Scatter("rocks", 4, -14.8f, 14.8f, -10.8f, 10.8f, 1.15f);
            Scatter("plant", 6, -14.8f, 14.8f, -10.8f, 10.8f, 1.35f);
            Scatter("flowers", 3, 24.8f, 29.2f, -3.2f, 3.2f, 1.3f);

            marker = Cube("local-marker", Vector3.zero, new Vector3(1.3f, 0.02f, 1.3f), "marker").transform;
            marker.gameObject.SetActive(false);
        }
    }
}
