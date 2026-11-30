using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 本地玩家的输入设备（键鼠、触屏，以后的手柄）。只在 View 层用：
    /// 这里的移动方向是“相对镜头”的，换算成世界方向仍然由 PartyCameraRig.InputToWorld 做，
    /// 镜头转动和缩放只交给 PartyCameraRig.Orbit，都不进同步逻辑。
    ///
    /// 调用顺序：每个渲染帧先 Tick 一次，再读各个属性。
    /// </summary>
    public interface IPartyInput
    {
        /// <summary>
        /// 每个渲染帧调用一次，采样设备。
        /// blocked 为 true 表示玩家在打字或开着菜单：此时移动、动作、镜头都归零，已经按着的也算松开。
        /// </summary>
        void Tick(float unscaledDeltaTime, bool blocked);

        /// <summary>移动方向，相对镜头：x 向右、y 向前，长度 0~1。</summary>
        Vector2 Move { get; }

        /// <summary>跳（按着为 true）。</summary>
        bool Jump { get; }

        /// <summary>翻滚冲撞（按着为 true）。</summary>
        bool Dash { get; }

        /// <summary>抓举 / 投掷 / 互动（按着为 true）。</summary>
        bool Grab { get; }

        /// <summary>跑（键盘是 Shift；触屏是摇杆推到底）。</summary>
        bool Sprint { get; }

        /// <summary>取走待发的表情编号（1~4），没有则返回 0。取走后清空。</summary>
        byte ConsumeEmote();

        /// <summary>
        /// 这一帧的镜头转动量，单位和 PartyCameraRig.Orbit 的 dx、dy 一致
        /// （x 正值向右转，y 正值相当于鼠标上移），可以直接传给 Orbit。
        /// </summary>
        Vector2 LookDelta { get; }

        /// <summary>这一帧的缩放量，单位和 PartyCameraRig.Orbit 的 scroll 一致（正值拉近）。</summary>
        float ZoomDelta { get; }

        /// <summary>这一帧要求打开地图。</summary>
        bool OpenMapPressed { get; }

        /// <summary>
        /// 这一帧要求打开聊天输入（触屏右上角的聊天按钮）。
        /// 键鼠实现恒为 false：回车键现在由 PartyHud.HandleKeys 处理，不重复触发。
        /// </summary>
        bool OpenChatPressed { get; }
    }
}
