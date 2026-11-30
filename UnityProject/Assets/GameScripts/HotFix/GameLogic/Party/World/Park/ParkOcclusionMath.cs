using System.Collections.Generic;
using LobbySync.Physics;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>镜头遮挡判断用的盒子（浮点，画面层专用）。</summary>
    public struct OccluderBox
    {
        public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
        public int Group;
        public ParkBlockKind Kind;
        /// <summary>在 PartyParkLevel.Blocks 里的序号。</summary>
        public int BlockIndex;
    }

    /// <summary>
    /// 镜头遮挡的纯函数：线段和盒子相交、哪些设施的屋顶和墙要淡出、镜头最远能放多远。
    /// 不引用 UnityEngine，控制台里可以直接检查。
    /// </summary>
    public static class ParkOcclusionMath
    {
        /// <summary>会被淡出的种类（墙、屋顶）。</summary>
        public static bool IsFadeKind(ParkBlockKind kind) => kind == ParkBlockKind.Wall || kind == ParkBlockKind.Roof;

        /// <summary>淡不掉、只能让镜头拉近的种类（假山、塔台、大门）。</summary>
        public static bool IsPullInKind(ParkBlockKind kind) => kind == ParkBlockKind.Rock || kind == ParkBlockKind.Tower || kind == ParkBlockKind.Gate;

        /// <summary>把关卡的块换成遮挡盒子（全部块都换，种类由调用的函数筛）。</summary>
        public static OccluderBox[] BuildOccluders()
        {
            ParkBlock[] blocks = PartyParkLevel.Blocks;
            var result = new OccluderBox[blocks.Length];
            for (int i = 0; i < blocks.Length; i++)
            {
                FixBox b = blocks[i].Box;
                result[i] = new OccluderBox
                {
                    MinX = b.Min.X.ToFloat(), MinY = b.Min.Y.ToFloat(), MinZ = b.Min.Z.ToFloat(),
                    MaxX = b.Max.X.ToFloat(), MaxY = b.Max.Y.ToFloat(), MaxZ = b.Max.Z.ToFloat(),
                    Group = blocks[i].Group, Kind = blocks[i].Kind, BlockIndex = i
                };
            }
            return result;
        }

        /// <summary>
        /// 线段 a→b 和盒子相交吗（盒子每边先向外扩 pad）。相交时 tEnter、tExit 是线段参数（0 在 a，1 在 b）。
        /// 线段完全在盒子里也算相交（tEnter = 0，tExit = 1）。
        /// </summary>
        public static bool SegmentBox(float ax, float ay, float az, float bx, float by, float bz, in OccluderBox box, float pad, out float tEnter, out float tExit)
        {
            tEnter = 0f;
            tExit = 1f;
            return Slab(ax, bx - ax, box.MinX - pad, box.MaxX + pad, ref tEnter, ref tExit) &&
                   Slab(ay, by - ay, box.MinY - pad, box.MaxY + pad, ref tEnter, ref tExit) &&
                   Slab(az, bz - az, box.MinZ - pad, box.MaxZ + pad, ref tEnter, ref tExit);
        }

        static bool Slab(float origin, float delta, float min, float max, ref float tEnter, ref float tExit)
        {
            if (delta > -1e-7f && delta < 1e-7f) return origin >= min && origin <= max;
            float t0 = (min - origin) / delta, t1 = (max - origin) / delta;
            if (t0 > t1) { float swap = t0; t0 = t1; t1 = swap; }
            if (t0 > tEnter) tEnter = t0;
            if (t1 < tExit) tExit = t1;
            return tEnter <= tExit;
        }

        /// <summary>
        /// 镜头在 (cx,cy,cz)、看着 (tx,ty,tz)（一般取角色胸口）时哪些东西要淡出。
        /// 返回值是设施编号的位集合（第 g 位 = ParkGroup g）：这些设施的屋顶整个淡出。
        /// hitBlocks 里是被视线穿过的墙和屋顶在 PartyParkLevel.Blocks 里的序号（只淡这几块墙）。
        /// 规则：
        ///   1. 视线穿过某个 Wall / Roof 块 → 这一块进 hitBlocks，它的设施进位集合；
        ///   2. 目标站在某个 Roof 块正下方（在屋里）→ 这个设施进位集合，即使视线是从门洞穿进来的。
        /// 目标自己贴着的墙不算：视线靠目标那头缩短 targetClearance 米。
        /// </summary>
        public static int FadeGroups(IReadOnlyList<OccluderBox> boxes, float cx, float cy, float cz, float tx, float ty, float tz,
            List<int> hitBlocks, float targetClearance = 0.3f)
        {
            hitBlocks?.Clear();
            int mask = 0;
            float dx = tx - cx, dy = ty - cy, dz = tz - cz;
            float length = (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            float keep = length > targetClearance ? (length - targetClearance) / length : 0f;
            float ex = cx + dx * keep, ey = cy + dy * keep, ez = cz + dz * keep;
            for (int i = 0; i < boxes.Count; i++)
            {
                OccluderBox box = boxes[i];
                if (!IsFadeKind(box.Kind)) continue;
                if (keep > 0f && SegmentBox(cx, cy, cz, ex, ey, ez, box, 0f, out _, out _))
                {
                    hitBlocks?.Add(box.BlockIndex);
                    mask |= 1 << box.Group;
                }
                else if (box.Kind == ParkBlockKind.Roof && tx >= box.MinX && tx <= box.MaxX && tz >= box.MinZ && tz <= box.MaxZ && ty < box.MinY)
                {
                    mask |= 1 << box.Group;
                }
            }
            return mask;
        }

        /// <summary>目标在哪座房子里（正上方有 Roof 块）：返回设施编号，不在屋里返回 -1。</summary>
        public static int IndoorGroup(IReadOnlyList<OccluderBox> boxes, float tx, float ty, float tz)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                OccluderBox box = boxes[i];
                if (box.Kind == ParkBlockKind.Roof && tx >= box.MinX && tx <= box.MaxX && tz >= box.MinZ && tz <= box.MaxZ && ty < box.MinY) return box.Group;
            }
            return -1;
        }

        /// <summary>
        /// 从 (ox,oy,oz) 沿单位方向 (dx,dy,dz) 最远能把镜头放多远而不钻进淡不掉的块（假山、塔台、大门）。
        /// 起点本来就在某个块的范围里（比如人在山洞里、站在门洞下）时这一块不算。
        /// 被挡住时返回 max(minDistance, 撞上的距离 - back)，否则返回 wanted。
        /// </summary>
        public static float ClearDistance(IReadOnlyList<OccluderBox> boxes, float ox, float oy, float oz, float dx, float dy, float dz,
            float wanted, float minDistance = 3.5f, float pad = 0.35f, float back = 0.5f)
        {
            float bx = ox + dx * wanted, by = oy + dy * wanted, bz = oz + dz * wanted;
            float nearest = wanted;
            for (int i = 0; i < boxes.Count; i++)
            {
                OccluderBox box = boxes[i];
                if (!IsPullInKind(box.Kind)) continue;
                if (!SegmentBox(ox, oy, oz, bx, by, bz, box, pad, out float tEnter, out _)) continue;
                if (tEnter <= 0f) continue;      // 起点在这一块（扩了 pad）里面
                float d = tEnter * wanted;
                if (d < nearest) nearest = d;
            }
            if (nearest >= wanted) return wanted;
            float result = nearest - back;
            return result < minDistance ? minDistance : result;
        }
    }
}
