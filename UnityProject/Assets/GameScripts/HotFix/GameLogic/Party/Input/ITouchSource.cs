using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>一个触点这一帧所处的阶段。</summary>
    public enum TouchPointPhase : byte
    {
        /// <summary>这一帧刚按下。</summary>
        Began,
        /// <summary>按着（不管动没动）。</summary>
        Held,
        /// <summary>这一帧抬起（或被系统取消）。位置是抬起时的位置。</summary>
        Ended
    }

    /// <summary>一个触点。位置是屏幕像素，原点在左下角（和 Input.touches 一致）。</summary>
    public struct TouchPoint
    {
        public int Id;
        public Vector2 Position;
        public TouchPointPhase Phase;
    }

    /// <summary>
    /// 触点数据源。TouchInput 只通过它拿触点，不直接碰 UnityEngine.Input：
    /// 真机上用 UnityTouchSource，自动截图和测试里用 ScriptedTouchSource 注入假触点。
    /// </summary>
    public interface ITouchSource
    {
        /// <summary>每个渲染帧调用一次，更新当前触点表。deltaTime 是不受时间缩放影响的帧间隔。</summary>
        void Refresh(float deltaTime);

        /// <summary>当前触点数。</summary>
        int Count { get; }

        /// <summary>取第 index 个触点（0 ≤ index &lt; Count）。</summary>
        TouchPoint Get(int index);

        /// <summary>
        /// 这个屏幕位置上有没有“别的界面”（聊天框、设置面板等）。只在手指刚按下时问一次。
        /// 触屏控件自己的摇杆和按钮不靠它判断（TouchControlsModel 先按自己的矩形判定）。
        /// </summary>
        bool IsOverUI(Vector2 screenPosition);

        /// <summary>屏幕大小（像素）。用来判断手指是不是落在右半边。</summary>
        Vector2 ScreenSize { get; }

        /// <summary>屏幕每英寸像素数。拿不到时实现方要给一个合理的替代值，不能返回 0。</summary>
        float Dpi { get; }
    }
}
