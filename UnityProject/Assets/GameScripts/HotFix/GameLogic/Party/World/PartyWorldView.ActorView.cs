using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 角色和道具外观：创建/销毁视图、动画剪辑选择、贴地阴影、每个逻辑帧的状态记录、每帧的插值渲染。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        /// <summary>给角色换上 gmsassets 的真实配饰；外观整数由 PartyLook 确定性解释，人形角色由脚下色环标识队伍色。</summary>
        void Dress(Transform model, int playerId)
        {
            if (model.name.StartsWith("PartyAvatar")) return;   // AvatarV4 prefab 已包含整套服装/帽子/背包，脚下用 TeamRing 标识队伍色。

            Material main = ColorMaterial(ColorFor(playerId));
            GameObject badge = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(badge.GetComponent<Collider>());
            badge.name = "color-badge";
            badge.transform.SetParent(model, false);
            badge.transform.localPosition = new Vector3(0f, 0.52f, 0.39f);
            badge.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            badge.transform.localScale = new Vector3(0.17f, 0.012f, 0.17f);
            badge.GetComponent<Renderer>().sharedMaterial = main;

            int look = client.LookOf(playerId);
            string[] hats = { "hat_viking", "hat_sun", "hat_bear", "hat_cat", "hat_penguin", "hat_headphones" };
            string[] glasses = { "glasses_round", "glasses_sport", "glasses_ski" };
            string[] backs = { "back_bag", "back_cat", "back_penguin", "back_shell" };

            int hat = PartyLook.Hat(look);
            if (hat >= 0 && hat < hats.Length)
                AttachAccessory(model, hats[hat], new Vector3(0f, 0.79f, 0.01f), new Vector3(0.66f, 0.42f, 0.66f), true);
            int glassesIndex = PartyLook.GlassesIndex(look);
            if (glassesIndex >= 0 && glassesIndex < glasses.Length)
                AttachAccessory(model, glasses[glassesIndex], new Vector3(0f, 0.65f, 0.35f), new Vector3(0.52f, 0.2f, 0.2f), false);
            int back = PartyLook.Back(look);
            if (back >= 0 && back < backs.Length)
                AttachAccessory(model, backs[back], new Vector3(0f, 0.5f, -0.34f), new Vector3(0.58f, 0.56f, 0.28f), false);
            if (PartyLook.Scarf(look))
                AttachAccessory(model, "scarf_striped", new Vector3(0f, 0.37f, 0f), new Vector3(0.66f, 0.25f, 0.66f), false);
        }

        /// <summary>
        /// 挂一个 Avatar 配饰并归一化到角色尺寸。Avatar FBX 是 SkinnedMesh，原始绑定空间和水滴角色不同，
        /// 所以不信赖 pivot：按渲染包围盒统一缩放，再把包围盒中心（帽子是底面中心）对齐到挂点。
        /// </summary>
        Transform AttachAccessory(Transform model, string modelName, Vector3 anchor, Vector3 targetSize, bool alignBottom)
        {
            GameObject prefab = assets.GetModel(modelName);
            if (prefab == null) return null;
            GameObject item = Object.Instantiate(prefab, model, false);
            item.name = modelName;
            foreach (Collider collider in item.GetComponentsInChildren<Collider>(true)) Object.Destroy(collider);
            foreach (Animator animator in item.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            item.transform.localPosition = Vector3.zero;
            item.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);   // Avatar 资源的前方约为 -X，水滴角色前方是 +Z

            if (!TryRenderBounds(item.transform, out Bounds bounds)) return item.transform;
            float sx = targetSize.x / Mathf.Max(0.001f, bounds.size.x);
            float sy = targetSize.y / Mathf.Max(0.001f, bounds.size.y);
            float sz = targetSize.z / Mathf.Max(0.001f, bounds.size.z);
            float scale = Mathf.Min(sx, Mathf.Min(sy, sz));
            if (float.IsFinite(scale) && scale > 0.0001f) item.transform.localScale *= scale;
            if (!TryRenderBounds(item.transform, out bounds)) return item.transform;

            Vector3 wanted = model.TransformPoint(anchor);
            Vector3 correction = wanted - bounds.center;
            if (alignBottom) correction.y = wanted.y - bounds.min.y;
            item.transform.position += correction;
            return item.transform;
        }

        static bool TryRenderBounds(Transform root, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                Bounds b = renderer.bounds;
                if (!any) { bounds = b; any = true; }
                else bounds.Encapsulate(b);
            }
            return any;
        }

        /// <summary>脚步地表编码：0 草地、1 木头、2 石头/玻璃、3 泥沙。只用同一份只读地形数据，纯表现。</summary>
        int FootstepSurface(Vector3 position)
        {
            for (int i = 0; i < PartyParkLevel.Blocks.Length; i++)
            {
                FixBox b = PartyParkLevel.Blocks[i].Box;
                if (position.x < b.Min.X.ToFloat() || position.x > b.Max.X.ToFloat() || position.z < b.Min.Z.ToFloat() || position.z > b.Max.Z.ToFloat()) continue;
                if (Mathf.Abs(position.y - b.Max.Y.ToFloat()) > 1.2f) continue;
                switch (PartyParkLevel.Blocks[i].Kind)
                {
                    case ParkBlockKind.Bridge:
                    case ParkBlockKind.Deck:
                    case ParkBlockKind.Floor:
                        return 1;
                    case ParkBlockKind.Glass:
                    case ParkBlockKind.PoolFloor:
                    case ParkBlockKind.PoolWall:
                    case ParkBlockKind.Stair:
                    case ParkBlockKind.Rock:
                        return 2;
                }
            }
            for (int i = 0; i < PartyLevel.Blocks.Length; i++)
            {
                FixBox b = PartyLevel.Blocks[i].Box;
                if (position.x < b.Min.X.ToFloat() || position.x > b.Max.X.ToFloat() || position.z < b.Min.Z.ToFloat() || position.z > b.Max.Z.ToFloat()) continue;
                if (Mathf.Abs(position.y - b.Max.Y.ToFloat()) > 1.2f) continue;
                if (PartyLevel.Blocks[i].Kind == PartyBlockKind.Arena) return 3;
                if (PartyLevel.Blocks[i].Kind == PartyBlockKind.Stone || PartyLevel.Blocks[i].Kind == PartyBlockKind.Conveyor) return 2;
            }
            return 0;
        }

        Transform CreateShadow(float size)
        {
            GameObject shadow = MeshObject("blob-shadow", PartyMeshes.Quad(), Vector3.zero, "blob_shadow", false);
            shadow.transform.localScale = Vector3.one * size;
            return shadow.transform;
        }

        Transform CreateTeamRing(int playerId)
        {
            Material baseMat = assets.GetMaterial("white");
            GameObject ring = MeshObject("team-ring", PartyMeshes.Ring(0.44f, 0.62f, 24), Vector3.zero, "white", false);
            if (baseMat != null)
            {
                var mat = new Material(baseMat);
                Color ringColor = Color.Lerp(ColorFor(playerId), Color.black, 0.14f);
                ringColor.a = 1f;
                mat.color = ringColor;
                mat.SetFloat("_Glossiness", 0.05f);
                ring.GetComponent<Renderer>().sharedMaterial = mat;
            }
            ring.transform.localScale = Vector3.one;
            return ring.transform;
        }

        /// <summary>某个位置正下方最近的地面高度（只看静态地形和平台），没有地面返回一个很低的值。只用于画阴影。</summary>
        float GroundHeightBelow(Vector3 position, bool includeProps = true)
        {
            float best = -100f;
            for (int i = 0; i < PartyLevel.Blocks.Length; i++)
            {
                FixBox b = PartyLevel.Blocks[i].Box;
                if (PartyLevel.Blocks[i].Kind == PartyBlockKind.Tree || PartyLevel.Blocks[i].Kind == PartyBlockKind.Fence) continue;
                float top = b.Max.Y.ToFloat();
                if (position.x < b.Min.X.ToFloat() || position.x > b.Max.X.ToFloat() || position.z < b.Min.Z.ToFloat() || position.z > b.Max.Z.ToFloat()) continue;
                if (top <= position.y + 0.3f && top > best) best = top;
            }
            for (int i = 0; i < PartyParkLevel.Blocks.Length; i++)
            {
                ParkBlockKind k = PartyParkLevel.Blocks[i].Kind;
                if (k == ParkBlockKind.Roof || k == ParkBlockKind.Frame || k == ParkBlockKind.Rail) continue;
                FixBox b = PartyParkLevel.Blocks[i].Box;
                float top = b.Max.Y.ToFloat();
                if (position.x < b.Min.X.ToFloat() || position.x > b.Max.X.ToFloat() || position.z < b.Min.Z.ToFloat() || position.z > b.Max.Z.ToFloat()) continue;
                if (top <= position.y + 0.3f && top > best) best = top;
            }
            for (int i = 0; i < PartyArchipelagoLevel.Blocks.Length; i++)
            {
                ArchipelagoBlockKind ak = PartyArchipelagoLevel.Blocks[i].Kind;
                if (ak == ArchipelagoBlockKind.Rail || (!includeProps && ak == ArchipelagoBlockKind.PropSolid)) continue;
                FixBox b = PartyArchipelagoLevel.Blocks[i].Box;
                float top = b.Max.Y.ToFloat();
                if (position.x < b.Min.X.ToFloat() || position.x > b.Max.X.ToFloat() || position.z < b.Min.Z.ToFloat() || position.z > b.Max.Z.ToFloat()) continue;
                if (top <= position.y + 0.3f && top > best) best = top;
            }
            for (int i = 0; i < platforms.Count; i++)
            {
                Vector3 min = platformPositions[i].Current, size = sim.Physics.Platforms[i].Size.ToVector3();
                if (position.x < min.x || position.x > min.x + size.x || position.z < min.z || position.z > min.z + size.z) continue;
                float top = min.y + size.y;
                if (top <= position.y + 0.3f && top > best) best = top;
            }
            return best;
        }

        // ---- 每个逻辑帧：记录状态、处理事件 ------------------------------

        Actor CreateActor(FixBody body)
        {
            var actor = new Actor { Id = body.Id, IsPlayer = body.Id < PartyLevel.FirstPropId, IsBall = body.Shape == FixShape.Cylinder && body.Dynamic };
            if (actor.IsPlayer)
            {
                actor.Root = new GameObject("Player " + body.Id).transform;
                actor.Root.SetParent(root, false);
                actor.Appearance = (body.Id == client.PlayerId && WardrobePreviewAppearance.HasValue)
                    ? WardrobePreviewAppearance.Value
                    : client.AppearanceOf(body.Id);
                actor.LookIndex = PartyLook.GetOutfit(actor.Appearance) % assets.characters.Length;
                GameObject prefab = assets.characters[actor.LookIndex];
                actor.Model = Object.Instantiate(prefab, actor.Root, false).transform;
                actor.Model.localPosition = Vector3.zero;
                actor.Animation = actor.Model.GetComponent<Animation>();
                actor.Humanoid = actor.Model.GetComponentInChildren<Animator>(true);
                Transform face = actor.Model.Find("Visual/FaceHead");
                if (face == null)
                {
                    foreach (Transform child in actor.Model.GetComponentsInChildren<Transform>(true))
                        if (child.name == "FaceHead") { face = child; break; }
                }
                actor.FaceRenderer = face != null ? face.GetComponent<SkinnedMeshRenderer>() : null;
                if (actor.Animation != null)
                {
                    foreach (AnimationState state in actor.Animation)
                    {
                        bool once = state.name == "jump" || state.name.StartsWith("emote") || state.name == "pick-up" || state.name == "die" || state.name.StartsWith("interact");
                        state.wrapMode = once ? WrapMode.ClampForever : WrapMode.Loop;
                    }
                    actor.Animation.Play("idle");
                }
                Dress(actor.Model, body.Id);
                if (actor.Humanoid != null) ApplyAvatarCustomization(actor, actor.Appearance);
                var trailObject = new GameObject("dash-trail");
                trailObject.transform.SetParent(actor.Root, false);
                trailObject.transform.localPosition = new Vector3(0f, 0.55f, -0.15f);
                actor.DashTrail = trailObject.AddComponent<TrailRenderer>();
                actor.DashTrail.time = 0.32f;
                actor.DashTrail.minVertexDistance = 0.06f;
                actor.DashTrail.startWidth = 0.34f;
                actor.DashTrail.endWidth = 0.03f;
                actor.DashTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                actor.DashTrail.sharedMaterial = assets.GetMaterial("fx_trail") ?? assets.GetMaterial("fx_spark");
                Color trailColor = Color.Lerp(ColorFor(body.Id), Color.white, 0.30f);
                actor.DashTrail.startColor = new Color(trailColor.r, trailColor.g, trailColor.b, 0.90f);
                actor.DashTrail.endColor = new Color(1f, 1f, 1f, 0f);
                actor.DashTrail.emitting = false;
                actor.Shadow = CreateShadow(1.25f);
                if (actor.Humanoid != null) actor.TeamRing = CreateTeamRing(body.Id);
            }
            else if (actor.IsBall)
            {
                actor.Root = new GameObject("Ball " + body.Id).transform;
                actor.Root.SetParent(root, false);
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(sphere.GetComponent<Collider>());
                sphere.transform.SetParent(actor.Root, false);
                float diameter = body.Radius.ToFloat() * 2f;
                sphere.transform.localScale = Vector3.one * diameter;
                sphere.transform.localPosition = Vector3.up * body.Radius.ToFloat();
                sphere.GetComponent<Renderer>().sharedMaterial = assets.GetMaterial(body.Id % 3 == 0 ? "ball_c" : (body.Id % 3 == 1 ? "ball_a" : "ball_b"));
                actor.Model = sphere.transform;
                actor.Shadow = CreateShadow(diameter * 1.15f);
            }
            else
            {
                string[] crateModels = { "crate", "crate-strong", "crate-item" };
                string crateModel = crateModels[body.Id % crateModels.Length];
                actor.Root = Spawn(crateModel, Vector3.zero, 0f, body.Height.ToFloat() / (crateModel == "crate-strong" ? 0.6f : 0.5f));
                actor.Root.name = "Crate " + body.Id;
                actor.Model = actor.Root.childCount > 0 ? actor.Root.GetChild(0) : actor.Root;
            }
            actor.Position.Reset(body.Position.ToVector3());
            actor.LastShown = body.Position.ToVector3();
            actors.Add(body.Id, actor);
            return actor;
        }

        void Capture()
        {
            if (disposed) return;
            bool snap = snapNext;
            snapNext = false;
            foreach (Actor actor in actors.Values) actor.Seen = false;

            IReadOnlyList<FixBody> bodies = sim.Physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody body = bodies[i];
                Vector3 position = body.Position.ToVector3();
                if (actors.TryGetValue(body.Id, out Actor existing) && existing.IsPlayer)
                    SyncPlayerAppearance(existing, body, !snap && !WardrobeCameraActive);
                if (!actors.TryGetValue(body.Id, out Actor actor)) actor = CreateActor(body);
                else if (snap || (position - actor.Position.Current).sqrMagnitude > 36f) actor.Position.Reset(position);
                else actor.Position.Push(position);
                actor.Seen = true;
                if (!actor.IsPlayer && !snap && body.HeldBy == 0)
                {
                    float vy = body.Velocity.Y.ToFloat();
                    if (actor.IsBall && actor.PrevVelY < -2.5f && vy > 0.5f)
                    {
                        actor.Squash = 0.35f;
                        fx.Dust(position, 3);
                        Play("boing", position, Mathf.Clamp01(-actor.PrevVelY / 10f), body.Id);
                    }
                    if (!actor.IsBall)
                    {
                        if (body.Grounded && !actor.PrevGrounded && actor.PrevVelY < -3f)
                        {
                            actor.Squash = 0.2f;
                            fx.Dust(position, 8);
                            Play("thud", position, 0.9f, body.Id);
                        }
                        float speed = new Vector2(body.Velocity.X.ToFloat(), body.Velocity.Z.ToFloat()).magnitude;
                        actor.ScrapeTimer -= 1f / 30f;
                        if (body.Grounded && speed > 0.8f && actor.ScrapeTimer <= 0f)
                        {
                            actor.ScrapeTimer = 0.28f;
                            fx.Dust(position, 2);
                            Play("scrape", position, 0.5f, body.Id);
                        }
                    }
                    actor.PrevVelY = vy;
                    actor.PrevGrounded = body.Grounded;
                }
            }

            scratch.Clear();
            foreach (KeyValuePair<int, Actor> pair in actors)
                if (!pair.Value.Seen) scratch.Add(pair.Key);
            for (int i = 0; i < scratch.Count; i++)
            {
                int victimId = scratch[i];
                Actor victim = actors[victimId];
                CleanupActorToy(victimId);
                if (victim.Shadow != null) Object.Destroy(victim.Shadow.gameObject);
                if (victim.TeamRing != null) Object.Destroy(victim.TeamRing.gameObject);
                Object.Destroy(victim.Root.gameObject);
                actors.Remove(victimId);
            }

            CaptureProps(snap);
            CapturePark(snap);

            if (client.Sync.State == SyncClientState.Running) HandleEvents();
        }

        string ChooseClip(PartyPlayer player, FixBody body)
        {
            if (body.HeldBy != 0) return "fall";
            switch (player.State)
            {
                case PartyPlayerState.Stunned: return body.Grounded ? "die" : "fall";
                case PartyPlayerState.GetUp: return "pick-up";
                case PartyPlayerState.Dash: return "crouch";
                case PartyPlayerState.Riding:
                    return player.Ride.Kind == Rides.RideKind.Slide || player.Ride.Kind == Rides.RideKind.WaterSlide ? "crouch" : "sit";
                case PartyPlayerState.Swimming:
                    return "walk";
                case PartyPlayerState.Emote:
                    switch (player.Emote)
                    {
                        case 1: return "emote-yes";
                        case 2: return "emote-no";
                        case 3: return "sit";
                        default: return "interact-right";
                    }
            }
            if (body.Carrying != 0 || sim.TryGetHeldItem(player.Id, out _)) return "holding-both";
            if (!body.Grounded) return body.Velocity.Y.Raw > 0 ? "jump" : "fall";
            float speed = new Vector2(body.MoveVelocity.X.ToFloat(), body.MoveVelocity.Z.ToFloat()).magnitude;
            float runSpeed = sim.Config.RunSpeedMmps / 1000f;
            if (speed > runSpeed * 0.8f) return "sprint";
            return speed > 0.5f ? "walk" : "idle";
        }

        bool IsPushingCrate(FixBody playerBody, Vector3 facing)
        {
            Vector3 pPos = playerBody.Position.ToVector3();
            Vector2 f = new Vector2(facing.x, facing.z);
            if (f.sqrMagnitude < 0.001f) return false;
            f.Normalize();
            IReadOnlyList<FixBody> bodies = sim.Physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                FixBody b = bodies[i];
                if (b.Id < PartyLevel.FirstPropId || b.Shape != FixShape.Box || !b.Dynamic || b.HeldBy != 0) continue;
                Vector3 bPos = b.Position.ToVector3();
                if (Mathf.Abs(bPos.y - pPos.y) > 0.6f) continue;
                Vector2 d = new Vector2(bPos.x - pPos.x, bPos.z - pPos.z);
                float dist = d.magnitude;
                if (dist < 1.35f && dist > 0.05f && Vector2.Dot(d / dist, f) > 0.45f) return true;
            }
            return false;
        }

        string ChooseHumanoidClip(PartyPlayer player, FixBody body, bool localControl, float moveSpeed, bool pushingCrate, bool wasMoving)
        {
            if (body.HeldBy != 0) return "HighFall_loop";
            switch (player.State)
            {
                case PartyPlayerState.Stunned: return body.Grounded ? "Dizzy_loop" : "HighFall_loop";
                case PartyPlayerState.GetUp: return "Hurt_loop";
                case PartyPlayerState.Dash: return "RunLoop";
                case PartyPlayerState.Riding:
                    return player.Ride.Kind == Rides.RideKind.Slide || player.Ride.Kind == Rides.RideKind.WaterSlide ? "PartySlideSit" : "BenchSitIdleLoop";
                case PartyPlayerState.Swimming:
                    return "SwimLoop";
                case PartyPlayerState.Emote:
                    switch (player.Emote)
                    {
                        case 1: return "Cheer_loop";
                        case 2: return "Laugh_loop";
                        case 3: return "GroundSitIdleLoop";
                        default: return "Peace";
                    }
            }
            if (!body.Grounded) return body.Velocity.Y.ToFloat() < -5f ? "HighFall_loop" : "JumpLoop";
            if (pushingCrate) return "Push_loop";
            bool moving = localControl || moveSpeed > (wasMoving ? 0.14f : 0.22f);
            return moving ? "Locomotion" : "IdleLoop";
        }

        string AvatarFaceFor(PartyPlayer player, FixBody body)
        {
            if (player.State == PartyPlayerState.Stunned || body.HeldBy != 0) return "dizzy";
            if (player.State == PartyPlayerState.Emote) return player.Emote == 2 ? "cry" : "happy";
            if (player.State == PartyPlayerState.Swimming) return "happy";
            if (player.State == PartyPlayerState.Riding && player.Ride.Kind != Rides.RideKind.Seat) return "happy";
            if (player.State == PartyPlayerState.GetUp) return "cry";
            return "default";
        }

        static readonly Color[] HairDyes =
        {
            Color.white,
            new Color(0.45f, 0.26f, 0.14f), new Color(0.92f, 0.74f, 0.24f), new Color(0.18f, 0.44f, 0.88f),
            new Color(0.95f, 0.46f, 0.72f), new Color(0.84f, 0.20f, 0.24f), new Color(0.24f, 0.78f, 0.68f),
            new Color(0.56f, 0.34f, 0.88f)
        };

        static readonly Color[] SkinTones =
        {
            Color.white,
            new Color(1.00f, 0.80f, 0.64f), new Color(0.95f, 0.70f, 0.48f),
            new Color(0.74f, 0.50f, 0.36f), new Color(1.00f, 0.91f, 0.84f)
        };

        Actor SyncPlayerAppearance(Actor actor, FixBody body, bool spawnVfx)
        {
            int desired = (body.Id == client.PlayerId && WardrobePreviewAppearance.HasValue)
                ? WardrobePreviewAppearance.Value
                : client.AppearanceOf(body.Id);
            if (actor.Appearance == desired) return actor;

            if (PartyLook.GetOutfit(actor.Appearance) == PartyLook.GetOutfit(desired) && actor.Humanoid != null)
            {
                ApplyAvatarCustomization(actor, desired);
                actor.Appearance = desired;
                actor.Squash = 0.22f;
                UpdateTeamRingColor(actor, PartyLook.GetColor(desired));
                if (spawnVfx || WardrobeCameraActive) fx.DressUpMagic(actor.Root.position + Vector3.up * 0.85f);
                return actor;
            }

            Vector3 prevPos = actor.Root.localPosition;
            Quaternion prevFacing = actor.Facing;
            if (actor.Shadow != null) Object.Destroy(actor.Shadow.gameObject);
            if (actor.TeamRing != null) Object.Destroy(actor.TeamRing.gameObject);
            Object.Destroy(actor.Root.gameObject);
            actors.Remove(body.Id);

            Actor rebuilt = CreateActor(body);
            rebuilt.Position.Reset(body.Position.ToVector3());
            rebuilt.Root.localPosition = prevPos;
            rebuilt.LastShown = prevPos;
            rebuilt.Facing = prevFacing;
            rebuilt.Root.localRotation = prevFacing;
            rebuilt.Squash = 0.24f;
            if (spawnVfx || WardrobeCameraActive) fx.DressUpMagic(prevPos + Vector3.up * 0.85f);
            return rebuilt;
        }

        void UpdateTeamRingColor(Actor actor, int colorIndex)
        {
            if (actor.TeamRing == null) return;
            Renderer r = actor.TeamRing.GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null) return;
            Color baseC = PlayerColors[Mathf.Abs(colorIndex) % PlayerColors.Length];
            Color ringColor = Color.Lerp(baseC, Color.black, 0.14f);
            ringColor.a = 1f;
            r.sharedMaterial.color = ringColor;
        }

        void ApplyAvatarCustomization(Actor actor, int packed)
        {
            if (actor == null || actor.Model == null) return;
            Transform visual = actor.Model.Find("Visual");
            Transform skeleton = actor.Model.Find("Visual/AvatarV4Skeleton");
            if (visual == null || skeleton == null) return;

            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                Transform child = visual.GetChild(i);
                if (child.name.StartsWith("custom_acc_")) Object.Destroy(child.gameObject);
            }

            PartyAppearance spec = PartyLook.Unpack(packed);
            foreach (SkinnedMeshRenderer smr in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.gameObject.name;
                if (n.StartsWith("hat_")) smr.enabled = spec.Hat == 0;
                else if (n.StartsWith("glasses_")) smr.enabled = spec.Glasses == 0;
                else if (n.StartsWith("back_")) smr.enabled = spec.Back == 0;
                else if (n.StartsWith("accessory_")) smr.enabled = spec.Scarf == 0;
                else if (n.StartsWith("hair_"))
                {
                    smr.enabled = spec.HairStyle == 0;
                    if (smr.enabled)
                    {
                        if (spec.HairDye > 0 && spec.HairDye < HairDyes.Length)
                            smr.material.color = HairDyes[spec.HairDye];
                        else
                        {
                            Material baseMat = assets.GetMaterial("avatar_hair_" + actor.LookIndex);
                            if (baseMat != null) smr.sharedMaterial = baseMat;
                        }
                    }
                }
                else if (n.StartsWith("body_"))
                {
                    if (spec.SkinTone > 0 && spec.SkinTone < SkinTones.Length)
                        smr.material.color = SkinTones[spec.SkinTone];
                    else
                    {
                        Material baseMat = assets.GetMaterial("avatar_skin_" + actor.LookIndex);
                        if (baseMat != null) smr.sharedMaterial = baseMat;
                    }
                }
            }

            actor.CustomSkinColor = (spec.SkinTone > 0 && spec.SkinTone < SkinTones.Length) ? SkinTones[spec.SkinTone] : (Color?)null;
            actor.FaceExpression = "";
            if (actor.FaceRenderer != null)
            {
                Material faceMaterial = assets.GetMaterial("avatar_face_" + actor.LookIndex + "_default");
                if (faceMaterial != null)
                {
                    actor.FaceRenderer.sharedMaterial = faceMaterial;
                    if (actor.CustomSkinColor.HasValue) actor.FaceRenderer.material.color = actor.CustomSkinColor.Value;
                }
            }

            if (spec.HairStyle >= 1 && spec.HairStyle < PartyLook.HairStyleModelKeys.Length)
            {
                Material defaultHairMat = assets.GetMaterial("avatar_hair_" + actor.LookIndex);
                Color hairTint = (spec.HairDye > 0 && spec.HairDye < HairDyes.Length)
                    ? HairDyes[spec.HairDye]
                    : (defaultHairMat != null ? defaultHairMat.color : new Color(0.38f, 0.22f, 0.14f));
                AttachCustomSlot(visual, skeleton, PartyLook.HairStyleModelKeys[spec.HairStyle], hairTint);
            }
            if (spec.Hat >= 2 && spec.Hat < PartyLook.HatModelKeys.Length)
                AttachCustomSlot(visual, skeleton, PartyLook.HatModelKeys[spec.Hat]);
            if (spec.Glasses >= 2 && spec.Glasses < PartyLook.GlassesModelKeys.Length)
                AttachCustomSlot(visual, skeleton, PartyLook.GlassesModelKeys[spec.Glasses]);
            if (spec.Back >= 2 && spec.Back < PartyLook.BackModelKeys.Length)
                AttachCustomSlot(visual, skeleton, PartyLook.BackModelKeys[spec.Back]);
            if (spec.Scarf >= 2)
                AttachCustomSlot(visual, skeleton, PartyLook.ScarfModelKey);
        }

        void AttachCustomSlot(Transform visual, Transform skeleton, string modelKey, Color? tintSlot0 = null)
        {
            if (string.IsNullOrEmpty(modelKey)) return;
            GameObject prefab = assets.GetModel(modelKey);
            if (prefab == null) return;
            GameObject temp = Object.Instantiate(prefab);
            int partIndex = 0;
            foreach (SkinnedMeshRenderer source in temp.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var holder = new GameObject("custom_acc_" + modelKey + "_" + partIndex++);
                holder.transform.SetParent(visual, false);
                var target = holder.AddComponent<SkinnedMeshRenderer>();
                target.sharedMesh = source.sharedMesh;
                target.sharedMaterials = source.sharedMaterials;
                if (tintSlot0.HasValue && target.sharedMaterials.Length > 0 && target.sharedMaterials[0] != null)
                {
                    Material[] mats = target.materials;
                    if (mats.Length > 0 && mats[0] != null)
                    {
                        mats[0].color = tintSlot0.Value;
                        target.materials = mats;
                    }
                }
                Transform[] bones = source.bones;
                var rebound = new Transform[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    Transform found = bones[i] == null ? null : ResolveAvatarBone(skeleton, bones[i].name);
                    rebound[i] = found != null ? found : skeleton;
                }
                target.bones = rebound;
                target.rootBone = source.rootBone != null ? ResolveAvatarBone(skeleton, source.rootBone.name) ?? skeleton : skeleton;
                target.localBounds = source.localBounds;
                target.updateWhenOffscreen = true;
                target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            Object.Destroy(temp);
        }

        static Transform ResolveAvatarBone(Transform skeleton, string boneName)
        {
            Transform exact = FindDeepBone(skeleton, boneName);
            if (exact != null) return exact;
            string stripped = System.Text.RegularExpressions.Regex.Replace(boneName, @"(_[MLR])\d+$", "$1");
            return stripped != boneName ? FindDeepBone(skeleton, stripped) : null;
        }

        static Transform FindDeepBone(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepBone(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>每个渲染帧：角色的插值、动画、挤压形变、脚步声。</summary>
        void RenderActors(float alpha, float deltaTime)
        {
            if (actors.TryGetValue(client.PlayerId, out Actor localActor) && localActor.IsPlayer)
            {
                FixBody localBody = sim.Physics.GetBody(client.PlayerId);
                if (localBody != null) SyncPlayerAppearance(localActor, localBody, !WardrobeCameraActive);
            }
            bool studioActive = WardrobeCameraActive || PetCameraActive;
            Vector3 localStudioPos = localActor != null && localActor.Root != null ? localActor.Root.position : Vector3.zero;
            bool hasLocalActor = localActor != null && localActor.Root != null;
            Vector3 localPosForGreet = localActor != null ? localActor.Position.Current : Vector3.zero;
            foreach (Actor actor in actors.Values)
            {
                Vector3 position = actor.Position.Sample(alpha);
                bool hideForStudio = studioActive && actor.Id != client.PlayerId && (!actor.IsPlayer || (position - localStudioPos).sqrMagnitude < 49f);
                if (actor.Root.gameObject.activeSelf == hideForStudio) actor.Root.gameObject.SetActive(!hideForStudio);
                if (hideForStudio)
                {
                    if (actor.Shadow != null && actor.Shadow.gameObject.activeSelf) actor.Shadow.gameObject.SetActive(false);
                    if (actor.TeamRing != null && actor.TeamRing.gameObject.activeSelf) actor.TeamRing.gameObject.SetActive(false);
                    continue;
                }
                bool drivingHere = false;
                Vector3 drvSeatPos = default;
                Quaternion drvCarRot = default;
                if (actor.IsPlayer && IsPlayerDriving(actor.Id, out PartyVehicleController drvVeh) && drvVeh != null && drvVeh.Transform != null)
                {
                    drivingHere = true;
                    drvSeatPos = drvVeh.DriverSeatWorldPos;
                    drvCarRot = drvVeh.Transform.rotation;
                }
                bool hideLocalModelForPov = drivingHere || (actor.Id == client.PlayerId && (RidePov.Active || VehicleFirstPersonActive));
                if (actor.Model != null && actor.Model != actor.Root && actor.Model.gameObject.activeSelf == hideLocalModelForPov)
                    actor.Model.gameObject.SetActive(!hideLocalModelForPov);
                if (actor.IsPlayer && actorToys.TryGetValue(actor.Id, out ActorToyState activeToy) && activeToy.Prop != null)
                {
                    bool showToy = !drivingHere && !hideLocalModelForPov;
                    if (activeToy.Prop.gameObject.activeSelf != showToy)
                        activeToy.Prop.gameObject.SetActive(showToy);
                }
                if (drivingHere && actor.DashTrail != null)
                {
                    if (actor.DashTrail.emitting) actor.DashTrail.emitting = false;
                    actor.DashTrail.Clear();
                }
                PartyPlayer actorPlayer = actor.IsPlayer ? sim.GetPlayer(actor.Id) : null;
                FixBody actorBody = sim.Physics.GetBody(actor.Id);
                Quaternion? coasterFacing = null;
                bool sittingHere = false;
                bool sleepingHere = false;
                float sitTargetYaw = 0f;
                float sitTargetFloorY = 0f;
                bool balloonRidingRemote = false;

                if (drivingHere)
                {
                    position = drvSeatPos;
                    coasterFacing = drvCarRot;
                }
                else if (actor.Id == client.PlayerId && HomeSitActive)
                {
                    float sitVel = actorBody != null ? new Vector2(actorBody.MoveVelocity.X.ToFloat(), actorBody.MoveVelocity.Z.ToFloat()).magnitude : 0f;
                    if (HomeCameraActive || Aerial.Active || BalloonRideActive || WardrobeCameraActive || PetCameraActive || actorPlayer == null || actorPlayer.State != PartyPlayerState.Normal ||
                        (actorBody != null && actorBody.HeldBy != 0) || LocalMoveHint.sqrMagnitude > 0.08f || sitVel > 0.25f || (position - homeSitBodyOrigin).sqrMagnitude > 0.14f)
                    {
                        ClearHomeSit();
                    }
                    else
                    {
                        position = homeSitPos;
                        sittingHere = true;
                        sleepingHere = homeSitSleep;
                        sitTargetYaw = homeSitYaw;
                        sitTargetFloorY = homeSitFloorY;
                    }
                }
                else if (actor.Id != client.PlayerId && client.Poses.TryGetValue(actor.Id, out PartyPlayerPose remotePose))
                {
                    if ((remotePose.Kind == PartyPlayerPoseKind.Sit || remotePose.Kind == PartyPlayerPoseKind.Sleep) &&
                        actorPlayer != null && actorPlayer.State == PartyPlayerState.Normal && (actorBody == null || actorBody.HeldBy == 0))
                    {
                        Vector3 rpPos = new Vector3(remotePose.Xmm * 0.001f, remotePose.Ymm * 0.001f, remotePose.Zmm * 0.001f);
                        Vector2 d = new Vector2(rpPos.x - position.x, rpPos.z - position.z);
                        if (d.sqrMagnitude <= 3.0f * 3.0f)
                        {
                            position = rpPos;
                            sittingHere = true;
                            sleepingHere = remotePose.Kind == PartyPlayerPoseKind.Sleep;
                            sitTargetYaw = remotePose.YawDeg10 * 0.1f;
                            sitTargetFloorY = remotePose.FloorYmm * 0.001f;
                        }
                    }
                    else if (remotePose.Kind == PartyPlayerPoseKind.BalloonRide && actorPlayer != null && actorPlayer.State == PartyPlayerState.Normal)
                    {
                        balloonRidingRemote = true;
                    }
                }
                else if (actorPlayer != null && actorPlayer.State == PartyPlayerState.Riding && actorPlayer.Ride.Kind == Rides.RideKind.Coaster)
                {
                    int carIdx = actorPlayer.Ride.Seat / 2;
                    if (carIdx >= 0 && carIdx < parkCoasterCars.Count && parkCoasterCars[carIdx] != null)
                    {
                        float sideX = (actorPlayer.Ride.Seat % 2 == 0) ? -0.30f : 0.30f;
                        Transform car = parkCoasterCars[carIdx];
                        position = car.position + car.rotation * new Vector3(sideX, 0.34f, 0.04f);
                        coasterFacing = car.rotation;
                    }
                }
                else if (actorPlayer != null && actorPlayer.State == PartyPlayerState.Riding && actorPlayer.Ride.Kind == Rides.RideKind.FerrisWheel)
                {
                    FerrisWheelConfig fc = sim.Park.FerrisWheel;
                    int perCabin = Mathf.Max(1, fc.SeatsPerCabin);
                    int cabin = ((actorPlayer.Ride.Seat / perCabin) % fc.CabinCount + fc.CabinCount) % fc.CabinCount;
                    int side = actorPlayer.Ride.Seat % perCabin;
                    float wheelDeg = Mathf.LerpAngle(prevFerrisDeg, currFerrisDeg, alpha);
                    float theta = wheelDeg * Mathf.Deg2Rad + cabin * (Mathf.PI * 2f / Mathf.Max(1, fc.CabinCount)) - Mathf.PI * 0.5f;
                    Vector3 center = fc.Center.ToVector3();
                    float radius = fc.Radius.ToFloat();
                    float sideShift = fc.SeatSideOffset.ToFloat() * (2 * side - (perCabin - 1));
                    position = new Vector3(center.x + radius * Mathf.Cos(theta) + sideShift, center.y + radius * Mathf.Sin(theta) - fc.CabinDropY.ToFloat(), center.z);
                    coasterFacing = Quaternion.LookRotation(Vector3.back, Vector3.up);
                }
                else if (actor.Id == client.PlayerId && !OverviewPosition.HasValue && (actorPlayer == null || !actorPlayer.Ride.Riding))
                {
                    position += UpdateLocalLead(position - actor.LastShown + localLead, deltaTime);
                }
                if (actorPlayer != null && actorBody != null && actorBody.HeldBy != 0)
                    position.y += 0.36f;
                Vector3 moved = position - actor.LastShown;
                actor.LastShown = position;
                actor.Root.localPosition = position;
                if (actor.Shadow != null || actor.TeamRing != null)
                {
                    bool swimmingHide = actorPlayer != null && actorPlayer.State == PartyPlayerState.Swimming;
                    bool rideHide = drivingHere || (actorPlayer != null && actorPlayer.State == PartyPlayerState.Riding && actorPlayer.Ride.Kind != Rides.RideKind.Seat);
                    bool lieHide = sittingHere && sleepingHere;
                    float ground = sittingHere ? sitTargetFloorY : GroundHeightBelow(position);
                    float height = Mathf.Max(0f, position.y - ground);
                    bool show = !hideLocalModelForPov && !swimmingHide && !rideHide && !lieHide && ground > -50f && (actorBody == null || actorBody.HeldBy == 0);
                    float shrink = Mathf.Clamp01(1f - height / 6f);
                    if (actor.Shadow != null)
                    {
                        actor.Shadow.gameObject.SetActive(show);
                        float baseSize = actor.IsPlayer ? 1.25f : actor.Model.localScale.x * 1.15f;
                        actor.Shadow.localPosition = new Vector3(position.x, ground + 0.04f, position.z);
                        actor.Shadow.localScale = Vector3.one * baseSize * (0.55f + 0.45f * shrink);
                    }
                    if (actor.TeamRing != null)
                    {
                        bool showRing = show && !(actor.Id == client.PlayerId && PhotoCameraActive);
                        actor.TeamRing.gameObject.SetActive(showRing);
                        actor.TeamRing.localPosition = new Vector3(position.x, ground + 0.056f, position.z);
                        actor.TeamRing.localScale = Vector3.one;
                    }
                }

                if (actor.IsBall)
                {
                    Vector3 flat = new Vector3(moved.x, 0f, moved.z);
                    if (flat.sqrMagnitude > 1e-8f)
                        actor.Model.Rotate(Vector3.Cross(Vector3.up, flat.normalized), flat.magnitude / (actor.Model.localScale.x * 0.5f) * Mathf.Rad2Deg, Space.World);
                    continue;
                }
                if (!actor.IsPlayer)
                {
                    if (actor.Model != actor.Root)
                    {
                        bool held = actorBody != null && actorBody.HeldBy != 0;
                        Vector3 targetPos = held ? new Vector3(0f, 0.38f, 0f) : Vector3.zero;
                        Vector3 targetScale = held ? Vector3.one * 0.62f : Vector3.one;
                        actor.Model.localPosition = Vector3.Lerp(actor.Model.localPosition, targetPos, 1f - Mathf.Exp(-18f * deltaTime));
                        actor.Model.localScale = Vector3.Lerp(actor.Model.localScale, targetScale, 1f - Mathf.Exp(-18f * deltaTime));
                    }
                    continue;
                }

                PartyPlayer player = actorPlayer;
                FixBody body = actorBody;
                if (player == null || body == null) continue;

                var facing = new Vector3(player.FacingX.ToFloat(), 0f, player.FacingZ.ToFloat());
                bool sittingHome = sittingHere;
                bool localControl = !sittingHome && actor.Id == client.PlayerId && (player.State == PartyPlayerState.Normal || player.State == PartyPlayerState.Swimming) && body.HeldBy == 0 && LocalMoveHint.sqrMagnitude > 0.04f;
                if (coasterFacing.HasValue)
                {
                    actor.Facing = coasterFacing.Value;
                    actor.Root.localRotation = coasterFacing.Value;
                }
                else
                {
                    if (sittingHome) facing = Quaternion.Euler(0f, sitTargetYaw, 0f) * Vector3.forward;
                    else if (localControl) facing = new Vector3(LocalMoveHint.x, 0f, LocalMoveHint.y);   // 自己的角色：一按键就先转过去
                    if (facing.sqrMagnitude > 0.001f) actor.Facing = Quaternion.LookRotation(facing);
                    actor.Root.localRotation = sittingHome ? actor.Facing : Quaternion.Slerp(actor.Root.localRotation, actor.Facing, 1f - Mathf.Exp(-14f * deltaTime));
                }

                bool frozen = actor.Freeze > 0f;
                if (actor.Freeze > 0f) actor.Freeze = Mathf.Max(0f, actor.Freeze - deltaTime);

                float moveSpeed = new Vector2(body.MoveVelocity.X.ToFloat(), body.MoveVelocity.Z.ToFloat()).magnitude;
                bool isSwimming = player.State == PartyPlayerState.Swimming;
                bool isShallow = player.Water.State == WaterState.Shallow;
                string legacyClip = ChooseClip(player, body);
                if (localControl && legacyClip == "idle") legacyClip = LocalSprintHint ? "sprint" : "walk";

                string soundMode = legacyClip;
                float animSpeed = 1f;
                if (actor.Humanoid != null)
                {
                    bool pushingCrate = player.State == PartyPlayerState.Normal && body.Grounded && body.Carrying == 0 && moveSpeed > 0.25f && IsPushingCrate(body, facing);
                    string state = (actor.Id == client.PlayerId && PhotoCameraActive)
                        ? PhotoPoseClipName(PhotoPoseIndex)
                        : (drivingHere
                            ? "CarDriveIdle_loop"
                            : (sittingHome
                                ? (sleepingHere ? "PartyLieRest" : "BenchSitIdleLoop")
                                : (balloonRidingRemote
                                    ? "Cheer_loop"
                                    : ChooseHumanoidClip(player, body, localControl, moveSpeed, pushingCrate, actor.Clip == "Locomotion"))));
                    float shownSpeed = deltaTime > 0.0001f ? new Vector2(moved.x, moved.z).magnitude / deltaTime : moveSpeed;
                    float effectiveSpeed = Mathf.Min(moveSpeed, Mathf.Lerp(moveSpeed, shownSpeed, 0.35f));
                    float walkRef = sim.Config.WalkSpeedMmps / 1000f;
                    float runRef = sim.Config.RunSpeedMmps / 1000f;
                    float walkTop = walkRef * 1.05f;
                    float targetBlend = 0f;
                    if (state == "Locomotion")
                    {
                        if (effectiveSpeed > walkTop)
                            targetBlend = Mathf.Clamp01((effectiveSpeed - walkTop) / Mathf.Max(0.1f, runRef - walkTop));
                        if (localControl && LocalSprintHint && (effectiveSpeed > 0.25f || moveSpeed > 0.25f))
                            targetBlend = 1f;
                    }
                    actor.MoveBlend = Mathf.Lerp(actor.MoveBlend, targetBlend, 1f - Mathf.Exp(-14f * deltaTime));
                    if (actor.MoveBlend < 0.002f && targetBlend <= 0f) actor.MoveBlend = 0f;
                    else if (actor.MoveBlend > 0.998f && targetBlend >= 1f) actor.MoveBlend = 1f;
                    actor.Humanoid.SetFloat("MoveBlend", actor.MoveBlend);

                    if (state == "SwimLoop") animSpeed = moveSpeed > 0.25f ? Mathf.Lerp(1.05f, 1.48f, Mathf.Clamp01(moveSpeed / 2.0f)) : 0.72f;
                    else if (state == "Locomotion")
                    {
                        float walkSampleSpeed = (localControl && effectiveSpeed < 0.25f) ? walkRef * 0.85f : effectiveSpeed;
                        float walkScale = Mathf.Clamp(walkSampleSpeed / Mathf.Max(0.1f, walkRef), 0.72f, 1.12f);
                        float runScale = Mathf.Clamp(effectiveSpeed / Mathf.Max(0.1f, runRef), 0.90f, 1.22f) * 1.14f;
                        animSpeed = Mathf.Lerp(walkScale, runScale, actor.MoveBlend);
                    }
                    else if (state == "RunLoop") animSpeed = player.State == PartyPlayerState.Dash ? 1.55f : Mathf.Clamp(moveSpeed / 4.2f, 0.85f, 1.45f);
                    else if (state == "WalkLoop") animSpeed = Mathf.Clamp(moveSpeed / 2.2f, 0.75f, 1.35f);
                    actor.AnimSpeed = animSpeed;
                    actor.Humanoid.speed = frozen ? 0f : animSpeed;
                    if (state != actor.Clip)
                    {
                        actor.Clip = state;
                        float fade = state == "IdleLoop" ? 0.16f : 0.12f;
                        actor.Humanoid.CrossFadeInFixedTime(state, fade, 0);
                    }
                    if (actor.Humanoid.layerCount > 1)
                    {
                        bool blockUpperHold = drivingHere || player.Ride.Riding || player.State == PartyPlayerState.Swimming || sittingHome;
                        string wantedUpper = body.Carrying != 0 ? "CarryOverhead" : (!blockUpperHold && sim.TryGetHeldItem(player.Id, out _) ? "ItemHold_loop" : null);
                        if (wantedUpper != null)
                        {
                            actor.UpperWeight = Mathf.MoveTowards(actor.UpperWeight, 1f, deltaTime * 8f);
                            actor.Humanoid.SetLayerWeight(1, actor.UpperWeight);
                            if (wantedUpper != actor.UpperClip)
                            {
                                actor.UpperClip = wantedUpper;
                                actor.Humanoid.CrossFadeInFixedTime(wantedUpper, 0.1f, 1);
                            }
                        }
                        else if (actor.UpperWeight > 0f || actor.UpperClip != null)
                        {
                            actor.UpperWeight = Mathf.MoveTowards(actor.UpperWeight, 0f, deltaTime * 8f);
                            actor.Humanoid.SetLayerWeight(1, actor.UpperWeight);
                            if (actor.UpperWeight <= 0.001f)
                            {
                                actor.UpperWeight = 0f;
                                actor.Humanoid.SetLayerWeight(1, 0f);
                                actor.UpperClip = null;
                                actor.Humanoid.Play("Empty", 1, 0f);
                            }
                        }
                    }
                    if (actor.HeadLook == null)
                    {
                        actor.HeadLook = actor.Humanoid.gameObject.GetComponent<PartyHeadLookAt>()
                            ?? actor.Humanoid.gameObject.AddComponent<PartyHeadLookAt>();
                        actor.HeadLook.Init(actor.Humanoid, actor.Root);
                    }
                    UpdateActorHeadLookAndGreeting(actor, player, position, hasLocalActor, localPosForGreet, deltaTime);
                    if (actor.FaceRenderer != null)
                    {
                        string expression = (drivingHere || sittingHome || balloonRidingRemote || (actor.Id == client.PlayerId && PhotoCameraActive)) ? "happy" : AvatarFaceFor(player, body);
                        if (expression != actor.FaceExpression)
                        {
                            Material faceMaterial = assets.GetMaterial("avatar_face_" + actor.LookIndex + "_" + expression);
                            if (faceMaterial != null)
                            {
                                actor.FaceRenderer.sharedMaterial = faceMaterial;
                                if (actor.CustomSkinColor.HasValue) actor.FaceRenderer.material.color = actor.CustomSkinColor.Value;
                                actor.FaceExpression = expression;
                            }
                        }
                    }
                    soundMode = state == "Locomotion"
                        ? (actor.MoveBlend > 0.55f ? "sprint" : "walk")
                        : (state == "RunLoop" ? "sprint" : (state == "WalkLoop" ? "walk" : ""));
                }
                else
                {
                    if (player.State == PartyPlayerState.Swimming) animSpeed = 0.85f;
                    else if (legacyClip == "walk") animSpeed = Mathf.Clamp(moveSpeed / PartyAnimNaturalSpeed.Walk, 0.6f, 1.4f);
                    else if (legacyClip == "sprint") animSpeed = Mathf.Clamp(moveSpeed / PartyAnimNaturalSpeed.Sprint, 0.6f, 1.4f);
                    actor.AnimSpeed = animSpeed;
                    if (actor.Animation != null)
                    {
                        foreach (AnimationState state in actor.Animation) state.speed = frozen ? 0f : animSpeed;
                        if (legacyClip != actor.Clip && actor.Animation.GetClip(legacyClip) != null)
                        {
                            actor.Clip = legacyClip;
                            actor.Animation.CrossFade(legacyClip, 0.12f);
                        }
                    }
                }

                if (actor.DashTrail != null)
                    actor.DashTrail.emitting = !drivingHere && player.State == PartyPlayerState.Dash;
                if (actor.Humanoid != null)
                {
                    actor.Squash = Mathf.MoveTowards(actor.Squash, 0f, deltaTime * 2.2f);
                    float s = Mathf.Clamp(actor.Squash, -0.14f, 0.16f);
                    actor.DashTilt = Mathf.Lerp(actor.DashTilt, player.State == PartyPlayerState.Dash ? 26f : 0f, 1f - Mathf.Exp(-20f * deltaTime));
                    if (body.Grounded || isSwimming || (player.State != PartyPlayerState.Normal && player.State != PartyPlayerState.Dash)) actor.FlipTimer = 0f;
                    float flipPitch = 0f;
                    float flipTuck = 1f;
                    if (actor.FlipTimer > 0f && actor.FlipDuration > 0.01f)
                    {
                        actor.FlipTimer = Mathf.Max(0f, actor.FlipTimer - deltaTime);
                        float t = 1f - actor.FlipTimer / actor.FlipDuration;
                        float inv = 1f - t;
                        float eased = 1f - inv * inv * inv;
                        flipPitch = 360f * eased;
                        flipTuck = 1f - Mathf.Sin(t * Mathf.PI) * 0.08f;
                    }
                    actor.Model.localScale = new Vector3((1f + s * 0.45f) * flipTuck, (1f - s * 0.5f) * flipTuck, (1f + s * 0.45f) * flipTuck);
                    // SwimLoop 动画片段本身已带约 +83° 俯卧倾角，需用负 X 旋转抬起头肩、下压双腿让腰腿自然没入水下
                    float targetSwimPitch = isSwimming ? (moveSpeed > 0.25f ? -20f : -42f) : 0f;
                    actor.SwimTilt = Mathf.Lerp(actor.SwimTilt, targetSwimPitch, 1f - Mathf.Exp(-9f * deltaTime));
                    float swimRoll = isSwimming && moveSpeed > 0.25f ? Mathf.Sin(Time.time * 7.5f + actor.Id) * 6f : 0f;
                    bool sliding = player.State == PartyPlayerState.Riding && (player.Ride.Kind == Rides.RideKind.Slide || player.Ride.Kind == Rides.RideKind.WaterSlide);
                    bool swinging = player.State == PartyPlayerState.Riding && player.Ride.Kind == Rides.RideKind.Swing;
                    bool coastering = player.State == PartyPlayerState.Riding && player.Ride.Kind == Rides.RideKind.Coaster;
                    bool ferrisRiding = player.State == PartyPlayerState.Riding && player.Ride.Kind == Rides.RideKind.FerrisWheel;
                    bool benchSitting = (player.State == PartyPlayerState.Riding && player.Ride.Kind == Rides.RideKind.Seat) || (sittingHome && !sleepingHere);
                    bool lyingDown = sittingHome && sleepingHere;

                    float pitchX = actor.DashTilt + actor.SwimTilt + (drivingHere || sliding || swinging || coastering || ferrisRiding || benchSitting || lyingDown ? 0f : flipPitch);
                    if (sliding)
                    {
                        ParkPolyline path = player.Ride.Kind == Rides.RideKind.WaterSlide
                            ? (waterSlidePolyline ??= new ParkPolyline(PartyParkLevel.WaterSlidePath, false))
                            : (slidePolyline ??= new ParkPolyline(PartyParkLevel.SlidePath, false));
                        path.Sample(player.Slide.S.ToFloat(), out _, out _, out _, out float tx, out float ty, out float tz);
                        float horiz = Mathf.Sqrt(tx * tx + tz * tz);
                        float slopeDeg = horiz > 1e-4f ? Mathf.Atan2(-ty, horiz) * Mathf.Rad2Deg : 0f;
                        pitchX = Mathf.Clamp(slopeDeg * 0.40f, 0f, 16f);
                    }
                    else if (swinging && player.Ride.RideId >= 0 && player.Ride.RideId < parkSwings.Count)
                    {
                        float angleRad = Mathf.Lerp(parkSwings[player.Ride.RideId].PrevAngle, parkSwings[player.Ride.RideId].CurrAngle, alpha);
                        pitchX = -angleRad * Mathf.Rad2Deg;
                    }

                    Quaternion modelRot = Quaternion.Euler(pitchX, 0f, swimRoll);
                    Vector3 modelLocalOffset = Vector3.zero;
                    if (isSwimming)
                    {
                        Vector3 swimPivot = Vector3.up * 0.56f;
                        float bobY = -0.02f + Mathf.Sin(Time.time * 3.2f + actor.Id * 1.3f) * 0.035f;
                        modelLocalOffset = (swimPivot - modelRot * swimPivot) + Vector3.up * bobY;
                    }
                    else if (sliding)
                    {
                        modelLocalOffset = new Vector3(0f, 0.08f, -0.04f);
                    }
                    else if (lyingDown)
                    {
                        modelLocalOffset = new Vector3(0f, 0.02f, 0f);
                    }
                    else if (swinging)
                    {
                        modelLocalOffset = modelRot * new Vector3(0f, -0.37f, 0.25f);
                    }
                    else if (coastering)
                    {
                        modelLocalOffset = new Vector3(0f, -0.36f, 0.20f);
                    }
                    else if (ferrisRiding)
                    {
                        modelLocalOffset = new Vector3(0f, -0.36f, 0.14f);
                    }
                    else if (benchSitting)
                    {
                        modelLocalOffset = new Vector3(0f, -0.39f, 0.24f);
                    }
                    else if (drivingHere)
                    {
                        modelLocalOffset = new Vector3(0.20f, -0.44f, 0.08f);
                    }
                    else if (flipPitch > 0f)
                    {
                        Vector3 flipPivot = Vector3.up * 0.56f;
                        modelLocalOffset = flipPivot - modelRot * flipPivot;
                    }
                    actor.Model.localRotation = modelRot;
                    actor.Model.localPosition = modelLocalOffset;
                    actor.Spin = 0f;
                }
                else
                {
                    if (body.Grounded || isSwimming || player.State != PartyPlayerState.Normal) actor.FlipTimer = 0f;
                    float flipPitch = 0f;
                    if (actor.FlipTimer > 0f && actor.FlipDuration > 0.01f)
                    {
                        actor.FlipTimer = Mathf.Max(0f, actor.FlipTimer - deltaTime);
                        float t = 1f - actor.FlipTimer / actor.FlipDuration;
                        float eased = 1f - (1f - t) * (1f - t);
                        flipPitch = 360f * eased;
                    }
                    bool tumbling = player.State == PartyPlayerState.Dash || (player.State == PartyPlayerState.Stunned && !body.Grounded);
                    if (tumbling) actor.Spin += (player.State == PartyPlayerState.Dash ? 1200f : 540f) * deltaTime;
                    else actor.Spin = Mathf.MoveTowardsAngle(actor.Spin, 0f, 900f * deltaTime);
                    float wobble = body.HeldBy != 0 ? Mathf.Sin(Time.time * 18f + actor.Id) * 14f : 0f;
                    float targetSwimPitch = isSwimming ? (moveSpeed > 0.25f ? 26f : 8f) : 0f;
                    actor.SwimTilt = Mathf.Lerp(actor.SwimTilt, targetSwimPitch, 1f - Mathf.Exp(-9f * deltaTime));
                    Quaternion spin = Quaternion.Euler(actor.Spin + actor.SwimTilt + flipPitch, 0f, wobble);
                    Vector3 pivot = Vector3.up * 0.45f;
                    actor.Model.localRotation = spin;
                    actor.Model.localPosition = pivot - spin * pivot + Vector3.up * (isSwimming ? 0.12f + Mathf.Sin(Time.time * 3.2f + actor.Id * 1.3f) * 0.04f : 0f);

                    actor.Squash = Mathf.MoveTowards(actor.Squash, 0f, deltaTime * 1.6f);
                    float squash = actor.Squash;
                    actor.Model.localScale = new Vector3(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f);
                }

                if (isSwimming || (isShallow && moveSpeed > 0.25f))
                {
                    actor.WaterRippleTimer -= deltaTime;
                    if (actor.WaterRippleTimer <= 0f)
                    {
                        Vector3 waterPos = new Vector3(position.x, 0.03f, position.z);
                        if (isSwimming && moveSpeed > 0.25f)
                        {
                            actor.WaterRippleTimer = 0.18f;
                            fx.SwimWake(waterPos, facing.sqrMagnitude > 0.001f ? -facing.normalized : Vector3.back);
                        }
                        else if (isSwimming)
                        {
                            actor.WaterRippleTimer = 0.55f;
                            fx.WaterRipple(waterPos, 1);
                        }
                        else
                        {
                            actor.WaterRippleTimer = 0.24f;
                            fx.WaterRipple(waterPos, 1);
                            fx.Emit("splash", waterPos + Vector3.up * 0.06f, 2);
                        }
                    }
                }
                else
                {
                    actor.WaterRippleTimer = 0f;
                }

                if ((soundMode == "walk" || soundMode == "sprint") && player.State != PartyPlayerState.Swimming)
                {
                    actor.StepTimer -= deltaTime;
                    if (actor.StepTimer <= 0f)
                    {
                        actor.StepTimer = (soundMode == "sprint" ? 0.22f : 0.33f) / Mathf.Max(0.3f, actor.AnimSpeed);
                        int surface = FootstepSurface(position);
                        Play("step", position, 0.25f, surface);
                        fx.StepSurface(position, surface, soundMode == "sprint");
                    }
                }
            }
        }

        void UpdateActorHeadLookAndGreeting(Actor actor, PartyPlayer player, Vector3 position, bool hasLocalActor, Vector3 localPos, float deltaTime)
        {
            if (actor.HeadLook == null) return;
            if (actor.Id == client.PlayerId)
            {
                if (PhotoCameraActive && Camera != null)
                {
                    actor.HeadLook.SetTarget(Camera.transform.position, PhotoPoseIndex != 4);
                }
                else if (player.State == PartyPlayerState.Normal && CurrentInteract.Valid && (CurrentInteract.WorldPos - position).sqrMagnitude <= 20.25f)
                {
                    actor.HeadLook.SetTarget(CurrentInteract.WorldPos, true);
                }
                else
                {
                    actor.HeadLook.SetTarget(Vector3.zero, false);
                }
                return;
            }

            actor.GreetCooldown = Mathf.Max(0f, actor.GreetCooldown - deltaTime);
            bool nearLocal = hasLocalActor && !PhotoCameraActive && !WardrobeCameraActive && !PetCameraActive && player.State == PartyPlayerState.Normal;
            float distSqr = nearLocal ? (localPos - position).sqrMagnitude : 999f;
            actor.HeadLook.SetTarget(localPos + Vector3.up * 1.12f, nearLocal && distSqr <= 17.64f);
            if (nearLocal && sim.Phase != PartyGamePhase.Playing && distSqr <= 12.96f && actor.GreetCooldown <= 0f)
            {
                actor.GreetCooldown = 28f + (Mathf.Abs(actor.Id) % 7) * 2.5f;
                string[] greetings = { "嗨！一起玩呀~", "这里的风景真好看！", "去弹彩虹钢琴吧♪", "今天天气真不错~", "你的打扮好可爱！" };
                PartyHud.Current?.ShowNpcGreeting(actor.Id, greetings[Mathf.Abs(actor.Id + sim.Frame / 90) % greetings.Length]);
            }
        }
    }

    /// <summary>
    /// 走/跑动画片段的“自然速度”（米/秒）：片段 1.0 倍播放时步频对应的位移速度。
    /// 标定方法：旧数值（走 4.2、跑 6.4）下 1.0 倍播放步频和位移匹配、无滑步（第二批截图对照已验证），
    /// 故以它们为自然速度；新数值下动画倍速 = 实际速度 ÷ 自然速度，walk≈0.62、sprint≈0.66，脚步自然变慢。
    /// </summary>
    public static class PartyAnimNaturalSpeed
    {
        public const float Walk = 1.8f;
        public const float Sprint = 4.8f;
    }
}
