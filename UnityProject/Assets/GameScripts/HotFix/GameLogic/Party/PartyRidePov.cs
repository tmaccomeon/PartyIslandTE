using LobbySync.Demo.PartyIsland.Rides;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 纯表现层游乐设施第一视角相机控制器：支持过山车、摩天轮、滑梯、水滑梯与双人秋千。
    /// 不修改定点数逻辑与网络协议；默认上车自动切换为第一视角，并支持按钮/快捷键一键在第一与第三视角间切换。
    /// </summary>
    public sealed class PartyRidePov
    {
        public static bool SupportsFirstPerson(RideKind kind) =>
            kind == RideKind.Coaster ||
            kind == RideKind.FerrisWheel ||
            kind == RideKind.Slide ||
            kind == RideKind.WaterSlide ||
            kind == RideKind.Swing;

        /// <summary>玩家偏好：为 true 时每次坐上支持的设施自动切换第一视角；手动切回第三视角后会记住本次关闭，下次切第一视角恢复。</summary>
        public bool PreferredFirstPerson { get; set; } = true;
        /// <summary>旧版第三视角专检截图期间可设为 true，临时禁用上车自动切第一视角。</summary>
        public bool DisableAutoForShot { get; set; }

        public bool Active { get; private set; }
        public RideKind ActiveKind { get; private set; }
        public float LookYawOffset { get; private set; }
        public float LookPitchOffset { get; private set; }

        float idleLookTimer;
        float enterBlend = 1f;
        Vector3 enterFromPos;
        Quaternion enterFromRot = Quaternion.identity;
        RideKind trackedRide = RideKind.None;

        public bool SyncRideState(RideKind currentKind, bool blockedByOtherCamera, Vector3 camPos, Quaternion camRot, out bool justDeactivated)
        {
            justDeactivated = false;
            bool wasActive = Active;
            bool eligible = SupportsFirstPerson(currentKind);

            if (eligible && !SupportsFirstPerson(trackedRide))
            {
                LookYawOffset = 0f;
                LookPitchOffset = 0f;
                idleLookTimer = 0f;
                if (PreferredFirstPerson && !DisableAutoForShot && !blockedByOtherCamera)
                {
                    Active = true;
                    ActiveKind = currentKind;
                    enterFromPos = camPos;
                    enterFromRot = camRot;
                    enterBlend = 0f;
                }
            }

            if (blockedByOtherCamera || !eligible)
            {
                Active = false;
                ActiveKind = RideKind.None;
            }
            else if (Active)
            {
                ActiveKind = currentKind;
            }
            else
            {
                ActiveKind = RideKind.None;
            }

            if (wasActive && !Active) justDeactivated = true;
            trackedRide = currentKind;
            return Active;
        }

        public bool SetActive(bool firstPerson, RideKind currentKind, Vector3 camPos, Quaternion camRot)
        {
            PreferredFirstPerson = firstPerson;
            if (!SupportsFirstPerson(currentKind) || !firstPerson)
            {
                Active = false;
                ActiveKind = RideKind.None;
                return false;
            }

            LookYawOffset = 0f;
            LookPitchOffset = 0f;
            idleLookTimer = 0f;
            enterFromPos = camPos;
            enterFromRot = camRot;
            enterBlend = 0f;
            Active = true;
            ActiveKind = currentKind;
            trackedRide = currentKind;
            return true;
        }

        public bool Toggle(RideKind currentKind, Vector3 camPos, Quaternion camRot) =>
            SetActive(!Active, currentKind, camPos, camRot);

        public void SetLookOffsetForShot(float yawDeg, float pitchDeg)
        {
            LookYawOffset = yawDeg;
            LookPitchOffset = pitchDeg;
            idleLookTimer = 0f;
        }

        public void ApplyLookInput(float dx, float dy, float deltaTime, RideKind kind)
        {
            float sens = PartySettings.CameraSensitivity;
            float invertY = PartySettings.InvertY ? 1f : -1f;
            if (Mathf.Abs(dx) > 1e-4f || Mathf.Abs(dy) > 1e-4f)
            {
                idleLookTimer = 0f;
                LookYawOffset += dx * 2.8f * sens;
                LookPitchOffset += dy * 2.1f * sens * invertY;
            }
            else if (kind != RideKind.FerrisWheel)
            {
                idleLookTimer += deltaTime;
                if (idleLookTimer > 1.35f)
                {
                    float rate = kind == RideKind.Coaster ? 1.8f : (kind == RideKind.Swing ? 1.4f : 2.6f);
                    float k = 1f - Mathf.Exp(-rate * deltaTime);
                    LookYawOffset = Mathf.Lerp(LookYawOffset, 0f, k);
                    LookPitchOffset = Mathf.Lerp(LookPitchOffset, 0f, k);
                }
            }

            switch (kind)
            {
                case RideKind.FerrisWheel:
                    LookYawOffset = Mathf.Repeat(LookYawOffset + 180f, 360f) - 180f;
                    LookPitchOffset = Mathf.Clamp(LookPitchOffset, -45f, 55f);
                    break;
                case RideKind.Coaster:
                    LookYawOffset = Mathf.Clamp(LookYawOffset, -65f, 65f);
                    LookPitchOffset = Mathf.Clamp(LookPitchOffset, -35f, 40f);
                    break;
                case RideKind.Slide:
                case RideKind.WaterSlide:
                    LookYawOffset = Mathf.Clamp(LookYawOffset, -45f, 45f);
                    LookPitchOffset = Mathf.Clamp(LookPitchOffset, -25f, 30f);
                    break;
                case RideKind.Swing:
                    LookYawOffset = Mathf.Clamp(LookYawOffset, -60f, 60f);
                    LookPitchOffset = Mathf.Clamp(LookPitchOffset, -35f, 35f);
                    break;
                default:
                    LookYawOffset = 0f;
                    LookPitchOffset = 0f;
                    break;
            }
        }

        public static Quaternion ComputeComfortCoasterRotation(Quaternion carRotation, float rollFactor = 0.65f)
        {
            Vector3 fwd = carRotation * Vector3.forward;
            if (fwd.sqrMagnitude < 1e-6f) return carRotation;
            Quaternion upright = Quaternion.LookRotation(fwd, Vector3.up);
            float rawRoll = Vector3.SignedAngle(upright * Vector3.up, carRotation * Vector3.up, fwd);
            return upright * Quaternion.Euler(0f, 0f, rawRoll * rollFactor);
        }

        public void ApplyBlendedPose(Camera cam, Vector3 targetPos, Quaternion targetRot, float deltaTime)
        {
            if (cam == null) return;
            enterBlend = Mathf.Min(1f, enterBlend + deltaTime / 0.28f);
            float k = enterBlend * enterBlend * (3f - 2f * enterBlend);
            cam.transform.SetPositionAndRotation(
                Vector3.Lerp(enterFromPos, targetPos, k),
                Quaternion.Slerp(enterFromRot, targetRot, k));
        }
    }
}
