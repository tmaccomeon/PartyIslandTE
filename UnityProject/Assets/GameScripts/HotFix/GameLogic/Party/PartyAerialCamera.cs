using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 纯表现层航拍俯瞰相机（一键上天）：不进入定点数同步，不修改协议。
    /// 支持自由巡航（WASD/摇杆平移、Shift 加速、滚轮/空格/Ctrl 升降、右键或 Q/E 旋转俯仰）、
    /// 自动绕岛巡航（R）与纯享隐藏界面拍照模式（H）。
    /// </summary>
    public sealed class PartyAerialCamera
    {
        public const float MinAltitude = 16f, MaxAltitude = 115f;
        public const float MinPitch = 24f, MaxPitch = 85f;
        public const float MinX = -128f, MaxX = 95f, MinZ = -84f, MaxZ = 108f;

        public bool Active { get; private set; }
        public bool AutoOrbit { get; set; }
        public bool PhotoMode { get; set; }
        /// <summary>截图导演或全无界面纯享拍照时为 true，隐藏右下角小返回提示。</summary>
        public bool SuppressRestoreHint { get; set; }
        public float Altitude { get; set; } = 44f;
        public float Yaw { get; set; } = 12f;
        public float Pitch { get; set; } = 46f;
        public Vector3 Focus { get; set; }

        Vector3 blendFromPos;
        Quaternion blendFromRot;
        float blend = 1f, blendDuration = 0.6f;

        public void Enter(Camera cam, Vector3 playerPos)
        {
            if (cam != null)
            {
                blendFromPos = cam.transform.position;
                blendFromRot = cam.transform.rotation;
            }
            blendDuration = 0.6f;
            blend = 0f;
            Active = true;
            AutoOrbit = false;
            PhotoMode = false;
            SuppressRestoreHint = false;
            Focus = new Vector3(
                Mathf.Clamp(Mathf.Lerp(playerPos.x, 4f, 0.25f), MinX, MaxX),
                0f,
                Mathf.Clamp(Mathf.Lerp(playerPos.z, 12f, 0.25f), MinZ, MaxZ));
            Altitude = 44f;
            Pitch = 46f;
            Yaw = 12f;
        }

        public void Exit(Camera cam, PartyCameraRig rig)
        {
            Active = false;
            AutoOrbit = false;
            PhotoMode = false;
            SuppressRestoreHint = false;
            if (cam != null && rig != null)
                rig.BlendFrom(cam.transform.position, cam.transform.rotation, 0.6f);
        }

        public void SetPreset(Vector3 focus, float altitude, float yaw, float pitch, bool autoOrbit = false, bool photoMode = false)
        {
            Active = true;
            Focus = new Vector3(Mathf.Clamp(focus.x, MinX, MaxX), focus.y, Mathf.Clamp(focus.z, MinZ, MaxZ));
            Altitude = Mathf.Clamp(altitude, MinAltitude, MaxAltitude);
            Yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            Pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            AutoOrbit = autoOrbit;
            PhotoMode = photoMode;
            blend = 1f;
        }

        public void UpdateCamera(Camera cam, IPartyInput inputDevice, bool inputBlocked, float dt)
        {
            if (!Active || cam == null) return;

            float panX = 0f, panZ = 0f, altDelta = 0f, yawDelta = 0f, pitchDelta = 0f;
            bool boost = false;

            if (!inputBlocked)
            {
                if (inputDevice != null)
                {
                    panX = inputDevice.Move.x;
                    panZ = inputDevice.Move.y;
                    boost = inputDevice.Sprint;
                    altDelta -= inputDevice.ZoomDelta * 4.5f;
                    if (inputDevice.Jump) altDelta += 26f * dt;
                    if (inputDevice.Dash) altDelta -= 26f * dt;
                    yawDelta += inputDevice.LookDelta.x * 3.0f * PartySettings.CameraSensitivity;
                    pitchDelta += inputDevice.LookDelta.y * 2.2f * PartySettings.CameraSensitivity * (PartySettings.InvertY ? 1f : -1f);
                }
#if ENABLE_LEGACY_INPUT_MANAGER
                if (inputDevice == null)
                {
                    panX = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
                    panZ = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
                    boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    float scroll = Input.GetAxis("Mouse ScrollWheel");
                    altDelta -= scroll * 22f;
                    if (Input.GetMouseButton(1))
                    {
                        yawDelta += Input.GetAxis("Mouse X") * 3.2f * PartySettings.CameraSensitivity;
                        pitchDelta += Input.GetAxis("Mouse Y") * 2.4f * PartySettings.CameraSensitivity * (PartySettings.InvertY ? 1f : -1f);
                    }
                    if (Input.GetKey(KeyCode.Q)) yawDelta -= 55f * dt;
                    if (Input.GetKey(KeyCode.E)) yawDelta += 55f * dt;
                }
                if (Input.GetKey(KeyCode.Space)) altDelta += 26f * dt;
                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.C)) altDelta -= 26f * dt;
#endif
            }

            bool manual = Mathf.Abs(panX) > 0.05f || Mathf.Abs(panZ) > 0.05f || Mathf.Abs(yawDelta) > 0.05f || Mathf.Abs(pitchDelta) > 0.05f;
            if (manual) AutoOrbit = false;

            if (AutoOrbit)
            {
                Vector3 archCenter = new Vector3(4f, 0f, 14f);
                Focus = Vector3.Lerp(Focus, archCenter, 1f - Mathf.Exp(-3f * dt));
                Altitude = Mathf.Lerp(Altitude, 54f, 1f - Mathf.Exp(-3f * dt));
                Pitch = Mathf.Lerp(Pitch, 40f, 1f - Mathf.Exp(-3f * dt));
                Yaw = Mathf.Repeat(Yaw + dt * 11f + 180f, 360f) - 180f;
            }
            else
            {
                float panSpeed = Mathf.Lerp(26f, 56f, Mathf.InverseLerp(MinAltitude, MaxAltitude, Altitude)) * (boost ? 1.9f : 1f);
                Vector2 pan = new Vector2(panX, panZ);
                if (pan.sqrMagnitude > 1f) pan.Normalize();
                float rad = Yaw * Mathf.Deg2Rad;
                Vector3 forward = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                Vector3 nextFocus = Focus + (right * pan.x + forward * pan.y) * (panSpeed * dt);
                Focus = new Vector3(Mathf.Clamp(nextFocus.x, MinX, MaxX), 0f, Mathf.Clamp(nextFocus.z, MinZ, MaxZ));

                Altitude = Mathf.Clamp(Altitude + altDelta, MinAltitude, MaxAltitude);
                Yaw = Mathf.Repeat(Yaw + yawDelta + 180f, 360f) - 180f;
                Pitch = Mathf.Clamp(Pitch + pitchDelta, MinPitch, MaxPitch);
            }

            // 由垂直高度 Altitude 与俯仰角 Pitch 推出水平后退距，保证目标始终居于屏幕中心
            float pitchRad = Pitch * Mathf.Deg2Rad;
            float horizDist = Altitude / Mathf.Max(0.25f, Mathf.Tan(pitchRad));
            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 yawDir = Quaternion.Euler(0f, Yaw, 0f) * Vector3.back;
            Vector3 desiredPos = Focus + Vector3.up * Altitude + yawDir * horizDist;
            Quaternion desiredRot = Quaternion.LookRotation(Focus - desiredPos);

            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + dt / Mathf.Max(0.01f, blendDuration));
                float k = blend * blend * (3f - 2f * blend);
                cam.transform.SetPositionAndRotation(
                    Vector3.Lerp(blendFromPos, desiredPos, k),
                    Quaternion.Slerp(blendFromRot, desiredRot, k));
            }
            else
            {
                float k = 1f - Mathf.Exp(-12f * dt);
                cam.transform.SetPositionAndRotation(
                    Vector3.Lerp(cam.transform.position, desiredPos, k),
                    Quaternion.Slerp(cam.transform.rotation, desiredRot, k));
            }
        }
    }
}
