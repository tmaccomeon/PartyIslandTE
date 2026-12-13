using System.Collections.Generic;
using LobbySync.Physics;
using LobbySync.Unity;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public sealed partial class PartyWorldView
    {
        Vector3 UpdateLocalLead(Vector3 shownMove, float deltaTime)
        {
            PartyPlayer player = sim.GetPlayer(client.PlayerId);
            FixBody body = sim.Physics.GetBody(client.PlayerId);
            bool can = player != null && body != null && player.State == PartyPlayerState.Normal && body.HeldBy == 0 && client.Sync.State == SyncClientState.Running;
            bool hasInput = can && LocalMoveHint.sqrMagnitude > 0.04f;
            if (hasInput && !hadInput) leadBoost = 0.22f;
            hadInput = hasInput;
            leadBoost -= deltaTime;

            Vector3 target = Vector3.zero;
            if (hasInput)
            {
                float speed = body.Carrying != 0 ? 3.2f : (LocalSprintHint ? 6.4f : 4.2f);
                float leadSeconds = Mathf.Clamp((client.Sync.Stats.RttMs > 0 ? client.Sync.Stats.RttMs : 30) / 2000f + 0.05f, 0.05f, 0.13f);
                // 逻辑位置确实在动（或者刚按下键）才领先，顶着墙走时不会把角色画进墙里
                float actual = new Vector2(body.MoveVelocity.X.ToFloat(), body.MoveVelocity.Z.ToFloat()).magnitude;
                float moving = Mathf.Max(leadBoost > 0f ? 1f : 0f, Mathf.Clamp01(actual / (speed * 0.6f)));
                target = new Vector3(LocalMoveHint.x, 0f, LocalMoveHint.y) * Mathf.Min(0.6f, speed * leadSeconds) * moving;
            }
            localLead = Vector3.Lerp(localLead, target, 1f - Mathf.Exp(-(hasInput ? 12f : 7f) * deltaTime));
            return localLead;
        }

        /// <summary>自己角色当前的“表现先行”量（米）。测试用。</summary>
        public float LocalLeadDistance => localLead.magnitude;

        /// <summary>从 pivot 沿 direction 方向，镜头最远能放多远而不钻进石台、树冠或地面。</summary>
        float ClearDistance(Vector3 pivot, Vector3 direction, float wanted)
        {
            float gateX = (PartyLevel.ArenaArea.Min.X.ToFloat() + PartyLevel.ArenaArea.Max.X.ToFloat()) * 0.5f, gateZ = PartyLevel.ArenaArea.Max.Z.ToFloat() + 0.2f;
            // 角色自己正站在拱门下面时，拱门不算遮挡（否则镜头会贴到脸上）
            bool insideGate = Mathf.Abs(pivot.x - gateX) < 3.4f && Mathf.Abs(pivot.z - gateZ) < 1.6f;
            float best = wanted;
            for (float d = 1.5f; d <= wanted; d += 0.5f)
            {
                Vector3 p = pivot + direction * d;
                // 小游戏场的拱门也算遮挡物（否则结算看冠军时门楣上的大金币会糊在镜头前）
                if (!insideGate && Mathf.Abs(p.x - gateX) < 3.2f && Mathf.Abs(p.z - gateZ) < 0.9f && p.y < 5.2f)
                {
                    best = Mathf.Max(3.5f, d - 0.5f);
                    break;
                }
                if (Mathf.Abs(pivot.x + 4.45f) > 0.9f || Mathf.Abs(pivot.z - 3.8f) > 0.9f)
                {
                    if (Mathf.Abs(p.x + 4.45f) < 0.85f && Mathf.Abs(p.z - 3.8f) < 0.85f && p.y < 2.35f)
                    {
                        best = Mathf.Max(3.5f, d - 0.45f);
                        break;
                    }
                }
                bool hit = false;
                for (int i = 0; i < PartyLevel.Blocks.Length; i++)
                {
                    PartyBlock block = PartyLevel.Blocks[i];
                    float pad, top;
                    if (block.Kind == PartyBlockKind.Stone) { pad = 0.35f; top = block.Box.Max.Y.ToFloat() + 0.5f; }
                    else continue;
                    if (p.x > block.Box.Min.X.ToFloat() - pad && p.x < block.Box.Max.X.ToFloat() + pad && p.z > block.Box.Min.Z.ToFloat() - pad &&
                        p.z < block.Box.Max.Z.ToFloat() + pad && p.y < top && p.y > block.Box.Min.Y.ToFloat() - 0.5f)
                    {
                        best = Mathf.Max(3.5f, d - 0.5f);
                        hit = true;
                        break;
                    }
                }
                if (hit) break;
            }
            if (parkOccluders != null)
            {
                Vector3 focus = new Vector3(pivot.x, pivot.y + 0.8f, pivot.z);
                best = Mathf.Min(best, ParkOcclusionMath.ClearDistance(
                    parkOccluders, focus.x, focus.y, focus.z,
                    direction.x, direction.y, direction.z, wanted));
            }
            return best;
        }

        void UpdateAmbientAudio(float deltaTime)
        {
            UpdateParkAudioAndActorHeld(deltaTime);

            // 音乐跟着小游戏阶段走；最后 10 秒加快；游乐园和咖啡屋切各自区域曲
            int rate = sim.Rules.TickRate;
            if (sim.Phase == PartyGamePhase.Playing)
            {
                Audio.SetMusic("game");
                Audio.SetMusicPitch(sim.PhaseTimer < rate * 10 ? 1.12f : 1f);
            }
            else if (sim.Phase == PartyGamePhase.Results)
            {
                Audio.SetMusic("results");
                Audio.SetMusicPitch(1f);
            }
            else
            {
                string track = "lobby";
                float waves = 0f;
                float campfire = 0f;
                if (TryGetActorPosition(client.PlayerId, out Vector3 p))
                {
                    if (p.x > 28f && p.z < -23f)
                        track = "home";
                    else if (parkOccluders != null && ParkOcclusionMath.IndoorGroup(parkOccluders, p.x, p.y + 0.8f, p.z) == ParkGroup.Cafe)
                        track = "cafe";
                    else if (p.x > 25f)
                        track = "carousel";
                    else if (p.x < -20f)
                        track = "west";
                    else if (p.z > 20f)
                        track = "sky";
                    else if (p.z < -18f)
                        track = "mall";

                    if (p.x < -38f) waves = 0.85f;
                    else if (p.x < -22f || p.z > 18f) waves = 0.35f;
                    campfire = SampleCampfireProximity(p);
                }
                Audio.SetMusic(track);
                Audio.SetBeachWaves(waves);
                Audio.SetCampfire(campfire);
                Audio.SetMusicPitch(1f);
            }

            // 倒计时每秒一声；最后 10 秒每秒一声轻的
            int second = sim.Phase == PartyGamePhase.Countdown || (sim.Phase == PartyGamePhase.Playing && sim.PhaseTimer < rate * 10) ? sim.PhaseTimer / rate : -1;
            if (second != lastCountdownSecond)
            {
                if (second >= 0 && lastCountdownSecond >= 0 && client.Sync.State == SyncClientState.Running)
                    Audio.Play("beep", sim.Phase == PartyGamePhase.Countdown ? 1f : 0.45f);
                lastCountdownSecond = second;
            }

            // 传送带的嗡嗡声：离得越近越响
            if (TryGetActorPosition(client.PlayerId, out Vector3 me))
            {
                float dx = Mathf.Max(0f, Mathf.Abs(me.x + 1f) - 5f), dz = Mathf.Max(0f, Mathf.Abs(me.z - 6f) - 1f);
                Audio.SetBeltProximity(1f - Mathf.Sqrt(dx * dx + dz * dz) / 7f);
            }

            // 渡船和电梯到站的提示音
            IReadOnlyList<FixPlatform> logicPlatforms = sim.Physics.Platforms;
            for (int i = 0; i < logicPlatforms.Count && i < platformDirection.Length; i++)
            {
                FixVec3 delta = logicPlatforms[i].Current - logicPlatforms[i].Previous;
                int direction = delta.X.Raw + delta.Y.Raw + delta.Z.Raw > 0 ? 1 : (delta.X.Raw + delta.Y.Raw + delta.Z.Raw < 0 ? -1 : platformDirection[i]);
                if (direction != platformDirection[i] && platformDirection[i] != 0) Play("chime", platformPositions[i].Current, 0.7f, i);
                platformDirection[i] = direction;
            }
            Audio.Update(deltaTime);
        }

        void UpdateCamera(float deltaTime)
        {
            UpdateAmbientAudio(deltaTime);
            if (OverviewPosition.HasValue)
            {
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 60f, 1f - Mathf.Exp(-8f * deltaTime));
                Camera.transform.position = Vector3.Lerp(Camera.transform.position, OverviewPosition.Value, 1f - Mathf.Exp(-4f * deltaTime));
                Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(OverviewTarget - Camera.transform.position), 1f - Mathf.Exp(-4f * deltaTime));
                marker.gameObject.SetActive(false);
                return;
            }
            if (Aerial.Active)
            {
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 60f, 1f - Mathf.Exp(-8f * deltaTime));
                marker.gameObject.SetActive(false);
                Aerial.UpdateCamera(Camera, InputDevice, CameraInputBlocked, deltaTime);
                float tAlt = Mathf.InverseLerp(PartyAerialCamera.MinAltitude, PartyAerialCamera.MaxAltitude, Aerial.Altitude);
                Camera.farClipPlane = 900f;
                float baseShadow = PlatformProfiles.Current.Quality.GetTier(PartySettings.Quality).ShadowDistance;
                QualitySettings.shadowDistance = Mathf.Lerp(Mathf.Max(baseShadow, 70f), 220f, tAlt);
                if (Weather != null) Weather.FogDistanceScale = Mathf.Lerp(1.65f, 3.6f, tAlt);
                for (int i = 0; i < treeModels.Count; i++)
                {
                    if (treeModels[i] == null) continue;
                    Vector3 bs = i < treeBaseScales.Count ? treeBaseScales[i] : treeModels[i].localScale;
                    float y = Mathf.Lerp(treeModels[i].localScale.y, bs.y, 1f - Mathf.Exp(-9f * deltaTime));
                    treeModels[i].localScale = new Vector3(bs.x, y, bs.z);
                }
                return;
            }
            if (HomeCameraActive)
            {
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 60f, 1f - Mathf.Exp(-8f * deltaTime));
                UpdateHomeCamera(deltaTime);
                return;
            }
            if (BalloonRideActive)
            {
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 60f, 1f - Mathf.Exp(-8f * deltaTime));
                UpdateBalloonScenicRide(deltaTime);
                return;
            }
            if (!actors.TryGetValue(client.PlayerId, out Actor mine)) return;
            if (PhotoCameraActive)
            {
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 60f, 1f - Mathf.Exp(-8f * deltaTime));
                marker.gameObject.SetActive(false);
                UpdatePhotoCamera(deltaTime);
                return;
            }
            if (WardrobeCameraActive || PetCameraActive)
            {
                Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, 60f, 1f - Mathf.Exp(-8f * deltaTime));
                marker.gameObject.SetActive(false);
                Vector3 p = mine.Root.position;
                float yaw = WardrobeCameraActive ? WardrobeTurnYaw : PetTurnYaw;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 camFwd = rot * Vector3.forward;
                Vector3 camRight = rot * Vector3.right;
                Vector3 focusPt = WardrobeCameraActive
                    ? p + Vector3.up * 0.72f + camRight * 0.72f
                    : p + Vector3.up * 0.56f + camRight * 0.62f;
                Vector3 camPos = WardrobeCameraActive
                    ? p + Vector3.up * 1.15f - camFwd * 3.15f + camRight * 0.72f
                    : p + Vector3.up * 0.94f - camFwd * 2.85f + camRight * 0.62f;
                Camera.transform.position = Vector3.Lerp(Camera.transform.position, camPos, 1f - Mathf.Exp(-10f * deltaTime));
                Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(focusPt - Camera.transform.position), 1f - Mathf.Exp(-10f * deltaTime));
                return;
            }
            Vector3 focus = mine.Root.position;
            FixBody body = sim.Physics.GetBody(client.PlayerId);
            bool grounded = body == null || body.Grounded;
            marker.gameObject.SetActive(true);
            marker.localPosition = new Vector3(focus.x, grounded ? focus.y + 0.05f : -50f, focus.z);
            marker.Rotate(0f, 60f * deltaTime, 0f);

            if (InputDevice != null)
            {
                if (!CameraInputBlocked) PartyInputAdapter.ApplyCamera(InputDevice, Rig);
            }
            else
            {
                Rig.HandleInput(CameraInputBlocked);
            }
            Rig.Update(Camera, focus, grounded, deltaTime, ClearDistance);

            float targetFov = 60f;
            PartyPlayer localCamPlayer = sim.GetPlayer(client.PlayerId);
            if (localCamPlayer != null && localCamPlayer.State == PartyPlayerState.Riding)
            {
                if (localCamPlayer.Ride.Kind == Rides.RideKind.Coaster)
                {
                    float cSpd = sim.Coaster.Speed.ToFloat();
                    targetFov = Mathf.Lerp(60f, 75f, Mathf.InverseLerp(3.2f, 10.2f, cSpd));
                    if (sim.Coaster.Phase == Rides.CoasterPhase.Running && cSpd > 6.2f && parkCoasterCars.Count > 0 && parkCoasterCars[0].forward.y < -0.35f)
                        Rig.AddShake(0.045f);
                }
                else if (localCamPlayer.Ride.Kind == Rides.RideKind.WaterSlide || localCamPlayer.Ride.Kind == Rides.RideKind.Slide)
                {
                    targetFov = Mathf.Lerp(62f, 71f, Mathf.InverseLerp(3.0f, 8.5f, localCamPlayer.Slide.Speed.ToFloat()));
                }
            }
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, targetFov, 1f - Mathf.Exp(-7f * deltaTime));

            // 挡在镜头和角色之间的树会“蹲下去”，走开后再长回来
            Vector3 eye = Camera.transform.position;
            var a = new Vector2(eye.x, eye.z);
            var b = new Vector2(focus.x, focus.z);
            Vector2 ab = b - a;
            float length = Mathf.Max(0.01f, ab.magnitude);
            for (int i = 0; i < treeModels.Count; i++)
            {
                if (treeModels[i] == null) continue;
                Vector3 bs = i < treeBaseScales.Count ? treeBaseScales[i] : treeModels[i].localScale;
                var t = new Vector2(treeModels[i].localPosition.x, treeModels[i].localPosition.z);
                float along = Vector2.Dot(t - a, ab) / length;
                float side = Mathf.Abs((t.x - a.x) * ab.y - (t.y - a.y) * ab.x) / length;
                bool blocking = along > 0.5f && along < length - 0.8f && side < 1.5f;
                float y = Mathf.Lerp(treeModels[i].localScale.y, blocking ? bs.y * 0.28f : bs.y, 1f - Mathf.Exp(-9f * deltaTime));
                treeModels[i].localScale = new Vector3(bs.x, y, bs.z);
            }
        }

        public bool BalloonRideActive { get; private set; }
        float balloonRideTimer, balloonRideDuration = 8f, balloonRideAngle;
        Vector3 balloonRideAnchor;

        public void StartBalloonScenicRide(Vector3 anchorPos)
        {
            if (Aerial.Active) SetAerialMode(false);
            BalloonRideActive = true;
            balloonRideTimer = 0f;
            balloonRideAnchor = anchorPos;
            balloonRideAngle = 0f;
            SyncLocalPose(PartyPlayerPoseKind.BalloonRide, anchorPos, 0f, anchorPos.y, 0);
            fx?.DressUpMagic(anchorPos + Vector3.up * 1.2f);
        }

        public void StopBalloonScenicRide()
        {
            if (!BalloonRideActive) return;
            BalloonRideActive = false;
            SyncLocalPose(PartyPlayerPoseKind.None, Vector3.zero, 0f, 0f, 0);
            Camera.farClipPlane = 650f;
            if (Weather != null) Weather.FogDistanceScale = 1f;
            PartySettings.ApplyQuality();
            if (TryGetLocalActorPosition(out Vector3 mePos))
                Rig.BlendFrom(Camera.transform.position, Camera.transform.rotation, 0.75f);
        }

        void UpdateBalloonScenicRide(float deltaTime)
        {
            marker.gameObject.SetActive(false);
            balloonRideTimer += deltaTime;
            if (balloonRideTimer >= balloonRideDuration)
            {
                StopBalloonScenicRide();
                return;
            }
            float progress = balloonRideTimer / balloonRideDuration;
            float arch = Mathf.Sin(progress * Mathf.PI);
            balloonRideAngle += deltaTime * 0.48f;
            Vector3 orbitCenter = Vector3.Lerp(balloonRideAnchor + Vector3.up * 2.2f, new Vector3(2f, 5.5f, 42f), 0.35f);
            float rad = Mathf.Lerp(8.5f, 16.5f, arch);
            float camY = balloonRideAnchor.y + Mathf.Lerp(4.2f, 16.0f, arch);
            Vector3 desiredPos = new Vector3(orbitCenter.x + Mathf.Cos(balloonRideAngle) * rad, camY, orbitCenter.z + Mathf.Sin(balloonRideAngle) * rad);
            Vector2 toTower = new Vector2(desiredPos.x - 2.0f, desiredPos.z - 56.0f);
            float distSq = toTower.sqrMagnitude;
            if (distSq < 6.5f * 6.5f && desiredPos.y < 14.5f)
            {
                Vector2 dir = distSq > 1e-4f ? toTower.normalized : new Vector2(0f, -1f);
                desiredPos.x = 2.0f + dir.x * 6.5f;
                desiredPos.z = 56.0f + dir.y * 6.5f;
            }
            Vector3 lookTarget = new Vector3(balloonRideAnchor.x * 0.45f + 1.5f, 2.2f, balloonRideAnchor.z * 0.65f + 8f);
            Camera.farClipPlane = 850f;
            QualitySettings.shadowDistance = 160f;
            if (Weather != null) Weather.FogDistanceScale = 2.6f;
            Camera.transform.position = Vector3.Lerp(Camera.transform.position, desiredPos, 1f - Mathf.Exp(-3.5f * deltaTime));
            Camera.transform.rotation = Quaternion.Slerp(Camera.transform.rotation, Quaternion.LookRotation(lookTarget - Camera.transform.position), 1f - Mathf.Exp(-4.0f * deltaTime));
        }
    }
}
