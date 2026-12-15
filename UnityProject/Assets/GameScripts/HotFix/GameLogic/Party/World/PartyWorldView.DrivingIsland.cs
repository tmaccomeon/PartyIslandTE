using System.Collections.Generic;
using EVP;
using LobbySync.Physics;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 7 号岛「极速赛车岛」3D 真实驾驶赛道、EVP5 车库、28Hz 多人同步与真物理碰撞：
    /// 1. 开阔海岛平台与连续 PhysX 地面/低摩擦防出界护栏，无缝对齐 GroundMaterialManager（刹车胎印 + 漂移胎烟）；
    /// 2. 120 段闭合 GP 沥青赛道、红白弯道路肩、高净空 Start/Finish 龙门、3 处氮气充能加速带、维修区遮阳棚与 5 辆不同手感 EVP5 真物理赛车；
    /// 3. 2 辆带底盘碰撞体与防追尾减速的 AI 领航车同场驰骋，支持 3 圈/单圈计时、第一/第三视角切换、双向多人车撞冲击与行人防穿模推开。
    /// </summary>
    public sealed class PartyAiPaceCarMarker : MonoBehaviour
    {
        public int PaceIndex;
    }

    public sealed partial class PartyWorldView
    {
        const float DriveIslandMinX = -116f, DriveIslandMaxX = -24f, DriveIslandMinZ = 28f, DriveIslandMaxZ = 96f;
        const float CircuitHalfWidth = 5.25f;

        sealed class AiPaceCar
        {
            public int Index;
            public Transform Root;
            public Rigidbody Body;
            public readonly Transform[] Wheels = new Transform[4];
            public float TrackDist;
            public float BaseSpeed;
            public float CurSpeed;
            public float LaneOffset;
            public float WheelSpin;
            public float YOffset;
            public float StumbleTimer;
            public Vector3 JoltOffset;
            public Vector3 ChassisCenterLocal;
            public Vector3 ChassisHalfExtents;
            public Light Headlight;
        }

        Transform driveRoot;
        readonly List<PartyVehicleController> driveVehicles = new List<PartyVehicleController>(5);
        readonly List<AiPaceCar> paceCars = new List<AiPaceCar>(2);
        readonly List<Vector3> circuitPoints = new List<Vector3>(128);
        readonly List<float> circuitCumDist = new List<float>(128);
        float circuitTotalLength;
        readonly List<Vector3> nitroPadPositions = new List<Vector3>(3);
        readonly List<Transform> nitroPadVisuals = new List<Transform>(3);
        readonly Dictionary<int, float> vehicleCollisionCooldowns = new Dictionary<int, float>(16);

        GroundMaterialManager groundMatManager;
        TireMarksRenderer tireMarksRenderer;
        TireParticleEmitter tireSmokeEmitter;
        PhysicMaterial asphaltPhysMat, bodySlidePhysMat;

        PartyVehicleController activeVehicle;
        int drivingActorVehicleIndex = -1;
        bool vehicleFirstPerson;
        float vehicleFirstPersonLookYaw, vehicleFirstPersonLookPitch;
        float vehiclePoseRpcTimer, vehicleStreamTimer, vehicleLockstepSyncTimer;
        float drivingCameraShake;
        float pedestrianHitCooldown;
        bool pendingExitDriveSync;
        Vector3 pendingExitSyncPos;
        int currentDriveLap = 1;
        int currentDriveSector;
        float currentLapTimer;
        int bestLapCoinsCooldown;

        // 截图导演或自动化测试用的临时驾驶输入覆盖
        public bool VehicleScriptedOverride;
        public float VehicleScriptedThrottle;
        public float VehicleScriptedBrake;
        public float VehicleScriptedSteer;
        public float VehicleScriptedHandbrake;
        public bool VehicleScriptedNitro;

        public bool VehicleDriveActive => activeVehicle != null && !disposed;
        public bool VehicleFirstPersonActive => VehicleDriveActive && vehicleFirstPerson;
        public float VehicleSpeedKmh => activeVehicle != null ? activeVehicle.SpeedKmh : 0f;
        public float VehicleNitroNormalized => activeVehicle != null ? activeVehicle.Nitro : 0f;
        public string ActiveVehicleName => activeVehicle != null ? activeVehicle.Spec.DisplayName : "";

        public void GetDrivingTelemetry(out string main, out string sub, out float bar01)
        {
            if (activeVehicle == null)
            {
                main = "";
                sub = "";
                bar01 = 0f;
                return;
            }
            int kmhVal = Mathf.RoundToInt(activeVehicle.SpeedKmh);
            string best = PartySettings.BestLapSeconds > 0f ? (" · 最佳 " + PartySettings.BestLapSeconds.ToString("00.0") + "s") : "";
            string nitroTag = activeVehicle.NitroActive ? "氮气全开 · " : "";
            main = nitroTag + activeVehicle.Spec.DisplayName + " · " + kmhVal + " km/h · 第" + currentDriveLap + "圈 " + currentLapTimer.ToString("00.0") + "s" + best;
            bool touch = InputDevice is TouchInput || PlatformProfiles.Current.UseTouchControls;
            sub = touch
                ? (vehicleFirstPerson
                    ? "第一视角 · 左摇杆转向 · 油门 · 刹车/倒车 · 氮气 · 漂移"
                    : "左摇杆转向 · 油门加速 · 刹车/倒车 · 氮气冲刺 · 漂移过弯")
                : (vehicleFirstPerson
                    ? "第一视角 · W/S 油门刹车 · Shift 氮气 · Space 漂移 · V 视角 · F 下车"
                    : "W/S 油门刹车 · A/D 转向 · Shift 氮气 · Space 漂移 · R 扶正 · V 视角 · F 下车");
            bar01 = activeVehicle.Nitro;
        }

        void BuildDrivingIsland()
        {
            driveRoot = new GameObject("DrivingCircuitIsland").transform;
            driveRoot.SetParent(archipelagoRoot, false);

            // 1. 准备 PhysX 物理材质 + EVP GroundMaterialManager（必须在生成车辆前完成，确保 FindObjectOfType 一次命中）
            asphaltPhysMat = new PhysicMaterial("PartyAsphaltPhys")
            {
                dynamicFriction = 0.88f,
                staticFriction = 0.88f,
                bounciness = 0.0f,
                frictionCombine = PhysicMaterialCombine.Average
            };
            bodySlidePhysMat = new PhysicMaterial("PartyCarBodyPhys")
            {
                dynamicFriction = 0.06f,
                staticFriction = 0.06f,
                bounciness = 0.14f,
                frictionCombine = PhysicMaterialCombine.Minimum
            };

            BuildEvpGroundManager();
            BuildDrivingPhysicsDeckAndRails();
            BuildCircuitGeometryAndProps();
            BuildDriveVehicleFleet();
            BuildAiPaceCars();
        }

        void BuildEvpGroundManager()
        {
            var gmmGo = new GameObject("EvpGroundMaterialManager");
            gmmGo.transform.SetParent(driveRoot, false);

            var marksGo = new GameObject("EvpTireMarks");
            marksGo.transform.SetParent(gmmGo.transform, false);
            tireMarksRenderer = marksGo.AddComponent<TireMarksRenderer>();
            tireMarksRenderer.maxMarks = 640;
            tireMarksRenderer.minDistance = 0.16f;
            tireMarksRenderer.groundOffset = 0.025f;
            tireMarksRenderer.fadeOutRange = 0.45f;
            tireMarksRenderer.material = assets.GetMaterial("evp_skidmarks") ?? assets.GetMaterial("dark");

            var smokeGo = new GameObject("EvpTireSmoke");
            smokeGo.transform.SetParent(gmmGo.transform, false);
            var ps = smokeGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            var em = ps.emission;
            em.enabled = false;
            var pr = smokeGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = assets.GetMaterial("evp_tire_smoke") ?? assets.GetMaterial("fx_smoke");
            pr.renderMode = ParticleSystemRenderMode.Billboard;

            tireSmokeEmitter = smokeGo.AddComponent<TireParticleEmitter>();
            tireSmokeEmitter.mode = TireParticleEmitter.Mode.PressureAndSkid;
            tireSmokeEmitter.emissionRate = 18f;
            tireSmokeEmitter.maxLifetime = 1.6f;
            tireSmokeEmitter.Color1 = new Color(0.88f, 0.90f, 0.94f, 0.45f);
            tireSmokeEmitter.Color2 = new Color(0.72f, 0.76f, 0.82f, 0.32f);
            tireSmokeEmitter.randomColor = true;

            groundMatManager = gmmGo.AddComponent<GroundMaterialManager>();
            groundMatManager.groundMaterials = new[]
            {
                new GroundMaterial
                {
                    physicMaterial = asphaltPhysMat,
                    grip = 1.08f,
                    drag = 0.06f,
                    marksRenderer = tireMarksRenderer,
                    particleEmitter = tireSmokeEmitter,
                    surfaceType = GroundMaterial.SurfaceType.Hard
                }
            };
        }

        void BuildDrivingPhysicsDeckAndRails()
        {
            var physHolder = new GameObject("DrivePhysColliders").transform;
            physHolder.SetParent(driveRoot, false);

            void AddPhysBox(string n, Vector3 c, Vector3 s, PhysicMaterial mat)
            {
                var go = new GameObject(n);
                go.transform.SetParent(physHolder, false);
                go.transform.localPosition = c;
                var bc = go.AddComponent<BoxCollider>();
                bc.size = s;
                bc.sharedMaterial = mat;
            }

            // 8 号岛全境平滑底层路面碰撞体（Y 顶面精确为 0）
            AddPhysBox("PhysDeck", new Vector3(-70f, -1.5f, 62f), new Vector3(92f, 3.0f, 68f), asphaltPhysMat);

            // 四周平滑低摩擦防护壁（与 PartyArchipelagoLevel 护栏对齐，南桥口 x=-36..-30 敞开）
            AddPhysBox("PhysWallW", new Vector3(-115.65f, 0.9f, 62f), new Vector3(0.7f, 1.8f, 68f), bodySlidePhysMat);
            AddPhysBox("PhysWallE", new Vector3(-24.35f, 0.9f, 62f), new Vector3(0.7f, 1.8f, 68f), bodySlidePhysMat);
            AddPhysBox("PhysWallN", new Vector3(-70f, 0.9f, 95.65f), new Vector3(92f, 1.8f, 0.7f), bodySlidePhysMat);
            AddPhysBox("PhysWallSL", new Vector3(-76.1f, 0.9f, 28.35f), new Vector3(79.8f, 1.8f, 0.7f), bodySlidePhysMat);
            AddPhysBox("PhysWallSR", new Vector3(-26.9f, 0.9f, 28.35f), new Vector3(5.8f, 1.8f, 0.7f), bodySlidePhysMat);
        }

        void BuildCircuitGeometryAndProps()
        {
            // 1. 生成闭合 120 点 GP 赛道样条（弯心半径全程 >=12m，彻底杜绝路肩折角穿插）
            Vector3[] ctrl =
            {
                new Vector3(-68f, 0f, 43f),
                new Vector3(-96f, 0f, 43f),
                new Vector3(-107f, 0f, 58f),
                new Vector3(-103f, 0f, 81f),
                new Vector3(-80f, 0f, 87f),
                new Vector3(-62f, 0f, 80f),
                new Vector3(-42f, 0f, 83f),
                new Vector3(-34f, 0f, 62f),
                new Vector3(-43f, 0f, 43f)
            };
            SampleClosedCatmullRom(ctrl, 120, circuitPoints, circuitCumDist, out circuitTotalLength);

            // 2. 沥青赛道带 + 两侧白线 + 连续白边路肩带 + 间隔红色弯道块（零自交/零 Z 冲突）
            DriveMesh("circuit-asphalt", BuildTrackRibbon(circuitPoints, -CircuitHalfWidth, CircuitHalfWidth, 0.032f, 0.1f), Vector3.zero, "track_asphalt", false);
            DriveMesh("circuit-line-in", BuildTrackRibbon(circuitPoints, -CircuitHalfWidth, -CircuitHalfWidth + 0.18f, 0.042f, 0.1f), Vector3.zero, "track_curb_white", false);
            DriveMesh("circuit-line-out", BuildTrackRibbon(circuitPoints, CircuitHalfWidth - 0.18f, CircuitHalfWidth, 0.042f, 0.1f), Vector3.zero, "track_curb_white", false);
            DriveMesh("circuit-curb-ribbon-in", BuildTrackRibbon(circuitPoints, -CircuitHalfWidth - 0.50f, -CircuitHalfWidth - 0.02f, 0.036f, 0.1f), Vector3.zero, "track_curb_white", false);
            DriveMesh("circuit-curb-ribbon-out", BuildTrackRibbon(circuitPoints, CircuitHalfWidth + 0.02f, CircuitHalfWidth + 0.50f, 0.036f, 0.1f), Vector3.zero, "track_curb_white", false);

            // 中心白色虚线 & 偶数段红色路肩色块（保留安全间隙防弯道交叉）
            for (int i = 0; i < circuitPoints.Count; i++)
            {
                int next = (i + 1) % circuitPoints.Count;
                Vector3 a = circuitPoints[i], b = circuitPoints[next];
                Vector3 tan = b - a;
                float segLen = tan.magnitude;
                if (segLen < 0.05f) continue;
                Vector3 dir = tan / segLen;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);

                if (i % 2 == 0)
                {
                    DriveMesh("circuit-dash-" + i, PartyMeshes.Box(new Vector3(0.18f, 0.015f, segLen * 0.65f)),
                        mid + Vector3.up * 0.044f, "track_curb_white", yaw, false);
                    DriveMesh("curb-in-" + i, PartyMeshes.Box(new Vector3(0.46f, 0.022f, segLen * 0.54f)),
                        mid - right * (CircuitHalfWidth + 0.26f) + Vector3.up * 0.036f, "track_curb_red", yaw, false);
                    DriveMesh("curb-out-" + i, PartyMeshes.Box(new Vector3(0.46f, 0.022f, segLen * 0.54f)),
                        mid + right * (CircuitHalfWidth + 0.26f) + Vector3.up * 0.036f, "track_curb_red", yaw, false);
                }
            }

            // 3. Start / Finish 黑白格子起跑线 & 跨全赛道高净空龙门 (位于 (-68, 0, 43))
            GameObject sf = DriveMesh("circuit-start-finish", PartyMeshes.Box(new Vector3(2.2f, 0.02f, CircuitHalfWidth * 2f)),
                new Vector3(-68f, 0.048f, 43f), "track_checkered", false);
            sf.GetComponent<Renderer>().material.mainTextureScale = new Vector2(1f, 5f);

            Transform pylonS = SpawnFit("prop_race_gantry", new Vector3(-68f, 0f, 36.25f), 180f, new Vector3(1.1f, 4.9f, 1.1f));
            Transform pylonN = SpawnFit("prop_race_gantry", new Vector3(-68f, 0f, 49.75f), 180f, new Vector3(1.1f, 4.9f, 1.1f));
            Shader stylizedShader = assets.GetMaterial("white")?.shader;
            foreach (Transform pylon in new[] { pylonS, pylonN })
            {
                if (pylon == null) continue;
                pylon.SetParent(driveRoot, true);
                if (stylizedShader != null)
                {
                    foreach (Renderer pr in pylon.GetComponentsInChildren<Renderer>(true))
                    {
                        Material src = pr.sharedMaterial;
                        if (src == null) continue;
                        var pm = new Material(stylizedShader)
                        {
                            mainTexture = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null,
                            color = new Color(0.76f, 0.78f, 0.82f, 1f)
                        };
                        if (pm.HasProperty("_Glossiness")) pm.SetFloat("_Glossiness", 0.06f);
                        pr.sharedMaterial = pm;
                    }
                }
            }
            DriveMesh("gantry-beam", PartyMeshes.Box(new Vector3(1.05f, 0.88f, 14.6f)), new Vector3(-68f, 5.05f, 43f), "dark");
            DriveMesh("gantry-trim-top", PartyMeshes.Box(new Vector3(1.16f, 0.14f, 14.8f)), new Vector3(-68f, 5.54f, 43f), "coral");
            DriveMesh("gantry-trim-bot", PartyMeshes.Box(new Vector3(1.16f, 0.14f, 14.8f)), new Vector3(-68f, 4.56f, 43f), "coral");
            GameObject gantryFasciaE = DriveMesh("gantry-fascia-e", PartyMeshes.Box(new Vector3(0.06f, 0.62f, 11.4f)), new Vector3(-67.44f, 5.05f, 43f), "track_checkered", false);
            gantryFasciaE.GetComponent<Renderer>().material.mainTextureScale = new Vector2(8f, 1f);
            GameObject gantryFasciaW = DriveMesh("gantry-fascia-w", PartyMeshes.Box(new Vector3(0.06f, 0.62f, 11.4f)), new Vector3(-68.56f, 5.05f, 43f), "track_checkered", false);
            gantryFasciaW.GetComponent<Renderer>().material.mainTextureScale = new Vector2(8f, 1f);
            DriveMesh("gantry-lightbar", PartyMeshes.Box(new Vector3(0.72f, 0.56f, 9.8f)), new Vector3(-67.15f, 4.18f, 43f), "dark");
            foreach (float lz in new[] { 39.4f, 41.2f, 43.0f, 44.8f, 46.6f })
                DriveMesh("gantry-pod-lamp", PartyMeshes.Box(new Vector3(0.82f, 0.40f, 0.88f)), new Vector3(-67.08f, 4.16f, lz), "coral", false);

            // 4. 修理区发车坪（顶面精确 +0.005m 与 PhysDeck 平齐，零吞胎）与高净空 5 车位停车棚
            DriveMesh("pit-apron", PartyMeshes.Box(new Vector3(27f, 0.04f, 8.2f)), new Vector3(-48f, -0.015f, 34.2f), "path", false);
            DriveMesh("pit-canopy-roof", PartyMeshes.Box(new Vector3(26.5f, 0.22f, 4.6f)), new Vector3(-48f, 4.45f, 32.2f), "dark");
            DriveMesh("pit-canopy-trim-f", PartyMeshes.Box(new Vector3(26.8f, 0.16f, 0.24f)), new Vector3(-48f, 4.56f, 34.48f), "coral");
            DriveMesh("pit-canopy-trim-b", PartyMeshes.Box(new Vector3(26.8f, 0.16f, 0.24f)), new Vector3(-48f, 4.56f, 29.92f), "coral");
            DriveMesh("pit-canopy-trim-l", PartyMeshes.Box(new Vector3(0.24f, 0.16f, 4.8f)), new Vector3(-61.3f, 4.56f, 32.2f), "coral");
            DriveMesh("pit-canopy-trim-r", PartyMeshes.Box(new Vector3(0.24f, 0.16f, 4.8f)), new Vector3(-34.7f, 4.56f, 32.2f), "coral");
            GameObject pitCheckered = DriveMesh("pit-canopy-stripe", PartyMeshes.Box(new Vector3(18f, 0.04f, 1.4f)), new Vector3(-48f, 4.58f, 32.2f), "track_checkered", false);
            pitCheckered.GetComponent<Renderer>().material.mainTextureScale = new Vector2(10f, 1f);
            foreach (float px in new[] { -60.5f, -48.0f, -35.5f })
                DriveMesh("pit-pillar", PartyMeshes.Box(new Vector3(0.28f, 4.45f, 0.28f)), new Vector3(px, 2.225f, 30.2f), ParkAssetList.Metal);

            // 5. 赛道 3 处青色发光氮气加速板
            int[] boostSegs = { 12, 48, 88 };
            nitroPadPositions.Clear();
            nitroPadVisuals.Clear();
            for (int i = 0; i < boostSegs.Length; i++)
            {
                int si = boostSegs[i] % circuitPoints.Count;
                Vector3 pos = circuitPoints[si];
                Vector3 dir = (circuitPoints[(si + 1) % circuitPoints.Count] - pos).normalized;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                GameObject pad = DriveMesh("circuit-boost-" + i, PartyMeshes.Box(new Vector3(3.6f, 0.025f, 2.2f)),
                    pos + Vector3.up * 0.048f, "track_boost_pad", yaw, false);
                nitroPadPositions.Add(pos);
                nitroPadVisuals.Add(pad.transform);
            }

            // 6. 沿岛周轮胎护栏视觉装饰 + 观赛看台 + 旗帜 + 6 座赛道夜间泛光灯塔
            for (int b = 0; b < 8; b++)
            {
                float bx = Mathf.Lerp(-110f, -32f, b / 7f);
                Transform barN = SpawnFit(b % 2 == 0 ? "prop_barrier_1" : "prop_barrier_2", new Vector3(bx, 0f, 94.2f), 0f, new Vector3(4.5f, 1.15f, 1.1f));
                if (barN != null) barN.SetParent(driveRoot, true);
                if (bx < -42f)
                {
                    Transform barS = SpawnFit(b % 2 == 0 ? "prop_barrier_2" : "prop_barrier_1", new Vector3(bx, 0f, 29.5f), 0f, new Vector3(4.5f, 1.15f, 1.1f));
                    if (barS != null) barS.SetParent(driveRoot, true);
                }
            }
            for (int b = 0; b < 5; b++)
            {
                float bz = Mathf.Lerp(36f, 88f, b / 4f);
                Transform barW = SpawnFit(b % 2 == 0 ? "prop_barrier_1" : "prop_barrier_2", new Vector3(-114.2f, 0f, bz), 90f, new Vector3(4.5f, 1.15f, 1.1f));
                if (barW != null) barW.SetParent(driveRoot, true);
                Transform barE = SpawnFit(b % 2 == 0 ? "prop_barrier_2" : "prop_barrier_1", new Vector3(-25.8f, 0f, bz), 90f, new Vector3(4.5f, 1.15f, 1.1f));
                if (barE != null) barE.SetParent(driveRoot, true);
            }

            // 内场大看台 (面向南侧大直道 (-68, 43)) 与北弯彩旗
            Transform driveGrandstand = SpawnFit("prop_stadium_rows", new Vector3(-68f, 0f, 57.5f), 180f, new Vector3(17f, 2.8f, 4.6f));
            if (driveGrandstand != null) driveGrandstand.SetParent(driveRoot, true);
            foreach (Vector3 fp in new[] { new Vector3(-76f, 0f, 57.5f), new Vector3(-60f, 0f, 57.5f), new Vector3(-102f, 0f, 88f), new Vector3(-36f, 0f, 88f) })
            {
                Transform fl = SpawnFit("prop_race_flag", fp, 0f, new Vector3(1.1f, 3.4f, 1.1f));
                if (fl != null) fl.SetParent(driveRoot, true);
            }

            float[,] driveTowers = { { -111f, 34f }, { -111f, 90f }, { -68f, 92f }, { -29f, 90f }, { -29f, 48f }, { -70f, 58f } };
            for (int i = 0; i < driveTowers.GetLength(0); i++)
            {
                float tx = driveTowers[i, 0], tz = driveTowers[i, 1];
                DriveMesh("drive-tower-mast-" + i, PartyMeshes.Box(new Vector3(0.45f, 7.6f, 0.45f)), new Vector3(tx, 3.8f, tz), ParkAssetList.Metal);
                DriveMesh("drive-tower-head-" + i, PartyMeshes.Box(new Vector3(1.9f, 0.72f, 0.9f)), new Vector3(tx, 7.85f, tz), "dark", Mathf.Atan2(-70f - tx, 62f - tz) * Mathf.Rad2Deg);
            }

            // 桥口欢迎拱门（位于西岛与 8 号岛桥北侧，高净空车辆/步行皆可通行）
            Transform driveArch = SpawnFit("opt_arch_blue", new Vector3(-33f, 0f, 29.2f), 0f, new Vector3(5.6f, 4.2f, 1.5f));
            if (driveArch != null) driveArch.SetParent(driveRoot, true);
        }

        void BuildDriveVehicleFleet()
        {
            driveVehicles.Clear();
            float[] bayXs = { -57.0f, -52.5f, -48.0f, -43.5f, -39.0f };
            for (int i = 0; i < PartyVehicleController.FleetSpecs.Length; i++)
            {
                VehicleSpec spec = PartyVehicleController.FleetSpecs[i];
                GameObject prefab = assets.GetModel(spec.ModelKey);
                if (prefab == null) continue;
                var parkPos = new Vector3(bayXs[i], 0.04f, 33.4f);
                PartyVehicleController ctrl = PartyVehicleController.Spawn(i, driveRoot, prefab, assets, bodySlidePhysMat, parkPos, -20f);
                if (ctrl != null)
                {
                    if (ctrl.CollisionRelay != null)
                        ctrl.CollisionRelay.OnVehicleCollision = HandleVehicleCollision;
                    driveVehicles.Add(ctrl);
                }
            }
        }

        void BuildAiPaceCars()
        {
            paceCars.Clear();
            string[] keys = { "veh_exotic1", "veh_muscle1" };
            float[] startDist = { 18f, circuitTotalLength * 0.48f };
            float[] offsets = { -1.9f, 1.9f };
            float[] speeds = { 13.5f, 15.2f };
            for (int i = 0; i < keys.Length; i++)
            {
                GameObject prefab = assets.GetModel(keys[i]);
                if (prefab == null) continue;
                GameObject go = Object.Instantiate(prefab, driveRoot, false);
                go.name = "AiPaceCar_" + i;
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;

                // 清理旧轮胎/触发器与杂项碰撞体、相机及 AudioListener（立即禁用脱离，防止同帧多 AudioListener 警告）
                foreach (AudioListener al in go.GetComponentsInChildren<AudioListener>(true)) { al.enabled = false; Object.Destroy(al); }
                foreach (Camera cam in go.GetComponentsInChildren<Camera>(true)) { cam.gameObject.SetActive(false); cam.transform.SetParent(null, false); Object.Destroy(cam.gameObject); }
                foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) { mb.enabled = false; Object.Destroy(mb); }
                foreach (Collider col in go.GetComponentsInChildren<Collider>(true)) { col.enabled = false; Object.Destroy(col); }
                foreach (AudioSource a in go.GetComponentsInChildren<AudioSource>(true)) { a.enabled = false; Object.Destroy(a); }
                foreach (Light lt in go.GetComponentsInChildren<Light>(true)) { lt.enabled = false; Object.Destroy(lt); }
                foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var em = ps.emission;
                    em.enabled = false;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.gameObject.SetActive(false);
                }

                Bounds paceBounds = PartyVehicleController.MeasureBounds(go.transform);
                float paceYOffset = paceBounds.size.sqrMagnitude > 0.001f ? -paceBounds.min.y + 0.04f : 0f;

                Vector3 chassisSize = new Vector3(
                    Mathf.Clamp(paceBounds.size.x * 0.86f, 1.45f, 3.0f),
                    Mathf.Clamp(paceBounds.size.y * 0.68f, 0.70f, 1.8f),
                    Mathf.Clamp(paceBounds.size.z * 0.90f, 3.2f, 5.2f));
                Vector3 chassisCenter = new Vector3(
                    paceBounds.center.x,
                    paceBounds.min.y + 0.25f + chassisSize.y * 0.5f,
                    paceBounds.center.z);
                var chassisBox = go.AddComponent<BoxCollider>();
                chassisBox.center = chassisCenter;
                chassisBox.size = chassisSize;
                chassisBox.sharedMaterial = bodySlidePhysMat;

                var rb = go.AddComponent<Rigidbody>();
                rb.mass = 1400f;
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

                var markerComp = go.AddComponent<PartyAiPaceCarMarker>();
                markerComp.PaceIndex = i;

                Transform hlGo = new GameObject("AiHeadlight").transform;
                hlGo.SetParent(go.transform, false);
                hlGo.localPosition = new Vector3(0f, 0.8f, 2.0f);
                Light hl = hlGo.gameObject.AddComponent<Light>();
                hl.type = LightType.Spot;
                hl.color = new Color(1f, 0.95f, 0.8f);
                hl.range = 18f;
                hl.spotAngle = 55f;
                hl.intensity = 2.0f;
                hl.shadows = LightShadows.None;
                hl.enabled = false;

                var pc = new AiPaceCar
                {
                    Index = i,
                    Root = go.transform,
                    Body = rb,
                    TrackDist = startDist[i],
                    BaseSpeed = speeds[i],
                    CurSpeed = speeds[i],
                    LaneOffset = offsets[i],
                    YOffset = paceYOffset,
                    ChassisCenterLocal = chassisCenter,
                    ChassisHalfExtents = chassisSize * 0.5f,
                    Headlight = hl
                };
                string[] wNames = { "FrontLeft", "FrontRight", "RearLeft", "RearRight" };
                Transform wmRoot = FindChildRecursive(go.transform, "WheelMeshs");
                for (int w = 0; w < 4; w++)
                    pc.Wheels[w] = wmRoot != null ? FindChildRecursive(wmRoot, wNames[w]) : null;
                SampleCircuitAt(pc.TrackDist, pc.LaneOffset, out Vector3 p, out Vector3 fwd);
                Vector3 initPos = p + Vector3.up * pc.YOffset;
                Quaternion initRot = Quaternion.LookRotation(fwd);
                pc.Root.SetPositionAndRotation(initPos, initRot);
                rb.position = initPos;
                rb.rotation = initRot;
                paceCars.Add(pc);
            }
        }

        public bool TryFindNearestBoardableVehicle(Vector3 myPos, out int vehicleIndex, out PartyVehicleController ctrl)
        {
            vehicleIndex = -1;
            ctrl = null;
            if (VehicleDriveActive || driveVehicles.Count == 0) return false;
            float best = 3.8f * 3.8f;
            for (int i = 0; i < driveVehicles.Count; i++)
            {
                PartyVehicleController v = driveVehicles[i];
                if (v == null || v.Transform == null || (v.OccupiedByPlayerId > 0 && v.OccupiedByPlayerId != client.PlayerId)) continue;
                Vector3 vp = v.Transform.position;
                if (Mathf.Abs(vp.y - myPos.y) > 2.2f) continue;
                float dSqr = (vp.x - myPos.x) * (vp.x - myPos.x) + (vp.z - myPos.z) * (vp.z - myPos.z);
                if (dSqr < best)
                {
                    best = dSqr;
                    vehicleIndex = i;
                    ctrl = v;
                }
            }
            return ctrl != null;
        }

        public bool EnterVehicle(int index, PartyHud hud = null)
        {
            if (index < 0 || index >= driveVehicles.Count) return false;
            PartyVehicleController v = driveVehicles[index];
            if (v == null || (v.OccupiedByPlayerId > 0 && v.OccupiedByPlayerId != client.PlayerId)) return false;

            ClearHomeSit();
            if (BalloonRideActive) BalloonRideActive = false;

            activeVehicle = v;
            drivingActorVehicleIndex = index;
            activeVehicle.OccupiedByPlayerId = client.PlayerId;
            activeVehicle.SetDrivenMode(true, true);
            vehicleFirstPerson = false;
            vehicleFirstPersonLookYaw = 0f;
            vehicleFirstPersonLookPitch = 0f;
            vehiclePoseRpcTimer = 0.25f;
            vehicleStreamTimer = 0.035f;
            vehicleLockstepSyncTimer = 0f;
            drivingCameraShake = 0f;
            currentDriveLap = 1;
            currentDriveSector = 0;
            currentLapTimer = 0f;
            PlayUi("start");
            BroadcastDrivingPose(true);
            if (client != null)
            {
                PartyVehicleSyncPacket initPkt = activeVehicle.BuildSyncPacket(client.PlayerId);
                client.SendVehicleState(initPkt);
            }
            bool touchMode = InputDevice is TouchInput || PlatformProfiles.Current.UseTouchControls;
            hud?.Toast(touchMode
                ? "已驾驶「" + activeVehicle.Spec.DisplayName + "」！左摇杆转向 · 油门/刹车倒车/氮气/漂移"
                : "已驾驶「" + activeVehicle.Spec.DisplayName + "」！W 油门 · S 刹车/倒车 · Shift 氮气 · V 切视角 · F 下车");
            return true;
        }

        public void ExitVehicle(PartyHud hud = null)
        {
            if (activeVehicle == null) return;
            Vector3 exitPos = activeVehicle.ExitDoorWorldPos;
            float yaw = activeVehicle.Transform != null ? activeVehicle.Transform.eulerAngles.y : 0f;
            activeVehicle.OccupiedByPlayerId = 0;
            activeVehicle.SetDrivenMode(false, false);
            activeVehicle = null;
            drivingActorVehicleIndex = -1;
            vehicleFirstPerson = false;
            pendingExitDriveSync = true;
            pendingExitSyncPos = exitPos;

            client?.SendPlayerPose(PartyPlayerPoseKind.None, 0, 0, 0, 0, 0, 0);
            if (actors.TryGetValue(client.PlayerId, out Actor mine))
            {
                if (mine.Model != null && mine.Model != mine.Root) mine.Model.gameObject.SetActive(true);
                mine.Facing = Quaternion.Euler(0f, yaw, 0f);
                mine.Root.position = exitPos;
                mine.LastShown = exitPos;
                mine.Position.Reset(exitPos);
            }
            if (Camera != null) Rig.BlendFrom(Camera.transform.position, Camera.transform.rotation, 0.45f);
            PlayUi("close");
            hud?.Toast("已下车");
        }

        public bool ToggleVehicleFirstPerson()
        {
            if (!VehicleDriveActive) return false;
            vehicleFirstPerson = !vehicleFirstPerson;
            vehicleFirstPersonLookYaw = 0f;
            vehicleFirstPersonLookPitch = 0f;
            PlayUi("click");
            return true;
        }

        public void TriggerVehicleHorn()
        {
            if (!VehicleDriveActive || activeVehicle == null || activeVehicle.Transform == null) return;
            Vector3 pos = activeVehicle.Transform.position;
            Play("car_hit", pos, 0.65f, activeVehicle.Index);
            SendWorldAction(PartyWorldActionKind.CarHorn, activeVehicle.Index, pos);
        }

        public void ResetActiveVehicle(PartyHud hud = null)
        {
            if (!VehicleDriveActive || activeVehicle == null || activeVehicle.Transform == null) return;
            FindClosestCircuitPoint(activeVehicle.Transform.position, out Vector3 nearPt, out Vector3 fwd);
            activeVehicle.ResetToTrack(nearPt, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg);
            PlayUi("spring");
            hud?.Toast("车辆已复位回赛道");
        }

        public void StageVehicleOnCircuitForShot(int vehicleIndex, Vector3 worldPos, float yawDeg)
        {
            if (vehicleIndex < 0 || vehicleIndex >= driveVehicles.Count) return;
            PartyVehicleController v = driveVehicles[vehicleIndex];
            if (v == null) return;
            v.ResetToTrack(worldPos, yawDeg);
        }

        public void StageActiveVehicleOnCircuitForShot(Vector3 worldPos, float yawDeg)
        {
            if (activeVehicle != null)
                activeVehicle.ResetToTrack(worldPos, yawDeg);
            for (int i = 0; i < paceCars.Count; i++)
            {
                AiPaceCar pc = paceCars[i];
                if (pc.Root == null) continue;
                pc.TrackDist = Mathf.Repeat(circuitTotalLength * (0.44f + i * 0.24f), circuitTotalLength);
                SampleCircuitAt(pc.TrackDist, pc.LaneOffset, out Vector3 pp, out Vector3 pfwd);
                Vector3 tp = pp + Vector3.up * pc.YOffset;
                Quaternion tr = Quaternion.LookRotation(pfwd);
                pc.Root.SetPositionAndRotation(tp, tr);
                if (pc.Body != null) { pc.Body.position = tp; pc.Body.rotation = tr; }
            }
            SnapDrivingCameraImmediate();
        }

        public void StageActiveVehicleOnCircuitFractionForShot(float trackFraction, float laneOffset = 0f, bool clearPaceCars = true)
        {
            if (activeVehicle == null || circuitTotalLength <= 1f) return;
            float dist = Mathf.Repeat(trackFraction, 1f) * circuitTotalLength;
            SampleCircuitAt(dist, laneOffset, out Vector3 pt, out Vector3 fwd);
            activeVehicle.ResetToTrack(pt + Vector3.up * 0.08f, Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg);
            if (clearPaceCars)
            {
                for (int i = 0; i < paceCars.Count; i++)
                {
                    AiPaceCar pc = paceCars[i];
                    if (pc.Root == null) continue;
                    pc.TrackDist = Mathf.Repeat(dist + circuitTotalLength * (0.38f + i * 0.28f), circuitTotalLength);
                    SampleCircuitAt(pc.TrackDist, pc.LaneOffset, out Vector3 pp, out Vector3 pfwd);
                    Vector3 tp = pp + Vector3.up * pc.YOffset;
                    Quaternion tr = Quaternion.LookRotation(pfwd);
                    pc.Root.SetPositionAndRotation(tp, tr);
                    if (pc.Body != null) { pc.Body.position = tp; pc.Body.rotation = tr; }
                }
            }
            SnapDrivingCameraImmediate();
        }

        void SnapDrivingCameraImmediate()
        {
            if (Camera == null || activeVehicle == null || activeVehicle.Transform == null) return;
            Transform car = activeVehicle.Transform;
            if (vehicleFirstPerson)
            {
                Vector3 camPos = activeVehicle.FirstPersonCamWorldPos;
                Quaternion camRot = car.rotation * Quaternion.Euler(vehicleFirstPersonLookPitch, vehicleFirstPersonLookYaw, 0f);
                Camera.nearClipPlane = 0.08f;
                Camera.fieldOfView = 68f;
                Camera.transform.SetPositionAndRotation(camPos, camRot);
                return;
            }
            Camera.nearClipPlane = 0.25f;
            Vector3 desiredPos = car.position - car.forward * 7.2f + Vector3.up * 2.75f;
            if (desiredPos.y < 1.1f) desiredPos.y = 1.1f;
            Vector3 lookTarget = car.position + car.forward * 6.5f + Vector3.up * 1.1f;
            Camera.fieldOfView = 54f;
            Camera.transform.SetPositionAndRotation(desiredPos, Quaternion.LookRotation(lookTarget - desiredPos));
        }

        public bool TryConsumeDriveSyncInput(out PartyInput input)
        {
            if (pendingExitDriveSync)
            {
                pendingExitDriveSync = false;
                PartyArchipelagoLevel.EncodeDriveSyncXZ(pendingExitSyncPos.x, pendingExitSyncPos.z, out sbyte bx, out sbyte bz);
                input = new PartyInput { X = bx, Z = bz, Buttons = PartyInput.DriveSync };
                return true;
            }
            if (VehicleDriveActive && activeVehicle != null && activeVehicle.Transform != null && vehicleLockstepSyncTimer <= 0f)
            {
                vehicleLockstepSyncTimer = 0.25f;
                Vector3 p = activeVehicle.Transform.position;
                PartyArchipelagoLevel.EncodeDriveSyncXZ(p.x, p.z, out sbyte bx, out sbyte bz);
                input = new PartyInput { X = bx, Z = bz, Buttons = PartyInput.DriveSync };
                return true;
            }
            input = default(PartyInput);
            return false;
        }

        void UpdateDrivingIsland(float deltaTime, PartyHud hud = null)
        {
            float nightGlow = Weather != null ? Weather.TimeLook.LampGlow : 0f;

            // 1. 赛道氮气箭头脉冲动画
            for (int i = 0; i < nitroPadVisuals.Count; i++)
            {
                if (nitroPadVisuals[i] == null) continue;
                float s = 1f + Mathf.Sin(Time.time * 5f + i * 1.1f) * 0.05f;
                nitroPadVisuals[i].localScale = new Vector3(s, 1f, 1f);
            }

            // 2. 更新 2 辆 AI 领航车循迹奔驰（带前方玩家车辆防追尾礼让与撞击颠簸减速）
            for (int i = 0; i < paceCars.Count; i++)
            {
                AiPaceCar pc = paceCars[i];
                if (pc.Root == null) continue;
                if (pc.StumbleTimer > 0f) pc.StumbleTimer = Mathf.Max(0f, pc.StumbleTimer - deltaTime);
                pc.JoltOffset = Vector3.Lerp(pc.JoltOffset, Vector3.zero, 1f - Mathf.Exp(-10f * deltaTime));

                bool blockedAhead = false;
                Vector3 pcPos = pc.Root.position;
                Vector3 pcFwd = pc.Root.forward;
                Vector3 pcRight = pc.Root.right;
                for (int vIdx = 0; vIdx < driveVehicles.Count; vIdx++)
                {
                    PartyVehicleController veh = driveVehicles[vIdx];
                    if (veh == null || veh.Transform == null) continue;
                    Vector3 toVeh = veh.Transform.position - pcPos;
                    toVeh.y = 0f;
                    float fwdDot = Vector3.Dot(toVeh, pcFwd);
                    if (fwdDot > 0.5f && fwdDot < 7.5f && Mathf.Abs(Vector3.Dot(toVeh, pcRight)) < 2.25f)
                    {
                        blockedAhead = true;
                        break;
                    }
                }
                float targetSpeed = blockedAhead ? 1.4f : (pc.StumbleTimer > 0f ? pc.BaseSpeed * 0.35f : pc.BaseSpeed);
                float accel = targetSpeed < pc.CurSpeed ? 18f : 10f;
                pc.CurSpeed = Mathf.MoveTowards(pc.CurSpeed, targetSpeed, accel * deltaTime);

                pc.TrackDist = Mathf.Repeat(pc.TrackDist + pc.CurSpeed * deltaTime, circuitTotalLength);
                SampleCircuitAt(pc.TrackDist, pc.LaneOffset, out Vector3 p, out Vector3 fwd);
                SampleCircuitAt(pc.TrackDist + 4.5f, pc.LaneOffset, out _, out Vector3 aheadFwd);
                float cornerAngle = Vector3.SignedAngle(fwd, aheadFwd, Vector3.up);
                Vector3 nextPos = Vector3.Lerp(pc.Root.position, p + Vector3.up * pc.YOffset + pc.JoltOffset, 1f - Mathf.Exp(-14f * deltaTime));
                Quaternion nextRot = Quaternion.Slerp(pc.Root.rotation, Quaternion.LookRotation(fwd), 1f - Mathf.Exp(-10f * deltaTime));
                if (pc.Body != null)
                {
                    pc.Body.MovePosition(nextPos);
                    pc.Body.MoveRotation(nextRot);
                }
                pc.Root.SetPositionAndRotation(nextPos, nextRot);

                pc.WheelSpin += (pc.CurSpeed / 0.37f) * deltaTime * Mathf.Rad2Deg;
                for (int w = 0; w < 4; w++)
                {
                    if (pc.Wheels[w] == null) continue;
                    float paceSteer = w < 2 ? Mathf.Clamp(cornerAngle * 1.4f, -26f, 26f) : 0f;
                    pc.Wheels[w].localRotation = Quaternion.Euler(pc.WheelSpin, paceSteer, 0f);
                }
                if (pc.Headlight != null)
                {
                    bool on = nightGlow > 0.25f;
                    if (pc.Headlight.enabled != on) pc.Headlight.enabled = on;
                }
            }

            // 3. 远端玩家车辆占领与 28Hz 死算运动同步
            SyncRemoteDrivers();
            for (int i = 0; i < driveVehicles.Count; i++)
            {
                PartyVehicleController v = driveVehicles[i];
                if (v != null && v != activeVehicle) v.TickRemoteOrParkedVisuals(deltaTime, nightGlow);
            }

            // 3b. 行人防穿模：步行在极速赛车岛时若进入移动车辆底盘包围盒，被自然推开并轻跳
            UpdatePedestrianVehiclePushout(deltaTime, hud);

            // 4. 本地真物理 EVP5 驾驶控制、氮气充能垫、单圈计时与 28Hz 状态流同步
            if (!VehicleDriveActive || activeVehicle == null) return;
            if (vehicleLockstepSyncTimer > 0f) vehicleLockstepSyncTimer -= deltaTime;

            ReadDrivingControls(out float throttle, out float brake, out float steer, out float handbrake, out bool wantNitro);
            bool wasNitro = activeVehicle.NitroActive;
            activeVehicle.ApplyLocalControls(throttle, brake, steer, handbrake, wantNitro, deltaTime, nightGlow);
            if (!wasNitro && activeVehicle.NitroActive && activeVehicle.Transform != null)
                Play("race_boost", activeVehicle.Transform.position, 0.85f, activeVehicle.Index);

            // 检查是否压过 3 处赛道氮气充能垫
            Vector3 carPos = activeVehicle.Transform.position;
            for (int i = 0; i < nitroPadPositions.Count; i++)
            {
                Vector3 np = nitroPadPositions[i];
                if ((carPos.x - np.x) * (carPos.x - np.x) + (carPos.z - np.z) * (carPos.z - np.z) <= 3.1f * 3.1f)
                {
                    if (activeVehicle.Nitro < 0.92f)
                    {
                        activeVehicle.Nitro = 1f;
                        Play("race_boost", carPos, 0.85f, i);
                        fx?.Spring(carPos + Vector3.up * 0.4f);
                    }
                    break;
                }
            }

            // 单圈 4 扇区进度与圈速结算
            currentLapTimer += deltaTime;
            int sec = DetermineCircuitSector(carPos);
            if (sec == 1 && currentDriveSector == 0) currentDriveSector = 1;
            else if (sec == 2 && currentDriveSector == 1) currentDriveSector = 2;
            else if (sec == 3 && currentDriveSector == 2) currentDriveSector = 3;
            else if (sec == 0 && currentDriveSector == 3 && carPos.x <= -67.5f && carPos.z < 55f)
            {
                currentDriveSector = 0;
                float finishedSec = currentLapTimer;
                currentLapTimer = 0f;
                bool best = PartySettings.BestLapSeconds <= 0f || finishedSec < PartySettings.BestLapSeconds;
                if (best)
                {
                    PartySettings.BestLapSeconds = finishedSec;
                    PartySettings.Save();
                }
                int reward = best ? 15 : 10;
                PartySettings.AddWalletCoins(reward);
                fx?.Confetti(carPos + Vector3.up * 2.2f);
                PlayUi("race_cheer");
                hud?.SpawnCoinRewardEffect(carPos + Vector3.up * 1.4f, reward);
                hud?.Toast("完成第 " + currentDriveLap + " 圈！圈速 " + finishedSec.ToString("00.00") + "s · +" + reward + " 金币" + (best ? " (赛道新纪录!)" : ""));
                currentDriveLap++;
            }

            // 28.5 Hz 高频全 3D 状态与速度/角速度流，供远端死算预测平滑插值
            vehicleStreamTimer -= deltaTime;
            if (vehicleStreamTimer <= 0f)
            {
                vehicleStreamTimer = 0.035f;
                if (client != null)
                {
                    PartyVehicleSyncPacket syncPkt = activeVehicle.BuildSyncPacket(client.PlayerId);
                    client.SendVehicleState(syncPkt);
                }
            }

            // 4 Hz 轻量 Driving 姿态心跳，保证中途加入的局域网客户端立即可知占领状态
            vehiclePoseRpcTimer -= deltaTime;
            if (vehiclePoseRpcTimer <= 0f)
            {
                vehiclePoseRpcTimer = 0.25f;
                BroadcastDrivingPose(false);
            }
        }

        void ReadDrivingControls(out float throttle, out float brake, out float steer, out float handbrake, out bool wantNitro)
        {
            if (VehicleScriptedOverride)
            {
                throttle = VehicleScriptedThrottle;
                brake = VehicleScriptedBrake;
                steer = VehicleScriptedSteer;
                handbrake = VehicleScriptedHandbrake;
                wantNitro = VehicleScriptedNitro;
                return;
            }
            throttle = 0f;
            brake = 0f;
            steer = 0f;
            handbrake = 0f;
            wantNitro = false;
            if (CameraInputBlocked) return;

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) throttle += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) brake += 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steer += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steer -= 1f;
            if (Input.GetKey(KeyCode.Space)) handbrake = 1f;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) wantNitro = true;
