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

        /// <summary>一座岛：顶上是带外沿的草皮，下面是往里收的分层土崖，底部再收一截深色岩石。</summary>
        void Island(Vector3 min, Vector3 max)
        {
            Vector3 size = max - min;
            var center = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
            MeshObject("island-turf", PartyMeshes.Box(new Vector3(size.x + 0.7f, 0.4f, size.z + 0.7f)), center + Vector3.up * (max.y - 0.2f), "grass");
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
            item.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!TryRenderBounds(item.transform, out Bounds bounds)) return item.transform;
            float scale = Mathf.Min(targetSize.x / Mathf.Max(0.001f, bounds.size.x),
                Mathf.Min(targetSize.y / Mathf.Max(0.001f, bounds.size.y), targetSize.z / Mathf.Max(0.001f, bounds.size.z)));
            if (float.IsFinite(scale) && scale > 0.0001f) item.transform.localScale *= scale;
            if (!TryRenderBounds(item.transform, out bounds)) return item.transform;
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
            // 出生广场和通向各区的路
            Decal("plaza", -3.5f, -3.5f, 3.5f, 3.5f, "path");
            Decal("path-north", -1f, 3.5f, 1f, 4.9f, "path");
            Decal("path-north2", -1f, 7.1f, 1f, 9f, "path");
            Decal("path-east", 3.5f, -1f, 15.6f, 1f, "path");
            Decal("path-west", -9.8f, -1f, -3.5f, 1f, "path");
            Decal("path-west2", -9.8f, -7f, -8.2f, -1f, "path");
            Decal("path-arena", 2.2f, -3.4f, 3.9f, -1f, "path");
            Decal("pier", 24.2f, -1f, 26f, 1f, "path");

            // 小游戏场：红白边线和入口拱门
            FixBox arena = PartyLevel.ArenaArea;
            float x0 = arena.Min.X.ToFloat(), x1 = arena.Max.X.ToFloat(), z0 = arena.Min.Z.ToFloat(), z1 = arena.Max.Z.ToFloat();
            Decal("arena-line-n", x0, z1 - 0.35f, x1, z1, "arena_line", 0.05f);
            Decal("arena-line-w", x0, z0, x0 + 0.35f, z1, "arena_line", 0.05f);
            float gate = (x0 + x1) * 0.5f;
            Transform arenaArch = SpawnFit("prop_arch_red", new Vector3(gate, 0f, z1 + 0.2f), 0f, new Vector3(5.4f, 3.9f, 1.5f));
            if (arenaArch == null)
            {
                Cube("gate-post-l", new Vector3(gate - 2.2f, 1.6f, z1 + 0.2f), new Vector3(0.45f, 3.2f, 0.45f), "coral");
                Cube("gate-post-r", new Vector3(gate + 2.2f, 1.6f, z1 + 0.2f), new Vector3(0.45f, 3.2f, 0.45f), "coral");
                Cube("gate-beam", new Vector3(gate, 3.35f, z1 + 0.2f), new Vector3(5.3f, 0.7f, 0.55f), "gold");
                Cube("gate-stripe", new Vector3(gate, 3.35f, z1 + 0.2f), new Vector3(4.6f, 0.3f, 0.62f), "white");
            }
            else
            {
                SpawnFit("prop_banner_1", new Vector3(gate, 3.15f, z1 + 0.05f), 0f, new Vector3(3.8f, 0.85f, 0.25f), false);
            }
            Spawn("coin-gold", new Vector3(gate, 4.0f, z1 + 0.2f), 0f, 3.2f);
            Spawn("star", new Vector3(gate - 2.2f, 3.3f, z1 + 0.2f), 0f, 2f);
            Spawn("star", new Vector3(gate + 2.2f, 3.3f, z1 + 0.2f), 0f, 2f);

            // 高台顶上的护栏和观景点
            for (float x = -14.5f; x <= -10.5f; x += 1f) Spawn("fence-straight", new Vector3(x, 3f, -10.6f), 180f);
            for (float z = -10.5f; z <= -5.5f; z += 1f) Spawn("fence-straight", new Vector3(-14.6f, 3f, z), 90f);
            Spawn("flag", new Vector3(-14.3f, 3f, -5.4f), 0f, 2.4f);
            Spawn("chest", new Vector3(-13.6f, 3f, -9.6f), 45f, 1.8f);
            Spawn("flowers-tall", new Vector3(-11f, 3f, -10f), 0f, 1.6f);

            // 渡船码头的立柱
            Cube("pier-post", new Vector3(15.7f, 0.6f, 1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
            Cube("pier-post", new Vector3(15.7f, 0.6f, -1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
            Cube("pier-post", new Vector3(24.3f, 0.6f, 1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
            Cube("pier-post", new Vector3(24.3f, 0.6f, -1.6f), new Vector3(0.3f, 1.2f, 0.3f), "wood");
        }

        /// <summary>远景：几座雾里的小岛和漂浮的气球，只为了让画面有纵深，不参与任何逻辑。</summary>
        void BuildFarScenery()
        {
            float[,] isles = { { -70f, 85f, 16f }, { 55f, 110f, 22f }, { 120f, 40f, 14f }, { -110f, -20f, 18f }, { 95f, -70f, 12f }, { -40f, -95f, 15f } };
            for (int i = 0; i < isles.GetLength(0); i++)
            {
                float s = isles[i, 2];
                var at = new Vector3(isles[i, 0], -3f, isles[i, 1]);
                string[] islandModels = { "opt_island150g_1", "opt_island270g_1", "opt_floatingisland", "opt_island90g_1", "opt_island450g_1", "opt_island150g_1" };
                if (SpawnFit(islandModels[i % islandModels.Length], at + Vector3.down * (2f + i % 3), i * 37f, new Vector3(s * 1.7f, s * 0.62f, s * 1.35f)) != null) continue;
                MeshObject("far-isle", PartyMeshes.Frustum(new Vector3(s, s * 0.35f, s * 0.8f), new Vector2(0.6f, 0.6f)), at + Vector3.up * s * 0.17f, "far_island", false).transform.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
                MeshObject("far-isle-top", PartyMeshes.Frustum(new Vector3(s * 0.55f, s * 0.3f, s * 0.45f), new Vector2(1.5f, 1.5f)), at + Vector3.up * s * 0.5f, "far_island", false).transform.localRotation = Quaternion.Euler(0f, i * 37f + 20f, 0f);
            }
            string[] colors = { "coral", "gold", "mint" };
            string[] balloonModels = { "opt_hotairballoon", "prop_balloons_pink", "prop_balloons_blue", "opt_hotairballoon", "prop_balloons_pink", "prop_balloons_blue" };
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 51f * Mathf.Deg2Rad;
                Vector3 at = new Vector3(Mathf.Cos(angle) * (38f + i * 5f), 9f + i % 3 * 4f, Mathf.Sin(angle) * (34f + i * 4f));
                Transform fitted = SpawnFit(balloonModels[i % balloonModels.Length], at, i * 31f, balloonModels[i % balloonModels.Length] == "opt_hotairballoon" ? new Vector3(5.2f, 7.2f, 5.2f) : new Vector3(2.5f, 3.3f, 2.5f));
                if (fitted != null)
                {
                    balloons.Add(fitted);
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
                balloons.Add(balloon.transform);
            }
        }

        bool IsFree(float x, float z)
        {
            for (int i = 1; i < PartyLevel.Blocks.Length; i++)
            {
                FixBox b = PartyLevel.Blocks[i].Box;
                if (PartyLevel.Blocks[i].Kind == PartyBlockKind.Grass) continue;
                if (x > b.Min.X.ToFloat() - 0.8f && x < b.Max.X.ToFloat() + 0.8f && z > b.Min.Z.ToFloat() - 0.8f && z < b.Max.Z.ToFloat() + 0.8f) return false;
            }
            for (int i = 0; i < PartyLevel.Springs.Length; i++)
            {
                FixBox b = PartyLevel.Springs[i];
                if (x > b.Min.X.ToFloat() - 0.8f && x < b.Max.X.ToFloat() + 0.8f && z > b.Min.Z.ToFloat() - 0.8f && z < b.Max.Z.ToFloat() + 0.8f) return false;
            }
            return true;
        }

        void Scatter(string model, int count, float minX, float maxX, float minZ, float maxZ, float scale)
        {
            for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)decorRandom.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)decorRandom.NextDouble());
                if (!IsFree(x, z)) continue;
                Transform item = Spawn(model, new Vector3(x, 0f, z), (float)decorRandom.NextDouble() * 360f, scale * (0.8f + (float)decorRandom.NextDouble() * 0.5f));
                if (model != "rocks" && model != "mushrooms")
                {
                    swayers.Add(item);          // 花草会被走过的角色碰得晃起来（纯画面效果）
                    swayState.Add(Vector2.zero);
                }
                i++;
            }
        }

        /// <summary>嘉年华高密度装饰层：只放在玩法边缘和角落，不覆盖碰撞，也不遮挡主路。</summary>
        void BuildCarnivalDressing()
        {
            // 成品岛体外壳：压低到玩法地面以下，只露出岩石/土层/树根轮廓，让程序方块岛变成真正的浮岛。
            SpawnFit("opt_island90g_1", new Vector3(0f, -20.4f, 0f), 12f, new Vector3(39f, 20f, 39f));
            SpawnFit("opt_island270g_1", new Vector3(54f, -21.2f, 0f), -8f, new Vector3(52f, 22f, 42f));

            // 出生岛南侧门面：售票亭、欢迎牌、拱门、雕像和气球，让第一眼就是嘉年华入口。
            SpawnFit("opt_arch_blue", new Vector3(0f, 0f, -10.9f), 180f, new Vector3(5.6f, 4.1f, 1.5f));
            SpawnFit("opt_ticketoffice", new Vector3(-6.8f, 0f, -13.7f), 35f, new Vector3(3.1f, 3.1f, 2.6f));
            SpawnFit("opt_welcomesign", new Vector3(6.2f, 0f, -13.6f), -25f, new Vector3(3.3f, 2.2f, 0.8f));
            SpawnFit("opt_gritsterstatue", new Vector3(0f, 0f, 13.2f), 180f, new Vector3(2.0f, 3.0f, 2.0f));
            SpawnFit("prop_balloons_bundle_00", new Vector3(-3.9f, 0f, -9.4f), 15f, new Vector3(2.0f, 3.0f, 2.0f));
            SpawnFit("prop_balloons_bundle_01", new Vector3(3.9f, 0f, -9.4f), -15f, new Vector3(2.0f, 3.0f, 2.0f));

            // 四个边缘角落放帐篷/摊位/玩具堆，中央广场和逻辑机关保持净空。
            SpawnFit("opt_carnival_tent_1", new Vector3(-18.0f, 0f, -7.8f), 42f, new Vector3(3.5f, 3.8f, 3.5f));
            SpawnFit("opt_carnival_tent_2", new Vector3(18.0f, 0f, -7.6f), -42f, new Vector3(3.4f, 3.8f, 3.4f));
            SpawnFit("opt_carnival_tent_3", new Vector3(-18.0f, 0f, 8.1f), 132f, new Vector3(3.5f, 3.8f, 3.5f));
            SpawnFit("opt_carnival_tent_4", new Vector3(18.0f, 0f, 8.0f), -132f, new Vector3(3.4f, 3.8f, 3.4f));
            SpawnFit("opt_stall1", new Vector3(-8.2f, 0f, 13.8f), 180f, new Vector3(3.1f, 2.8f, 2.0f));
            SpawnFit("opt_stall2", new Vector3(8.2f, 0f, 13.8f), 180f, new Vector3(3.1f, 2.8f, 2.0f));
            SpawnFit("opt_prop_5_toys_unorganizedpile", new Vector3(-5.8f, 0f, 13.2f), 25f, new Vector3(2.2f, 1.2f, 2.2f));
            SpawnFit("opt_prop_5_toys_unorganizedpile_toy1", new Vector3(5.8f, 0f, 13.2f), -25f, new Vector3(2.2f, 1.2f, 2.2f));
            SpawnFit("opt_hammerinflatable", new Vector3(11.6f, 0f, -13.5f), -35f, new Vector3(1.2f, 1.9f, 1.2f));
            SpawnFit("opt_arcademachine01", new Vector3(-9.8f, 0f, -13.5f), 35f, new Vector3(1.3f, 2.0f, 1.0f));
            SpawnFit("opt_vendingmachine", new Vector3(-12.0f, 0f, -13.5f), 35f, new Vector3(1.1f, 1.9f, 0.9f));

            // 道路节点放灯柱、长椅、标牌；尺寸小，只补氛围。
            Vector3[] lampPositions = { new Vector3(-3.8f, 0f, -3.8f), new Vector3(3.8f, 0f, -3.8f), new Vector3(-3.8f, 0f, 3.8f), new Vector3(3.8f, 0f, 3.8f), new Vector3(-9.8f, 0f, 0.8f), new Vector3(15.2f, 0f, 0.8f) };
            for (int i = 0; i < lampPositions.Length; i++) SpawnFit("opt_sm_lamppost", lampPositions[i], i * 31f, new Vector3(0.75f, 2.7f, 0.75f));
            SpawnFit("opt_bench", new Vector3(-6.2f, 0f, -3.7f), 90f, new Vector3(1.8f, 1.0f, 0.75f));
            SpawnFit("opt_bench", new Vector3(6.2f, 0f, -3.7f), -90f, new Vector3(1.8f, 1.0f, 0.75f));
            SpawnFit("opt_prop_picnictable", new Vector3(-10.6f, 0f, 4.4f), 25f, new Vector3(2.1f, 1.2f, 1.6f));
            SpawnFit("opt_signboard", new Vector3(9.9f, 0f, 3.6f), -65f, new Vector3(1.4f, 1.8f, 0.5f));

            // 外圈自然层：真实树、树篱、岩石和花代替纯色草地边缘。
            string[] trees = { "opt_tree01", "opt_sm_gentrees_01", "opt_sm_gentrees_02", "opt_campustreeb", "opt_pine02" };
            Vector2[] treePositions = { new Vector2(-17f, -4f), new Vector2(-17f, 4.5f), new Vector2(17f, -4.5f), new Vector2(17f, 4.2f), new Vector2(-7f, 14f), new Vector2(7f, 14f), new Vector2(-17f, 11f), new Vector2(17f, 11f) };
            for (int i = 0; i < treePositions.Length; i++) SpawnFit(trees[i % trees.Length], new Vector3(treePositions[i].x, 0f, treePositions[i].y), i * 47f, new Vector3(2.0f, 3.5f, 2.0f));
            string[] nature = { "opt_autumn_flower_01", "opt_autumn_flower_02", "opt_autumn_flower_05", "opt_autumn_grass_01", "opt_autumn_grass_02", "opt_autumn_mushroom_01" };
            for (int i = 0; i < 28; i++)
            {
                float angle = i * 0.77f;
                float x = Mathf.Cos(angle) * (12.5f + (i % 3));
                float z = Mathf.Sin(angle) * (8.8f + (i % 2));
                if (Mathf.Abs(x) < 4.5f && Mathf.Abs(z) < 4.5f) continue;
                SpawnFit(nature[i % nature.Length], new Vector3(x, 0f, z), i * 29f, new Vector3(0.8f, 0.65f, 0.8f));
            }

            SpawnFit("opt_heroic_holidays_banner_v1", new Vector3(-9.82f, 1.72f, -8f), 90f, new Vector3(4.6f, 0.9f, 0.3f), false);
            SpawnFit("opt_heroic_holidays_banner_v2", new Vector3(-12.5f, 1.72f, -4.82f), 0f, new Vector3(4.4f, 0.9f, 0.3f), false);
            SpawnFit("opt_prop_carnivalsign", new Vector3(-12.5f, 3.0f, -4.75f), 0f, new Vector3(2.4f, 1.6f, 0.5f));
            SpawnFit("prop_balloons_pink", new Vector3(-10.0f, 3.05f, -10.7f), 20f, new Vector3(1.4f, 2.0f, 1.4f));
            SpawnFit("prop_balloons_blue", new Vector3(-14.8f, 3.05f, -5.0f), -30f, new Vector3(1.4f, 2.0f, 1.4f));

            // 码头和小船：东侧水面不再空。
            SpawnFit("opt_dock001", new Vector3(24.7f, -0.35f, 3.2f), 0f, new Vector3(5f, 1.1f, 2.2f));
            SpawnFit("opt_boat002", new Vector3(28.5f, -2.85f, 5.6f), -35f, new Vector3(4.2f, 2.0f, 2.0f));

            // 游乐园入口和边缘补强：原版设施仍在，先用成品门面和嘉年华设备包住视觉边界。
            SpawnFit("opt_arch_red", new Vector3(35.2f, 0f, 8f), 90f, new Vector3(5.8f, 4.2f, 1.5f));
            SpawnFit("opt_prop_banner_combined", new Vector3(35.3f, 3.0f, 8f), 90f, new Vector3(4.8f, 1.0f, 0.35f), false);
            SpawnFit("opt_carnival_tent_5", new Vector3(40.5f, 0f, 16.8f), 150f, new Vector3(3.8f, 4.0f, 3.8f));
            SpawnFit("opt_carnival_tent_6", new Vector3(69.5f, 0f, 16.2f), -135f, new Vector3(3.8f, 4.0f, 3.8f));
            SpawnFit("opt_carnival_tent_7", new Vector3(69.5f, 0f, -2.5f), -85f, new Vector3(3.8f, 4.0f, 3.8f));
            SpawnFit("opt_foodbuildingtier1", new Vector3(39.5f, 0f, -16.8f), 25f, new Vector3(5.0f, 5.2f, 4.0f));
            SpawnFit("opt_house_01", new Vector3(49.5f, 0f, 17.3f), 180f, new Vector3(5.0f, 4.8f, 4.0f));
            SpawnFit("opt_sm_kiosk", new Vector3(60.5f, 0f, 17.0f), 180f, new Vector3(2.6f, 2.8f, 2.2f));
            SpawnFit("opt_stall3", new Vector3(55.0f, 0f, -17.0f), 10f, new Vector3(3.2f, 2.8f, 2.0f));
            SpawnFit("opt_ft_lg_treehouse", new Vector3(70.0f, 0f, 10.5f), -120f, new Vector3(7.5f, 5.8f, 7.5f));
            SpawnFit("opt_arkseedstatue", new Vector3(45.0f, 0f, 17.0f), 170f, new Vector3(1.8f, 2.8f, 1.8f));
        }

        void BuildEnvironment()
        {
            RenderSettings.skybox = assets.GetMaterial("sky");      // 兜底；有 weather_sky 材质时 WeatherView 会换成带太阳和云的天空
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.85f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.7f, 0.72f, 0.7f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.5f, 0.42f);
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
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(46f, 38f, 0f);
            QualitySettings.shadowDistance = 60f;

            MeshObject("water", PartyMeshes.LowPolyWaterGrid(520f, 110), new Vector3(0f, -3.1f, 0f), "water", false);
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
                        Cube("arena", new Vector3((min.x + max.x) * 0.5f, 0.01f, (min.z + max.z) * 0.5f), new Vector3(max.x - min.x, 0.04f, max.z - min.z), "sand");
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
                            string[] logicTrees = { "opt_campustreeb", "opt_tree01", "opt_campustreeb", "opt_tree01", "opt_campustreeb" };
                            Vector3 treePos = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
                            Transform tree = SpawnFit(logicTrees[i % logicTrees.Length], treePos, i * 47f, new Vector3(1.45f, 2.65f, 1.45f));
                            if (tree == null) tree = Spawn(i % 2 == 0 ? "tree-pine" : "tree", treePos, i * 47f, 1.7f);
                            treeModels.Add(tree);
                            break;
                        }
                    case PartyBlockKind.Fence:
                        bool alongX = max.x - min.x > max.z - min.z;
                        Spawn("fence-straight", new Vector3(Mathf.Floor(min.x) + 0.5f, 0f, Mathf.Floor(min.z) + 0.5f), alongX ? 180f : 90f);
                        break;
                }
            }

            for (int i = 0; i < PartyLevel.Springs.Length; i++)
            {
                Vector3 min = PartyLevel.Springs[i].Min.ToVector3(), max = PartyLevel.Springs[i].Max.ToVector3();
                Cube("spring-pad", new Vector3((min.x + max.x) * 0.5f, 0.03f, (min.z + max.z) * 0.5f), new Vector3(max.x - min.x + 0.5f, 0.08f, max.z - min.z + 0.5f), "pad_stripes");
                GameObject halo = MeshObject("spring-halo", PartyMeshes.Quad(), new Vector3((min.x + max.x) * 0.5f, 0.09f, (min.z + max.z) * 0.5f), "ring", false);
                halo.transform.localScale = Vector3.one * 2.4f;
                springHalos.Add(halo.transform);
                springs.Add(Spawn("spring", new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f), 0f, 1.7f));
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
            Spawn("flag", new Vector3(ax0 + 0.3f, 0f, az1 - 0.3f), 0f, 2.2f);
            Spawn("flag", new Vector3(ax0 + 0.3f, 0f, az0 + 0.5f), 0f, 2.2f);
            Spawn("flag", new Vector3(ax1 - 0.5f, 0f, az1 - 0.3f), 0f, 2.2f);
            Spawn("sign", new Vector3(ax0 - 0.8f, 0f, az1 + 0.8f), 200f, 2f);
            Spawn("chest", new Vector3(ax0 - 0.9f, 0f, az1 - 3f), 90f, 1.6f);
            Spawn("coin-gold", new Vector3(ax0 - 0.9f, 1.1f, az1 - 3f), 30f, 1.5f);

            Spawn("ladder", new Vector3(-12f, 0f, 5.95f), 0f, new Vector3(1.6f, 1f, 1f));
            Spawn("barrel", new Vector3(-14f, 1f, 7f), 0f, 1.6f);
            Spawn("barrel", new Vector3(-13.9f, 1f, 8.1f), 30f, 1.6f);
            Spawn("star", new Vector3(-12f, 2.5f, 9f), 0f, 2.2f);
            Spawn("jewel", new Vector3(-12.5f, 3.4f, -8f), 0f, 2f);
            Spawn("hedge", new Vector3(-2f, 0f, 11f), 0f, 2f);
            Spawn("hedge", new Vector3(2f, 0f, 11f), 0f, 2f);
            Spawn("poles", new Vector3(16f, -0.4f, 0f), 90f, 1.4f);
            Spawn("tree-pine-small", new Vector3(29f, 0f, -3f), 0f, 1.8f);
            Spawn("chest", new Vector3(28.5f, 0f, 2.5f), -120f, 1.8f);
            Spawn("rocks", new Vector3(24.8f, 0f, 3.2f), 0f, 1.6f);

            BuildCarnivalDressing();

            Scatter("flowers", 22, -15f, 15f, -11f, 11f, 1.4f);
            Scatter("flowers-tall", 12, -15f, 15f, -11f, 11f, 1.3f);
            Scatter("grass", 30, -15.5f, 15.5f, -11.5f, 11.5f, 1.3f);
            Scatter("mushrooms", 6, -15f, 15f, -11f, 11f, 1.3f);
            Scatter("rocks", 6, -15f, 15f, -11f, 11f, 1.2f);
            Scatter("plant", 10, -15f, 15f, -11f, 11f, 1.5f);
            Scatter("flowers", 5, 24.5f, 29.5f, -3.5f, 3.5f, 1.4f);

            marker = Cube("local-marker", Vector3.zero, new Vector3(1.3f, 0.02f, 1.3f), "marker").transform;
            marker.gameObject.SetActive(false);
        }
    }
}
