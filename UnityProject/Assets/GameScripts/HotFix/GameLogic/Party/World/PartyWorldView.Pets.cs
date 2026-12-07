using System.Collections.Generic;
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
            public float Yaw, HopPhase, ActionTimer, SpinAngle, RippleTimer, TreatTimer;
            public int ActionKind;
            public bool Initialized, HasIdle, HasRun, HasHappy;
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
            if (house != null) house.name = "pet-house";
            petHouseTransform = house;

            Mesh patioMesh = ParkMeshes.RoundedBox(new Vector3(3.8f, 0.04f, 3.6f), 0.14f);
            GameObject patio = MeshObject("pet-yard-pad", patioMesh, new Vector3(PetHousePos.x - 0.35f, 0.012f, PetHousePos.z - 0.45f), "stone_top", false);
            patio.transform.localRotation = Quaternion.Euler(0f, -15f, 0f);
            Decal("path-pet-yard", 3.5f, 0.4f, 6.2f, 2.6f, "path");

            SpawnFit("prop_balloons_pink", new Vector3(PetHousePos.x + 1.35f, 0f, PetHousePos.z + 0.55f), -20f, new Vector3(0.85f, 1.65f, 0.85f));
            decorFootprints.Add(new Vector3(PetHousePos.x, PetHousePos.z, 3.05f));

            int[] yardSpecies = { 2, 3, 4, 6 };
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

        void HandleNetworkPetAction(int ownerId, int actionKind)
        {
            if (ownerId == client.PlayerId) return; // 本地触发已在按下的瞬间播放，避免重复双倍爆发
            TriggerPetActionVisual(ownerId, actionKind);
        }

        public void TriggerPetActionVisual(int ownerId, int actionKind)
        {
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
            }
            else if (pet.ActionKind == PartyPet.ActionSpin)
            {
                fx.DressUpMagic(at);
            }
            else
            {
                fx.Hearts(at, 12);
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

            if (cachedTorusMesh == null) cachedTorusMesh = PartyMeshes.Torus(0.28f, 0.088f, 24, 12);
            var swimRingGo = new GameObject("SwimRing");
            swimRingGo.transform.SetParent(holder, false);
            swimRingGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            swimRingGo.transform.localScale = new Vector3(1.06f, 0.92f, 1.12f);
            swimRingGo.AddComponent<MeshFilter>().sharedMesh = cachedTorusMesh;
            var swimRenderer = swimRingGo.AddComponent<MeshRenderer>();
            Material baseRingMat = assets.GetMaterial("white");
            Material swimMat = baseRingMat != null ? new Material(baseRingMat) : null;
            if (swimMat != null)
            {
                swimMat.SetFloat("_Glossiness", 0.52f);
                swimRenderer.sharedMaterial = swimMat;
            }
            swimRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            swimRingGo.SetActive(false);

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
                SwimRing = swimRingGo.transform,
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

        void ApplyPetColor(PetActor pet, int colorIndex)
        {
            int c = PartyPet.ClampColor(colorIndex);
            if (pet.ColorIndex == c) return;
            pet.ColorIndex = c;
            Color tint = PetCollarColors[c];
            if (pet.CollarMat != null) pet.CollarMat.color = tint;
            if (pet.SwimRingMat != null) pet.SwimRingMat.color = tint;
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
            bool studioPose = owner.Id == client.PlayerId && (WardrobeCameraActive || PetCameraActive);

            Vector3 targetPos = studioPose
                ? ownerPos + ownerRight * 0.86f + ownerFwd * 0.28f
                : ownerPos - ownerFwd * 1.18f + ownerRight * 0.68f;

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

            // 水面与地面高度判定
            bool riding = ownerPlayer.State == PartyPlayerState.Riding;
            bool inWestLagoon = !riding && pet.Position.x >= -63.4f && pet.Position.x <= -43.8f && pet.Position.z >= -12.4f && pet.Position.z <= 12.4f && ownerPos.y < 0.9f;
            bool inEastPool = !riding && pet.Position.x >= 57.0f && pet.Position.x <= 73.0f && pet.Position.z >= -19.0f && pet.Position.z <= -5.0f && ownerPos.y < 1.1f;
            float groundY = GroundHeightBelow(new Vector3(pet.Position.x, Mathf.Max(ownerPos.y + 1.4f, pet.Position.y + 1.4f), pet.Position.z));
            bool inOcean = !riding && groundY < -1.8f && ownerPos.y < 0.8f;
            bool ownerSwim = !riding && ownerPlayer.State == PartyPlayerState.Swimming;
            bool floating = !studioPose && (ownerSwim || inWestLagoon || inEastPool || inOcean);

            float targetY;
            if (floating)
            {
                float waterY = (inOcean && !inWestLagoon && !inEastPool) ? -3.1f : -0.04f;
                targetY = waterY - 0.14f + Mathf.Sin(Time.time * 3.1f + pet.OwnerId) * 0.035f;
                pet.Position.y = Mathf.Lerp(pet.Position.y, targetY, 1f - Mathf.Exp(-8f * deltaTime));
                if (pet.SwimRing != null && !pet.SwimRing.gameObject.activeSelf) pet.SwimRing.gameObject.SetActive(true);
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
            if (studioPose) desiredYaw = owner.Root.eulerAngles.y;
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
    }
}
