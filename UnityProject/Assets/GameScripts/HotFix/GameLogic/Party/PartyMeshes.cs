using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>代码拼的网格：贴图按“米”平铺的方块、可以做顶点波动的大平面、上宽下窄的岛体。</summary>
    public static class PartyMeshes
    {
        /// <summary>方块网格，贴图坐标按世界尺寸计算（每 tile 米重复一次），这样大小不同的方块纹理密度一致。</summary>
        public static Mesh Box(Vector3 size, float tile = 4f) => Frustum(size, Vector2.one, tile);

        /// <summary>上宽下窄的方台：bottomScale 是底面相对顶面在 X、Z 方向的比例。用来做往里收的岛体。</summary>
        public static Mesh Frustum(Vector3 size, Vector2 bottomScale, float tile = 4f)
        {
            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            float bx = hx * bottomScale.x, bz = hz * bottomScale.y;
            Vector3[] top = { new Vector3(-hx, hy, -hz), new Vector3(hx, hy, -hz), new Vector3(hx, hy, hz), new Vector3(-hx, hy, hz) };
            Vector3[] bottom = { new Vector3(-bx, -hy, -bz), new Vector3(bx, -hy, -bz), new Vector3(bx, -hy, bz), new Vector3(-bx, -hy, bz) };
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int start = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                uvs.AddRange(new[] { ua / tile, ub / tile, uc / tile, ud / tile });
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            Quad(top[0], top[3], top[2], top[1], new Vector2(-hx, -hz), new Vector2(-hx, hz), new Vector2(hx, hz), new Vector2(hx, -hz));
            Quad(bottom[0], bottom[1], bottom[2], bottom[3], new Vector2(-bx, -bz), new Vector2(bx, -bz), new Vector2(bx, bz), new Vector2(-bx, bz));
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                float width = (top[j] - top[i]).magnitude;
                Quad(top[i], top[j], bottom[j], bottom[i], new Vector2(0f, size.y), new Vector2(width, size.y), new Vector2(width, 0f), new Vector2(0f, 0f));
            }

            var mesh = new Mesh { name = "PartyBox" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>细分的水平面（给水面做顶点波动用）。</summary>
        public static Mesh Grid(float size, int cells)
        {
            var vertices = new Vector3[(cells + 1) * (cells + 1)];
            var triangles = new int[cells * cells * 6];
            for (int z = 0, v = 0; z <= cells; z++)
                for (int x = 0; x <= cells; x++, v++)
                    vertices[v] = new Vector3((x / (float)cells - 0.5f) * size, 0f, (z / (float)cells - 0.5f) * size);
            for (int z = 0, t = 0; z < cells; z++)
                for (int x = 0; x < cells; x++, t += 6)
                {
                    int a = z * (cells + 1) + x, b = a + cells + 1;
                    triangles[t] = a; triangles[t + 1] = b; triangles[t + 2] = a + 1;
                    triangles[t + 3] = a + 1; triangles[t + 4] = b; triangles[t + 5] = b + 1;
                }
            var mesh = new Mesh { name = "PartyGrid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 2f, size));
            return mesh;
        }


        /// <summary>
        /// LowPolyWaterV2 专用水面网格。它的 Lite/Advanced 着色器在顶点阶段用 UV0 反推同一个三角形另外两个顶点，
        /// 所以必须把三角形拆成独立顶点，并按 LPW 的 Encode/floor+frac 格式写入相邻顶点差值；普通 Grid 会让法线错乱。
        /// 只用于画面层，网格尺寸和逻辑无关。
        /// </summary>
        public static Mesh LowPolyWaterGrid(float size, int cells)
        {
            float step = size / cells;
            if (step >= 4.95f) throw new System.ArgumentOutOfRangeException(nameof(cells), "LowPolyWater 的 UV 编码只允许小于 5 米的三角形边长");
            var vertices = new List<Vector3>(cells * cells * 6);
            var uvs = new List<Vector2>(cells * cells * 6);
            var triangles = new int[cells * cells * 6];

            float Encode(Vector3 v)
            {
                float uv0 = Mathf.Round((v.x + 5f) * 10000f);
                float uv1 = Mathf.Round((v.z + 5f) * 10000f) / 100000f;
                return uv0 + uv1;
            }

            Vector3 Point(int x, int z) => new Vector3((x / (float)cells - 0.5f) * size, 0f, (z / (float)cells - 0.5f) * size);
            void Triangle(Vector3 v0, Vector3 v1, Vector3 v2, int t)
            {
                vertices.Add(v0); vertices.Add(v1); vertices.Add(v2);
                Vector3 a = v0 - v1, b = v0 - v2;
                uvs.Add(new Vector2(Encode(a), Encode(b)));
                a = v1 - v2; b = v1 - v0;
                uvs.Add(new Vector2(Encode(a), Encode(b)));
                a = v2 - v0; b = v2 - v1;
                uvs.Add(new Vector2(Encode(a), Encode(b)));
                int start = vertices.Count - 3;
                triangles[t] = start; triangles[t + 1] = start + 1; triangles[t + 2] = start + 2;
            }

            for (int z = 0, t = 0; z < cells; z++)
                for (int x = 0; x < cells; x++, t += 6)
                {
                    Vector3 a = Point(x, z), b = Point(x, z + 1), c = Point(x + 1, z), d = Point(x + 1, z + 1);
                    Triangle(a, b, c, t);
                    Triangle(c, b, d, t + 3);
                }

            var mesh = new Mesh { name = "PartyLowPolyWater", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 2f, size));
            return mesh;
        }

        /// <summary>水平的四边形（贴地阴影、光圈用），朝上。</summary>
        public static Mesh Quad()
        {
            var mesh = new Mesh { name = "PartyQuad" };
            mesh.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>贴地圆环网格（用于角色脚下清晰的纯色队伍光环），朝上。</summary>
        public static Mesh Ring(float innerRadius, float outerRadius, int segments = 24)
        {
            var vertices = new Vector3[segments * 2];
            var uvs = new Vector2[segments * 2];
            var triangles = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                vertices[i * 2] = new Vector3(cos * innerRadius, 0f, sin * innerRadius);
                vertices[i * 2 + 1] = new Vector3(cos * outerRadius, 0f, sin * outerRadius);
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
                int next = (i + 1) % segments;
                int t = i * 6;
                triangles[t] = i * 2;
                triangles[t + 1] = next * 2 + 1;
                triangles[t + 2] = i * 2 + 1;
                triangles[t + 3] = i * 2;
                triangles[t + 4] = next * 2;
                triangles[t + 5] = next * 2 + 1;
            }
            var mesh = new Mesh { name = "PartyRing" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            return mesh;
        }

        /// <summary>3D 圆环面网格（给萌宠下水时佩戴的可爱泳圈用）。</summary>
        public static Mesh Torus(float majorRadius, float minorRadius, int radialSegs = 24, int tubularSegs = 12)
        {
            var vertices = new Vector3[(radialSegs + 1) * (tubularSegs + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[radialSegs * tubularSegs * 6];
            int vi = 0;
            for (int i = 0; i <= radialSegs; i++)
            {
                float u = i / (float)radialSegs;
                float theta = u * Mathf.PI * 2f;
                float cosT = Mathf.Cos(theta), sinT = Mathf.Sin(theta);
                for (int j = 0; j <= tubularSegs; j++)
                {
                    float v = j / (float)tubularSegs;
                    float phi = v * Mathf.PI * 2f;
                    float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
                    float r = majorRadius + minorRadius * cosP;
                    vertices[vi] = new Vector3(r * cosT, minorRadius * sinP, r * sinT);
                    normals[vi] = new Vector3(cosP * cosT, sinP, cosP * sinT).normalized;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }
            int ti = 0, stride = tubularSegs + 1;
            for (int i = 0; i < radialSegs; i++)
            {
                for (int j = 0; j < tubularSegs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
                    triangles[ti++] = a; triangles[ti++] = b; triangles[ti++] = d;
                    triangles[ti++] = b; triangles[ti++] = c; triangles[ti++] = d;
                }
            }
            var mesh = new Mesh { name = "PartyTorus" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>双子网格条纹圆环面（子网格 0 为主色，子网格 1 为 4 道无缝贴合条纹，无任何凸边或水下实心圆片穿帮）。</summary>
        public static Mesh StripedTorus(float majorRadius, float minorRadius, int radialSegs = 40, int tubularSegs = 16, int stripeCount = 4)
        {
            var vertices = new Vector3[(radialSegs + 1) * (tubularSegs + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            int vi = 0;
            for (int i = 0; i <= radialSegs; i++)
            {
                float u = i / (float)radialSegs;
                float theta = u * Mathf.PI * 2f;
                float cosT = Mathf.Cos(theta), sinT = Mathf.Sin(theta);
                for (int j = 0; j <= tubularSegs; j++)
                {
                    float v = j / (float)tubularSegs;
                    float phi = v * Mathf.PI * 2f;
                    float cosP = Mathf.Cos(phi), sinP = Mathf.Sin(phi);
                    float r = majorRadius + minorRadius * cosP;
                    vertices[vi] = new Vector3(r * cosT, minorRadius * sinP, r * sinT);
                    normals[vi] = new Vector3(cosP * cosT, sinP, cosP * sinT).normalized;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int quadSpan = Mathf.Max(2, radialSegs / Mathf.Max(1, stripeCount));
            int stripeMid = quadSpan / 2;
            var mainTris = new List<int>(radialSegs * tubularSegs * 6);
            var stripeTris = new List<int>(radialSegs * tubularSegs * 2);
            int stride = tubularSegs + 1;
            for (int i = 0; i < radialSegs; i++)
            {
                int inQuad = i % quadSpan;
                List<int> dst = (inQuad == stripeMid - 1 || inQuad == stripeMid) ? stripeTris : mainTris;
                for (int j = 0; j < tubularSegs; j++)
                {
                    int a = i * stride + j;
                    int b = (i + 1) * stride + j;
                    int c = (i + 1) * stride + (j + 1);
                    int d = i * stride + (j + 1);
                    dst.Add(a); dst.Add(b); dst.Add(d);
                    dst.Add(b); dst.Add(c); dst.Add(d);
                }
            }

            var mesh = new Mesh { name = "PartyStripedTorus", subMeshCount = 2 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.SetTriangles(mainTris, 0);
            mesh.SetTriangles(stripeTris, 1);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
