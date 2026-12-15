using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 触屏输入：从 ITouchSource 拿触点，交给 TouchControlsModel 判定，再换算成 IPartyInput 的各个量。
    /// 界面（TouchControlsUI）和它共用同一个 Model：界面往里写控件位置，从里读状态来画。
    /// </summary>
    public sealed class TouchInput : IPartyInput
    {
        /// <summary>手指划 1 厘米相当于 Orbit 的多少个单位。6.25 个单位在灵敏度为 1 时水平转 20 度。</summary>
        public const float LookUnitsPerCentimeter = 6.25f;
        /// <summary>两指间距变化 1 厘米相当于多少滚轮量。0.4 对应镜头距离变 2 米。</summary>
        public const float ZoomUnitsPerCentimeter = 0.4f;
        /// <summary>摇杆推到这个程度以上算跑。</summary>
        public const float SprintThreshold = 0.9f;

        public readonly TouchControlsModel Model = new TouchControlsModel();
        public ITouchSource Source { get; private set; }

        public void SetSource(ITouchSource source)
        {
            Source = source;
            Model.Reset();
        }

        Vector2 look;
        float zoom;
        bool openMap, openChat;
        byte emote;

        public TouchInput(ITouchSource source)
        {
            Source = source;
        }

        /// <summary>表情盘（四个表情按钮）是否展开。界面按它显示或隐藏表情盘。</summary>
        public bool EmoteTrayOpen { get; private set; }
        /// <summary>驾驶/航拍时复用“表情”键（漂移/下降），禁止弹出表情盘。</summary>
        public bool SuppressEmoteTray { get; set; }

        public Vector2 Move => Model.Move;
        public bool Jump => Model.IsHeld(TouchButtonId.Jump);
        public bool Dash => Model.IsHeld(TouchButtonId.Dash);
        public bool Grab => Model.IsHeld(TouchButtonId.Grab);
        public bool Sprint => Model.Move.magnitude >= SprintThreshold;
        public Vector2 LookDelta => look;
        public float ZoomDelta => zoom;
        public bool OpenMapPressed => openMap;
        public bool OpenChatPressed => openChat;

        public byte ConsumeEmote()
        {
            byte value = emote;
            emote = 0;
            return value;
        }

        public void Tick(float unscaledDeltaTime, bool blocked)
        {
            Source.Refresh(unscaledDeltaTime);

            if (blocked || SuppressEmoteTray)
            {
                EmoteTrayOpen = false;
                emote = 0;
            }
            Model.Enabled = !blocked;
            for (int i = 0; i < PartyInput.MaxEmote; i++)
                Model.SetButtonEnabled(TouchButtonId.Emote1 + i, !SuppressEmoteTray && EmoteTrayOpen);
            Model.Update(Source);

            float dpi = Source.Dpi > 1f ? Source.Dpi : 160f;
            float centimetersPerPixel = 2.54f / dpi;
            look = Model.LookDeltaPixels * (centimetersPerPixel * LookUnitsPerCentimeter);
            zoom = Model.PinchDeltaPixels * centimetersPerPixel * ZoomUnitsPerCentimeter;

            openMap = Model.WasClicked(TouchButtonId.Map);
            openChat = Model.WasClicked(TouchButtonId.Chat);

            // 点“表情”展开或收起表情盘；点盘里的一个表情就发出去并收起（下一帧生效）
            if (!SuppressEmoteTray && Model.WasClicked(TouchButtonId.Emote)) EmoteTrayOpen = !EmoteTrayOpen;
            if (!SuppressEmoteTray)
            {
                for (int i = 0; i < PartyInput.MaxEmote; i++)
                {
                    if (!Model.WasClicked(TouchButtonId.Emote1 + i)) continue;
                    emote = (byte)(i + 1);
                    EmoteTrayOpen = false;
                }
            }
        }
    }
}
