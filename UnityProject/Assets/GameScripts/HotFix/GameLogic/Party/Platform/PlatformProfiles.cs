using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 平台画像入口：按编译目标或运行时覆盖选出当前平台的实现。
    /// </summary>
    public static class PlatformProfiles
    {
        static IPlatformProfile current;

        /// <summary>调试或测试覆盖（--touch 会设置为桌面触屏模拟画像，退出时清零）。</summary>
        public static IPlatformProfile Override;

        public static IPlatformProfile Current => Override ?? (current ??= Create());

        public static IPlatformProfile DesktopTouch() => new DesktopPlatformProfile(forceTouch: true, simulateMouse: true, name: "Desktop (Touch)");

        static IPlatformProfile Create()
        {
#if UNITY_EDITOR
            if (UnityEngine.Device.SystemInfo.deviceType == DeviceType.Handheld)
                return new DesktopPlatformProfile(forceTouch: true, simulateMouse: true, name: "Editor (Touch)");
            return new DesktopPlatformProfile(forceTouch: false, name: "Editor");
#elif UNITY_WEBGL
            return new WebGLPlatformProfile();
#elif UNITY_ANDROID || UNITY_IOS
            return new MobilePlatformProfile();
#else
            return new DesktopPlatformProfile(forceTouch: false, name: "Windows");
#endif
        }
    }
}
