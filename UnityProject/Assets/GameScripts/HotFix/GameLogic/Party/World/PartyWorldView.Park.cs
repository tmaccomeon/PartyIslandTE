using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 游乐园画面层搭建：桥、大门、引导路、招牌、指路牌、10 种设施静态几何与装饰物。
    /// 全部位置来自 PartyParkLevel 和 ParkDecorPlan，不改动逻辑。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        sealed class FadeTarget
        {
            public int Group;
            public int BlockIndex;
            public bool IsRoof;
            public bool HideOnly;
            public Vector3 Center;
            public Renderer Renderer;
            public Material Material;
            public Color BaseColor;
            public float Alpha = 1f;
        }

        sealed class DoorVisual
        {
            public Vector3 Center;
            public Transform Hinge;
            public float Angle;
            public bool Open;
        }

        sealed class TrampolineVisual
        {
            public Vector3 Center;
            public TrampolineBed Bed;
            public float BounceTimer;
            public float BounceStrength;
        }

        sealed class SwingVisual
        {
            public Transform Pivot;
            public float PrevAngle;
            public float CurrAngle;
        }

        struct WaterfallSpot
        {
            public Vector3 Position;
            public Vector3 Tangent;
            public float HalfWidth;
        }

        Transform parkRoot;
        readonly List<FadeTarget> parkFadeTargets = new List<FadeTarget>();
        readonly List<DoorVisual> parkDoors = new List<DoorVisual>();
        readonly List<TrampolineVisual> parkTrampolines = new List<TrampolineVisual>();
        readonly List<SwingVisual> parkSwings = new List<SwingVisual>();
        readonly List<Transform> parkCoasterCars = new List<Transform>();
        Transform ferrisRotor;
        readonly List<Transform> ferrisCabins = new List<Transform>();
        float prevFerrisDeg, currFerrisDeg;
        readonly List<Transform> parkBuoys = new List<Transform>();
        readonly List<Vector3> parkBuoyOrigins = new List<Vector3>();
        readonly List<Vector3> parkFountains = new List<Vector3>();
        readonly List<Vector3> mallFountains = new List<Vector3>();
        readonly List<WaterfallSpot> parkWaterfalls = new List<WaterfallSpot>();
        Material parkWaterfallMat, parkPoolWaterMat;
        ParkPolyline parkCoasterTrack;
        float prevCoasterS, currCoasterS;
        OccluderBox[] parkOccluders;
        readonly List<int> occluderHits = new List<int>();
        readonly Dictionary<int, GameObject> actorHeldItems = new Dictionary<int, GameObject>();
        readonly Dictionary<int, int> actorHeldCodes = new Dictionary<int, int>();

        void BuildPark()
        {
            parkRoot = new GameObject("ThemePark").transform;
            parkRoot.SetParent(root, false);
            parkOccluders = ParkOcclusionMath.BuildOccluders();

            BuildParkBlocks();
            BuildParkGateAndSigns();
            BuildParkRoadsAndWayposts();
            BuildParkRidesGeometry();
            BuildParkInteriors();
            BuildParkDecor();
        }

        GameObject ParkMesh(string name, Mesh mesh, Vector3 pos, string materialName, Transform parent = null, bool shadows = true)
        {
            Material mat = assets.GetMaterial(materialName);
            return ParkMeshMat(name, mesh, pos, mat != null ? mat : assets.GetMaterial("white"), parent, shadows);
        }

        GameObject ParkMeshMat(string name, Mesh mesh, Vector3 pos, Material mat, Transform parent = null, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : parkRoot, false);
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

        Material CloneFadeMaterial(string baseMatName, Color fallback)
        {
            Material src = assets.GetMaterial(baseMatName);
            Material m = src != null ? new Material(src) : new Material(assets.GetMaterial("white")) { color = fallback };
            m.SetFloat("_Mode", 2f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            return m;
        }

        void RegisterFadeRenderer(int group, int blockIndex, Renderer r, string fadeMatName, Color fallback, bool isRoof, Vector3 center)
        {
            Material mat = CloneFadeMaterial(fadeMatName, fallback);
            r.sharedMaterial = mat;
            parkFadeTargets.Add(new FadeTarget
            {
                Group = group,
                BlockIndex = blockIndex,
                IsRoof = isRoof,
                HideOnly = false,
                Center = center,
                Renderer = r,
                Material = mat,
                BaseColor = mat.color,
                Alpha = 1f
            });
        }

        void RegisterHideOnly(int group, Renderer r, Vector3 center)
        {
            if (r == null) return;
            parkFadeTargets.Add(new FadeTarget
            {
                Group = group,
                BlockIndex = -1,
                IsRoof = false,
                HideOnly = true,
                Center = center,
                Renderer = r,
                Alpha = 1f
            });
        }

        bool IsParkRoofFaded(int group)
        {
            for (int i = 0; i < parkFadeTargets.Count; i++)
            {
                FadeTarget ft = parkFadeTargets[i];
                if (ft.IsRoof && ft.Group == group && ft.Alpha < 0.7f) return true;
            }
            return false;
        }

        Transform SpawnParkModel(string modelName, Vector3 bottomCenter, float yaw, Vector3? fitSize, float uniformScale = 1f, Transform parent = null)
        {
            var holder = new GameObject(modelName).transform;
            holder.SetParent(parent != null ? parent : parkRoot, false);
            holder.localPosition = bottomCenter;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject prefab = assets.GetModel(modelName);
            if (prefab == null)
            {
                Vector3 boxSize = fitSize ?? new Vector3(0.6f, 0.8f, 0.6f) * uniformScale;
                ParkMesh("fallback-" + modelName, ParkMeshes.RoundedBox(boxSize, 0.05f), Vector3.up * (boxSize.y * 0.5f), "coral", holder);
                return holder;
            }

            GameObject inst = Object.Instantiate(prefab, holder, false);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Bounds b = default;
            bool hasBounds = false;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!hasBounds) return holder;

            // r.bounds 在 holder 下当前处于世界对齐状态，减去 holder.position 得到局部包围盒
            Vector3 localCenter = holder.InverseTransformPoint(b.center);
            Vector3 localMin = holder.InverseTransformPoint(b.min);
            Vector3 rawSize = new Vector3(Mathf.Max(0.01f, b.size.x), Mathf.Max(0.01f, b.size.y), Mathf.Max(0.01f, b.size.z));
            // 由于 holder 可能有 yaw 旋转，先重置旋转量局部包围盒更稳
            holder.localRotation = Quaternion.identity;
            b = default; hasBounds = false;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }
            localCenter = b.center - holder.position;
            localMin = b.min - holder.position;
            rawSize = new Vector3(Mathf.Max(0.01f, b.size.x), Mathf.Max(0.01f, b.size.y), Mathf.Max(0.01f, b.size.z));

            Vector3 scale;
            if (fitSize.HasValue)
            {
                Vector3 target = fitSize.Value;
                scale = new Vector3(target.x / rawSize.x, target.y / rawSize.y, target.z / rawSize.z);
            }
            else
            {
                ParkModelAsset meta = FindModelMeta(modelName);
                float k = meta != null && meta.SizeY > 0.01f ? (meta.SizeY * uniformScale) / rawSize.y : uniformScale;
                scale = Vector3.one * k;
            }
            inst.transform.localScale = scale;
            inst.transform.localPosition = new Vector3(-localCenter.x * scale.x, -localMin.y * scale.y, -localCenter.z * scale.z);
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return holder;
        }

        void BuildParkBlocks()
        {
            // 游乐园草岛底座（两块拼接沿 z=-4 与 x=56 零重叠；桥面略抬 1.8cm 压过草皮沿）
            Island(new Vector3(34f, -1f, -4f), new Vector3(74f, 0f, 20f), 0.35f, 0.35f, 0f, 0.35f);
            Island(new Vector3(34f, -1f, -20f), new Vector3(56f, -0.004f, -4.12f), 0.35f, 0f, 0.35f, 0.12f);

            // 大桥（x 16~34, z 6~10）
            var bridgeCenter = new Vector3(25f, -0.332f, 8f);
            GameObject bridgeDeck = ParkMesh("park-bridge-deck", PartyMeshes.Box(new Vector3(18f, 0.7f, 4f), 2f), bridgeCenter, "park_bridge_planks");
            bridgeDeck.GetComponent<Renderer>().material.mainTextureScale = new Vector2(2f, 9f);
            ParkMesh("park-bridge-rail-n", ParkMeshes.Railing(18f, 0.42f, 1.5f), new Vector3(25f, 0f, 9.9f), ParkAssetList.Metal);
            ParkMesh("park-bridge-rail-s", ParkMeshes.Railing(18f, 0.42f, 1.5f), new Vector3(25f, 0f, 6.1f), ParkAssetList.Metal);

            ParkBlock[] blocks = PartyParkLevel.Blocks;
            for (int i = 0; i < blocks.Length; i++)
            {
                ParkBlock b = blocks[i];
                Vector3 min = b.Box.Min.ToVector3(), max = b.Box.Max.ToVector3();
                Vector3 center = (min + max) * 0.5f, size = max - min;
                switch (b.Kind)
                {
                    case ParkBlockKind.Gate:
                        ParkMesh("park-gate-" + i, ParkMeshes.RoundedBox(size, 0.08f), center, i % 2 == 0 ? "coral" : "gold");
                        break;
                    case ParkBlockKind.Wall:
                    case ParkBlockKind.Roof:
                        {
                            bool isRoof = b.Kind == ParkBlockKind.Roof;
                            string prefix = isRoof ? ParkAssetList.RoofPrefix : ParkAssetList.WallPrefix;
                            string fadeName = prefix + b.Group + ParkAssetList.FadeSuffix;
                            GameObject go = ParkMesh("park-shell-" + i, PartyMeshes.Box(size, 2f), center, fadeName);
                            RegisterFadeRenderer(b.Group, i, go.GetComponent<Renderer>(), fadeName, Color.white, isRoof, center);
                            if (isRoof)
                            {
                                bool alongX = size.x >= size.z;
                                GameObject gable = ParkMesh("park-gable-" + i, ParkMeshes.GableRoof(size.x, size.z, 1.25f, 0.35f, 0.2f, alongX),
                                    new Vector3(center.x, max.y - 0.02f, center.z), fadeName);
                                RegisterFadeRenderer(b.Group, i, gable.GetComponent<Renderer>(), fadeName, Color.white, true, center);
                            }
                        }
                        break;
                    case ParkBlockKind.Floor:
                        ParkMesh("park-floor-" + i, PartyMeshes.Box(new Vector3(size.x, 0.04f, size.z), 2f),
                            new Vector3(center.x, 0.015f, center.z), b.Group == ParkGroup.Market ? ParkAssetList.FloorTile : ParkAssetList.FloorWood, null, false);
                        break;
                    case ParkBlockKind.Rock:
                        {
                            GameObject rock = ParkMesh("park-rock-" + i, ParkMeshes.RoundedBox(size, 0.1f, 3f), center, "park_rock");
                            rock.GetComponent<Renderer>().material.mainTextureScale = new Vector2(Mathf.Max(1f, size.x / 3f), Mathf.Max(1f, size.z / 3f));
                        }
                        break;
                    case ParkBlockKind.PoolFloor:
                        {
                            GameObject pf = ParkMesh("park-pool-floor-" + i, PartyMeshes.Box(size, 2f), center, ParkAssetList.PoolTile);
                            pf.GetComponent<Renderer>().material.mainTextureScale = new Vector2(size.x / 2f, size.z / 2f);
                        }
                        break;
                    case ParkBlockKind.PoolWall:
                        ParkMesh("park-pool-wall-" + i, PartyMeshes.Box(size, 2f), center + Vector3.up * 0.02f, ParkAssetList.PoolEdge);
                        break;
                    case ParkBlockKind.Stair:
                        ParkMesh("park-stair-" + i, ParkMeshes.RoundedBox(size, 0.04f), center, b.Group == ParkGroup.WaterPark ? "mint" : "stone_top");
                        break;
                    case ParkBlockKind.Tower:
                        ParkMesh("park-tower-" + i, ParkMeshes.RoundedBox(size, 0.08f), center, b.Group == ParkGroup.GlassWalk ? ParkAssetList.Metal : "stone");
                        break;
                    case ParkBlockKind.Deck:
                        ParkMesh("park-deck-" + i, ParkMeshes.RoundedBox(new Vector3(Mathf.Max(0.1f, size.x - 0.04f), size.y, Mathf.Max(0.1f, size.z - 0.04f)), 0.05f), center, "wood");
                        break;
                    case ParkBlockKind.Glass:
                        ParkMesh("park-glass-panel-" + i, ParkMeshes.GlassPanel(size), center, ParkAssetList.Glass, null, false);
                        ParkMesh("park-glass-frame-" + i, ParkMeshes.GlassFrame(size), center, ParkAssetList.Metal);
                        break;
                    case ParkBlockKind.Rail:
                        if (b.Group != ParkGroup.Bridge && b.Group != ParkGroup.FerrisWheel)
                            ParkMesh("park-rail-" + i, PartyMeshes.Box(size), center, ParkAssetList.Metal);
                        break;
                }
            }
            // 玻璃栈道支撑柱、东端电梯导柱与水滑梯入口门框（柱脚远离水滑梯滑道）
            foreach (float px in new[] { 64.5f, 67.2f, 69.8f })
            {
                float bottomY = -1.5f;
                float h = 5.8f - bottomY;
                foreach (float pz in new[] { -10.08f, -11.92f })
                    ParkMesh("park-glass-pillar", PartyMeshes.Box(new Vector3(0.24f, h, 0.24f)), new Vector3(px, bottomY + h * 0.5f, pz), ParkAssetList.Metal);
            }
            foreach (float ex in new[] { 70.82f, 73.18f })
                foreach (float pz in new[] { -11.94f, -10.06f })
                    ParkMesh("park-elev-guide", PartyMeshes.Box(new Vector3(0.18f, 8.95f, 0.18f)), new Vector3(ex, 2.975f, pz), "mint");
            foreach (float pz in new[] { -11.94f, -10.06f })
                ParkMesh("park-elev-top-x", PartyMeshes.Box(new Vector3(2.54f, 0.16f, 0.16f)), new Vector3(72.0f, 7.45f, pz), "mint");
            foreach (float ex in new[] { 70.82f, 73.18f })
                ParkMesh("park-elev-top-z", PartyMeshes.Box(new Vector3(0.16f, 0.16f, 2.06f)), new Vector3(ex, 7.45f, -11.0f), "mint");
            ParkMesh("park-wslide-post-l", PartyMeshes.Box(new Vector3(0.20f, 1.24f, 0.20f)), new Vector3(57.32f, 4.12f, -6.92f), ParkAssetList.Trim);
            ParkMesh("park-wslide-post-r", PartyMeshes.Box(new Vector3(0.20f, 1.24f, 0.20f)), new Vector3(59.18f, 4.12f, -6.92f), ParkAssetList.Trim);
            ParkMesh("park-wslide-lintel", PartyMeshes.Box(new Vector3(2.06f, 0.22f, 0.24f)), new Vector3(58.25f, 4.70f, -6.92f), ParkAssetList.Trim);
        }

        void BuildParkGateAndSigns()
        {
            // 大门顶部彩虹拱门（朝向东西，放在 (35, 3.85, 8)）
            Mesh archMesh = ParkMeshes.RainbowArch(2.0f, 2.75f, 0.45f, 14, ParkMeshes.RainbowColors.Length);
            var archGo = new GameObject("park-gate-rainbow");
            archGo.transform.SetParent(parkRoot, false);
            archGo.transform.localPosition = new Vector3(35f, 3.85f, 8f);
            archGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            archGo.AddComponent<MeshFilter>().sharedMesh = archMesh;
            var archRenderer = archGo.AddComponent<MeshRenderer>();
            var archMats = new Material[ParkMeshes.RainbowColors.Length];
            for (int b = 0; b < archMats.Length; b++)
            {
                Color32 c = ParkMeshes.RainbowColors[b];
                archMats[b] = ColorMaterial(new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1f));
            }
            archRenderer.sharedMaterials = archMats;

            foreach (ParkSignSpot spot in ParkDecorPlan.Signs)
            {
                string matName = SignMaterialForGroup(spot.Group);
                bool banner = spot.Group == ParkGroup.Gate;
                float w = banner ? 3.8f : 2.1f, h = banner ? 0.95f : 0.78f;
                var signHolder = new GameObject("park-sign-" + spot.Group).transform;
                signHolder.SetParent(parkRoot, false);
                signHolder.localPosition = new Vector3(spot.X, spot.Standing ? spot.Y + 1.35f : spot.Y, spot.Z);
                signHolder.localRotation = Quaternion.Euler(0f, spot.Yaw, 0f);

                if (spot.Standing)
                {
                    ParkMesh("post-l", PartyMeshes.Box(new Vector3(0.12f, 1.4f, 0.12f)), new Vector3(-w * 0.35f, -0.7f, 0f), "wood", signHolder);
                    ParkMesh("post-r", PartyMeshes.Box(new Vector3(0.12f, 1.4f, 0.12f)), new Vector3(w * 0.35f, -0.7f, 0f), "wood", signHolder);
                }
                ParkMesh("board", ParkMeshes.SignBoard(w, h, 0.09f, 0.12f), Vector3.zero, ParkAssetList.Trim, signHolder);
                MakeSignFace("face-front", w * 0.95f, h * 0.92f, new Vector3(0f, 0f, -0.052f), Quaternion.identity, matName, signHolder);
                if (spot.Standing)
                    MakeSignFace("face-back", w * 0.95f, h * 0.92f, new Vector3(0f, 0f, 0.052f), Quaternion.Euler(0f, 180f, 0f), matName, signHolder);
                if (spot.Group == ParkGroup.Market || spot.Group == ParkGroup.House || spot.Group == ParkGroup.Cafe)
                {
                    foreach (Renderer r in signHolder.GetComponentsInChildren<Renderer>(true))
                        RegisterHideOnly(spot.Group, r, signHolder.localPosition);
                }
            }

            // 主城桥头路牌（去游乐园）和游乐园西口路牌（回广场）
            Transform toPark = SpawnDirectionalSign("park-sign-to-park", new Vector3(15.2f, 1.15f, 5.2f), 25f, "park_sign_to_park");
            RegisterInteractiveProp(InteractKind.PropFlagSign, "看路牌", "前往游乐园", new Vector3(15.2f, 0f, 5.2f), toPark, 2.4f, 1.95f);
            Transform toPlaza = SpawnDirectionalSign("park-sign-to-plaza", new Vector3(36.4f, 1.15f, 5.9f), 25f, "park_sign_to_plaza");
            RegisterInteractiveProp(InteractKind.PropFlagSign, "看路牌", "返回主城广场", new Vector3(36.4f, 0f, 5.9f), toPlaza, 2.4f, 1.95f);
        }

        Transform SpawnDirectionalSign(string name, Vector3 pos, float yaw, string matName)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parkRoot, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            ParkMesh("post", PartyMeshes.Box(new Vector3(0.14f, 1.4f, 0.14f)), new Vector3(0f, -0.55f, 0f), "wood", holder);
            ParkMesh("board", ParkMeshes.SignBoard(1.8f, 0.68f, 0.08f, 0.1f), Vector3.zero, ParkAssetList.Trim, holder);
            MakeSignFace("face", 1.72f, 0.62f, new Vector3(0f, 0f, -0.048f), Quaternion.identity, matName, holder);
            return holder;
        }

        void MakeSignFace(string name, float w, float h, Vector3 localPos, Quaternion rot, string matName, Transform parent)
        {
            GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(face.GetComponent<Collider>());
            face.name = name;
            face.transform.SetParent(parent, false);
            face.transform.localPosition = localPos;
            face.transform.localRotation = rot;
            face.transform.localScale = new Vector3(w, h, 1f);
            Material mat = assets.GetMaterial(matName);
            face.GetComponent<Renderer>().sharedMaterial = mat != null ? mat : assets.GetMaterial("white");
        }

        static string SignMaterialForGroup(int group)
        {
            switch (group)
            {
                case ParkGroup.Gate: return "park_sign_banner";
                case ParkGroup.Market: return "park_sign_shop";
                case ParkGroup.House: return "park_sign_house";
                case ParkGroup.Cafe: return "park_sign_cafe";
                case ParkGroup.Rockery: return "park_sign_rockery";
                case ParkGroup.Slide: return "park_sign_slide";
                case ParkGroup.Trampoline: return "park_sign_trampoline";
                case ParkGroup.Swing: return "park_sign_swing";
                case ParkGroup.Coaster: return "park_sign_coaster";
                case ParkGroup.WaterPark: return "park_sign_waterpark";
                case ParkGroup.GlassWalk: return "park_sign_glasswalk";
                default: return "park_sign_banner";
            }
        }

        void BuildParkRoadsAndWayposts()
        {
            for (int i = 0; i < ParkDecorPlan.Roads.GetLength(0); i++)
            {
                float x0 = ParkDecorPlan.Roads[i, 0], z0 = ParkDecorPlan.Roads[i, 1];
                float x1 = ParkDecorPlan.Roads[i, 2], z1 = ParkDecorPlan.Roads[i, 3];
                var size = new Vector3(x1 - x0, 0.03f, z1 - z0);
                ParkMesh("park-road-" + i, PartyMeshes.Box(size, 2f), new Vector3((x0 + x1) * 0.5f, 0.015f, (z0 + z1) * 0.5f), "path", null, false);
            }

            foreach (ParkWaypost wp in ParkDecorPlan.Wayposts)
            {
                var post = new GameObject("park-waypost").transform;
                post.SetParent(parkRoot, false);
                post.localPosition = new Vector3(wp.X, 0f, wp.Z);
                ParkMesh("pole", PartyMeshes.Box(new Vector3(0.12f, 2.3f, 0.08f)), new Vector3(0f, 1.15f, 0f), "wood", post);
                for (int k = 0; k < wp.Lines.Length; k++)
                {
                    float y = 2.0f - k * 0.42f;
                    ParkMesh("plank-" + k, ParkMeshes.ArrowBoard(1.75f, 0.34f, 0.12f), new Vector3(0f, y, 0f), k % 2 == 0 ? "gold" : "mint", post);
                    AddWorldBoardFace(post, new Vector3(-0.08f, y, -0.068f), Quaternion.identity, 1.42f, 0.28f, wp.Lines[k], null, 28, 16, false);
                    AddWorldBoardFace(post, new Vector3(0.08f, y, 0.068f), Quaternion.Euler(0f, 180f, 0f), 1.42f, 0.28f, wp.Lines[k], null, 28, 16, false);
                }
                RegisterInteractiveProp(InteractKind.PropFlagSign, "看路标", "乐园指路牌", new Vector3(wp.X, 0f, wp.Z), post, 2.2f, 2.3f);
            }
        }

        void BuildParkRidesGeometry()
        {
            // 滑梯与水滑梯滑道
            var slidePts = new List<Vector3>();
            foreach (FixVec3 p in PartyParkLevel.SlidePath) slidePts.Add(p.ToVector3());
            ParkMesh("park-slide-chute", ParkMeshes.Chute(slidePts, 1.1f, 0.42f), Vector3.zero, "coral");
            ParkMesh("park-slide-mat", PartyMeshes.Box(new Vector3(2.4f, 0.04f, 2.2f), 2f), new Vector3(38f, 0.02f, -10.5f), "park_soft_mat", null, false);

            var waterPts = new List<Vector3>();
            foreach (FixVec3 p in PartyParkLevel.WaterSlidePath) waterPts.Add(p.ToVector3());
            ParkMesh("park-waterslide-chute", ParkMeshes.Chute(waterPts, 1.1f, 0.45f), Vector3.zero, "mint");

            // 秋千架 + 双座摆臂
            ParkMesh("park-swing-frame", ParkMeshes.SwingFrame(5.2f, 3.05f, 1.4f), new Vector3(51f, 0f, -7f), ParkAssetList.Metal);
            ParkMesh("park-swing-mat", PartyMeshes.Box(new Vector3(4.6f, 0.03f, 3.0f), 2f), new Vector3(51f, 0.018f, -7f), "park_soft_mat", null, false);
            for (int i = 0; i < PartyParkLevel.Swings.Length; i++)
            {
                ParkSwing s = PartyParkLevel.Swings[i];
                float len = s.RopeLength.ToFloat();
                var pivot = new GameObject("park-swing-pivot-" + i).transform;
                pivot.SetParent(parkRoot, false);
                pivot.localPosition = s.Pivot.ToVector3();
                pivot.localRotation = Quaternion.Euler(0f, s.YawDeg, 0f);
                var ropeL = ParkMesh("rope-l", ParkMeshes.Rope(), new Vector3(-0.36f, 0.14f, 0f), ParkAssetList.Rope, pivot);
                ropeL.transform.localScale = new Vector3(1f, len + 0.14f, 1f);
                var ropeR = ParkMesh("rope-r", ParkMeshes.Rope(), new Vector3(0.36f, 0.14f, 0f), ParkAssetList.Rope, pivot);
                ropeR.transform.localScale = new Vector3(1f, len + 0.14f, 1f);
                ParkMesh("seat", ParkMeshes.SwingSeat(), new Vector3(0f, -len, 0f), "coral", pivot);
                parkSwings.Add(new SwingVisual { Pivot = pivot });
            }

            // 过山车轨道 + 4 节车厢
            var loop = new List<Vector3>();
            foreach (FixVec3 p in PartyParkLevel.CoasterTrack) loop.Add(p.ToVector3());
            parkCoasterTrack = new ParkPolyline(PartyParkLevel.CoasterTrack, true);
            CoasterTrackMeshes coasterMeshes = ParkMeshes.CoasterTrack(loop);
            ParkMesh("park-coaster-rails", coasterMeshes.Rails, Vector3.zero, "coral");
            ParkMesh("park-coaster-ties", coasterMeshes.Ties, Vector3.zero, "wood");
            ParkMesh("park-coaster-supports", coasterMeshes.Supports, Vector3.zero, ParkAssetList.Metal);
            for (int c = 0; c < PartyParkLevel.CoasterCars; c++)
            {
                string model = c == 0 ? ParkAssetList.CoasterFront : ParkAssetList.CoasterCar;
                Transform car = SpawnParkModel(model, Vector3.zero, 0f, new Vector3(1.32f, 0.78f, c == 0 ? 1.46f : 1.32f));
                car.name = "park-coaster-car-" + c;
                parkCoasterCars.Add(car);
            }
            currCoasterS = prevCoasterS = sim.Coaster.HeadS.ToFloat();

            // 蹦床（2 张）：保留动态弹性形变垫面，外圈叠加精致 opt_trampoline_top 装饰壳
            for (int i = 0; i < PartyParkLevel.Trampolines.Length; i++)
            {
                FixBox box = PartyParkLevel.Trampolines[i];
                Vector3 c = ((box.Min + box.Max) * Fix64.Half).ToVector3();
                Vector3 sz = (box.Max - box.Min).ToVector3();
                var holder = new GameObject("park-trampoline-" + i).transform;
                holder.SetParent(parkRoot, false);
                holder.localPosition = new Vector3(c.x, 0f, c.z);
                ParkMesh("mat", PartyMeshes.Box(new Vector3(sz.x + 0.36f, 0.03f, sz.z + 0.36f), 2f), new Vector3(0f, 0.015f, 0f), "park_soft_mat", holder, false);
                ParkMesh("frame", ParkMeshes.TrampolineFrame(sz.x, sz.z, 0.34f), Vector3.zero, i == 0 ? "coral" : "gold", holder);
                Transform topDecor = SpawnFit("opt_trampoline_top", new Vector3(c.x, 0.02f, c.z), i * 90f, new Vector3(sz.x * 1.04f, 0.34f, sz.z * 1.04f));
                if (topDecor != null) topDecor.SetParent(holder, true);
                TrampolineBed bed = ParkMeshes.TrampolineBed(sz.x - 0.36f, sz.z - 0.36f);
                ParkMesh("bed", bed.Mesh, new Vector3(0f, 0.35f, 0f), ParkAssetList.Rubber, holder);
                parkTrampolines.Add(new TrampolineVisual { Center = new Vector3(c.x, 0.35f, c.z), Bed = bed });
            }

            // 泳池水面（浅/深合并覆盖 x 57~73, z -19~-5）+ 喷泉 + 假山瀑布
            GameObject poolWater = ParkMesh("park-pool-water", ParkMeshes.PoolWater(16f, 14f, 1f), new Vector3(65f, -0.04f, -12f), ParkAssetList.PoolWater, null, false);
            parkPoolWaterMat = poolWater.GetComponent<Renderer>().material;
            for (int i = 0; i < PartyParkLevel.Fountains.Length; i++)
            {
                FixBox f = PartyParkLevel.Fountains[i];
                Vector3 fc = ((f.Min + f.Max) * Fix64.Half).ToVector3();
                var basePos = new Vector3(fc.x, -0.60f, fc.z);
                ParkMesh("park-fountain-base-" + i, ParkMeshes.Cone(0.65f, 0.45f, 0.65f, 10), basePos, ParkAssetList.PoolEdge);
                parkFountains.Add(new Vector3(fc.x, 0.09f, fc.z));
            }
            // 假山瀑布：山顶岩石溢流口 + 双层弯曲水流落入乱石环绕的半透明清澈水潭
            ParkMesh("park-waterfall-crest", ParkMeshes.RoundedBox(new Vector3(2.8f, 0.52f, 1.8f), 0.1f), new Vector3(67.2f, 4.74f, 9.2f), "park_rock");
            GameObject wfInner = ParkMesh("park-waterfall", ParkMeshes.WaterfallChute(2.35f, 4.95f, 3.65f), new Vector3(67.2f, 0.04f, 8.75f), "park_waterfall", null, false);
            wfInner.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            parkWaterfallMat = wfInner.GetComponent<Renderer>().material;
            GameObject wfFoam = ParkMesh("park-waterfall-veil", ParkMeshes.WaterfallChute(2.15f, 4.95f, 3.82f), new Vector3(67.2f, 0.04f, 8.65f), "park_waterfall_foam", null, false);
            wfFoam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            ParkMesh("park-waterfall-rim", ParkMeshes.RoundedBox(new Vector3(3.8f, 0.16f, 3.0f), 0.1f), new Vector3(67.2f, 0.05f, 4.65f), "stone_top");
            GameObject wfBasin = ParkMesh("park-waterfall-basin", ParkMeshes.PoolWater(3.2f, 2.3f, 0.6f), new Vector3(67.2f, 0.14f, 4.65f), "basin_water", null, false);
            wfBasin.GetComponent<Renderer>().material.SetVector("_PoolBounds", new Vector4(67.2f, 4.65f, 1.6f, 1.15f));
            Transform rock1 = SpawnFit("opt_rock_pile_01", new Vector3(65.1f, 0f, 5.1f), 25f, new Vector3(1.6f, 1.2f, 1.5f));
            if (rock1 != null) RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "瀑布晶石", new Vector3(65.1f, 0f, 5.1f), rock1, 2.4f, 1.15f, hasSolidCollider: true);
            Transform rock2 = SpawnFit("opt_rock_pile_02", new Vector3(69.3f, 0f, 5.1f), -35f, new Vector3(1.6f, 1.2f, 1.5f));
            if (rock2 != null) RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "瀑布晶石", new Vector3(69.3f, 0f, 5.1f), rock2, 2.4f, 1.15f, hasSolidCollider: true);
            parkWaterfalls.Add(new WaterfallSpot { Position = new Vector3(67.2f, 0.08f, 5.1f), Tangent = Vector3.right, HalfWidth = 1.0f });
            BuildFerrisWheelVisual();
        }

        void BuildFerrisWheelVisual()
        {
            FerrisWheelConfig fc = sim != null ? sim.Park.FerrisWheel : new FerrisWheelConfig();
            Vector3 c = fc.Center.ToVector3();
            float r = fc.Radius.ToFloat();
            int cabinCount = Mathf.Max(1, fc.CabinCount);
            float rimZ = 0.95f;
            float legZ = 1.85f;
            float footSpread = 4.9f;

            Material whiteBase = assets.GetMaterial(ParkAssetList.Trim) ?? assets.GetMaterial("white");
            Material glowBase = assets.GetMaterial("night_glow") ?? whiteBase;

            // 1. 海滨木质栈桥（x 45..61, z 20..30）+ 水下木桩 + 三面木栏 + 南侧彩门
            GameObject pierDeck = ParkMesh("ferris-pier-deck", PartyMeshes.Box(new Vector3(16f, 0.72f, 10f), 2f), new Vector3(53f, -0.36f, 25f), "park_bridge_planks");
            pierDeck.GetComponent<Renderer>().material.mainTextureScale = new Vector2(4f, 4f);
            var pilingsGeo = new ParkGeo();
            foreach (float px in new[] { 45.5f, 50.5f, 55.5f, 60.5f })
                foreach (float pz in new[] { 23.0f, 29.6f })
                    pilingsGeo.Tube(new Vector3(px, -1.7f, pz), new Vector3(px, -0.05f, pz), 0.24f, 8);
            ParkMesh("ferris-pier-pilings", pilingsGeo.ToMesh("FerrisPilings"), Vector3.zero, "wood");

            ParkMesh("ferris-rail-n", ParkMeshes.Railing(15.8f, 0.46f, 1.58f), new Vector3(53f, 0f, 29.88f), "wood");
            GameObject rw = ParkMesh("ferris-rail-w", ParkMeshes.Railing(9.8f, 0.46f, 1.63f), new Vector3(45.12f, 0f, 25.0f), "wood");
            rw.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            GameObject re = ParkMesh("ferris-rail-e", ParkMeshes.Railing(9.8f, 0.46f, 1.63f), new Vector3(60.88f, 0f, 25.0f), "wood");
            re.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // 入口彩门与地面高亮登乘框
            var archGeo = new ParkGeo();
            archGeo.Box(new Vector3(50.0f, 1.55f, 20.4f), new Vector3(0.32f, 3.1f, 0.32f));
            archGeo.Box(new Vector3(56.0f, 1.55f, 20.4f), new Vector3(0.32f, 3.1f, 0.32f));
            ParkMesh("ferris-arch-posts", archGeo.ToMesh("FerrisArchPosts"), Vector3.zero, ParkAssetList.Trim);
            ParkMesh("ferris-arch-top", ParkMeshes.RoundedBox(new Vector3(6.6f, 0.94f, 0.46f), 0.08f), new Vector3(53.0f, 3.38f, 20.4f), "coral");
            ParkMesh("ferris-arch-crest", ParkMeshes.RoundedBox(new Vector3(2.4f, 0.28f, 0.52f), 0.06f), new Vector3(53.0f, 3.96f, 20.4f), "gold");
            var archPlaque = new GameObject("ferris-arch-plaque").transform;
            archPlaque.SetParent(parkRoot, false);
            archPlaque.localPosition = new Vector3(53.0f, 3.38f, 20.4f);
            AddWorldBoardFace(archPlaque, new Vector3(0f, 0f, -0.26f), Quaternion.identity, 4.6f, 0.86f, "海滨摩天轮", "双人海景座舱", 44, 24, true);
            AddWorldBoardFace(archPlaque, new Vector3(0f, 0f, 0.26f), Quaternion.Euler(0f, 180f, 0f), 4.6f, 0.86f, "海滨摩天轮", "双人海景座舱", 44, 24, true);
            ParkMesh("ferris-pier-marquee", ParkMeshes.RoundedBox(new Vector3(4.9f, 0.96f, 0.22f), 0.06f), new Vector3(53.0f, 0.56f, 29.96f), "coral");
            var northPlaque = new GameObject("ferris-north-plaque").transform;
            northPlaque.SetParent(parkRoot, false);
            northPlaque.localPosition = new Vector3(53.0f, 0.56f, 29.96f);
            AddWorldBoardFace(northPlaque, new Vector3(0f, 0f, 0.13f), Quaternion.Euler(0f, 180f, 0f), 4.6f, 0.84f, "海滨摩天轮", "双人海景座舱", 46, 26, true);
            ParkMesh("ferris-board-pad", ParkMeshes.RoundedBox(new Vector3(4.8f, 0.04f, 3.2f), 0.12f), new Vector3(53.0f, 0.02f, 24.4f), "stone_top");

            // 2. 双侧钢构 A 字型支撑塔（底座留在 x 48.1 与 57.9，中央 x 48.6..57.4 完全畅通）
            var frameGeo = new ParkGeo();
            var accentGeo = new ParkGeo();
            for (int side = -1; side <= 1; side += 2)
            {
                float z = c.z + side * legZ;
                Vector3 hub = new Vector3(c.x, c.y, z);
                Vector3 fL = new Vector3(c.x - footSpread, 0.12f, z);
                Vector3 fR = new Vector3(c.x + footSpread, 0.12f, z);
                frameGeo.Tube(fL, hub, 0.21f, 0.17f, 10);
                frameGeo.Tube(fR, hub, 0.21f, 0.17f, 10);
                Vector3 midL = Vector3.Lerp(fL, hub, 0.68f);
                Vector3 midR = Vector3.Lerp(fR, hub, 0.68f);
                frameGeo.Tube(midL, midR, 0.13f, 8);
                accentGeo.Box(new Vector3(fL.x, 0.16f, z), new Vector3(0.86f, 0.32f, 0.86f));
                accentGeo.Box(new Vector3(fR.x, 0.16f, z), new Vector3(0.86f, 0.32f, 0.86f));
            }
            frameGeo.Tube(new Vector3(c.x - footSpread, 0.16f, c.z - legZ), new Vector3(c.x - footSpread, 0.16f, c.z + legZ), 0.15f, 8);
            frameGeo.Tube(new Vector3(c.x + footSpread, 0.16f, c.z - legZ), new Vector3(c.x + footSpread, 0.16f, c.z + legZ), 0.15f, 8);
            ParkMesh("ferris-a-frames", frameGeo.ToMesh("FerrisAFrames"), Vector3.zero, ParkAssetList.Trim);
            ParkMesh("ferris-footings", accentGeo.ToMesh("FerrisFootings"), Vector3.zero, ParkAssetList.Metal);

            // 主轴与中心装饰徽章
            var axleGeo = new ParkGeo();
            axleGeo.Tube(new Vector3(c.x, c.y, c.z - legZ - 0.18f), new Vector3(c.x, c.y, c.z + legZ + 0.18f), 0.32f, 12);
            ParkMesh("ferris-main-axle", axleGeo.ToMesh("FerrisAxle"), Vector3.zero, ParkAssetList.Metal);
            ParkMesh("ferris-hub-cap-s", ParkMeshes.Cone(0.92f, 0.22f, 0.92f, 12), new Vector3(c.x, c.y, c.z - legZ - 0.10f), ParkAssetList.Metal).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ParkMesh("ferris-hub-cap-n", ParkMeshes.Cone(0.92f, 0.22f, 0.92f, 12), new Vector3(c.x, c.y, c.z + legZ + 0.10f), ParkAssetList.Metal).transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParkMesh("ferris-hub-core-s", ParkMeshes.Cone(0.56f, 0.30f, 0.44f, 12), new Vector3(c.x, c.y, c.z - legZ - 0.14f), "coral").transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ParkMesh("ferris-hub-core-n", ParkMeshes.Cone(0.56f, 0.30f, 0.44f, 12), new Vector3(c.x, c.y, c.z + legZ + 0.14f), "coral").transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var hubMat = new Material(glowBase);
            Color hubGlowCol = new Color(1.00f, 0.84f, 0.34f);
            nightBulbs.Add(new GlowBulb { Material = hubMat, OffColor = Color.Lerp(hubGlowCol, new Color(0.95f, 0.92f, 0.85f), 0.35f), OnColor = hubGlowCol, EmissionBoost = 1.35f });
            foreach (float hz in new[] { c.z - legZ - 0.34f, c.z + legZ + 0.34f })
            {
                GameObject hubBulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(hubBulb.GetComponent<Collider>());
                hubBulb.name = "ferris-hub-bulb";
                hubBulb.transform.SetParent(parkRoot, false);
                Vector3 hp = new Vector3(c.x, c.y, hz);
                hubBulb.transform.localPosition = hp;
                hubBulb.transform.localScale = Vector3.one * 0.34f;
                var hbr = hubBulb.GetComponent<Renderer>();
                hbr.sharedMaterial = hubMat;
                hbr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                AddGlowHalo(parkRoot, hp, 1.1f);
            }

            // 3. 旋转大轮毂（双层圆环 + 辐条 + 横梁 + 24 颗夜间彩灯）
            ferrisRotor = new GameObject("ferris-rotor").transform;
            ferrisRotor.SetParent(parkRoot, false);
            ferrisRotor.localPosition = c;

            var wheelGeo = new ParkGeo();
            var spokeGeo = new ParkGeo();
            const int RimSegs = 36;
            for (int side = -1; side <= 1; side += 2)
            {
                float rz = side * rimZ;
                for (int s = 0; s < RimSegs; s++)
                {
                    float a0 = s * Mathf.PI * 2f / RimSegs;
                    float a1 = (s + 1) * Mathf.PI * 2f / RimSegs;
                    wheelGeo.Tube(new Vector3(r * Mathf.Cos(a0), r * Mathf.Sin(a0), rz), new Vector3(r * Mathf.Cos(a1), r * Mathf.Sin(a1), rz), 0.11f, 8);
                    float rIn = 4.6f;
                    spokeGeo.Tube(new Vector3(rIn * Mathf.Cos(a0), rIn * Mathf.Sin(a0), rz), new Vector3(rIn * Mathf.Cos(a1), rIn * Mathf.Sin(a1), rz), 0.08f, 8);
                }
            }
            for (int k = 0; k < cabinCount; k++)
            {
                float a = k * Mathf.PI * 2f / cabinCount - Mathf.PI * 0.5f;
                Vector3 outer = new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), 0f);
                wheelGeo.Tube(outer + Vector3.forward * -rimZ, outer + Vector3.forward * rimZ, 0.07f, 8);

                // 辐条错开座舱半格（+22.5°），让每只观景座舱正前方拥有完整无遮挡的 45° 全景视野
                float aSpoke = (k + 0.5f) * Mathf.PI * 2f / cabinCount - Mathf.PI * 0.5f;
                Vector3 spokeOuter = new Vector3(r * Mathf.Cos(aSpoke), r * Mathf.Sin(aSpoke), 0f);
                Vector3 spokeInner = new Vector3(0.45f * Mathf.Cos(aSpoke), 0.45f * Mathf.Sin(aSpoke), 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 zOff = Vector3.forward * (side * rimZ);
                    spokeGeo.Tube(spokeInner + zOff, spokeOuter + zOff, 0.075f, 8);
                }
            }
            ParkMesh("ferris-wheel-rims", wheelGeo.ToMesh("FerrisRims"), Vector3.zero, ParkAssetList.Trim, ferrisRotor);
            ParkMesh("ferris-wheel-spokes", spokeGeo.ToMesh("FerrisSpokes"), Vector3.zero, "gold", ferrisRotor);

            Color[] bulbColors =
            {
                new Color(1.00f, 0.78f, 0.22f), new Color(1.00f, 0.86f, 0.36f),
                new Color(1.00f, 0.48f, 0.36f), new Color(1.00f, 0.64f, 0.24f),
                new Color(0.98f, 0.44f, 0.64f), new Color(1.00f, 0.90f, 0.50f)
            };
            var bulbMats = new Material[bulbColors.Length];
            for (int m = 0; m < bulbColors.Length; m++)
            {
                Color col = bulbColors[m];
                bulbMats[m] = new Material(glowBase);
                nightBulbs.Add(new GlowBulb
                {
                    Material = bulbMats[m],
                    OffColor = Color.Lerp(col, new Color(0.95f, 0.92f, 0.85f), 0.35f),
                    OnColor = col,
                    EmissionBoost = 1.32f
                });
            }
            const int BulbCount = 24;
            for (int b = 0; b < BulbCount; b++)
            {
                float a = b * Mathf.PI * 2f / BulbCount;
                float bx = r * Mathf.Cos(a), by = r * Mathf.Sin(a);
                Material bMat = bulbMats[b % bulbMats.Length];
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(bulb.GetComponent<Collider>());
                    bulb.name = "ferris-bulb-" + b + (side < 0 ? "-s" : "-n");
                    bulb.transform.SetParent(ferrisRotor, false);
                    bulb.transform.localPosition = new Vector3(bx, by, side * (rimZ + 0.16f));
                    bulb.transform.localScale = Vector3.one * 0.32f;
                    var br = bulb.GetComponent<Renderer>();
                    br.sharedMaterial = bMat;
                    br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    AddGlowHalo(ferrisRotor, new Vector3(bx, by, side * (rimZ + 0.20f)), 0.92f);
                }
            }
            AddNightPointLight(parkRoot, "ferris-night-light", new Vector3(c.x, c.y, c.z - 2.6f), new Color(1f, 0.86f, 0.60f), 26f, 1.9f);
            AddNightPointLight(parkRoot, "ferris-night-light-n", new Vector3(c.x, c.y - 2.2f, c.z + 4.8f), new Color(1f, 0.90f, 0.72f), 28f, 1.9f);

            // 4. 8 只垂直保持水平的糖果色座舱（挂点位于 y=0，座面对应 CabinDropY=-1.65m）
            ferrisCabins.Clear();
            Color[] cabinPalette =
            {
                new Color(1.00f, 0.49f, 0.54f), new Color(1.00f, 0.80f, 0.34f),
                new Color(0.42f, 0.78f, 0.99f), new Color(0.47f, 0.87f, 0.67f),
                new Color(0.76f, 0.62f, 0.98f), new Color(1.00f, 0.66f, 0.45f),
                new Color(0.98f, 0.58f, 0.78f), new Color(0.36f, 0.84f, 0.86f)
            };
            Material cushionMat = new Material(whiteBase) { color = new Color(1.00f, 0.95f, 0.84f, 1f) };

            var yokeGeo = new ParkGeo();
            yokeGeo.Tube(new Vector3(-0.74f, 0f, 0f), new Vector3(-0.74f, -0.54f, 0f), 0.045f, 8);
            yokeGeo.Tube(new Vector3(0.74f, 0f, 0f), new Vector3(0.74f, -0.54f, 0f), 0.045f, 8);
            foreach (float mx in new[] { -0.74f, 0.74f })
                foreach (float mz in new[] { -0.54f, 0.54f })
                    yokeGeo.Tube(new Vector3(mx, -0.54f, mz), new Vector3(mx, -1.28f, mz), 0.038f, 6);
            Mesh cabinFrameMesh = yokeGeo.ToMesh("FerrisCabinFrame");

            var bodyGeo = new ParkGeo();
            bodyGeo.Box(new Vector3(0f, -0.50f, 0f), new Vector3(1.80f, 0.14f, 1.40f));       // 顶棚
            bodyGeo.Box(new Vector3(0f, -0.39f, 0f), new Vector3(1.24f, 0.10f, 0.98f));       // 顶冠
            bodyGeo.Box(new Vector3(0f, -1.90f, 0f), new Vector3(1.66f, 0.16f, 1.28f));       // 舱底
            bodyGeo.Box(new Vector3(0f, -1.55f, -0.59f), new Vector3(1.66f, 0.56f, 0.10f));   // 前低栏
            bodyGeo.Box(new Vector3(0f, -1.55f, 0.59f), new Vector3(1.66f, 0.56f, 0.10f));    // 后低栏
            bodyGeo.Box(new Vector3(-0.78f, -1.55f, 0f), new Vector3(0.10f, 0.56f, 1.18f));   // 左壁
            bodyGeo.Box(new Vector3(0.78f, -1.55f, 0f), new Vector3(0.10f, 0.56f, 1.18f));    // 右壁
            Mesh cabinBodyMesh = bodyGeo.ToMesh("FerrisCabinBody");

            Mesh seatBenchMesh = ParkMeshes.RoundedBox(new Vector3(1.42f, 0.14f, 0.62f), 0.04f);

            for (int i = 0; i < cabinCount; i++)
            {
                var cabin = new GameObject("ferris-cabin-" + i).transform;
                cabin.SetParent(parkRoot, false);
                Material candyMat = new Material(whiteBase) { color = cabinPalette[i % cabinPalette.Length] };
                ParkMesh("frame", cabinFrameMesh, Vector3.zero, ParkAssetList.Trim, cabin);
                ParkMeshMat("body", cabinBodyMesh, Vector3.zero, candyMat, cabin);
                ParkMeshMat("seat", seatBenchMesh, new Vector3(0f, -1.72f, 0.14f), cushionMat, cabin);
                ferrisCabins.Add(cabin);
            }

            prevFerrisDeg = currFerrisDeg = sim != null
                ? sim.FerrisWheel.AngleRad(fc).ToFloat() * Mathf.Rad2Deg
                : 0f;
            PoseFerrisWheel(currFerrisDeg);
        }

        void PoseFerrisWheel(float wheelDeg)
        {
            if (ferrisRotor != null)
                ferrisRotor.localRotation = Quaternion.Euler(0f, 0f, wheelDeg);
            if (ferrisCabins.Count == 0 || sim == null) return;
            FerrisWheelConfig fc = sim.Park.FerrisWheel;
            Vector3 c = fc.Center.ToVector3();
            float r = fc.Radius.ToFloat();
            int count = ferrisCabins.Count;
            for (int i = 0; i < count; i++)
            {
                float theta = wheelDeg * Mathf.Deg2Rad + i * (Mathf.PI * 2f / count) - Mathf.PI * 0.5f;
                ferrisCabins[i].localPosition = new Vector3(c.x + r * Mathf.Cos(theta), c.y + r * Mathf.Sin(theta), c.z);
                ferrisCabins[i].localRotation = Quaternion.identity;
            }
        }

        void BuildParkInteriors()
        {
            // 开合门板
            for (int i = 0; i < PartyParkLevel.Doors.Length; i++)
            {
                ParkDoor d = PartyParkLevel.Doors[i];
                Vector3 min = d.Opening.Min.ToVector3(), max = d.Opening.Max.ToVector3();
                Vector3 center = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
                var hinge = new GameObject("park-door-" + i).transform;
                hinge.SetParent(parkRoot, false);
                hinge.localPosition = new Vector3(min.x + 0.05f, 0f, center.z);
                float width = max.x - min.x - 0.1f;
                GameObject leafGo = ParkMesh("leaf", ParkMeshes.RoundedBox(new Vector3(width, 1.92f, 0.12f), 0.02f), new Vector3(width * 0.5f, 0.96f, 0f), "wood", hinge);
                RegisterHideOnly(d.Group, leafGo.GetComponent<Renderer>(), center);
                parkDoors.Add(new DoorVisual { Center = center, Hinge = hinge });
            }

            // 小房子家具 (x 36~44, z -20~-13)：升级为 gmsassets 精美 _90 家具，与 6 号家园画风统一
            Transform bedTr = SpawnFit("opt_brbed", new Vector3(37.4f, 0.04f, -18.9f), 90f, new Vector3(1.4f, 0.95f, 2.0f))
                ?? SpawnParkModel(ParkAssetList.Bed, new Vector3(37.4f, 0f, -18.9f), 90f, new Vector3(1.4f, 0.52f, 2.0f));
            RegisterInteractiveProp(InteractKind.PropBed, "躺下", "小屋暖床", new Vector3(37.4f, 0f, -18.9f), bedTr, 2.3f, 1.15f, 0, false, 90f);
            if (SpawnFit("opt_dorm_diningtable", new Vector3(41.6f, 0.04f, -17.9f), 0f, new Vector3(1.2f, 0.78f, 1.2f)) == null)
                SpawnParkModel(ParkAssetList.Table, new Vector3(41.6f, 0f, -17.9f), 0f, new Vector3(1.2f, 0.75f, 1.2f));
            SpawnFit("opt_brcarpet02", new Vector3(40.0f, 0.045f, -16.5f), 0f, new Vector3(2.2f, 0.05f, 1.6f));
            SpawnFit("opt_brlamp", new Vector3(36.7f, 0.04f, -14.2f), 0f, new Vector3(0.62f, 1.65f, 0.62f));

            // 咖啡厅柜台、咖啡机、桌椅 (x 46~54, z -20~-13)
            for (int i = 0; i < 5; i++)
                SpawnParkModel(ParkAssetList.Bar, new Vector3(48.0f + i * 1.0f, 0f, -18.65f), 0f, new Vector3(1.0f, 1.0f, 0.7f));
            SpawnParkModel(ParkAssetList.CoffeeMachine, new Vector3(49.5f, 1.0f, -18.65f), 0f, null, 2f);
            SpawnParkModel(ParkAssetList.CoffeeMachine, new Vector3(51.2f, 1.0f, -18.65f), 0f, null, 2f);
            SpawnFit("opt_cup", new Vector3(48.5f, 1.0f, -18.65f), 15f, new Vector3(0.28f, 0.34f, 0.28f));
            SpawnFit("opt_milk", new Vector3(52.0f, 1.0f, -18.65f), -20f, new Vector3(0.26f, 0.38f, 0.26f));
            float[,] cafeTables = { { 47.5f, -14.6f }, { 47.5f, -16.3f }, { 52.5f, -14.6f }, { 52.5f, -16.3f } };
            for (int i = 0; i < 4; i++)
            {
                Vector3 tp = new Vector3(cafeTables[i, 0], 0.04f, cafeTables[i, 1]);
                if (SpawnFit("opt_coffeetable_a", tp, 0f, new Vector3(0.88f, 0.76f, 0.88f)) == null)
                    SpawnParkModel(ParkAssetList.Table, new Vector3(tp.x, 0f, tp.z), 0f, new Vector3(0.8f, 0.75f, 0.8f));
            }
            SpawnFit("opt_potted03", new Vector3(46.7f, 0.04f, -13.7f), 25f, new Vector3(0.65f, 1.05f, 0.65f));

            // 全部椅子按 PartyParkLevel.Seats 摆
            for (int i = 0; i < PartyParkLevel.Seats.Length; i++)
            {
                ParkSeat s = PartyParkLevel.Seats[i];
                Vector3 sp = new Vector3(s.Position.X.ToFloat(), 0.04f, s.Position.Z.ToFloat());
                if (SpawnFit("opt_brchair_a", sp, s.YawDeg, new Vector3(0.74f, 0.86f, 0.74f)) == null)
                    SpawnParkModel(ParkAssetList.Chair, new Vector3(sp.x, 0f, sp.z), s.YawDeg, null, 2f);
            }

            // 小超市货架、收银台 (x 35~42, z 12~19)
            for (int i = 0; i < 4; i++)
                SpawnParkModel(i % 2 == 0 ? ParkAssetList.ShelfBoxes : ParkAssetList.ShelfBags, new Vector3(36.6f + i * 1.25f, 0f, 18.45f), 0f, new Vector3(1.25f, 1.8f, 0.6f));
            for (int i = 0; i < 3; i++)
                SpawnParkModel(i % 2 == 0 ? ParkAssetList.ShelfBags : ParkAssetList.ShelfBoxes, new Vector3(35.55f, 0f, 14.6f + i * 1.15f), 90f, new Vector3(1.15f, 1.8f, 0.6f));
            for (int i = 0; i < 2; i++)
                SpawnParkModel(i % 2 == 0 ? ParkAssetList.ShelfBoxes : ParkAssetList.ShelfBags, new Vector3(38.6f + i * 1.25f, 0f, 15.5f), 0f, new Vector3(1.25f, 1.4f, 0.6f));
            SpawnParkModel(ParkAssetList.CashRegister, new Vector3(40.8f, 0f, 13.6f), 180f, new Vector3(1.0f, 1.0f, 1.4f));
        }

        void BuildParkDecor()
        {
            string[] parkTreeOpts = { "opt_tree01", "opt_campustrees", "opt_sm_gentrees_02" };
            int parkTreeIdx = 0;
            foreach (ParkDecorItem d in ParkDecorPlan.Decor)
            {
                ParkModelAsset meta = FindModelMeta(d.Model);
                float scale = meta != null && !meta.Fit ? meta.Scale : 1.5f;
                Vector3 pos = new Vector3(d.X, 0f, d.Z);
                Transform decorTr = null;
                if (d.Model == ParkAssetList.Tree)
                {
                    decorTr = SpawnFit(parkTreeOpts[parkTreeIdx++ % parkTreeOpts.Length], pos, d.Yaw, new Vector3(2.2f, 3.0f, 2.2f));
                    if (decorTr != null) decorTr.SetParent(parkRoot, true);
                }
                if (decorTr == null) decorTr = SpawnParkModel(d.Model, pos, d.Yaw, null, scale);
                if (d.Model == ParkAssetList.Lantern)
                    RegisterInteractiveProp(InteractKind.PropLamp, "开关灯", "乐园路灯", pos, decorTr, 2.3f, 2.72f);
                else if (d.Model == ParkAssetList.Bench)
                    RegisterInteractiveProp(InteractKind.PropBenchSit, "坐下", "游乐园长椅", pos, decorTr, 2.4f, 1.1f, 0, false, d.Yaw + 180f);
                else if (d.Model == ParkAssetList.Lounger)
                    RegisterInteractiveProp(InteractKind.PropBeachTowel, "躺下", "泳池躺椅", pos, decorTr, 2.4f, 1.0f, 2, false, d.Yaw);
                else if (d.Model == ParkAssetList.Tree || d.Model == ParkAssetList.Palm)
                {
                    if (d.Model == ParkAssetList.Tree) TrackTree(decorTr);
                    ApplyFoliageWind(decorTr, 0.08f, 1.55f);
                    RegisterInteractiveProp(InteractKind.PropHarvestTree, "摇树", d.Model == ParkAssetList.Palm ? "泳池棕榈" : "乐园大树", pos, decorTr, 2.5f, 2.3f);
                }
                else if (d.Model == ParkAssetList.Trash)
                    RegisterInteractiveProp(InteractKind.PropTrash, "清理", "环保垃圾桶", pos, decorTr, 2.2f, 1.15f);
                else if (d.Model == ParkAssetList.Parasol)
                    RegisterInteractiveProp(InteractKind.PropToy, "旋转伞", "泳池遮阳伞", pos, decorTr, 2.3f, 1.75f, 0, true);
                else if (d.Model == ParkAssetList.Rock)
                    RegisterInteractiveProp(InteractKind.PropHarvestGem, "敲敲", "假山奇石", pos, decorTr, 2.3f, 1.1f, 0, true, hasSolidCollider: true);
                else if (d.Model == ParkAssetList.RideEntrance)
                    RegisterInteractiveProp(InteractKind.PropFlagSign, "参观", "过山车入口牌坊", pos, decorTr, 2.8f, 2.2f);
            }
            // 仅在严格空旷、远离道路和游乐设施的草地角落点缀少量嘉年华帐篷，绝不穿模。
            var parkTentSpots = new[] { new Vector3(38.0f, 0f, 14.5f) };
            for (int i = 0; i < parkTentSpots.Length; i++)
            {
                Vector3 spot = parkTentSpots[i];
                if (ParkDecorPlan.IsFree(spot.x, spot.z, 1.6f) && !ParkDecorPlan.OnRoad(spot.x, spot.z, 1.2f))
                {
                    Transform parkTent = SpawnFit(i == 0 ? "prop_carnival_tent_1" : "prop_carnival_tent_2", spot, i == 0 ? 150f : -35f, new Vector3(2.5f, 2.6f, 2.5f));
                    if (parkTent != null) RegisterInteractiveProp(InteractKind.PropTent, "参观", "乐园嘉年华帐篷", spot, parkTent, 2.9f, 2.4f);
                }
            }
            for (int i = 0; i < ParkDecorPlan.Buoys.GetLength(0); i++)
            {
                var pos = new Vector3(ParkDecorPlan.Buoys[i, 0], 0.02f, ParkDecorPlan.Buoys[i, 1]);
                Transform buoy = SpawnParkModel(ParkAssetList.Buoy, pos, i * 45f, null, 0.55f);
                parkBuoys.Add(buoy);
                parkBuoyOrigins.Add(pos);
            }
            string[] bColors = { "coral", "gold", "mint" };
            string[] parkBalloonModels = { "prop_balloons_pink", "prop_balloons_blue" };
            for (int i = 0; i < ParkDecorPlan.Balloons.GetLength(0); i++)
            {
                var basePos = new Vector3(ParkDecorPlan.Balloons[i, 0], ParkDecorPlan.Balloons[i, 1], ParkDecorPlan.Balloons[i, 2]);
                Transform bundle = SpawnFit(parkBalloonModels[i % parkBalloonModels.Length], basePos, i * 37f, new Vector3(1.25f, 2.2f, 1.25f));
                if (bundle != null)
                {
                    TrackBalloon(bundle);
                    if (basePos.y < 1.2f)
                        RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "游乐园气球束", new Vector3(basePos.x, 0f, basePos.z), bundle, 2.4f, 2.1f);
                    continue;
                }
                for (int k = 0; k < 3; k++)
                {
                    var offset = new Vector3((k - 1) * 0.35f, 1.4f + (k % 2) * 0.45f, (k == 1 ? 0.2f : -0.15f));
                    ParkMesh("park-balloon-rope", ParkMeshes.Rope(0.015f), basePos + offset, ParkAssetList.Rope, null, false)
                        .transform.localScale = new Vector3(1f, offset.y, 1f);
                    ParkMesh("park-balloon", ParkMeshes.Ball(0.32f, 10, 6), basePos + offset, bColors[(i + k) % bColors.Length]);
                }
            }
        }

        static ParkModelAsset FindModelMeta(string name)
        {
            for (int i = 0; i < ParkAssetList.Models.Length; i++)
                if (ParkAssetList.Models[i].Name == name) return ParkAssetList.Models[i];
            return null;
        }
    }
}
