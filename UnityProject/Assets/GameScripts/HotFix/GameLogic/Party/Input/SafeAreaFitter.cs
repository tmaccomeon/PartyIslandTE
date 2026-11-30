using System;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 把所在的 RectTransform 收进屏幕安全区（避开刘海、挖孔、圆角、底部横条）：
    /// 按 Screen.safeArea 设锚点，偏移清零。屏幕旋转、分辨率变化、安全区变化时自动重算。
    ///
    /// 前提：父节点铺满整个屏幕（窗口根节点就是）。热更程序集里的脚本存不进 Prefab，
    /// 所以和 PartyButtonFx 一样在运行时 AddComponent。
    ///
    /// 不要和 UIModule.ApplyScreenSafeRect 同时用：那个是把整个 UIRoot 缩进安全区，两个一起用会缩两次。
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        /// <summary>
        /// 测试和截图用：不为空时用它代替 Screen.safeArea（返回屏幕像素矩形）。
        /// 例如模拟横屏刘海：() => new Rect(Screen.width * 0.054f, Screen.height * 0.056f, Screen.width * 0.892f, Screen.height * 0.944f)
        /// </summary>
        public static Func<Rect> SafeAreaOverride;

        /// <summary>四条边各自要不要避让。比如全屏底图只想避开左右，可以关掉上下。</summary>
        public bool FitLeft = true, FitRight = true, FitTop = true, FitBottom = true;

        /// <summary>锚点刚被改过（依赖布局的地方可以借此重排）。</summary>
        public event Action Changed;

        RectTransform rect;
        Rect lastSafeArea;
        int lastWidth, lastHeight;
        ScreenOrientation lastOrientation;
        bool applied;

        void OnEnable()
        {
            rect = transform as RectTransform;
            applied = false;
            Refresh();
        }

        void Update()
        {
            Refresh();
        }

        /// <summary>检查屏幕有没有变，变了就重算锚点。每帧调用的开销只是几次比较。</summary>
        public void Refresh()
        {
            if (rect == null) return;
            Rect safeArea = SafeAreaOverride != null ? SafeAreaOverride() : Screen.safeArea;
            int width = Screen.width, height = Screen.height;
            ScreenOrientation orientation = Screen.orientation;
            if (applied && safeArea == lastSafeArea && width == lastWidth && height == lastHeight && orientation == lastOrientation) return;

            applied = true;
            lastSafeArea = safeArea;
            lastWidth = width;
            lastHeight = height;
            lastOrientation = orientation;

            TouchMetrics.SafeAnchors(safeArea, width, height, out Vector2 anchorMin, out Vector2 anchorMax);
            if (!FitLeft) anchorMin.x = 0f;
            if (!FitBottom) anchorMin.y = 0f;
            if (!FitRight) anchorMax.x = 1f;
            if (!FitTop) anchorMax.y = 1f;

            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Changed?.Invoke();
        }
    }
}
