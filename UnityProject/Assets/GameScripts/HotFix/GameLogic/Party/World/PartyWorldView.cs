using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 表现层：把本地那份逻辑世界画出来。只读逻辑状态，不做任何会影响逻辑的事。
    /// 场景按 PartyLevel 的同一份数据搭建，所以看到的地形和逻辑里的碰撞一定对得上。
    /// 本文件只放核心状态、公开 API 和渲染主循环；场景搭建、角色、道具、装饰、事件、镜头
    /// 分别在 PartyWorldView.WorldBuilder / ActorView / PropView / DecorView / Events / Camera 里。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        sealed class Actor
        {
            public int Id;
            public Transform Root;
            public Transform Model;
            public Animation Animation;
            public Animator Humanoid;
            public SkinnedMeshRenderer FaceRenderer;
            public string FaceExpression = "default";
            public int LookIndex;
            public string UpperClip;
            public float UpperWeight;
            public float DashTilt;
            public float FlipTimer;
            public float FlipDuration;
            public Transform TeamRing;
            public InterpolatedVector3 Position;
            public Quaternion Facing = Quaternion.identity;
            public string Clip;
            public float Squash;
            public float Spin;
            public float StepTimer;
            public bool Seen;
            public bool IsPlayer;
            public bool IsBall;
            public Vector3 LastShown;
            public Transform Shadow;
            public int Appearance;
            public Color? CustomSkinColor;
            public float PrevVelY, Freeze, ScrapeTimer;
            public float AnimSpeed = 1f;
            public float MoveBlend;
            public bool PrevGrounded = true;
            public TrailRenderer DashTrail;
            public float SwimTilt;
            public float WaterRippleTimer;
            public PartyHeadLookAt HeadLook;
            public float GreetCooldown;
        }

        readonly PartyClient client;
        public PartyClient Client => client;
        readonly PartySim sim;
        readonly PartyCatalog assets;
        /// <summary>资源目录只读暴露给 HUD/名牌层取贴图；写入和实例化仍由世界层统一负责。</summary>
        public PartyCatalog Assets => assets;
        readonly Transform root;
        readonly PartyFx fx;
        readonly Dictionary<int, Actor> actors = new Dictionary<int, Actor>();
        readonly Dictionary<int, Transform> coins = new Dictionary<int, Transform>();
        readonly List<Transform> platforms = new List<Transform>();
        readonly List<InterpolatedVector3> platformPositions = new List<InterpolatedVector3>();
        readonly List<Transform> springs = new List<Transform>();
        readonly List<Transform> balloons = new List<Transform>();
        readonly List<float> balloonBaseY = new List<float>();
        readonly List<Transform> swayers = new List<Transform>();
        readonly List<Vector2> swayState = new List<Vector2>();
        readonly List<Transform> treeModels = new List<Transform>();
        readonly List<Vector3> treeBaseScales = new List<Vector3>();

        void TrackBalloon(Transform t)
        {
            if (t == null) return;
            balloons.Add(t);
            balloonBaseY.Add(t.localPosition.y);
        }

        void TrackTree(Transform t)
        {
            if (t == null) return;
            treeModels.Add(t);
            treeBaseScales.Add(t.localScale);
        }
        readonly List<Transform> rollers = new List<Transform>();
        readonly List<Transform> springHalos = new List<Transform>();
        readonly List<ScenePropSpot> dynamicProps = new List<ScenePropSpot>();
        readonly Dictionary<string, float> staticRewardCooldowns = new Dictionary<string, float>();
        struct WishCoinArc
        {
            public Transform Coin;
            public Vector3 Start;
            public Vector3 End;
            public float Timer;
            public float Duration;
        }
        readonly List<WishCoinArc> wishCoinArcs = new List<WishCoinArc>();
        Material conveyorMaterial;
        float conveyorSpeed;
        float skyRotation;
        readonly float[] springKick;
        readonly List<int> scratch = new List<int>();
        readonly System.Random decorRandom = new System.Random(7);
        Transform marker, interactBeacon;
        ParkPolyline slidePolyline, waterSlidePolyline;
        Material interactBeaconMat;
        Transform crownVisual, crownRing, turfBoardRoot;
        readonly Transform[] turfTiles = new Transform[PartySim.TurfCount];
        readonly Material[] turfTileMats = new Material[PartySim.TurfCount];
        readonly float[] turfBounce = new float[PartySim.TurfCount];
        Material crownRingMat;
        int highlightedPropIndex = -1;
        sealed class ActorToyState
        {
            public Transform Prop;
            public float PropTimer;
            public float BubbleTimer;
            public float BubbleEmitTick;
        }
        readonly Dictionary<int, ActorToyState> actorToys = new Dictionary<int, ActorToyState>();
        readonly List<int> toyScratchIds = new List<int>();
        public InteractOption CurrentInteract { get; private set; }
        public PartyFx Fx => fx;
        public bool WardrobeCameraActive { get; set; }
        public float WardrobeTurnYaw { get; set; } = 18f;
        public int? WardrobePreviewAppearance { get; set; }

        public void FaceCameraToPlayerFront()
        {
            if (actors.TryGetValue(client.PlayerId, out Actor mine))
                WardrobeTurnYaw = mine.Facing.eulerAngles.y + 180f;
        }
        Vector3 localLead;
        float leadBoost, beepTimer;
        bool hadInput;
        int lastCountdownSecond = -1;
        readonly int[] platformDirection = new int[16];
        bool snapNext = true;
        bool disposed;

        public PartyWorldView(PartyClient client, PartyCatalog assets)
        {
            this.client = client;
            this.assets = assets;
            sim = client.Sim;
            root = new GameObject("PartyIsland World").transform;
            springKick = new float[PartyLevel.Springs.Length];

            BuildEnvironment();
            BuildPark();
            BuildArchipelago();
            fx = new PartyFx(root, assets);

            Audio = new PartyAudio(root, assets);
            BuildWeather();
            BuildNightLights();
            BuildLivingWorld();
            BuildInteractBeacon();
            Rig = new PartyCameraRig();

            var cameraObject = new GameObject("Party Camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(root, false);
            Camera = cameraObject.AddComponent<Camera>();
            Camera.fieldOfView = 50f;
            Camera.nearClipPlane = 0.3f;
            Camera.farClipPlane = 650f;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = new Color(0.55f, 0.8f, 0.98f);
            cameraObject.AddComponent<AudioListener>();
            PostProcess = cameraObject.AddComponent<PartyPostProcessEffect>();
            PostProcess.Init(assets.GetMaterial("post_process"));
            Camera.transform.position = new Vector3(0f, 16f, -22f);
            Camera.transform.rotation = Quaternion.Euler(35f, 0f, 0f);

            client.Sync.OnFrameApplied += _ => Capture();
            client.Sync.OnSnapshotLoaded += () => snapNext = true;
            client.OnPetAction += HandleNetworkPetAction;
            client.OnVehicleState += HandleRemoteVehicleState;
            client.OnVehicleImpact += HandleRemoteVehicleImpact;
        }

        /// <summary>玩家主色（8 种）。角色配饰、名字牌、玩家列表、计分板都用同一个颜色。</summary>
        public static readonly Color[] PlayerColors =
        {
            new Color(1f, 0.42f, 0.5f), new Color(1f, 0.65f, 0.24f), new Color(1f, 0.82f, 0.24f), new Color(0.37f, 0.85f, 0.42f),
            new Color(0.31f, 0.82f, 0.77f), new Color(0.31f, 0.61f, 1f), new Color(0.65f, 0.48f, 1f), new Color(1f, 0.54f, 0.82f)
        };

        public static Color ColorOf(int playerId) => PlayerColors[(playerId - 1 + PlayerColors.Length * 1000) % PlayerColors.Length];

        Material ColorMaterial(Color color)
        {
            var material = new Material(assets.GetMaterial("white")) { color = color };
            return material;
        }

        public Camera Camera { get; }
        public PartyPostProcessEffect PostProcess { get; }
        public Transform Root => root;
        readonly List<Material> foliageWindMaterials = new List<Material>();

        void ApplyFoliageWind(Transform target, float swayAmp = 0.085f, float swaySpeed = 1.65f)
        {
            if (target == null) return;
            Material windTemplate = assets.GetMaterial("foliage_wind");
            if (windTemplate == null || windTemplate.shader == null) return;
            Shader windShader = windTemplate.shader;

            Bounds total = default;
            bool hasBounds = false;
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (!hasBounds) { total = r.bounds; hasBounds = true; }
                else total.Encapsulate(r.bounds);
            }
            if (!hasBounds) return;
            float baseY = total.min.y;
            float topY = Mathf.Max(baseY + 0.3f, total.max.y);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null || src.renderQueue >= 2400 || src.IsKeywordEnabled("_ALPHATEST_ON") || src.IsKeywordEnabled("_ALPHABLEND_ON")) continue;
                    var windMat = new Material(windShader);
                    if (src.HasProperty("_MainTex") && src.mainTexture != null)
                    {
                        windMat.mainTexture = src.mainTexture;
                        windMat.mainTextureScale = src.mainTextureScale;
                        windMat.mainTextureOffset = src.mainTextureOffset;
                    }
                    if (src.HasProperty("_Color")) windMat.color = src.color;
                    windMat.SetFloat("_SwayAmp", swayAmp);
                    windMat.SetFloat("_SwaySpeed", swaySpeed);
                    windMat.SetFloat("_SwayBaseY", baseY);
                    windMat.SetFloat("_SwayTopY", topY);
                    foliageWindMaterials.Add(windMat);
                    mats[m] = windMat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
        /// <summary>场景重载/外部销毁后根节点会死掉（Unity fake-null），这时不得再 Render。</summary>
        public bool Alive => !disposed && root != null;
        public int ActorCount => actors.Count;
        public int CoinCount => coins.Count;
        /// <summary>不为空时相机固定在这个位置看向 OverviewTarget（用于全景展示）。</summary>
        public Vector3? OverviewPosition;
        public Vector3 OverviewTarget;
        /// <summary>声音总开关（0 静音，1 正常）。登录前的预览画面设为 0。</summary>
        public float SoundVolume { get => Audio.Master; set => Audio.Master = value; }
        /// <summary>不播放世界里的音效（登录前的预览画面用，音乐和界面音照常）。</summary>
        public bool MuteWorld;
        public PartyAudio Audio { get; }
        public PartyCameraRig Rig { get; }
        public PartyAerialCamera Aerial { get; } = new PartyAerialCamera();
        public PartyRidePov RidePov { get; } = new PartyRidePov();
        float rideWindTimer;

        void RestoreRidePovCameraDefaults()
        {
            if (Camera != null)
            {
                Camera.nearClipPlane = 0.25f;
                Camera.farClipPlane = 650f;
            }
            if (Weather != null) Weather.FogDistanceScale = 1f;
            PartySettings.ApplyQuality();
        }

        public bool ToggleRideFirstPerson()
        {
            if (VehicleDriveActive) return ToggleVehicleFirstPerson();
            if (sim == null || client == null) return false;
            PartyPlayer me = sim.GetPlayer(client.PlayerId);
            if (me == null || me.State != PartyPlayerState.Riding || !PartyRidePov.SupportsFirstPerson(me.Ride.Kind))
                return false;
            Vector3 pos = Camera != null ? Camera.transform.position : Vector3.zero;
            Quaternion rot = Camera != null ? Camera.transform.rotation : Quaternion.identity;
            bool next = RidePov.Toggle(me.Ride.Kind, pos, rot);
            if (!next)
            {
                RestoreRidePovCameraDefaults();
                if (Camera != null) Rig.BlendFrom(pos, rot, 0.42f);
            }
            PlayUi("click");
            return true;
        }

        public void SetAerialMode(bool active)
        {
            if (active == Aerial.Active) return;
            if (active)
            {
                Vector3 center = TryGetActorPosition(client.PlayerId, out Vector3 mine) ? mine : Vector3.zero;
                Aerial.Enter(Camera, center);
            }
            else
            {
                Aerial.Exit(Camera, Rig);
                Camera.farClipPlane = 650f;
                if (Weather != null) Weather.FogDistanceScale = 1f;
                PartySettings.ApplyQuality();
            }
        }
        /// <summary>这一帧发生的逻辑事件（带世界坐标），界面用它做飘字、表情符号等。</summary>
        public System.Action<PartyEvent, Vector3> OnEvent;
        /// <summary>本地玩家当前的操控意图（世界方向，长度 0~1）和是否在跑。只用于让自己的角色“表现先行”，不影响逻辑。</summary>
        public Vector2 LocalMoveHint;
        public bool LocalSprintHint;
        /// <summary>界面正在占用鼠标（打字、开着菜单）时为 true，这时不响应镜头操作。</summary>
        public bool CameraInputBlocked;
        /// <summary>本地输入设备（键鼠或触屏），在 UpdateCamera 时把镜头增量交给相机。</summary>
        public IPartyInput InputDevice;

        public Color ColorFor(int playerId) => PlayerColors[Mathf.Abs(client.ColorOf(playerId)) % PlayerColors.Length];

        public bool TryGetHeadPosition(int id, out Vector3 position)
        {
            if (IsPlayerDriving(id, out PartyVehicleController drvCtrl) && drvCtrl != null && drvCtrl.Transform != null)
            {
                position = drvCtrl.Transform.position + Vector3.up * (drvCtrl.RoofHeight + 0.55f);
                return true;
            }
            if (actors.TryGetValue(id, out Actor actor))
            {
                FixBody body = sim != null ? sim.Physics.GetBody(id) : null;
                float offset = (body != null && body.Carrying != 0) ? 1.88f : 1.28f;
                position = actor.Root.position + Vector3.up * offset;
                return true;
            }
            position = default;
            return false;
        }

        public bool TryGetActorPosition(int id, out Vector3 position)
        {
            if (IsPlayerDriving(id, out PartyVehicleController dv) && dv != null && dv.Transform != null)
            {
                position = dv.Transform.position;
                return true;
            }
            bool found = actors.TryGetValue(id, out Actor actor);
            position = found ? actor.Root.position : default;
            return found;
        }

        public bool TryGetLocalActorPosition(out Vector3 position)
        {
            if (client != null) return TryGetActorPosition(client.PlayerId, out position);
            position = default;
            return false;
        }

        public void Render(float alpha, float deltaTime)
        {
            RenderPark(alpha, deltaTime);
            RenderActors(alpha, deltaTime);
            RenderPets(deltaTime);
            RenderProps(alpha, deltaTime);
            renderAlpha = alpha;
            RenderDecor(deltaTime);
            UpdatePropBounces(deltaTime);
            UpdateToyTrails(deltaTime);
            UpdateLivingWorld(deltaTime);
            UpdateRainbowPiano(deltaTime);
            UpdateDrivingIsland(deltaTime, PartyHud.Current);
            UpdateCamera(deltaTime);
            UpdateHomeMode(deltaTime);
            UpdateParkOcclusion(deltaTime);
            RenderWeather(alpha, deltaTime);
            UpdateNightLights(deltaTime);
            UpdateInteractables(deltaTime);
            fx?.Tick();
        }

        void BuildInteractBeacon()
        {
            GameObject go = MeshObject("interact-beacon", ParkMeshes.RoundedBox(new Vector3(0.24f, 0.24f, 0.24f), 0.05f), Vector3.down * 50f, "gold", false);
            interactBeacon = go.transform;
            var r = go.GetComponent<Renderer>();
            interactBeaconMat = new Material(assets.GetMaterial("night_glow") ?? assets.GetMaterial("gold") ?? assets.GetMaterial("white"));
            r.sharedMaterial = interactBeaconMat;
            interactBeacon.localRotation = Quaternion.Euler(45f, 0f, 45f);
            interactBeacon.gameObject.SetActive(false);
        }

        static Color BeaconColorFor(InteractKind kind)
        {
            switch (kind)
            {
                case InteractKind.PropArcade:
                case InteractKind.PropChest:
                case InteractKind.HomeMailbox:
                case InteractKind.PropMallShop:
                case InteractKind.PropMallSell:
                case InteractKind.PropFountainWish:
                case InteractKind.PropVending:
                case InteractKind.PropTicketOffice:
                case InteractKind.PropLighthouse:
                case InteractKind.PropPianoGuide:
                case InteractKind.PropArenaMode:
                    return new Color(1.00f, 0.84f, 0.24f); // 金黄：宝箱/商场/街机/心愿/许愿池/彩虹钢琴/竞技场玩法牌
                case InteractKind.PropHarvestFlower:
                case InteractKind.PropHarvestMushroom:
                case InteractKind.PropHarvestShell:
                case InteractKind.PropHarvestGem:
                case InteractKind.PropHarvestTree:
                case InteractKind.PropHomeSign:
                case InteractKind.PropHomeFurniture:
                    return new Color(0.38f, 0.92f, 0.56f); // 薄荷绿：采集与家园装修
                case InteractKind.PropWardrobeMirror:
                case InteractKind.PropPetHouse:
                case InteractKind.PetCompanion:
                case InteractKind.YardPetCompanion:
                case InteractKind.PropBalloon:
                    return new Color(1.00f, 0.48f, 0.74f); // 蜜桃粉：换装与萌宠
                default:
                    return new Color(0.36f, 0.78f, 1.00f); // 晴空蓝：休息坐姿/热气球/帆船/路灯
            }
        }

        void UpdateInteractables(float deltaTime)
        {
            if (OverviewPosition.HasValue || Aerial.Active || WardrobeCameraActive || PetCameraActive || HomeCameraActive || MuteWorld)
            {
                CurrentInteract = default;
                ClearTargetPropHighlight();
                if (interactBeacon != null && interactBeacon.gameObject.activeSelf) interactBeacon.gameObject.SetActive(false);
                return;
            }
            CurrentInteract = PartyInteractables.Evaluate(client, this);
            int targetIdx = CurrentInteract.Valid && CurrentInteract.PropToken > 0 ? CurrentInteract.PropToken - 1 : -1;
            if (highlightedPropIndex != targetIdx)
            {
                ClearTargetPropHighlight();
                highlightedPropIndex = targetIdx;
            }
            if (highlightedPropIndex >= 0 && highlightedPropIndex < dynamicProps.Count)
            {
                ScenePropSpot hs = dynamicProps[highlightedPropIndex];
                if (hs.Visual != null && hs.Visual.gameObject.activeSelf && hs.BounceTimer <= 0f && (!hs.HideOnCooldown || Time.time >= hs.NextRewardTime))
                {
                    float breath = 1f + Mathf.Sin(Time.time * 5.2f) * 0.032f;
                    hs.Visual.localScale = hs.BaseScale * breath;
                }
            }
            if (interactBeacon != null)
            {
                bool show = CurrentInteract.Valid && CurrentInteract.Kind != InteractKind.PetCompanion && CurrentInteract.Kind != InteractKind.LockstepStandUp
                    && CurrentInteract.Kind != InteractKind.VehicleExit && !VehicleDriveActive && !HomeSitActive && !BalloonRideActive && !RidePov.Active;
                if (interactBeacon.gameObject.activeSelf != show) interactBeacon.gameObject.SetActive(show);
                if (show)
                {
                    if (interactBeaconMat != null)
                    {
                        Color bc = BeaconColorFor(CurrentInteract.Kind);
                        if (interactBeaconMat.HasProperty("_Glow"))
                        {
                            interactBeaconMat.SetColor("_Color", bc);
                            interactBeaconMat.SetColor("_GlowColor", bc);
                            interactBeaconMat.SetFloat("_Glow", 0.22f);
                            interactBeaconMat.SetFloat("_Boost", 1.05f);
                        }
                        else
                        {
                            interactBeaconMat.color = bc;
                        }
                    }
                    float bob = Mathf.Sin(Time.time * 4.2f) * 0.06f;
                    interactBeacon.position = CurrentInteract.WorldPos + Vector3.up * (0.26f + bob);
                    interactBeacon.Rotate(0f, 110f * deltaTime, 0f, Space.World);
                }
            }
        }

        void ClearTargetPropHighlight()
        {
            if (highlightedPropIndex >= 0 && highlightedPropIndex < dynamicProps.Count)
            {
                ScenePropSpot old = dynamicProps[highlightedPropIndex];
                if (old.Visual != null && old.Visual.gameObject.activeSelf && old.BounceTimer <= 0f && (!old.HideOnCooldown || Time.time >= old.NextRewardTime))
                    old.Visual.localScale = old.BaseScale;
            }
            highlightedPropIndex = -1;
        }

        static bool IsHarvestableKind(InteractKind kind)
        {
            return kind == InteractKind.PropHarvestFlower || kind == InteractKind.PropHarvestMushroom ||
                   kind == InteractKind.PropHarvestShell || kind == InteractKind.PropHarvestGem;
        }

        public void RegisterInteractiveProp(InteractKind kind, string verb, string name, Vector3 pos, Transform visual = null, float radius = 2.6f, float beaconHeight = 1.45f, int param = 0, bool minor = false, float seatYaw = float.NaN, bool hasSolidCollider = false)
        {
            bool harvest = IsHarvestableKind(kind);
            dynamicProps.Add(new ScenePropSpot
            {
                Kind = kind,
                Verb = verb,
                Name = name,
                Pos = pos,
                Radius = radius,
                BeaconHeight = beaconHeight,
                Param = param,
                Minor = minor,
                Visual = visual,
                BaseScale = visual != null ? visual.localScale : Vector3.one,
                BaseRot = visual != null ? visual.localRotation : Quaternion.identity,
                BounceTimer = 0f,
                NextRewardTime = 0f,
                HideOnCooldown = harvest && !hasSolidCollider,
                DimOnCooldown = harvest && hasSolidCollider,
                SeatYaw = float.IsNaN(seatYaw) ? (visual != null ? visual.eulerAngles.y : 0f) : seatYaw
            });
        }

        public int InteractivePropCount => dynamicProps.Count;

        public ScenePropSpot GetInteractiveProp(int index) => dynamicProps[index];

        public bool IsPropCoolingDown(int index) => index >= 0 && index < dynamicProps.Count && Time.time < dynamicProps[index].NextRewardTime;

        public float GetPropCooldownRemaining(int index) => (index >= 0 && index < dynamicProps.Count) ? Mathf.Max(0f, dynamicProps[index].NextRewardTime - Time.time) : 0f;

        public void TriggerPropVisual(int index)
        {
            if (index < 0 || index >= dynamicProps.Count) return;
            ScenePropSpot spot = dynamicProps[index];
            spot.BounceTimer = 0.42f;
            dynamicProps[index] = spot;
        }

        public void TriggerBoatRock(int index)
        {
            if (index < 0 || index >= dynamicProps.Count) return;
            ScenePropSpot spot = dynamicProps[index];
            spot.RockTimer = 1.6f;
            dynamicProps[index] = spot;
        }

        public void MarkChestOpened(int index)
        {
            if (index < 0 || index >= dynamicProps.Count) return;
            ScenePropSpot spot = dynamicProps[index];
            spot.ChestOpened = true;
            dynamicProps[index] = spot;
        }

        public bool TryConsumePropReward(int index, float cooldownSec)
        {
            if (index < 0 || index >= dynamicProps.Count) return false;
            ScenePropSpot spot = dynamicProps[index];
            if (Time.time < spot.NextRewardTime) return false;
            spot.NextRewardTime = Time.time + cooldownSec;
            dynamicProps[index] = spot;
            return true;
        }

        public bool TryConsumeStaticReward(string key, float cooldownSec)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (staticRewardCooldowns.TryGetValue(key, out float readyAt) && Time.time < readyAt) return false;
            staticRewardCooldowns[key] = Time.time + cooldownSec;
            return true;
        }

        public void PlayWishingCoinArc(Vector3 fountainPos, int actorId = -1)
        {
            int targetActorId = actorId >= 0 ? actorId : (client != null ? client.PlayerId : -1);
            Vector3 fromPos = (targetActorId >= 0 && TryGetActorPosition(targetActorId, out Vector3 p)) ? p + Vector3.up * 1.05f : fountainPos + new Vector3(0f, 1.1f, -1.8f);
            GameObject coin = MeshObject("wish-coin-arc", ParkMeshes.RoundedBox(new Vector3(0.24f, 0.24f, 0.08f), 0.04f), fromPos, "gold", false);
            wishCoinArcs.Add(new WishCoinArc
            {
                Coin = coin.transform,
                Start = fromPos,
                End = fountainPos + Vector3.up * 0.42f,
                Timer = 0f,
                Duration = 0.52f
            });
        }

        public void SendWorldAction(int actionKind, int param, Vector3 pos)
        {
            client?.SendWorldAction(actionKind, param, Mathf.RoundToInt(pos.x * 1000f), Mathf.RoundToInt(pos.y * 1000f), Mathf.RoundToInt(pos.z * 1000f));
        }

        public void PlayShopItemWorldEffect(ShopItemDef def, PartyHud hud)
        {
            if (!TryGetLocalActorPosition(out Vector3 pos)) return;
            if (def.Category == ShopCategory.PetTreats)
            {
                hud?.TriggerPetAction(PartyPet.ActionFeed);
                PartySettings.RecordQuestProgress(3, 1);
                return;
            }
            PlayShopItemVisualForActor(client.PlayerId, def, pos, true);
            SendWorldAction(PartyWorldActionKind.ShopToy, def.Id, pos);
            hud?.SubmitEmote(1);
        }

        public void HandleRemoteWorldAction(int fromId, int actionKind, int param, Vector3 pos)
        {
            switch (actionKind)
            {
                case PartyWorldActionKind.ShopToy:
                    if (PartyShop.TryGetItem(param, out ShopItemDef def))
                        PlayShopItemVisualForActor(fromId, def, pos, false);
                    break;
                case PartyWorldActionKind.LampSet:
                    SetLampNear(pos, param != 0);
                    if (param != 0) fx?.Respawn(pos + Vector3.up * 2.2f);
                    Play("click", pos, 0.55f, fromId);
                    break;
                case PartyWorldActionKind.PianoFinish:
                    fx?.SkyFirework(pos + Vector3.up * 0.6f);
                    fx?.Confetti(pos + Vector3.up * 1.1f);
                    Play("go", pos, 0.8f, fromId);
                    break;
                case PartyWorldActionKind.PropFx:
                    HandleRemotePropFx(fromId, (InteractKind)param, pos);
                    break;
                case PartyWorldActionKind.CarHorn:
                    Play("car_hit", pos, 0.65f, param);
                    break;
            }
        }

        void HandleRemotePropFx(int fromId, InteractKind kind, Vector3 pos)
        {
            TriggerPropBounceNear(pos, kind);
            switch (kind)
            {
                case InteractKind.PropLighthouse:
                    PulseLighthouseBeacon();
                    fx?.Respawn(pos + Vector3.up * 3.1f);
                    Play("start", pos, 0.7f, fromId);
                    break;
                case InteractKind.PropFountainWish:
                    PlayWishingCoinArc(pos, fromId);
                    Play("coin", pos, 0.7f, fromId);
                    break;
                case InteractKind.PropBoat:
                    fx?.WaterSplash(pos + Vector3.down * 0.1f, 14);
                    Play("start", pos, 0.7f, fromId);
                    break;
                case InteractKind.PropChest:
                    fx?.Coin(pos + Vector3.up * 0.4f);
                    fx?.Confetti(pos + Vector3.up * 0.4f);
                    Play("coin", pos, 0.7f, fromId);
                    break;
                case InteractKind.PropHarvestShell:
                    fx?.WaterSplash(pos + Vector3.up * 0.2f, 8);
                    Play("coin", pos, 0.65f, fromId);
                    break;
                case InteractKind.PropHarvestFlower:
                    fx?.Hearts(pos + Vector3.up * 0.25f, 6);
                    Play("coin", pos, 0.65f, fromId);
                    break;
                case InteractKind.PropHarvestGem:
                case InteractKind.PropHarvestTree:
                case InteractKind.PropTrash:
                case InteractKind.PropBarrel:
                case InteractKind.PropTicketOffice:
                    fx?.Coin(pos + Vector3.up * 0.35f);
                    Play("coin", pos, 0.65f, fromId);
                    break;
                case InteractKind.YardPetCompanion:
                    TriggerYardPetBounceNear(pos);
                    Play("pet_coo", pos, 0.7f, fromId);
                    break;
                case InteractKind.PropHomeFurniture:
                    if (!MuteWorld && (TryGetActorPosition(fromId, out Vector3 ap) || pos.sqrMagnitude > 0.01f))
                    {
                        fx?.DressUpMagic(pos + Vector3.up * 0.65f);
                        TriggerHomePetNook(pos, fromId);
                        Play("park_item_pop", pos, 0.65f, fromId);
                    }
                    break;
                default:
                    fx?.Confetti(pos + Vector3.up * 0.35f);
                    Play("start", pos, 0.6f, fromId);
                    break;
            }
        }

        void TriggerPropBounceNear(Vector3 pos, InteractKind kind)
        {
            int bestIdx = -1;
            float bestDistSq = 2.8f * 2.8f;
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                ScenePropSpot spot = dynamicProps[i];
                if (spot.Kind != kind) continue;
                float dSq = (spot.Pos - pos).sqrMagnitude;
                if (dSq < bestDistSq) { bestDistSq = dSq; bestIdx = i; }
            }
            if (bestIdx >= 0)
            {
                if (kind == InteractKind.PropBoat) TriggerBoatRock(bestIdx);
                else TriggerPropVisual(bestIdx);
                if (kind == InteractKind.PropChest) MarkChestOpened(bestIdx);
            }
        }

        void PlayShopItemVisualForActor(int actorId, ShopItemDef def, Vector3 fallbackPos, bool isLocal)
        {
            Vector3 pos = TryGetActorPosition(actorId, out Vector3 ap) ? ap : fallbackPos;
            ShowHandheldToy(actorId, ToyModelForShopItem(def));
            if (def.Id == 6)
            {
                if (!actorToys.TryGetValue(actorId, out ActorToyState toy))
                {
                    toy = new ActorToyState();
                    actorToys[actorId] = toy;
                }
                toy.BubbleTimer = 3.2f;
                toy.BubbleEmitTick = 0f;
                fx?.Bubbles(pos + Vector3.up * 1.05f, 18);
                if (isLocal) PlayUi("spring"); else Play("spring", pos, 0.75f, actorId);
            }
            else if (def.Id == 7)
            {
                fx?.SkyFirework(pos);
                if (isLocal) PlayUi("start"); else Play("start", pos, 0.8f, actorId);
            }
            else if (def.Category == ShopCategory.Gifts)
            {
                fx?.StarWish(pos);
                fx?.Hearts(pos + Vector3.up * 1.1f, 10);
                if (isLocal) PlayUi("start"); else Play("start", pos, 0.75f, actorId);
            }
            else if (def.Category == ShopCategory.Toys)
            {
                fx?.DressUpMagic(pos + Vector3.up * 0.9f);
                fx?.Spring(pos);
                if (isLocal) PlayUi("spring"); else Play("spring", pos, 0.75f, actorId);
            }
            else
            {
                fx?.Hearts(pos + Vector3.up * 1.1f, 10);
                if (isLocal) PlayUi("coin"); else Play("coin", pos, 0.65f, actorId);
            }
        }

        static string ToyModelForShopItem(ShopItemDef def)
        {
            switch (def.Id)
            {
                case 1:
                case 4: return "opt_tool_chickenleg";
                case 2:
                case 3: return "opt_cup";
                case 5: return "opt_prop_5_toys_rubiks";
                case 6: return "opt_tool_fryingpan";
                case 7: return "opt_tool_lightsaber";
                case 8: return "opt_hammerinflatable";
                case 13: return "opt_tool_banjo";
                case 14: return "opt_tool_saxophone";
                case 15: return "opt_tool_fish";
                case 16: return "opt_hammerinflatable";
                default: return "opt_hammerinflatable";
            }
        }

        void CleanupActorToy(int actorId)
        {
            if (actorToys.TryGetValue(actorId, out ActorToyState toy))
            {
                if (toy.Prop != null) Object.Destroy(toy.Prop.gameObject);
                actorToys.Remove(actorId);
            }
        }

        void ShowHandheldToy(int actorId, string modelKey)
        {
            if (!actorToys.TryGetValue(actorId, out ActorToyState toy))
            {
                toy = new ActorToyState();
                actorToys[actorId] = toy;
            }
            if (toy.Prop != null)
            {
                Object.Destroy(toy.Prop.gameObject);
                toy.Prop = null;
            }
            if (string.IsNullOrEmpty(modelKey) || !actors.TryGetValue(actorId, out Actor owner) || owner.Root == null) return;
            Transform prop = SpawnFit(modelKey, Vector3.zero, 0f, new Vector3(0.55f, 0.72f, 0.55f), false);
            if (prop == null) return;
            prop.name = "HandheldToy_" + actorId;
            prop.SetParent(owner.Root, false);
            prop.localPosition = new Vector3(0.42f, 0.92f, 0.36f);
            prop.localRotation = Quaternion.Euler(18f, 25f, -22f);
            toy.Prop = prop;
            toy.PropTimer = 3.8f;
        }

        void UpdateToyTrails(float deltaTime)
        {
            if (actorToys.Count > 0)
            {
                toyScratchIds.Clear();
                foreach (KeyValuePair<int, ActorToyState> pair in actorToys)
                {
                    int aid = pair.Key;
                    ActorToyState toy = pair.Value;
                    if (toy.Prop != null)
                    {
                        toy.PropTimer -= deltaTime;
                        if (toy.PropTimer <= 0f)
                        {
                            fx?.DressUpMagic(toy.Prop.position);
                            Object.Destroy(toy.Prop.gameObject);
                            toy.Prop = null;
                        }
                        else
                        {
                            float wave = Mathf.Sin(Time.time * 10.5f + aid * 0.7f);
                            toy.Prop.localPosition = new Vector3(0.42f, 0.92f + Mathf.Abs(wave) * 0.14f, 0.36f);
                            toy.Prop.localRotation = Quaternion.Euler(16f + wave * 28f, 24f + wave * 18f, -22f + wave * 24f);
                        }
                    }
                    if (toy.BubbleTimer > 0f)
                    {
                        toy.BubbleTimer = Mathf.Max(0f, toy.BubbleTimer - deltaTime);
                        toy.BubbleEmitTick -= deltaTime;
                        if (toy.BubbleEmitTick <= 0f && !IsPlayerDriving(aid, out _) && TryGetActorPosition(aid, out Vector3 ap))
                        {
                            toy.BubbleEmitTick = 0.22f;
                            fx?.Bubbles(ap + Vector3.up * 1.05f, 6);
                        }
                    }
                    if (toy.Prop == null && toy.BubbleTimer <= 0f)
                        toyScratchIds.Add(aid);
                }
                for (int i = 0; i < toyScratchIds.Count; i++)
                    actorToys.Remove(toyScratchIds[i]);
            }

            for (int i = wishCoinArcs.Count - 1; i >= 0; i--)
            {
                WishCoinArc arc = wishCoinArcs[i];
                arc.Timer += deltaTime;
                float u = Mathf.Clamp01(arc.Timer / Mathf.Max(0.1f, arc.Duration));
                if (arc.Coin != null)
                {
                    Vector3 p = Vector3.Lerp(arc.Start, arc.End, u);
                    p.y += Mathf.Sin(u * Mathf.PI) * 1.35f;
                    arc.Coin.position = p;
                    arc.Coin.Rotate(360f * deltaTime, 720f * deltaTime, 0f);
                }
                if (u >= 1f)
                {
                    if (arc.Coin != null) Object.Destroy(arc.Coin.gameObject);
                    fx?.FountainJet(arc.End, 14);
                    fx?.WaterSplash(arc.End, 12);
                    fx?.Coin(arc.End + Vector3.up * 0.25f);
                    PlayUi("coin");
                    wishCoinArcs.RemoveAt(i);
                }
                else
                {
                    wishCoinArcs[i] = arc;
                }
            }
        }

        void UpdatePropBounces(float deltaTime)
        {
            for (int i = 0; i < dynamicProps.Count; i++)
            {
                ScenePropSpot spot = dynamicProps[i];
                bool dirty = false;
                bool shrinking = false;

                if (spot.HideOnCooldown && spot.Visual != null)
                {
                    bool cooling = Time.time < spot.NextRewardTime;
                    if (cooling && !spot.WasHidden)
                    {
                        if (spot.BounceTimer > 0.20f)
                        {
                            float s = Mathf.Clamp01((0.42f - spot.BounceTimer) / 0.22f);
                            spot.Visual.localScale = Vector3.Lerp(spot.BaseScale, Vector3.one * 0.02f, s);
                            shrinking = true;
                        }
                        else
                        {
                            spot.Visual.gameObject.SetActive(false);
                            spot.Visual.localScale = spot.BaseScale;
                            spot.WasHidden = true;
                        }
                        dirty = true;
                    }
                    else if (!cooling && spot.WasHidden)
                    {
                        spot.WasHidden = false;
                        spot.Visual.gameObject.SetActive(true);
                        spot.BounceTimer = 0.45f;
                        fx?.Emit("dressup", spot.Pos + Vector3.up * 0.35f, 4);
                        dirty = true;
                    }
                }
                else if (spot.DimOnCooldown && spot.Visual != null)
                {
                    bool cooling = Time.time < spot.NextRewardTime;
                    if (cooling && !spot.WasHidden)
                    {
                        spot.WasHidden = true;
                        spot.Visual.localScale = spot.BaseScale * 0.84f;
                        dirty = true;
                    }
                    else if (!cooling && spot.WasHidden)
                    {
                        spot.WasHidden = false;
                        spot.BounceTimer = 0.38f;
                        fx?.Emit("dressup", spot.Pos + Vector3.up * 0.45f, 4);
                        dirty = true;
                    }
                }

                if (spot.ChestOpened && Time.time >= spot.NextRewardTime)
                {
                    spot.ChestOpened = false;
                    if (spot.Visual != null) spot.Visual.localRotation = spot.BaseRot;
                    spot.BounceTimer = 0.38f;
                    dirty = true;
                }

                if (spot.RockTimer > 0f)
                {
                    spot.RockTimer = Mathf.Max(0f, spot.RockTimer - deltaTime);
                    if (spot.Visual != null)
                    {
                        float sway = Mathf.Sin((1.6f - spot.RockTimer) * 9.5f) * (spot.RockTimer / 1.6f) * 8.5f;
                        spot.Visual.localRotation = spot.BaseRot * Quaternion.Euler(sway * 0.45f, 0f, sway);
                        if (spot.RockTimer <= 0f) spot.Visual.localRotation = spot.BaseRot;
                    }
                    dirty = true;
                }

                if (spot.BounceTimer > 0f)
                {
                    spot.BounceTimer = Mathf.Max(0f, spot.BounceTimer - deltaTime);
                    if (spot.Visual != null && spot.Visual.gameObject.activeSelf && !shrinking)
                    {
                        if (spot.BounceTimer <= 0f)
                        {
                            spot.Visual.localScale = spot.BaseScale;
                            if (spot.ChestOpened)
                                spot.Visual.localRotation = spot.BaseRot * Quaternion.Euler(-12f, 0f, 0f);
                        }
                        else
                        {
                            float t = 1f - spot.BounceTimer / 0.42f;
                            float wave = Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                            float xz = 1f + wave * 0.20f;
                            float y = 1f - wave * 0.16f;
                            spot.Visual.localScale = new Vector3(spot.BaseScale.x * xz, spot.BaseScale.y * y, spot.BaseScale.z * xz);
                        }
                    }
                    dirty = true;
                }

                if (dirty) dynamicProps[i] = spot;
            }
        }

        public void Dispose()
        {
            disposed = true;
            if (client != null)
            {
                client.OnPetAction -= HandleNetworkPetAction;
                client.OnVehicleState -= HandleRemoteVehicleState;
                client.OnVehicleImpact -= HandleRemoteVehicleImpact;
            }
            DisposeHome();
            DisposePets();
            DisposeLivingWorld();
            DisposeRainbowPiano();
            DisposeDrivingIsland();
            Audio?.Dispose();
            for (int i = 0; i < wishCoinArcs.Count; i++)
                if (wishCoinArcs[i].Coin != null) Object.Destroy(wishCoinArcs[i].Coin.gameObject);
            wishCoinArcs.Clear();
            if (interactBeaconMat != null) Object.Destroy(interactBeaconMat);
            for (int i = 0; i < foliageWindMaterials.Count; i++)
                if (foliageWindMaterials[i] != null) Object.Destroy(foliageWindMaterials[i]);
            foliageWindMaterials.Clear();
            dynamicProps.Clear();
            staticRewardCooldowns.Clear();
            actorHeldItems.Clear();
            actorHeldCodes.Clear();
            foreach (ActorToyState toy in actorToys.Values)
                if (toy.Prop != null) Object.Destroy(toy.Prop.gameObject);
            actorToys.Clear();
            Weather?.Dispose();      // 还原天空盒和被“打湿”的地面材质
            AudioListener.volume = 1f;
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
