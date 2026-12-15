using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 本地玩家的按键读取。默认用键盘（旧版输入系统）：
    /// WASD 或方向键移动，空格跳，Shift 跑，J 冲刺撞击，K 抓举/投掷，1~4 表情。
    /// 换手柄、触屏或新版 Input System 时，继承它并重写 ReadDevice，再赋给 PartyGame 的输入源字段。
    /// </summary>
    public class PartyInputSource
    {
        byte queuedEmote;
        float emoteUntil;
        byte queuedWarpIsland;
        float warpUntil;
        byte queuedButtons;
        float buttonUntil;

        /// <summary>请求做一个表情（界面按钮也调用它）。会保持一小段时间，确保被逻辑帧采到。</summary>
        public void QueueEmote(byte emote)
        {
            queuedEmote = emote;
            emoteUntil = Time.unscaledTime + 0.3f;
        }

        public bool HasQueuedWarp => queuedWarpIsland != 0 && Time.unscaledTime < warpUntil;

        /// <summary>请求确定性传送到 1~7 号岛屿，附带目标岛编号在 Emote 字节中广播。</summary>
        public void QueueWarp(byte island)
        {
            if (island < 1 || island > 7) return;
            queuedWarpIsland = island;
            warpUntil = Time.unscaledTime + 0.25f;
        }

        /// <summary>短时注入一个按键（例如底部“使用”按钮触发抓举或起身）。</summary>
        public void QueueButton(byte button, float duration = 0.12f)
        {
            queuedButtons |= button;
            buttonUntil = Time.unscaledTime + duration;
        }

        /// <summary>读取当前输入。typing 为 true 表示玩家正在聊天框里打字，此时不应该移动角色。</summary>
        public PartyInput Read(bool typing)
        {
            var input = new PartyInput();
            if (!typing) ReadDevice(ref input);
            if (queuedButtons != 0 && Time.unscaledTime < buttonUntil) input.Buttons |= queuedButtons;
            else queuedButtons = 0;
            if (queuedWarpIsland != 0 && Time.unscaledTime < warpUntil)
            {
                input.Buttons |= PartyInput.Warp;
                input.Emote = queuedWarpIsland;
            }
            else
            {
                queuedWarpIsland = 0;
                if (queuedEmote != 0 && Time.unscaledTime < emoteUntil) input.Emote = queuedEmote;
                else queuedEmote = 0;
            }
            return input;
        }

        protected virtual void ReadDevice(ref PartyInput input)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            int x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            int z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            input.X = (sbyte)(x * 127);
            input.Z = (sbyte)(z * 127);
            if (Input.GetKey(KeyCode.Space)) input.Buttons |= PartyInput.Jump;
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) input.Buttons |= PartyInput.Sprint;
            if (Input.GetKey(KeyCode.J)) input.Buttons |= PartyInput.Dash;
            if (Input.GetKey(KeyCode.K)) input.Buttons |= PartyInput.Grab;
            for (int i = 1; i <= PartyInput.MaxEmote; i++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + i)) QueueEmote((byte)i);
#endif
        }
    }
}
