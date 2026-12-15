using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 萌宠系统表现层：
    /// 1. 出生广场“萌宠小屋”与周边自由溜达的小镇宠物；
    /// 2. 每位玩家的跟屁虫萌宠平滑跟随、陆地奔跑/跳跃与下水自动套卡通泳圈漂浮；
    /// 3. 摸摸头 / 喂零食 / 转圈圈互动表现与远端联机广播触发。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        public static readonly Vector3 PetHousePos = new Vector3(7.4f, 0f, 4.0f);

        public static readonly Color[] PetCollarColors =
        {
            new Color(1.00f, 0.48f, 0.72f), // 樱花粉
            new Color(1.00f, 0.82f, 0.28f), // 奶油黄
            new Color(0.36f, 0.86f, 0.72f), // 薄荷绿
            new Color(0.35f, 0.72f, 1.00f), // 晴空蓝
            new Color(0.72f, 0.54f, 0.98f), // 香芋紫
            new Color(1.00f, 0.62f, 0.34f), // 蜜桃橘
            new Color(0.96f, 0.34f, 0.42f), // 草莓红
            new Color(0.92f, 0.96f, 1.00f)  // 珍珠白
        };

        public bool PetCameraActive { get; set; }
        public float PetTurnYaw { get; set; } = 18f;
        public int? PetPreviewKind { get; set; }
        public int? PetPreviewColor { get; set; }

        public void FaceCameraToPetFront()
        {
            if (actors.TryGetValue(client.PlayerId, out Actor mine))
                PetTurnYaw = mine.Facing.eulerAngles.y + 180f;
        }

        sealed class PetActor
        {
            public int OwnerId;
            public int Kind, ColorIndex;
            public string Name;
            public Transform Root, ModelRoot, Visual, Shadow, SwimRing, CollarAccent, TreatProp;
            public Animator Animator;
            public string CurrentClip;
            public Material CollarMat, SwimRingMat;
            public Vector3 Position;
            public float Yaw, HopPhase, ActionTimer, SpinAngle, RippleTimer, TreatTimer, SwimRingScale, NookTimer;
            public Vector3 NookPos;
            public int ActionKind;
            public bool Initialized, WasFloating, HasIdle, HasRun, HasHappy, WasHiddenForDrive;
        }

        sealed class YardPet
        {
            public int Kind;
            public Transform Root;
            public Animator Animator;
            public string CurrentClip;
            public Vector3 Origin, Pos, Target;
            public float Yaw, PauseTimer, WalkTimer, HopPhase;
            public bool HasIdle, HasRun;
        }

        readonly Dictionary<int, PetActor> activePets = new Dictionary<int, PetActor>();
        readonly List<YardPet> yardPets = new List<YardPet>();
        readonly List<int> petScratch = new List<int>();
        Transform petHouseTransform;
        Mesh cachedTorusMesh;
        Mesh cachedTreatMesh;

        void BuildPetZone()
        {
            Transform house = SpawnFit("prop_pethouse", PetHousePos, -145f, new Vector3(2.35f, 2.05f, 2.25f));
            if (house != null)
            {
                house.name = "pet-house";
                RegisterInteractiveProp(InteractKind.PropPetHouse, "领养", "萌宠小屋", PetHousePos, house, 3.2f, 1.96f);
            }
            petHouseTransform = house;

            Mesh patioMesh = ParkMeshes.RoundedBox(new Vector3(3.8f, 0.04f, 3.6f), 0.14f);
            GameObject patio = MeshObject("pet-yard-pad", patioMesh, new Vector3(PetHousePos.x - 0.35f, 0.022f, PetHousePos.z - 0.45f), "stone_top", false);
            patio.transform.localRotation = Quaternion.Euler(0f, -15f, 0f);
            Decal("path-pet-yard", 4.1f, 1.02f, 5.20f, 2.35f, "path");

            Transform petBal = SpawnFit("prop_balloons_pink", new Vector3(PetHousePos.x + 1.35f, 0f, PetHousePos.z + 0.55f), -20f, new Vector3(0.85f, 1.65f, 0.85f));
            if (petBal != null)
            {
                TrackBalloon(petBal);
                RegisterInteractiveProp(InteractKind.PropBalloon, "拍拍", "粉色气球", new Vector3(PetHousePos.x + 1.35f, 0f, PetHousePos.z + 0.55f), petBal, 2.3f, 1.85f);
            }
            decorFootprints.Add(new Vector3(PetHousePos.x, PetHousePos.z, 3.05f));

            int[] yardSpecies = { 2, 3, 7, 8 };
            Vector3[] yardSpots =
            {
                new Vector3(PetHousePos.x - 1.9f, 0f, PetHousePos.z - 1.3f),
                new Vector3(PetHousePos.x - 0.2f, 0f, PetHousePos.z - 2.2f),
                new Vector3(PetHousePos.x + 1.6f, 0f, PetHousePos.z - 1.5f),
                new Vector3(PetHousePos.x - 2.3f, 0f, PetHousePos.z + 0.7f)
            };
            for (int i = 0; i < yardSpecies.Length; i++)
            {
                int k = yardSpecies[i];
                GameObject prefab = assets.GetModel(PartyPet.ModelKeys[k]);
                if (prefab == null) continue;
                var holder = new GameObject("yard-pet-" + k).transform;
                holder.SetParent(root, false);
                holder.localPosition = yardSpots[i];
                float yaw = i * 85f + 20f;
                holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
                GameObject inst = Object.Instantiate(prefab, holder, false);
                inst.name = "Model";
                Animator anim = inst.GetComponentInChildren<Animator>(true);
                bool hasIdle = HasState(anim, "Idle");
                bool hasRun = HasState(anim, "Run");
                if (anim != null && hasIdle) anim.Play("Idle", 0, (i * 0.23f) % 1f);
                yardPets.Add(new YardPet
                {
                    Kind = k,
                    Root = holder,
                    Animator = anim,
                    CurrentClip = "Idle",
                    Origin = yardSpots[i],
                    Pos = yardSpots[i],
                    Target = yardSpots[i],
                    Yaw = yaw,
                    PauseTimer = 0.6f + i * 0.7f,
                    HasIdle = hasIdle,
                    HasRun = hasRun
                });
            }
        }

        static bool HasState(Animator anim, string stateName)
        {
            return anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, Animator.StringToHash(stateName));
        }

        public bool TryGetPetPosition(int ownerId, out Vector3 position)
        {
            if (activePets.TryGetValue(ownerId, out PetActor pet) && pet.Root != null && pet.Root.gameObject.activeInHierarchy)
            {
                position = pet.Root.position;
                return true;
            }
            position = default;
            return false;
        }

        public bool TryFindNearestYardPet(Vector3 playerPos, out Vector3 petPos, out string petName, out int yardIndex)
        {
            float bestD2 = 2.6f * 2.6f;
            petPos = default;
            petName = null;
            yardIndex = -1;
            for (int i = 0; i < yardPets.Count; i++)
            {
                YardPet yp = yardPets[i];
                if (yp.Root == null || !yp.Root.gameObject.activeInHierarchy) continue;
                Vector3 wp = yp.Root.position;
                if (Mathf.Abs(wp.y - playerPos.y) > 1.6f) continue;
                float dx = wp.x - playerPos.x, dz = wp.z - playerPos.z;
                float d2 = dx * dx + dz * dz;
                if (d2 <= bestD2)
                {
                    bestD2 = d2;
                    petPos = wp;
                    petName = yp.Kind >= 0 && yp.Kind < PartyPet.Names.Length ? PartyPet.Names[yp.Kind] : "小动物";
                    yardIndex = i;
                }
            }
            return yardIndex >= 0;
        }

        public void TriggerYardPetBounce(int yardIndex)
        {
            if (yardIndex < 0 || yardIndex >= yardPets.Count) return;
            YardPet yp = yardPets[yardIndex];
            if (yp.Root == null || !yp.Root.gameObject.activeInHierarchy) return;
            yp.HopPhase = 0.01f;
            yp.PauseTimer = 1.6f;
            fx?.Hearts(yp.Root.position + Vector3.up * 0.72f, 6);
            if (yp.Animator != null && yp.HasRun)
            {
                yp.CurrentClip = "Run";
                yp.Animator.CrossFadeInFixedTime("Run", 0.1f, 0);
            }
        }

        public void TriggerYardPetBounceNear(Vector3 pos)
        {
            int bestIdx = -1;
            float bestDistSq = 2.8f * 2.8f;
            for (int i = 0; i < yardPets.Count; i++)
            {
                YardPet yp = yardPets[i];
                if (yp.Root == null || !yp.Root.gameObject.activeInHierarchy) continue;
                float dSq = (yp.Root.position - pos).sqrMagnitude;
                if (dSq < bestDistSq) { bestDistSq = dSq; bestIdx = i; }
            }
            if (bestIdx >= 0) TriggerYardPetBounce(bestIdx);
            else fx?.Hearts(pos + Vector3.up * 0.4f, 6);
        }

        static float PetHeadOffset(int kind)
        {
            switch (kind)
            {
                case 2: return 0.60f; // pig
                case 4: return 0.56f; // bird
                case 3: return 0.70f; // rabbit
                default: return 0.66f;
            }
        }

        public bool TryGetPetHeadPosition(int ownerId, out Vector3 position)
        {
            if (activePets.TryGetValue(ownerId, out PetActor pet) && pet.Root != null && pet.Root.gameObject.activeInHierarchy)
            {
                position = pet.Root.position + Vector3.up * PetHeadOffset(pet.Kind);
                return true;
            }
            position = default;
            return false;
        }

        public void TriggerHomePetNook(Vector3 nookPos, int ownerId = -1)
        {
            int targetId = ownerId >= 0 ? ownerId : client.PlayerId;
            if (!activePets.TryGetValue(targetId, out PetActor pet) || pet.Root == null) return;
            pet.NookPos = nookPos + new Vector3(0f, 0f, 1.15f);
            pet.NookTimer = 3.2f;
            TriggerPetActionVisual(targetId, PartyPet.ActionSpin);
        }

        void HandleNetworkPetAction(int ownerId, int actionKind)
        {
            if (ownerId == client.PlayerId) return; // 本地触发已在按下的瞬间播放，避免重复双倍爆发
            TriggerPetActionVisual(ownerId, actionKind);
        }

        public void TriggerPetActionVisual(int ownerId, int actionKind)
        {
            if (ownerId == client.PlayerId && (actionKind == PartyPet.ActionPet || actionKind == PartyPet.ActionFeed))
                PartySettings.RecordQuestProgress(3, 1);
            if (!activePets.TryGetValue(ownerId, out PetActor pet) || pet.Root == null) return;
            pet.ActionKind = PartyPet.ClampAction(actionKind);
            pet.ActionTimer = pet.ActionKind == PartyPet.ActionSpin ? 1.15f : 1.0f;
            pet.SpinAngle = 0f;
            Vector3 at = pet.Root.position + Vector3.up * 0.45f;
            if (pet.ActionKind == PartyPet.ActionFeed)
            {
                pet.TreatTimer = 0.95f;
                EnsureTreatProp(pet);
                fx.Emit("dressup", at + Vector3.up * 0.25f, 14);
                fx.Hearts(at, 8);
                Play("pet_eat", at, 0.95f, ownerId);
                PartyHud.Current?.AddPetPopup(at + Vector3.up * 0.55f, "真好吃 ♪", new Color(1.00f, 0.55f, 0.72f));
            }
            else if (pet.ActionKind == PartyPet.ActionSpin)
            {
                fx.DressUpMagic(at);
                Play("pet_jump", at, 0.90f, ownerId + Mathf.RoundToInt(Time.time));
                PartyHud.Current?.AddPetPopup(at + Vector3.up * 0.55f, "转圈圈 ★", new Color(0.98f, 0.78f, 0.22f));
            }
            else
            {
                fx.Hearts(at, 12);
                Play("pet_coo", at, 0.95f, ownerId + Mathf.RoundToInt(Time.time));
                string[] heartLines = { "♥ 开心!", "蹭蹭你~", "好喜欢你!" };
                PartyHud.Current?.AddPetPopup(at + Vector3.up * 0.55f, heartLines[Mathf.Abs(ownerId + Mathf.RoundToInt(Time.time)) % heartLines.Length], new Color(1.00f, 0.44f, 0.68f));
            }
        }

        void EnsureTreatProp(PetActor pet)
        {
            if (cachedTreatMesh == null) cachedTreatMesh = PartyMeshes.Torus(0.082f, 0.034f, 18, 10);
            if (pet.TreatProp == null)
            {
                var go = new GameObject("PetTreat");
                go.transform.SetParent(pet.Root, false);
                go.AddComponent<MeshFilter>().sharedMesh = cachedTreatMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = assets.GetMaterial("coral") ?? assets.GetMaterial("gold") ?? assets.GetMaterial("white");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pet.TreatProp = go.transform;
            }
            pet.TreatProp.gameObject.SetActive(true);
            pet.TreatProp.localPosition = new Vector3(0.06f, 0.62f, 0.28f);
        }

        PetActor CreatePetActor(int ownerId, in PartyPetInfo info)
        {
            int kind = PartyPet.ClampKind(info.Kind);
            string key = PartyPet.ModelKeys[kind];
            GameObject prefab = string.IsNullOrEmpty(key) ? null : assets.GetModel(key);
            if (prefab == null) return null;

            var holder = new GameObject("FollowerPet_" + ownerId + "_" + kind).transform;
            holder.SetParent(root, false);

            GameObject model = Object.Instantiate(prefab, holder, false);
            model.name = "Model";
            foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);

            Transform visual = model.transform.Find("Visual") ?? model.transform;
            Animator anim = model.GetComponentInChildren<Animator>(true);
            Transform collar = model.transform.Find("CollarAccent");
            Material collarMat = null;
            if (collar != null && collar.GetComponent<Renderer>() != null)
            {
                Renderer r = collar.GetComponent<Renderer>();
                collarMat = new Material(r.sharedMaterial);
                r.sharedMaterial = collarMat;
            }

            Transform swimRingTr = BuildCuteSwimRing(holder, kind, out Material swimMat);
            swimRingTr.gameObject.SetActive(false);

            var pet = new PetActor
            {
                OwnerId = ownerId,
                Kind = kind,
                ColorIndex = -1,
                Name = PartyPet.DisplayName(in info),
                Root = holder,
                ModelRoot = model.transform,
                Visual = visual,
                Shadow = CreateShadow(0.64f),
                SwimRing = swimRingTr,
                CollarAccent = collar,
                CollarMat = collarMat,
                SwimRingMat = swimMat,
                Animator = anim,
                HasIdle = HasState(anim, "Idle"),
                HasRun = HasState(anim, "Run"),
                HasHappy = HasState(anim, "Happy")
            };
            ApplyPetColor(pet, info.Color);
            return pet;
        }

        Transform BuildCuteSwimRing(Transform parent, int kind, out Material accentMat)
        {
            float ringR = (kind == 3 || kind == 4) ? 0.33f : (kind >= 5 ? 0.40f : 0.36f);
            const float tubeR = 0.105f;
            var ringRoot = new GameObject("SwimRing").transform;
            ringRoot.SetParent(parent, false);
            ringRoot.localPosition = new Vector3(0f, 0.15f, 0f);

            var torusMesh = PartyMeshes.StripedTorus(ringR, tubeR, 40, 16, 4);
            var mainGo = new GameObject("RingBody");
            mainGo.transform.SetParent(ringRoot, false);
            mainGo.AddComponent<MeshFilter>().sharedMesh = torusMesh;
            var mainRen = mainGo.AddComponent<MeshRenderer>();
            Material baseRingMat = assets.GetMaterial("white");
            accentMat = baseRingMat != null ? new Material(baseRingMat) : new Material(Shader.Find("Standard"));
            accentMat.SetFloat("_Glossiness", 0.58f);
            Material stripeMat = assets.GetMaterial("white") ?? accentMat;
            mainRen.sharedMaterials = new[] { accentMat, stripeMat };
            mainRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var duckHead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(duckHead.GetComponent<Collider>());
            duckHead.name = "DuckHead";
            duckHead.transform.SetParent(ringRoot, false);
            duckHead.transform.localPosition = new Vector3(0f, 0.10f, ringR + 0.02f);
            duckHead.transform.localScale = Vector3.one * 0.17f;
            var dhr = duckHead.GetComponent<Renderer>();
            dhr.sharedMaterial = assets.GetMaterial("gold") ?? stripeMat;
            dhr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var beak = new GameObject("DuckBeak");
            beak.transform.SetParent(duckHead.transform, false);
            beak.transform.localPosition = new Vector3(0f, -0.08f, 0.48f);
            beak.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            beak.AddComponent<MeshFilter>().sharedMesh = ParkMeshes.Cone(0.24f, 0.04f, 0.36f, 8);
            var bkr = beak.AddComponent<MeshRenderer>();
            bkr.sharedMaterial = assets.GetMaterial("coral") ?? stripeMat;
            bkr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Material darkMat = assets.GetMaterial("dark");
            for (int s = -1; s <= 1; s += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(duckHead.transform, false);
                eye.transform.localPosition = new Vector3(s * 0.22f, 0.16f, 0.40f);
                eye.transform.localScale = Vector3.one * 0.14f;
                var er = eye.GetComponent<Renderer>();
                if (darkMat != null) er.sharedMaterial = darkMat;
                er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return ringRoot;
        }

        void ApplyPetColor(PetActor pet, int colorIndex)
        {
            int c = PartyPet.ClampColor(colorIndex);
            if (pet.ColorIndex == c) return;
            pet.ColorIndex = c;
            Color tint = PetCollarColors[c];
            if (pet.CollarMat != null) pet.CollarMat.color = tint;
            if (pet.SwimRingMat != null) pet.SwimRingMat.color = tint;
            if (pet.Kind == 1 && pet.Visual != null)
            {
                Material skin = assets.GetMaterial("pet_basepet_skin_" + c);
                if (skin != null)
                {
                    foreach (Renderer r in pet.Visual.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.name == "CollarAccent") continue;
                        r.sharedMaterial = skin;
                    }
                }
            }
        }

        void DestroyPetActor(PetActor pet)
        {
            if (pet == null) return;
            if (pet.Shadow != null) Object.Destroy(pet.Shadow.gameObject);
            if (pet.Root != null) Object.Destroy(pet.Root.gameObject);
            if (pet.CollarMat != null) Object.Destroy(pet.CollarMat);
            if (pet.SwimRingMat != null) Object.Destroy(pet.SwimRingMat);
        }

        void DisposePets()
        {
            foreach (PetActor pet in activePets.Values) DestroyPetActor(pet);
            activePets.Clear();
            for (int i = 0; i < yardPets.Count; i++)
                if (yardPets[i].Root != null) Object.Destroy(yardPets[i].Root.gameObject);
            yardPets.Clear();
        }

        void RenderPets(float deltaTime)
        {
            if (disposed || sim == null || client == null) return;

            petScratch.Clear();
            foreach (int id in activePets.Keys) petScratch.Add(id);

            int localPetKind = 0;
            for (int i = 0; i < sim.Players.Count; i++)
            {
                PartyPlayer p = sim.Players[i];
                PartyPetInfo info = client.PetOf(p.Id);
                if (p.Id == client.PlayerId)
                {
                    if (PetCameraActive)
                    {
                        if (PetPreviewKind.HasValue) info.Kind = PartyPet.ClampKind(PetPreviewKind.Value);
                        if (PetPreviewColor.HasValue) info.Color = PartyPet.ClampColor(PetPreviewColor.Value);
                        if (info.Kind > 0 && string.IsNullOrEmpty(info.Name)) info.Name = PartyPet.DefaultNicknames[info.Kind];
                    }
                    localPetKind = PartyPet.ClampKind(info.Kind);
                }
                int desiredKind = PartyPet.ClampKind(info.Kind);
                if (desiredKind == 0 || !actors.TryGetValue(p.Id, out Actor owner) || owner.Root == null)
                    continue;

                petScratch.Remove(p.Id);
                if (activePets.TryGetValue(p.Id, out PetActor pet) && pet.Kind != desiredKind)
                {
                    DestroyPetActor(pet);
                    activePets.Remove(p.Id);
                    pet = null;
                }
                if (pet == null)
                {
                    pet = CreatePetActor(p.Id, in info);
                    if (pet == null) continue;
                    activePets[p.Id] = pet;
                }
                ApplyPetColor(pet, info.Color);
                pet.Name = PartyPet.DisplayName(in info);
                UpdateFollowerPet(pet, owner, p, deltaTime);
            }

            for (int i = 0; i < petScratch.Count; i++)
            {
                int removeId = petScratch[i];
                DestroyPetActor(activePets[removeId]);
                activePets.Remove(removeId);
            }

            if (petHouseTransform != null)
            {
                bool hideHouseForStudio = PetCameraActive && actors.TryGetValue(client.PlayerId, out Actor mine) && mine.Root != null
                    && (mine.Root.position - PetHousePos).sqrMagnitude < 25f;
                if (petHouseTransform.gameObject.activeSelf == hideHouseForStudio)
                    petHouseTransform.gameObject.SetActive(!hideHouseForStudio);
            }

            UpdateYardPets(localPetKind, deltaTime);
        }

        void UpdateFollowerPet(PetActor pet, Actor owner, PartyPlayer ownerPlayer, float deltaTime)
        {
            Vector3 ownerPos = owner.Root.position;
            Vector3 ownerFwd = owner.Root.forward;
            Vector3 ownerRight = owner.Root.right;
            bool ownerDriving = IsPlayerDriving(owner.Id, out _);
            bool photoHidePet = ownerDriving || (owner.Id == client.PlayerId && ((PhotoCameraActive && !PhotoPetJoin) || RidePov.Active));
            if (pet.Root.gameObject.activeSelf == photoHidePet) pet.Root.gameObject.SetActive(!photoHidePet);
            if (photoHidePet)
            {
                if (ownerDriving) pet.WasHiddenForDrive = true;
                if (pet.Shadow != null && pet.Shadow.gameObject.activeSelf) pet.Shadow.gameObject.SetActive(false);
                return;
            }
            bool studioPose = owner.Id == client.PlayerId && (WardrobeCameraActive || PetCameraActive || (PhotoCameraActive && PhotoPetJoin));
            bool sitPose = !studioPose && IsActorSittingOrLying(owner.Id);

            Vector3 targetPos = studioPose
                ? (PhotoCameraActive && Camera != null
                    ? ownerPos + Camera.transform.right * 0.82f + ownerFwd * 0.20f
                    : ownerPos + ownerRight * 0.86f + ownerFwd * 0.28f)
                : (sitPose
                    ? new Vector3(ownerPos.x, homeSitFloorY, ownerPos.z) + ownerRight * 1.05f + ownerFwd * 0.48f
                    : ownerPos - ownerFwd * 1.18f + ownerRight * 0.68f);
            if (pet.WasHiddenForDrive)
            {
                pet.WasHiddenForDrive = false;
                pet.Position = targetPos;
                pet.Yaw = owner.Root.eulerAngles.y;
                pet.Root.localPosition = pet.Position;
                pet.Root.localRotation = Quaternion.Euler(0f, pet.Yaw, 0f);
            }
            if (!studioPose && pet.NookTimer > 0f)
            {
                pet.NookTimer = Mathf.Max(0f, pet.NookTimer - deltaTime);
                targetPos = pet.NookPos;
            }

            if (!pet.Initialized)
            {
                pet.Initialized = true;
                pet.Position = targetPos;
                pet.Yaw = owner.Root.eulerAngles.y;
                if (PetCameraActive && owner.Id == client.PlayerId) fx.Hearts(pet.Position + Vector3.up * 0.35f, 8);
            }
            else if ((targetPos - pet.Position).sqrMagnitude > 144f)
            {
                pet.Position = targetPos;
                if (!MuteWorld && !OverviewPosition.HasValue) fx.Respawn(targetPos);
            }

            Vector2 toTarget = new Vector2(targetPos.x - pet.Position.x, targetPos.z - pet.Position.z);
            float dist = toTarget.magnitude;
            float moveSpeed = 0f;
            if (studioPose)
            {
                pet.Position.x = Mathf.Lerp(pet.Position.x, targetPos.x, 1f - Mathf.Exp(-10f * deltaTime));
                pet.Position.z = Mathf.Lerp(pet.Position.z, targetPos.z, 1f - Mathf.Exp(-10f * deltaTime));
                moveSpeed = dist * 4f;
            }
            else if (dist > 0.20f)
            {
                moveSpeed = Mathf.Clamp(dist * 5.2f, 2.2f, 9.5f);
                float step = Mathf.Min(dist, moveSpeed * deltaTime);
                Vector2 dir = toTarget / dist;
                pet.Position.x += dir.x * step;
                pet.Position.z += dir.y * step;
            }

            if (!studioPose) ResolvePetBoxPushout(ref pet.Position.x, ref pet.Position.z, pet.Position.y);

            // 水面与地面高度判定（含深水与浅水漫步区，宠物都会乖乖套上卡通泳圈）
            bool riding = ownerPlayer.State == PartyPlayerState.Riding;
            bool inWestLagoon = !riding && pet.Position.x >= -63.6f && pet.Position.x <= -43.4f && pet.Position.z >= -12.6f && pet.Position.z <= 12.6f && ownerPos.y < 1.1f;
            bool inEastPool = !riding && pet.Position.x >= 56.6f && pet.Position.x <= 73.4f && pet.Position.z >= -19.4f && pet.Position.z <= -4.6f && ownerPos.y < 1.2f;
            float groundY = GroundHeightBelow(new Vector3(pet.Position.x, Mathf.Max(ownerPos.y + 1.4f, pet.Position.y + 1.4f), pet.Position.z), false);
            bool inOcean = !riding && groundY < -1.8f && ownerPos.y < 0.8f;
            bool ownerWater = !riding && (ownerPlayer.State == PartyPlayerState.Swimming || ownerPlayer.Water.State == WaterState.Shallow);
            bool floating = !studioPose && (ownerWater || inWestLagoon || inEastPool || inOcean);

            float targetY;
            if (floating)
            {
                float waterY = (inOcean && !inWestLagoon && !inEastPool) ? -3.1f : -0.04f;
                targetY = waterY - 0.07f + Mathf.Sin(Time.time * 3.1f + pet.OwnerId) * 0.035f;
                pet.Position.y = Mathf.Lerp(pet.Position.y, targetY, 1f - Mathf.Exp(-8f * deltaTime));
                if (!pet.WasFloating)
                {
                    pet.WasFloating = true;
                    pet.SwimRingScale = 0.35f;
                    if (!MuteWorld) fx.WaterSplash(new Vector3(pet.Position.x, waterY + 0.04f, pet.Position.z), 6);
                }
                pet.SwimRingScale = Mathf.Lerp(pet.SwimRingScale, 1f, 1f - Mathf.Exp(-14f * deltaTime));
                if (pet.SwimRing != null)
                {
                    if (!pet.SwimRing.gameObject.activeSelf) pet.SwimRing.gameObject.SetActive(true);
                    pet.SwimRing.localScale = Vector3.one * pet.SwimRingScale;
                    pet.SwimRing.localRotation = Quaternion.Euler(Mathf.Cos(Time.time * 2.8f + pet.OwnerId) * 4f, 0f, Mathf.Sin(Time.time * 3.2f + pet.OwnerId) * 5f);
                }
                if (pet.Shadow != null && pet.Shadow.gameObject.activeSelf) pet.Shadow.gameObject.SetActive(false);
                pet.RippleTimer -= deltaTime;
                if (pet.RippleTimer <= 0f)
                {
                    pet.RippleTimer = moveSpeed > 0.35f ? 0.28f : 0.6f;
                    fx.WaterRipple(new Vector3(pet.Position.x, waterY + 0.04f, pet.Position.z), 1);
                }
            }
            else
            {
                pet.WasFloating = false;
                pet.SwimRingScale = 0f;
                float wantedY = riding || groundY < -20f ? ownerPos.y : (Mathf.Abs(groundY - ownerPos.y) > 3.5f ? ownerPos.y : groundY);
                pet.Position.y = Mathf.Lerp(pet.Position.y, wantedY, 1f - Mathf.Exp(-14f * deltaTime));
                if (pet.SwimRing != null && pet.SwimRing.gameObject.activeSelf) pet.SwimRing.gameObject.SetActive(false);
                if (pet.Shadow != null)
                {
                    bool showShadow = groundY > -20f && ownerPlayer.State != PartyPlayerState.Riding;
                    if (pet.Shadow.gameObject.activeSelf != showShadow) pet.Shadow.gameObject.SetActive(showShadow);
                    if (showShadow)
                    {
                        float h = Mathf.Max(0f, pet.Position.y - groundY);
                        float s = 0.64f * Mathf.Clamp01(1f - h / 4f);
                        pet.Shadow.localPosition = new Vector3(pet.Position.x, groundY + 0.04f, pet.Position.z);
                        pet.Shadow.localScale = Vector3.one * Mathf.Max(0.25f, s);
                    }
                }
            }

            // 互动动作与弹跳动画
            float hopY = 0f;
            float actionSpin = 0f;
            if (pet.ActionTimer > 0f)
            {
                pet.ActionTimer = Mathf.Max(0f, pet.ActionTimer - deltaTime);
                if (pet.ActionKind == PartyPet.ActionSpin)
                {
                    float progress = 1f - pet.ActionTimer / 1.15f;
                    hopY = Mathf.Sin(progress * Mathf.PI) * 0.42f;
                    actionSpin = progress * 720f;
                }
                else if (pet.ActionKind == PartyPet.ActionFeed)
                {
                    float progress = 1f - pet.ActionTimer;
                    hopY = Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 3f)) * 0.16f;
                }
                else
                {
                    hopY = Mathf.Abs(Mathf.Sin(pet.ActionTimer * Mathf.PI * 3f)) * 0.18f;
                }
            }

            if (pet.TreatTimer > 0f && pet.TreatProp != null)
            {
                pet.TreatTimer = Mathf.Max(0f, pet.TreatTimer - deltaTime);
                float progress = 1f - pet.TreatTimer / 0.95f;
                float arc = Mathf.Clamp01(progress * 1.2f);
                pet.TreatProp.localPosition = new Vector3(Mathf.Lerp(0.08f, 0f, arc), Mathf.Lerp(0.72f, 0.36f, arc) + Mathf.Sin(arc * Mathf.PI) * 0.22f, Mathf.Lerp(0.36f, 0.16f, arc));
                pet.TreatProp.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.25f, arc);
                pet.TreatProp.Rotate(240f * deltaTime, 320f * deltaTime, 0f);
                if (pet.TreatTimer <= 0.04f) pet.TreatProp.gameObject.SetActive(false);
            }
            else if (pet.TreatProp != null && pet.TreatProp.gameObject.activeSelf)
            {
                pet.TreatProp.gameObject.SetActive(false);
            }

            if (!floating && moveSpeed > 0.35f)
            {
                pet.HopPhase += deltaTime * 14f;
                hopY += Mathf.Abs(Mathf.Sin(pet.HopPhase)) * 0.045f;
            }

            // 朝向平滑过渡
            float desiredYaw = pet.Yaw;
            if (PhotoCameraActive && studioPose && Camera != null)
            {
                Vector3 toCam = Camera.transform.position - pet.Position;
                desiredYaw = new Vector2(toCam.x, toCam.z).sqrMagnitude > 0.01f ? Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg : owner.Root.eulerAngles.y;
            }
            else if (studioPose) desiredYaw = owner.Root.eulerAngles.y;
            else if (moveSpeed > 0.35f) desiredYaw = Mathf.Atan2(toTarget.x, toTarget.y) * Mathf.Rad2Deg;
            else
            {
                Vector2 lookOwner = new Vector2(ownerPos.x - pet.Position.x, ownerPos.z - pet.Position.z);
                if (lookOwner.sqrMagnitude > 0.04f) desiredYaw = Mathf.Atan2(lookOwner.x, lookOwner.y) * Mathf.Rad2Deg;
            }
            pet.Yaw = Mathf.LerpAngle(pet.Yaw, desiredYaw, 1f - Mathf.Exp(-12f * deltaTime));

            pet.Root.localPosition = pet.Position + Vector3.up * hopY;
            pet.Root.localRotation = Quaternion.Euler(0f, pet.Yaw + actionSpin, 0f);

            // 动画状态切换
            if (pet.Animator != null)
            {
                string targetClip = pet.ActionTimer > 0f && pet.HasHappy ? "Happy" : (moveSpeed > 0.35f && pet.HasRun ? "Run" : (pet.HasIdle ? "Idle" : null));
                if (targetClip != null)
                {
                    pet.Animator.speed = targetClip == "Run" ? Mathf.Clamp(moveSpeed / 3.2f, 0.85f, 1.5f) : 1f;
                    if (targetClip != pet.CurrentClip)
                    {
                        pet.CurrentClip = targetClip;
                        pet.Animator.CrossFadeInFixedTime(targetClip, 0.12f, 0);
                    }
                }
            }
        }

        void UpdateYardPets(int localPetKind, float deltaTime)
        {
            for (int i = 0; i < yardPets.Count; i++)
            {
                YardPet yp = yardPets[i];
                if (yp.Root == null) continue;
                bool visible = !PetCameraActive && !WardrobeCameraActive && yp.Kind != localPetKind;
                if (yp.Root.gameObject.activeSelf != visible) yp.Root.gameObject.SetActive(visible);
                if (!visible) continue;

                bool moving = false;
                if (yp.PauseTimer > 0f)
                {
                    yp.PauseTimer -= deltaTime;
                    if (yp.PauseTimer <= 0f)
                    {
                        float ang = (Time.time * 1.7f + i * 2.1f) % (Mathf.PI * 2f);
                        float rad = 1.6f + (i % 2) * 0.65f;
                        Vector3 cand = PetHousePos + new Vector3(Mathf.Cos(ang) * rad - 0.3f, 0f, Mathf.Sin(ang) * rad - 0.5f);
                        cand.x = Mathf.Clamp(cand.x, 4.9f, 9.2f);
                        cand.z = Mathf.Clamp(cand.z, 1.6f, 5.4f);
                        yp.Target = cand;
                        yp.WalkTimer = 2.6f;
                    }
                }
                else
                {
                    Vector3 d = yp.Target - yp.Pos;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist > 0.18f && yp.WalkTimer > 0f)
                    {
                        moving = true;
                        yp.WalkTimer -= deltaTime;
                        float step = Mathf.Min(dist, 1.55f * deltaTime);
                        Vector3 dir = d / dist;
                        yp.Pos += dir * step;
                        float hdx = yp.Pos.x - PetHousePos.x, hdz = yp.Pos.z - PetHousePos.z;
                        float hdSqr = hdx * hdx + hdz * hdz;
                        const float houseKeepOut = 1.75f;
                        if (hdSqr < houseKeepOut * houseKeepOut && hdSqr > 1e-5f)
                        {
                            float hd = Mathf.Sqrt(hdSqr);
                            yp.Pos.x = PetHousePos.x + hdx / hd * houseKeepOut;
                            yp.Pos.z = PetHousePos.z + hdz / hd * houseKeepOut;
                        }
                        ResolvePetBoxPushout(ref yp.Pos.x, ref yp.Pos.z, yp.Pos.y);
                        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                        yp.Yaw = Mathf.LerpAngle(yp.Yaw, targetYaw, 1f - Mathf.Exp(-8f * deltaTime));
                        yp.HopPhase += deltaTime * 11f;
                    }
                    else
                    {
                        yp.PauseTimer = 1.8f + (i % 3) * 0.8f;
                    }
                }
                float hop = moving ? Mathf.Abs(Mathf.Sin(yp.HopPhase)) * 0.035f : 0f;
                if (!moving && yp.HopPhase > 0f)
                {
                    yp.HopPhase += deltaTime * 9f;
                    hop = Mathf.Abs(Mathf.Sin(yp.HopPhase)) * 0.14f;
                    if (yp.HopPhase >= Mathf.PI * 2f) yp.HopPhase = 0f;
                }
                yp.Root.localPosition = yp.Pos + Vector3.up * hop;
                yp.Root.localRotation = Quaternion.Euler(0f, yp.Yaw, 0f);
                if (yp.Animator != null)
                {
                    string want = moving && yp.HasRun ? "Run" : (yp.HasIdle ? "Idle" : null);
                    if (want != null && want != yp.CurrentClip)
                    {
                        yp.CurrentClip = want;
                        yp.Animator.CrossFadeInFixedTime(want, 0.14f, 0);
                    }
                }
            }
        }

        void ResolvePetBoxPushout(ref float px, ref float pz, float py)
        {
            if (sim == null) return;
            const float radius = 0.42f;
            IReadOnlyList<FixBox> boxes = sim.Physics.Boxes;
            for (int i = 0; i < boxes.Count; i++)
            {
                FixBox b = boxes[i];
                if (b.SurfaceVelocity.X.Raw != 0 || b.SurfaceVelocity.Z.Raw != 0) continue;
                float minY = b.Min.Y.ToFloat(), maxY = b.Max.Y.ToFloat();
                if (maxY - minY < 0.25f || maxY <= py + 0.15f || minY >= py + 1.15f) continue;
                float x0 = b.Min.X.ToFloat(), x1 = b.Max.X.ToFloat(), z0 = b.Min.Z.ToFloat(), z1 = b.Max.Z.ToFloat();
                if (px <= x0 - radius || px >= x1 + radius || pz <= z0 - radius || pz >= z1 + radius) continue;
                float cx = Mathf.Clamp(px, x0, x1);
                float cz = Mathf.Clamp(pz, z0, z1);
                float dx = px - cx, dz = pz - cz;
                float d2 = dx * dx + dz * dz;
                if (d2 >= radius * radius) continue;
                if (d2 > 1e-6f)
                {
                    float d = Mathf.Sqrt(d2);
                    px += (dx / d) * (radius - d);
                    pz += (dz / d) * (radius - d);
                }
                else
                {
                    float dl = px - x0, dr = x1 - px, db = pz - z0, df = z1 - pz;
                    float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, df));
                    if (m == dl) px = x0 - radius;
                    else if (m == dr) px = x1 + radius;
                    else if (m == db) pz = z0 - radius;
                    else pz = z1 + radius;
                }
            }
            if (homeFurnitureColliders.Count > 0 && px > 26f && pz < -22f)
            {
                const float furnRad = 0.36f;
                for (int i = 0; i < homeFurnitureColliders.Count; i++)
                {
                    Bounds fb = homeFurnitureColliders[i];
                    if (fb.max.y <= py + 0.10f || fb.min.y >= py + 1.15f) continue;
                    float x0 = fb.min.x, x1 = fb.max.x, z0 = fb.min.z, z1 = fb.max.z;
                    if (px <= x0 - furnRad || px >= x1 + furnRad || pz <= z0 - furnRad || pz >= z1 + furnRad) continue;
                    float cx = Mathf.Clamp(px, x0, x1);
                    float cz = Mathf.Clamp(pz, z0, z1);
                    float dx = px - cx, dz = pz - cz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= furnRad * furnRad) continue;
                    if (d2 > 1e-6f)
                    {
                        float d = Mathf.Sqrt(d2);
                        px += (dx / d) * (furnRad - d);
                        pz += (dz / d) * (furnRad - d);
                    }
                    else
                    {
                        float dl = px - x0, dr = x1 - px, db = pz - z0, df = z1 - pz;
                        float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, df));
                        if (m == dl) px = x0 - furnRad;
                        else if (m == dr) px = x1 + furnRad;
                        else if (m == db) pz = z0 - furnRad;
                        else pz = z1 + furnRad;
                    }
                }
            }
        }
    }
}
