using System;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 跟随相机：绕着角色转（鼠标右键拖动）、滚轮缩放、被挡住时自动拉近、撞击时震动，
    /// 还能临时把镜头交给“专门镜头”（开场、小游戏开局、结算看冠军）。
    /// 相机完全属于本机表现：它的朝向只用来把按键方向换算成世界方向，不会进入同步逻辑。
    /// </summary>
    public sealed class PartyCameraRig
    {
        /// <summary>俯仰角范围：-25 度是仰视（镜头放低到地面附近往上看），72 度是俯视。</summary>
        public const float MinPitch = -25f, MaxPitch = 72f, MinDistance = 6f, MaxDistance = 24f;
        /// <summary>镜头离地最低高度（米），仰视时也不钻进地面。</summary>
        public const float MinHeightAboveGround = 0.4f;

        /// <summary>水平角（度）。0 表示镜头朝世界 +Z 方向看。</summary>
        public float Yaw;
        /// <summary>俯角（度）。</summary>
        public float Pitch = 40f;
        public float Distance = 14.5f;
        /// <summary>室内时拉近的缩放（1 = 正常，&lt;1 = 室内自动拉近）。</summary>
        public float DistanceScale = 1f;

        Vector3 focus, focusVelocity;
        float shownDistance = 14.5f, shake, cinematicTime, cinematicDuration, cinematicDistance, blend = 1f, blendDuration;
        Func<Vector3> cinematicTarget;
        Vector3 blendFromPosition;
        Quaternion blendFromRotation;
        bool hasFocus;

        public bool InCinematic => cinematicTime > 0f;
        public Vector3 Focus => focus;
        public float ShownDistance => shownDistance;

        /// <summary>把“相对镜头”的按键方向（x 右、z 前）换算成世界方向。yaw 是相机水平角。</summary>
        public static void InputToWorld(int x, int z, float yawDegrees, out sbyte worldX, out sbyte worldZ)
        {
            float rad = yawDegrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float wx = x * c + z * s, wz = -x * s + z * c;
            worldX = (sbyte)Mathf.Clamp(Mathf.RoundToInt(wx), -127, 127);
            worldZ = (sbyte)Mathf.Clamp(Mathf.RoundToInt(wz), -127, 127);
        }

        /// <summary>鼠标拖动和滚轮带来的变化。dx、dy 是鼠标移动量，scroll 是滚轮量。</summary>
        public void Orbit(float dx, float dy, float scroll)
        {
            float sensitivity = PartySettings.CameraSensitivity;
            Yaw = Mathf.Repeat(Yaw + dx * 3.2f * sensitivity + 180f, 360f) - 180f;
            Pitch = Mathf.Clamp(Pitch + dy * 2.4f * sensitivity * (PartySettings.InvertY ? 1f : -1f), MinPitch, MaxPitch);
            Distance = Mathf.Clamp(Distance - scroll * 5f, MinDistance, MaxDistance);
        }

        public void HandleInput(bool blocked)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (blocked) return;
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Input.GetMouseButton(1)) Orbit(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"), scroll);
            else if (scroll != 0f) Orbit(0f, 0f, scroll);
            if (Input.GetKey(KeyCode.Q)) Orbit(-Time.unscaledDeltaTime * 28f, 0f, 0f);
            if (Input.GetKey(KeyCode.E)) Orbit(Time.unscaledDeltaTime * 28f, 0f, 0f);
#endif
        }

        public void AddShake(float amount)
        {
            if (PartySettings.Shake) shake = Mathf.Min(1f, shake + amount);
        }

        /// <summary>一段专门镜头：在 seconds 秒里盯着 target、用指定的距离，之后自动回到跟随。</summary>
        public void PlayCinematic(Func<Vector3> target, float distance, float seconds)
        {
            cinematicTarget = target;
            cinematicDistance = distance;
            cinematicDuration = seconds;
            cinematicTime = seconds;
        }

        public void StopCinematic() => cinematicTime = 0f;

        /// <summary>从当前镜头位置平滑过渡到跟随位置（开场运镜）。</summary>
        public void BlendFrom(Vector3 position, Quaternion rotation, float seconds)
        {
            blendFromPosition = position;
            blendFromRotation = rotation;
            blendDuration = seconds;
            blend = 0f;
        }

        public void Snap(Vector3 target)
        {
            focus = target;
            focusVelocity = Vector3.zero;
            hasFocus = true;
        }

        /// <summary>
        /// 每个渲染帧调用。grounded 表示角色是否站在地上（在空中时镜头高度跟得慢，跳跃不晃）。
        /// clearDistance(focus, direction, wanted) 返回从 focus 沿 direction 方向不被挡住的最远距离。
        /// </summary>
        public void Update(Camera camera, Vector3 target, bool grounded, float deltaTime, Func<Vector3, Vector3, float, float> clearDistance)
        {
            float wantedDistance = Distance * DistanceScale;
            if (cinematicTime > 0f)
            {
                cinematicTime -= deltaTime;
                if (cinematicTarget != null) target = cinematicTarget();
                wantedDistance = cinematicDistance;
                grounded = true;
            }
            if (!hasFocus) Snap(target);

            // 水平方向跟得快，高度方向在空中时跟得慢
            Vector3 flatTarget = new Vector3(target.x, focus.y, target.z);
            Vector3 flat = Vector3.SmoothDamp(focus, flatTarget, ref focusVelocity, 0.12f, 200f, deltaTime);
            float y = Mathf.Lerp(focus.y, Mathf.Max(target.y, -1.5f), 1f - Mathf.Exp(-(grounded ? 7f : 1.6f) * deltaTime));
            focus = new Vector3(flat.x, y, flat.z);

            Quaternion orbit = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 back = orbit * Vector3.back;
            // 俯视时焦点在角色肩膀附近；仰视（负俯角）时抬到头顶上方，画面以天空为主
            float pivotLift = Mathf.Lerp(0.9f, 2.4f, Mathf.Clamp01(-Pitch / 25f));
            Vector3 pivot = focus + Vector3.up * pivotLift;
            float allowed = clearDistance != null ? clearDistance(pivot, back, wantedDistance) : wantedDistance;
            // 被挡住时很快拉近，放开后慢慢退回去
            shownDistance = allowed < shownDistance ? Mathf.Lerp(shownDistance, allowed, 1f - Mathf.Exp(-18f * deltaTime)) : Mathf.Lerp(shownDistance, allowed, 1f - Mathf.Exp(-3.5f * deltaTime));

            Vector3 position = pivot + back * shownDistance;
            // 镜头离地不低于 0.4 米：仰视时可能压得很低，但绝不钻进地面
            if (position.y < MinHeightAboveGround) position.y = MinHeightAboveGround;
            Quaternion rotation = Quaternion.LookRotation(pivot - position);

            if (shake > 0.001f)
            {
                float t = Time.unscaledTime * 55f;
                position += orbit * new Vector3(Mathf.Sin(t) * shake, Mathf.Sin(t * 1.3f + 1f) * shake, 0f) * 0.22f;
                shake = Mathf.MoveTowards(shake, 0f, deltaTime * 3.2f);
            }

            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + deltaTime / Mathf.Max(0.01f, blendDuration));
                float k = blend * blend * (3f - 2f * blend);
                position = Vector3.Lerp(blendFromPosition, position, k);
                rotation = Quaternion.Slerp(blendFromRotation, rotation, k);
            }

            if (position.y < MinHeightAboveGround) position.y = MinHeightAboveGround;
            camera.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
