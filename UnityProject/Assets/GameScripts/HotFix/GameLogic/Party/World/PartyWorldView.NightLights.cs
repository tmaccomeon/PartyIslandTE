using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 夜晚与黄昏照明系统：
    /// 在主城、游乐园、西侧嘉年华海滨和北侧天空浮岛布置温暖路灯光源、发光灯球、建筑物暖窗，
    /// 以及北岛最高观景灯塔上的旋转金黄探照光束，随 TimeLook.LampGlow 平滑亮起。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        struct GlowBulb
        {
            public Material Material;
            public Color OffColor;
            public Color OnColor;
            public float EmissionBoost;
            public Vector3 Position;
            public int OverrideState; // 0=自动, 1=强制常亮, -1=强制熄灭
            public Light ManualLight;
        }

        struct GlowHalo
        {
            public Transform Transform;
            public Material Material;
            public bool IsFxGlow;
            public Vector3 Position;
            public int OverrideState;
        }

        readonly List<Light> nightLights = new List<Light>();
        readonly List<float> nightLightPeaks = new List<float>();
        readonly List<GlowBulb> nightBulbs = new List<GlowBulb>();
        readonly List<GlowHalo> nightHalos = new List<GlowHalo>();
        Transform lighthouseBeamPivot;
        Material lighthouseBeamMat;
        float lighthousePulseBoost;

        public void PulseLighthouseBeacon()
        {
            lighthousePulseBoost = 1.0f;
        }

        void BuildNightLights()
        {
            var holder = new GameObject("NightLights").transform;
            holder.SetParent(root, false);

            // 1. 七盏分布四岛的关键暖色补光灯（不投阴影以保持移动端/WebGL 性能）
            Vector4[] pointLights =
            {
                new Vector4(0f, 3.8f, 0f, 22f),         // 主城出生广场
                new Vector4(9.5f, 3.6f, -2.5f, 16f),    // 小游戏场入口
                new Vector4(-33.5f, 4.2f, 14.5f, 20f),  // 西岛嘉年华舞台
                new Vector4(-40f, 3.8f, -3f, 20f),      // 西岛海滨广场
                new Vector4(36f, 4.5f, 8f, 19f),        // 游乐园彩虹大门与小超市
                new Vector4(47f, 4.2f, -10.5f, 22f),    // 游乐园南侧小房子/咖啡厅/蹦床
                new Vector4(2f, 7.2f, 42f, 22f),        // 北岛天空气球港湾
                new Vector4(-10.5f, 3.4f, 34f, 11f),    // 北岛港湾售货亭暖色内部补光
                new Vector4(0f, 4.4f, -33.5f, 26f),     // 南岛阳光商场中央喷泉广场
                new Vector4(0f, 4.2f, -45.5f, 22f),     // 南岛百货大楼商业街
                new Vector4(35.5f, 4.0f, -35.0f, 20f),  // 6号梦幻家园庭院
                new Vector4(47.0f, 3.8f, -37.0f, 18f),  // 6号梦幻家园小屋室内
                new Vector4(-54.0f, 7.2f, -50.0f, 38f), // 7号赛跑田径岛体育场照明
                new Vector4(-68.0f, 7.5f, 45.0f, 44f),  // 8号极速赛车岛发车区照明
                new Vector4(-102.0f, 7.2f, 62.0f, 38f), // 8号极速赛车岛西弯道照明
                new Vector4(-72.0f, 7.5f, 80.0f, 44f)   // 8号极速赛车岛北弯道照明
            };
            for (int i = 0; i < pointLights.Length; i++)
            {
                float pk = i >= 12 ? 2.45f : 1.75f;
                AddNightPointLight(holder, "night-area-" + i,
                    new Vector3(pointLights[i].x, pointLights[i].y, pointLights[i].z),
                    new Color(1f, 0.80f, 0.48f), pointLights[i].w, pk);
            }

            // 2. 四岛道路与地标路灯发光灯球（主城灯柱改在 WorldBuilder 内随灯柱同生同灭；仅保留已落地灯柱/灯座）
            Vector3[] bulbSpots =
            {
                new Vector3(33.85f, 3.35f, 5.5f), new Vector3(33.85f, 3.35f, 10.5f),
                new Vector3(36.5f, 3.04f, 3.6f), new Vector3(44.6f, 3.04f, 4.1f), new Vector3(39.8f, 3.04f, -5.2f),
                new Vector3(45.6f, 3.04f, -10.4f), new Vector3(52.5f, 3.04f, -10.5f), new Vector3(48.1f, 3.04f, -0.1f),
                new Vector3(56.4f, 3.04f, -0.1f), new Vector3(59.7f, 3.04f, 3.2f), new Vector3(61.0f, 3.04f, 14.0f),
                new Vector3(-5.2f, 4.42f, 33.5f), new Vector3(5.6f, 4.42f, 33.5f),
                new Vector3(-5.2f, 4.42f, 42.5f), new Vector3(7.2f, 4.42f, 42.5f),
                new Vector3(-4.8f, 7.62f, 51.5f), new Vector3(7.6f, 7.62f, 51.5f),
                new Vector3(-10.5f, 3.72f, 34.0f),
                new Vector3(-5.5f, 2.38f, -25.8f), new Vector3(4.2f, 2.38f, -25.8f),
                new Vector3(-6.8f, 2.38f, -39.5f), new Vector3(6.8f, 2.38f, -39.5f),
                // 7号赛跑田径岛四角泛光灯 & 8号极速赛车岛赛道泛光灯（外偏出灯壳面向场内并放大光晕）
                new Vector3(-77.2f, 7.35f, -68.2f), new Vector3(-31.2f, 7.35f, -68.2f),
                new Vector3(-77.2f, 7.35f, -31.8f), new Vector3(-31.2f, 7.35f, -31.8f),
                new Vector3(-110.0f, 7.55f, 35.0f), new Vector3(-110.0f, 7.55f, 89.0f),
                new Vector3(-68.0f, 7.55f, 90.8f), new Vector3(-30.0f, 7.55f, 89.0f),
                new Vector3(-30.0f, 7.55f, 49.0f), new Vector3(-70.0f, 7.55f, 59.0f)
            };
            Material glowBase = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            for (int i = 0; i < bulbSpots.Length; i++)
            {
                bool tower = i >= 22;
                AddGlowBulbAndHalo(holder, "night-bulb-" + i, bulbSpots[i], tower ? 2.65f : 1.45f, tower ? 0.62f : 0.48f, glowBase, tower ? 2.45f : 1.85f);
            }

            // 3. 建筑暖色窗户（黑夜亮出温馨灯火，包含东岛商店/咖啡厅、西岛售票亭与北岛港湾/灯塔砖座及塔身舷窗）
            RegisterHideOnly(ParkGroup.Market, AddNightWindow(holder, new Vector3(36.0f, 1.6f, 12.0f), new Vector3(1.1f, 0.85f, 0.14f), 0f), new Vector3(36.0f, 1.6f, 12.0f));      // 小超市
            RegisterHideOnly(ParkGroup.Market, AddNightWindow(holder, new Vector3(41.0f, 1.6f, 12.0f), new Vector3(1.1f, 0.85f, 0.14f), 0f), new Vector3(41.0f, 1.6f, 12.0f));
            RegisterHideOnly(ParkGroup.House, AddNightWindow(holder, new Vector3(37.6f, 1.6f, -13.0f), new Vector3(1.05f, 0.85f, 0.14f), 0f), new Vector3(37.6f, 1.6f, -13.0f));    // 小房子
            RegisterHideOnly(ParkGroup.House, AddNightWindow(holder, new Vector3(42.4f, 1.6f, -13.0f), new Vector3(1.05f, 0.85f, 0.14f), 0f), new Vector3(42.4f, 1.6f, -13.0f));
            RegisterHideOnly(ParkGroup.Cafe, AddNightWindow(holder, new Vector3(47.4f, 1.6f, -13.0f), new Vector3(1.15f, 0.85f, 0.14f), 0f), new Vector3(47.4f, 1.6f, -13.0f));    // 咖啡厅
            RegisterHideOnly(ParkGroup.Cafe, AddNightWindow(holder, new Vector3(52.6f, 1.6f, -13.0f), new Vector3(1.15f, 0.85f, 0.14f), 0f), new Vector3(52.6f, 1.6f, -13.0f));
            AddNightWindow(holder, new Vector3(-26.38f, 0.88f, -5.38f), new Vector3(0.92f, 0.54f, 0.16f), -45f); // 西岛售票亭
            AddNightWindow(holder, new Vector3(1.15f, 6.85f, 53.92f), new Vector3(0.68f, 0.94f, 0.16f), 0f);   // 灯塔石座南窗左
            AddNightWindow(holder, new Vector3(2.85f, 6.85f, 53.92f), new Vector3(0.68f, 0.94f, 0.16f), 0f);   // 灯塔石座南窗右
            AddNightWindow(holder, new Vector3(-0.08f, 6.85f, 55.15f), new Vector3(0.68f, 0.94f, 0.16f), 90f); // 灯塔石座西窗南
            AddNightWindow(holder, new Vector3(-0.08f, 6.85f, 56.85f), new Vector3(0.68f, 0.94f, 0.16f), 90f); // 灯塔石座西窗北
            AddNightWindow(holder, new Vector3(1.24f, 9.55f, 54.84f), new Vector3(0.58f, 0.72f, 0.18f), -33f); // 灯塔塔身下舷窗
            AddNightWindow(holder, new Vector3(1.32f, 11.15f, 54.96f), new Vector3(0.56f, 0.70f, 0.18f), -33f);// 灯塔塔身中舷窗
            AddNightWindow(holder, new Vector3(1.42f, 12.65f, 55.12f), new Vector3(0.52f, 0.64f, 0.18f), -33f);// 灯塔塔身上舷窗

            // 4. 北岛灯塔顶灯发光球 + 柔和羽化体积探照光束（原点 at 2.0, 14.62, 56.0）
            var beaconOrigin = new Vector3(2.0f, 14.62f, 56.0f);
            GameObject lanternCore = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(lanternCore.GetComponent<Collider>());
            lanternCore.name = "lighthouse-lantern-core";
            lanternCore.transform.SetParent(holder, false);
            lanternCore.transform.localPosition = beaconOrigin;
            lanternCore.transform.localScale = Vector3.one * 1.18f;
            var lanternMat = new Material(glowBase);
            var lr = lanternCore.GetComponent<Renderer>();
            lr.sharedMaterial = lanternMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nightBulbs.Add(new GlowBulb
            {
                Material = lanternMat,
                OffColor = new Color(1.00f, 0.86f, 0.44f, 1f),
                OnColor = new Color(1.00f, 0.92f, 0.52f, 1f),
                EmissionBoost = 2.4f
            });
            AddGlowHalo(holder, beaconOrigin, 3.6f);

            lighthouseBeamPivot = new GameObject("LighthouseBeamPivot").transform;
            lighthouseBeamPivot.SetParent(holder, false);
            lighthouseBeamPivot.localPosition = beaconOrigin;
            lighthouseBeamPivot.localRotation = Quaternion.Euler(0f, 52f, 0f);
            AddNightPointLight(lighthouseBeamPivot, "lighthouse-point", Vector3.zero, new Color(1f, 0.84f, 0.44f), 36f, 2.8f);

            Material beamSrc = assets.GetMaterial("light_beam") ?? assets.GetMaterial("fx_water_mist") ?? assets.GetMaterial("glow") ?? assets.GetMaterial("fx_glow");
            if (beamSrc != null)
            {
                lighthouseBeamMat = new Material(beamSrc);
                if (lighthouseBeamMat.HasProperty("_MainTex")) lighthouseBeamMat.mainTexture = Texture2D.whiteTexture;
                Mesh outerCone = CreateBeamCone(0.65f, 7.6f, 48f, 24);
                Mesh innerCone = CreateBeamCone(0.32f, 3.4f, 38f, 20);
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    AddBeamConeChild("LighthouseBeamCone", outerCone, dir);
                    AddBeamConeChild("LighthouseBeamConeCore", innerCone, dir);
                }
            }
        }

        void AddGlowBulbAndHalo(Transform parent, string name, Vector3 bulbPos, float haloSize, float bulbScale, Material glowBase = null, float emissionBoost = 1.9f)
        {
            Material matSrc = glowBase ?? assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(bulb.GetComponent<Collider>());
            bulb.name = name;
            bulb.transform.SetParent(parent, false);
            bulb.transform.localPosition = bulbPos;
            bulb.transform.localScale = Vector3.one * bulbScale;
            var mat = new Material(matSrc);
            var r = bulb.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var ptGo = new GameObject(name + "-pt");
            ptGo.transform.SetParent(parent, false);
            ptGo.transform.localPosition = bulbPos + Vector3.down * 0.15f;
            var ptLight = ptGo.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1f, 0.82f, 0.42f);
            ptLight.range = 8.5f;
            ptLight.intensity = 1.75f;
            ptLight.shadows = LightShadows.None;
            ptLight.enabled = false;

            nightBulbs.Add(new GlowBulb
            {
                Material = mat,
                OffColor = new Color(0.95f, 0.93f, 0.85f, 1f),
                OnColor = new Color(1.00f, 0.85f, 0.40f, 1f),
                EmissionBoost = emissionBoost,
                Position = bulbPos,
                ManualLight = ptLight
            });
            AddGlowHalo(parent, bulbPos, Mathf.Max(haloSize, 1.15f));
        }

        public void SetLampNear(Vector3 basePos, bool lit)
        {
            bool found = false;
            int state = lit ? 1 : -1;
            for (int i = 0; i < nightBulbs.Count; i++)
            {
                GlowBulb b = nightBulbs[i];
                if (b.Position.sqrMagnitude < 0.01f) continue;
                float dx = b.Position.x - basePos.x, dz = b.Position.z - basePos.z;
                if (dx * dx + dz * dz > 2.6f * 2.6f || Mathf.Abs(b.Position.y - basePos.y) > 4.2f) continue;
                b.OverrideState = state;
                nightBulbs[i] = b;
                found = true;
            }
            if (!found && lit && root != null)
            {
                Vector3 fallbackPos = basePos + Vector3.up * 2.38f;
                AddGlowBulbAndHalo(root, "night-lamp-dyn-" + nightBulbs.Count, fallbackPos, 1.45f, 0.48f);
                int idx = nightBulbs.Count - 1;
                GlowBulb b = nightBulbs[idx];
                b.OverrideState = 1;
                nightBulbs[idx] = b;
            }
            for (int i = 0; i < nightHalos.Count; i++)
            {
                GlowHalo h = nightHalos[i];
                if (h.Position.sqrMagnitude < 0.01f) continue;
                float dx = h.Position.x - basePos.x, dz = h.Position.z - basePos.z;
                if (dx * dx + dz * dz > 2.6f * 2.6f || Mathf.Abs(h.Position.y - basePos.y) > 4.2f) continue;
                h.OverrideState = state;
                nightHalos[i] = h;
            }
        }

        public bool ToggleLampNear(Vector3 basePos)
        {
            float baseGlow = Weather != null ? Mathf.Clamp01(Weather.TimeLook.LampGlow + Weather.Look.RainAmount * 0.25f + lighthousePulseBoost) : 0f;
            bool found = false;
            bool nextLit = true;
            for (int i = 0; i < nightBulbs.Count; i++)
            {
                GlowBulb b = nightBulbs[i];
                if (b.Position.sqrMagnitude < 0.01f) continue;
                float dx = b.Position.x - basePos.x, dz = b.Position.z - basePos.z;
                if (dx * dx + dz * dz > 2.6f * 2.6f || Mathf.Abs(b.Position.y - basePos.y) > 4.2f) continue;
                if (!found)
                {
                    float curGlow = b.OverrideState == 1 ? 1f : (b.OverrideState == -1 ? 0f : baseGlow);
                    nextLit = curGlow <= 0.35f;
                    found = true;
                }
                b.OverrideState = nextLit ? 1 : -1;
                nightBulbs[i] = b;
            }
            if (!found && root != null)
            {
                Vector3 fallbackPos = basePos + Vector3.up * 2.38f;
                AddGlowBulbAndHalo(root, "night-lamp-dyn-" + nightBulbs.Count, fallbackPos, 1.45f, 0.48f);
                int idx = nightBulbs.Count - 1;
                GlowBulb b = nightBulbs[idx];
                b.OverrideState = 1;
                nightBulbs[idx] = b;
                nextLit = true;
                found = true;
            }
            for (int i = 0; i < nightHalos.Count; i++)
            {
                GlowHalo h = nightHalos[i];
                if (h.Position.sqrMagnitude < 0.01f) continue;
                float dx = h.Position.x - basePos.x, dz = h.Position.z - basePos.z;
                if (dx * dx + dz * dz > 2.6f * 2.6f || Mathf.Abs(h.Position.y - basePos.y) > 4.2f) continue;
                h.OverrideState = nextLit ? 1 : -1;
                nightHalos[i] = h;
            }
            return nextLit;
        }

        void AddGlowHalo(Transform parent, Vector3 pos, float size)
        {
            Material fxGlow = assets.GetMaterial("fx_glow");
            Material src = fxGlow ?? assets.GetMaterial("glow");
            if (src == null) return;
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(halo.GetComponent<Collider>());
            halo.name = "night-halo";
            halo.transform.SetParent(parent, false);
            halo.transform.localPosition = pos;
            halo.transform.localScale = Vector3.one * size;
            var mat = new Material(src);
            if (fxGlow != null && mat.HasProperty("_Usedepth")) mat.SetFloat("_Usedepth", 0f);
            var r = halo.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            nightHalos.Add(new GlowHalo { Transform = halo.transform, Material = mat, IsFxGlow = fxGlow != null, Position = pos });
        }

        void AddBeamConeChild(string name, Mesh mesh, int dir)
        {
            var beamGo = new GameObject(name);
            beamGo.transform.SetParent(lighthouseBeamPivot, false);
            beamGo.transform.localPosition = Vector3.zero;
            beamGo.transform.localRotation = Quaternion.Euler(dir > 0 ? 100f : -100f, 0f, 0f);
            beamGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var br = beamGo.AddComponent<MeshRenderer>();
            br.sharedMaterial = lighthouseBeamMat;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            br.receiveShadows = false;
        }

        static Mesh CreateBeamCone(float r0, float r1, float length, int sides)
        {
            int vertCount = (sides + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var cols = new Color[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[sides * 6];
            float ny = -(r1 - r0) / Mathf.Max(0.01f, length);
            Color startCol = new Color(1f, 0.94f, 0.64f, 1.0f);
            Color endCol = new Color(1f, 0.85f, 0.45f, 0.25f);
            for (int i = 0; i <= sides; i++)
            {
                float ang = i * Mathf.PI * 2f / sides;
                float cx = Mathf.Cos(ang), cz = Mathf.Sin(ang);
                Vector3 n = new Vector3(cx, ny, cz).normalized;
                int idx = i * 2;
                verts[idx] = new Vector3(cx * r0, 0f, cz * r0);
                verts[idx + 1] = new Vector3(cx * r1, length, cz * r1);
                norms[idx] = n;
                norms[idx + 1] = n;
                cols[idx] = startCol;
                cols[idx + 1] = endCol;
                uvs[idx] = new Vector2(i / (float)sides, 0f);
                uvs[idx + 1] = new Vector2(i / (float)sides, 1f);
                if (i < sides)
                {
                    int t = i * 6;
                    tris[t] = idx; tris[t + 1] = idx + 1; tris[t + 2] = idx + 2;
                    tris[t + 3] = idx + 1; tris[t + 4] = idx + 3; tris[t + 5] = idx + 2;
                }
            }
            var mesh = new Mesh { name = "LighthouseBeamCone" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        void AddNightPointLight(Transform parent, string name, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            nightLights.Add(light);
            nightLightPeaks.Add(intensity);
        }

        Renderer AddNightWindow(Transform parent, Vector3 pos, Vector3 size, float yaw)
        {
            GameObject win = MeshObject("night-win", PartyMeshes.Box(size), pos, "white", false);
            win.transform.SetParent(parent, false);
            win.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var mat = new Material(assets.GetMaterial("night_glow") ?? assets.GetMaterial("white"));
            Renderer r = win.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            nightBulbs.Add(new GlowBulb
            {
                Material = mat,
                OffColor = new Color(0.45f, 0.62f, 0.76f, 1f),
                OnColor = new Color(1.00f, 0.84f, 0.40f, 1f),
                EmissionBoost = 1.95f
            });
            return r;
        }

        public void SetLighthouseBeamYawForShot(float yawDegrees)
        {
            if (lighthouseBeamPivot != null)
                lighthouseBeamPivot.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
        }

        void UpdateNightLights(float deltaTime)
        {
            if (Weather == null) return;
            if (lighthousePulseBoost > 0f) lighthousePulseBoost = Mathf.Max(0f, lighthousePulseBoost - deltaTime * 0.25f);
            float glow = Mathf.Clamp01(Weather.TimeLook.LampGlow + Weather.Look.RainAmount * 0.25f + lighthousePulseBoost);

            for (int i = 0; i < nightLights.Count; i++)
            {
                Light l = nightLights[i];
                if (l == null) continue;
                bool active = glow > 0.04f;
                if (l.enabled != active) l.enabled = active;
                if (active) l.intensity = nightLightPeaks[i] * glow;
            }

            for (int i = 0; i < nightBulbs.Count; i++)
            {
                GlowBulb b = nightBulbs[i];
                if (b.Material == null) continue;
                float itemGlow = b.OverrideState == 1 ? 1f : (b.OverrideState == -1 ? 0f : glow);
                if (b.ManualLight != null)
                {
                    bool manualOn = b.OverrideState == 1;
                    if (b.ManualLight.enabled != manualOn) b.ManualLight.enabled = manualOn;
                }
                if (b.Material.HasProperty("_Glow"))
                {
                    b.Material.SetColor("_Color", b.OffColor);
                    b.Material.SetColor("_GlowColor", b.OnColor);
                    b.Material.SetFloat("_Glow", itemGlow);
                    b.Material.SetFloat("_Boost", b.EmissionBoost > 0f ? b.EmissionBoost : 1.6f);
                }
                else
                {
                    Color c = Color.Lerp(b.OffColor, b.OnColor, itemGlow);
                    if (b.Material.HasProperty("_TintColor")) b.Material.SetColor("_TintColor", c);
                    else b.Material.color = c;
                }
            }

            for (int i = 0; i < nightHalos.Count; i++)
            {
                GlowHalo h = nightHalos[i];
                if (h.Transform == null) continue;
                float itemGlow = h.OverrideState == 1 ? 1f : (h.OverrideState == -1 ? 0f : glow);
                bool active = itemGlow > 0.04f;
                if (h.Transform.gameObject.activeSelf != active) h.Transform.gameObject.SetActive(active);
                if (!active) continue;
                if (Camera != null) h.Transform.rotation = Camera.transform.rotation;
                if (h.Material == null) continue;
                if (h.IsFxGlow)
                {
                    if (h.Material.HasProperty("_Color")) h.Material.SetColor("_Color", new Color(1f, 0.82f, 0.36f, Mathf.Clamp01(itemGlow * 0.82f)));
                    if (h.Material.HasProperty("_Emission")) h.Material.SetFloat("_Emission", 2.15f);
                }
                else if (h.Material.HasProperty("_TintColor"))
                {
                    h.Material.SetColor("_TintColor", new Color(1f, 0.82f, 0.38f, Mathf.Clamp01(itemGlow * 0.78f)));
                }
            }

            if (lighthouseBeamPivot != null)
            {
                lighthouseBeamPivot.Rotate(0f, 15f * deltaTime, 0f, Space.World);
                float beamGlow = Mathf.Clamp01(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.85f, Weather.TimeLook.Night)) + lighthousePulseBoost);
                bool showBeam = beamGlow > 0.04f;
                for (int i = 0; i < lighthouseBeamPivot.childCount; i++)
                {
                    Transform child = lighthouseBeamPivot.GetChild(i);
                    if (child.name.StartsWith("LighthouseBeamCone", System.StringComparison.Ordinal) && child.gameObject.activeSelf != showBeam)
                        child.gameObject.SetActive(showBeam);
                }
                if (lighthouseBeamMat != null)
                {
                    if (lighthouseBeamMat.HasProperty("_Color"))
                        lighthouseBeamMat.SetColor("_Color", new Color(1f, 0.92f, 0.60f, beamGlow * 0.95f));
                    else if (lighthouseBeamMat.HasProperty("_TintColor"))
                        lighthouseBeamMat.SetColor("_TintColor", new Color(1f, 0.88f, 0.52f, beamGlow * 0.95f));
                }
            }
        }
    }
}
