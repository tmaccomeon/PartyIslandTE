using System;
using LobbySync.Kcp;
using LobbySync.WebSockets;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>一次会话里传输层要用到的全部参数。</summary>
    public sealed class PartyTransportSettings
    {
        public PartyTransport Kind = PartyTransport.Kcp;
        public MemoryNetwork Memory;
        public KcpTransportConfig Kcp = new KcpTransportConfig();
        public WebSocketTransportConfig WebSocket = new WebSocketTransportConfig();
    }

    /// <summary>一档画质的全部参数（0 流畅、1 均衡、2 精致）。</summary>
    public sealed class QualityTier
    {
        public string Name;
        public ShadowQuality Shadows;
        public ShadowResolution ShadowResolution;
        public float ShadowDistance;
        public int AntiAliasing;
        public int MaxParticles;
        public bool PostProcessing;
        public int TargetFrameRate;

        public void Apply()
        {
            QualitySettings.shadows = Shadows;
            QualitySettings.shadowResolution = ShadowResolution;
            QualitySettings.shadowDistance = ShadowDistance;
            QualitySettings.antiAliasing = AntiAliasing;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFrameRate;
        }
    }

    /// <summary>这个平台的三档画质和默认档。</summary>
    public interface IQualityProfile
    {
        int DefaultTier { get; }
        QualityTier GetTier(int tier);
    }

    /// <summary>桌面的三档（阴影和抗锯齿保持桌面高配，不限帧率）。</summary>
    public sealed class DesktopQualityProfile : IQualityProfile
    {
        static readonly QualityTier[] Tiers =
        {
            new QualityTier { Name = "流畅", Shadows = ShadowQuality.Disable, ShadowResolution = ShadowResolution.Medium, ShadowDistance = 45f, AntiAliasing = 0, MaxParticles = 120, PostProcessing = false, TargetFrameRate = -1 },
            new QualityTier { Name = "均衡", Shadows = ShadowQuality.HardOnly, ShadowResolution = ShadowResolution.Medium, ShadowDistance = 45f, AntiAliasing = 2, MaxParticles = 250, PostProcessing = false, TargetFrameRate = -1 },
            new QualityTier { Name = "精致", Shadows = ShadowQuality.All, ShadowResolution = ShadowResolution.High, ShadowDistance = 70f, AntiAliasing = 4, MaxParticles = 400, PostProcessing = true, TargetFrameRate = -1 }
        };

        public int DefaultTier => 2;
        public QualityTier GetTier(int tier) => Tiers[Mathf.Clamp(tier, 0, Tiers.Length - 1)];
    }

    /// <summary>移动端和 WebGL 的三档：阴影更省、粒子上限更低、限制帧率。</summary>
    public sealed class MobileQualityProfile : IQualityProfile
    {
        static readonly QualityTier[] Tiers =
        {
            new QualityTier { Name = "流畅", Shadows = ShadowQuality.Disable, ShadowResolution = ShadowResolution.Low, ShadowDistance = 0f, AntiAliasing = 0, MaxParticles = 60, PostProcessing = false, TargetFrameRate = 30 },
            new QualityTier { Name = "均衡", Shadows = ShadowQuality.HardOnly, ShadowResolution = ShadowResolution.Low, ShadowDistance = 30f, AntiAliasing = 0, MaxParticles = 150, PostProcessing = false, TargetFrameRate = 60 },
            new QualityTier { Name = "精致", Shadows = ShadowQuality.HardOnly, ShadowResolution = ShadowResolution.Medium, ShadowDistance = 45f, AntiAliasing = 2, MaxParticles = 250, PostProcessing = true, TargetFrameRate = 60 }
        };

        readonly int defaultTier;
        public MobileQualityProfile(int defaultTier) => this.defaultTier = Mathf.Clamp(defaultTier, 0, Tiers.Length - 1);
        public int DefaultTier => defaultTier;
        public QualityTier GetTier(int tier) => Tiers[Mathf.Clamp(tier, 0, Tiers.Length - 1)];
    }

    /// <summary>资源从哪来，对应 YooAsset 的 EPlayMode。</summary>
    public enum PartyAssetDelivery
    {
        EditorSimulate,
        Offline,
        Host,
        WebPlay
    }

    /// <summary>这个平台的资源下发策略。</summary>
    public interface IAssetDeliveryProfile
    {
        PartyAssetDelivery DefaultDelivery { get; }
        bool Supports(PartyAssetDelivery delivery);
    }

    public sealed class AssetDeliveryProfile : IAssetDeliveryProfile
    {
        readonly PartyAssetDelivery[] supported;
        public AssetDeliveryProfile(PartyAssetDelivery defaultDelivery, params PartyAssetDelivery[] supported)
        {
            DefaultDelivery = defaultDelivery;
            this.supported = supported;
        }
        public PartyAssetDelivery DefaultDelivery { get; }
        public bool Supports(PartyAssetDelivery delivery)
        {
            if (delivery == DefaultDelivery) return true;
            for (int i = 0; i < supported.Length; i++)
                if (supported[i] == delivery) return true;
            return false;
        }
    }

    /// <summary>
    /// 平台差异的统一抽象：输入设备、触屏控件开关、网络传输、画质、资源下发策略与字体。
    /// 当前实例由 PlatformProfiles.Current 给出。
    /// </summary>
    public interface IPlatformProfile
    {
        string Name { get; }
        bool UseTouchControls { get; }
        IPartyInput CreateInput();
        PartyInputSource CreateInputSource();
        PartyTransport[] SupportedTransports { get; }
        IClientTransport CreateClientTransport(PartyTransportSettings settings);
        IServerTransport CreateServerTransport(PartyTransportSettings settings);
        bool CanHostLocalServer { get; }
        IQualityProfile Quality { get; }
        IAssetDeliveryProfile Assets { get; }
        int DefaultQuality { get; }
        Font CreateUIFont();
        WeatherQuality GetWeatherQuality(int qualityLevel);
    }

    /// <summary>桌面平台（Windows/Mac/Linux，也支持 --touch 模拟触屏调试）。</summary>
    public sealed class DesktopPlatformProfile : IPlatformProfile
    {
        static readonly PartyTransport[] Transports = { PartyTransport.Kcp, PartyTransport.WebSocket, PartyTransport.Memory };
        static readonly string[] Fonts = { "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Source Han Sans SC", "SimHei", "Arial Unicode MS", "Arial" };

        readonly bool forceTouch, simulateMouse;

        public DesktopPlatformProfile(bool forceTouch = false, bool simulateMouse = true, string name = null)
        {
            this.forceTouch = forceTouch;
            this.simulateMouse = simulateMouse;
            Name = name ?? (forceTouch ? "Desktop (Touch)" : "Desktop");
            Quality = forceTouch ? (IQualityProfile)new MobileQualityProfile(1) : new DesktopQualityProfile();
            Assets = Application.isEditor
                ? new AssetDeliveryProfile(PartyAssetDelivery.EditorSimulate, PartyAssetDelivery.Offline, PartyAssetDelivery.Host)
                : new AssetDeliveryProfile(PartyAssetDelivery.Offline, PartyAssetDelivery.Host);
        }

        public string Name { get; }
        public bool UseTouchControls => forceTouch;
        public IQualityProfile Quality { get; }
        public IAssetDeliveryProfile Assets { get; }
        public int DefaultQuality => Quality.DefaultTier;
        public bool CanHostLocalServer => true;
        public PartyTransport[] SupportedTransports => Transports;

        public IPartyInput CreateInput() =>
            forceTouch ? (IPartyInput)new TouchInput(new UnityTouchSource(simulateMouse)) : new KeyboardMouseInput();

        public PartyInputSource CreateInputSource() => new PartyInputAdapter(CreateInput());

        public IClientTransport CreateClientTransport(PartyTransportSettings settings)
        {
            switch (settings.Kind)
            {
                case PartyTransport.Memory: return settings.Memory.CreateClient();
                case PartyTransport.WebSocket: return new WebSocketClientTransport(settings.WebSocket);
                default: return new KcpClientTransport(settings.Kcp);
            }
        }

        public IServerTransport CreateServerTransport(PartyTransportSettings settings)
        {
            if (settings.Kind == PartyTransport.Memory) return settings.Memory.CreateServer();
            return new CompositeServerTransport()
                .Add(new KcpServerTransport(settings.Kcp), 0, "KCP")
                .Add(new WebSocketServerTransport(settings.WebSocket), 0, "WebSocket");
        }

        public Font CreateUIFont()
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(Fonts, 32);
            if (osFont != null) return osFont;
            return PartyGame.Catalog != null ? PartyGame.Catalog.uiFont : null;
        }
        public WeatherQuality GetWeatherQuality(int qualityLevel) => WeatherLooks.Quality(qualityLevel);
    }

    /// <summary>移动平台（Android / iOS）：默认触屏、不可本地开服、降档画质。</summary>
    public sealed class MobilePlatformProfile : IPlatformProfile
    {
        static readonly PartyTransport[] Transports = { PartyTransport.Kcp, PartyTransport.WebSocket, PartyTransport.Memory };
        static readonly string[] Fonts = { "Noto Sans CJK SC", "Noto Sans SC", "Droid Sans Fallback", "Roboto", "Arial" };

        public MobilePlatformProfile()
        {
            int tier = SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize < 4000 ? 0 : 1;
            Quality = new MobileQualityProfile(tier);
            Assets = new AssetDeliveryProfile(PartyAssetDelivery.Host, PartyAssetDelivery.Offline);
        }

        public string Name => "Mobile";
        public bool UseTouchControls => true;
        public IQualityProfile Quality { get; }
        public IAssetDeliveryProfile Assets { get; }
        public int DefaultQuality => Quality.DefaultTier;
        public bool CanHostLocalServer => false;
        public PartyTransport[] SupportedTransports => Transports;

        public IPartyInput CreateInput() => new TouchInput(new UnityTouchSource(false));
        public PartyInputSource CreateInputSource() => new PartyInputAdapter(CreateInput());

        public IClientTransport CreateClientTransport(PartyTransportSettings settings)
        {
            switch (settings.Kind)
            {
                case PartyTransport.Memory: return settings.Memory.CreateClient();
                case PartyTransport.WebSocket: return new WebSocketClientTransport(settings.WebSocket);
                default: return new KcpClientTransport(settings.Kcp);
            }
        }

        public IServerTransport CreateServerTransport(PartyTransportSettings settings)
        {
            if (settings.Kind == PartyTransport.Memory) return settings.Memory.CreateServer();
            throw new NotSupportedException("移动平台不支持在本机启动网络服务端");
        }

        public Font CreateUIFont()
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(Fonts, 32);
            if (osFont != null) return osFont;
            return PartyGame.Catalog != null ? PartyGame.Catalog.uiFont : null;
        }

        public WeatherQuality GetWeatherQuality(int qualityLevel) => WeatherLooks.Quality(Mathf.Min(qualityLevel, 1));
    }

    /// <summary>WebGL 平台：默认 WebSocket，手机浏览器开启触屏控件，降档画质。</summary>
    public sealed class WebGLPlatformProfile : IPlatformProfile
    {
        static readonly PartyTransport[] Transports = { PartyTransport.WebSocket, PartyTransport.Memory };
        static readonly string[] Fonts = { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Arial Unicode MS", "Arial" };

        public WebGLPlatformProfile()
        {
            Quality = new MobileQualityProfile(0);
            Assets = new AssetDeliveryProfile(PartyAssetDelivery.WebPlay);
        }

        public string Name => "WebGL";
        public bool UseTouchControls => Application.isMobilePlatform;
        public IQualityProfile Quality { get; }
        public IAssetDeliveryProfile Assets { get; }
        public int DefaultQuality => Quality.DefaultTier;
        public bool CanHostLocalServer => false;
        public PartyTransport[] SupportedTransports => Transports;

        public IPartyInput CreateInput() =>
            UseTouchControls ? (IPartyInput)new TouchInput(new UnityTouchSource(false)) : new KeyboardMouseInput();

        public PartyInputSource CreateInputSource() => new PartyInputAdapter(CreateInput());

        public IClientTransport CreateClientTransport(PartyTransportSettings settings)
        {
            if (settings.Kind == PartyTransport.Memory) return settings.Memory.CreateClient();
            if (settings.Kind == PartyTransport.WebSocket)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return new WebGLWebSocketClientTransport(settings.WebSocket);
#else
                return new WebSocketClientTransport(settings.WebSocket);
#endif
            }
            throw new NotSupportedException("WebGL 不支持传输方式 " + settings.Kind);
        }

        public IServerTransport CreateServerTransport(PartyTransportSettings settings)
        {
            if (settings.Kind == PartyTransport.Memory) return settings.Memory.CreateServer();
            throw new NotSupportedException("WebGL 不支持在本机启动网络服务端");
        }

        public Font CreateUIFont()
        {
            Font builtin = PartyGame.Catalog != null ? PartyGame.Catalog.uiFont : null;
            return builtin != null ? builtin : Font.CreateDynamicFontFromOSFont(Fonts, 28);
        }

        public WeatherQuality GetWeatherQuality(int qualityLevel)
        {
            WeatherQuality q = WeatherLooks.Quality(Mathf.Min(qualityLevel, 1));
            q.SplashRate = 0f;
            return q;
        }
    }
}
