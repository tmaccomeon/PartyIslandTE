using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 键鼠输入。按键和现在的 PartyInputSource.ReadDevice、PartyCameraRig.HandleInput 完全一样，只是搬到了一处：
    /// WASD 或方向键移动，空格跳，Shift 跑，J 翻滚，K 抓举/投掷，1~4 表情，M 地图；
    /// 鼠标右键拖动转镜头，滚轮缩放，Q/E 左右转镜头。
    /// </summary>
    public sealed class KeyboardMouseInput : IPartyInput
    {
        /// <summary>Q/E 转镜头的速度（Orbit 单位每秒），和 PartyCameraRig.HandleInput 里的 28 一致。</summary>
        public const float KeyTurnSpeed = 28f;

        Vector2 move, look;
        float zoom;
        bool jump, dash, grab, sprint, openMap;
        byte emote;

        public Vector2 Move => move;
        public bool Jump => jump;
        public bool Dash => dash;
        public bool Grab => grab;
        public bool Sprint => sprint;
        public Vector2 LookDelta => look;
        public float ZoomDelta => zoom;
        public bool OpenMapPressed => openMap;
        public bool OpenChatPressed => false;

        public byte ConsumeEmote()
        {
            byte value = emote;
            emote = 0;
            return value;
        }

        public void Tick(float unscaledDeltaTime, bool blocked)
        {
            move = Vector2.zero;
            look = Vector2.zero;
            zoom = 0f;
            jump = false;
            dash = false;
            grab = false;
            sprint = false;
            openMap = false;
            if (blocked)
            {
                emote = 0;
                return;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            int x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            int z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            // 不做归一化：斜着走时两个轴都是满值，和现在的键盘手感一致（PartyInputAdapter 会逐轴换成 ±127）
            move = new Vector2(x, z);
            jump = Input.GetKey(KeyCode.Space);
            sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            dash = Input.GetKey(KeyCode.J);
            grab = Input.GetKey(KeyCode.K);
            for (int i = 1; i <= PartyInput.MaxEmote; i++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + i)) emote = (byte)i;
            openMap = Input.GetKeyDown(KeyCode.M);

            zoom = Input.GetAxis("Mouse ScrollWheel");
            if (Input.GetMouseButton(1)) look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            if (Input.GetKey(KeyCode.Q)) look.x -= unscaledDeltaTime * KeyTurnSpeed;
            if (Input.GetKey(KeyCode.E)) look.x += unscaledDeltaTime * KeyTurnSpeed;
#endif
        }
    }
}
