using System.Collections.Generic;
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
        /// <summary>给角色戴上主色的帽子和围巾环，远看也能分清谁是谁。帽子有 4 种样式。</summary>
        void Dress(Transform model, int playerId)
        {
            Material main = ColorMaterial(ColorFor(playerId));
            GameObject scarf = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(scarf.GetComponent<Collider>());
            scarf.name = "scarf";
            scarf.transform.SetParent(model, false);
            scarf.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            scarf.transform.localScale = new Vector3(0.6f, 0.03f, 0.6f);
            scarf.GetComponent<Renderer>().sharedMaterial = main;

            int style = client.LookOf(playerId) % 4;
            PrimitiveType shape = style == 1 ? PrimitiveType.Sphere : PrimitiveType.Cylinder;
            GameObject hat = GameObject.CreatePrimitive(shape);
            Object.Destroy(hat.GetComponent<Collider>());
            hat.name = "hat";
            hat.transform.SetParent(model, false);
            hat.GetComponent<Renderer>().sharedMaterial = main;
            switch (style)
            {
                case 0:     // 礼帽
                    hat.transform.localPosition = new Vector3(0f, 0.93f, -0.04f);
                    hat.transform.localScale = new Vector3(0.26f, 0.09f, 0.26f);
                    GameObject brim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.Destroy(brim.GetComponent<Collider>());
                    brim.transform.SetParent(model, false);
                    brim.transform.localPosition = new Vector3(0f, 0.85f, -0.04f);
                    brim.transform.localScale = new Vector3(0.4f, 0.015f, 0.4f);
                    brim.GetComponent<Renderer>().sharedMaterial = main;
                    break;
                case 1:     // 圆球帽
                    hat.transform.localPosition = new Vector3(0f, 0.9f, -0.04f);
                    hat.transform.localScale = new Vector3(0.26f, 0.2f, 0.26f);
                    break;
                case 2:     // 高筒帽
                    hat.transform.localPosition = new Vector3(0f, 0.97f, -0.04f);
                    hat.transform.localScale = new Vector3(0.17f, 0.14f, 0.17f);
                    break;
                default:    // 扁帽
                    hat.transform.localPosition = new Vector3(0f, 0.86f, -0.04f);
                    hat.transform.localScale = new Vector3(0.36f, 0.03f, 0.36f);
                    break;
            }
        }

        Transform CreateShadow(float size)
        {
            GameObject shadow = MeshObject("blob-shadow", PartyMeshes.Quad(), Vector3.zero, "blob_shadow", false);
            shadow.transform.localScale = Vector3.one * size;
            return shadow.transform;
        }

        /// <summary>某个位置正下方最近的地面高度（只看静态地形和平台），没有地面返回一个很低的值。只用于画阴影。</summary>
        float GroundHeightBelow(Vector3 position)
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
                actor.Appearance = client.ColorOf(body.Id) * 16 + client.LookOf(body.Id);
                GameObject prefab = assets.characters[client.LookOf(body.Id) % assets.characters.Length];
                actor.Model = Object.Instantiate(prefab, actor.Root, false).transform;
                actor.Model.localPosition = Vector3.zero;
                actor.Animation = actor.Model.GetComponent<Animation>();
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
                actor.Shadow = CreateShadow(1.25f);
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
                actor.Model = actor.Root;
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
                if (actors.TryGetValue(body.Id, out Actor stale) && stale.IsPlayer && stale.Appearance != client.ColorOf(body.Id) * 16 + client.LookOf(body.Id))
                {
                    // 名单晚到了：外观和一开始猜的不一样，重建这个角色
                    if (stale.Shadow != null) Object.Destroy(stale.Shadow.gameObject);
                    Object.Destroy(stale.Root.gameObject);
                    actors.Remove(body.Id);
                }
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
                if (actors[scratch[i]].Shadow != null) Object.Destroy(actors[scratch[i]].Shadow.gameObject);
                Object.Destroy(actors[scratch[i]].Root.gameObject);
                actors.Remove(scratch[i]);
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

        /// <summary>每个渲染帧：角色的插值、动画、挤压形变、脚步声。</summary>
        void RenderActors(float alpha, float deltaTime)
        {
            foreach (Actor actor in actors.Values)
            {
                Vector3 position = actor.Position.Sample(alpha);
                if (actor.Id == client.PlayerId && !OverviewPosition.HasValue) position += UpdateLocalLead(position - actor.LastShown + localLead, deltaTime);
                Vector3 moved = position - actor.LastShown;
                actor.LastShown = position;
                actor.Root.localPosition = position;
                if (actor.Shadow != null)
                {
                    FixBody shadowBody = sim.Physics.GetBody(actor.Id);
                    float ground = GroundHeightBelow(position);
                    float height = Mathf.Max(0f, position.y - ground);
                    bool show = ground > -50f && (shadowBody == null || shadowBody.HeldBy == 0);
                    actor.Shadow.gameObject.SetActive(show);
                    float shrink = Mathf.Clamp01(1f - height / 6f);
                    float baseSize = actor.IsPlayer ? 1.25f : actor.Model.localScale.x * 1.15f;
                    actor.Shadow.localPosition = new Vector3(position.x, ground + 0.04f, position.z);
                    actor.Shadow.localScale = Vector3.one * baseSize * (0.55f + 0.45f * shrink);
                }

                if (actor.IsBall)
                {
                    Vector3 flat = new Vector3(moved.x, 0f, moved.z);
                    if (flat.sqrMagnitude > 1e-8f)
                        actor.Model.Rotate(Vector3.Cross(Vector3.up, flat.normalized), flat.magnitude / (actor.Model.localScale.x * 0.5f) * Mathf.Rad2Deg, Space.World);
                    continue;
                }
                if (!actor.IsPlayer) continue;

                PartyPlayer player = sim.GetPlayer(actor.Id);
                FixBody body = sim.Physics.GetBody(actor.Id);
                if (player == null || body == null) continue;

                var facing = new Vector3(player.FacingX.ToFloat(), 0f, player.FacingZ.ToFloat());
                bool localControl = actor.Id == client.PlayerId && player.State == PartyPlayerState.Normal && body.HeldBy == 0 && LocalMoveHint.sqrMagnitude > 0.04f;
                if (localControl) facing = new Vector3(LocalMoveHint.x, 0f, LocalMoveHint.y);   // 自己的角色：一按键就先转过去
                if (facing.sqrMagnitude > 0.001f) actor.Facing = Quaternion.LookRotation(facing);
                actor.Root.localRotation = Quaternion.Slerp(actor.Root.localRotation, actor.Facing, 1f - Mathf.Exp(-14f * deltaTime));

                string clip = ChooseClip(player, body);
                if (localControl && clip == "idle") clip = LocalSprintHint ? "sprint" : "walk";   // 一按键就先迈步
                float animSpeed = 1f;
                float moveSpeed = new Vector2(body.MoveVelocity.X.ToFloat(), body.MoveVelocity.Z.ToFloat()).magnitude;
                // 走跑动画倍速 = 实际水平速度 ÷ 动画自然速度，夹在 0.6~1.4；自然速度标定见 PartyAnimNaturalSpeed
                if (player.State == PartyPlayerState.Swimming) animSpeed = 0.85f;
                else if (clip == "walk") animSpeed = Mathf.Clamp(moveSpeed / PartyAnimNaturalSpeed.Walk, 0.6f, 1.4f);
                else if (clip == "sprint") animSpeed = Mathf.Clamp(moveSpeed / PartyAnimNaturalSpeed.Sprint, 0.6f, 1.4f);
                actor.AnimSpeed = animSpeed;
                if (actor.Animation != null)
                {
                    bool frozen = actor.Freeze > 0f;
                    actor.Freeze -= deltaTime;
                    foreach (AnimationState state in actor.Animation) state.speed = frozen ? 0f : animSpeed;
                }
                if (clip != actor.Clip && actor.Animation != null && actor.Animation.GetClip(clip) != null)
                {
                    actor.Clip = clip;
                    actor.Animation.CrossFade(clip, 0.12f);
                }

                bool tumbling = player.State == PartyPlayerState.Dash || (player.State == PartyPlayerState.Stunned && !body.Grounded);
                if (tumbling) actor.Spin += (player.State == PartyPlayerState.Dash ? 1200f : 540f) * deltaTime;
                else actor.Spin = Mathf.MoveTowardsAngle(actor.Spin, 0f, 900f * deltaTime);
                float wobble = body.HeldBy != 0 ? Mathf.Sin(Time.time * 18f + actor.Id) * 14f : 0f;
                Quaternion spin = Quaternion.Euler(actor.Spin, 0f, wobble);
                Vector3 pivot = Vector3.up * 0.45f;
                actor.Model.localRotation = spin;
                actor.Model.localPosition = pivot - spin * pivot;

                actor.Squash = Mathf.MoveTowards(actor.Squash, 0f, deltaTime * 1.6f);
                float squash = actor.Squash;
                actor.Model.localScale = new Vector3(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f);

                if ((clip == "walk" || clip == "sprint") && player.State != PartyPlayerState.Swimming)
                {
                    actor.StepTimer -= deltaTime;
                    if (actor.StepTimer <= 0f)
                    {
                        actor.StepTimer = (clip == "sprint" ? 0.22f : 0.33f) / Mathf.Max(0.3f, actor.AnimSpeed);
                        Play("step", position, 0.25f, actor.Id + Time.frameCount);
                        if (clip == "sprint") fx.Dust(position, 1);
                    }
                }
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
        public const float Walk = 4.2f;
        public const float Sprint = 6.4f;
    }
}
