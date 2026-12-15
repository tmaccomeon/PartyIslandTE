using System.Collections.Generic;
using EVP;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public struct VehicleSpec
    {
        public string ModelKey;
        public string DisplayName;
        public float Mass;
        public float MaxSpeedForward;
        public float MaxSpeedReverse;
        public float MaxDriveForce;
        public float TireFriction;
        public float AntiRoll;
        public float MaxSteerAngle;
        public float ComHeightOffset;
        public float TargetLengthMeters;
        public float MaxHeightMeters;
        public bool HeavyEngine;
    }

    /// <summary>
    /// 7 号岛「极速赛车岛」EVP5 真实物理车辆包装器：
    /// 1. 将 gmsassets 车辆 prefab（Exotic1/Sports1/Pink Monster Truck/Buggy/Sedan1）的视觉轮毂与 WheelCollider
    ///    在纯正向局部轴下 1:1 居中对齐，并将 BasicColliders 归一化为平滑底盘 BoxCollider（规避非凸网格误差与挂壁卡死）；
    /// 2. 在唤醒前绑定 EVP.VehicleController、EVP.VehicleAudio、EVP.VehicleTireEffects（零 OnEnable 告警）；
    /// 3. 集成夜晚车头灯/刹车灯、氮气加速条与尾焰粒子、翻车/越界自动复位、28Hz 多人死算插值同步与真物理碰撞回弹。
    /// </summary>
    public sealed class PartyVehicleCollisionRelay : MonoBehaviour
    {
        public PartyVehicleController Vehicle;
        public System.Action<PartyVehicleController, Collision> OnVehicleCollision;

        void OnCollisionEnter(Collision collision)
        {
            OnVehicleCollision?.Invoke(Vehicle, collision);
        }
    }

    public sealed class PartyVehicleController
    {
        public static readonly VehicleSpec[] FleetSpecs =
        {
            new VehicleSpec
            {
                ModelKey = "veh_exotic1", DisplayName = "红焰超跑", Mass = 1280f, MaxSpeedForward = 29f,
                MaxSpeedReverse = 12f, MaxDriveForce = 4400f, TireFriction = 1.48f, AntiRoll = 0.65f,
                MaxSteerAngle = 32f, ComHeightOffset = -0.34f, TargetLengthMeters = 4.6f, MaxHeightMeters = 2.15f, HeavyEngine = false
            },
            new VehicleSpec
            {
                ModelKey = "veh_sports2", DisplayName = "星速跑车", Mass = 1320f, MaxSpeedForward = 27.5f,
                MaxSpeedReverse = 12f, MaxDriveForce = 4000f, TireFriction = 1.42f, AntiRoll = 0.60f,
                MaxSteerAngle = 34f, ComHeightOffset = -0.34f, TargetLengthMeters = 4.5f, MaxHeightMeters = 2.15f, HeavyEngine = false
            },
            new VehicleSpec
            {
                ModelKey = "veh_monster_pink", DisplayName = "粉红大脚车", Mass = 1650f, MaxSpeedForward = 23.5f,
                MaxSpeedReverse = 11f, MaxDriveForce = 5100f, TireFriction = 1.38f, AntiRoll = 0.78f,
                MaxSteerAngle = 34f, ComHeightOffset = -0.45f, TargetLengthMeters = 4.0f, MaxHeightMeters = 2.55f, HeavyEngine = true
            },
            new VehicleSpec
            {
                ModelKey = "veh_muscle1", DisplayName = "狂野肌肉车", Mass = 1420f, MaxSpeedForward = 27.0f,
                MaxSpeedReverse = 12f, MaxDriveForce = 4250f, TireFriction = 1.44f, AntiRoll = 0.62f,
                MaxSteerAngle = 34f, ComHeightOffset = -0.35f, TargetLengthMeters = 4.6f, MaxHeightMeters = 2.15f, HeavyEngine = false
            },
            new VehicleSpec
            {
                ModelKey = "veh_sedan1", DisplayName = "梦幻经典轿跑", Mass = 1380f, MaxSpeedForward = 25f,
                MaxSpeedReverse = 11.5f, MaxDriveForce = 3650f, TireFriction = 1.42f, AntiRoll = 0.56f,
                MaxSteerAngle = 35f, ComHeightOffset = -0.34f, TargetLengthMeters = 4.5f, MaxHeightMeters = 2.15f, HeavyEngine = false
            }
        };

        public int Index { get; private set; }
        public VehicleSpec Spec { get; private set; }
        public GameObject RootObject { get; private set; }
        public Transform Transform { get; private set; }
        public Rigidbody Rigidbody { get; private set; }
        public Rigidbody Body => Rigidbody;
        public VehicleController Evp { get; private set; }
        public VehicleAudio EvpAudio { get; private set; }
        public VehicleTireEffects EvpTires { get; private set; }
        public PartyVehicleCollisionRelay CollisionRelay { get; private set; }

        public Vector3 ParkPosition { get; private set; }
        public float ParkYaw { get; private set; }
        public Vector3 InteractWorldPos => Transform != null ? Transform.position + Vector3.up * 1.45f : ParkPosition;
        public Vector3 DriverSeatLocalPos { get; private set; }
        public Vector3 FirstPersonCamLocalPos { get; private set; }
        public Vector3 ExitDoorLocalPos { get; private set; }
        public float RoofHeight { get; private set; } = 1.65f;
        public Vector3 ChassisCenterLocal { get; private set; }
        public Vector3 ChassisHalfExtents { get; private set; } = new Vector3(1.1f, 0.7f, 2.2f);
        public float Nitro { get; set; } = 1f;
        public bool NitroActive { get; private set; }
        public int OccupiedByPlayerId { get; set; }
        public bool IsLocalDriven => isLocalDriven;
        public bool HasRemotePacket => hasRemoteState;
        public float RemotePacketAge => remotePacketAge;
        public Vector3 Velocity => isLocalDriven
            ? (Rigidbody != null ? Rigidbody.velocity : Vector3.zero)
            : (OccupiedByPlayerId > 0 ? remoteVel : (Rigidbody != null ? Rigidbody.velocity : Vector3.zero));
        public float SpeedKmh => isLocalDriven
            ? (Evp != null ? Mathf.Abs(Evp.speed) * 3.6f : 0f)
            : (OccupiedByPlayerId > 0 ? remoteVel.magnitude * 3.6f : (Rigidbody != null ? Rigidbody.velocity.magnitude * 3.6f : 0f));
        public float SignedSpeedMs => isLocalDriven
            ? (Evp != null ? Evp.speed : 0f)
            : (OccupiedByPlayerId > 0 ? remoteSignedSpeed : (Rigidbody != null && Transform != null ? Vector3.Dot(Rigidbody.velocity, Transform.forward) : 0f));
        public float SteerDeg => isLocalDriven ? (Evp != null ? Evp.steerAngle : 0f) : remoteSteerAngle;
        public bool Braking => isLocalDriven ? (Evp != null && Evp.brakeInput > 0.1f) : ((remoteFlags & 2) != 0);
        public bool Drifting
        {
            get
            {
                if (!isLocalDriven) return (remoteFlags & 4) != 0;
                if (Evp == null || Rigidbody == null || Transform == null) return false;
                if (Evp.handbrakeInput > 0.1f && Rigidbody.velocity.sqrMagnitude > 4f) return true;
                float latSpeed = Mathf.Abs(Vector3.Dot(Rigidbody.velocity, Transform.right));
                return latSpeed > 2.6f && Rigidbody.velocity.sqrMagnitude > 25f;
            }
        }
        public bool Grounded
        {
            get
            {
                if (!isLocalDriven) return (remoteFlags & 8) != 0;
                if (Evp == null || Evp.wheels == null) return true;
                int count = 0;
                for (int i = 0; i < Evp.wheels.Length; i++)
                    if (Evp.wheels[i] != null && Evp.wheels[i].wheelCollider != null && Evp.wheels[i].wheelCollider.isGrounded)
                        count++;
                return count >= 2;
            }
        }

        static Mesh sharedHeadlightBeamMesh;
        static Mesh GetOrCreateHeadlightBeamMesh()
        {
            if (sharedHeadlightBeamMesh != null) return sharedHeadlightBeamMesh;
            const int sides = 16;
            const float r0 = 0.14f, r1 = 1.45f, length = 13.0f;
            int vertCount = (sides + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var cols = new Color[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[sides * 6];
            float ny = -(r1 - r0) / Mathf.Max(0.01f, length);
            var startCol = new Color(1f, 0.95f, 0.74f, 0.92f);
            var endCol = new Color(1f, 0.88f, 0.55f, 0f);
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
            var mesh = new Mesh { name = "VehicleHeadlightBeamCone" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            sharedHeadlightBeamMesh = mesh;
            return sharedHeadlightBeamMesh;
        }

        readonly Transform[] wheelPivots = new Transform[4];
        readonly Light[] headLights = new Light[2];
        readonly GameObject[] headLightVisuals = new GameObject[4];
        readonly ParticleSystem[] exhaustFlames = new ParticleSystem[2];
        readonly List<Collider> bodyColliders = new List<Collider>(4);

        enum VehicleControlMode : byte { Parked = 0, LocalDriven = 1, RemoteDriven = 2 }

        AudioSource engineSrc, skidSrc, turboSrc, bumpTemplateSrc;
        VehicleControlMode controlMode = VehicleControlMode.Parked;
        float upsideDownTimer;
        Vector3 remotePos;
        Vector3 remoteVel;
        Quaternion remoteRot = Quaternion.identity;
        float remoteYawRateDeg;
        float remoteSteerAngle;
        byte remoteFlags;
        float remotePacketAge;
        float remoteSignedSpeed;
        float remoteSpeedAbs;
        float remoteWheelSpin;
        bool hasRemoteState;
        bool isLocalDriven;
        float nitroFxTimer;
        float remoteNitroFxTimer;
        float parkedIdleTimer;

        public static PartyVehicleController Spawn(int index, Transform parent, GameObject prefab, PartyCatalog assets, PhysicMaterial bodyPhysMat, Vector3 parkPos, float parkYaw)
        {
            if (prefab == null) return null;
            VehicleSpec spec = FleetSpecs[Mathf.Clamp(index, 0, FleetSpecs.Length - 1)];

            var holder = new GameObject("EvpVehicle_" + index + "_" + spec.ModelKey);
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            holder.transform.position = Vector3.zero;
            holder.transform.rotation = Quaternion.identity;

            GameObject model = Object.Instantiate(prefab, holder.transform, false);
            model.name = spec.ModelKey;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            var ctrl = new PartyVehicleController
            {
                Index = index,
                Spec = spec,
                RootObject = holder,
                Transform = holder.transform,
                ParkPosition = parkPos,
                ParkYaw = parkYaw
            };
            ctrl.SetupAtOrigin(model, assets, bodyPhysMat);

            holder.transform.position = parkPos;
            holder.transform.rotation = Quaternion.Euler(0f, parkYaw, 0f);
            ctrl.remotePos = parkPos;
            ctrl.remoteRot = holder.transform.rotation;

            // 默认停放状态保持非运动学驻车制动，被撞击时具备真实 EVP 轮胎摩擦与悬挂物理滑移
            ctrl.SetControlMode(VehicleControlMode.Parked);
            holder.SetActive(true);
            return ctrl;
        }

        void SetupAtOrigin(GameObject model, PartyCatalog assets, PhysicMaterial bodyPhysMat)
        {
            // 1. 清理第三方 prefab 自带的触发器、相机、AudioListener、脚本、旧音频和可能冲突的预设粒子
            // 必须先 SetActive(false) 并脱离父层级，防止 holder.SetActive(true) 同帧触发待销毁节点的 Awake/OnEnable 产生多余 AudioListener 或临时 SphereCollider
            foreach (AudioListener al in model.GetComponentsInChildren<AudioListener>(true)) { al.enabled = false; DestroySafe(al); }
            foreach (Camera cam in model.GetComponentsInChildren<Camera>(true)) DetachAndDestroyGameObject(cam.gameObject);
            foreach (MonoBehaviour mb in model.GetComponentsInChildren<MonoBehaviour>(true)) { mb.enabled = false; DestroySafe(mb); }
            foreach (AudioSource a in model.GetComponentsInChildren<AudioSource>(true)) { a.enabled = false; DestroySafe(a); }
            foreach (ParticleSystem ps in model.GetComponentsInChildren<ParticleSystem>(true))
            {
                var em = ps.emission;
                em.enabled = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.gameObject.SetActive(false);
            }
            Transform getOn = FindDeep(model.transform, "GetOnTrigger");
            if (getOn != null) DetachAndDestroyGameObject(getOn.gameObject);
            foreach (Light lt in model.GetComponentsInChildren<Light>(true)) { lt.enabled = false; DestroySafe(lt); }

            // 归一化整车缩放：先测模型外框，同时约束长度与最大高度，确保大脚车等不超车棚高度且尺寸协调
            Bounds rawBounds = MeasureBounds(model.transform);
            float scaleFactor = 1f;
            if (rawBounds.size.z > 0.2f && Spec.TargetLengthMeters > 0.5f)
                scaleFactor = Spec.TargetLengthMeters / rawBounds.size.z;
            if (rawBounds.size.y > 0.2f && Spec.MaxHeightMeters > 0.5f)
                scaleFactor = Mathf.Min(scaleFactor, Spec.MaxHeightMeters / rawBounds.size.y);
            scaleFactor = Mathf.Clamp(scaleFactor, 0.40f, 1.35f);
            if (Mathf.Abs(scaleFactor - 1f) > 0.03f)
                model.transform.localScale *= scaleFactor;

            // 先销毁所有原始非轮胎实体碰撞体，下面在归一化原点后重造贴合车身的平滑 BoxCollider
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true))
            {
                if (col is WheelCollider) continue;
                Object.DestroyImmediate(col);
            }

            // 2. 四轮视觉轮毂 + WheelCollider 居中归一化（解决 Buggy -90° 朝向和跑车 20cm 偏移）
            string[] wheelNames = { "FrontLeft", "FrontRight", "RearLeft", "RearRight" };
            Transform wcRoot = FindDeep(model.transform, "WheelColliders");
            Transform wmRoot = FindDeep(model.transform, "WheelMeshs");
            float maxWheelRadius = 0.37f;
            float lowestWheelBottom = 0f;
            bool hasWheelBottom = false;

            var evpWheels = new Wheel[4];
            for (int w = 0; w < 4; w++)
            {
                string wn = wheelNames[w];
                WheelCollider wc = wcRoot != null ? FindDeepComponent<WheelCollider>(wcRoot, wn) : null;
                Transform wm = wmRoot != null ? FindDeep(wmRoot, wn) : null;
                if (wc == null) wc = FindDeepComponent<WheelCollider>(model.transform, wn);

                Vector3 wheelWorldCenter = Vector3.zero;
                float wheelRadius = wc != null ? wc.radius * scaleFactor : 0.37f;
                if (wm != null)
                {
                    Vector3 e = wm.localEulerAngles;
                    if (Mathf.Min(e.y, 360f - e.y) < 1f && Mathf.Min(e.z, 360f - e.z) < 1f)
                        wm.localRotation = Quaternion.identity;
                    Bounds wb = MeasureBounds(wm);
                    if (wb.size.sqrMagnitude > 0.001f)
                    {
                        wheelWorldCenter = wb.center;
                        wheelRadius = Mathf.Clamp(wb.extents.y, 0.25f, 1.25f);
                        if (!hasWheelBottom || wb.min.y < lowestWheelBottom)
                        {
                            lowestWheelBottom = wb.min.y;
                            hasWheelBottom = true;
                        }
                    }
                    else
                    {
                        wheelWorldCenter = wm.position;
                    }
                }
                else if (wc != null)
                {
                    wheelWorldCenter = wc.transform.TransformPoint(wc.center);
                }

                maxWheelRadius = Mathf.Max(maxWheelRadius, wheelRadius);

                var spinPivotGo = new GameObject("WheelPivot_" + wn);
                spinPivotGo.transform.SetParent(RootObject.transform, false);
                spinPivotGo.transform.position = wheelWorldCenter;
                spinPivotGo.transform.rotation = Quaternion.identity;
                if (wm != null) wm.SetParent(spinPivotGo.transform, true);
                wheelPivots[w] = spinPivotGo.transform;

                float suspDist = Mathf.Clamp(wheelRadius * 0.42f, 0.16f, 0.36f);
                Transform wcHolder;
                if (wc == null)
                {
                    var wcGo = new GameObject("WC_" + wn);
                    wcGo.transform.SetParent(RootObject.transform, false);
                    wc = wcGo.AddComponent<WheelCollider>();
                    wcHolder = wcGo.transform;
                }
                else
                {
                    wcHolder = wc.transform;
                    wcHolder.SetParent(RootObject.transform, false);
                }
                wcHolder.rotation = Quaternion.identity;
                wcHolder.position = new Vector3(wheelWorldCenter.x, wheelWorldCenter.y + suspDist * 0.5f, wheelWorldCenter.z);
                wc.center = Vector3.zero;
                wc.radius = wheelRadius;
                wc.mass = 22f;
                wc.suspensionDistance = suspDist;
                wc.suspensionSpring = new JointSpring
                {
                    spring = Spec.Mass * 24f,
                    damper = Spec.Mass * 3.4f,
                    targetPosition = 0.5f
                };

                bool isFront = w < 2;
                evpWheels[w] = new Wheel
                {
                    wheelCollider = wc,
                    wheelTransform = spinPivotGo.transform,
                    steer = isFront,
                    drive = true,
                    brake = true,
                    handbrake = !isFront
                };
            }

            // 把整车抬高到四轮恰好坐实 Y=0 地面之上（消除轮胎下陷或浮空）
            Bounds fullBounds = MeasureBounds(model.transform);
            float liftY = hasWheelBottom ? -lowestWheelBottom + 0.035f : (fullBounds.size.sqrMagnitude > 0.001f ? -fullBounds.min.y + 0.035f : 0f);
            if (Mathf.Abs(liftY) > 0.001f)
            {
                model.transform.position += Vector3.up * liftY;
                for (int w = 0; w < 4; w++)
                {
                    if (wheelPivots[w] != null) wheelPivots[w].position += Vector3.up * liftY;
                    if (evpWheels[w].wheelCollider != null) evpWheels[w].wheelCollider.transform.position += Vector3.up * liftY;
                }
                fullBounds.center += Vector3.up * liftY;
            }

            // 3. 干净贴合车身的实体 BoxCollider（底面抬离轮胎接地面，撞护栏只蹭侧缘不卡胎）
            Vector3 bodySize = new Vector3(
                Mathf.Clamp(fullBounds.size.x * 0.86f, 1.35f, 3.4f),
                Mathf.Clamp(fullBounds.size.y * 0.62f, 0.55f, 2.2f),
                Mathf.Clamp(fullBounds.size.z * 0.90f, 2.6f, 5.4f));
            float chassisBottomY = Mathf.Max(maxWheelRadius * 0.55f, 0.24f);
            Vector3 bodyCenter = new Vector3(fullBounds.center.x, chassisBottomY + bodySize.y * 0.5f, fullBounds.center.z);
            BoxCollider chassis = RootObject.AddComponent<BoxCollider>();
            chassis.center = bodyCenter;
            chassis.size = bodySize;
            chassis.sharedMaterial = bodyPhysMat;
            bodyColliders.Add(chassis);
            ChassisCenterLocal = bodyCenter;
            ChassisHalfExtents = bodySize * 0.5f;
            RoofHeight = Mathf.Clamp(fullBounds.max.y, 1.35f, 2.55f);

            CollisionRelay = RootObject.AddComponent<PartyVehicleCollisionRelay>();
            CollisionRelay.Vehicle = this;

            // 4. 计算驾驶座、第一人称引擎盖机位、下车门边位
            DriverSeatLocalPos = new Vector3(
                fullBounds.center.x,
                Mathf.Clamp(fullBounds.min.y + fullBounds.size.y * 0.28f, 0.36f, 1.35f),
                fullBounds.center.z + fullBounds.size.z * 0.04f);
            FirstPersonCamLocalPos = new Vector3(
                fullBounds.center.x,
                fullBounds.min.y + fullBounds.size.y * 0.88f + 0.14f,
                fullBounds.center.z + fullBounds.size.z * 0.18f);
            ExitDoorLocalPos = new Vector3(fullBounds.min.x - 1.15f, 0f, fullBounds.center.z);

            // 5. Rigidbody 与 EVP5 核心控制器
            Rigidbody = RootObject.AddComponent<Rigidbody>();
            Rigidbody.mass = Spec.Mass;
            Rigidbody.drag = 0.04f;
            Rigidbody.angularDrag = 0.28f;
            Rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            Rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            Evp = RootObject.AddComponent<VehicleController>();
            Evp.wheels = evpWheels;
            Evp.centerOfMassMode = VehicleController.CenterOfMassMode.Parametric;
            Evp.centerOfMassPosition = 0.52f;
            Evp.centerOfMassHeightOffset = Spec.ComHeightOffset;
            Evp.maxSpeedForward = Spec.MaxSpeedForward;
            Evp.maxSpeedReverse = Spec.MaxSpeedReverse;
            Evp.tireFriction = Spec.TireFriction;
            Evp.rollingResistance = 0.045f;
            Evp.antiRoll = Spec.AntiRoll;
            Evp.maxSteerAngle = Spec.MaxSteerAngle;
            Evp.aeroDrag = 0.08f;
            Evp.aeroDownforce = 1.25f;
            Evp.driveBalance = 0.45f;
            Evp.brakeBalance = 0.52f;
            Evp.tireFrictionBalance = 0.5f;
            Evp.maxDriveForce = Spec.MaxDriveForce;
            Evp.maxDriveSlip = 3.8f;
            Evp.maxBrakeForce = 4600f;
            Evp.maxBrakeSlip = 2.2f;
            Evp.handbrakeMode = VehicleController.BrakeMode.Ratio;
            Evp.maxHandbrakeRatio = 0.72f;
            Evp.tractionControl = true;
            Evp.tractionControlRatio = 0.65f;
            Evp.brakeAssist = true;
            Evp.steeringLimit = true;
            Evp.steeringLimitRatio = 0.55f;
            Evp.steeringAssist = true;
            Evp.steeringAssistRatio = 0.65f;
            Evp.wheelUpdateRate = VehicleController.UpdateRate.OnUpdate;
            Evp.wheelPositionMode = VehicleController.PositionMode.Accurate;

            // 6. EVP 真实引擎/胎噪/涡轮/碰撞音效（默认静音，上车后随 PartySettings 启用）
            EvpAudio = RootObject.AddComponent<VehicleAudio>();
            engineSrc = CreateAudioChild("EvpAudio_Engine", assets.GetSound(Spec.HeavyEngine ? "evp_engine_truck" : "evp_engine", 0), true, 0f);
            skidSrc = CreateAudioChild("EvpAudio_Skid", assets.GetSound("evp_skid", 0), true, 0f);
            turboSrc = CreateAudioChild("EvpAudio_Turbo", assets.GetSound("evp_turbo", 0), true, 0f);
            bumpTemplateSrc = CreateAudioChild("EvpAudio_OneShotTemplate", null, false, 1f);
            bumpTemplateSrc.maxDistance = 28f;

            EvpAudio.audioClipTemplate = bumpTemplateSrc;
            EvpAudio.engine.audioSource = engineSrc;
            EvpAudio.engine.idleVolume = 0.26f;
            EvpAudio.engine.maxVolume = 0.50f;
            EvpAudio.engineExtras.turboAudioSource = turboSrc;
            EvpAudio.engineExtras.turboMaxVolume = 0.35f;
            EvpAudio.engineExtras.turboDumpClip = assets.GetSound("evp_turbo_dump", 0);
            EvpAudio.engineExtras.turboDumpVolume = 0.32f;
            EvpAudio.wheels.skidAudioSource = skidSrc;
            EvpAudio.wheels.skidMaxVolume = 0.55f;
            EvpAudio.wheels.bumpAudioClip = assets.GetSound("evp_bump", 0);
            EvpAudio.impacts.hardImpactAudioClip = assets.GetSound("evp_impact", 0);
            EvpAudio.impacts.softImpactAudioClip = assets.GetSound("evp_bump", 0);
            EvpAudio.enabled = false;

            // 7. EVP 轮胎印与胎烟特效
            EvpTires = RootObject.AddComponent<VehicleTireEffects>();
            EvpTires.tireWidth = Spec.HeavyEngine ? 0.42f : 0.22f;
            EvpTires.minSlip = 1.15f;
            EvpTires.maxSlip = 5.5f;
            EvpTires.intensity = 1.0f;

            // 8. 夜晚双车头灯 + 发光灯珠 + 加法立体光束锥 + 双尾排氮气尾焰
            Material beamMat = assets.GetMaterial("light_beam");
            Material glowMat = assets.GetMaterial("night_glow");
            for (int i = 0; i < 2; i++)
            {
                float sx = (i == 0 ? -0.52f : 0.52f) * Mathf.Clamp(fullBounds.size.x * 0.45f, 0.35f, 0.85f);
                Vector3 lampPos = new Vector3(sx, fullBounds.min.y + fullBounds.size.y * 0.48f, fullBounds.max.z - 0.06f);
                var hlGo = new GameObject("Headlight_" + i);
                hlGo.transform.SetParent(RootObject.transform, false);
                hlGo.transform.localPosition = lampPos;
                hlGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                Light hl = hlGo.AddComponent<Light>();
                hl.type = LightType.Spot;
                hl.color = new Color(1f, 0.96f, 0.80f);
                hl.range = 38f;
                hl.spotAngle = 62f;
                hl.intensity = 3.6f;
                hl.renderMode = LightRenderMode.ForcePixel;
                hl.shadows = LightShadows.None;
                hl.enabled = false;
                headLights[i] = hl;

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Collider bulbCol = bulb.GetComponent<Collider>();
                if (bulbCol != null) Object.DestroyImmediate(bulbCol);
                bulb.name = "HeadlightBulb_" + i;
                bulb.transform.SetParent(RootObject.transform, false);
                bulb.transform.localPosition = lampPos + Vector3.forward * 0.04f;
                bulb.transform.localScale = Vector3.one * 0.22f;
                if (glowMat != null)
                {
                    var gm = new Material(glowMat);
                    if (gm.HasProperty("_Color")) gm.SetColor("_Color", new Color(1f, 0.96f, 0.78f, 1f));
                    if (gm.HasProperty("_GlowColor")) gm.SetColor("_GlowColor", new Color(1f, 0.95f, 0.72f, 1f));
                    if (gm.HasProperty("_Glow")) gm.SetFloat("_Glow", 1f);
                    if (gm.HasProperty("_Boost")) gm.SetFloat("_Boost", 2.4f);
                    bulb.GetComponent<Renderer>().sharedMaterial = gm;
                }
                bulb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bulb.SetActive(false);
                headLightVisuals[i * 2] = bulb;

                var beamGo = new GameObject("HeadlightBeam_" + i);
                beamGo.transform.SetParent(RootObject.transform, false);
                beamGo.transform.localPosition = lampPos + new Vector3(0f, -0.02f, 0.08f);
                beamGo.transform.localRotation = Quaternion.Euler(95f, 0f, 0f);
                beamGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateHeadlightBeamMesh();
                var bmr = beamGo.AddComponent<MeshRenderer>();
                if (beamMat != null)
                {
                    var bm = new Material(beamMat);
                    if (bm.HasProperty("_Color")) bm.SetColor("_Color", new Color(1f, 0.93f, 0.68f, 0.38f));
                    else if (bm.HasProperty("_TintColor")) bm.SetColor("_TintColor", new Color(1f, 0.92f, 0.64f, 0.38f));
                    bmr.sharedMaterial = bm;
                }
                bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bmr.receiveShadows = false;
                beamGo.SetActive(false);
                headLightVisuals[i * 2 + 1] = beamGo;

                var exGo = new GameObject("ExhaustFlame_" + i);
                exGo.transform.SetParent(RootObject.transform, false);
                exGo.transform.localPosition = new Vector3(sx * 0.65f, fullBounds.min.y + 0.25f, fullBounds.min.z + 0.06f);
                exGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var ps = exGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = 0.28f;
                main.startSpeed = 7.5f;
                main.startSize = 0.42f;
                main.startColor = new Color(0.22f, 0.88f, 1f, 0.95f);
                var em = ps.emission;
                em.enabled = false;
                var pr = exGo.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = assets.GetMaterial("fx_spark") ?? assets.GetMaterial("fx_glow");
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                exhaustFlames[i] = ps;
            }
        }

        AudioSource CreateAudioChild(string name, AudioClip clip, bool loop, float spatial)
        {
            var go = new GameObject(name);
            go.transform.SetParent(RootObject.transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = spatial;
            src.volume = 0f;
            return src;
        }

        public void SetDrivenMode(bool activePhysics, bool isLocalDriver)
        {
            if (isLocalDriver)
                SetControlMode(VehicleControlMode.LocalDriven);
            else if (activePhysics)
                SetControlMode(VehicleControlMode.LocalDriven);
            else
                SetControlMode(VehicleControlMode.Parked);
        }

        public void SetRemoteDrivenMode(bool remoteDriven)
        {
            SetControlMode(remoteDriven ? VehicleControlMode.RemoteDriven : VehicleControlMode.Parked);
        }

        void SetControlMode(VehicleControlMode mode)
        {
            controlMode = mode;
            isLocalDriven = mode == VehicleControlMode.LocalDriven;
            if (mode != VehicleControlMode.RemoteDriven)
            {
                hasRemoteState = false;
                remoteVel = Vector3.zero;
                remoteYawRateDeg = 0f;
                remoteSteerAngle = 0f;
                remoteFlags = 0;
                remotePacketAge = 0f;
            }

            bool isRemote = mode == VehicleControlMode.RemoteDriven;
            bool isParked = mode == VehicleControlMode.Parked;
            if (Rigidbody != null)
            {
                if (isRemote && !Rigidbody.isKinematic)
                {
                    Rigidbody.velocity = Vector3.zero;
                    Rigidbody.angularVelocity = Vector3.zero;
                }
                Rigidbody.isKinematic = isRemote;
                if (!isRemote)
                {
                    Rigidbody.WakeUp();
                }
            }
            if (Evp != null)
            {
                Evp.throttleInput = 0f;
                Evp.steerInput = 0f;
                Evp.brakeInput = isParked ? 1f : 0f;
                Evp.handbrakeInput = isParked ? 1f : 0f;
                Evp.maxSpeedForward = Spec.MaxSpeedForward;
                Evp.maxDriveForce = Spec.MaxDriveForce;
                Evp.enabled = !isRemote;
            }
            if (!isLocalDriven) NitroActive = false;
            if (EvpTires != null) EvpTires.enabled = isLocalDriven;
            if (EvpAudio != null)
            {
                EvpAudio.enabled = isLocalDriven;
                if (isLocalDriven)
                {
                    if (engineSrc != null) engineSrc.spatialBlend = 0f;
                    if (skidSrc != null) skidSrc.spatialBlend = 0f;
                    if (turboSrc != null) turboSrc.spatialBlend = 0f;
                }
                else
                {
                    if (engineSrc != null)
                    {
                        engineSrc.spatialBlend = 1f;
                        engineSrc.minDistance = 3f;
                        engineSrc.maxDistance = 34f;
                        engineSrc.rolloffMode = AudioRolloffMode.Linear;
                        if (isParked && engineSrc.isPlaying) engineSrc.Stop();
                    }
                    if (skidSrc != null)
                    {
                        skidSrc.spatialBlend = 1f;
                        skidSrc.minDistance = 3f;
                        skidSrc.maxDistance = 32f;
                        skidSrc.rolloffMode = AudioRolloffMode.Linear;
                        if (isParked && skidSrc.isPlaying) skidSrc.Stop();
                    }
                    if (turboSrc != null && turboSrc.isPlaying) turboSrc.Stop();
                }
            }
        }

        public void ApplyLocalControls(float throttle, float brake, float steer, float handbrake, bool wantNitro, float deltaTime, float nightGlow)
        {
            if (Evp == null || Rigidbody == null) return;
            float fwdSpeed = Evp.speed;
            // S / Down：若向前行驶则刹车，否则自动挂倒挡
            float finalThrottle = throttle;
            float finalBrake = brake;
            if (brake > 0.05f && fwdSpeed < 0.8f && throttle <= 0.05f)
            {
                finalThrottle = -brake * 0.78f;
                finalBrake = 0f;
            }
            // 单指可触发氮气：按住氮气且未按刹车时自动全油门，并动态解限速与动力上限
            bool firingNitro = wantNitro && Nitro > 0.04f && brake <= 0.05f;
            if (firingNitro && finalThrottle < 1f)
            {
                finalThrottle = 1f;
                finalBrake = 0f;
            }
            Evp.maxSpeedForward = firingNitro ? Spec.MaxSpeedForward * 1.48f : Spec.MaxSpeedForward;
            Evp.maxDriveForce = firingNitro ? Spec.MaxDriveForce * 1.65f : Spec.MaxDriveForce;
            Evp.throttleInput = Mathf.Clamp(finalThrottle, -1f, 1f);
            Evp.brakeInput = Mathf.Clamp01(finalBrake);
            Evp.steerInput = Mathf.Clamp(steer, -1f, 1f);
            Evp.handbrakeInput = Mathf.Clamp01(handbrake);

            bool wasNitro = NitroActive;
            NitroActive = firingNitro;
            if (firingNitro)
            {
                Nitro = Mathf.Max(0f, Nitro - deltaTime * 0.28f);
                if (!wasNitro && Rigidbody.velocity.magnitude < Spec.MaxSpeedForward * 1.30f)
                    Rigidbody.AddForce(Transform.forward * (Spec.Mass * 2.2f), ForceMode.Impulse);
                if (Rigidbody.velocity.magnitude < Spec.MaxSpeedForward * 1.45f)
                    Rigidbody.AddForce(Transform.forward * (Spec.Mass * 16.5f), ForceMode.Force);
                nitroFxTimer -= deltaTime;
                if (nitroFxTimer <= 0f)
                {
                    nitroFxTimer = 0.025f;
                    for (int i = 0; i < exhaustFlames.Length; i++)
                        if (exhaustFlames[i] != null) exhaustFlames[i].Emit(2);
                }
                if (turboSrc != null && !turboSrc.mute && !turboSrc.isPlaying && turboSrc.clip != null)
                {
                    turboSrc.volume = 0.45f;
                    turboSrc.Play();
                }
            }
            else
            {
                Nitro = Mathf.Min(1f, Nitro + deltaTime * 0.14f);
            }

            // 音频开关音量跟随设置
            float volScale = PartySettings.SfxVolume;
            if (engineSrc != null) engineSrc.mute = volScale < 0.01f;
            if (skidSrc != null) skidSrc.mute = volScale < 0.01f;
            if (turboSrc != null) turboSrc.mute = volScale < 0.01f;

            // 翻车检测（1秒倒扣自动扶正）与 8 号岛范围越界保险
            if (Vector3.Dot(Transform.up, Vector3.up) < 0.25f) upsideDownTimer += deltaTime;
            else upsideDownTimer = 0f;
            Vector3 p = Transform.position;
            bool outOfBounds = p.x < -115.2f || p.x > -24.8f || p.z < 28.8f || p.z > 95.2f || p.y < -1.0f || p.y > 10f;
            if (upsideDownTimer > 1.0f || outOfBounds)
            {
                upsideDownTimer = 0f;
                ResetToTrack(p, Transform.eulerAngles.y);
            }

            UpdateHeadlights(nightGlow > 0.22f, deltaTime);
        }

        public void ResetToTrack(Vector3 nearPos, float fallbackYaw)
        {
            Vector3 clamped = new Vector3(
                Mathf.Clamp(nearPos.x, -108f, -32f),
                0.08f,
                Mathf.Clamp(nearPos.z, 34f, 88f));
            Quaternion rot = Quaternion.Euler(0f, fallbackYaw, 0f);
            bool evpWasEnabled = Evp != null && Evp.enabled;
            NitroActive = false;
            if (Evp != null)
            {
                Evp.throttleInput = 0f;
                Evp.brakeInput = 0f;
                Evp.steerInput = 0f;
                Evp.handbrakeInput = 0f;
                Evp.maxSpeedForward = Spec.MaxSpeedForward;
                Evp.maxDriveForce = Spec.MaxDriveForce;
                if (evpWasEnabled) Evp.enabled = false;
                if (Evp.wheels != null)
                {
                    for (int i = 0; i < Evp.wheels.Length; i++)
                        if (Evp.wheels[i] != null && Evp.wheels[i].wheelCollider != null) Evp.wheels[i].wheelCollider.enabled = false;
                }
            }
            if (Transform != null)
                Transform.SetPositionAndRotation(clamped, rot);
            if (Rigidbody != null)
            {
                bool wasKinematic = Rigidbody.isKinematic;
                if (!wasKinematic)
                {
                    Rigidbody.velocity = Vector3.zero;
                    Rigidbody.angularVelocity = Vector3.zero;
                    Rigidbody.isKinematic = true;
                }
                Rigidbody.position = clamped;
                Rigidbody.rotation = rot;
                UnityEngine.Physics.SyncTransforms();
                if (!wasKinematic)
                {
                    Rigidbody.isKinematic = false;
                    Rigidbody.velocity = Vector3.zero;
                    Rigidbody.angularVelocity = Vector3.zero;
                    Rigidbody.Sleep();
                    Rigidbody.WakeUp();
                }
            }
            if (Evp != null)
            {
                if (Evp.wheels != null)
                {
                    for (int i = 0; i < Evp.wheels.Length; i++)
                        if (Evp.wheels[i] != null && Evp.wheels[i].wheelCollider != null) Evp.wheels[i].wheelCollider.enabled = true;
                }
                if (evpWasEnabled) Evp.enabled = true;
            }
        }

        public PartyVehicleSyncPacket BuildSyncPacket(int playerId)
        {
            Vector3 p = Transform != null ? Transform.position : ParkPosition;
            Vector3 e = Transform != null ? Transform.eulerAngles : new Vector3(0f, ParkYaw, 0f);
            Vector3 v = Rigidbody != null ? Rigidbody.velocity : Vector3.zero;
            float yawRateDeg = Rigidbody != null ? Rigidbody.angularVelocity.y * Mathf.Rad2Deg : 0f;
            float steerDeg = Evp != null ? Evp.steerAngle : 0f;
            byte flags = 0;
            if (NitroActive) flags |= 1;
            if (Braking) flags |= 2;
            if (Drifting) flags |= 4;
            if (Grounded) flags |= 8;
            return new PartyVehicleSyncPacket
            {
                PlayerId = playerId,
                VehicleIndex = Index,
                PosXmm = Mathf.RoundToInt(p.x * 1000f),
                PosYmm = Mathf.RoundToInt(p.y * 1000f),
                PosZmm = Mathf.RoundToInt(p.z * 1000f),
                PitchDeg10 = ClampShort(Mathf.RoundToInt(NormalizeSignedAngle(e.x) * 10f)),
                YawDeg10 = ClampShort(Mathf.RoundToInt(NormalizeSignedAngle(e.y) * 10f)),
                RollDeg10 = ClampShort(Mathf.RoundToInt(NormalizeSignedAngle(e.z) * 10f)),
                VelXcm = ClampShort(Mathf.RoundToInt(v.x * 100f)),
                VelYcm = ClampShort(Mathf.RoundToInt(v.y * 100f)),
                VelZcm = ClampShort(Mathf.RoundToInt(v.z * 100f)),
                YawRateDeg10 = ClampShort(Mathf.RoundToInt(yawRateDeg * 10f)),
                SteerDeg10 = ClampShort(Mathf.RoundToInt(steerDeg * 10f)),
                Flags = flags
            };
        }

        public void ApplyExternalImpact(Vector3 impulseVel, Vector3 impactPoint)
        {
            if (Rigidbody == null || Rigidbody.isKinematic) return;
            Vector3 clamped = Vector3.ClampMagnitude(impulseVel, 16f);
            Rigidbody.WakeUp();
            Rigidbody.AddForceAtPosition(clamped, impactPoint, ForceMode.VelocityChange);
        }

        public void ApplyRemoteSync(in PartyVehicleSyncPacket pkt)
        {
            if (isLocalDriven || Transform == null) return;
            OccupiedByPlayerId = pkt.PlayerId;
            if (controlMode != VehicleControlMode.RemoteDriven)
                SetControlMode(VehicleControlMode.RemoteDriven);

            Vector3 newPos = new Vector3(pkt.PosXmm * 0.001f, pkt.PosYmm * 0.001f, pkt.PosZmm * 0.001f);
            Vector3 newVel = new Vector3(pkt.VelXcm * 0.01f, pkt.VelYcm * 0.01f, pkt.VelZcm * 0.01f);
            Quaternion newRot = Quaternion.Euler(pkt.PitchDeg10 * 0.1f, pkt.YawDeg10 * 0.1f, pkt.RollDeg10 * 0.1f);
            bool needSnap = !hasRemoteState || (Transform.position - newPos).sqrMagnitude > 81f;

            remotePos = newPos;
            remoteVel = newVel;
            remoteRot = newRot;
            remoteYawRateDeg = pkt.YawRateDeg10 * 0.1f;
            remoteSteerAngle = pkt.SteerDeg10 * 0.1f;
            remoteFlags = pkt.Flags;
            remotePacketAge = 0f;
            remoteSpeedAbs = newVel.magnitude;
            remoteSignedSpeed = Vector3.Dot(newVel, newRot * Vector3.forward);
            NitroActive = (remoteFlags & 1) != 0;
            hasRemoteState = true;

            if (needSnap)
            {
                Transform.SetPositionAndRotation(remotePos, remoteRot);
                if (Rigidbody != null)
                {
                    Rigidbody.position = remotePos;
                    Rigidbody.rotation = remoteRot;
                }
            }
        }

        public void ApplyRemoteTarget(Vector3 pos, float yawDeg, float signedSpeed, float steerDeg)
        {
            if (isLocalDriven || Transform == null) return;
            if (controlMode != VehicleControlMode.RemoteDriven)
                SetControlMode(VehicleControlMode.RemoteDriven);
            // 若 28Hz 实时同步流活跃，不让 4Hz 姿态心跳回退覆盖
            if (hasRemoteState && remotePacketAge <= 0.35f) return;

            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            bool needSnap = !hasRemoteState || (Transform.position - pos).sqrMagnitude > 81f;
            remotePos = pos;
            remoteRot = rot;
            remoteVel = rot * Vector3.forward * signedSpeed;
            remoteYawRateDeg = 0f;
            remoteSteerAngle = steerDeg;
            remoteSignedSpeed = signedSpeed;
            remoteSpeedAbs = Mathf.Abs(signedSpeed);
            remotePacketAge = 0f;
            hasRemoteState = true;
            if (needSnap)
            {
                Transform.SetPositionAndRotation(remotePos, remoteRot);
                if (Rigidbody != null)
                {
                    Rigidbody.position = remotePos;
                    Rigidbody.rotation = remoteRot;
                }
            }
        }

        public void ReleaseRemoteDriver()
        {
            if (isLocalDriven) return;
            OccupiedByPlayerId = 0;
            SetControlMode(VehicleControlMode.Parked);
            UpdateHeadlights(false, 0.1f);
        }

        public void TickRemoteOrParkedVisuals(float deltaTime, float nightGlow)
        {
            if (isLocalDriven || Transform == null) return;
            float dt = Mathf.Clamp(deltaTime, 0f, 0.1f);

            if (OccupiedByPlayerId > 0)
            {
                if (controlMode != VehicleControlMode.RemoteDriven)
                    SetControlMode(VehicleControlMode.RemoteDriven);
                if (hasRemoteState)
                {
                    remotePacketAge += dt;
                    float extrapFactor = Mathf.Clamp01(1f - remotePacketAge / 0.35f);
                    remotePos += remoteVel * (dt * extrapFactor);
                    remoteRot = Quaternion.Euler(0f, remoteYawRateDeg * dt * extrapFactor, 0f) * remoteRot;

                    float k = 1f - Mathf.Exp(-18f * dt);
                    Vector3 nextPos = Vector3.Lerp(Transform.position, remotePos, k);
                    Quaternion nextRot = Quaternion.Slerp(Transform.rotation, remoteRot, k);
                    if (Rigidbody != null && Rigidbody.isKinematic)
                    {
                        Rigidbody.MovePosition(nextPos);
                        Rigidbody.MoveRotation(nextRot);
                    }
                    Transform.SetPositionAndRotation(nextPos, nextRot);

                    float signedFwd = Vector3.Dot(remoteVel, Transform.forward);
                    remoteSignedSpeed = signedFwd;
                    remoteSpeedAbs = remoteVel.magnitude;
                    remoteWheelSpin += (signedFwd / 0.42f) * dt * Mathf.Rad2Deg;
                    for (int w = 0; w < 4; w++)
                    {
                        if (wheelPivots[w] == null) continue;
                        float sy = w < 2 ? remoteSteerAngle : 0f;
                        wheelPivots[w].localRotation = Quaternion.Euler(remoteWheelSpin, sy, 0f);
                    }

                    bool remoteNitro = (remoteFlags & 1) != 0;
                    NitroActive = remoteNitro;
                    if (remoteNitro)
                    {
                        remoteNitroFxTimer -= dt;
                        if (remoteNitroFxTimer <= 0f)
                        {
                            remoteNitroFxTimer = 0.025f;
                            for (int i = 0; i < exhaustFlames.Length; i++)
                                if (exhaustFlames[i] != null) exhaustFlames[i].Emit(2);
                        }
                    }

                    UpdateRemoteSpatialAudio();
                }
                UpdateHeadlights(nightGlow > 0.22f, dt);
                return;
            }

            // 未被占用的停放车辆：保持驻车制动并具备真实物理滑移，落水/出界或被撞偏后闲置 8 秒自动回库
            if (controlMode != VehicleControlMode.Parked)
                SetControlMode(VehicleControlMode.Parked);
            if (Evp != null)
            {
                Evp.throttleInput = 0f;
                Evp.steerInput = 0f;
                Evp.brakeInput = 1f;
                Evp.handbrakeInput = 1f;
            }
            Vector3 p = Transform.position;
            bool outOfBounds = p.y < -0.5f || p.x < -115.2f || p.x > -24.8f || p.z < 28.8f || p.z > 95.2f;
            if (outOfBounds)
            {
                parkedIdleTimer = 0f;
                ResetToParkBay();
            }
            else if (Rigidbody != null)
            {
                bool displaced = (p - ParkPosition).sqrMagnitude > 2.25f;
                bool slow = Rigidbody.velocity.sqrMagnitude < 0.20f;
                if (displaced && slow)
                {
                    parkedIdleTimer += dt;
                    if (parkedIdleTimer >= 8f)
                    {
                        parkedIdleTimer = 0f;
                        ResetToParkBay();
                    }
                }
                else
                {
                    parkedIdleTimer = 0f;
                }
            }
            UpdateHeadlights(false, dt);
        }

        void UpdateRemoteSpatialAudio()
        {
            float volScale = PartySettings.SfxVolume;
            bool canHear = volScale > 0.01f;
            if (engineSrc != null)
            {
                if (canHear && engineSrc.clip != null)
                {
                    engineSrc.mute = false;
                    if (!engineSrc.isPlaying) engineSrc.Play();
                    float spd01 = Mathf.Clamp01(remoteSpeedAbs / Mathf.Max(1f, Spec.MaxSpeedForward));
                    engineSrc.volume = Mathf.Lerp(0.14f, 0.38f, spd01) * volScale;
                    engineSrc.pitch = Mathf.Lerp(0.75f, 1.85f, spd01) + (NitroActive ? 0.24f : 0f);
                }
                else if (engineSrc.isPlaying)
                {
                    engineSrc.Stop();
                }
            }
            if (skidSrc != null)
            {
                bool remoteDrift = (remoteFlags & 4) != 0 && remoteSpeedAbs > 2.5f;
                if (canHear && remoteDrift && skidSrc.clip != null)
                {
                    skidSrc.mute = false;
                    if (!skidSrc.isPlaying) skidSrc.Play();
                    skidSrc.volume = Mathf.Clamp01(remoteSpeedAbs / 18f) * 0.36f * volScale;
                }
                else if (skidSrc.isPlaying)
                {
                    skidSrc.Stop();
                }
            }
        }

        public void ResetToParkBay()
        {
            OccupiedByPlayerId = 0;
            Nitro = 1f;
            parkedIdleTimer = 0f;
            SetControlMode(VehicleControlMode.Parked);
            ResetToTrack(ParkPosition, ParkYaw);
            if (Evp != null)
            {
                Evp.brakeInput = 1f;
                Evp.handbrakeInput = 1f;
            }
            UpdateHeadlights(false, 0.1f);
        }

        static short ClampShort(int v) => (short)Mathf.Clamp(v, short.MinValue, short.MaxValue);
        static float NormalizeSignedAngle(float deg) => Mathf.DeltaAngle(0f, deg);

        void UpdateHeadlights(bool on, float deltaTime)
        {
            for (int i = 0; i < headLights.Length; i++)
            {
                if (headLights[i] != null && headLights[i].enabled != on)
                    headLights[i].enabled = on;
            }
            for (int i = 0; i < headLightVisuals.Length; i++)
            {
                if (headLightVisuals[i] != null && headLightVisuals[i].activeSelf != on)
                    headLightVisuals[i].SetActive(on);
            }
        }

        public Vector3 DriverSeatWorldPos => Transform != null ? Transform.TransformPoint(DriverSeatLocalPos) : ParkPosition;
        public Vector3 FirstPersonCamWorldPos => Transform != null ? Transform.TransformPoint(FirstPersonCamLocalPos) : ParkPosition + Vector3.up * 1.4f;
        public Vector3 ExitDoorWorldPos
        {
            get
            {
                if (Transform == null) return ParkPosition;
                Vector3 wp = Transform.TransformPoint(ExitDoorLocalPos);
                wp.x = Mathf.Clamp(wp.x, -114f, -26f);
                wp.z = Mathf.Clamp(wp.z, 30f, 94f);
                wp.y = 0f;
                return wp;
            }
        }

        static void DetachAndDestroyGameObject(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            go.transform.SetParent(null, false);
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static T FindDeepComponent<T>(Transform root, string name) where T : Component
        {
            Transform tr = FindDeep(root, name);
            return tr != null ? tr.GetComponent<T>() : null;
        }

        public static Bounds MeasureBounds(Transform root)
        {
            Bounds total = default;
            bool any = false;

            void EncapsulateTransformedBounds(Transform tr, Bounds localBounds)
            {
                Vector3 c = localBounds.center;
                Vector3 e = localBounds.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 wp = tr.TransformPoint(new Vector3(c.x + e.x * ix, c.y + e.y * iy, c.z + e.z * iz));
                    if (!any) { total = new Bounds(wp, Vector3.zero); any = true; }
                    else total.Encapsulate(wp);
                }
            }

            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.gameObject.activeSelf || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                EncapsulateTransformedBounds(mf.transform, mf.sharedMesh.bounds);
            }
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.gameObject.activeSelf || !smr.enabled || smr.sharedMesh == null) continue;
                Transform space = smr.rootBone != null ? smr.rootBone : smr.transform;
                EncapsulateTransformedBounds(space, smr.localBounds);
            }
            if (!any)
            {
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled) continue;
                    Bounds b = r.bounds;
                    if (!any) { total = b; any = true; }
                    else total.Encapsulate(b);
                }
            }
            return total;
        }
    }
}
