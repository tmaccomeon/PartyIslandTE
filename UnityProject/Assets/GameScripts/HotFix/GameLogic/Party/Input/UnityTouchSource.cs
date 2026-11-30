using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 真实触点源：读 UnityEngine.Input 的触摸（旧版输入系统）。
    /// SimulateWithMouse 打开时，没有触摸的情况下把鼠标左键当成一根手指（编辑器和 Windows 上调试用，只能模拟单指）。
    /// </summary>
    public sealed class UnityTouchSource : ITouchSource
    {
        /// <summary>鼠标冒充的那根手指的编号（真实手指编号从 0 起，不会撞）。</summary>
        public const int MouseTouchId = 1000;

        /// <summary>没有触摸时把鼠标左键当一根手指。</summary>
        public bool SimulateWithMouse;

        readonly List<TouchPoint> points = new List<TouchPoint>(10);
        readonly List<RaycastResult> hits = new List<RaycastResult>(8);
        PointerEventData pointer;
        EventSystem pointerOwner;
        bool mouseWasDown;

        public UnityTouchSource(bool simulateWithMouse = false)
        {
            SimulateWithMouse = simulateWithMouse;
        }

        public int Count => points.Count;

        public TouchPoint Get(int index) => points[index];

        public Vector2 ScreenSize => new Vector2(Screen.width, Screen.height);

        /// <summary>Screen.dpi 拿不到（返回 0）时：手机按 160，其他按 96。</summary>
        public float Dpi => Screen.dpi > 1f ? Screen.dpi : (Application.isMobilePlatform ? 160f : 96f);

        public void Refresh(float deltaTime)
        {
            points.Clear();
#if ENABLE_LEGACY_INPUT_MANAGER
            int count = Input.touchCount;
            for (int i = 0; i < count; i++)
            {
                Touch touch = Input.GetTouch(i);
                TouchPointPhase phase;
                if (touch.phase == TouchPhase.Began) phase = TouchPointPhase.Began;
                else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) phase = TouchPointPhase.Ended;
                else phase = TouchPointPhase.Held;
                points.Add(new TouchPoint { Id = touch.fingerId, Position = touch.position, Phase = phase });
            }

            if (count == 0 && SimulateWithMouse)
            {
                bool down = Input.GetMouseButton(0);
                if (down || mouseWasDown)
                {
                    TouchPointPhase phase = !mouseWasDown ? TouchPointPhase.Began : (down ? TouchPointPhase.Held : TouchPointPhase.Ended);
                    Vector3 mouse = Input.mousePosition;
                    points.Add(new TouchPoint { Id = MouseTouchId, Position = new Vector2(mouse.x, mouse.y), Phase = phase });
                }
                mouseWasDown = down;
            }
            else
            {
                mouseWasDown = false;
            }
#endif
        }

        /// <summary>
        /// 用 EventSystem 在这个位置做一次界面射线检测，打到任何东西就算“在界面上”。
        /// 注意：如果有铺满全屏且 raycastTarget 为真的透明图片，这里会永远返回 true（镜头就转不动了），
        /// 合入时要检查各窗口的全屏底图。
        /// </summary>
        public bool IsOverUI(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return false;
            if (pointer == null || pointerOwner != eventSystem)
            {
                pointer = new PointerEventData(eventSystem);
                pointerOwner = eventSystem;
            }
            pointer.position = screenPosition;
            hits.Clear();
            eventSystem.RaycastAll(pointer, hits);
            return hits.Count > 0;
        }
    }
}
