using System.Collections.Generic;
using LobbySync.Unity;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 6 号岛「梦幻家园 · 专属小屋与庭院 DIY 系统」3D 表现与交互：
    /// 1. 东南海域 6 号岛地形、花园木桥（直连南岛阳光商场）、围栏树景、门牌、信箱；
    /// 2. 开放式童话小屋（室内或 DIY 模式自动平滑淡出屋顶，支持 4 套墙/顶/地/草坪配色主题）；
    /// 3. DIY 模式俯视可旋转缩放相机、地面网格、红绿 3D 放置虚影、选中光环与家具弹性动画；
    /// 4. 全部已摆家具的 3D 灯光（落地灯/壁炉昼夜发光）与就近互动执行。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        sealed class HomeRoofPart
        {
            public Renderer Renderer;
            public Material Material;
            public Color BaseColor;
            public string Role; // "roof", "trim", "coral"
            public float Alpha = 1f;
        }

        sealed class HomeWallGroup
        {
            public Transform Group;
            public OccluderBox Box;
            public bool IsSouth;
        }

        sealed class HomeFurnitureVisual
        {
            public int Uid;
            public int ItemId;
            public HomeItemDef Def;
            public Transform Root;
            public Transform ModelHolder;
            public Vector3 BaseScale;
            public Vector3 WorldCenter;
            public float FloorY;
            public float PopTimer;
            public Light WarmLight;
            public Material BulbMat;
            public Renderer BulbRenderer;
            public bool Lit;
            public Color LightColor;
        }

        public bool HomeCameraActive { get; set; }
        public bool IsHomeIndoorCutaway => HomeCameraActive || (homeRoofParts.Count > 0 && homeRoofParts[0].Alpha < 0.7f);
        public int HomeBrushItemId { get; private set; }
        public int HomeBrushRotSteps { get; set; }
        public int HomeSelectedUid { get; private set; }
        public int HomeMovingUid { get; private set; }
        public int? HomeShotHoverGridX { get; set; }
        public int? HomeShotHoverGridZ { get; set; }
        public bool HomeSitActive { get; private set; }
        public bool WorldSeatActive => HomeSitActive;
        int homeSitUid;
        Vector3 homeSitPos, homeSitBodyOrigin;
        float homeSitYaw, homeSitFloorY;
        bool homeSitSleep;

        public bool IsActorSittingOrLying(int actorId)
        {
            if (client != null && actorId == client.PlayerId) return HomeSitActive;
            if (client == null || !client.Poses.TryGetValue(actorId, out PartyPlayerPose pose)) return false;
            return pose.Kind == PartyPlayerPoseKind.Sit || pose.Kind == PartyPlayerPoseKind.Sleep;
        }

        void SyncLocalPose(int kind, Vector3 pos, float yaw, float floorY, int seatUid)
        {
            client?.SendPlayerPose(
                kind,
                Mathf.RoundToInt(pos.x * 1000f),
                Mathf.RoundToInt(pos.y * 1000f),
                Mathf.RoundToInt(pos.z * 1000f),
                Mathf.RoundToInt(yaw * 10f),
                Mathf.RoundToInt(floorY * 1000f),
                seatUid);
        }

        void NotifyHomeLayoutChanged()
        {
            client?.SendHomeLayout(PartySettings.Home.Serialize());
        }

        public void ClearHomeSit()
        {
            bool wasSitting = HomeSitActive;
            HomeSitActive = false;
            homeSitUid = 0;
            if (wasSitting) SyncLocalPose(PartyPlayerPoseKind.None, Vector3.zero, 0f, 0f, 0);
        }
        public void ClearWorldSeat() => ClearHomeSit();

        public void EnterWorldSeat(int seatKey, Vector3 seatPos, float seatYaw, float floorY, bool lieDown)
        {
            homeSitUid = seatKey;
            homeSitPos = seatPos;
            homeSitYaw = seatYaw;
            homeSitFloorY = floorY;
            homeSitSleep = lieDown;
            homeSitBodyOrigin = TryGetActorPosition(client.PlayerId, out Vector3 mePos) ? mePos : seatPos;
            HomeSitActive = true;
            SyncLocalPose(lieDown ? PartyPlayerPoseKind.Sleep : PartyPlayerPoseKind.Sit, seatPos, seatYaw, floorY, seatKey);
            Play("park_sit", seatPos, 0.72f, seatKey);
            if (lieDown) fx?.Hearts(seatPos + Vector3.up * 0.55f, 6);
        }

        public System.Action OnHomeStateChanged;
        public System.Action<string> OnHomeToast;

        Transform homeRoot, homeFurnitureRoot, homeGridRoot, homeGhostRoot, homeSelectRing, homeNameBoard, homeSouthWallGroup;
        Transform homeGhostTile;
        Material homeWallMat, homeTrimMat, homeFloorMat, homeLawnMat, homeSelectRingMat, homeGhostTileMat;
        readonly List<HomeRoofPart> homeRoofParts = new List<HomeRoofPart>();
        readonly List<HomeWallGroup> homeWallGroups = new List<HomeWallGroup>();
        readonly List<Transform> homeWallColumns = new List<Transform>();
        readonly Dictionary<int, HomeFurnitureVisual> homeVisuals = new Dictionary<int, HomeFurnitureVisual>();
        readonly List<Bounds> homeFurnitureColliders = new List<Bounds>();
        readonly List<int> homeScratch = new List<int>();
        public IReadOnlyList<Bounds> HomeFurnitureColliders => homeFurnitureColliders;

        int ghostBuiltItemId = -1;
        GameObject ghostModelGo;
        readonly List<Renderer> ghostRenderers = new List<Renderer>();
        int homeAppliedStyle = -1;

        Vector3 homeCamFocus = new Vector3(42.0f, 0.2f, -42.2f);
        float homeCamYaw = 12f;
        float homeCamPitch = 56f;
        float homeCamDist = 35.0f;
        float rightDragDist;
        bool prevHomeCameraActive;
        int hoverGridX = 13, hoverGridZ = 8;
        int homeTouchFinger = -1;
        Vector2 homeTouchStart;
        bool homeTouchPanning;
        float homePinchPrevDist = -1f;
        Vector2 homePinchPrevMid;

        static readonly Vector3 CottageCenter = new Vector3(47f, 0f, -37f);
        const float IndoorFloorY = 0.016f;
        const float CourtyardFloorY = 0.012f;

        void BuildHomeIsland()
        {
            homeRoot = new GameObject("HomeIsland").transform;
            homeRoot.SetParent(root, false);

            // 若 Settings 未预先初始化，保证家园默认有温馨开局布置
            if (PartySettings.Home.Placements.Count == 0 && PartySettings.Home.UnlockedCount <= 10)
            {
                string saved = PlayerPrefs.GetString(PartySettings.Prefix + "home_data", "");
                if (string.IsNullOrEmpty(saved))
                    PartySettings.Home.ApplyStarterLayout(false);
            }

            BuildHomeTerrainAndBridge();
            BuildHomeCottage();
            BuildHomeCourtyardDecor();
            BuildHomeGridOverlay();

            homeFurnitureRoot = new GameObject("HomeFurniture").transform;
            homeFurnitureRoot.SetParent(homeRoot, false);

            homeGhostRoot = new GameObject("HomeGhost").transform;
            homeGhostRoot.SetParent(homeRoot, false);
            homeGhostRoot.gameObject.SetActive(false);

            GameObject tileGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(tileGo.GetComponent<Collider>());
            tileGo.name = "HomeGhostTile";
            tileGo.transform.SetParent(homeRoot, false);
            tileGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            homeGhostTileMat = CloneFadeMaterial(null, new Color(0.14f, 0.98f, 0.48f, 0.72f));
            homeGhostTileMat.EnableKeyword("_EMISSION");
            homeGhostTileMat.SetColor("_EmissionColor", new Color(0.10f, 0.85f, 0.36f));
            var tileRen = tileGo.GetComponent<Renderer>();
            tileRen.sharedMaterial = homeGhostTileMat;
            tileRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tileRen.receiveShadows = false;
            tileGo.SetActive(false);
            homeGhostTile = tileGo.transform;

            BuildHomeSelectionRing();
            ApplyHomeStyleVisuals();
            RebuildHomeFurniture(0);
        }

        GameObject HomeMesh(string name, Mesh mesh, Vector3 pos, Material mat, Transform parent = null, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : homeRoot, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : assets.GetMaterial("white");
            if (!shadows)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        Material CloneHomeSurfaceMat(string preferredAsset, string fallbackAsset, float gloss, Vector2 tiling)
        {
            Material src = assets.GetMaterial(preferredAsset) ?? assets.GetMaterial(fallbackAsset) ?? assets.GetMaterial("white");
            var mat = new Material(src);
            mat.SetFloat("_Glossiness", gloss);
            if (tiling != Vector2.one) mat.mainTextureScale = tiling;
            return mat;
        }

        void BuildHomeTerrainAndBridge()
        {
            homeLawnMat = CloneHomeSurfaceMat("grass", "white", 0.06f, Vector2.one);
            homeFloorMat = CloneHomeSurfaceMat(ParkAssetList.FloorWood, "wood", 0.14f, new Vector2(3f, 3f));
            homeWallMat = CloneHomeSurfaceMat("white", "white", 0.08f, Vector2.one);
            homeTrimMat = CloneHomeSurfaceMat("white", "white", 0.12f, Vector2.one);
            homeTrimMat.color = new Color(0.99f, 0.97f, 0.94f, 1f);
            if (homeFloorMat.HasProperty("_WetScale")) homeFloorMat.SetFloat("_WetScale", 0f);
            if (homeWallMat.HasProperty("_WetScale")) homeWallMat.SetFloat("_WetScale", 0f);
            if (homeTrimMat.HasProperty("_WetScale")) homeTrimMat.SetFloat("_WetScale", 0f);

            // 6 号岛主体地形（x 29..57, z -50..-24）：顶面与 y=0.00 齐平，四岸缓坡+岩石基座
            HomeMesh("home-lawn-top", PartyMeshes.Box(new Vector3(28.5f, 0.36f, 26.5f), 3f), new Vector3(43f, -0.18f, -37f), homeLawnMat);
            HomeMesh("home-cliff", PartyMeshes.Frustum(new Vector3(28.1f, 2.5f, 26.1f), new Vector2(0.90f, 0.86f)), new Vector3(43f, -1.6f, -37f), assets.GetMaterial("dirt"));
            HomeMesh("home-root", PartyMeshes.Frustum(new Vector3(25.0f, 2.4f, 22.8f), new Vector2(0.56f, 0.52f)), new Vector3(43f, -4.1f, -37f), assets.GetMaterial("stone"));

            // 园路与迎宾石板（严格错开高度并与草地/地板保持间隙，零共面闪烁）
            Decal("home-welcome-pad", 29.05f, -36.5f, 34.48f, -31.5f, "stone_top", 0.010f);
            Decal("home-door-path", 34.52f, -38.6f, 40.96f, -35.4f, "path", 0.010f);

            // 桥梁西/东两侧可爱花盆饰柱
            Vector3[] bridgePosts =
            {
                new Vector3(22.15f, 0f, -31.15f),
                new Vector3(22.15f, 0f, -36.85f),
                new Vector3(28.85f, 0f, -31.15f),
                new Vector3(28.85f, 0f, -36.85f)
            };
            for (int i = 0; i < bridgePosts.Length; i++)
                HomeMesh("home-br-post-" + i, ParkMeshes.RoundedBox(new Vector3(0.45f, 1.05f, 0.45f), 0.08f), bridgePosts[i] + Vector3.up * 0.525f, assets.GetMaterial("wood"));

            // 桥头气球束迎接
            Transform balN = SpawnFit("prop_balloons_pink", new Vector3(29.6f, 0f, -29.8f), 15f, new Vector3(0.95f, 1.85f, 0.95f));
            if (balN != null)
            {
                TrackBalloon(balN);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "家园欢迎气球", new Vector3(29.6f, 0f, -29.8f), balN, 2.3f, 1.85f);
            }
        }

        void BuildHomeCottage()
        {
            var cottage = new GameObject("HomeCottage").transform;
            cottage.SetParent(homeRoot, false);

            // 室内木地板 (x 41..53, z -43..-31)，顶面严格位于 y=0.016
            HomeMesh("home-indoor-floor", ParkMeshes.RoundedBox(new Vector3(11.96f, 0.016f, 11.96f), 0.04f), new Vector3(47f, 0.008f, -37f), homeFloorMat, cottage, false);
            // 门垫
            HomeMesh("home-welcome-mat", ParkMeshes.RoundedBox(new Vector3(1.1f, 0.010f, 2.3f), 0.05f), new Vector3(41.6f, 0.021f, -37f), assets.GetMaterial("coral"), cottage, false);

            // 四面实体墙（对应 PartyArchipelagoLevel 碰撞体，西墙中间留 4m 宽敞大门 z=-39..-35；当墙体遮挡镜头视线或南墙 DIY 俯视时自动切开隐藏）
            var wallN = new GameObject("wall-n-cutaway").transform;
            wallN.SetParent(cottage, false);
            var wallE = new GameObject("wall-e-cutaway").transform;
            wallE.SetParent(cottage, false);
            homeSouthWallGroup = new GameObject("wall-s-cutaway").transform;
            homeSouthWallGroup.SetParent(cottage, false);
            var wallWN = new GameObject("wall-wn-cutaway").transform;
            wallWN.SetParent(cottage, false);
            var wallWS = new GameObject("wall-ws-cutaway").transform;
            wallWS.SetParent(cottage, false);

            AddCottageWall(wallN, "wall-n", new Vector3(47f, 1.8f, -31f), new Vector3(12.4f, 3.6f, 0.40f));
            AddCottageWall(wallE, "wall-e", new Vector3(53f, 1.8f, -37f), new Vector3(0.40f, 3.6f, 12.4f));
            AddCottageWall(homeSouthWallGroup, "wall-s", new Vector3(47f, 1.8f, -43f), new Vector3(12.4f, 3.6f, 0.40f));
            AddCottageWall(wallWN, "wall-wn", new Vector3(41f, 1.8f, -32.9f), new Vector3(0.40f, 3.6f, 4.2f));
            AddCottageWall(wallWS, "wall-ws", new Vector3(41f, 1.8f, -41.1f), new Vector3(0.40f, 3.6f, 4.2f));

            // 踢脚线/墙檐木条（随对应墙组同步切开淡出，四角退让避开共面闪烁）
            HomeMesh("trim-n-low", PartyMeshes.Box(new Vector3(12.56f, 0.24f, 0.46f)), new Vector3(47f, 0.12f, -31f), homeTrimMat, wallN);
            HomeMesh("trim-s-low", PartyMeshes.Box(new Vector3(12.56f, 0.24f, 0.46f)), new Vector3(47f, 0.12f, -43f), homeTrimMat, homeSouthWallGroup);
            HomeMesh("trim-e-low", PartyMeshes.Box(new Vector3(0.46f, 0.24f, 11.54f)), new Vector3(53f, 0.12f, -37f), homeTrimMat, wallE);
            HomeMesh("trim-wn-low", PartyMeshes.Box(new Vector3(0.46f, 0.24f, 3.76f)), new Vector3(41f, 0.12f, -33.15f), homeTrimMat, wallWN);
            HomeMesh("trim-ws-low", PartyMeshes.Box(new Vector3(0.46f, 0.24f, 3.76f)), new Vector3(41f, 0.12f, -40.85f), homeTrimMat, wallWS);

            // 西侧门柱（顶高与门口珊瑚雨棚底面齐平，不从雨棚上方穿出）
            HomeMesh("door-post-n", ParkMeshes.RoundedBox(new Vector3(0.56f, 2.86f, 0.36f), 0.06f), new Vector3(41f, 1.43f, -34.95f), homeTrimMat, wallWN);
            HomeMesh("door-post-s", ParkMeshes.RoundedBox(new Vector3(0.56f, 2.86f, 0.36f), 0.06f), new Vector3(41f, 1.43f, -39.05f), homeTrimMat, wallWS);

            // 8 扇双面可亮灯童话窗户（西正立面2、北2、东2、南2）+ 西窗可爱花槽
            AddCottageWindow(wallWN, new Vector3(41f, 1.85f, -32.9f), new Vector3(0.48f, 1.15f, 1.65f), 0f, true);
            AddCottageWindow(wallWS, new Vector3(41f, 1.85f, -41.1f), new Vector3(0.48f, 1.15f, 1.65f), 0f, true);
            AddCottageWindow(wallN, new Vector3(44.2f, 1.85f, -31f), new Vector3(1.65f, 1.15f, 0.48f), 0f);
            AddCottageWindow(wallN, new Vector3(49.8f, 1.85f, -31f), new Vector3(1.65f, 1.15f, 0.48f), 0f);
            AddCottageWindow(wallE, new Vector3(53f, 1.85f, -34.2f), new Vector3(0.48f, 1.15f, 1.65f), 0f);
            AddCottageWindow(wallE, new Vector3(53f, 1.85f, -39.8f), new Vector3(0.48f, 1.15f, 1.65f), 0f);
            AddCottageWindow(homeSouthWallGroup, new Vector3(44.2f, 1.85f, -43f), new Vector3(1.65f, 1.15f, 0.48f), 0f, true);
            AddCottageWindow(homeSouthWallGroup, new Vector3(49.8f, 1.85f, -43f), new Vector3(1.65f, 1.15f, 0.48f), 0f, true);

            homeWallGroups.Clear();
            homeWallGroups.Add(new HomeWallGroup { Group = wallN, Box = new OccluderBox { MinX = 40.8f, MaxX = 53.2f, MinY = 0f, MaxY = 3.6f, MinZ = -31.3f, MaxZ = -30.7f } });
            homeWallGroups.Add(new HomeWallGroup { Group = wallE, Box = new OccluderBox { MinX = 52.7f, MaxX = 53.3f, MinY = 0f, MaxY = 3.6f, MinZ = -43.2f, MaxZ = -30.8f } });
            homeWallGroups.Add(new HomeWallGroup { Group = homeSouthWallGroup, IsSouth = true, Box = new OccluderBox { MinX = 40.8f, MaxX = 53.2f, MinY = 0f, MaxY = 3.6f, MinZ = -43.3f, MaxZ = -42.7f } });
            homeWallGroups.Add(new HomeWallGroup { Group = wallWN, Box = new OccluderBox { MinX = 40.7f, MaxX = 41.3f, MinY = 0f, MaxY = 3.6f, MinZ = -35.1f, MaxZ = -30.8f } });
            homeWallGroups.Add(new HomeWallGroup { Group = wallWS, Box = new OccluderBox { MinX = 40.7f, MaxX = 41.3f, MinY = 0f, MaxY = 3.6f, MinZ = -43.2f, MaxZ = -38.9f } });

            // 门廊雨棚上方挂牌（随屋顶淡出一起隐藏）
            homeNameBoard = new GameObject("cottage-nameplate").transform;
            homeNameBoard.SetParent(cottage, false);
            homeNameBoard.localPosition = new Vector3(39.42f, 3.30f, -37.0f);
            homeNameBoard.localRotation = Quaternion.Euler(0f, 90f, 0f);
            HomeMesh("board-bg", ParkMeshes.RoundedBox(new Vector3(2.65f, 0.86f, 0.12f), 0.06f), Vector3.zero, assets.GetMaterial("coral"), homeNameBoard, false);
            AddWorldBoardFace(homeNameBoard, new Vector3(0f, 0f, -0.07f), Quaternion.identity, 2.46f, 0.70f, "梦幻小窝", "DIY 自由布置", 42, 22);

            // 可平滑淡出的童话屋顶、门楣、雨棚与烟囱
            RegisterRoofPart(HomeMesh("home-roof-main", ParkMeshes.GableRoof(12.6f, 12.6f, 2.45f, 0.55f, 0.28f, true), new Vector3(47f, 3.58f, -37f), assets.GetMaterial(ParkAssetList.RoofPrefix + "4"), cottage), "roof");
            RegisterRoofPart(HomeMesh("home-door-lintel", PartyMeshes.Box(new Vector3(0.48f, 0.78f, 4.25f)), new Vector3(41f, 3.22f, -37f), homeWallMat, cottage), "trim");
            RegisterRoofPart(HomeMesh("home-porch-canopy", ParkMeshes.RoundedBox(new Vector3(1.5f, 0.22f, 4.4f), 0.08f), new Vector3(40.15f, 2.86f, -37f), assets.GetMaterial("coral"), cottage), "roof");
            RegisterRoofPart(HomeMesh("home-chimney", ParkMeshes.RoundedBox(new Vector3(0.95f, 2.35f, 0.95f), 0.09f), new Vector3(48.6f, 5.55f, -39.8f), assets.GetMaterial("coral"), cottage), "coral");
            RegisterRoofPart(HomeMesh("home-chimney-cap", ParkMeshes.RoundedBox(new Vector3(1.12f, 0.22f, 1.12f), 0.06f), new Vector3(48.6f, 6.76f, -39.8f), homeTrimMat, cottage), "trim");
        }

        void AddCottageWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            HomeMesh(name, PartyMeshes.Box(size, 2f), pos, homeWallMat, parent);
        }

        void AddCottageWindow(Transform parent, Vector3 pos, Vector3 frameSize, float yaw, bool flowerBox = false)
        {
            var wHolder = new GameObject("cottage-win").transform;
            wHolder.SetParent(parent, false);
            wHolder.localPosition = pos;
            wHolder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            bool alongX = frameSize.x > frameSize.z;
            Vector3 framePad = alongX ? new Vector3(0.14f, 0.14f, 0.04f) : new Vector3(0.04f, 0.14f, 0.14f);
            HomeMesh("frame", ParkMeshes.RoundedBox(frameSize + framePad, 0.05f), Vector3.zero, homeTrimMat, wHolder, false);
            Material glowBase = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            var glassMat = new Material(glowBase);
            Vector3 glassSize = alongX
                ? new Vector3(frameSize.x - 0.14f, frameSize.y - 0.16f, frameSize.z + 0.07f)
                : new Vector3(frameSize.x + 0.07f, frameSize.y - 0.16f, frameSize.z - 0.14f);
            HomeMesh("glass", PartyMeshes.Box(glassSize), Vector3.zero, glassMat, wHolder, false);
            nightBulbs.Add(new GlowBulb
            {
                Material = glassMat,
                OffColor = new Color(0.72f, 0.90f, 1.00f, 1f),
                OnColor = new Color(1.00f, 0.86f, 0.44f, 1f),
                EmissionBoost = 2.0f
            });
            if (flowerBox)
            {
                if (alongX)
                {
                    HomeMesh("winbox", ParkMeshes.RoundedBox(new Vector3(1.65f, 0.24f, 0.34f), 0.05f), new Vector3(0f, -0.72f, -0.36f), assets.GetMaterial("wood"), wHolder, false);
                    Transform flA = SpawnFit("opt_autumn_flower_03", pos + new Vector3(-0.38f, -0.60f, -0.36f), 15f, new Vector3(0.56f, 0.38f, 0.30f));
                    Transform flB = SpawnFit("opt_autumn_flower_04", pos + new Vector3(0.32f, -0.60f, -0.36f), -25f, new Vector3(0.56f, 0.38f, 0.30f));
                    if (flA != null) flA.SetParent(wHolder, true);
                    else HomeMesh("winflowers-a", ParkMeshes.RoundedBox(new Vector3(0.55f, 0.16f, 0.24f), 0.04f), new Vector3(-0.40f, -0.56f, -0.36f), assets.GetMaterial("coral"), wHolder, false);
                    if (flB != null) flB.SetParent(wHolder, true);
                    else HomeMesh("winflowers-b", ParkMeshes.RoundedBox(new Vector3(0.48f, 0.18f, 0.24f), 0.04f), new Vector3(0.18f, -0.55f, -0.36f), assets.GetMaterial("gold"), wHolder, false);
                }
                else
                {
                    HomeMesh("winbox", ParkMeshes.RoundedBox(new Vector3(0.34f, 0.24f, 1.65f), 0.05f), new Vector3(-0.36f, -0.72f, 0f), assets.GetMaterial("wood"), wHolder, false);
                    Transform flA = SpawnFit("opt_autumn_flower_03", pos + new Vector3(-0.36f, -0.60f, -0.38f), 85f, new Vector3(0.30f, 0.38f, 0.56f));
                    Transform flB = SpawnFit("opt_autumn_flower_04", pos + new Vector3(-0.36f, -0.60f, 0.32f), -95f, new Vector3(0.30f, 0.38f, 0.56f));
                    if (flA != null) flA.SetParent(wHolder, true);
                    else HomeMesh("winflowers-a", ParkMeshes.RoundedBox(new Vector3(0.24f, 0.16f, 0.55f), 0.04f), new Vector3(-0.36f, -0.56f, -0.40f), assets.GetMaterial("coral"), wHolder, false);
                    if (flB != null) flB.SetParent(wHolder, true);
                    else HomeMesh("winflowers-b", ParkMeshes.RoundedBox(new Vector3(0.24f, 0.18f, 0.48f), 0.04f), new Vector3(-0.36f, -0.55f, 0.18f), assets.GetMaterial("gold"), wHolder, false);
                }
            }
        }

        void RegisterRoofPart(GameObject go, string role)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return;
            Material m = CloneFadeMaterial(null, r.sharedMaterial != null ? r.sharedMaterial.color : Color.white);
            if (r.sharedMaterial != null && r.sharedMaterial.mainTexture != null)
                m.mainTexture = r.sharedMaterial.mainTexture;
            r.sharedMaterial = m;
            homeRoofParts.Add(new HomeRoofPart
            {
                Renderer = r,
                Material = m,
                BaseColor = m.color,
                Role = role,
                Alpha = 1f
            });
        }

        void BuildHomeCourtyardDecor()
        {
            // 对角外侧两棵疏朗景观树（落在 DIY 网格外圈，留出通透庭院视野）
            Vector2[] trees = { new Vector2(30.6f, -25.8f), new Vector2(55.0f, -48.0f) };
            for (int i = 0; i < trees.Length; i++)
            {
                var tp = new Vector3(trees[i].x, 0f, trees[i].y);
                Transform t = SpawnFit(i % 2 == 0 ? "opt_tree01" : "opt_campustrees", tp, i * 65f, new Vector3(2.3f, 3.1f, 2.3f));
                if (t != null)
                {
                    TrackTree(t);
                    ApplyFoliageWind(t, 0.085f, 1.6f);
                    RegisterInteractiveProp(InteractKind.PropHarvestTree, "摇树", "庭院大树", tp, t, 2.7f, 2.4f);
                }
            }

            // 沿岛屿北/南/东边缘摆放连续暖木花园围栏（opt_logfence01 原生沿 X 轴宽 1.48m × 高 1.23m × 厚 0.34m）
            for (int i = 0; i < 21; i++)
            {
                SpawnFit("opt_logfence01", new Vector3(30.8f + i * 1.22f, 0f, -24.8f), 0f, new Vector3(1.48f, 1.02f, 0.36f));
                SpawnFit("opt_logfence01", new Vector3(30.8f + i * 1.22f, 0f, -49.2f), 0f, new Vector3(1.48f, 1.02f, 0.36f));
            }
            for (int i = 0; i < 20; i++)
                SpawnFit("opt_logfence01", new Vector3(56.2f, 0f, -48.6f + i * 1.22f), 90f, new Vector3(1.48f, 1.02f, 0.36f));

            // 入口发光「梦幻家园 DIY」路牌（位於 x=30.4, z=-30.5，在庭院网格之外）
            Transform homeSign = SpawnMallSignPost(new Vector3(30.4f, 0f, -30.5f), -32f, "梦幻家园 DIY", "按 F 或 H 自由装修小屋", "mint", 1.0f);
            homeSign.SetParent(homeRoot, true);
            RegisterInteractiveProp(InteractKind.PropHomeSign, "布置家园", "梦幻家园", new Vector3(30.4f, 0f, -30.5f), homeSign, 3.0f, 2.25f);

            // 西桥旁可爱信箱 -> 每日海岛小冒险心愿单
            Transform mailbox = SpawnFit("opt_mailbox", new Vector3(30.3f, 0f, -37.6f), -90f, new Vector3(0.85f, 1.35f, 0.85f));
            if (mailbox != null)
                RegisterInteractiveProp(InteractKind.HomeMailbox, "看心愿单", "童话邮筒", new Vector3(30.3f, 0f, -37.6f), mailbox, 2.6f, 1.55f);

            // 庭院暖光路灯柱与发光灯球（桥口2盏 + 门廊2盏，夜景照亮庭院石径并支持单盏开关）
            Vector3[] homeLamps =
            {
                new Vector3(29.8f, 0f, -32.3f),
                new Vector3(29.8f, 0f, -36.8f),
                new Vector3(40.1f, 0f, -34.2f),
                new Vector3(40.1f, 0f, -39.8f)
            };
            Material bulbBase = assets.GetMaterial("night_glow") ?? assets.GetMaterial("white");
            for (int i = 0; i < homeLamps.Length; i++)
            {
                Transform lamp = SpawnFit("opt_sm_lamppost", homeLamps[i], i < 2 ? 0f : -90f, new Vector3(0.65f, 2.5f, 0.65f));
                if (lamp != null) RegisterInteractiveProp(InteractKind.PropLamp, "开关灯", "庭院花园路灯", homeLamps[i], lamp, 2.2f, 2.72f);
                AddGlowBulbAndHalo(homeRoot, "home-lamp-bulb-" + i, homeLamps[i] + Vector3.up * 2.38f, 1.55f, 0.46f, bulbBase, 1.9f);
            }
            AddNightPointLight(homeRoot, "home-porch-light", new Vector3(39.0f, 3.1f, -37.0f), new Color(1f, 0.80f, 0.44f), 14f, 1.85f);
            AddNightPointLight(homeRoot, "home-yard-west-light", new Vector3(32.5f, 3.2f, -36.0f), new Color(1f, 0.80f, 0.48f), 16f, 1.65f);

            // 岛边小花点缀（多种缤纷花丛）
            Vector3[] flowers =
            {
                new Vector3(30.6f, 0f, -42.5f), new Vector3(30.6f, 0f, -45.2f),
                new Vector3(54.8f, 0f, -33.0f), new Vector3(54.8f, 0f, -41.0f)
            };
            string[] homeFlowerKeys = { "opt_autumn_flower_03", "opt_autumn_flower_04", "opt_autumn_flower_05", "opt_autumn_flower_06" };
            for (int i = 0; i < flowers.Length; i++)
            {
                Transform fl = SpawnFit(homeFlowerKeys[i % homeFlowerKeys.Length], flowers[i], i * 48f, new Vector3(1.1f, 0.65f, 1.1f));
                if (fl != null)
                {
                    ApplyFoliageWind(fl, 0.045f, 2.2f);
                    RegisterInteractiveProp(InteractKind.PropHarvestFlower, "采摘", "花园小花", flowers[i], fl, 2.2f, 0.85f);
                }
            }
        }

        void BuildHomeGridOverlay()
        {
            homeGridRoot = new GameObject("HomeGridOverlay").transform;
            homeGridRoot.SetParent(homeRoot, false);

            var geo = new ParkGeo();
            for (int gx = 0; gx < PartyHomeState.GridW; gx++)
            {
                for (int gz = 0; gz < PartyHomeState.GridH; gz++)
                {
                    HomeZone zone = PartyHomeState.GetZone(gx, gz);
                    if (zone == HomeZone.Blocked) continue;
                    float x0 = PartyHomeState.GridOriginX + gx;
                    float z0 = PartyHomeState.GridOriginZ + gz;
                    float y = zone == HomeZone.Indoor ? 0.050f : 0.036f;
                    const float t = 0.034f;
                    // 四条细腻边界框合成一个统一格网 Mesh（零重复分配）
                    geo.Box(new Vector3(x0 + 0.5f, y, z0 + t * 0.5f), new Vector3(1f, 0.006f, t));
                    geo.Box(new Vector3(x0 + 0.5f, y, z0 + 1f - t * 0.5f), new Vector3(1f, 0.006f, t));
                    geo.Box(new Vector3(x0 + t * 0.5f, y, z0 + 0.5f), new Vector3(t, 0.006f, 1f - t * 2f));
                    geo.Box(new Vector3(x0 + 1f - t * 0.5f, y, z0 + 0.5f), new Vector3(t, 0.006f, 1f - t * 2f));
                }
            }
            var mesh = new Mesh { name = "HomePlacementGrid" };
            mesh.SetVertices(geo.Vertices);
            mesh.SetNormals(new List<Vector3>(new Vector3[geo.Vertices.Count]));
            mesh.SetUVs(0, geo.Uvs);
            mesh.SetColors(geo.Colors);
            mesh.SetTriangles(geo.Submeshes[0], 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            HomeMesh("grid-lines", mesh, Vector3.zero, assets.GetMaterial("home_grid_mat") ?? assets.GetMaterial("white"), homeGridRoot, false);
            homeGridRoot.gameObject.SetActive(false);
        }

        void BuildHomeSelectionRing()
        {
            homeSelectRing = new GameObject("HomeSelectRing").transform;
            homeSelectRing.SetParent(homeRoot, false);
            homeSelectRingMat = new Material(assets.GetMaterial("white")) { color = new Color(1f, 0.84f, 0.22f, 1f) };
            HomeMesh("ring-mesh", PartyMeshes.Ring(0.84f, 1.0f, 32), new Vector3(0f, 0.062f, 0f), homeSelectRingMat, homeSelectRing, false);
            homeSelectRing.gameObject.SetActive(false);
        }

        public void ApplyHomeStyleVisuals()
        {
            HomeStyleDef style = PartyHomeCatalog.GetStyle(PartySettings.Home.StyleId);
            homeAppliedStyle = style.Id;
            if (homeWallMat != null) homeWallMat.color = HexColor(style.WallHex, Color.white);
            if (homeFloorMat != null) homeFloorMat.color = HexColor(style.FloorHex, Color.white);
            if (homeLawnMat != null) homeLawnMat.color = HexColor(style.LawnHex, Color.white);
            Color roofCol = HexColor(style.RoofHex, new Color(1f, 0.45f, 0.52f));
            Color wallCol = HexColor(style.WallHex, Color.white);
            for (int i = 0; i < homeRoofParts.Count; i++)
            {
                HomeRoofPart p = homeRoofParts[i];
                if (p.Role == "roof") p.BaseColor = new Color(roofCol.r, roofCol.g, roofCol.b, 1f);
                else if (p.Role == "trim") p.BaseColor = new Color(wallCol.r, wallCol.g, wallCol.b, 1f);
                if (p.Material != null)
                {
                    Color c = p.BaseColor;
                    c.a = p.Alpha;
                    p.Material.color = c;
                }
            }
        }

        static Color HexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out Color c)) return c;
            return fallback;
        }

        public void RebuildHomeFurniture(int popUid = 0)
        {
            if (homeFurnitureRoot == null) return;
            PartyHomeState state = PartySettings.Home;
            if (state.StyleId != homeAppliedStyle) ApplyHomeStyleVisuals();

            homeScratch.Clear();
            foreach (int uid in homeVisuals.Keys) homeScratch.Add(uid);

            for (int i = 0; i < state.Placements.Count; i++)
            {
                HomePlacement pl = state.Placements[i];
                if (!PartyHomeCatalog.TryGetItem(pl.ItemId, out HomeItemDef def)) continue;
                homeScratch.Remove(pl.Uid);

                PartyHomeState.GetFootprint(def, pl.RotSteps, out int fw, out int fd);
                PartyHomeState.GridToWorldCenter(pl.GridX, pl.GridZ, fw, fd, out float wx, out float wz);
                bool indoor = PartyHomeState.GetZone(pl.GridX, pl.GridZ) == HomeZone.Indoor;
                float groundY = (indoor ? IndoorFloorY : CourtyardFloorY) + (def.IsRug ? 0.004f : 0f);
                var targetCenter = new Vector3(wx, groundY, wz);

                if (homeVisuals.TryGetValue(pl.Uid, out HomeFurnitureVisual vis) && vis.ItemId == pl.ItemId)
                {
                    PositionFurnitureVisual(vis, pl, targetCenter);
                    vis.Lit = pl.Lit;
                    if (pl.Uid == popUid) vis.PopTimer = 0.30f;
                }
                else
                {
                    if (vis != null) DestroyFurnitureVisual(vis);
                    vis = SpawnFurnitureVisual(pl, in def, targetCenter);
                    if (vis != null)
                    {
                        if (pl.Uid == popUid) vis.PopTimer = 0.30f;
                        homeVisuals[pl.Uid] = vis;
                    }
                }
            }

            for (int i = 0; i < homeScratch.Count; i++)
            {
                int rm = homeScratch[i];
                DestroyFurnitureVisual(homeVisuals[rm]);
                homeVisuals.Remove(rm);
            }

            homeFurnitureColliders.Clear();
            for (int i = 0; i < state.Placements.Count; i++)
            {
                HomePlacement pl = state.Placements[i];
                if (!PartyHomeCatalog.TryGetItem(pl.ItemId, out HomeItemDef def)) continue;
                if (def.IsRug || def.SizeY < 0.25f) continue;
                PartyHomeState.GetFootprint(def, pl.RotSteps, out int fw, out int fd);
                PartyHomeState.GridToWorldCenter(pl.GridX, pl.GridZ, fw, fd, out float wx, out float wz);
                bool indoor = PartyHomeState.GetZone(pl.GridX, pl.GridZ) == HomeZone.Indoor;
                float groundY = indoor ? IndoorFloorY : CourtyardFloorY;
                if (pl.ItemId == 22)
                {
                    AddRotatedHomeCollider(wx, groundY, wz, pl.RotSteps, new Vector3(0f, 0.68f, -1.24f), new Vector3(2.64f, 1.8f, 0.28f));
                    AddRotatedHomeCollider(wx, groundY, wz, pl.RotSteps, new Vector3(-1.02f, 0.68f, 0f), new Vector3(0.64f, 1.8f, 2.52f));
                    AddRotatedHomeCollider(wx, groundY, wz, pl.RotSteps, new Vector3(1.02f, 0.68f, 0f), new Vector3(0.64f, 1.8f, 2.52f));
                    AddRotatedHomeCollider(wx, groundY, wz, pl.RotSteps, new Vector3(-1.24f, 1.18f, 1.24f), new Vector3(0.28f, 2.0f, 0.28f));
                    AddRotatedHomeCollider(wx, groundY, wz, pl.RotSteps, new Vector3(1.24f, 1.18f, 1.24f), new Vector3(0.28f, 2.0f, 0.28f));
                    continue;
                }
                if (homeVisuals.TryGetValue(pl.Uid, out HomeFurnitureVisual vis) && vis.ModelHolder != null && TryRenderBounds(vis.ModelHolder, out Bounds rb))
                {
                    homeFurnitureColliders.Add(new Bounds(rb.center, new Vector3(
                        Mathf.Max(0.32f, rb.size.x - 0.08f),
                        Mathf.Max(0.32f, rb.size.y),
                        Mathf.Max(0.32f, rb.size.z - 0.08f))));
                    continue;
                }
                float sx = (pl.RotSteps & 1) == 1 ? def.SizeZ : def.SizeX;
                float sz = (pl.RotSteps & 1) == 1 ? def.SizeX : def.SizeZ;
                float boxW = Mathf.Max(0.38f, Mathf.Min(fw - 0.14f, sx - 0.08f));
                float boxD = Mathf.Max(0.38f, Mathf.Min(fd - 0.14f, sz - 0.08f));
                homeFurnitureColliders.Add(new Bounds(new Vector3(wx, groundY + def.SizeY * 0.5f, wz), new Vector3(boxW, def.SizeY, boxD)));
            }
        }

        void AddRotatedHomeCollider(float wx, float groundY, float wz, int rotSteps, Vector3 localCenter, Vector3 localSize)
        {
            Vector3 rotatedCenter = Quaternion.Euler(0f, rotSteps * 90f, 0f) * localCenter;
            Vector3 size = (rotSteps & 1) == 1 ? new Vector3(localSize.z, localSize.y, localSize.x) : localSize;
            homeFurnitureColliders.Add(new Bounds(new Vector3(wx + rotatedCenter.x, groundY + localCenter.y, wz + rotatedCenter.z), size));
        }

        /// <summary>
        /// 6 号岛自建 DIY 家具防穿模滑行修正：在本地输入送进锁步之前把指向实心家具内部的轴分量裁掉。
        /// 100% 只改变本地玩家输入向量，联机多端确定性绝对不撕裂；若角色刚巧站进新建家具内则允许向外走出。
        /// </summary>
        public Vector2 DeflectHomeFurnitureMove(Vector3 playerPos, Vector2 moveDir, float playerRadius = 0.34f)
        {
            if (homeFurnitureColliders.Count == 0 || HomeSitActive || HomeCameraActive) return moveDir;
            if (playerPos.x < 26f || playerPos.z > -22f) return moveDir;
            float mag = moveDir.magnitude;
            if (mag < 1e-4f) return moveDir;

            Vector2 dir = moveDir / mag;
            const float stepLookAhead = 0.36f;
            float nx = dir.x, nz = dir.y;
            for (int i = 0; i < homeFurnitureColliders.Count; i++)
            {
                Bounds b = homeFurnitureColliders[i];
                if (playerPos.y > b.max.y - 0.08f || playerPos.y + 1.25f < b.min.y) continue;
                float ex = b.extents.x + playerRadius;
                float ez = b.extents.z + playerRadius;
                float cx = b.center.x, cz = b.center.z;

                float curDx = playerPos.x - cx, curDz = playerPos.z - cz;
                if (Mathf.Abs(curDx) < ex && Mathf.Abs(curDz) < ez)
                {
                    // 已在边界内时只阻止继续往中心钻，放行向外走脱
                    if (curDx * nx + curDz * nz >= 0f) continue;
                }

                float futX = playerPos.x + nx * stepLookAhead;
                float futZ = playerPos.z + nz * stepLookAhead;
                if (Mathf.Abs(futX - cx) >= ex || Mathf.Abs(futZ - cz) >= ez) continue;

                float penX = ex - Mathf.Abs(futX - cx);
                float penZ = ez - Mathf.Abs(futZ - cz);
                if (penX < penZ)
                {
                    if ((futX >= cx && nx < 0f) || (futX < cx && nx > 0f)) nx = 0f;
                }
                else
                {
                    if ((futZ >= cz && nz < 0f) || (futZ < cz && nz > 0f)) nz = 0f;
                }
            }
            if (Mathf.Abs(nx) < 1e-4f && Mathf.Abs(nz) < 1e-4f) return Vector2.zero;
            Vector2 res = new Vector2(nx, nz);
            return res.sqrMagnitude > 1e-4f ? res.normalized * mag : Vector2.zero;
        }

        GameObject InstantiateHomeFurnitureModel(in HomeItemDef def, Transform parent, int rotSteps, Vector3 targetWorldPos, bool alignToWorld)
        {
            GameObject custom = TryBuildCustomHomeFurniture(def.Id, parent);
            if (custom != null)
            {
                custom.transform.localRotation = Quaternion.Euler(0f, rotSteps * 90f, 0f);
                if (alignToWorld) custom.transform.position = targetWorldPos;
                return custom;
            }
            GameObject prefab = assets.GetModel(def.ModelKey);
            if (prefab == null) return null;
            var modelWrap = new GameObject(def.ModelKey + "_holder");
            modelWrap.transform.SetParent(parent, false);
            modelWrap.transform.localPosition = Vector3.zero;
            modelWrap.transform.localRotation = Quaternion.identity;
            GameObject inst = Object.Instantiate(prefab, modelWrap.transform, false);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            if (TryRenderBounds(modelWrap.transform, out Bounds raw))
            {
                float scale = Mathf.Min(def.SizeX / Mathf.Max(0.01f, raw.size.x),
                    Mathf.Min(def.SizeY / Mathf.Max(0.01f, raw.size.y), def.SizeZ / Mathf.Max(0.01f, raw.size.z)));
                if (float.IsFinite(scale) && scale > 0.001f) modelWrap.transform.localScale *= scale;
            }
            modelWrap.transform.localRotation = Quaternion.Euler(0f, rotSteps * 90f, 0f);
            if (alignToWorld && TryRenderBounds(modelWrap.transform, out Bounds fitted))
            {
                Vector3 delta = targetWorldPos - fitted.center;
                delta.y = targetWorldPos.y - fitted.min.y;
                modelWrap.transform.position += delta;
            }
            return modelWrap;
        }

        GameObject TryBuildCustomHomeFurniture(int itemId, Transform parent)
        {
            if (itemId == 10)
            {
                // 迷你小厨房：奶油底柜 + 原木台面 + 双灶热锅 + 薄荷小冰箱 + 珊瑚色吊柜
                var rootGo = new GameObject("CustomKitchen");
                rootGo.transform.SetParent(parent, false);
                Transform t = rootGo.transform;
                HomeMesh("cab-base", ParkMeshes.RoundedBox(new Vector3(1.32f, 0.88f, 0.78f), 0.05f), new Vector3(-0.26f, 0.44f, 0f), assets.GetMaterial("white"), t);
                HomeMesh("cab-top", ParkMeshes.RoundedBox(new Vector3(1.38f, 0.08f, 0.84f), 0.03f), new Vector3(-0.26f, 0.90f, 0.02f), assets.GetMaterial("wood"), t);
                HomeMesh("cab-back", PartyMeshes.Box(new Vector3(1.32f, 0.76f, 0.08f)), new Vector3(-0.26f, 1.32f, -0.35f), assets.GetMaterial("white"), t);
                HomeMesh("cab-upper", ParkMeshes.RoundedBox(new Vector3(1.24f, 0.46f, 0.36f), 0.05f), new Vector3(-0.26f, 1.56f, -0.20f), assets.GetMaterial("coral"), t);
                HomeMesh("stove-plate", ParkMeshes.RoundedBox(new Vector3(0.56f, 0.04f, 0.50f), 0.02f), new Vector3(-0.56f, 0.95f, 0.02f), assets.GetMaterial("dark"), t, false);
                HomeMesh("stove-pot", ParkMeshes.Cone(0.15f, 0.15f, 0.16f, 12), new Vector3(-0.56f, 0.97f, 0.02f), assets.GetMaterial("gold"), t);
                HomeMesh("sink-bowl", PartyMeshes.Box(new Vector3(0.46f, 0.04f, 0.42f)), new Vector3(0.06f, 0.95f, 0.02f), assets.GetMaterial("mint"), t, false);
                HomeMesh("faucet", PartyMeshes.Box(new Vector3(0.06f, 0.24f, 0.12f)), new Vector3(0.06f, 1.06f, -0.22f), assets.GetMaterial("white"), t, false);
                HomeMesh("fridge", ParkMeshes.RoundedBox(new Vector3(0.48f, 1.56f, 0.78f), 0.07f), new Vector3(0.68f, 0.78f, 0f), assets.GetMaterial("mint"), t);
                HomeMesh("fridge-door", ParkMeshes.RoundedBox(new Vector3(0.42f, 0.88f, 0.05f), 0.02f), new Vector3(0.68f, 0.56f, 0.39f), assets.GetMaterial("white"), t, false);
                HomeMesh("fridge-freezer", ParkMeshes.RoundedBox(new Vector3(0.42f, 0.42f, 0.05f), 0.02f), new Vector3(0.68f, 1.28f, 0.39f), assets.GetMaterial("white"), t, false);
                HomeMesh("fridge-handle", PartyMeshes.Box(new Vector3(0.04f, 0.28f, 0.05f)), new Vector3(0.52f, 0.68f, 0.42f), assets.GetMaterial("gold"), t, false);
                return rootGo;
            }
            if (itemId == 13)
            {
                // 暖暖小壁炉：石砌厚柱 + 实心深色背板炉膛（不透背后窗户）+ 原木壁炉台面 + 柴火
                var rootGo = new GameObject("CustomFireplace");
                rootGo.transform.SetParent(parent, false);
                Transform t = rootGo.transform;
                HomeMesh("hearth-base", ParkMeshes.RoundedBox(new Vector3(1.72f, 0.16f, 0.82f), 0.05f), new Vector3(0f, 0.08f, 0.02f), assets.GetMaterial("stone_top"), t);
                HomeMesh("hearth-back", PartyMeshes.Box(new Vector3(1.52f, 1.12f, 0.22f)), new Vector3(0f, 0.66f, -0.28f), assets.GetMaterial("dark"), t);
                HomeMesh("pillar-l", ParkMeshes.RoundedBox(new Vector3(0.38f, 1.04f, 0.66f), 0.05f), new Vector3(-0.60f, 0.66f, 0.02f), assets.GetMaterial("coral"), t);
                HomeMesh("pillar-r", ParkMeshes.RoundedBox(new Vector3(0.38f, 1.04f, 0.66f), 0.05f), new Vector3(0.60f, 0.66f, 0.02f), assets.GetMaterial("coral"), t);
                HomeMesh("mantel-shelf", ParkMeshes.RoundedBox(new Vector3(1.78f, 0.14f, 0.78f), 0.04f), new Vector3(0f, 1.20f, 0.04f), assets.GetMaterial("wood"), t);
                HomeMesh("chimney-hood", ParkMeshes.RoundedBox(new Vector3(1.36f, 0.44f, 0.64f), 0.06f), new Vector3(0f, 1.44f, -0.04f), assets.GetMaterial("stone_top"), t);
                HomeMesh("mantel-clock", ParkMeshes.RoundedBox(new Vector3(0.28f, 0.28f, 0.16f), 0.04f), new Vector3(0f, 1.40f, 0.30f), assets.GetMaterial("gold"), t, false);
                HomeMesh("log-a", PartyMeshes.Box(new Vector3(0.56f, 0.12f, 0.14f)), new Vector3(0f, 0.22f, 0.04f), assets.GetMaterial("wood"), t, false);
                HomeMesh("log-b", PartyMeshes.Box(new Vector3(0.48f, 0.12f, 0.14f)), new Vector3(0.04f, 0.28f, 0.06f), assets.GetMaterial("wood"), t, false).transform.localRotation = Quaternion.Euler(0f, 28f, 0f);
                return rootGo;
            }
            if (itemId == 15)
            {
                // 童话大书架：足高 2.0m 实木书柜 + 四层白漆隔板 + 彩色绘本丛（正面朝 +Z，RotSteps=2 面向室内）
                var rootGo = new GameObject("CustomBookcase");
                rootGo.transform.SetParent(parent, false);
                Transform t = rootGo.transform;
                Material woodMat = assets.GetMaterial("wood");
                Material whiteMat = assets.GetMaterial("white");
                HomeMesh("bc-base", ParkMeshes.RoundedBox(new Vector3(1.68f, 0.14f, 0.56f), 0.03f), new Vector3(0f, 0.07f, 0f), woodMat, t);
                HomeMesh("bc-back", PartyMeshes.Box(new Vector3(1.62f, 1.88f, 0.08f)), new Vector3(0f, 1.00f, -0.24f), woodMat, t);
                HomeMesh("bc-side-l", ParkMeshes.RoundedBox(new Vector3(0.12f, 1.90f, 0.54f), 0.03f), new Vector3(-0.78f, 1.02f, 0f), woodMat, t);
                HomeMesh("bc-side-r", ParkMeshes.RoundedBox(new Vector3(0.12f, 1.90f, 0.54f), 0.03f), new Vector3(0.78f, 1.02f, 0f), woodMat, t);
                HomeMesh("bc-top", ParkMeshes.RoundedBox(new Vector3(1.74f, 0.12f, 0.60f), 0.04f), new Vector3(0f, 1.94f, 0.01f), woodMat, t);
                float[] shelfYs = { 0.48f, 0.92f, 1.36f, 1.76f };
                string[] bookMats = { "coral", "mint", "gold", "white", "wood" };
                for (int s = 0; s < shelfYs.Length; s++)
                {
                    float sy = shelfYs[s];
                    HomeMesh("bc-shelf-" + s, ParkMeshes.RoundedBox(new Vector3(1.50f, 0.06f, 0.48f), 0.02f), new Vector3(0f, sy, 0.02f), whiteMat, t);
                    if (s >= 3) continue;
                    for (int b = 0; b < 7; b++)
                    {
                        float bw = 0.11f + ((s + b) % 3) * 0.03f;
                        float bh = 0.25f + ((s * 2 + b) % 4) * 0.025f;
                        float bx = -0.54f + b * 0.18f;
                        Material bMat = assets.GetMaterial(bookMats[(s + b) % bookMats.Length]) ?? woodMat;
                        HomeMesh("bc-book-" + s + "-" + b, PartyMeshes.Box(new Vector3(bw, bh, 0.24f)), new Vector3(bx, sy + 0.03f + bh * 0.5f, 0.06f), bMat, t, false);
                    }
                }
                HomeMesh("bc-top-deco", ParkMeshes.RoundedBox(new Vector3(0.28f, 0.22f, 0.24f), 0.05f), new Vector3(-0.36f, 2.11f, 0.04f), assets.GetMaterial("gold") ?? woodMat, t, false);
                return rootGo;
            }
            if (itemId == 22)
            {
                // 花园大凉亭：木质地板台 + 四角白柱 + 三面薄荷围栏 + 双侧长椅 + 珊瑚瓦顶
                var rootGo = new GameObject("CustomGazebo");
                rootGo.transform.SetParent(parent, false);
                Transform t = rootGo.transform;
                HomeMesh("deck", ParkMeshes.RoundedBox(new Vector3(2.88f, 0.22f, 2.88f), 0.08f), new Vector3(0f, 0.11f, 0f), assets.GetMaterial("wood"), t);
                float po = 1.24f;
                Vector3[] posts = { new Vector3(-po, 1.18f, -po), new Vector3(po, 1.18f, -po), new Vector3(-po, 1.18f, po), new Vector3(po, 1.18f, po) };
                for (int i = 0; i < posts.Length; i++)
                    HomeMesh("post-" + i, ParkMeshes.RoundedBox(new Vector3(0.22f, 1.98f, 0.22f), 0.04f), posts[i], assets.GetMaterial("white"), t);
                HomeMesh("rail-back", ParkMeshes.RoundedBox(new Vector3(2.40f, 0.62f, 0.14f), 0.03f), new Vector3(0f, 0.52f, -po), assets.GetMaterial("mint"), t);
                HomeMesh("rail-l", ParkMeshes.RoundedBox(new Vector3(0.14f, 0.62f, 2.40f), 0.03f), new Vector3(-po, 0.52f, 0f), assets.GetMaterial("mint"), t);
                HomeMesh("rail-r", ParkMeshes.RoundedBox(new Vector3(0.14f, 0.62f, 2.40f), 0.03f), new Vector3(po, 0.52f, 0f), assets.GetMaterial("mint"), t);
                HomeMesh("bench-l", ParkMeshes.RoundedBox(new Vector3(0.46f, 0.38f, 1.85f), 0.04f), new Vector3(-0.94f, 0.40f, 0f), assets.GetMaterial("gold"), t);
                HomeMesh("bench-r", ParkMeshes.RoundedBox(new Vector3(0.46f, 0.38f, 1.85f), 0.04f), new Vector3(0.94f, 0.40f, 0f), assets.GetMaterial("gold"), t);
                Material roofMat = assets.GetMaterial(ParkAssetList.RoofPrefix + "4") ?? assets.GetMaterial("coral");
                HomeMesh("roof", ParkMeshes.GableRoof(2.86f, 2.86f, 0.92f, 0.26f, 0.16f, true), new Vector3(0f, 2.12f, 0f), roofMat, t);
                HomeMesh("finial", ParkMeshes.RoundedBox(new Vector3(0.28f, 0.26f, 0.28f), 0.06f), new Vector3(0f, 3.08f, 0f), assets.GetMaterial("gold"), t, false);
                return rootGo;
            }
            return null;
        }

        HomeFurnitureVisual SpawnFurnitureVisual(HomePlacement pl, in HomeItemDef def, Vector3 worldPos)
        {
            var holder = new GameObject("HomeItem_" + pl.Uid + "_" + def.ModelKey).transform;
            holder.SetParent(homeFurnitureRoot, false);
            holder.localPosition = worldPos;
            holder.localScale = Vector3.one;

            var modelHolder = new GameObject("Model").transform;
            modelHolder.SetParent(holder, false);
            InstantiateHomeFurnitureModel(in def, modelHolder, pl.RotSteps, worldPos, true);

            Light warmLight = null;
            Material bulbMat = null;
            Renderer bulbRen = null;
            Color lColor = def.Interact == HomeInteractKind.Fireplace ? new Color(1f, 0.56f, 0.24f) : new Color(1f, 0.80f, 0.44f);
            if (def.Interact == HomeInteractKind.Lamp || def.Interact == HomeInteractKind.Fireplace)
            {
                var lGo = new GameObject("HomeWarmLight");
                lGo.transform.SetParent(holder, false);
                Vector3 localBulb = def.Interact == HomeInteractKind.Lamp
                    ? new Vector3(0f, def.SizeY * 0.78f, 0f)
                    : Quaternion.Euler(0f, pl.RotSteps * 90f, 0f) * new Vector3(0f, 0.36f, 0.14f);
                lGo.transform.localPosition = localBulb;
                warmLight = lGo.AddComponent<Light>();
                warmLight.type = LightType.Point;
                warmLight.color = lColor;
                warmLight.range = 8.5f;
                warmLight.shadows = LightShadows.None;

                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(orb.GetComponent<Collider>());
                orb.name = "GlowOrb";
                orb.transform.SetParent(holder, false);
                orb.transform.localPosition = localBulb;
                orb.transform.localScale = Vector3.one * (def.Interact == HomeInteractKind.Fireplace ? 0.30f : 0.28f);
                bulbMat = new Material(assets.GetMaterial("night_glow") ?? assets.GetMaterial("white"));
                bulbRen = orb.GetComponent<Renderer>();
                bulbRen.sharedMaterial = bulbMat;
                bulbRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return new HomeFurnitureVisual
            {
                Uid = pl.Uid,
                ItemId = pl.ItemId,
                Def = def,
                Root = holder,
                ModelHolder = modelHolder,
                BaseScale = Vector3.one,
                WorldCenter = worldPos,
                FloorY = worldPos.y,
                Lit = pl.Lit,
                WarmLight = warmLight,
                BulbMat = bulbMat,
                BulbRenderer = bulbRen,
                LightColor = lColor
            };
        }

        static void PositionFurnitureVisual(HomeFurnitureVisual vis, HomePlacement pl, Vector3 worldPos)
        {
            vis.Root.localPosition = worldPos;
            vis.WorldCenter = worldPos;
            vis.FloorY = worldPos.y;
            if (vis.ModelHolder.childCount > 0)
            {
                Transform inst = vis.ModelHolder.GetChild(0);
                bool custom = inst.name.StartsWith("Custom", System.StringComparison.Ordinal);
                inst.localPosition = Vector3.zero;
                inst.localRotation = Quaternion.Euler(0f, pl.RotSteps * 90f, 0f);
                if (!custom && TryRenderBounds(inst, out Bounds fitted))
                {
                    Vector3 delta = worldPos - fitted.center;
                    delta.y = worldPos.y - fitted.min.y;
                    inst.position += delta;
                }
            }
            Vector3 localBulb = vis.Def.Interact == HomeInteractKind.Lamp
                ? new Vector3(0f, vis.Def.SizeY * 0.78f, 0f)
                : Quaternion.Euler(0f, pl.RotSteps * 90f, 0f) * new Vector3(0f, 0.36f, 0.14f);
            if (vis.WarmLight != null) vis.WarmLight.transform.localPosition = localBulb;
            if (vis.BulbRenderer != null) vis.BulbRenderer.transform.localPosition = localBulb;
        }

        static void DestroyFurnitureVisual(HomeFurnitureVisual vis)
        {
            if (vis == null) return;
            if (vis.BulbMat != null) Object.Destroy(vis.BulbMat);
            if (vis.Root != null) Object.Destroy(vis.Root.gameObject);
        }

        void UpdateHomeMode(float deltaTime)
        {
            if (homeRoot == null) return;

            if (HomeCameraActive != prevHomeCameraActive)
            {
                prevHomeCameraActive = HomeCameraActive;
                if (homeGridRoot != null) homeGridRoot.gameObject.SetActive(HomeCameraActive);
                if (HomeCameraActive)
                {
                    ClearHomeSit();
                    HomeMovingUid = 0;
                    homeCamFocus = new Vector3(42.0f, 0.2f, -42.2f);
                    homeCamYaw = 12f;
                    homeCamPitch = 56f;
                    homeCamDist = 35.0f;
                }
                else
                {
                    HomeBrushItemId = 0;
                    HomeSelectedUid = 0;
                    HomeMovingUid = 0;
                    homeTouchFinger = -1;
                    homeTouchPanning = false;
                    homePinchPrevDist = -1f;
                    if (homeGhostRoot != null) homeGhostRoot.gameObject.SetActive(false);
                    if (homeGhostTile != null) homeGhostTile.gameObject.SetActive(false);
                }
            }

            UpdateHomeRoofFade(deltaTime);
            UpdateHomeFurnitureAnimsAndLights(deltaTime);

            if (!HomeCameraActive)
            {
                if (homeSelectRing != null && homeSelectRing.gameObject.activeSelf) homeSelectRing.gameObject.SetActive(false);
                if (homeGhostTile != null && homeGhostTile.gameObject.activeSelf) homeGhostTile.gameObject.SetActive(false);
                return;
            }

            UpdateHomeDiyPointerAndInput(deltaTime);
        }

        void UpdateHomeRoofFade(float deltaTime)
        {
            bool hasMe = TryGetActorPosition(client.PlayerId, out Vector3 me);
            bool insideCottage = hasMe &&
                                 me.x >= 40.3f && me.x <= 53.7f && me.z >= -43.7f && me.z <= -30.3f && me.y < 3.6f;
            bool blockingSight = false;
            if (!Aerial.Active && !OverviewPosition.HasValue && !HomeCameraActive && Camera != null)
            {
                var roofBox = new OccluderBox { MinX = 40.4f, MaxX = 53.6f, MinY = 3.2f, MaxY = 6.3f, MinZ = -43.6f, MaxZ = -30.4f };
                Vector3 eye = Camera.transform.position;
                Vector3 target = me + Vector3.up * 0.8f;
                if ((eye.x >= 40.4f && eye.x <= 53.6f && eye.z >= -43.6f && eye.z <= -30.4f && eye.y < 7.0f) ||
                    (hasMe && ParkOcclusionMath.SegmentBox(eye.x, eye.y, eye.z, target.x, target.y, target.z, in roofBox, 0f, out _, out _)))
                    blockingSight = true;
            }
            bool hideRoof = (HomeCameraActive || insideCottage || blockingSight) && !Aerial.Active && !OverviewPosition.HasValue;
            if (homeNameBoard != null && homeNameBoard.gameObject.activeSelf == hideRoof)
                homeNameBoard.gameObject.SetActive(!hideRoof);
            for (int i = 0; i < homeWallGroups.Count; i++)
            {
                HomeWallGroup wg = homeWallGroups[i];
                if (wg.Group == null) continue;
                bool hide = false;
                if (!Aerial.Active && !OverviewPosition.HasValue && Camera != null)
                {
                    if (HomeCameraActive)
                    {
                        hide = wg.IsSouth && Camera.transform.position.z < CottageCenter.z - 1.5f;
                    }
                    else if (hasMe)
                    {
                        Vector3 eye = Camera.transform.position;
                        Vector3 target = me + Vector3.up * 0.8f;
                        hide = ParkOcclusionMath.SegmentBox(eye.x, eye.y, eye.z, target.x, target.y, target.z, in wg.Box, 0.15f, out _, out _);
                    }
                }
                if (wg.Group.gameObject.activeSelf == hide)
                    wg.Group.gameObject.SetActive(!hide);
            }
            float wantAlpha = hideRoof ? 0f : 1f;
            for (int i = 0; i < homeRoofParts.Count; i++)
            {
                HomeRoofPart p = homeRoofParts[i];
                if (p.Renderer == null || p.Material == null) continue;
                p.Alpha = Mathf.MoveTowards(p.Alpha, wantAlpha, deltaTime * 7.5f);
                Color c = p.BaseColor;
                c.a = p.Alpha;
                p.Material.color = c;
                bool show = p.Alpha > 0.02f;
                if (p.Renderer.enabled != show) p.Renderer.enabled = show;
                p.Renderer.shadowCastingMode = p.Alpha > 0.85f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        void UpdateHomeFurnitureAnimsAndLights(float deltaTime)
        {
            float nightFactor = Weather != null ? Weather.TimeLook.LampGlow : 0f;
            float baseGlow = Mathf.Max(0.42f, nightFactor);
            foreach (HomeFurnitureVisual vis in homeVisuals.Values)
            {
                if (vis.Root == null) continue;
                if (vis.PopTimer > 0f)
                {
                    vis.PopTimer = Mathf.Max(0f, vis.PopTimer - deltaTime);
                    float t = 1f - vis.PopTimer / 0.30f;
                    float s = vis.PopTimer <= 0f ? 1f : (t < 0.7f ? Mathf.Lerp(0.25f, 1.12f, t / 0.7f) : Mathf.Lerp(1.12f, 1.0f, (t - 0.7f) / 0.3f));
                    vis.Root.localScale = Vector3.one * s;
                }
                if (vis.WarmLight != null)
                {
                    bool on = vis.Lit;
                    if (vis.WarmLight.enabled != on) vis.WarmLight.enabled = on;
                    if (on)
                    {
                        float flicker = vis.Def.Interact == HomeInteractKind.Fireplace ? 0.92f + Mathf.Sin(Time.time * 7.5f + vis.Uid) * 0.08f : 1f;
                        vis.WarmLight.intensity = (1.1f + nightFactor * 1.4f) * flicker;
                    }
                    if (vis.BulbMat != null)
                    {
                        if (vis.BulbMat.HasProperty("_Glow"))
                        {
                            vis.BulbMat.SetColor("_Color", new Color(0.75f, 0.75f, 0.78f, 1f));
                            vis.BulbMat.SetColor("_GlowColor", vis.LightColor);
                            vis.BulbMat.SetFloat("_Glow", on ? baseGlow : 0f);
                            vis.BulbMat.SetFloat("_Boost", 2.1f);
                        }
                        else
                        {
                            vis.BulbMat.color = on ? vis.LightColor : new Color(0.55f, 0.55f, 0.58f, 1f);
                        }
                    }
                }
            }
        }

        void UpdateHomeDiyPointerAndInput(float deltaTime)
        {
            Vector2 pointerPos = default;
            bool hasPointerRay = false;
            bool triggerPlaceOrSelect = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                Touch t0 = default, t1 = default;
                int activeHits = 0;
                bool endedTap = false;
                Vector2 endedPos = default;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId);
                    if (t.fingerId == homeTouchFinger && t.phase == TouchPhase.Ended)
                    {
                        if (!homeTouchPanning && !overUi && !CameraInputBlocked)
                        {
                            endedTap = true;
                            endedPos = t.position;
                        }
                        homeTouchFinger = -1;
                        homeTouchPanning = false;
                        continue;
                    }
                    if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled || overUi) continue;
                    if (activeHits == 0) t0 = t;
                    else if (activeHits == 1) t1 = t;
                    activeHits++;
                }

                if (activeHits >= 2 && !CameraInputBlocked)
                {
                    homeTouchFinger = -1;
                    homeTouchPanning = false;
                    float dist = (t0.position - t1.position).magnitude;
                    Vector2 mid = (t0.position + t1.position) * 0.5f;
                    float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
                    float cm = 2.54f / dpi;
                    if (homePinchPrevDist >= 0f)
                    {
                        homeCamDist = Mathf.Clamp(homeCamDist - (dist - homePinchPrevDist) * cm * 4.5f, 11f, 38f);
                        Vector2 dm = mid - homePinchPrevMid;
                        float sens = PartySettings.CameraSensitivity;
                        homeCamYaw += dm.x * cm * 22f * sens;
                        homeCamPitch = Mathf.Clamp(homeCamPitch - dm.y * cm * 16f * sens, 28f, 68f);
                    }
                    homePinchPrevDist = dist;
                    homePinchPrevMid = mid;
                }
                else
                {
                    homePinchPrevDist = -1f;
                    if (activeHits == 1 && !CameraInputBlocked)
                    {
                        if (homeTouchFinger != t0.fingerId)
                        {
                            homeTouchFinger = t0.fingerId;
                            homeTouchStart = t0.position;
                            homeTouchPanning = false;
                        }
                        else if (t0.phase == TouchPhase.Moved)
                        {
                            float dpi = Screen.dpi > 1f ? Screen.dpi : 160f;
                            float dragPx = (t0.position - homeTouchStart).magnitude;
                            if (!homeTouchPanning && dragPx > Mathf.Max(14f, dpi * 0.08f))
                                homeTouchPanning = true;
                            if (homeTouchPanning)
                            {
                                Vector3 fwd = Quaternion.Euler(0f, homeCamYaw, 0f) * Vector3.forward;
                                Vector3 right = Quaternion.Euler(0f, homeCamYaw, 0f) * Vector3.right;
                                fwd.y = 0f; right.y = 0f;
                                if (fwd.sqrMagnitude > 1e-4f) fwd.Normalize();
                                if (right.sqrMagnitude > 1e-4f) right.Normalize();
                                float panScale = homeCamDist * 0.00145f;
                                homeCamFocus -= (right * t0.deltaPosition.x + fwd * t0.deltaPosition.y) * panScale;
                                homeCamFocus.x = Mathf.Clamp(homeCamFocus.x, 31f, 53f);
                                homeCamFocus.z = Mathf.Clamp(homeCamFocus.z, -47f, -26f);
                            }
                        }
                    }
                    else if (activeHits == 0)
                    {
                        homeTouchFinger = -1;
                        homeTouchPanning = false;
                    }
                }

                if (endedTap)
                {
                    pointerPos = endedPos;
                    hasPointerRay = true;
                    triggerPlaceOrSelect = true;
                }
                else if (activeHits == 1 && !homeTouchPanning && !CameraInputBlocked)
                {
                    pointerPos = t0.position;
                    hasPointerRay = true;
                }
            }
            else
            {
                homeTouchFinger = -1;
                homeTouchPanning = false;
                homePinchPrevDist = -1f;
                if (!CameraInputBlocked)
                {
                    Vector3 fwd = Quaternion.Euler(0f, homeCamYaw, 0f) * Vector3.forward;
                    Vector3 right = Quaternion.Euler(0f, homeCamYaw, 0f) * Vector3.right;
                    fwd.y = 0f; right.y = 0f;
                    if (fwd.sqrMagnitude > 1e-4f) fwd.Normalize();
                    if (right.sqrMagnitude > 1e-4f) right.Normalize();

                    float h = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                    float v = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                    if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
                    {
                        homeCamFocus += (right * h + fwd * v).normalized * (12f * deltaTime);
                        homeCamFocus.x = Mathf.Clamp(homeCamFocus.x, 31f, 53f);
                        homeCamFocus.z = Mathf.Clamp(homeCamFocus.z, -47f, -26f);
                    }

                    if (Input.GetMouseButtonDown(1)) rightDragDist = 0f;
                    if (Input.GetMouseButton(1))
                    {
                        float dx = Input.GetAxis("Mouse X"), dy = Input.GetAxis("Mouse Y");
                        float sens = PartySettings.CameraSensitivity;
                        rightDragDist += Mathf.Abs(dx) + Mathf.Abs(dy);
                        homeCamYaw += dx * 4.2f * sens;
                        homeCamPitch = Mathf.Clamp(homeCamPitch - dy * 3.0f * sens, 28f, 68f);
                    }
                    if (Input.GetMouseButtonUp(1) && rightDragDist < 0.25f)
                    {
                        if (HomeBrushItemId > 0 || HomeMovingUid > 0)
                        {
                            SelectHomeBrush(0);
                            PlayUi("close");
                        }
                    }
                    float scroll = Input.mouseScrollDelta.y;
                    if (Mathf.Abs(scroll) > 0.01f)
                        homeCamDist = Mathf.Clamp(homeCamDist - scroll * 1.4f, 11f, 38f);

                    if (Input.GetKeyDown(KeyCode.R))
                        RotateHomeActive();
                }

                bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                pointerPos = Input.mousePosition;
                hasPointerRay = !pointerOverUi;
                triggerPlaceOrSelect = hasPointerRay && !CameraInputBlocked && Input.GetMouseButtonDown(0);
            }

            int activeItem = 0;
            if (HomeMovingUid > 0)
            {
                HomePlacement moving = PartySettings.Home.FindByUid(HomeMovingUid);
                if (moving != null) activeItem = moving.ItemId;
                else HomeMovingUid = 0;
            }
            else if (HomeBrushItemId > 0)
            {
                activeItem = HomeBrushItemId;
            }

            bool hasHit = false;
            Vector3 hitWorld = default;
            if (HomeShotHoverGridX.HasValue && HomeShotHoverGridZ.HasValue)
            {
                hoverGridX = HomeShotHoverGridX.Value;
                hoverGridZ = HomeShotHoverGridZ.Value;
                hasHit = true;
            }
            else if (hasPointerRay && Camera != null)
            {
                Ray ray = Camera.ScreenPointToRay(pointerPos);
                var plane = new Plane(Vector3.up, new Vector3(0f, 0.03f, 0f));
                if (plane.Raycast(ray, out float enter) && enter > 0.2f && enter < 140f)
                {
                    hitWorld = ray.GetPoint(enter);
                    hasHit = true;
                    if (activeItem > 0 && PartyHomeCatalog.TryGetItem(activeItem, out HomeItemDef def))
                    {
                        PartyHomeState.GetFootprint(def, HomeBrushRotSteps, out int fw, out int fd);
                        hoverGridX = Mathf.RoundToInt(hitWorld.x - PartyHomeState.GridOriginX - fw * 0.5f);
                        hoverGridZ = Mathf.RoundToInt(hitWorld.z - PartyHomeState.GridOriginZ - fd * 0.5f);
                    }
                    else
                    {
                        PartyHomeState.WorldToGrid(hitWorld.x, hitWorld.z, out hoverGridX, out hoverGridZ);
                    }
                }
            }

            if (activeItem > 0 && PartyHomeCatalog.TryGetItem(activeItem, out HomeItemDef ghostDef))
            {
                PartyHomeState.GetFootprint(ghostDef, HomeBrushRotSteps, out int fw, out int fd);
                bool canPlace = PartySettings.Home.CanPlace(activeItem, hoverGridX, hoverGridZ, HomeBrushRotSteps, HomeMovingUid > 0 ? HomeMovingUid : -1);
                UpdateHomeGhost(in ghostDef, hoverGridX, hoverGridZ, fw, fd, HomeBrushRotSteps, canPlace);

                if (hasHit && !HomeShotHoverGridX.HasValue && triggerPlaceOrSelect)
                {
                    if (HomeMovingUid > 0)
                    {
                        int uid = HomeMovingUid;
                        if (PartySettings.Home.TryMove(uid, hoverGridX, hoverGridZ, HomeBrushRotSteps))
                        {
                            PartySettings.Save();
                            HomeMovingUid = 0;
                            HomeSelectedUid = uid;
                            RebuildHomeFurniture(uid);
                            NotifyHomeLayoutChanged();
                            PartyHomeState.GridToWorldCenter(hoverGridX, hoverGridZ, fw, fd, out float cx, out float cz);
                            fx.DressUpMagic(new Vector3(cx, 0.5f, cz));
                            PlayUi("spring");
                            OnHomeToast?.Invoke("已移动到新位置！");
                            OnHomeStateChanged?.Invoke();
                        }
                        else
                        {
                            PlayUi("hover");
                            OnHomeToast?.Invoke("这里摆不下哦，找绿框空位再试~");
                        }
                    }
                    else
                    {
                        if (PartySettings.Home.TryPlace(activeItem, hoverGridX, hoverGridZ, HomeBrushRotSteps, out HomePlacement placed))
                        {
                            PartySettings.Save();
                            PartySettings.RecordQuestProgress(4, 1);
                            HomeSelectedUid = placed.Uid;
                            RebuildHomeFurniture(placed.Uid);
                            NotifyHomeLayoutChanged();
                            PartyHomeState.GridToWorldCenter(hoverGridX, hoverGridZ, fw, fd, out float cx, out float cz);
                            fx.DressUpMagic(new Vector3(cx, 0.5f, cz));
                            PlayUi("coin");
                            OnHomeToast?.Invoke("成功摆放「" + ghostDef.Name + "」！");
                            OnHomeStateChanged?.Invoke();
                        }
                        else
                        {
                            PlayUi("hover");
                            string reason = PartySettings.Home.CountPlaced(activeItem) >= ghostDef.MaxCopies
                                ? "「" + ghostDef.Name + "」最多同时摆放 " + ghostDef.MaxCopies + " 个哦"
                                : (ghostDef.ZoneRule == HomeZoneRule.IndoorOnly ? "这件家具只能摆在小木屋室内哦~"
                                : (ghostDef.ZoneRule == HomeZoneRule.OutdoorOnly ? "这件物件只能摆在户外大庭院哦~" : "此处已有家具或墙体，换个绿框位置试试~"));
                            OnHomeToast?.Invoke(reason);
                        }
                    }
                }
            }
            else
            {
                if (homeGhostRoot != null && homeGhostRoot.gameObject.activeSelf)
                    homeGhostRoot.gameObject.SetActive(false);
                if (homeGhostTile != null && homeGhostTile.gameObject.activeSelf)
                    homeGhostTile.gameObject.SetActive(false);

                if (hasHit && !HomeShotHoverGridX.HasValue && triggerPlaceOrSelect)
                {
                    HomePlacement hit = PartySettings.Home.FindAtCell(hoverGridX, hoverGridZ);
                    HomeSelectedUid = hit != null ? hit.Uid : 0;
                    PlayUi("click");
                    OnHomeStateChanged?.Invoke();
                }
            }
