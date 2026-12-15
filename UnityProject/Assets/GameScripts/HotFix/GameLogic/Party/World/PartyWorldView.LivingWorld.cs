using System.Collections.Generic;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 第二阶段“活世界生态与海岸线微雕”（纯表现层，零影响锁步与导航路网）：
    /// 1. 六岛岸线礁石、拐角草花柔化方形边缘 + 主城竞技场门头/码头暖光串灯；
    /// 2. 白天飞舞彩蝶、高空海鸥群、外海慢航帆船；
    /// 3. 夜晚草丛流萤与高空许愿流星。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        struct ButterflyAgent
        {
            public Transform Root;
            public Transform WingL, WingR;
            public Vector3 Center;
            public float Radius, Phase, Speed;
        }

        struct GullAgent
        {
            public Transform Root;
            public Transform WingL, WingR;
            public Vector3 Center;
            public float RadiusX, RadiusZ, Altitude, Angle, Speed, FlapOffset;
        }

        struct FireflyAgent
        {
            public Transform Root, Halo;
            public Renderer Renderer;
            public Material Material, HaloMat;
            public Color GlowColor;
            public Vector3 Anchor;
            public float Phase, Speed;
        }

        struct ShootingStarAgent
        {
            public Transform Root;
            public Material Material;
            public Vector3 Start, End;
            public float Timer, Duration, Cooldown;
        }

        struct CruisingBoatAgent
        {
            public Transform Root;
            public Vector3 Center;
            public float RadiusX, RadiusZ, Angle, Speed;
        }

        struct ResidentNpcAgent
        {
            public Transform Root;
            public Vector3 Origin;
            public float BaseYaw, Phase;
        }

        struct CampfireSpot
        {
            public Vector3 Position;
            public GameObject FlameFx;
            public Light WarmLight;
            public bool AlwaysLit;
        }

        public static readonly Vector2 CruisingBoatCenterXZ = new Vector2(-19f, 12f);
        public const float CruisingBoatRadiusX = 152f;
        public const float CruisingBoatRadiusZ = 136f;

        Transform livingRoot;
        readonly List<ButterflyAgent> livingButterflies = new List<ButterflyAgent>();
        readonly List<GullAgent> livingGulls = new List<GullAgent>();
        readonly List<FireflyAgent> livingFireflies = new List<FireflyAgent>();
        readonly List<ShootingStarAgent> livingStars = new List<ShootingStarAgent>();
        readonly List<CruisingBoatAgent> livingBoats = new List<CruisingBoatAgent>();
        readonly List<ResidentNpcAgent> livingNpcs = new List<ResidentNpcAgent>();
        readonly List<CampfireSpot> livingCampfires = new List<CampfireSpot>();
        readonly List<Material> livingMaterials = new List<Material>();
        readonly List<Mesh> livingMeshes = new List<Mesh>();

        void BuildLivingWorld()
        {
            livingRoot = new GameObject("LivingWorld").transform;
            livingRoot.SetParent(root, false);

            BuildShorelinePolishAndFairyLights();
            BuildButterflies();
            BuildSkySeagulls();
            BuildCruisingBoats();
            BuildNightFirefliesAndStars();
            BuildResidentNpcs();
            BuildNightCampfires();
        }

        void BuildResidentNpcs()
        {
            // 4 位卡通驻场 NPC：主城迎宾机器人、游乐园导游 Jobee、南岛甜品店长 Zoya、南岛收宝掌柜 Larry
            var specs = new[]
            {
                (key: "opt_npc_robot", pos: new Vector3(3.8f, 0f, 3.6f), yaw: -135f, size: new Vector3(0.95f, 1.35f, 0.95f), label: "迎宾机器人小云", verb: "打招呼", kind: InteractKind.PropFlagSign),
                (key: "opt_npc_jobee", pos: new Vector3(37.5f, 0f, 10.65f), yaw: -115f, size: new Vector3(0.95f, 1.55f, 0.95f), label: "乐园导游乔比", verb: "问路", kind: InteractKind.PropFlagSign),
                (key: "opt_npc_zoya", pos: new Vector3(-12.5f, 0f, -28.45f), yaw: 180f, size: new Vector3(0.95f, 1.55f, 0.95f), label: "甜品店长佐娅", verb: "逛店", kind: InteractKind.PropMallShop),
                (key: "opt_npc_larry", pos: new Vector3(12.5f, 0f, -40.20f), yaw: 0f, size: new Vector3(0.95f, 1.55f, 0.95f), label: "收宝掌柜拉里", verb: "买卖", kind: InteractKind.PropMallSell)
            };
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                Transform npc = SpawnFit(sp.key, sp.pos, sp.yaw, sp.size);
                if (npc == null) continue;
                var pivot = new GameObject("npc-pivot-" + sp.key).transform;
                pivot.SetParent(livingRoot, false);
                pivot.localPosition = new Vector3(sp.pos.x, 0f, sp.pos.z);
                pivot.localRotation = Quaternion.Euler(0f, sp.yaw, 0f);
                npc.SetParent(pivot, true);
                livingNpcs.Add(new ResidentNpcAgent
                {
                    Root = pivot,
                    Origin = pivot.localPosition,
                    BaseYaw = sp.yaw,
                    Phase = i * 1.45f
                });
                int arg = sp.kind == InteractKind.PropMallShop ? 1 : (sp.kind == InteractKind.PropMallSell ? 1 : 0);
                RegisterInteractiveProp(sp.kind, sp.verb, sp.label, sp.pos, pivot, 2.8f, 1.85f, arg);
            }
        }

        void BuildNightCampfires()
        {
            // 西岛沙滩篝火区 & 6 号梦幻家园庭院篝火区（夜晚自动点燃卡通火焰并渐入柴火白噪音）
            Vector3[] spots =
            {
                new Vector3(-41.2f, 0f, -6.8f),
                new Vector3(35.2f, 0f, -45.5f)
            };
            string[] names = { "西湾沙滩篝火", "庭院暖暖篝火" };
            GameObject flamePrefab = assets.GetModel("fxprefab_campfire");
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 pos = spots[i];
                Transform pit = SpawnFit("opt_campfire", pos, i * 40f, new Vector3(1.55f, 0.72f, 1.55f));
                if (pit != null) pit.SetParent(livingRoot, true);

                GameObject flameGo = null;
                if (flamePrefab != null)
                {
                    flameGo = Object.Instantiate(flamePrefab, livingRoot, false);
                    flameGo.name = "campfire-flame-" + i;
                    flameGo.transform.position = pos + Vector3.up * 0.22f;
                    flameGo.transform.localScale = Vector3.one * 0.92f;
                    foreach (Collider c in flameGo.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                    SanitizeCampfireFx(flameGo);
                    flameGo.SetActive(false);
                }

                var lightGo = new GameObject("campfire-light-" + i);
                lightGo.transform.SetParent(livingRoot, false);
                lightGo.transform.position = pos + Vector3.up * 1.05f;
                Light warm = lightGo.AddComponent<Light>();
                warm.type = LightType.Point;
                warm.color = new Color(1.00f, 0.56f, 0.22f);
                warm.range = 10.5f;
                warm.intensity = 0f;
                warm.shadows = LightShadows.None;
                warm.enabled = false;

                livingCampfires.Add(new CampfireSpot
                {
                    Position = pos,
                    FlameFx = flameGo,
                    WarmLight = warm,
                    AlwaysLit = false
                });
                RegisterInteractiveProp(InteractKind.PropToy, "烤烤火", names[i], pos, pit, 2.8f, 1.35f);
            }
        }

        void SanitizeCampfireFx(GameObject flameGo)
        {
            if (flameGo == null) return;
            foreach (Transform t in flameGo.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Fire_1")
                    t.localPosition = new Vector3(t.localPosition.x, Mathf.Min(t.localPosition.y, 0.36f), t.localPosition.z);
            }
            foreach (ParticleSystem ps in flameGo.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                ParticleSystem.CollisionModule col = ps.collision;
                if (col.enabled && col.type == ParticleSystemCollisionType.World) col.enabled = false;
                ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
                if (r != null)
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    Material sm = r.sharedMaterial;
                    if (sm != null && sm.HasProperty("_Usedepth") && sm.GetFloat("_Usedepth") > 0f)
                    {
                        var clone = new Material(sm);
                        clone.SetFloat("_Usedepth", 0f);
                        r.sharedMaterial = clone;
                    }
                }
                if (ps.gameObject.name == "Smoke")
                {
                    Material smokeMat = assets.GetMaterial("fx_smoke");
                    if (r != null && smokeMat != null) r.sharedMaterial = smokeMat;
                    ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
                    sheet.enabled = false;
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.58f, 0.54f, 0.52f, 0.34f), new Color(0.48f, 0.46f, 0.45f, 0.22f));
                    main.startSize = new ParticleSystem.MinMaxCurve(0.40f, 0.78f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
                }
            }
        }

        public float SampleCampfireProximity(Vector3 listenerPos)
        {
            float best = 0f;
            for (int i = 0; i < livingCampfires.Count; i++)
            {
                CampfireSpot cf = livingCampfires[i];
                bool lit = cf.AlwaysLit || (cf.FlameFx != null && cf.FlameFx.activeSelf);
                if (!lit) continue;
                float dist = Vector3.Distance(listenerPos, cf.Position);
                float weight = Mathf.Clamp01(1f - dist / 14f);
                if (weight > best) best = weight;
            }
            return best;
        }

        void BuildShorelinePolishAndFairyLights()
        {
            // 六岛边缘礁石与草花柔化（严格放在可通行外围海崖与桥墩旁，绝不占用出生点与走廊）
            Vector4[] coastalRocks =
            {
                new Vector4(-16.7f, -0.35f, -12.7f, 15f),
                new Vector4(16.7f, -0.35f, -12.7f, -25f),
                new Vector4(-16.7f, -0.35f, 12.7f, 45f),
                new Vector4(16.7f, -0.35f, 12.7f, -55f),
                new Vector4(-23.6f, -0.35f, 20.2f, 35f),
                new Vector4(-23.6f, -0.35f, -20.2f, -30f),
                new Vector4(22.35f, -0.35f, -20.9f, 20f),
                new Vector4(-22.35f, -0.35f, -20.9f, -20f),
                new Vector4(57.15f, -0.35f, -23.9f, 40f),
                new Vector4(57.15f, -0.35f, -50.1f, -40f)
            };
            for (int i = 0; i < coastalRocks.Length; i++)
            {
                Vector3 rp = new Vector3(coastalRocks[i].x, coastalRocks[i].y, coastalRocks[i].z);
                Transform rk = SpawnFit(i % 2 == 0 ? "opt_rock_pile_01" : "opt_rock_pile_02", rp, coastalRocks[i].w, new Vector3(2.2f, 1.25f, 2.2f), false);
                if (rk != null) rk.SetParent(livingRoot, true);
            }

            Vector4[] edgeFlora =
            {
                new Vector4(-15.0f, 0f, 11.2f, 0f),
                new Vector4(15.0f, 0f, 11.2f, 90f),
                new Vector4(-15.1f, 0f, -4.4f, 45f),
                new Vector4(-25.4f, 0f, -18.5f, 25f),
                new Vector4(-41.5f, 0f, 17.8f, -35f),
                new Vector4(-19.5f, 0f, -36.0f, 65f),
                new Vector4(19.5f, 0f, -36.0f, -65f),
                new Vector4(29.6f, 0f, -25.2f, 30f),
                new Vector4(54.8f, 0f, -25.2f, -30f)
            };
            string[] floraModels = { "opt_autumn_flower_01", "opt_autumn_flower_05", "opt_autumn_grass_02" };
            for (int i = 0; i < edgeFlora.Length; i++)
            {
                Vector3 fp = new Vector3(edgeFlora[i].x, edgeFlora[i].y, edgeFlora[i].z);
                Transform fl = SpawnFit(floraModels[i % floraModels.Length], fp, edgeFlora[i].w, new Vector3(1.25f, 0.72f, 1.25f));
                if (fl != null)
                {
                    fl.SetParent(livingRoot, true);
                    ApplyFoliageWind(fl, 0.045f, 2.2f);
                }
            }

            // 主城竞技场门头 & 东码头串灯（夜晚自动亮起暖光并触发柔光 Bloom）
            Material bulbBase = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            UnityEngine.Physics.SyncTransforms();
            float gateX = (PartyLevel.ArenaArea.Min.X.ToFloat() + PartyLevel.ArenaArea.Max.X.ToFloat()) * 0.5f;
            float gateZ = PartyLevel.ArenaArea.Max.Z.ToFloat() + 0.2f;
            for (int i = 0; i < 5; i++)
            {
                float bx = Mathf.Lerp(gateX - 1.95f, gateX + 1.95f, i / 4f);
                AddGlowBulbAndHalo(livingRoot, "arena-fairy-" + i, new Vector3(bx, 3.74f, gateZ), 0.72f, 0.20f, bulbBase, 2.1f);
            }
            Vector3[] pierLights =
            {
                new Vector3(15.7f, 1.28f, 1.6f), new Vector3(15.7f, 1.28f, -1.6f),
                new Vector3(24.3f, 1.28f, 1.6f), new Vector3(24.3f, 1.28f, -1.6f)
            };
            for (int i = 0; i < pierLights.Length; i++)
                AddGlowBulbAndHalo(livingRoot, "pier-fairy-" + i, pierLights[i], 0.85f, 0.22f, bulbBase, 1.9f);
        }

        void BuildButterflies()
        {
            Mesh wingMesh = CreateQuadWingMesh(0.14f, 0.16f);
            livingMeshes.Add(wingMesh);
            Color[] colors =
            {
                new Color(1.00f, 0.52f, 0.78f),
                new Color(1.00f, 0.86f, 0.32f),
                new Color(0.42f, 0.88f, 1.00f),
                new Color(0.76f, 0.58f, 1.00f),
                new Color(1.00f, 0.66f, 0.42f)
            };
            Vector3[] anchors =
            {
                new Vector3(-7.5f, 1.25f, 7.2f), new Vector3(-5.0f, 1.35f, -7.8f), new Vector3(7.5f, 1.25f, 8.2f),
                new Vector3(-12.5f, 1.35f, 2.5f), new Vector3(12.2f, 1.30f, 8.8f), new Vector3(-31.0f, 1.35f, -1.5f),
                new Vector3(-47.5f, 1.55f, 12.2f), new Vector3(-49.0f, 1.45f, -12.5f), new Vector3(-4.5f, 1.35f, -30.0f),
                new Vector3(4.5f, 1.35f, -30.5f), new Vector3(33.2f, 1.30f, -43.5f), new Vector3(35.8f, 1.35f, -30.8f),
                new Vector3(40.5f, 1.25f, 7.5f), new Vector3(46.0f, 1.35f, 9.5f), new Vector3(61.5f, 1.35f, -3.5f),
                new Vector3(2.2f, 3.25f, 41.5f), new Vector3(-6.2f, 1.45f, 2.2f), new Vector3(26.8f, 1.30f, 2.0f)
            };

            Material baseMat = assets.GetMaterial("white");
            for (int i = 0; i < anchors.Length; i++)
            {
                var holder = new GameObject("Butterfly_" + i).transform;
                holder.SetParent(livingRoot, false);
                var mat = new Material(baseMat) { color = colors[i % colors.Length] };
                livingMaterials.Add(mat);
                Transform wl = CreateWingChild(holder, "WingL", wingMesh, mat, true);
                Transform wr = CreateWingChild(holder, "WingR", wingMesh, mat, false);
                livingButterflies.Add(new ButterflyAgent
                {
                    Root = holder, WingL = wl, WingR = wr,
                    Center = anchors[i], Radius = 1.6f + (i % 3) * 0.65f,
                    Phase = i * 1.15f, Speed = 0.85f + (i % 4) * 0.16f
                });
            }
        }

        void BuildSkySeagulls()
        {
            Mesh wingMesh = CreateSeagullWingMesh(0.90f, 0.17f);
            Mesh bodyMesh = ParkMeshes.RoundedBox(new Vector3(0.09f, 0.08f, 0.38f), 0.03f);
            livingMeshes.Add(wingMesh);
            livingMeshes.Add(bodyMesh);
            Material gullMat = new Material(assets.GetMaterial("night_glow") ?? assets.GetMaterial("white"));
            if (gullMat.HasProperty("_Glow"))
            {
                gullMat.SetColor("_Color", new Color(0.98f, 0.99f, 1.00f, 1f));
                gullMat.SetColor("_GlowColor", new Color(1.00f, 0.96f, 0.90f, 1f));
                gullMat.SetFloat("_Glow", 0.26f);
                gullMat.SetFloat("_Boost", 1.02f);
            }
            else
            {
                gullMat.color = new Color(0.98f, 0.99f, 1.00f, 1f);
            }
            livingMaterials.Add(gullMat);

            Vector3[] centers =
            {
                new Vector3(-54f, 11.2f, -36f), new Vector3(-62f, 12.6f, -42f), new Vector3(-48f, 11.8f, -44f),
                new Vector3(-66f, 13.4f, -33f), new Vector3(12f, 13.5f, -18f), new Vector3(38f, 14.5f, 10f),
                new Vector3(2f, 15.0f, 36f), new Vector3(34f, 12.5f, -32f)
            };
            for (int i = 0; i < centers.Length; i++)
            {
                var holder = new GameObject("Seagull_" + i).transform;
                holder.SetParent(livingRoot, false);
                var bodyGo = new GameObject("Body");
                bodyGo.transform.SetParent(holder, false);
                bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
                var br = bodyGo.AddComponent<MeshRenderer>();
                br.sharedMaterial = gullMat;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                br.receiveShadows = false;
                Transform wl = CreateWingChild(holder, "WingL", wingMesh, gullMat, true);
                Transform wr = CreateWingChild(holder, "WingR", wingMesh, gullMat, false);
                bool sunsetFlock = i < 4;
                livingGulls.Add(new GullAgent
                {
                    Root = holder, WingL = wl, WingR = wr,
                    Center = new Vector3(centers[i].x, 0f, centers[i].z),
                    Altitude = centers[i].y,
                    RadiusX = sunsetFlock ? 7.0f + (i % 3) * 1.0f : 11.0f + (i % 2) * 2.5f,
                    RadiusZ = sunsetFlock ? 6.0f + (i % 3) * 0.8f : 9.0f + (i % 2) * 2.0f,
                    Angle = i * 0.95f, Speed = (i % 2 == 0 ? 1f : -1f) * (0.24f + (i % 3) * 0.05f),
                    FlapOffset = i * 1.4f
                });
            }
        }

        void BuildCruisingBoats()
        {
            Mesh hullMesh = ParkMeshes.RoundedBox(new Vector3(2.15f, 0.92f, 4.9f), 0.28f);
            Mesh trimMesh = ParkMeshes.RoundedBox(new Vector3(2.28f, 0.20f, 5.1f), 0.07f);
            Mesh cabinMesh = ParkMeshes.RoundedBox(new Vector3(1.22f, 0.62f, 1.55f), 0.14f);
            Mesh mastMesh = ParkMeshes.RoundedBox(new Vector3(0.14f, 5.2f, 0.14f), 0.04f);
            Mesh boomMesh = ParkMeshes.RoundedBox(new Vector3(0.10f, 0.10f, 2.45f), 0.03f);
            Mesh mainSailMesh = CreateSailMesh(new Vector3(0f, 1.55f, 0.05f), new Vector3(0f, 5.45f, 0.12f), new Vector3(0f, 1.55f, -2.25f), 0.18f);
            Mesh jibSailMesh = CreateSailMesh(new Vector3(0f, 1.55f, 0.25f), new Vector3(0f, 4.95f, 0.22f), new Vector3(0f, 1.35f, 2.35f), 0.14f);
            Mesh flagMesh = CreateSailMesh(new Vector3(0f, 5.15f, 0.12f), new Vector3(0f, 5.60f, 0.12f), new Vector3(0f, 5.38f, -0.78f), 0.06f);
            livingMeshes.Add(hullMesh);
            livingMeshes.Add(trimMesh);
            livingMeshes.Add(cabinMesh);
            livingMeshes.Add(mastMesh);
            livingMeshes.Add(boomMesh);
            livingMeshes.Add(mainSailMesh);
            livingMeshes.Add(jibSailMesh);
            livingMeshes.Add(flagMesh);

            Material whiteBase = assets.GetMaterial("white");
            Material hullMat = new Material(whiteBase) { color = new Color(0.92f, 0.68f, 0.44f, 1f) };
            Material trimMat = new Material(whiteBase) { color = new Color(0.98f, 0.96f, 0.92f, 1f) };
            Material mastMat = new Material(whiteBase) { color = new Color(0.74f, 0.52f, 0.32f, 1f) };
            Material sailMat = new Material(assets.GetMaterial("night_glow") ?? whiteBase);
            if (sailMat.HasProperty("_Glow"))
            {
                sailMat.SetColor("_Color", Color.white);
                sailMat.SetColor("_GlowColor", new Color(1.00f, 0.96f, 0.90f, 1f));
                sailMat.SetFloat("_Glow", 0.22f);
                sailMat.SetFloat("_Boost", 1.05f);
            }
            else
            {
                sailMat.color = Color.white;
            }
            livingMaterials.Add(hullMat);
            livingMaterials.Add(trimMat);
            livingMaterials.Add(mastMat);
            livingMaterials.Add(sailMat);

            Color[] accentColors =
            {
                new Color(1.00f, 0.48f, 0.56f, 1f),
                new Color(0.42f, 0.86f, 0.78f, 1f),
                new Color(1.00f, 0.78f, 0.34f, 1f),
                new Color(0.68f, 0.58f, 1.00f, 1f),
                new Color(0.46f, 0.74f, 1.00f, 1f)
            };
            float[] startAngles = { 3.22f, 2.96f, 0.30f, 1.15f, 4.85f };
            for (int i = 0; i < startAngles.Length; i++)
            {
                Material accentMat = new Material(whiteBase) { color = accentColors[i] };
                livingMaterials.Add(accentMat);
                Transform b = CreateCruisingSailboat(i, hullMesh, trimMesh, cabinMesh, mastMesh, boomMesh, mainSailMesh, jibSailMesh, flagMesh, hullMat, trimMat, mastMat, sailMat, accentMat);
                b.SetParent(livingRoot, false);
                livingBoats.Add(new CruisingBoatAgent
                {
                    Root = b,
                    Center = new Vector3(CruisingBoatCenterXZ.x, -3.18f, CruisingBoatCenterXZ.y),
                    RadiusX = CruisingBoatRadiusX, RadiusZ = CruisingBoatRadiusZ,
                    Angle = startAngles[i], Speed = 0.018f
                });
            }
        }

        Transform CreateCruisingSailboat(int idx, Mesh hullMesh, Mesh trimMesh, Mesh cabinMesh, Mesh mastMesh, Mesh boomMesh,
            Mesh mainSailMesh, Mesh jibSailMesh, Mesh flagMesh, Material hullMat, Material trimMat, Material mastMat, Material sailMat, Material accentMat)
        {
            var boat = new GameObject("CruisingSailboat_" + idx).transform;
            AddBoatPart(boat, "Hull", hullMesh, hullMat, new Vector3(0f, 0.12f, 0f));
            AddBoatPart(boat, "DeckTrim", trimMesh, accentMat, new Vector3(0f, 0.52f, 0f));
            AddBoatPart(boat, "Cabin", cabinMesh, trimMat, new Vector3(0f, 0.86f, -0.55f));
            AddBoatPart(boat, "Mast", mastMesh, mastMat, new Vector3(0f, 3.05f, 0.15f));
            AddBoatPart(boat, "Boom", boomMesh, mastMat, new Vector3(0f, 1.48f, -1.05f));
            AddBoatPart(boat, "MainSail", mainSailMesh, sailMat, Vector3.zero);
            AddBoatPart(boat, "JibSail", jibSailMesh, sailMat, Vector3.zero);
            AddBoatPart(boat, "Pennant", flagMesh, accentMat, Vector3.zero);
            return boat;
        }

        static void AddBoatPart(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void BuildNightFirefliesAndStars()
        {
            Material glowBase = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            Material fxGlowSrc = assets.GetMaterial("fx_glow") ?? assets.GetMaterial("glow");
            Vector3[] fireflySpots =
            {
                new Vector3(-3.6f, 1.25f, 8.2f), new Vector3(-1.6f, 1.45f, 9.6f), new Vector3(0.2f, 1.35f, 10.6f),
                new Vector3(3.8f, 1.40f, 10.4f), new Vector3(5.6f, 1.30f, 9.2f), new Vector3(7.8f, 1.55f, 8.6f),
                new Vector3(9.6f, 1.45f, 7.2f), new Vector3(4.8f, 1.65f, 7.6f),
                new Vector3(-7.0f, 1.2f, 9.2f), new Vector3(7.0f, 1.1f, 9.6f), new Vector3(13.8f, 1.2f, 9.4f),
                new Vector3(-14.0f, 1.2f, 1.5f), new Vector3(-3.8f, 1.1f, -9.8f), new Vector3(1.2f, 1.2f, -9.6f),
                new Vector3(27.5f, 1.1f, 2.8f), new Vector3(31.5f, 1.2f, -26.5f), new Vector3(54.5f, 1.3f, -26.2f),
                new Vector3(31.2f, 1.2f, -44.2f), new Vector3(54.2f, 1.2f, -47.2f), new Vector3(35.0f, 1.1f, -31.8f),
                new Vector3(-18.2f, 1.2f, -24.5f), new Vector3(18.2f, 1.2f, -24.5f), new Vector3(-18.2f, 1.2f, -47.5f),
                new Vector3(18.2f, 1.2f, -47.5f), new Vector3(-46.5f, 1.4f, 14.5f), new Vector3(-56.5f, 1.4f, 15.0f),
                new Vector3(-47.5f, 1.4f, -15.0f), new Vector3(38.0f, 1.2f, 8.5f), new Vector3(52.0f, 1.3f, 8.5f),
                new Vector3(65.0f, 1.3f, 6.0f), new Vector3(68.0f, 1.3f, -18.0f), new Vector3(-1.5f, 3.1f, 41.0f),
                new Vector3(5.5f, 6.4f, 52.0f), new Vector3(-4.0f, 6.4f, 52.5f)
            };

            for (int i = 0; i < fireflySpots.Length; i++)
            {
                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(orb.GetComponent<Collider>());
                orb.name = "Firefly_" + i;
                orb.transform.SetParent(livingRoot, false);
                orb.transform.localScale = Vector3.one * 0.085f;
                var mat = new Material(glowBase);
                Color warm = i % 3 == 0 ? new Color(0.84f, 1.00f, 0.42f, 1f) : new Color(1.00f, 0.90f, 0.44f, 1f);
                if (mat.HasProperty("_Glow"))
                {
                    mat.SetColor("_Color", warm * 0.72f);
                    mat.SetColor("_GlowColor", warm);
                    mat.SetFloat("_Boost", 1.95f);
                }
                var ren = orb.GetComponent<Renderer>();
                ren.sharedMaterial = mat;
                ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ren.receiveShadows = false;
                livingMaterials.Add(mat);

                Transform haloTr = null;
                Material haloMat = null;
                if (fxGlowSrc != null)
                {
                    GameObject hGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(hGo.GetComponent<Collider>());
                    hGo.name = "FireflyHalo_" + i;
                    hGo.transform.SetParent(orb.transform, false);
                    hGo.transform.localScale = Vector3.one * 4.2f;
                    haloMat = new Material(fxGlowSrc);
                    if (haloMat.HasProperty("_Usedepth")) haloMat.SetFloat("_Usedepth", 0f);
                    var hr = hGo.GetComponent<Renderer>();
                    hr.sharedMaterial = haloMat;
                    hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    hr.receiveShadows = false;
                    livingMaterials.Add(haloMat);
                    haloTr = hGo.transform;
                }

                livingFireflies.Add(new FireflyAgent
                {
                    Root = orb.transform, Halo = haloTr, Renderer = ren, Material = mat, HaloMat = haloMat, GlowColor = warm,
                    Anchor = fireflySpots[i], Phase = i * 0.93f, Speed = 0.72f + (i % 4) * 0.18f
                });
            }

            // 高空许愿流星（2 颗对象池）
            for (int i = 0; i < 2; i++)
            {
                GameObject starGo = MeshObject("ShootingStar_" + i, PartyMeshes.Box(new Vector3(0.24f, 0.24f, 4.8f)), Vector3.up * 80f, "white", false);
                starGo.transform.SetParent(livingRoot, false);
                var starMat = new Material(glowBase);
                if (starMat.HasProperty("_Glow"))
                {
                    starMat.SetColor("_Color", Color.white);
                    starMat.SetColor("_GlowColor", new Color(1.0f, 0.96f, 0.76f, 1f));
                    starMat.SetFloat("_Glow", 1f);
                    starMat.SetFloat("_Boost", 2.8f);
                }
                starGo.GetComponent<Renderer>().sharedMaterial = starMat;
                starGo.SetActive(false);
                livingMaterials.Add(starMat);
                livingStars.Add(new ShootingStarAgent
                {
                    Root = starGo.transform, Material = starMat,
                    Timer = -1f, Duration = 0.95f, Cooldown = 1.6f + i * 3.8f
                });
            }
        }

        static Mesh CreateQuadWingMesh(float width, float length)
        {
            var m = new Mesh();
            m.vertices = new[]
            {
                new Vector3(0f, 0f, -length * 0.5f),
                new Vector3(width, 0f, -length * 0.35f),
                new Vector3(width * 0.85f, 0f, length * 0.5f),
                new Vector3(0f, 0f, length * 0.4f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh CreateSeagullWingMesh(float width, float length)
        {
            // 双面细长 M 型海鸥翼：近身段优雅上拱、后缘收窄、翼尖修长后掠，避免远景变粗三角
            var m = new Mesh();
            Vector3 r0 = new Vector3(0f, 0f, -length * 0.42f);
            Vector3 r1 = new Vector3(0f, 0.015f, length * 0.52f);
            Vector3 m0 = new Vector3(width * 0.46f, 0.18f, -length * 0.24f);
            Vector3 m1 = new Vector3(width * 0.44f, 0.20f, length * 0.35f);
            Vector3 tip = new Vector3(width, 0.03f, -length * 1.28f);
            m.vertices = new[]
            {
                r0, r1, m1, m0, tip,
                r0, r1, m1, m0, tip
            };
            m.triangles = new[]
            {
                0, 1, 2, 0, 2, 3, 3, 2, 4,
                5, 7, 6, 5, 8, 7, 8, 9, 7
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(1f, 0.2f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(1f, 0.2f)
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh CreateSailMesh(Vector3 root, Vector3 peak, Vector3 clew, float curveX)
        {
            // 双面弧形三角帆（正面与背面独立法线，受风微微鼓起）
            var m = new Mesh();
            Vector3 belly = (root + peak + clew) / 3f + new Vector3(curveX, 0f, 0f);
            m.vertices = new[]
            {
                root, peak, clew, belly,
                root, peak, clew, belly
            };
            m.triangles = new[]
            {
                0, 1, 3, 1, 2, 3, 2, 0, 3,
                4, 7, 5, 5, 7, 6, 6, 7, 4
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0.45f, 0.45f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0.45f, 0.45f)
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Transform CreateWingChild(Transform parent, string name, Mesh mesh, Material mat, bool left)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(left ? -1f : 1f, 1f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        public void FrameLivingOceanForShot()
        {
            if (livingBoats.Count >= 2)
            {
                CruisingBoatAgent b0 = livingBoats[0];
                b0.Angle = 3.92f;
                livingBoats[0] = b0;
                CruisingBoatAgent b1 = livingBoats[1];
                b1.Angle = 3.66f;
                livingBoats[1] = b1;
            }
            for (int i = 0; i < 4 && i < livingGulls.Count; i++)
            {
                GullAgent g = livingGulls[i];
                g.Angle = 0.6f + i * 1.35f;
                livingGulls[i] = g;
            }
        }

        void UpdateLivingWorld(float deltaTime)
        {
            float now = Time.time;
            float night = Weather != null ? Weather.TimeLook.Night : 0f;
            float wetness = Weather != null ? Weather.Look.Wetness : 0f;

            // 1. 白天彩蝶
            bool showButterflies = night < 0.45f && wetness < 0.65f;
            float bScale = showButterflies ? Mathf.Clamp01(1f - night * 1.8f) : 0f;
            for (int i = 0; i < livingButterflies.Count; i++)
            {
                ButterflyAgent b = livingButterflies[i];
                if (b.Root == null) continue;
                if (b.Root.gameObject.activeSelf != showButterflies)
                    b.Root.gameObject.SetActive(showButterflies);
                if (!showButterflies) continue;

                float t = now * b.Speed + b.Phase;
                float x = b.Center.x + Mathf.Sin(t) * b.Radius;
                float z = b.Center.z + Mathf.Sin(t * 2f) * (b.Radius * 0.55f);
                float y = b.Center.y + Mathf.Sin(t * 3.1f) * 0.28f;
                float dx = Mathf.Cos(t) * b.Radius * b.Speed;
                float dz = Mathf.Cos(t * 2f) * b.Radius * 1.1f * b.Speed;
                b.Root.localPosition = new Vector3(x, y, z);
                if (dx * dx + dz * dz > 1e-4f)
                    b.Root.localRotation = Quaternion.Euler(0f, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0f);
                b.Root.localScale = Vector3.one * bScale;
                float flap = Mathf.Sin(now * 16f + b.Phase * 4f) * 52f;
                b.WingL.localRotation = Quaternion.Euler(0f, 0f, -15f - flap);
                b.WingR.localRotation = Quaternion.Euler(0f, 0f, 15f + flap);
            }

            // 2. 高空海鸥
            for (int i = 0; i < livingGulls.Count; i++)
            {
                GullAgent g = livingGulls[i];
                if (g.Root == null) continue;
                g.Angle += g.Speed * deltaTime;
                float x = g.Center.x + Mathf.Cos(g.Angle) * g.RadiusX;
                float z = g.Center.z + Mathf.Sin(g.Angle) * g.RadiusZ;
                float vx = -Mathf.Sin(g.Angle) * g.RadiusX * g.Speed;
                float vz = Mathf.Cos(g.Angle) * g.RadiusZ * g.Speed;
                g.Root.localPosition = new Vector3(x, g.Altitude + Mathf.Sin(now * 0.8f + g.FlapOffset) * 0.65f, z);
                if (vx * vx + vz * vz > 1e-4f)
                    g.Root.localRotation = Quaternion.Euler(0f, Mathf.Atan2(vx, vz) * Mathf.Rad2Deg, -8f * Mathf.Sign(g.Speed));
                float flapCycle = Mathf.Sin(now * 2.2f + g.FlapOffset);
                float wingAngle = flapCycle > 0f ? Mathf.Sin(now * 11f + g.FlapOffset) * 28f : 8f;
                g.WingL.localRotation = Quaternion.Euler(0f, 0f, -wingAngle);
                g.WingR.localRotation = Quaternion.Euler(0f, 0f, wingAngle);
                livingGulls[i] = g;
            }

            // 3. 外海航行帆船
            for (int i = 0; i < livingBoats.Count; i++)
            {
                CruisingBoatAgent cb = livingBoats[i];
                if (cb.Root == null) continue;
                cb.Angle += cb.Speed * deltaTime;
                float x = cb.Center.x + Mathf.Cos(cb.Angle) * cb.RadiusX;
                float z = cb.Center.z + Mathf.Sin(cb.Angle) * cb.RadiusZ;
                float vx = -Mathf.Sin(cb.Angle) * cb.RadiusX;
                float vz = Mathf.Cos(cb.Angle) * cb.RadiusZ;
                cb.Root.localPosition = new Vector3(x, cb.Center.y + Mathf.Sin(now * 1.4f + i * 2f) * 0.14f, z);
                cb.Root.localRotation = Quaternion.Euler(Mathf.Sin(now * 1.2f + i) * 2.5f, Mathf.Atan2(vx, vz) * Mathf.Rad2Deg, Mathf.Cos(now * 1.5f + i) * 3.0f);
                livingBoats[i] = cb;
            }

            // 4. 夜晚草丛流萤
            bool showFireflies = night > 0.22f;
            float fireflyWeight = Mathf.InverseLerp(0.22f, 0.65f, night);
            for (int i = 0; i < livingFireflies.Count; i++)
            {
                FireflyAgent ff = livingFireflies[i];
                if (ff.Root == null) continue;
                if (ff.Root.gameObject.activeSelf != showFireflies)
                    ff.Root.gameObject.SetActive(showFireflies);
                if (!showFireflies) continue;
                float t = now * ff.Speed + ff.Phase;
                ff.Root.localPosition = ff.Anchor + new Vector3(Mathf.Sin(t) * 1.25f, Mathf.Sin(t * 1.7f) * 0.45f, Mathf.Cos(t * 0.85f) * 1.25f);
                float pulse = (0.50f + 0.50f * Mathf.Sin(now * 3.8f + ff.Phase * 2f)) * fireflyWeight;
                ff.Root.localScale = Vector3.one * (0.070f + 0.032f * pulse);
                if (ff.Material != null && ff.Material.HasProperty("_Glow"))
                    ff.Material.SetFloat("_Glow", pulse);
                if (ff.Halo != null && ff.HaloMat != null)
                {
                    if (Camera != null) ff.Halo.rotation = Camera.transform.rotation;
                    if (ff.HaloMat.HasProperty("_Color"))
                        ff.HaloMat.SetColor("_Color", new Color(ff.GlowColor.r, ff.GlowColor.g, ff.GlowColor.b, Mathf.Clamp01(0.18f + pulse * 0.48f) * fireflyWeight));
                }
            }

            // 5. 夜空流星
            for (int i = 0; i < livingStars.Count; i++)
            {
                ShootingStarAgent st = livingStars[i];
                if (st.Root == null) continue;
                if (night < 0.45f)
                {
                    if (st.Root.gameObject.activeSelf) st.Root.gameObject.SetActive(false);
                    st.Timer = -1f;
                    livingStars[i] = st;
                    continue;
                }
                if (st.Timer < 0f)
                {
                    st.Cooldown -= deltaTime;
                    if (st.Cooldown <= 0f)
                    {
                        float az = (i * 2.1f + now * 0.47f) % (Mathf.PI * 2f);
                        st.Start = new Vector3(Mathf.Cos(az) * 135f, 58f + (i % 2) * 8f, Mathf.Sin(az) * 135f);
                        st.End = st.Start + new Vector3(-Mathf.Sin(az) * 42f, -20f, Mathf.Cos(az) * 42f);
                        st.Timer = 0f;
                        st.Root.gameObject.SetActive(true);
                    }
                }
                else
                {
                    st.Timer += deltaTime;
                    float u = st.Timer / Mathf.Max(0.1f, st.Duration);
                    if (u >= 1f)
                    {
                        st.Timer = -1f;
                        st.Cooldown = 4.2f + (i * 2.7f);
                        st.Root.gameObject.SetActive(false);
                    }
                    else
                    {
                        Vector3 pos = Vector3.Lerp(st.Start, st.End, u);
                        st.Root.localPosition = pos;
                        st.Root.localRotation = Quaternion.LookRotation((st.End - st.Start).normalized);
                        float fade = Mathf.Sin(u * Mathf.PI);
                        st.Root.localScale = new Vector3(1f, 1f, Mathf.Lerp(0.35f, 1.4f, fade));
                    }
                }
                livingStars[i] = st;
            }

            // 6. 驻场 NPC 温和呼吸与迎宾转向（仅 12m 内触发朝向，极省 CPU）
            bool hasLocal = TryGetLocalActorPosition(out Vector3 localPos);
            for (int i = 0; i < livingNpcs.Count; i++)
            {
                ResidentNpcAgent npc = livingNpcs[i];
                if (npc.Root == null) continue;
                float bob = Mathf.Sin(now * 2.2f + npc.Phase) * 0.035f;
                npc.Root.localPosition = npc.Origin + Vector3.up * bob;
                float targetYaw = npc.BaseYaw + Mathf.Sin(now * 0.9f + npc.Phase) * 7f;
                if (hasLocal)
                {
                    Vector3 toPlayer = localPos - npc.Origin;
                    toPlayer.y = 0f;
                    if (toPlayer.sqrMagnitude > 0.25f && toPlayer.sqrMagnitude < 121f)
                        targetYaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                }
                Quaternion desired = Quaternion.Euler(0f, targetYaw, 0f);
                npc.Root.localRotation = Quaternion.Slerp(npc.Root.localRotation, desired, 1f - Mathf.Exp(-5f * deltaTime));
            }

            // 7. 夜场海岛篝火（黄昏与夜晚自动点燃跳跃火焰并伴随温暖摇曳光效）
            bool campfireLit = night > 0.22f || Weather.TimeLook.Sunset > 0.35f;
            float fireStrength = Mathf.Max(Mathf.InverseLerp(0.22f, 0.65f, night), Weather.TimeLook.Sunset * 0.85f);
            for (int i = 0; i < livingCampfires.Count; i++)
            {
                CampfireSpot cf = livingCampfires[i];
                bool active = cf.AlwaysLit || campfireLit;
                if (cf.FlameFx != null && cf.FlameFx.activeSelf != active)
                    cf.FlameFx.SetActive(active);
                if (cf.WarmLight != null)
                {
                    cf.WarmLight.enabled = active;
                    if (active)
                    {
                        float flicker = 0.85f + 0.15f * Mathf.Sin(now * 11.5f + i * 2.1f);
                        cf.WarmLight.intensity = 2.1f * Mathf.Max(0.45f, fireStrength) * flicker;
                    }
                }
            }
        }

        void DisposeLivingWorld()
        {
            for (int i = 0; i < livingMaterials.Count; i++)
                if (livingMaterials[i] != null) Object.Destroy(livingMaterials[i]);
            livingMaterials.Clear();
            for (int i = 0; i < livingMeshes.Count; i++)
                if (livingMeshes[i] != null) Object.Destroy(livingMeshes[i]);
            livingMeshes.Clear();
            livingButterflies.Clear();
            livingGulls.Clear();
            livingFireflies.Clear();
            livingStars.Clear();
            livingBoats.Clear();
            livingNpcs.Clear();
            livingCampfires.Clear();
        }
    }
}