#endif
            if (InputDevice is TouchInput ti)
            {
                if (Mathf.Abs(ti.Move.x) > 0.08f) steer = Mathf.Clamp(steer + ti.Move.x, -1f, 1f);
                if (ti.Model.IsHeld(TouchButtonId.Jump)) throttle = 1f;
                if (ti.Model.IsHeld(TouchButtonId.Dash)) brake = 1f;
                if (ti.Model.IsHeld(TouchButtonId.Grab)) wantNitro = true;
                if (ti.Model.IsHeld(TouchButtonId.Emote)) handbrake = 1f;
            }
        }

        static int DetermineCircuitSector(Vector3 p)
        {
            if (p.x < -88f) return 1; // West turn
            if (p.z > 70f) return 2;  // North top
            if (p.x > -52f && p.z >= 50f) return 3; // East bend
            return 0;                 // Main start straight
        }

        void BroadcastDrivingPose(bool immediate)
        {
            if (!VehicleDriveActive || activeVehicle == null || activeVehicle.Transform == null) return;
            Vector3 p = activeVehicle.Transform.position;
            float yaw = activeVehicle.Transform.eulerAngles.y;
            int spdEnc = Mathf.Clamp(Mathf.RoundToInt(activeVehicle.SignedSpeedMs * 20f) + 2000, 0, 4000);
            int strEnc = Mathf.Clamp(Mathf.RoundToInt(activeVehicle.SteerDeg) + 180, 0, 360);
            int packedMotion = spdEnc * 1000 + strEnc;
            client?.SendPlayerPose(
                PartyPlayerPoseKind.Driving,
                Mathf.RoundToInt(p.x * 1000f),
                Mathf.RoundToInt(p.y * 1000f),
                Mathf.RoundToInt(p.z * 1000f),
                Mathf.RoundToInt(yaw * 10f),
                packedMotion,
                activeVehicle.Index);
        }

        void HandleRemoteVehicleState(PartyVehicleSyncPacket pkt)
        {
            if (disposed || client == null || pkt.PlayerId == client.PlayerId) return;
            if (pkt.VehicleIndex < 0 || pkt.VehicleIndex >= driveVehicles.Count) return;
            PartyVehicleController v = driveVehicles[pkt.VehicleIndex];
            if (v == null || v == activeVehicle) return;

            for (int i = 0; i < driveVehicles.Count; i++)
            {
                PartyVehicleController other = driveVehicles[i];
                if (other != null && other != v && other != activeVehicle && other.OccupiedByPlayerId == pkt.PlayerId)
                    other.ReleaseRemoteDriver();
            }
            v.ApplyRemoteSync(in pkt);
        }

        void HandleRemoteVehicleImpact(PartyVehicleImpactPacket pkt)
        {
            if (disposed || client == null || pkt.FromPlayerId == client.PlayerId) return;
            Vector3 point = new Vector3(pkt.PointXmm * 0.001f, pkt.PointYmm * 0.001f, pkt.PointZmm * 0.001f);
            Vector3 impulse = new Vector3(pkt.ImpulseXcm * 0.01f, pkt.ImpulseYcm * 0.01f, pkt.ImpulseZcm * 0.01f);
            float mag = impulse.magnitude;
            fx?.Hit(point);
            PlayVehicleImpactSound(point, Mathf.Max(4f, mag));
            if (activeVehicle != null && activeVehicle.Index == pkt.TargetVehicleIndex)
            {
                activeVehicle.ApplyExternalImpact(impulse, point);
                float shake = Mathf.Clamp(mag * 0.025f, 0.12f, 0.38f);
                Rig.AddShake(shake);
                AddDrivingCameraShake(shake);
            }
        }

        void HandleVehicleCollision(PartyVehicleController sourceVeh, Collision col)
        {
            if (disposed || sourceVeh == null || sourceVeh != activeVehicle || col == null || col.contactCount == 0) return;
            GameObject hitGo = col.gameObject;
            if (hitGo == null || hitGo.name == "PhysDeck") return;

            ContactPoint cp = col.GetContact(0);
            Vector3 contactPt = cp.point;
            float relSpeed = col.relativeVelocity.magnitude;

            int targetId = hitGo.GetInstanceID();
            float now = Time.time;
            if (vehicleCollisionCooldowns.TryGetValue(targetId, out float readyAt) && now < readyAt) return;

            // 1. 撞到另一辆玩家赛车（远端联机车辆 或 空置停放车辆）
            PartyVehicleCollisionRelay otherRelay = hitGo.GetComponentInParent<PartyVehicleCollisionRelay>();
            if (otherRelay != null && otherRelay.Vehicle != null && otherRelay.Vehicle != activeVehicle)
            {
                PartyVehicleController otherVeh = otherRelay.Vehicle;
                Vector3 pushDir = otherVeh.Transform.position - activeVehicle.Transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = activeVehicle.Transform.forward;
                else pushDir.Normalize();

                Vector3 myVel = activeVehicle.Rigidbody != null ? activeVehicle.Rigidbody.velocity : Vector3.zero;
                float closingSpeed = Vector3.Dot(myVel - otherVeh.Velocity, pushDir);
                float impactSpeed = Mathf.Max(relSpeed, closingSpeed);
                if (impactSpeed < 2.2f) return;

                vehicleCollisionCooldowns[targetId] = now + 0.18f;
                fx?.Hit(contactPt);
                PlayVehicleImpactSound(contactPt, impactSpeed);
                float shake = Mathf.Clamp(impactSpeed * 0.022f, 0.10f, 0.38f);
                Rig.AddShake(shake);
                AddDrivingCameraShake(shake);

                if (otherVeh.OccupiedByPlayerId > 0)
                {
                    // 撞击远端联机车辆：本地施加物理反弹避免贴壁滑行，并广播双向冲击包推飞对方
                    if (activeVehicle.Rigidbody != null && !activeVehicle.Rigidbody.isKinematic)
                    {
                        Vector3 rebound = -pushDir * Mathf.Clamp(impactSpeed * 0.42f, 1.8f, 6.5f) + Vector3.up * 0.6f;
                        activeVehicle.Rigidbody.AddForceAtPosition(rebound, contactPt, ForceMode.VelocityChange);
                    }
                    Vector3 sendImp = pushDir * Mathf.Clamp(impactSpeed * 0.85f, 3.0f, 14.0f) + myVel * 0.25f;
                    sendImp = Vector3.ClampMagnitude(sendImp, 14.0f);
                    sendImp.y = Mathf.Clamp(impactSpeed * 0.14f, 0.65f, 1.2f);
                    if (client != null)
                    {
                        var pkt = new PartyVehicleImpactPacket
                        {
                            FromPlayerId = client.PlayerId,
                            TargetVehicleIndex = otherVeh.Index,
                            ImpulseXcm = (short)Mathf.Clamp(Mathf.RoundToInt(sendImp.x * 100f), short.MinValue, short.MaxValue),
                            ImpulseYcm = (short)Mathf.Clamp(Mathf.RoundToInt(sendImp.y * 100f), short.MinValue, short.MaxValue),
                            ImpulseZcm = (short)Mathf.Clamp(Mathf.RoundToInt(sendImp.z * 100f), short.MinValue, short.MaxValue),
                            PointXmm = Mathf.RoundToInt(contactPt.x * 1000f),
                            PointYmm = Mathf.RoundToInt(contactPt.y * 1000f),
                            PointZmm = Mathf.RoundToInt(contactPt.z * 1000f)
                        };
                        client.SendVehicleImpact(pkt);
                    }
                }
                else
                {
                    // 撞击空置停放车：施加额外穿透推力让真实非运动学滑移更干脆带感
                    Vector3 nudge = pushDir * Mathf.Clamp(impactSpeed * 0.38f, 1.8f, 6.5f) + Vector3.up * 0.45f;
                    otherVeh.ApplyExternalImpact(nudge, contactPt);
                }
                return;
            }

            // 2. 撞到 AI 领航车：火星 + 撞击音效 + AI 顿挫抖动 + 本地反弹
            PartyAiPaceCarMarker paceMarker = hitGo.GetComponentInParent<PartyAiPaceCarMarker>();
            if (paceMarker != null)
            {
                if (relSpeed < 2.2f) return;
                vehicleCollisionCooldowns[targetId] = now + 0.18f;
                fx?.Hit(contactPt);
                PlayVehicleImpactSound(contactPt, relSpeed);
                float shake = Mathf.Clamp(relSpeed * 0.022f, 0.10f, 0.36f);
                Rig.AddShake(shake);
                AddDrivingCameraShake(shake);

                if (paceMarker.PaceIndex >= 0 && paceMarker.PaceIndex < paceCars.Count)
                {
                    AiPaceCar pc = paceCars[paceMarker.PaceIndex];
                    pc.StumbleTimer = 1.15f;
                    pc.CurSpeed = Mathf.Max(2.0f, pc.CurSpeed * 0.35f);
                    Vector3 joltDir = pc.Root.position - activeVehicle.Transform.position;
                    joltDir.y = 0f;
                    if (joltDir.sqrMagnitude > 0.01f)
                        pc.JoltOffset = joltDir.normalized * Mathf.Clamp(relSpeed * 0.045f, 0.18f, 0.55f);
                }
                if (activeVehicle.Rigidbody != null && !activeVehicle.Rigidbody.isKinematic)
                {
                    Vector3 backDir = activeVehicle.Transform.position - hitGo.transform.position;
                    backDir.y = 0f;
                    if (backDir.sqrMagnitude < 0.01f) backDir = -activeVehicle.Transform.forward;
                    else backDir.Normalize();
                    activeVehicle.Rigidbody.AddForceAtPosition(backDir * Mathf.Clamp(relSpeed * 0.38f, 1.6f, 5.8f) + Vector3.up * 0.5f, contactPt, ForceMode.VelocityChange);
                }
                return;
            }

            // 3. 撞到赛道护栏 / 围墙
            if (Mathf.Abs(cp.normal.y) < 0.65f && relSpeed >= 4.5f)
            {
                vehicleCollisionCooldowns[targetId] = now + 0.18f;
                fx?.Hit(contactPt);
                PlayVehicleImpactSound(contactPt, relSpeed * 0.85f);
                float shake = Mathf.Clamp(relSpeed * 0.018f, 0.08f, 0.28f);
                Rig.AddShake(shake);
                AddDrivingCameraShake(shake);
            }
        }

        void PlayVehicleImpactSound(Vector3 pos, float impactSpeed)
        {
            float vol = Mathf.Clamp(impactSpeed / 14f, 0.35f, 0.95f);
            AudioClip clip = assets.GetSound("evp_impact", 0) ?? assets.GetSound("hit", 0);
            if (clip != null) Play("evp_impact", pos, vol, Mathf.RoundToInt(impactSpeed));
            else Play("hit", pos, vol, Mathf.RoundToInt(impactSpeed));
        }

        void AddDrivingCameraShake(float amount)
        {
            if (PartySettings.Shake)
                drivingCameraShake = Mathf.Min(1f, drivingCameraShake + amount);
        }

        void UpdatePedestrianVehiclePushout(float deltaTime, PartyHud hud)
        {
            if (pedestrianHitCooldown > 0f) pedestrianHitCooldown = Mathf.Max(0f, pedestrianHitCooldown - deltaTime);
            if (VehicleDriveActive || client == null || sim == null || pedestrianHitCooldown > 0f) return;

            FixBody myBody = sim.Physics.GetBody(client.PlayerId);
            if (myBody == null) return;
            Vector3 myPos = new Vector3(myBody.Position.X.ToFloat(), myBody.Position.Y.ToFloat(), myBody.Position.Z.ToFloat());
            if (myPos.x < DriveIslandMinX - 1f || myPos.x > DriveIslandMaxX + 1f || myPos.z < DriveIslandMinZ - 1f || myPos.z > DriveIslandMaxZ + 1f || myPos.y < -1f || myPos.y > 4f)
                return;

            for (int i = 0; i < driveVehicles.Count; i++)
            {
                PartyVehicleController v = driveVehicles[i];
                if (v == null || v.Transform == null) continue;
                float spd = v.Velocity.magnitude;
                if (spd < 2.5f) continue;
                if (TryPushPedestrianFromCarObb(myBody, myPos, v.Transform, v.ChassisCenterLocal, v.ChassisHalfExtents, spd, hud))
                    return;
            }
            for (int i = 0; i < paceCars.Count; i++)
            {
                AiPaceCar pc = paceCars[i];
                if (pc.Root == null || pc.CurSpeed < 2.5f) continue;
                if (TryPushPedestrianFromCarObb(myBody, myPos, pc.Root, pc.ChassisCenterLocal, pc.ChassisHalfExtents, pc.CurSpeed, hud))
                    return;
            }
        }

        bool TryPushPedestrianFromCarObb(FixBody myBody, Vector3 myPos, Transform carTr, Vector3 centerLocal, Vector3 halfExtents, float carSpeed, PartyHud hud)
        {
            Vector3 local = carTr.InverseTransformPoint(myPos) - centerLocal;
            float hx = halfExtents.x + 0.55f;
            float hz = halfExtents.z + 0.55f;
            if (Mathf.Abs(local.x) > hx || Mathf.Abs(local.z) > hz || local.y < -1.2f || local.y > halfExtents.y + 1.2f)
                return false;

            float sideSign = local.x >= 0f ? 1f : -1f;
            Vector3 pushOutWorld = carTr.TransformPoint(centerLocal + new Vector3(sideSign * (hx + 0.35f), 0f, local.z));
            pushOutWorld.x = Mathf.Clamp(pushOutWorld.x, DriveIslandMinX + 1.5f, DriveIslandMaxX - 1.5f);
            pushOutWorld.z = Mathf.Clamp(pushOutWorld.z, DriveIslandMinZ + 1.5f, DriveIslandMaxZ - 1.5f);

            // 通过帧同步 DriveSync 输入同步被车辆推开后的安全落位，严禁直接改本地 FixBody 破坏锁帧哈希一致性
            pendingExitSyncPos = pushOutWorld;
            pendingExitDriveSync = true;

            pedestrianHitCooldown = 0.65f;
            fx?.Hit(myPos + Vector3.up * 0.7f);
            Play("car_hit", myPos, 0.8f, client.PlayerId);
            Rig.AddShake(0.18f);
            hud?.Toast("小心赛道来车！");
            return true;
        }

        void SyncRemoteDrivers()
        {
            if (client == null) return;
            for (int i = 0; i < driveVehicles.Count; i++)
            {
                PartyVehicleController v = driveVehicles[i];
                if (v == null || v == activeVehicle) continue;

                int poseHolder = 0;
                PartyPlayerPose matchedPose = default;
                foreach (KeyValuePair<int, PartyPlayerPose> kv in client.Poses)
                {
                    if (kv.Key == client.PlayerId) continue;
                    if (kv.Value.Kind == PartyPlayerPoseKind.Driving && kv.Value.SeatUid == v.Index)
                    {
                        poseHolder = kv.Key;
                        matchedPose = kv.Value;
                        break;
                    }
                }

                if (poseHolder > 0)
                {
                    v.OccupiedByPlayerId = poseHolder;
                    // 若 28Hz 实时流未到（如刚加入房间），使用姿态快照兜底定位
                    if (!v.HasRemotePacket || v.RemotePacketAge > 0.35f)
                    {
                        float speed = ((matchedPose.FloorYmm / 1000) - 2000) * 0.05f;
                        float steer = (matchedPose.FloorYmm % 1000) - 180f;
                        v.ApplyRemoteTarget(
                            new Vector3(matchedPose.Xmm * 0.001f, matchedPose.Ymm * 0.001f, matchedPose.Zmm * 0.001f),
                            matchedPose.YawDeg10 * 0.1f,
                            speed,
                            steer);
                    }
                }
                else if (v.OccupiedByPlayerId > 0)
                {
                    bool playerGone = (client.Names.Count > 0 && !client.Names.ContainsKey(v.OccupiedByPlayerId))
                        && (sim == null || sim.GetPlayer(v.OccupiedByPlayerId) == null);
                    bool streamTimedOut = !v.HasRemotePacket || v.RemotePacketAge > 0.6f;
                    if (playerGone || streamTimedOut)
                        v.ReleaseRemoteDriver();
                }
            }
        }

        public bool IsPlayerDriving(int playerId, out PartyVehicleController vehicle)
        {
            if (client != null && playerId == client.PlayerId && VehicleDriveActive && activeVehicle != null)
            {
                vehicle = activeVehicle;
                return true;
            }
            for (int i = 0; i < driveVehicles.Count; i++)
            {
                PartyVehicleController v = driveVehicles[i];
                if (v != null && v.OccupiedByPlayerId == playerId)
                {
                    vehicle = v;
                    return true;
                }
            }
            if (client != null && client.Poses.TryGetValue(playerId, out PartyPlayerPose pose) &&
                pose.Kind == PartyPlayerPoseKind.Driving &&
                pose.SeatUid >= 0 && pose.SeatUid < driveVehicles.Count &&
                driveVehicles[pose.SeatUid] != null)
            {
                vehicle = driveVehicles[pose.SeatUid];
                return true;
            }
            vehicle = null;
            return false;
        }

        bool TryGetDriverVehicleTransform(int playerId, out PartyVehicleController ctrl) => IsPlayerDriving(playerId, out ctrl);

        public bool GetDrivingAvatarPose(int playerId, out Vector3 worldPos, out Quaternion worldRot)
        {
            if (IsPlayerDriving(playerId, out PartyVehicleController ctrl) && ctrl.Transform != null)
            {
                worldPos = ctrl.DriverSeatWorldPos;
                worldRot = ctrl.Transform.rotation;
                return true;
            }
            worldPos = Vector3.zero;
            worldRot = Quaternion.identity;
            return false;
        }

        void UpdateDrivingCamera(float deltaTime)
        {
            if (Camera == null || activeVehicle == null || activeVehicle.Transform == null) return;
            Transform car = activeVehicle.Transform;
            marker.gameObject.SetActive(false);

            if (vehicleFirstPerson)
            {
                float lookDx = 0f, lookDy = 0f;
                if (!CameraInputBlocked)
                {
                    if (InputDevice != null)
                    {
                        lookDx = InputDevice.LookDelta.x * 2.2f;
                        lookDy = InputDevice.LookDelta.y * 1.6f;
                    }
#if ENABLE_LEGACY_INPUT_MANAGER
                    else if (Input.GetMouseButton(1))
                    {
                        lookDx = Input.GetAxis("Mouse X") * 3.0f * PartySettings.CameraSensitivity;
                        lookDy = Input.GetAxis("Mouse Y") * 2.2f * PartySettings.CameraSensitivity * (PartySettings.InvertY ? 1f : -1f);
                    }
#endif
                }
                vehicleFirstPersonLookYaw = Mathf.Clamp(vehicleFirstPersonLookYaw + lookDx, -75f, 75f);
                vehicleFirstPersonLookPitch = Mathf.Clamp(vehicleFirstPersonLookPitch - lookDy, -18f, 25f);
                Vector3 camPos = activeVehicle.FirstPersonCamWorldPos;
                Quaternion camRot = car.rotation * Quaternion.Euler(vehicleFirstPersonLookPitch, vehicleFirstPersonLookYaw, 0f);
                Camera.nearClipPlane = 0.08f;
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 68f + (activeVehicle.NitroActive ? 9f : 0f), 1f - Mathf.Exp(-10f * deltaTime));
                Camera.transform.SetPositionAndRotation(camPos, camRot);
                return;
            }

            Camera.nearClipPlane = 0.25f;
            float speedRatio = Mathf.Clamp01(activeVehicle.SpeedKmh / 95f);
            float dist = Mathf.Lerp(7.2f, 8.8f, speedRatio);
            float height = Mathf.Lerp(2.75f, 3.15f, speedRatio);
            Vector3 desiredPos = car.position - car.forward * dist + Vector3.up * height;
            if (desiredPos.y < 1.1f) desiredPos.y = 1.1f;
            Vector3 lookTarget = car.position + car.forward * 6.5f + Vector3.up * 1.1f;
            Quaternion desiredRot = Quaternion.LookRotation(lookTarget - desiredPos);

            float kPos = 1f - Mathf.Exp(-10f * deltaTime);
            float kRot = 1f - Mathf.Exp(-11f * deltaTime);
            float targetFov = Mathf.Lerp(54f, 66f, speedRatio) + (activeVehicle.NitroActive ? 10f : 0f);
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, targetFov, 1f - Mathf.Exp(-7f * deltaTime));
            Vector3 nextCamPos = Vector3.Lerp(Camera.transform.position, desiredPos, kPos);
            Quaternion nextCamRot = Quaternion.Slerp(Camera.transform.rotation, desiredRot, kRot);
            if (drivingCameraShake > 0.001f)
            {
                float t = Time.unscaledTime * 52f;
                nextCamPos += nextCamRot * new Vector3(Mathf.Sin(t) * drivingCameraShake, Mathf.Sin(t * 1.37f + 1f) * drivingCameraShake, 0f) * 0.24f;
                drivingCameraShake = Mathf.MoveTowards(drivingCameraShake, 0f, deltaTime * 3.0f);
            }
            Camera.transform.position = nextCamPos;
            Camera.transform.rotation = nextCamRot;
        }

        GameObject DriveMesh(string name, Mesh mesh, Vector3 pos, string matName, bool shadows = true)
            => DriveMesh(name, mesh, pos, matName, 0f, shadows);

        GameObject DriveMesh(string name, Mesh mesh, Vector3 pos, string matName, float yaw, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(driveRoot, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = assets.GetMaterial(matName) ?? assets.GetMaterial("white");
            if (!shadows)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        static void SampleClosedCatmullRom(Vector3[] ctrl, int samples, List<Vector3> outPts, List<float> outCumDist, out float totalLen)
        {
            outPts.Clear();
            outCumDist.Clear();
            int n = ctrl.Length;
            float accum = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = (i / (float)samples) * n;
                int seg = Mathf.FloorToInt(u);
                float t = u - seg;
                Vector3 p0 = ctrl[(seg - 1 + n) % n];
                Vector3 p1 = ctrl[seg % n];
                Vector3 p2 = ctrl[(seg + 1) % n];
                Vector3 p3 = ctrl[(seg + 2) % n];
                Vector3 pt = 0.5f * ((2f * p1) + (-p0 + p2) * t +
                    (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) +
                    (-p0 + 3f * p1 - 3f * p2 + p3) * (t * t * t));
                pt.y = 0f;
                if (i > 0) accum += Vector3.Distance(outPts[i - 1], pt);
                outPts.Add(pt);
                outCumDist.Add(accum);
            }
            totalLen = accum + Vector3.Distance(outPts[outPts.Count - 1], outPts[0]);
        }

        void SampleCircuitAt(float dist, float laneOffset, out Vector3 pos, out Vector3 forward)
        {
            int count = circuitPoints.Count;
            if (count == 0)
            {
                pos = new Vector3(-68f, 0f, 43f);
                forward = Vector3.left;
                return;
            }
            float d = Mathf.Repeat(dist, circuitTotalLength);
            int idx = 0;
            for (int i = 0; i < count - 1; i++)
            {
                if (circuitCumDist[i + 1] > d) break;
                idx = i + 1;
            }
            int next = (idx + 1) % count;
            float segStart = circuitCumDist[idx];
            float segEnd = idx == count - 1 ? circuitTotalLength : circuitCumDist[next];
            float frac = segEnd > segStart ? Mathf.Clamp01((d - segStart) / (segEnd - segStart)) : 0f;
            Vector3 pA = circuitPoints[idx], pB = circuitPoints[next];
            forward = (pB - pA).normalized;
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            pos = Vector3.Lerp(pA, pB, frac) + right * laneOffset;
        }

        void FindClosestCircuitPoint(Vector3 from, out Vector3 point, out Vector3 forward)
        {
            float best = float.MaxValue;
            int bestIdx = 0;
            for (int i = 0; i < circuitPoints.Count; i++)
            {
                float dSqr = (circuitPoints[i] - from).sqrMagnitude;
                if (dSqr < best) { best = dSqr; bestIdx = i; }
            }
            point = circuitPoints[bestIdx];
            forward = (circuitPoints[(bestIdx + 1) % circuitPoints.Count] - point).normalized;
        }

        static Mesh BuildTrackRibbon(List<Vector3> pts, float offsetA, float offsetB, float y, float uvTile)
        {
            int n = pts.Count;
            var verts = new Vector3[n * 2];
            var norms = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var tris = new int[n * 6];
            float dist = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = pts[(i - 1 + n) % n];
                Vector3 next = pts[(i + 1) % n];
                Vector3 tan = (next - prev).normalized;
                Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                if (i > 0) dist += Vector3.Distance(pts[i - 1], pts[i]);

                verts[i * 2] = pts[i] + right * offsetA + Vector3.up * y;
                verts[i * 2 + 1] = pts[i] + right * offsetB + Vector3.up * y;
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;
                uvs[i * 2] = new Vector2(0f, dist * uvTile);
                uvs[i * 2 + 1] = new Vector2(1f, dist * uvTile);

                int nIdx = (i + 1) % n;
                int b = i * 6;
                tris[b + 0] = i * 2;
                tris[b + 1] = nIdx * 2 + 1;
                tris[b + 2] = i * 2 + 1;
                tris[b + 3] = i * 2;
                tris[b + 4] = nIdx * 2;
                tris[b + 5] = nIdx * 2 + 1;
            }
            var m = new Mesh { name = "DriveCircuitRibbon" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = FindChildRecursive(root.GetChild(i), name);
                if (c != null) return c;
            }
            return null;
        }

        void DisposeDrivingIsland()
        {
            if (asphaltPhysMat != null) Object.Destroy(asphaltPhysMat);
            if (bodySlidePhysMat != null) Object.Destroy(bodySlidePhysMat);
            vehicleCollisionCooldowns.Clear();
            driveVehicles.Clear();
            paceCars.Clear();
            activeVehicle = null;
        }
    }
}