#endif
            UpdateHomeSelectionRing();
        }

        void UpdateHomeGhost(in HomeItemDef def, int gx, int gz, int fw, int fd, int rotSteps, bool valid)
        {
            if (homeGhostRoot == null) return;
            if (!homeGhostRoot.gameObject.activeSelf) homeGhostRoot.gameObject.SetActive(true);
            if (ghostBuiltItemId != def.Id)
            {
                ghostBuiltItemId = def.Id;
                ghostRenderers.Clear();
                if (ghostModelGo != null) Object.Destroy(ghostModelGo);
                ghostModelGo = InstantiateHomeFurnitureModel(in def, homeGhostRoot, 0, Vector3.zero, false);
                if (ghostModelGo != null)
                {
                    foreach (Renderer r in ghostModelGo.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        r.receiveShadows = false;
                        ghostRenderers.Add(r);
                    }
                }
            }
            PartyHomeState.GridToWorldCenter(gx, gz, fw, fd, out float wx, out float wz);
            bool indoor = PartyHomeState.GetZone(gx, gz) == HomeZone.Indoor;
            float floorY = indoor ? IndoorFloorY : CourtyardFloorY;
            float gy = floorY + (def.IsRug ? 0.008f : 0.01f);
            var target = new Vector3(wx, gy, wz);
            if (homeGhostTile != null)
            {
                if (!homeGhostTile.gameObject.activeSelf) homeGhostTile.gameObject.SetActive(true);
                homeGhostTile.localPosition = new Vector3(wx, floorY + 0.025f, wz);
                homeGhostTile.localScale = new Vector3(Mathf.Max(0.88f, fw - 0.04f), Mathf.Max(0.88f, fd - 0.04f), 1f);
                if (homeGhostTileMat != null)
                {
                    homeGhostTileMat.color = valid ? new Color(0.14f, 0.98f, 0.48f, 0.72f) : new Color(1.00f, 0.24f, 0.24f, 0.74f);
                    homeGhostTileMat.SetColor("_EmissionColor", valid ? new Color(0.10f, 0.85f, 0.36f) : new Color(0.95f, 0.16f, 0.16f));
                }
            }
            if (ghostModelGo != null)
            {
                bool custom = ghostModelGo.name.StartsWith("Custom", System.StringComparison.Ordinal);
                ghostModelGo.transform.localPosition = Vector3.zero;
                ghostModelGo.transform.localRotation = Quaternion.Euler(0f, rotSteps * 90f, 0f);
                homeGhostRoot.localPosition = Vector3.zero;
                if (custom)
                {
                    ghostModelGo.transform.position = target;
                }
                else if (TryRenderBounds(ghostModelGo.transform, out Bounds b))
                {
                    Vector3 delta = target - b.center;
                    delta.y = target.y - b.min.y;
                    ghostModelGo.transform.position += delta;
                }
                Material ghostMat = assets.GetMaterial(valid ? "home_ghost_ok" : "home_ghost_bad");
                if (ghostMat != null)
                {
                    for (int i = 0; i < ghostRenderers.Count; i++)
                    {
                        Renderer r = ghostRenderers[i];
                        int n = r.sharedMaterials.Length;
                        if (n <= 1) r.sharedMaterial = ghostMat;
                        else
                        {
                            var arr = new Material[n];
                            for (int m = 0; m < n; m++) arr[m] = ghostMat;
                            r.sharedMaterials = arr;
                        }
                    }
                }
            }
        }

        void UpdateHomeSelectionRing()
        {
            if (homeSelectRing == null) return;
            HomePlacement sel = HomeSelectedUid > 0 ? PartySettings.Home.FindByUid(HomeSelectedUid) : null;
            if (sel == null || !HomeCameraActive || HomeBrushItemId > 0 || HomeMovingUid > 0 || !PartyHomeCatalog.TryGetItem(sel.ItemId, out HomeItemDef def))
            {
                if (homeSelectRing.gameObject.activeSelf) homeSelectRing.gameObject.SetActive(false);
                return;
            }
            if (!homeSelectRing.gameObject.activeSelf) homeSelectRing.gameObject.SetActive(true);
            PartyHomeState.GetFootprint(def, sel.RotSteps, out int fw, out int fd);
            PartyHomeState.GridToWorldCenter(sel.GridX, sel.GridZ, fw, fd, out float wx, out float wz);
            bool indoor = PartyHomeState.GetZone(sel.GridX, sel.GridZ) == HomeZone.Indoor;
            float gy = indoor ? IndoorFloorY : CourtyardFloorY;
            homeSelectRing.localPosition = new Vector3(wx, gy, wz);
            float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.05f;
            float rad = Mathf.Max(fw, fd) * 0.62f * pulse;
            homeSelectRing.localScale = new Vector3(rad, 1f, rad);
        }

        void UpdateHomeCamera(float deltaTime)
        {
            marker.gameObject.SetActive(false);
            Quaternion rot = Quaternion.Euler(homeCamPitch, homeCamYaw, 0f);
            Vector3 desiredPos = homeCamFocus - (rot * Vector3.forward) * homeCamDist;
            Camera.transform.position = Vector3.Lerp(Camera.transform.position, desiredPos, 1f - Mathf.Exp(-10f * deltaTime));
            Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(homeCamFocus - Camera.transform.position), 1f - Mathf.Exp(-10f * deltaTime));
        }

        public void SelectHomePlacement(int uid)
        {
            HomeBrushItemId = 0;
            HomeMovingUid = 0;
            HomeSelectedUid = uid;
            OnHomeStateChanged?.Invoke();
        }

        public void SelectHomeBrush(int itemId)
        {
            HomeMovingUid = 0;
            HomeBrushItemId = itemId;
            if (itemId > 0) HomeSelectedUid = 0;
            OnHomeStateChanged?.Invoke();
        }

        public void RotateHomeActive()
        {
            if (HomeBrushItemId > 0 || HomeMovingUid > 0)
            {
                HomeBrushRotSteps = (HomeBrushRotSteps + 1) & 3;
                PlayUi("click");
                OnHomeStateChanged?.Invoke();
                return;
            }
            if (HomeSelectedUid > 0)
            {
                if (PartySettings.Home.TryRotate(HomeSelectedUid))
                {
                    PartySettings.Save();
                    RebuildHomeFurniture(HomeSelectedUid);
                    NotifyHomeLayoutChanged();
                    PlayUi("click");
                    OnHomeStateChanged?.Invoke();
                }
                else
                {
                    PlayUi("hover");
                    OnHomeToast?.Invoke("旋转后挨着墙体/其他家具放不下哦，试试先点移动~");
                }
            }
            else
            {
                HomeBrushRotSteps = (HomeBrushRotSteps + 1) & 3;
                PlayUi("click");
                OnHomeStateChanged?.Invoke();
            }
        }

        public void StartMoveSelectedHomeItem()
        {
            if (HomeSelectedUid <= 0) return;
            HomePlacement sel = PartySettings.Home.FindByUid(HomeSelectedUid);
            if (sel == null) return;
            HomeBrushItemId = 0;
            HomeMovingUid = sel.Uid;
            HomeBrushRotSteps = sel.RotSteps;
            PlayUi("click");
            OnHomeToast?.Invoke("请点击地面新格子来移动位置（右键可取消）");
            OnHomeStateChanged?.Invoke();
        }

        public void DeleteSelectedHomeItem()
        {
            if (HomeSelectedUid <= 0) return;
            if (PartySettings.Home.TryRemove(HomeSelectedUid))
            {
                PartySettings.Save();
                HomeSelectedUid = 0;
                HomeMovingUid = 0;
                RebuildHomeFurniture(0);
                NotifyHomeLayoutChanged();
                PlayUi("close");
                OnHomeToast?.Invoke("已将该家具收进仓库");
                OnHomeStateChanged?.Invoke();
            }
        }

        public void ResetHomeToDefault()
        {
            HomeBrushItemId = 0;
            HomeSelectedUid = 0;
            HomeMovingUid = 0;
            PartySettings.Home.ApplyStarterLayout(true);
            PartySettings.Save();
            RebuildHomeFurniture(0);
            NotifyHomeLayoutChanged();
            fx.DressUpMagic(CottageCenter + Vector3.up * 0.8f);
            PlayUi("start");
            OnHomeToast?.Invoke("已恢复温馨默认布置！（已解锁家具全部保留）");
            OnHomeStateChanged?.Invoke();
        }

        public void ClearHomeAll()
        {
            HomeBrushItemId = 0;
            HomeSelectedUid = 0;
            HomeMovingUid = 0;
            PartySettings.Home.ClearAll();
            PartySettings.Save();
            RebuildHomeFurniture(0);
            NotifyHomeLayoutChanged();
            PlayUi("close");
            OnHomeToast?.Invoke("已清空小屋与庭院，自由搭建开始吧！");
            OnHomeStateChanged?.Invoke();
        }

        public void SetHomeStyle(int styleId)
        {
            PartySettings.Home.SetStyle(styleId);
            PartySettings.Save();
            PartySettings.RecordQuestProgress(4, 1);
            ApplyHomeStyleVisuals();
            NotifyHomeLayoutChanged();
            fx.DressUpMagic(CottageCenter + Vector3.up * 1.4f);
            PlayUi("spring");
            OnHomeToast?.Invoke("小屋风格已切换为「" + PartyHomeCatalog.GetStyle(styleId).Name + "」！");
            OnHomeStateChanged?.Invoke();
        }

        public void OrbitHomeCamera(float deltaYaw)
        {
            homeCamYaw += deltaYaw;
            PlayUi("click");
        }

        public bool TryFindNearestHomeFurniture(Vector3 playerPos, out HomeFurnitureOption option)
        {
            option = default;
            float bestD2 = 2.4f * 2.4f;
            HomeFurnitureVisual best = null;
            foreach (HomeFurnitureVisual vis in homeVisuals.Values)
            {
                if (vis.Def.Interact == HomeInteractKind.None) continue;
                if (Mathf.Abs(vis.WorldCenter.y - playerPos.y) > 1.8f) continue;
                float dx = vis.WorldCenter.x - playerPos.x;
                float dz = vis.WorldCenter.z - playerPos.z;
                float d2 = dx * dx + dz * dz;
                if (d2 <= bestD2)
                {
                    bestD2 = d2;
                    best = vis;
                }
            }
            if (best == null) return false;
            option = new HomeFurnitureOption
            {
                Uid = best.Uid,
                Verb = (HomeSitActive && best.Uid == homeSitUid) ? "起身" : best.Def.InteractVerb,
                Name = best.Def.Name,
                WorldPos = best.WorldCenter + Vector3.up * Mathf.Clamp(best.Def.SizeY * 0.72f, 0.75f, 1.85f)
            };
            return true;
        }

        public void InteractHomeFurniture(int uid, PartyInputSource input, PartyHud hud)
        {
            if (!homeVisuals.TryGetValue(uid, out HomeFurnitureVisual vis)) return;
            vis.PopTimer = 0.28f;
            HomeItemDef def = vis.Def;
            switch (def.Interact)
            {
                case HomeInteractKind.Sit:
                case HomeInteractKind.Sleep:
                {
                    if (HomeSitActive && homeSitUid == uid)
                    {
                        ClearHomeSit();
                        PlayUi("click");
                        hud?.Toast("站起身伸了个懒腰~");
                        break;
                    }
                    Play("park_sit", vis.WorldCenter, 0.75f, uid);
                    HomePlacement pl = PartySettings.Home.FindByUid(uid);
                    float rotDeg = pl != null ? pl.RotSteps * 90f : 0f;
                    Vector3 sitFwd = Quaternion.Euler(0f, rotDeg, 0f) * Vector3.forward;
                    Vector3 sitRight = Quaternion.Euler(0f, rotDeg, 0f) * Vector3.right;
                    if (def.Id == 22)
                    {
                        homeSitPos = vis.WorldCenter + sitRight * 0.90f + Vector3.up * 0.76f;
                        homeSitYaw = rotDeg - 90f;
                    }
                    else
                    {
                        float forwardOffset;
                        float upOffset;
                        if (def.Interact == HomeInteractKind.Sleep)
                        {
                            forwardOffset = 0.04f;
                            upOffset = 0.44f;
                        }
                        else if (def.Id == 6 || def.Id == 7)
                        {
                            forwardOffset = 0.16f;
                            upOffset = 0.74f;
                        }
                        else if (def.Id == 9)
                        {
                            forwardOffset = 0.56f;
                            upOffset = 0.68f;
                        }
                        else if (def.Id == 18)
                        {
                            forwardOffset = 0.62f;
                            upOffset = 0.68f;
                        }
                        else if (def.Id == 8)
                        {
                            forwardOffset = 0.12f;
                            upOffset = 0.72f;
                        }
                        else
                        {
                            forwardOffset = 0.06f;
                            upOffset = 0.68f;
                        }
                        homeSitPos = vis.WorldCenter + sitFwd * forwardOffset + Vector3.up * upOffset;
                        homeSitYaw = rotDeg;
                    }
                    homeSitUid = uid;
                    homeSitSleep = def.Interact == HomeInteractKind.Sleep;
                    homeSitFloorY = vis.FloorY;
                    homeSitBodyOrigin = TryGetActorPosition(client.PlayerId, out Vector3 mePos) ? mePos : vis.WorldCenter;
                    HomeSitActive = true;
                    SyncLocalPose(homeSitSleep ? PartyPlayerPoseKind.Sleep : PartyPlayerPoseKind.Sit, homeSitPos, homeSitYaw, homeSitFloorY, homeSitUid);
                    fx.Hearts(homeSitPos + Vector3.up * 0.65f, 8);
                    hud?.Toast(def.InteractToast);
                    break;
                }
                case HomeInteractKind.Lamp:
                case HomeInteractKind.Fireplace:
                {
                    bool lit = PartySettings.Home.ToggleLit(uid);
                    vis.Lit = lit;
                    PartySettings.Save();
                    NotifyHomeLayoutChanged();
                    PlayUi("click");
                    fx.Hearts(vis.WorldCenter + Vector3.up * 0.9f, lit ? 5 : 2);
                    string obj = def.Interact == HomeInteractKind.Fireplace ? "壁炉火焰" : def.Name;
                    hud?.Toast(lit ? ("点亮了" + obj + "，暖洋洋的~") : ("关闭了" + obj));
                    break;
                }
                case HomeInteractKind.Wardrobe:
                    PlayUi("open");
                    hud?.OpenWardrobe();
                    break;
                case HomeInteractKind.PetNook:
                    PlayUi("coin");
                    TriggerHomePetNook(vis.WorldCenter);
                    SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHomeFurniture, vis.WorldCenter);
                    fx.Hearts(vis.WorldCenter + Vector3.up * 0.8f, 10);
                    hud?.Toast(def.InteractToast);
                    break;
                case HomeInteractKind.Fountain:
                    PlayUi("coin");
                    fx.WaterSplash(vis.WorldCenter + Vector3.up * 0.6f, 12);
                    fx.Confetti(vis.WorldCenter + Vector3.up * 0.9f);
                    SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHomeFurniture, vis.WorldCenter);
                    hud?.Toast(def.InteractToast);
                    break;
                default:
                    PlayUi("spring");
                    fx.DressUpMagic(vis.WorldCenter + Vector3.up * 0.65f);
                    SendWorldAction(PartyWorldActionKind.PropFx, (int)InteractKind.PropHomeFurniture, vis.WorldCenter);
                    hud?.Toast(def.InteractToast);
                    break;
            }
        }

        void DisposeHome()
        {
            foreach (HomeFurnitureVisual vis in homeVisuals.Values) DestroyFurnitureVisual(vis);
            homeVisuals.Clear();
            for (int i = 0; i < homeRoofParts.Count; i++)
                if (homeRoofParts[i].Material != null) Object.Destroy(homeRoofParts[i].Material);
            homeRoofParts.Clear();
            homeWallGroups.Clear();
            if (homeWallMat != null) Object.Destroy(homeWallMat);
            if (homeTrimMat != null) Object.Destroy(homeTrimMat);
            if (homeFloorMat != null) Object.Destroy(homeFloorMat);
            if (homeLawnMat != null) Object.Destroy(homeLawnMat);
            if (homeSelectRingMat != null) Object.Destroy(homeSelectRingMat);
            if (homeGhostTileMat != null) Object.Destroy(homeGhostTileMat);
        }

        public struct HomeFurnitureOption
        {
            public int Uid;
            public string Verb;
            public string Name;
            public Vector3 WorldPos;
        }
    }
}
