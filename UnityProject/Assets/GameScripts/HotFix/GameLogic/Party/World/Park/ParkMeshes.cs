using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 拼网格的小工具：一堆不共用顶点的三角面（低多边形的硬边效果），每个面都带一个“朝外”的方向，
    /// 绕序由它自动纠正，所以不用操心顶点顺序。只用 Vector3 的纯托管运算（不用 Quaternion），
    /// 控制台里可以不启动 Unity 就检查顶点数、包围盒和封闭体积。
    /// </summary>
    public sealed class ParkGeo
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color32> Colors = new List<Color32>();
        public readonly List<List<int>> Submeshes = new List<List<int>> { new List<int>() };
        /// <summary>之后加的面写进哪个子网格、用什么顶点色。</summary>
        public int Submesh;
        public Color32 Color = new Color32(255, 255, 255, 255);
        /// <summary>贴图每多少米重复一次。</summary>
        public float Tile = 4f;

        public int TriangleCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Submeshes.Count; i++) n += Submeshes[i].Count / 3;
                return n;
            }
        }

        List<int> Indices()
        {
            while (Submeshes.Count <= Submesh) Submeshes.Add(new List<int>());
            return Submeshes[Submesh];
        }

        Vector2 Uv(Vector3 p, Vector3 outward)
        {
            float ax = Mathf.Abs(outward.x), ay = Mathf.Abs(outward.y), az = Mathf.Abs(outward.z);
            if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) / Tile;
            if (ax >= az) return new Vector2(p.z, p.y) / Tile;
            return new Vector2(p.x, p.y) / Tile;
        }

        int Add(Vector3 p, Vector3 outward)
        {
            Vertices.Add(p);
            Uvs.Add(Uv(p, outward));
            Colors.Add(Color);
            return Vertices.Count - 1;
        }

        /// <summary>三角面。Unity 里正面的法线方向是 cross(b-a, c-a)；和 outward 反了就自动翻过来。</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, outward) < 0f) { Vector3 swap = b; b = c; c = swap; }
            List<int> indices = Indices();
            indices.Add(Add(a, outward));
            indices.Add(Add(b, outward));
            indices.Add(Add(c, outward));
        }

        /// <summary>四边面，a、b、c、d 按一圈的顺序给（顺逆时针都行）。</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, outward) < 0f) { Vector3 swap = b; b = d; d = swap; }
            List<int> indices = Indices();
            int i0 = Add(a, outward), i1 = Add(b, outward), i2 = Add(c, outward), i3 = Add(d, outward);
            indices.Add(i0); indices.Add(i1); indices.Add(i2);
            indices.Add(i0); indices.Add(i2); indices.Add(i3);
        }

        /// <summary>凸多边形（一圈点），从中心点扇形展开。</summary>
        public void Fan(IList<Vector3> loop, Vector3 outward)
        {
            Vector3 center = Vector3.zero;
            for (int i = 0; i < loop.Count; i++) center += loop[i];
            center /= loop.Count;
            for (int i = 0; i < loop.Count; i++) Tri(center, loop[i], loop[(i + 1) % loop.Count], outward);
        }

        /// <summary>轴对齐的方块。</summary>
        public void Box(Vector3 center, Vector3 size) => OrientedBox(center, Vector3.right, Vector3.up, Vector3.forward, size.x * 0.5f, size.y * 0.5f, size.z * 0.5f);

        /// <summary>任意朝向的方块：right、up、forward 是三个互相垂直的单位方向，hx、hy、hz 是半长。</summary>
        public void OrientedBox(Vector3 center, Vector3 right, Vector3 up, Vector3 forward, float hx, float hy, float hz)
        {
            Vector3 x = right * hx, y = up * hy, z = forward * hz;
            Quad(center + y - x - z, center + y - x + z, center + y + x + z, center + y + x - z, up);
            Quad(center - y - x - z, center - y - x + z, center - y + x + z, center - y + x - z, -up);
            Quad(center + x - y - z, center + x - y + z, center + x + y + z, center + x + y - z, right);
            Quad(center - x - y - z, center - x - y + z, center - x + y + z, center - x + y - z, -right);
            Quad(center + z - x - y, center + z - x + y, center + z + x + y, center + z + x - y, forward);
            Quad(center - z - x - y, center - z - x + y, center - z + x + y, center - z + x - y, -forward);
        }

        /// <summary>从 a 到 b 的圆柱（两头半径可以不同），sides 边。</summary>
        public void Tube(Vector3 a, Vector3 b, float radiusA, float radiusB, int sides, bool capA = true, bool capB = true)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-10f) return;
            axis.Normalize();
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            var ringA = new Vector3[sides];
            var ringB = new Vector3[sides];
            var radial = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                radial[i] = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                ringA[i] = a + radial[i] * radiusA;
                ringB[i] = b + radial[i] * radiusB;
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Quad(ringA[i], ringA[j], ringB[j], ringB[i], radial[i] + radial[j]);
            }
            if (capA && radiusA > 1e-5f) Fan(ringA, -axis);
            if (capB && radiusB > 1e-5f) Fan(ringB, axis);
        }

        public void Tube(Vector3 a, Vector3 b, float radius, int sides, bool caps = true) => Tube(a, b, radius, radius, sides, caps, caps);

        /// <summary>
        /// 一串点数相同的圈依次连成筒（比如上下两圈连成棱柱）。朝外的方向取“面的中心 - 相邻两圈的中心”，
        /// 所以每一圈必须是凸的、绕着同一根轴。capFirst、capLast 给两头封口时朝外的方向（零向量 = 不封）。
        /// </summary>
        public void Rings(IList<Vector3[]> rings, Vector3 capFirst, Vector3 capLast)
        {
            for (int r = 0; r + 1 < rings.Count; r++)
            {
                Vector3[] lower = rings[r], upper = rings[r + 1];
                Vector3 middle = Vector3.zero;
                for (int i = 0; i < lower.Length; i++) middle += lower[i] + upper[i];
                middle /= lower.Length * 2;
                for (int i = 0; i < lower.Length; i++)
                {
                    int j = (i + 1) % lower.Length;
                    Vector3 center = (lower[i] + lower[j] + upper[i] + upper[j]) * 0.25f;
                    Quad(lower[i], lower[j], upper[j], upper[i], center - middle);
                }
            }
            if (capFirst != Vector3.zero) Fan(rings[0], capFirst);
            if (capLast != Vector3.zero) Fan(rings[rings.Count - 1], capLast);
        }

        /// <summary>
        /// 把一个二维截面（x 沿 right、y 沿 up）沿一串坐标架扫出来。截面是闭合多边形，可以是凹的。
        /// closedPath：最后一个坐标架接回第一个。
        /// caps：0 不封口；1 截面是凸的，用扇形封；2 截面是“带子”（前一半点和倒着的后一半点一一对应，比如 U 形槽），按带子封。
        /// </summary>
        public void Sweep(IList<Vector2> profile, Vector3[] centers, Vector3[] rights, Vector3[] ups, bool closedPath, int caps)
        {
            int m = profile.Count, n = centers.Length;
            float area = 0f;
            for (int k = 0; k < m; k++)
            {
                Vector2 p = profile[k], q = profile[(k + 1) % m];
                area += p.x * q.y - q.x * p.y;
            }
            float sign = area >= 0f ? 1f : -1f;      // 逆时针时每条边朝外的法线是 (dy, -dx)
            var points = new Vector3[n, m];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < m; k++)
                    points[i, k] = centers[i] + rights[i] * profile[k].x + ups[i] * profile[k].y;
            int segments = closedPath ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % n;
                for (int k = 0; k < m; k++)
                {
                    int l = (k + 1) % m;
                    Vector2 edge = profile[l] - profile[k];
                    Vector3 outward = (rights[i] * edge.y - ups[i] * edge.x) * sign;
                    Quad(points[i, k], points[i, l], points[j, l], points[j, k], outward);
                }
            }
            if (closedPath || caps == 0) return;
            for (int end = 0; end < 2; end++)
            {
                int i = end == 0 ? 0 : n - 1;
                Vector3 forward = Vector3.Cross(rights[i], ups[i]);
                Vector3 outward = end == 0 ? -forward : forward;
                if (caps == 1)
                {
                    var loop = new Vector3[m];
                    for (int k = 0; k < m; k++) loop[k] = points[i, k];
                    Fan(loop, outward);
                }
                else
                {
                    for (int k = 0; k + 1 < m / 2; k++)
                        Quad(points[i, k], points[i, k + 1], points[i, m - 2 - k], points[i, m - 1 - k], outward);
                }
            }
        }

        /// <summary>封闭网格的体积（朝外的面算正）。绕序全对时是正数，用来在控制台里检查。</summary>
        public float SignedVolume()
        {
            double sum = 0.0;
            for (int s = 0; s < Submeshes.Count; s++)
            {
                List<int> t = Submeshes[s];
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = Vertices[t[i]], b = Vertices[t[i + 1]], c = Vertices[t[i + 2]];
                    sum += Vector3.Dot(a, Vector3.Cross(b, c));
                }
            }
            return (float)(sum / 6.0);
        }

        public void GetBounds(out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < Vertices.Count; i++)
            {
                min = Vector3.Min(min, Vertices[i]);
                max = Vector3.Max(max, Vertices[i]);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetUVs(0, Uvs);
            mesh.SetColors(Colors);
            mesh.subMeshCount = Submeshes.Count;
            for (int i = 0; i < Submeshes.Count; i++) mesh.SetTriangles(Submeshes[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>过山车轨道的三个网格（材质不同所以分开）。</summary>
    public struct CoasterTrackMeshes
    {
        public Mesh Rails, Ties, Supports;
    }

    /// <summary>蹦床弹面：顶点共用的一张软面，可以按压缩量下凹。</summary>
    public sealed class TrampolineBed
    {
        public Mesh Mesh;
        public readonly Vector3[] Rest;
        /// <summary>每个顶点下凹的比例：边缘 0，正中 1。</summary>
        public readonly float[] Weight;
        public readonly int[] Triangles;
        readonly Vector3[] work;
        float shown = float.NaN;

        public TrampolineBed(Vector3[] rest, float[] weight, int[] triangles)
        {
            Rest = rest;
            Weight = weight;
            Triangles = triangles;
            work = new Vector3[rest.Length];
        }

        /// <summary>正中下凹 depth 米（负数是往上鼓）。变化很小时不重传顶点。</summary>
        public void SetDent(float depth)
        {
            if (Mesh == null || Mathf.Abs(depth - shown) < 0.002f) return;
            shown = depth;
            for (int i = 0; i < Rest.Length; i++) work[i] = new Vector3(Rest[i].x, Rest[i].y - depth * Weight[i], Rest[i].z);
            Mesh.vertices = work;
            Mesh.RecalculateNormals();
        }
    }

    /// <summary>
    /// 游乐园用的程序网格。统一风格：低多边形、边角削一刀（圆润）、不带贴图细节，颜色由材质给。
    /// 每个函数注释里写了本地坐标的原点在哪儿。
    /// </summary>
    public static class ParkMeshes
    {
        /// <summary>控制台检查用：为 true 时不创建 Mesh（返回 null），只把拼好的面留在 LastGeo 里。</summary>
        public static bool DryRun;
        public static ParkGeo LastGeo;

        /// <summary>彩虹拱门从里到外的颜色（紫 → 红）。</summary>
        public static readonly Color32[] RainbowColors =
        {
            new Color32(167, 123, 255, 255), new Color32(78, 155, 255, 255), new Color32(79, 209, 197, 255), new Color32(95, 217, 107, 255),
            new Color32(255, 210, 60, 255), new Color32(255, 166, 60, 255), new Color32(255, 107, 129, 255)
        };

        static Mesh Finish(ParkGeo geo, string name)
        {
            LastGeo = geo;
            return DryRun ? null : geo.ToMesh(name);
        }

        // ---- 基本形状 ------------------------------------------------------

        /// <summary>
        /// 圆角矩形的一圈点（逆时针）：半长 hx、hy，圆角半径 corner，每个角分 segments 段（1 = 削一刀）。
        /// </summary>
        public static List<Vector2> RoundRect(float hx, float hy, float corner, int segments)
        {
            corner = Mathf.Clamp(corner, 0f, Mathf.Min(hx, hy) - 0.0005f);
            var loop = new List<Vector2>();
            if (corner <= 0.0005f)
            {
                loop.Add(new Vector2(hx, hy)); loop.Add(new Vector2(-hx, hy)); loop.Add(new Vector2(-hx, -hy)); loop.Add(new Vector2(hx, -hy));
                return loop;
            }
            for (int c = 0; c < 4; c++)
            {
                float cx = (c == 0 || c == 3 ? 1f : -1f) * (hx - corner), cy = (c < 2 ? 1f : -1f) * (hy - corner);
                for (int s = 0; s <= segments; s++)
                {
                    float angle = (c + s / (float)segments) * Mathf.PI * 0.5f;
                    loop.Add(new Vector2(cx + Mathf.Cos(angle) * corner, cy + Mathf.Sin(angle) * corner));
                }
            }
            return loop;
        }

        static Vector3[] RingXZ(List<Vector2> loop, float y)
        {
            var ring = new Vector3[loop.Count];
            for (int i = 0; i < ring.Length; i++) ring[i] = new Vector3(loop[i].x, y, loop[i].y);
            return ring;
        }

        static void AddRoundedBox(ParkGeo geo, Vector3 center, Vector3 size, float bevel)
        {
            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(hx, hz) * 0.5f, size.y * 0.5f);
            if (bevel < 0.005f) { geo.Box(center, size); return; }
            var rings = new List<Vector3[]>
            {
                RingXZ(RoundRect(hx, hz, bevel, 1), -hy),
                RingXZ(RoundRect(hx, hz, bevel, 1), hy - bevel),
                RingXZ(RoundRect(hx - bevel, hz - bevel, bevel * 0.6f, 1), hy)
            };
            for (int r = 0; r < rings.Count; r++)
                for (int i = 0; i < rings[r].Length; i++) rings[r][i] += center;
            geo.Rings(rings, Vector3.down, Vector3.up);
        }

        /// <summary>方块，原点在正中。</summary>
        public static Mesh Box(Vector3 size, float tile = 4f)
        {
            var geo = new ParkGeo { Tile = tile };
            geo.Box(Vector3.zero, size);
            return Finish(geo, "ParkBox");
        }

        /// <summary>圆润的方块：四条竖边和顶面一圈各削一刀。原点在正中。</summary>
        public static Mesh RoundedBox(Vector3 size, float bevel = 0.08f, float tile = 4f)
        {
            var geo = new ParkGeo { Tile = tile };
            AddRoundedBox(geo, Vector3.zero, size, bevel);
            return Finish(geo, "ParkRoundedBox");
        }

        /// <summary>圆台 / 圆柱：底面半径 bottom、顶面半径 top。原点在底面中心。</summary>
        public static Mesh Cone(float bottom, float top, float height, int sides = 8)
        {
            var geo = new ParkGeo();
            geo.Tube(Vector3.zero, Vector3.up * height, bottom, top, sides);
            return Finish(geo, "ParkCone");
        }

        /// <summary>低多边形的球。原点在球心。</summary>
        public static Mesh Ball(float radius, int longitude = 8, int latitude = 5)
        {
            var geo = new ParkGeo();
            for (int j = 0; j < latitude; j++)
            {
                float a0 = Mathf.PI * j / latitude - Mathf.PI * 0.5f, a1 = Mathf.PI * (j + 1) / latitude - Mathf.PI * 0.5f;
                for (int i = 0; i < longitude; i++)
                {
                    float b0 = Mathf.PI * 2f * i / longitude, b1 = Mathf.PI * 2f * (i + 1) / longitude;
                    Vector3 p00 = Polar(a0, b0) * radius, p01 = Polar(a0, b1) * radius, p10 = Polar(a1, b0) * radius, p11 = Polar(a1, b1) * radius;
                    Vector3 outward = p00 + p01 + p10 + p11;
                    if (j == 0) geo.Tri(p00, p11, p10, outward);
                    else if (j == latitude - 1) geo.Tri(p00, p01, p10, outward);
                    else geo.Quad(p00, p01, p11, p10, outward);
                }
            }
            return Finish(geo, "ParkBall");
        }

        static Vector3 Polar(float latitude, float longitude)
        {
            float c = Mathf.Cos(latitude);
            return new Vector3(c * Mathf.Cos(longitude), Mathf.Sin(latitude), c * Mathf.Sin(longitude));
        }

        // ---- 秋千 ----------------------------------------------------------

        /// <summary>
        /// 秋千架：一根横梁（沿 X，中心高 height）+ 两头各一副 A 字腿（前后 ±depth/2 落地）+ 腿间横撑。
        /// 原点在横梁中点正下方的地面。
        /// </summary>
        public static Mesh SwingFrame(float span, float height, float depth, float radius = 0.09f)
        {
            var geo = new ParkGeo();
            float hx = span * 0.5f;
            geo.Tube(new Vector3(-hx - 0.2f, height, 0f), new Vector3(hx + 0.2f, height, 0f), radius * 1.15f, 6);
            for (int side = -1; side <= 1; side += 2)
            {
                var top = new Vector3(side * hx, height, 0f);
                Vector3 front = new Vector3(side * hx, 0f, depth * 0.5f), back = new Vector3(side * hx, 0f, -depth * 0.5f);
                geo.Tube(front, top, radius, 6);
                geo.Tube(back, top, radius, 6);
                geo.Tube(Vector3.Lerp(front, top, 0.3f), Vector3.Lerp(back, top, 0.3f), radius * 0.7f, 5);
                geo.Tube(front, front + Vector3.up * 0.06f, radius * 1.8f, radius * 1.4f, 6);
                geo.Tube(back, back + Vector3.up * 0.06f, radius * 1.8f, radius * 1.4f, 6);
            }
            return Finish(geo, "ParkSwingFrame");
        }

        /// <summary>秋千座板。原点在座板顶面中心（就是 Swing.SeatPosition 的位置），宽沿 X。</summary>
        public static Mesh SwingSeat(float width = 0.80f, float depth = 0.34f, float thickness = 0.07f)
        {
            var geo = new ParkGeo();
            AddRoundedBox(geo, new Vector3(0f, -thickness * 0.5f, 0f), new Vector3(width, thickness, depth), 0.025f);
            return Finish(geo, "ParkSwingSeat");
        }

        /// <summary>一根单位长度的绳子：从原点往下（-Y）1 米。用的时候把 Y 缩放成绳长。</summary>
        public static Mesh Rope(float radius = 0.022f, int sides = 5)
        {
            var geo = new ParkGeo();
            geo.Tube(Vector3.zero, Vector3.down, radius, sides, false);
            return Finish(geo, "ParkRope");
        }

        // ---- 蹦床 ----------------------------------------------------------

        /// <summary>
        /// 蹦床的圆角框：一圈宽 rim 的软包边（顶面高 height）+ 四角和长边中点的短腿。
        /// 原点在地面中心，sizeX、sizeZ 是外沿尺寸。
        /// </summary>
        public static Mesh TrampolineFrame(float sizeX, float sizeZ, float height, float corner = 0.35f, float rim = 0.2f)
        {
            var geo = new ParkGeo();
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f, thickness = Mathf.Min(0.12f, height * 0.6f);
            List<Vector2> outer = RoundRect(hx, hz, corner, 3), inner = RoundRect(hx - rim, hz - rim, Mathf.Max(0.02f, corner - rim), 3);
            int n = outer.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 o0 = new Vector3(outer[i].x, height, outer[i].y), o1 = new Vector3(outer[j].x, height, outer[j].y);
                Vector3 i0 = new Vector3(inner[i].x, height, inner[i].y), i1 = new Vector3(inner[j].x, height, inner[j].y);
                Vector3 drop = Vector3.down * thickness;
                Vector3 radial = new Vector3(o0.x + o1.x, 0f, o0.z + o1.z);
                geo.Quad(o0, o1, i1, i0, Vector3.up);
                geo.Quad(o0 + drop, o1 + drop, i1 + drop, i0 + drop, Vector3.down);
                geo.Quad(o0, o1, o1 + drop, o0 + drop, radial);
                geo.Quad(i0, i1, i1 + drop, i0 + drop, -radial);
            }
            float lx = hx - rim * 0.5f, lz = hz - rim * 0.5f;
            Vector2[] legs = { new Vector2(lx - corner * 0.3f, lz - corner * 0.3f), new Vector2(-lx + corner * 0.3f, lz - corner * 0.3f),
                               new Vector2(lx - corner * 0.3f, -lz + corner * 0.3f), new Vector2(-lx + corner * 0.3f, -lz + corner * 0.3f),
                               new Vector2(0f, lz), new Vector2(0f, -lz) };
            if (height - thickness > 0.02f)
                for (int i = 0; i < legs.Length; i++)
                    geo.Tube(new Vector3(legs[i].x, 0f, legs[i].y), new Vector3(legs[i].x, height - thickness, legs[i].y), 0.05f, 5);
            return Finish(geo, "ParkTrampolineFrame");
        }

        /// <summary>
        /// 蹦床弹面：从边缘往中心收的几圈顶点，SetDent 让它下凹成碗形。原点在弹面中心（静止时 Y=0）。
        /// </summary>
        public static TrampolineBed TrampolineBed(float sizeX, float sizeZ, float corner = 0.2f, int rings = 5)
        {
            List<Vector2> loop = RoundRect(sizeX * 0.5f, sizeZ * 0.5f, corner, 3);
            int n = loop.Count;
            var rest = new Vector3[n * rings + 1];
            var weight = new float[rest.Length];
            for (int r = 0; r < rings; r++)
            {
                float f = 1f - r / (float)rings;
                for (int i = 0; i < n; i++)
                {
                    rest[r * n + i] = new Vector3(loop[i].x * f, 0f, loop[i].y * f);
                    weight[r * n + i] = 1f - f * f;
                }
            }
            rest[n * rings] = Vector3.zero;
            weight[n * rings] = 1f;
            var triangles = new List<int>();
            void Up(int a, int b, int c)
            {
                // 让三角面朝上
                if (Vector3.Cross(rest[b] - rest[a], rest[c] - rest[a]).y < 0f) { int swap = b; b = c; c = swap; }
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, o0 = r * n + i, o1 = r * n + j;
                    if (r == rings - 1) { Up(o0, o1, n * rings); continue; }
                    int i0 = o0 + n, i1 = o1 + n;
                    Up(o0, o1, i1);
                    Up(o0, i1, i0);
                }
            var bed = new TrampolineBed(rest, weight, triangles.ToArray());
            if (!DryRun)
            {
                var mesh = new Mesh { name = "ParkTrampolineBed" };
                mesh.MarkDynamic();
                mesh.vertices = rest;
                mesh.triangles = bed.Triangles;
                mesh.RecalculateNormals();
                mesh.bounds = new Bounds(Vector3.zero, new Vector3(sizeX, 1.2f, sizeZ));
                bed.Mesh = mesh;
            }
            return bed;
        }

        // ---- 玻璃、水面 ----------------------------------------------------

        /// <summary>玻璃板（配半透明材质）。原点在正中。</summary>
        public static Mesh GlassPanel(Vector3 size)
        {
            var geo = new ParkGeo { Tile = 1f };
            geo.Box(Vector3.zero, size);
            return Finish(geo, "ParkGlass");
        }

        /// <summary>玻璃板四周的金属边框（比玻璃略厚）。原点和玻璃板一样在正中。</summary>
        public static Mesh GlassFrame(Vector3 size, float bar = 0.1f)
        {
            var geo = new ParkGeo();
            float hx = size.x * 0.5f, hz = size.z * 0.5f, h = size.y + 0.04f;
            geo.Box(new Vector3(0f, 0f, hz - bar * 0.5f), new Vector3(size.x, h, bar));
            geo.Box(new Vector3(0f, 0f, -hz + bar * 0.5f), new Vector3(size.x, h, bar));
            geo.Box(new Vector3(hx - bar * 0.5f, 0f, 0f), new Vector3(bar, h, size.z - bar * 2f));
            geo.Box(new Vector3(-hx + bar * 0.5f, 0f, 0f), new Vector3(bar, h, size.z - bar * 2f));
            return Finish(geo, "ParkGlassFrame");
        }

        /// <summary>泳池水面：细分的水平面（每格约 cell 米），给水着色器做顶点波动。原点在正中。</summary>
        public static Mesh PoolWater(float sizeX, float sizeZ, float cell = 1f)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(sizeX / cell)), nz = Mathf.Max(1, Mathf.RoundToInt(sizeZ / cell));
            var vertices = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[nx * nz * 6];
            for (int z = 0, v = 0; z <= nz; z++)
                for (int x = 0; x <= nx; x++, v++)
                {
                    vertices[v] = new Vector3((x / (float)nx - 0.5f) * sizeX, 0f, (z / (float)nz - 0.5f) * sizeZ);
                    uvs[v] = new Vector2(vertices[v].x, vertices[v].z) / 4f;
                }
            for (int z = 0, t = 0; z < nz; z++)
                for (int x = 0; x < nx; x++, t += 6)
                {
                    int a = z * (nx + 1) + x, b = a + nx + 1;
                    triangles[t] = a; triangles[t + 1] = b; triangles[t + 2] = a + 1;
                    triangles[t + 3] = a + 1; triangles[t + 4] = b; triangles[t + 5] = b + 1;
                }
            if (DryRun) { LastGeo = null; return null; }
            var mesh = new Mesh { name = "ParkPoolWater" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(sizeX, 1f, sizeZ));
            return mesh;
        }

        // ---- 沿路径挤出 ----------------------------------------------------

        /// <summary>把折线用 Catmull-Rom 样条加密（每段插 subdivisions 份），拐角变圆滑。</summary>
        public static Vector3[] Smooth(IList<Vector3> points, bool closed, int subdivisions)
        {
            int n = points.Count;
            if (subdivisions <= 1 || n < 3) { var copy = new Vector3[n]; points.CopyTo(copy, 0); return copy; }
            var result = new List<Vector3>();
            int segments = closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                Vector3 p0 = points[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)], p1 = points[i];
                Vector3 p2 = points[(i + 1) % n], p3 = points[closed ? (i + 2) % n : Mathf.Min(i + 2, n - 1)];
                for (int j = 0; j < subdivisions; j++)
                {
                    float t = j / (float)subdivisions, t2 = t * t, t3 = t2 * t;
                    result.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }
            if (!closed) result.Add(points[n - 1]);
            return result.ToArray();
        }

        /// <summary>路径上每个点的坐标架：forward 沿路径，right 水平，up 垂直于前两者（不侧倾）。</summary>
        public static void PathFrames(Vector3[] points, bool closed, out Vector3[] rights, out Vector3[] ups, out Vector3[] forwards)
        {
            int n = points.Length;
            rights = new Vector3[n];
            ups = new Vector3[n];
            forwards = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 before = points[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)], after = points[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)];
                Vector3 forward = (after - before).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                right = right.sqrMagnitude < 1e-6f ? Vector3.right : right.normalized;
                forwards[i] = forward;
                rights[i] = right;
                ups[i] = Vector3.Cross(forward, right);
            }
        }

        /// <summary>
        /// 滑道：沿折线挤出一条 U 形槽（内宽 innerWidth、槽深 wall、壁厚 thickness）。槽底内表面经过路径点。
        /// 顶点坐标就是传进来的坐标（传世界坐标的话物体放在原点）。
        /// </summary>
        public static Mesh Chute(IList<Vector3> path, float innerWidth, float wall, float thickness = 0.08f, int subdivisions = 4)
        {
            Vector3[] points = Smooth(path, false, subdivisions);
            PathFrames(points, false, out Vector3[] rights, out Vector3[] ups, out _);
            const int Arc = 7;
            var profile = new List<Vector2>();
            for (int k = 0; k < Arc; k++)
            {
                float angle = Mathf.PI * (1f + k / (float)(Arc - 1));
                profile.Add(new Vector2(Mathf.Cos(angle) * innerWidth * 0.5f, wall + Mathf.Sin(angle) * wall));
            }
            for (int k = Arc - 1; k >= 0; k--)
            {
                float angle = Mathf.PI * (1f + k / (float)(Arc - 1));
                profile.Add(new Vector2(Mathf.Cos(angle) * (innerWidth * 0.5f + thickness), wall + Mathf.Sin(angle) * (wall + thickness)));
            }
            var geo = new ParkGeo();
            geo.Sweep(profile, points, rights, ups, false, 2);
            return Finish(geo, "ParkChute");
        }

        /// <summary>
        /// 过山车轨道：沿闭合折线挤出两根钢轨（轨顶经过路径点，两轨中心相距 gauge）和一根脊梁，
        /// 每个路径点一根枕木，每隔 supportEvery 个点一根落到 groundY 的支柱。坐标同 Chute。
        /// </summary>
        public static CoasterTrackMeshes CoasterTrack(IList<Vector3> loop, float gauge = 0.8f, float rail = 0.09f, int supportEvery = 3, float groundY = 0f, int subdivisions = 2)
        {
            Vector3[] points = Smooth(loop, true, subdivisions);
            PathFrames(points, true, out Vector3[] rights, out Vector3[] ups, out Vector3[] forwards);
            var result = new CoasterTrackMeshes();

            var rails = new ParkGeo();
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * gauge * 0.5f;
                rails.Sweep(new[] { new Vector2(x - rail * 0.5f, -rail), new Vector2(x + rail * 0.5f, -rail), new Vector2(x + rail * 0.5f, 0f), new Vector2(x - rail * 0.5f, 0f) },
                    points, rights, ups, true, 0);
            }
            float spineTop = -rail - 0.07f, spineBottom = spineTop - 0.16f;
            rails.Sweep(new[] { new Vector2(-0.09f, spineBottom), new Vector2(0.09f, spineBottom), new Vector2(0.09f, spineTop), new Vector2(-0.09f, spineTop) },
                points, rights, ups, true, 0);
            result.Rails = Finish(rails, "ParkCoasterRails");

            var ties = new ParkGeo();
            for (int i = 0; i < points.Length; i += subdivisions)
                ties.OrientedBox(points[i] - ups[i] * (rail + 0.035f), rights[i], ups[i], forwards[i], gauge * 0.5f + 0.1f, 0.035f, 0.07f);
            result.Ties = Finish(ties, "ParkCoasterTies");

            var supports = new ParkGeo();
            for (int i = 0; i < points.Length; i += supportEvery * subdivisions)
            {
                Vector3 top = points[i] + ups[i] * spineBottom;
                if (top.y - groundY < 0.12f) continue;
                var foot = new Vector3(top.x, groundY, top.z);
                supports.Tube(foot, new Vector3(top.x, top.y + 0.04f, top.z), 0.085f, 6);
                supports.Tube(foot, foot + Vector3.up * 0.08f, 0.22f, 0.16f, 6);
            }
            result.Supports = Finish(supports, "ParkCoasterSupports");
            return result;
        }

        // ---- 房子和招牌 ----------------------------------------------------

        /// <summary>
        /// 坡屋顶（双坡）：盖住 sizeX×sizeZ 的房子，四周挑出 overhang，屋脊比檐口高 rise，板厚 thickness。
        /// ridgeAlongX：屋脊沿 X 还是沿 Z。原点在房子顶面中心（檐口底面 Y=0）。
        /// </summary>
        public static Mesh GableRoof(float sizeX, float sizeZ, float rise, float overhang = 0.35f, float thickness = 0.25f, bool ridgeAlongX = true)
        {
            float across = (ridgeAlongX ? sizeZ : sizeX) * 0.5f + overhang, along = (ridgeAlongX ? sizeX : sizeZ) * 0.5f + overhang;
            var profile = new[] { new Vector2(-across, 0f), new Vector2(across, 0f), new Vector2(across, thickness), new Vector2(0f, rise + thickness), new Vector2(-across, thickness) };
            Vector3 forward = ridgeAlongX ? Vector3.right : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var geo = new ParkGeo();
            geo.Sweep(profile, new[] { -forward * along, forward * along }, new[] { right, right }, new[] { Vector3.up, Vector3.up }, false, 1);
            return Finish(geo, "ParkGableRoof");
        }

        static Mesh Plate(List<Vector2> loop, float thickness, string name)
        {
            var front = new Vector3[loop.Count];
            var back = new Vector3[loop.Count];
            for (int i = 0; i < loop.Count; i++)
            {
                front[i] = new Vector3(loop[i].x, loop[i].y, -thickness * 0.5f);
                back[i] = new Vector3(loop[i].x, loop[i].y, thickness * 0.5f);
            }
            var geo = new ParkGeo();
            geo.Rings(new List<Vector3[]> { front, back }, Vector3.back, Vector3.forward);
            return Finish(geo, name);
        }

        /// <summary>招牌板：竖着的圆角板，正面朝 -Z（字贴在 -Z 那一面）。原点在正中。</summary>
        public static Mesh SignBoard(float width, float height, float thickness = 0.1f, float corner = 0.18f)
        {
            return Plate(RoundRect(width * 0.5f, height * 0.5f, corner, 3), thickness, "ParkSignBoard");
        }

        /// <summary>指路牌：一头是尖的（尖头朝 +X）。原点在正中，正面朝 -Z。</summary>
        public static Mesh ArrowBoard(float width, float height, float thickness = 0.08f)
        {
            float hx = width * 0.5f, hy = height * 0.5f;
            var loop = new List<Vector2> { new Vector2(-hx, -hy), new Vector2(hx - hy, -hy), new Vector2(hx, 0f), new Vector2(hx - hy, hy), new Vector2(-hx, hy) };
            return Plate(loop, thickness, "ParkArrowBoard");
        }

        /// <summary>
        /// 彩虹拱门：竖着的半圆环（在 XY 平面里，开口朝下，两脚落在 Y=0），厚 depth（沿 Z）。
        /// 从内半径到外半径分成 bands 条，每条一个子网格（从里到外，颜色见 RainbowColors），同时写了顶点色。
        /// 原点在圆心（地面上）。
        /// </summary>
        public static Mesh RainbowArch(float innerRadius, float outerRadius, float depth, int segments = 14, int bands = 7)
        {
            var geo = new ParkGeo();
            float hz = depth * 0.5f;
            for (int b = 0; b < bands; b++)
            {
                geo.Submesh = b;
                geo.Color = RainbowColors[b % RainbowColors.Length];
                float r0 = Mathf.Lerp(innerRadius, outerRadius, b / (float)bands), r1 = Mathf.Lerp(innerRadius, outerRadius, (b + 1) / (float)bands);
                for (int s = 0; s < segments; s++)
                {
                    float a0 = Mathf.PI * s / segments, a1 = Mathf.PI * (s + 1) / segments;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                    Vector3 front = Vector3.back * hz, back = Vector3.forward * hz;
                    geo.Quad(d0 * r0 + front, d0 * r1 + front, d1 * r1 + front, d1 * r0 + front, Vector3.back);
                    geo.Quad(d0 * r0 + back, d0 * r1 + back, d1 * r1 + back, d1 * r0 + back, Vector3.forward);
                    if (b == bands - 1) geo.Quad(d0 * r1 + front, d1 * r1 + front, d1 * r1 + back, d0 * r1 + back, d0 + d1);
                    if (b == 0) geo.Quad(d0 * r0 + front, d1 * r0 + front, d1 * r0 + back, d0 * r0 + back, -(d0 + d1));
                }
                for (int end = 0; end < 2; end++)
                {
                    Vector3 d = end == 0 ? Vector3.right : Vector3.left;
                    geo.Quad(d * r0 + Vector3.back * hz, d * r1 + Vector3.back * hz, d * r1 + Vector3.forward * hz, d * r0 + Vector3.forward * hz, Vector3.down);
                }
            }
            return Finish(geo, "ParkRainbowArch");
        }

        // ---- 栏杆、台阶 ----------------------------------------------------

        /// <summary>
        /// 栏杆：沿 X 一段，长 length、高 height，立柱间距约 postSpacing，上面一根扶手、中间一根横杆。
        /// 原点在这一段中点的底面。
        /// </summary>
        public static Mesh Railing(float length, float height, float postSpacing = 1f, float bar = 0.07f)
        {
            var geo = new ParkGeo();
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / postSpacing) + 1);
            for (int i = 0; i < posts; i++)
            {
                float x = Mathf.Lerp(-length * 0.5f + bar * 0.5f, length * 0.5f - bar * 0.5f, i / (float)(posts - 1));
                geo.Box(new Vector3(x, height * 0.5f - bar * 0.3f, 0f), new Vector3(bar, height - bar * 0.6f, bar));
            }
            AddRoundedBox(geo, new Vector3(0f, height - bar * 0.5f, 0f), new Vector3(length, bar, bar * 1.7f), bar * 0.3f);
            if (height > 0.3f) geo.Box(new Vector3(0f, height * 0.5f, 0f), new Vector3(length - bar, bar * 0.6f, bar * 0.6f));
            return Finish(geo, "ParkRailing");
        }

        /// <summary>
        /// 一段实心台阶：count 级，宽 width（沿 X），每级高 rise、深 run，往 +Z 方向上升。
        /// 原点在第一级前沿的地面中点。
        /// </summary>
        public static Mesh Stairs(int count, float width, float rise, float run)
        {
            var geo = new ParkGeo { Tile = 2f };
            float hx = width * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float z0 = i * run, z1 = z0 + run, y0 = i * rise, y1 = y0 + rise;
                geo.Quad(new Vector3(-hx, y1, z0), new Vector3(-hx, y1, z1), new Vector3(hx, y1, z1), new Vector3(hx, y1, z0), Vector3.up);
                geo.Quad(new Vector3(-hx, y0, z0), new Vector3(-hx, y1, z0), new Vector3(hx, y1, z0), new Vector3(hx, y0, z0), Vector3.back);
                geo.Quad(new Vector3(hx, 0f, z0), new Vector3(hx, y1, z0), new Vector3(hx, y1, z1), new Vector3(hx, 0f, z1), Vector3.right);
                geo.Quad(new Vector3(-hx, 0f, z0), new Vector3(-hx, y1, z0), new Vector3(-hx, y1, z1), new Vector3(-hx, 0f, z1), Vector3.left);
            }
            float depth = count * run, height = count * rise;
            geo.Quad(new Vector3(-hx, 0f, depth), new Vector3(-hx, height, depth), new Vector3(hx, height, depth), new Vector3(hx, 0f, depth), Vector3.forward);
            geo.Quad(new Vector3(-hx, 0f, 0f), new Vector3(-hx, 0f, depth), new Vector3(hx, 0f, depth), new Vector3(hx, 0f, 0f), Vector3.down);
            return Finish(geo, "ParkStairs");
        }

        // ---- 瀑布、海滨热带植被与灯塔 --------------------------------------

        /// <summary>
        /// 弯曲瀑布水帘：顶部 (y=height, z=0) 平缓溢出，沿抛物线向外抛落到 (y=0, z=archOut)。
        /// UV 规范为 u∈[0,1]（横跨水宽）、v∈[0,1]（底 0 到顶 1），给 PartyIsland/Waterfall 使用。
        /// </summary>
        public static Mesh WaterfallChute(float width, float height, float archOut, int segX = 10, int segY = 18)
        {
            var vertices = new Vector3[(segX + 1) * (segY + 1)];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segX * segY * 6];
            for (int y = 0, v = 0; y <= segY; y++)
            {
                float vf = y / (float)segY;         // 0=底，1=顶
                float fall = 1f - vf;               // 0=顶，1=底
                float py = height * (1f - fall * fall * 0.92f - fall * 0.08f);
                float pz = archOut * (fall * 0.42f + (1f - Mathf.Pow(1f - fall, 2f)) * 0.58f);
                for (int x = 0; x <= segX; x++, v++)
                {
                    float uf = x / (float)segX;
                    float curveSide = Mathf.Cos((uf - 0.5f) * Mathf.PI) * 0.14f * archOut;
                    vertices[v] = new Vector3((uf - 0.5f) * width, py, pz + curveSide);
                    uvs[v] = new Vector2(uf, vf);
                }
            }
            for (int y = 0, t = 0; y < segY; y++)
                for (int x = 0; x < segX; x++, t += 6)
                {
                    int a = y * (segX + 1) + x, b = a + segX + 1;
                    triangles[t] = a; triangles[t + 1] = a + 1; triangles[t + 2] = b;
                    triangles[t + 3] = a + 1; triangles[t + 4] = b + 1; triangles[t + 5] = b;
                }
            if (DryRun) { LastGeo = null; return null; }
            var mesh = new Mesh { name = "ParkWaterfallChute" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(0f, height * 0.5f, archOut * 0.5f), new Vector3(width + 0.5f, height + 0.5f, archOut + 0.8f));
            return mesh;
        }

        /// <summary>热带棕榈树弯曲树干，底面中心在原点。</summary>
        public static Mesh PalmTrunk(float height = 4.4f, float lean = 0.85f, float bottomR = 0.24f, float topR = 0.11f)
        {
            var geo = new ParkGeo();
            const int segs = 6;
            Vector3 prev = Vector3.zero;
            float prevR = bottomR;
            for (int i = 1; i <= segs; i++)
            {
                float t = i / (float)segs;
                Vector3 next = new Vector3(lean * t * t, height * t, lean * 0.35f * Mathf.Sin(t * Mathf.PI * 0.5f));
                float nextR = Mathf.Lerp(bottomR, topR, t);
                geo.Tube(prev, next, prevR, nextR, 7, i == 1, i == segs);
                prev = next;
                prevR = nextR;
            }
            return Finish(geo, "ParkPalmTrunk");
        }

        /// <summary>热带棕榈树冠（7 片舒展下垂羽叶），底面中心对应 PalmTrunk 顶端。</summary>
        public static Mesh PalmCrown(float height = 4.4f, float lean = 0.85f, float radius = 2.15f)
        {
            var geo = new ParkGeo();
            Vector3 crown = new Vector3(lean, height, lean * 0.35f);
            const int fronds = 7;
            for (int i = 0; i < fronds; i++)
            {
                float a = i * Mathf.PI * 2f / fronds + 0.25f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 mid = crown + dir * (radius * 0.55f) + Vector3.up * 0.38f;
                Vector3 tip = crown + dir * radius + Vector3.down * 0.45f;
                geo.Tube(crown, mid, 0.14f, 0.24f, 5, true, false);
                geo.Tube(mid, tip, 0.24f, 0.03f, 5, false, true);
            }
            return Finish(geo, "ParkPalmCrown");
        }

        /// <summary>低多边形海滨遮阳伞伞盖（原点在伞尖正下方中心）。</summary>
        public static Mesh BeachParasolCanopy(float radius = 1.45f, float height = 0.52f, int sides = 10)
        {
            var geo = new ParkGeo();
            geo.Tube(Vector3.zero, Vector3.up * height, radius, 0.06f, sides, true, true);
            return Finish(geo, "ParkBeachParasol");
        }

        /// <summary>观景灯塔塔身（下宽上收圆台，原点在底面中心）。</summary>
        public static Mesh LighthouseBody(float bottomR = 1.35f, float topR = 0.82f, float height = 5.4f)
        {
            var geo = new ParkGeo();
            geo.Tube(Vector3.zero, Vector3.up * height, bottomR, topR, 12, true, true);
            geo.Tube(Vector3.up * height, Vector3.up * (height + 0.35f), topR * 1.18f, topR * 1.18f, 12);
            return Finish(geo, "ParkLighthouse");
        }
    }
}
