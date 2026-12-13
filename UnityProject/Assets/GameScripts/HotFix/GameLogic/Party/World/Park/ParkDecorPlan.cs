using System.Globalization;
using System.Text;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>设施招牌的位置。</summary>
    public struct ParkSignSpot
    {
        public int Group;
        public float X, Y, Z;
        /// <summary>招牌正面（有字的一面）朝哪儿：0 = 朝南（-Z，默认镜头正好看得到），90 = 朝西，180 = 朝北，270 = 朝东。</summary>
        public float Yaw;
        /// <summary>true：立在地上的双面牌（两根柱子，Y 是地面高度）；false：挂在墙上或横梁上的单面牌（Y 是板中心高度）。</summary>
        public bool Standing;
    }

    /// <summary>一根指路牌：柱子位置和从上到下的几块板。板一律正面朝南，方向靠字里的箭头表示（↑ 北，→ 东）。</summary>
    public struct ParkWaypost
    {
        public float X, Z;
        public string[] Lines;
    }

    /// <summary>一件只在画面层的装饰物。</summary>
    public struct ParkDecorItem
    {
        public string Model;
        public float X, Z, Yaw;
    }

    /// <summary>
    /// 只在画面层的摆设方案：引导路、招牌、指路牌、装饰物的位置。手写的坐标，由控制台检查确认
    /// 没有压在碰撞块、触发区、轨道、水池上（Checks/Program.cs）。小地图底图也按这里的路画（gen_minimap.py 读导出的 json）。
    /// 纯 C#，不引用 UnityEngine；这些都不进逻辑。
    /// </summary>
    public static class ParkDecorPlan
    {
        /// <summary>引导路（贴地薄片）：x0, z0, x1, z1。</summary>
        public static readonly float[,] Roads =
        {
            { 36f, 5.5f, 44f, 10.5f },          // 大门里的入口广场（出生点在这儿）
            { 37.7f, 10.5f, 39.3f, 12f },       // 广场 → 小超市门口
            { 39.6f, -13f, 41.2f, 5.5f },       // 南北主路：广场 → 小房子门口（滑梯和蹦床中间）
            { 41.2f, -12.6f, 53.4f, -11.2f },   // 南边横路：→ 咖啡厅
            { 49.2f, -13f, 50.8f, -12.6f },     // 咖啡厅门口
            { 41.2f, 0.6f, 62f, 2.4f },         // 中间横路：过山车站台南边一路向东
            { 60.2f, 2.4f, 62f, 12.8f },        // 东边竖路：→ 假山山洞口
            { 62f, -4f, 63.6f, 0.6f },          // → 泳池北沿
            { 44.0f, 17.2f, 60.2f, 18.8f },     // 北岸横路：串联东西北侧，绕行过山车高架下方
            { 51.4f, 17.2f, 54.6f, 20.0f }      // 摩天轮栈桥引导路（过山车高架桥洞下直通海滨栈桥）
        };

        static ParkSignSpot Sign(int group, float x, float y, float z, float yaw, bool standing)
        {
            return new ParkSignSpot { Group = group, X = x, Y = y, Z = z, Yaw = yaw, Standing = standing };
        }

        /// <summary>设施招牌。名字取 PartyParkLevel.Facilities[Group].Name。</summary>
        public static readonly ParkSignSpot[] Signs =
        {
            Sign(ParkGroup.Gate, 33.92f, 3.7f, 8f, 90f, false),         // 大门横梁西面（从桥上走过来看得到）
            Sign(ParkGroup.Gate, 36.08f, 3.7f, 8f, 270f, false),        // 大门横梁东面
            Sign(ParkGroup.Market, 38.5f, 2.32f, 11.9f, 0f, false),     // 门楣上（门朝南）
            Sign(ParkGroup.House, 40f, 2.32f, -12.9f, 180f, false),     // 门朝北
            Sign(ParkGroup.Cafe, 50f, 2.32f, -12.9f, 180f, false),
            Sign(ParkGroup.Rockery, 62.6f, 0f, 5.2f, 0f, true),
            Sign(ParkGroup.Slide, 36.2f, 0f, -1.4f, 0f, true),
            Sign(ParkGroup.Trampoline, 44f, 0f, -6.2f, 0f, true),
            Sign(ParkGroup.Swing, 48.6f, 0f, -4.6f, 0f, true),
            Sign(ParkGroup.Coaster, 56.6f, 0f, 3.5f, 0f, true),
            Sign(ParkGroup.WaterPark, 61.2f, 0f, -3.3f, 0f, true),
            Sign(ParkGroup.GlassWalk, 53.2f, 0f, -1.2f, 0f, true)
        };

        public static readonly ParkWaypost[] Wayposts =
        {
            new ParkWaypost { X = 42.1f, Z = 4.9f, Lines = new[] { "↑ 小超市 · 摩天轮", "过山车 →", "↓ 滑梯 蹦床" } },
            new ParkWaypost { X = 48.2f, Z = -11.0f, Lines = new[] { "← 小房子", "↓ 咖啡厅", "↑ 秋千" } },
            new ParkWaypost { X = 62.7f, Z = 3.1f, Lines = new[] { "↑ 假山 · 摩天轮", "↓ 水上乐园", "← 玻璃栈道" } },
            new ParkWaypost { X = 56.5f, Z = 19.6f, Lines = new[] { "海滨摩天轮", "↑ 栈桥登乘区", "双人观景座舱" } }
        };

        static ParkDecorItem D(string model, float x, float z, float yaw = 0f) => new ParkDecorItem { Model = model, X = x, Z = z, Yaw = yaw };

        /// <summary>装饰物（模型名见 ParkAssetList）。关键实体柱/椅/树干同步在 PartyArchipelagoLevel 加碰撞。</summary>
        public static readonly ParkDecorItem[] Decor =
        {
            D(ParkAssetList.Lantern, 36.5f, 3.6f), D(ParkAssetList.Lantern, 44.6f, 4.1f), D(ParkAssetList.Lantern, 39.8f, -5.2f),
            D(ParkAssetList.Lantern, 45.6f, -10.4f), D(ParkAssetList.Lantern, 52.5f, -10.5f), D(ParkAssetList.Lantern, 48.1f, -0.1f),
            D(ParkAssetList.Lantern, 56.4f, -0.1f), D(ParkAssetList.Lantern, 59.7f, 3.2f), D(ParkAssetList.Lantern, 61f, 14f),
            D(ParkAssetList.Bench, 37.2f, 4.4f, 0f), D(ParkAssetList.Bench, 43f, 11.2f, 180f), D(ParkAssetList.Bench, 45.6f, -0.1f, 0f), D(ParkAssetList.Bench, 64.8f, 3.2f, 0f),
            D(ParkAssetList.Trash, 44.2f, 11.2f), D(ParkAssetList.Trash, 55.2f, 2.9f),
            D(ParkAssetList.Tree, 35.2f, 2f), D(ParkAssetList.Tree, 42.9f, 19.0f),
            D(ParkAssetList.Tree, 62.5f, 19.0f), D(ParkAssetList.Tree, 73.2f, 3f),
            D(ParkAssetList.Tree, 34.8f, -18.5f), D(ParkAssetList.Tree, 55f, -16f),
            D(ParkAssetList.Palm, 59.5f, -2.6f), D(ParkAssetList.Palm, 66.2f, -2.2f), D(ParkAssetList.Palm, 72.6f, -3.4f),
            D(ParkAssetList.Lounger, 64.0f, -2.8f, 180f), D(ParkAssetList.Lounger, 67.6f, -2.8f, 180f), D(ParkAssetList.Lounger, 69.6f, -2.8f, 180f), D(ParkAssetList.Lounger, 71.2f, -2.8f, 180f),
            D(ParkAssetList.Parasol, 64.8f, -2.1f), D(ParkAssetList.Parasol, 70.4f, -2.3f),
            D(ParkAssetList.Rock, 72.6f, 5.3f, 40f), D(ParkAssetList.Rock, 61.4f, 17.2f, 110f), D(ParkAssetList.Rock, 66f, 18.7f, 200f), D(ParkAssetList.Rock, 70.8f, 5.3f, 290f),
            D(ParkAssetList.RideEntrance, 47.2f, 3.6f, 90f)
        };

        /// <summary>深水区的浮标（在水面上，不走 IsFree 检查）：x, z。</summary>
        public static readonly float[,] Buoys = { { 69.2f, -7.8f }, { 72f, -17.5f }, { 68.5f, -18f } };

        /// <summary>气球串：x, 底部高度, z。前两串放在门柱外侧避免被大门彩虹拱门穿模，第三串远离过山车。</summary>
        public static readonly float[,] Balloons = { { 35f, 4f, 4.4f }, { 35f, 4f, 11.6f }, { 42.6f, 0f, 12.6f } };

        public static bool OnRoad(float x, float z, float pad)
        {
            for (int i = 0; i < Roads.GetLength(0); i++)
                if (x > Roads[i, 0] - pad && x < Roads[i, 2] + pad && z > Roads[i, 1] - pad && z < Roads[i, 3] + pad) return true;
            return false;
        }

        static bool InFootprint(FixBox box, float x, float z, float pad)
        {
            return x > box.Min.X.ToFloat() - pad && x < box.Max.X.ToFloat() + pad && z > box.Min.Z.ToFloat() - pad && z < box.Max.Z.ToFloat() + pad;
        }

        static float DistanceToPath(FixVec3[] path, bool closed, float x, float z)
        {
            float best = float.MaxValue;
            int segments = closed ? path.Length : path.Length - 1;
            for (int i = 0; i < segments; i++)
            {
                float ax = path[i].X.ToFloat(), az = path[i].Z.ToFloat();
                float bx = path[(i + 1) % path.Length].X.ToFloat(), bz = path[(i + 1) % path.Length].Z.ToFloat();
                float dx = bx - ax, dz = bz - az, lengthSqr = dx * dx + dz * dz;
                float t = lengthSqr > 1e-8f ? ((x - ax) * dx + (z - az) * dz) / lengthSqr : 0f;
                t = t < 0f ? 0f : (t > 1f ? 1f : t);
                float px = ax + dx * t - x, pz = az + dz * t - z;
                float d = (float)System.Math.Sqrt(px * px + pz * pz);
                if (d < best) best = d;
            }
            return best;
        }

        /// <summary>
        /// 这个位置能不能放一件半径 radius 的装饰物：在岛的草地上，不压碰撞块、触发区、水池、滑道、轨道、秋千的摆动范围。
        /// 不看路（要不要避开路由调用方用 OnRoad 判断）。返回 null 表示可以放，否则是原因。
        /// </summary>
        public static string WhyBlocked(float x, float z, float radius)
        {
            ParkBlock[] blocks = PartyParkLevel.Blocks;
            bool onGround = false;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (blocks[i].Kind == ParkBlockKind.Ground) { onGround |= InFootprint(blocks[i].Box, x, z, -radius); continue; }
                if (blocks[i].Kind == ParkBlockKind.Bridge) continue;
                if (InFootprint(blocks[i].Box, x, z, radius)) return "压在第 " + i + " 块（" + blocks[i].Kind + "，设施 " + blocks[i].Group + "）上";
            }
            if (!onGround) return "不在岛的草地上";
            for (int i = 0; i < PartyParkLevel.Triggers.Length; i++)
                if (InFootprint(PartyParkLevel.Triggers[i].Area, x, z, radius)) return "在触发区 " + PartyParkLevel.Triggers[i].Id + " 里";
            if (DistanceToPath(PartyParkLevel.CoasterTrack, true, x, z) < 1.1f + radius) return "离过山车轨道太近";
            if (DistanceToPath(PartyParkLevel.SlidePath, false, x, z) < 0.9f + radius) return "离滑梯滑道太近";
            if (DistanceToPath(PartyParkLevel.WaterSlidePath, false, x, z) < 0.9f + radius) return "离水滑梯滑道太近";
            for (int i = 0; i < PartyParkLevel.Swings.Length; i++)
            {
                float px = PartyParkLevel.Swings[i].Pivot.X.ToFloat(), pz = PartyParkLevel.Swings[i].Pivot.Z.ToFloat(), reach = PartyParkLevel.Swings[i].RopeLength.ToFloat() + 0.3f;
                if (x > px - 0.8f - radius && x < px + 0.8f + radius && z > pz - reach - radius && z < pz + reach + radius) return "在秋千 " + i + " 的摆动范围里";
            }
            for (int i = 0; i < PartyParkLevel.Spawns.Length; i++)
            {
                float dx = PartyParkLevel.Spawns[i].X.ToFloat() - x, dz = PartyParkLevel.Spawns[i].Z.ToFloat() - z;
                if (dx * dx + dz * dz < (0.6f + radius) * (0.6f + radius)) return "压在出生点 " + i + " 上";
            }
            return null;
        }

        public static bool IsFree(float x, float z, float radius) => WhyBlocked(x, z, radius) == null;

        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>导出给 gen_minimap.py 用的 json（路、招牌、指路牌）。</summary>
        public static string ToJson()
        {
            var s = new StringBuilder();
            s.Append("{\n  \"roads\": [");
            for (int i = 0; i < Roads.GetLength(0); i++)
                s.Append(i > 0 ? ", " : "").Append('[').Append(F(Roads[i, 0])).Append(", ").Append(F(Roads[i, 1])).Append(", ").Append(F(Roads[i, 2])).Append(", ").Append(F(Roads[i, 3])).Append(']');
            s.Append("],\n  \"signs\": [");
            for (int i = 0; i < Signs.Length; i++)
                s.Append(i > 0 ? ", " : "").Append("{\"group\": ").Append(Signs[i].Group).Append(", \"x\": ").Append(F(Signs[i].X)).Append(", \"z\": ").Append(F(Signs[i].Z))
                    .Append(", \"standing\": ").Append(Signs[i].Standing ? "true" : "false").Append('}');
            s.Append("],\n  \"wayposts\": [");
            for (int i = 0; i < Wayposts.Length; i++)
                s.Append(i > 0 ? ", " : "").Append('[').Append(F(Wayposts[i].X)).Append(", ").Append(F(Wayposts[i].Z)).Append(']');
            s.Append("],\n  \"trees\": [");
            bool first = true;
            for (int i = 0; i < Decor.Length; i++)
            {
                if (Decor[i].Model != ParkAssetList.Tree && Decor[i].Model != ParkAssetList.Palm) continue;
                s.Append(first ? "" : ", ").Append('[').Append(F(Decor[i].X)).Append(", ").Append(F(Decor[i].Z)).Append(']');
                first = false;
            }
            s.Append("]\n}\n");
            return s.ToString();
        }
    }
}
