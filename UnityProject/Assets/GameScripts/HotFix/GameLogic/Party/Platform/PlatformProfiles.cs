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
#else
            switch (Application.platform)
            {
                case RuntimePlatform.WebGLPlayer:
                    return new WebGLPlatformProfile();
                case RuntimePlatform.Android:
                case RuntimePlatform.IPhonePlayer:
                    return new MobilePlatformProfile();
                case RuntimePlatform.WindowsPlayer:
                    return new DesktopPlatformProfile(forceTouch: false, name: "Windows");
                case RuntimePlatform.OSXPlayer:
                    return new DesktopPlatformProfile(forceTouch: false, name: "macOS");
                case RuntimePlatform.LinuxPlayer:
                    return new DesktopPlatformProfile(forceTouch: false, name: "Linux");
                default:
                    return new DesktopPlatformProfile(forceTouch: false, name: Application.platform.ToString());
            }
#endif
        }
    }
}
