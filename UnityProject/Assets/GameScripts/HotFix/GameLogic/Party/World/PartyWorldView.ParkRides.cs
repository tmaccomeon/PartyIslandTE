using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 游乐园动态表现：秋千摆动、过山车车厢、蹦床下凹、开合门、浮标、喷泉、
    /// 玩家手持道具与室内镜头/遮挡淡出。
    /// </summary>
    public sealed partial class PartyWorldView
    {
        float fountainTimer;
        float glassStepTimer;
        float thrillTrailTimer;

        void CapturePark(bool snap)
        {
            if (parkSwings.Count == 0 && parkCoasterCars.Count == 0 && ferrisRotor == null) return;

            for (int i = 0; i < parkSwings.Count && i < sim.Swings.Count; i++)
            {
                SwingVisual sv = parkSwings[i];
                float angle = sim.Swings[i].Angle.ToFloat();
                if (snap) sv.PrevAngle = angle;
                else sv.PrevAngle = sv.CurrAngle;
                sv.CurrAngle = angle;
            }

            float headS = sim.Coaster.HeadS.ToFloat();
            if (snap) prevCoasterS = headS;
            else prevCoasterS = currCoasterS;
            currCoasterS = headS;

            float ferrisDeg = sim.FerrisWheel.AngleRad(sim.Park.FerrisWheel).ToFloat() * Mathf.Rad2Deg;
            if (snap) prevFerrisDeg = ferrisDeg;
            else prevFerrisDeg = currFerrisDeg;
            currFerrisDeg = ferrisDeg;
        }

        void RenderPark(float alpha, float deltaTime)
        {
            if (parkRoot == null) return;

            // 秋千摆动（Angle > 0 朝 +Z，绕 X 轴负角把 (0,-L,0) 摆向 +Z）
            for (int i = 0; i < parkSwings.Count; i++)
            {
                SwingVisual sv = parkSwings[i];
                float angleRad = Mathf.Lerp(sv.PrevAngle, sv.CurrAngle, alpha);
                float yaw = i < PartyParkLevel.Swings.Length ? PartyParkLevel.Swings[i].YawDeg : 0f;
                sv.Pivot.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-angleRad * Mathf.Rad2Deg, 0f, 0f);
            }

            // 过山车 4 节车厢沿轨道移动、俯仰、弯道倾斜侧倾与俯冲风驰电掣粒子
            if (parkCoasterTrack != null && parkCoasterCars.Count > 0)
            {
                float headS = parkCoasterTrack.LerpS(prevCoasterS, currCoasterS, alpha);
                float spacing = PartyParkLevel.CoasterCarSpacing.ToFloat();
                float coasterSpeed = sim.Coaster.Phase == CoasterPhase.Running ? sim.Coaster.Speed.ToFloat() : 0f;
                float speedFactor = Mathf.Clamp01((coasterSpeed - 3.2f) / 6.5f);
                for (int c = 0; c < parkCoasterCars.Count; c++)
                {
                    float s = headS - c * spacing;
                    parkCoasterTrack.SampleChord(s, 0.45f, out float px, out float py, out float pz, out float tx, out float ty, out float tz);
                    parkCoasterTrack.Sample(s - 1.1f, out _, out _, out _, out float ptx, out _, out float ptz);
                    parkCoasterTrack.Sample(s + 1.1f, out _, out _, out _, out float ntx, out _, out float ntz);
                    float turnCross = ptx * ntz - ptz * ntx;
                    float bankRollDeg = Mathf.Clamp(turnCross * 56f * speedFactor, -26f, 26f);
                    Transform car = parkCoasterCars[c];
                    car.localPosition = new Vector3(px, py + 0.04f, pz);
                    var dir = new Vector3(tx, ty, tz);
                    if (dir.sqrMagnitude > 1e-6f)
                        car.localRotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, bankRollDeg);
                }
            }

            thrillTrailTimer -= deltaTime;
            if (thrillTrailTimer <= 0f)
            {
                thrillTrailTimer = 0.09f;
                if (sim.Coaster.Phase == CoasterPhase.Running && sim.Coaster.Speed.ToFloat() > 5.8f && parkCoasterCars.Count > 0)
                {
                    Transform head = parkCoasterCars[0];
                    fx.Emit("spark", head.position - head.forward * 0.65f + Vector3.up * 0.25f, 3);
                }
                for (int i = 0; i < sim.Players.Count; i++)
                {
                    PartyPlayer rider = sim.Players[i];
                    if (rider.State != PartyPlayerState.Riding) continue;
                    if (rider.Ride.Kind != RideKind.Slide && rider.Ride.Kind != RideKind.WaterSlide) continue;
                    if (!actors.TryGetValue(rider.Id, out Actor ra) || ra.Root == null) continue;
                    if (rider.Ride.Kind == RideKind.WaterSlide) fx.Emit("splash", ra.Root.position + Vector3.up * 0.2f, 3);
                    else fx.Emit("dust", ra.Root.position + Vector3.up * 0.12f, 2);
                }
            }

            // 海滨摩天轮旋转与座舱重垂调平
            if (ferrisRotor != null)
                PoseFerrisWheel(Mathf.LerpAngle(prevFerrisDeg, currFerrisDeg, alpha));

            // 蹦床弹面下凹回弹
            for (int i = 0; i < parkTrampolines.Count; i++)
            {
                TrampolineVisual tv = parkTrampolines[i];
                if (tv.BounceTimer > 0f)
                {
                    tv.BounceTimer = Mathf.Max(0f, tv.BounceTimer - deltaTime);
                    float t = 1f - tv.BounceTimer / 0.45f;
                    float dent = Mathf.Sin(t * Mathf.PI * 2.5f) * Mathf.Exp(-t * 3.5f) * tv.BounceStrength;
                    tv.Bed.SetDent(dent);
                }
                else tv.Bed.SetDent(0f);
            }

            // 室内门：附近有玩家时自动打开
            for (int i = 0; i < parkDoors.Count; i++)
            {
                DoorVisual dv = parkDoors[i];
                bool near = false;
                foreach (Actor actor in actors.Values)
                {
                    if (!actor.IsPlayer) continue;
                    Vector3 d = actor.LastShown - dv.Center;
                    if (d.x * d.x + d.z * d.z < 6.25f && Mathf.Abs(d.y) < 2.2f) { near = true; break; }
                }
                if (near != dv.Open)
                {
                    dv.Open = near;
                    Play(near ? "park_door_open" : "park_door_close", dv.Center, 0.7f, i);
                }
                dv.Angle = Mathf.MoveTowards(dv.Angle, near ? 86f : 0f, deltaTime * 280f);
                dv.Hinge.localRotation = Quaternion.Euler(0f, dv.Angle, 0f);
            }

            // 浮标晃动（泳池、海滨泻湖、瀑布均由各自着色器在 GPU 内部流动与焦散）
            for (int i = 0; i < parkBuoys.Count; i++)
            {
                Vector3 o = parkBuoyOrigins[i];
                float bob = Mathf.Sin(Time.time * 2.1f + i * 1.4f) * 0.07f;
                parkBuoys[i].localPosition = new Vector3(o.x, o.y + bob, o.z);
                parkBuoys[i].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f + i) * 6f, i * 45f, Mathf.Cos(Time.time * 1.4f + i) * 6f);
            }

            // 喷泉水柱和三处瀑布水雾/浪花粒子
            fountainTimer += deltaTime;
            if (fountainTimer >= 0.06f)
            {
                fountainTimer = 0f;
                for (int i = 0; i < parkFountains.Count; i++)
                {
                    fx.FountainJet(parkFountains[i], 6);
                    fx.WaterRipple(new Vector3(parkFountains[i].x, Mathf.Max(0.03f, parkFountains[i].y - 0.04f), parkFountains[i].z), 1);
                }
                for (int i = 0; i < mallFountains.Count; i++)
                {
                    fx.GentleFountainJet(mallFountains[i], 3);
                    fx.WaterRipple(new Vector3(mallFountains[i].x, mallFountains[i].y - 0.04f, mallFountains[i].z), 1);
                }
                for (int i = 0; i < parkWaterfalls.Count; i++) fx.WaterfallPlunge(parkWaterfalls[i].Position, parkWaterfalls[i].Tangent, parkWaterfalls[i].HalfWidth);
            }
        }

        void UpdateParkAudioAndActorHeld(float deltaTime)
        {
            if (parkRoot == null) return;

            // 玩家手持饮料/商品模型挂在手上
            foreach (Actor actor in actors.Values)
            {
                if (!actor.IsPlayer) continue;
                bool hasItem = sim.TryGetHeldItem(actor.Id, out CarryItem item);
                int code = hasItem ? ((int)item.Kind * 100 + item.Variant) : -1;
                actorHeldCodes.TryGetValue(actor.Id, out int prevCode);
                if (!hasItem)
                {
                    if (actorHeldItems.TryGetValue(actor.Id, out GameObject old) && old != null) Object.Destroy(old);
                    actorHeldItems.Remove(actor.Id);
                    actorHeldCodes[actor.Id] = -1;
                }
                else if (code != prevCode || !actorHeldItems.ContainsKey(actor.Id))
                {
                    if (actorHeldItems.TryGetValue(actor.Id, out GameObject old) && old != null) Object.Destroy(old);
                    string modelName = item.Kind == CarryKind.Drink
                        ? ParkAssetList.DrinkPrefix + (item.Variant % ParkAssetList.DrinkVariants)
                        : ParkAssetList.GoodsPrefix + (item.Variant % ParkAssetList.GoodsVariants);
                    Transform held = SpawnParkModel(modelName, new Vector3(0.26f, 0.56f, 0.32f), 0f, null,
                        FindModelMeta(modelName)?.Scale ?? 1.1f, actor.Model);
                    actorHeldItems[actor.Id] = held.gameObject;
                    actorHeldCodes[actor.Id] = code;
                }
                if (hasItem && actorHeldItems.TryGetValue(actor.Id, out GameObject heldObj) && heldObj != null)
                {
                    PartyPlayer p = sim.GetPlayer(actor.Id);
                    bool hideHeld = p != null && (p.Ride.Riding || p.State == PartyPlayerState.Swimming || IsActorSittingOrLying(actor.Id));
                    if (heldObj.activeSelf == hideHeld) heldObj.SetActive(!hideHeld);
                    if (!hideHeld)
                    {
                        bool drinking = p != null && item.Kind == CarryKind.Drink && p.State == PartyPlayerState.Emote;
                        heldObj.transform.localPosition = drinking ? new Vector3(0.08f, 0.72f, 0.36f) : new Vector3(0.26f, 0.56f, 0.32f);
                        heldObj.transform.localRotation = drinking ? Quaternion.Euler(-38f, 0f, 0f) : Quaternion.identity;
                    }
                }
            }

            // 游乐园设施环境循环音 + 区域音乐
            float fountain = 0f, waterslide = 0f, coasterRoll = 0f, coasterChain = 0f, swingCreak = 0f, swim = 0f;
            if (TryGetActorPosition(client.PlayerId, out Vector3 me))
            {
                for (int i = 0; i < parkFountains.Count; i++)
                    fountain = Mathf.Max(fountain, 1f - Vector3.Distance(me, parkFountains[i]) / 16f);
                for (int i = 0; i < parkWaterfalls.Count; i++)
                    fountain = Mathf.Max(fountain, 0.85f * (1f - Vector3.Distance(me, parkWaterfalls[i].Position) / 18f));
                waterslide = Mathf.Max(0f, 1f - Vector3.Distance(me, new Vector3(62f, 1.5f, -11f)) / 18f);
                if (sim.Coaster.Phase == CoasterPhase.Running && parkCoasterCars.Count > 0)
                {
                    float d = Vector3.Distance(me, parkCoasterCars[0].localPosition);
                    float prox = Mathf.Clamp01(1f - d / 24f);
                    if (sim.Coaster.Speed.ToFloat() < 2.1f) coasterChain = prox;
                    else coasterRoll = prox;
                }
                for (int i = 0; i < sim.Swings.Count; i++)
                {
                    if (Mathf.Abs(sim.Swings[i].AngVel.ToFloat()) > 0.25f)
                    {
                        float d = Vector3.Distance(me, PartyParkLevel.Swings[i].Pivot.ToVector3());
                        swingCreak = Mathf.Max(swingCreak, Mathf.Clamp01(1f - d / 14f));
                    }
                }
                PartyPlayer localPlayer = sim.GetPlayer(client.PlayerId);
                if (localPlayer != null && localPlayer.State == PartyPlayerState.Swimming)
                {
                    FixBody body = sim.Physics.GetBody(client.PlayerId);
                    if (body != null && body.MoveVelocity.X.Raw * body.MoveVelocity.X.Raw + body.MoveVelocity.Z.Raw * body.MoveVelocity.Z.Raw > 0)
                        swim = 1f;
                }

                // 玻璃栈道脚步声
                if (localPlayer != null && localPlayer.State == PartyPlayerState.Normal && me.y >= 5.7f && me.x >= 55.5f && me.x <= 71.5f && me.z >= -12.5f && me.z <= -9.5f)
                {
                    FixBody body = sim.Physics.GetBody(client.PlayerId);
                    float spd = body != null ? new Vector2(body.MoveVelocity.X.ToFloat(), body.MoveVelocity.Z.ToFloat()).magnitude : 0f;
                    if (spd > 0.6f)
                    {
                        glassStepTimer -= deltaTime;
                        if (glassStepTimer <= 0f)
                        {
                            glassStepTimer = 0.34f;
                            Play("park_glass_step", me, 0.55f, Time.frameCount);
                        }
                    }
                }
            }
            Audio.SetParkAmbient(fountain, waterslide, coasterRoll, coasterChain, swingCreak, swim);
        }

        void UpdateParkOcclusion(float deltaTime)
        {
            if (parkOccluders == null || parkFadeTargets.Count == 0 || !TryGetActorPosition(client.PlayerId, out Vector3 focus)) return;

            bool restoreAll = Aerial.Active || OverviewPosition.HasValue || RidePov.Active;
            if (restoreAll)
            {
                for (int i = 0; i < parkFadeTargets.Count; i++)
                {
                    FadeTarget ft = parkFadeTargets[i];
                    if (ft.HideOnly) { if (ft.Renderer != null) ft.Renderer.enabled = true; continue; }
                    ft.Alpha = Mathf.MoveTowards(ft.Alpha, 1f, deltaTime * 14f);
                    Color c = ft.BaseColor;
                    c.a = ft.Alpha;
                    ft.Material.color = c;
                    ft.Renderer.enabled = true;
                    ft.Renderer.shadowCastingMode = ft.Alpha > 0.85f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                return;
            }

            int indoor = ParkOcclusionMath.IndoorGroup(parkOccluders, focus.x, focus.y + 0.8f, focus.z);
            Rig.DistanceScale = Mathf.Lerp(Rig.DistanceScale, indoor >= 0 ? 0.82f : 1f, 1f - Mathf.Exp(-8f * deltaTime));

            Vector3 eye = Camera.transform.position;
            int mask = ParkOcclusionMath.FadeGroups(parkOccluders, eye.x, eye.y, eye.z, focus.x, focus.y + 0.8f, focus.z, occluderHits);

            int roofMask = mask;
            Vector3 fovStart = eye + Vector3.down * 1.6f;
            Vector3 fovEnd = focus + Vector3.up * 0.4f;
            for (int i = 0; i < parkOccluders.Length; i++)
            {
                OccluderBox box = parkOccluders[i];
                if (box.Kind != ParkBlockKind.Roof) continue;
                var expanded = box;
                expanded.MinX -= 1.6f; expanded.MaxX += 1.6f;
                expanded.MinZ -= 1.6f; expanded.MaxZ += 1.6f;
                expanded.MinY -= 0.2f; expanded.MaxY += 2.2f;
                bool eyeAboveRoof = eye.x >= expanded.MinX && eye.x <= expanded.MaxX && eye.z >= expanded.MinZ && eye.z <= expanded.MaxZ && eye.y < box.MaxY + 4.5f;
                if (eyeAboveRoof || ParkOcclusionMath.SegmentBox(fovStart.x, fovStart.y, fovStart.z, fovEnd.x, fovEnd.y, fovEnd.z, in expanded, 0f, out _, out _))
                    roofMask |= 1 << box.Group;
            }

            Vector2 toCam = new Vector2(eye.x - focus.x, eye.z - focus.z);
            bool hasCamDir = toCam.sqrMagnitude > 1e-4f;
            if (hasCamDir) toCam.Normalize();

            for (int i = 0; i < parkFadeTargets.Count; i++)
            {
                FadeTarget ft = parkFadeTargets[i];
                bool hit = ft.BlockIndex >= 0 && occluderHits.Contains(ft.BlockIndex);
                bool roofHide = ft.IsRoof && (roofMask & (1 << ft.Group)) != 0;
                bool frontSide = false;
                if (!ft.IsRoof && indoor == ft.Group && hasCamDir)
                {
                    Vector2 toPart = new Vector2(ft.Center.x - focus.x, ft.Center.z - focus.z);
                    if (toPart.sqrMagnitude > 0.01f && Vector2.Dot(toPart.normalized, toCam) > 0.35f)
                        frontSide = true;
                }
                bool shouldHide = hit || roofHide || frontSide;
                if (ft.HideOnly)
                {
                    if (ft.Renderer != null) ft.Renderer.enabled = !shouldHide;
                    continue;
                }
                float targetAlpha = shouldHide ? 0f : 1f;
                ft.Alpha = Mathf.MoveTowards(ft.Alpha, targetAlpha, deltaTime * 14f);
                Color c = ft.BaseColor;
                c.a = ft.Alpha;
                ft.Material.color = c;
                ft.Renderer.enabled = ft.Alpha > 0.05f;
                ft.Renderer.shadowCastingMode = ft.Alpha > 0.85f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
