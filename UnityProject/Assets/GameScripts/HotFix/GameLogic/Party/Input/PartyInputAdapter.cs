using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 过渡用的适配器：把 IPartyInput 包成现有的 PartyInputSource，
    /// 这样 PartyGame、PartySession 里用 PartyInputSource 的代码（Read、QueueEmote）一行都不用改。
    /// 等 PartyGame 直接改用 IPartyInput 之后可以删掉它和 PartyInputSource。
    ///
    /// 谁来调 Tick：PartyGame.Update 每帧开头调一次 Device.Tick(dt, 打字或菜单开着)，
    /// 然后 ReadLocalInput 里照旧调 Read(typing)；镜头用 ApplyCamera 代替 Rig.HandleInput。
    /// </summary>
    public sealed class PartyInputAdapter : PartyInputSource
    {
        public readonly IPartyInput Device;

        public PartyInputAdapter(IPartyInput device)
        {
            Device = device;
        }

        protected override void ReadDevice(ref PartyInput input)
        {
            // 逐轴限制在 -1~1：键盘斜走是 (1,1)，换成 (127,127)，和原来一样；摇杆的长度本来就不超过 1
            Vector2 move = Device.Move;
            input.X = (sbyte)Mathf.RoundToInt(Mathf.Clamp(move.x, -1f, 1f) * 127f);
            input.Z = (sbyte)Mathf.RoundToInt(Mathf.Clamp(move.y, -1f, 1f) * 127f);
            if (Device.Jump) input.Buttons |= PartyInput.Jump;
            if (Device.Sprint) input.Buttons |= PartyInput.Sprint;
            if (Device.Dash) input.Buttons |= PartyInput.Dash;
            if (Device.Grab) input.Buttons |= PartyInput.Grab;
            byte emote = Device.ConsumeEmote();
            if (emote != 0) QueueEmote(emote);
        }

        /// <summary>把这一帧的镜头转动和缩放交给相机。代替 PartyCameraRig.HandleInput(blocked)。</summary>
        public static void ApplyCamera(IPartyInput device, PartyCameraRig rig)
        {
            Vector2 look = device.LookDelta;
            float zoom = device.ZoomDelta;
            if (look.x != 0f || look.y != 0f || zoom != 0f) rig.Orbit(look.x, look.y, zoom);
        }
    }
}
