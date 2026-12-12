using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>触屏上的按钮。前 6 个常驻，Emote1~4 是点“表情”后弹出的四个表情。</summary>
    public enum TouchButtonId
    {
        Jump = 0,
        Dash = 1,
        Grab = 2,
        Emote = 3,
        Chat = 4,
        Map = 5,
        Emote1 = 6,
        Emote2 = 7,
        Emote3 = 8,
        Emote4 = 9
    }

    /// <summary>和物理尺寸、安全区有关的换算。纯计算，方便测试。</summary>
    public static class TouchMetrics
    {
        public const float MillimetersPerInch = 25.4f;

        /// <summary>毫米换成屏幕像素。</summary>
        public static float MillimetersToPixels(float millimeters, float dpi)
        {
            return millimeters / MillimetersPerInch * dpi;
        }

        /// <summary>
        /// 要让控件在屏幕上不小于 millimeters 毫米，它在画布上至少要多大（画布单位）。
        /// pixelsPerUnit 是画布 1 个单位占多少屏幕像素（Canvas Scaler 缩放后的结果）。
        /// </summary>
        public static float MinCanvasUnits(float millimeters, float dpi, float pixelsPerUnit)
        {
            if (pixelsPerUnit <= 0f) return 0f;
            return MillimetersToPixels(millimeters, dpi) / pixelsPerUnit;
        }

        /// <summary>把安全区（屏幕像素）换成 0~1 的锚点。屏幕大小不合法或安全区是空的时返回整屏。</summary>
        public static void SafeAnchors(Rect safeArea, float screenWidth, float screenHeight, out Vector2 anchorMin, out Vector2 anchorMax)
        {
            anchorMin = new Vector2(0f, 0f);
            anchorMax = new Vector2(1f, 1f);
            if (screenWidth <= 0f || screenHeight <= 0f || safeArea.width <= 0f || safeArea.height <= 0f) return;
            anchorMin = new Vector2(Mathf.Clamp01(safeArea.xMin / screenWidth), Mathf.Clamp01(safeArea.yMin / screenHeight));
            anchorMax = new Vector2(Mathf.Clamp01(safeArea.xMax / screenWidth), Mathf.Clamp01(safeArea.yMax / screenHeight));
        }
    }

    /// <summary>
    /// 触屏控件的状态机：每帧吃一遍触点，决定每根手指归谁（摇杆、某个按钮、转镜头、缩放，或者不管），
    /// 算出摇杆方向、按钮状态、镜头拖动量、捏合量。
    ///
    /// 只用屏幕像素坐标，不引用界面组件：TouchControlsUI 每帧把摇杆和按钮在屏幕上的位置写进来，
    /// 再读这里的状态去画柄的位置和按钮的按下效果。所以用假触点源就能把整套操作测到。
    ///
    /// 手指的归属在按下的那一刻决定，之后直到抬起都不变：
    ///   1. 落在某个启用的按钮上 → 这个按钮（按钮已被别的手指按着则这根手指不管）；
    ///   2. 落在摇杆抓取范围内 → 摇杆；
    ///   3. 落在别的界面上（ITouchSource.IsOverUI）→ 不管；
    ///   4. 其余是空白处 → 镜头。只有一根镜头手指、且它是在屏幕右半边按下的，才转镜头；
    ///      有两根镜头手指时改为捏合缩放（不转）。
    /// </summary>
    public sealed class TouchControlsModel
    {
        public const int ButtonCount = 10;
        public const int MaxFingers = 10;
        /// <summary>按钮按圆形判定：半径是矩形较长边的一半再放宽一成。</summary>
        public const float ButtonHitSlop = 1.1f;

        enum Owner : byte
        {
            Ignored,
            Stick,
            Button,
            Camera
        }

        // ---- 布局（屏幕像素），由 TouchControlsUI 写入 ----

        /// <summary>摇杆底座中心。</summary>
        public Vector2 StickCenter;
        /// <summary>柄离中心的最大距离（像素）。推到这里算推满。</summary>
        public float StickRadius = 100f;
        /// <summary>死区：推的距离不到最大距离的这个比例时算没推（0~0.9）。</summary>
        public float StickDeadZone = 0.18f;
        /// <summary>手指落在离中心这么远以内就算抓住摇杆（像素）。一般比底座略大。界面写入布局前是 0（抓不住）。</summary>
        public float StickGrabRadius;
        /// <summary>可选浮动摇杆触控区（屏幕像素）：落在非 UI 空白处的该矩形内即随按随跟。默认空（固定摇杆）。</summary>
        public Rect FloatingStickBounds;

        /// <summary>false 时所有控件松开，新按下的手指一律不管（打字、开菜单时）。</summary>
        public bool Enabled = true;

        readonly Rect[] buttonRects = new Rect[ButtonCount];
        readonly bool[] buttonEnabled = new bool[ButtonCount];

        // ---- 按钮状态 ----
        readonly bool[] held = new bool[ButtonCount];
        readonly bool[] pressed = new bool[ButtonCount];
        readonly bool[] clicked = new bool[ButtonCount];
        readonly int[] buttonSlot = new int[ButtonCount];

        // ---- 手指 ----
        readonly bool[] slotUsed = new bool[MaxFingers];
        readonly bool[] slotSeen = new bool[MaxFingers];
        readonly bool[] slotEnding = new bool[MaxFingers];
        readonly bool[] slotLookAllowed = new bool[MaxFingers];
        readonly int[] slotFinger = new int[MaxFingers];
        readonly int[] slotButton = new int[MaxFingers];
        readonly Owner[] slotOwner = new Owner[MaxFingers];
        readonly Vector2[] slotPosition = new Vector2[MaxFingers];
        readonly Vector2[] slotDelta = new Vector2[MaxFingers];

        int stickSlot = -1;
        int pinchSlotA = -1, pinchSlotB = -1;
        float pinchDistance = -1f;

        public TouchControlsModel()
        {
            for (int i = 0; i < ButtonCount; i++) buttonSlot[i] = -1;
            for (int i = 0; i < MaxFingers; i++) slotButton[i] = -1;
            // 常驻的六个默认启用，表情盘的四个默认关着
            for (int i = 0; i <= (int)TouchButtonId.Map; i++) buttonEnabled[i] = true;
        }

        // ---- 输出 ----

        /// <summary>摇杆方向，长度 0~1（已扣除死区）。x 向右，y 向上（屏幕方向）。</summary>
        public Vector2 Move { get; private set; }

        /// <summary>柄相对底座中心的偏移（像素，已限制在 StickRadius 内）。给界面画柄用。</summary>
        public Vector2 StickKnobOffset { get; private set; }

        /// <summary>当前生效的摇杆中心（固定模式等于 StickCenter，浮动模式等于按下锚点）。</summary>
        public Vector2 ActiveStickCenter { get; private set; }

        /// <summary>有手指抓着摇杆。</summary>
        public bool StickActive => stickSlot >= 0;

        /// <summary>这一帧单指拖动镜头的位移（像素）。</summary>
        public Vector2 LookDeltaPixels { get; private set; }

        /// <summary>这一帧两指间距的变化（像素）。正值是张开。</summary>
        public float PinchDeltaPixels { get; private set; }

        /// <summary>按钮正被按着。</summary>
        public bool IsHeld(TouchButtonId id) => held[(int)id];

        /// <summary>按钮这一帧刚被按下。</summary>
        public bool WasPressed(TouchButtonId id) => pressed[(int)id];

        /// <summary>按钮这一帧完成了一次点击（在按钮上按下，并且在按钮上抬起）。</summary>
        public bool WasClicked(TouchButtonId id) => clicked[(int)id];

        // ---- 布局写入 ----

        public void SetButtonRect(TouchButtonId id, Rect screenRect)
        {
            buttonRects[(int)id] = screenRect;
        }

        public Rect GetButtonRect(TouchButtonId id) => buttonRects[(int)id];

        /// <summary>启用或停用一个按钮。停用时如果正被按着，下一次 Update 会松开。</summary>
        public void SetButtonEnabled(TouchButtonId id, bool enabled)
        {
            buttonEnabled[(int)id] = enabled;
        }

        public bool IsButtonEnabled(TouchButtonId id) => buttonEnabled[(int)id];

        /// <summary>全部松开并忘掉所有手指（窗口关闭、切场景时）。</summary>
        public void Reset()
        {
            for (int i = 0; i < ButtonCount; i++)
            {
                held[i] = false;
                pressed[i] = false;
                clicked[i] = false;
                buttonSlot[i] = -1;
            }
            for (int i = 0; i < MaxFingers; i++)
            {
                slotUsed[i] = false;
                slotButton[i] = -1;
            }
            stickSlot = -1;
            pinchSlotA = -1;
            pinchSlotB = -1;
            pinchDistance = -1f;
            ActiveStickCenter = StickCenter;
            Move = Vector2.zero;
            StickKnobOffset = Vector2.zero;
            LookDeltaPixels = Vector2.zero;
            PinchDeltaPixels = 0f;
        }

        // ---- 每帧 ----

        /// <summary>吃这一帧的触点。调用前数据源应该已经 Refresh 过。</summary>
        public void Update(ITouchSource source)
        {
            for (int i = 0; i < ButtonCount; i++)
            {
                pressed[i] = false;
                clicked[i] = false;
            }
            LookDeltaPixels = Vector2.zero;
            PinchDeltaPixels = 0f;
            for (int i = 0; i < MaxFingers; i++)
            {
                slotSeen[i] = false;
                slotEnding[i] = false;
                slotDelta[i] = Vector2.zero;
            }

            // 停用的控件先松开：整体停用，或者单个按钮被停用
            for (int slot = 0; slot < MaxFingers; slot++)
            {
                if (!slotUsed[slot] || slotOwner[slot] == Owner.Ignored) continue;
                bool buttonOff = slotOwner[slot] == Owner.Button && !buttonEnabled[slotButton[slot]];
                if (!Enabled || buttonOff) Disown(slot);
            }

            Vector2 screen = source.ScreenSize;
            int count = source.Count;
            for (int i = 0; i < count; i++)
            {
                TouchPoint point = source.Get(i);
                int slot = FindSlot(point.Id);
                if (slot < 0)
                {
                    // 没见过的手指：已经是抬起的就不用管；否则不论报的是 Began 还是 Held 都当作刚按下
                    if (point.Phase == TouchPointPhase.Ended) continue;
                    slot = AllocateSlot();
                    if (slot < 0) continue;
                    slotUsed[slot] = true;
                    slotFinger[slot] = point.Id;
                    slotPosition[slot] = point.Position;
                    slotButton[slot] = -1;
                    slotLookAllowed[slot] = false;
                    slotOwner[slot] = Enabled ? Claim(slot, point.Position, source, screen) : Owner.Ignored;
                }
                slotSeen[slot] = true;
                slotDelta[slot] = point.Position - slotPosition[slot];
                slotPosition[slot] = point.Position;
                if (point.Phase == TouchPointPhase.Ended) slotEnding[slot] = true;
            }

            // 数据源里突然不见了的手指（没报 Ended）按抬起处理
            for (int slot = 0; slot < MaxFingers; slot++)
                if (slotUsed[slot] && !slotSeen[slot]) slotEnding[slot] = true;

            UpdateStick();
            UpdateCamera();

            // 抬起的手指：结算点击，释放
            for (int slot = 0; slot < MaxFingers; slot++)
            {
                if (!slotUsed[slot] || !slotEnding[slot]) continue;
                if (slotOwner[slot] == Owner.Button)
                {
                    int button = slotButton[slot];
                    // 只有数据源明确报了抬起、并且抬起时还在按钮上，才算一次点击
                    if (slotSeen[slot] && HitsButton(button, slotPosition[slot])) clicked[button] = true;
                }
                if (slot == pinchSlotA || slot == pinchSlotB)
                {
                    // 捏合的一根手指走了：下次凑齐两根时重新起算（哪怕新手指正好占了同一个槽位）
                    pinchSlotA = -1;
                    pinchSlotB = -1;
                    pinchDistance = -1f;
                }
                Disown(slot);
                slotUsed[slot] = false;
            }
        }

        Owner Claim(int slot, Vector2 position, ITouchSource source, Vector2 screen)
        {
            for (int button = 0; button < ButtonCount; button++)
            {
                if (!buttonEnabled[button] || !HitsButton(button, position)) continue;
                if (buttonSlot[button] >= 0) return Owner.Ignored;
                buttonSlot[button] = slot;
                slotButton[slot] = button;
                held[button] = true;
                pressed[button] = true;
                return Owner.Button;
            }

            if (StickGrabRadius > 0f && (position - StickCenter).magnitude <= StickGrabRadius)
            {
                if (stickSlot >= 0) return Owner.Ignored;
                ActiveStickCenter = StickCenter;
                stickSlot = slot;
                return Owner.Stick;
            }

            if (source.IsOverUI(position)) return Owner.Ignored;

            if (stickSlot < 0 && FloatingStickBounds.width > 0f && FloatingStickBounds.height > 0f && FloatingStickBounds.Contains(position))
            {
                float pad = Mathf.Min(StickRadius * 0.45f, Mathf.Min(FloatingStickBounds.width, FloatingStickBounds.height) * 0.3f);
                ActiveStickCenter = new Vector2(
                    Mathf.Clamp(position.x, FloatingStickBounds.xMin + pad, FloatingStickBounds.xMax - pad),
                    Mathf.Clamp(position.y, FloatingStickBounds.yMin + pad, FloatingStickBounds.yMax - pad));
                stickSlot = slot;
                return Owner.Stick;
            }

            slotLookAllowed[slot] = position.x >= screen.x * 0.5f;
            return Owner.Camera;
        }

        /// <summary>手指不再拥有它的控件（控件松开），手指本身之后不管。</summary>
        void Disown(int slot)
        {
            if (slotOwner[slot] == Owner.Button)
            {
                int button = slotButton[slot];
                if (button >= 0 && buttonSlot[button] == slot)
                {
                    buttonSlot[button] = -1;
                    held[button] = false;
                }
                slotButton[slot] = -1;
            }
            else if (slotOwner[slot] == Owner.Stick)
            {
                if (stickSlot == slot) stickSlot = -1;
            }
            slotOwner[slot] = Owner.Ignored;
        }

        bool HitsButton(int button, Vector2 position)
        {
            Rect rect = buttonRects[button];
            if (rect.width <= 0f || rect.height <= 0f) return false;
            float radius = Mathf.Max(rect.width, rect.height) * 0.5f * ButtonHitSlop;
            return (position - rect.center).sqrMagnitude <= radius * radius;
        }

        void UpdateStick()
        {
            if (stickSlot < 0)
            {
                ActiveStickCenter = StickCenter;
                Move = Vector2.zero;
                StickKnobOffset = Vector2.zero;
                return;
            }

            Vector2 offset = slotPosition[stickSlot] - ActiveStickCenter;
            float radius = Mathf.Max(1f, StickRadius);
            float length = offset.magnitude;
            if (length > radius)
            {
                offset = offset * (radius / length);
                length = radius;
            }
            StickKnobOffset = offset;

            float deadZone = Mathf.Clamp(StickDeadZone, 0f, 0.9f);
            float pushed = length / radius;
            if (pushed <= deadZone || length <= 0f)
            {
                Move = Vector2.zero;
                return;
            }
            float strength = (pushed - deadZone) / (1f - deadZone);
            Move = offset * (strength / length);
        }

        void UpdateCamera()
        {
            int first = -1, second = -1, cameraFingers = 0;
            for (int slot = 0; slot < MaxFingers; slot++)
            {
                if (!slotUsed[slot] || slotOwner[slot] != Owner.Camera) continue;
                if (cameraFingers == 0) first = slot;
                else if (cameraFingers == 1) second = slot;
                cameraFingers++;
            }

            if (cameraFingers >= 2)
            {
                float distance = (slotPosition[first] - slotPosition[second]).magnitude;
                // 换了一对手指就重新起算，不产生跳变
                if (pinchSlotA == first && pinchSlotB == second && pinchDistance >= 0f) PinchDeltaPixels = distance - pinchDistance;
                pinchSlotA = first;
                pinchSlotB = second;
                pinchDistance = distance;
                return;
            }

            pinchSlotA = -1;
            pinchSlotB = -1;
            pinchDistance = -1f;
            if (cameraFingers == 1 && slotLookAllowed[first]) LookDeltaPixels = slotDelta[first];
        }

        int FindSlot(int fingerId)
        {
            for (int slot = 0; slot < MaxFingers; slot++)
                if (slotUsed[slot] && slotFinger[slot] == fingerId) return slot;
            return -1;
        }

        int AllocateSlot()
        {
            for (int slot = 0; slot < MaxFingers; slot++)
                if (!slotUsed[slot]) return slot;
            return -1;
        }
    }
}
