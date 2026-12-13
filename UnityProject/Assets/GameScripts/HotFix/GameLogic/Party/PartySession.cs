using System;
using System.Collections.Generic;
using GameLogic;
using LobbySync.Kcp;
using LobbySync.WebSockets;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    public enum PartyTransport
    {
        /// <summary>真实网络（KCP 可靠 UDP）。</summary>
        Kcp,
        /// <summary>真实网络（WebSocket TCP）。</summary>
        WebSocket,
        /// <summary>进程内假网络，不占端口。</summary>
        Memory
    }

    /// <summary>
    /// 会话：本机服务端（可选）+ 机器人 + 本地客户端。
    /// 第一个开的当主机；后开的检测到端口占用就加入已在跑的那个。
    /// 默认端口 7800/7801（存档版用 7780/7781，互不干扰）。
    /// </summary>
    public sealed class PartySession
    {
        sealed class BotPeer
        {
            public PartyClient Client;
            public PartyBot Brain;
        }

        public PartyTransport transport = PartyTransport.Kcp;
        public bool startLocalServer = true;
        public string serverHost = "127.0.0.1";
        [Range(0, 12)] public int botCount = 7;
        public bool autoPilot;
        public PartyServerOptions serverOptions = new PartyServerOptions();
        public SyncClientConfig clientConfig = new SyncClientConfig();
        public KcpTransportConfig kcpConfig = new KcpTransportConfig();
        public WebSocketTransportConfig webSocketConfig = new WebSocketTransportConfig();

        static readonly string[] BotNames = { "圆圆", "滚滚", "豆豆", "团子", "泡泡", "糯米", "年糕", "汤圆", "布丁", "果冻", "麻薯", "芋圆" };

        readonly List<BotPeer> bots = new List<BotPeer>();
        MemoryNetwork memoryNetwork;
        PartyBot autoPilotBrain;
        IPlatformProfile platform => PlatformProfiles.Current;

        public PartyServer Server { get; private set; }
        public PartyClient LocalClient { get; private set; }
        public int BotCount => bots.Count;
        public PartyClient GetBotClient(int index) => bots[index].Client;
        public bool JoinedExisting { get; private set; }
        public bool JoinedLanRoom { get; private set; }
        public string InstanceId { get; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string LocalLanIp { get; private set; } = "";
        public string ServerHost => serverHost;
        public bool IsHostingLan => Server != null && transport == PartyTransport.Kcp;
        public Action<int, int, int, int> OnEnvironmentSynced;
        public Action<int, int, string> OnHomeLayoutSynced;
        public Action<int, int, int, int, int, int, int> OnWorldActionSynced;
        public PartyLanScanner LanScanner { get; private set; }
        PartyLanBeacon lanBeacon;
        bool initialBotCountCaptured;
        int initialBotCount = 7;
        bool cliConnectRequested;
        public bool CliConnectRequested => cliConnectRequested;
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject androidMulticastLock;
#endif
        /// <summary>本进程使用的数值配置（从 GameConfig party 表读的；加载失败退回 PartyConfig.Default）。</summary>
        public PartyConfig Config { get; private set; } = PartyConfig.Default;
        bool fastRounds;

        public PartySession()
        {
            serverOptions.BusinessPort = 7800;
            serverOptions.ScenePort = 7801;
            serverOptions.AdvertisedScenePort = 7801;
        }

        /// <summary>从 GameConfig party 表构建数值配置；服务端的规则和本进程所有客户端都用它。</summary>
        public PartyConfig LoadConfig()
        {
            try
            {
                Config = PartyConfigLoader.FromTables(ConfigSystem.Instance.Tables);
                Debug.Log("[PartyIsland] 数值配置已从 party 表加载，哈希 " + Config.ComputeHash().ToString("x16"));
            }
            catch (System.Exception e)
            {
                Config = PartyConfig.Default;
                Debug.LogWarning("[PartyIsland] party 配置表加载失败，退回内置默认值：" + e.Message);
            }
            serverOptions.Config = Config;
            serverOptions.Rules = new PartyRules(Config);
            if (fastRounds) ApplyFastRounds(serverOptions.Rules);
            return Config;
        }

        static void ApplyFastRounds(PartyRules rules)
        {
            rules.IdleCooldownTicks = 60;
            rules.CountdownTicks = 120;
            rules.PlayTicks = 450;
        }

        /// <summary>命令行里和网络/规则选项有关的部分：--connect/--port/--bots/--autopilot/--transport/--memory/--fast-rounds/--weather。</summary>
        public void ApplyCommandLine(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                bool hasValue = i + 1 < args.Length;
                if (args[i] == "--connect" && hasValue)
                {
                    startLocalServer = false;
                    serverHost = args[i + 1];
                    cliConnectRequested = true;
                    JoinedLanRoom = serverHost != "127.0.0.1" && serverHost != "localhost";
                }
                else if (args[i] == "--port" && hasValue)
                {
                    serverOptions.BusinessPort = int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                    serverOptions.ScenePort = serverOptions.BusinessPort + 1;
                    serverOptions.AdvertisedScenePort = serverOptions.ScenePort;
                }
                else if (args[i] == "--bots" && hasValue) botCount = Mathf.Clamp(int.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture), 0, 12);
                else if (args[i] == "--autopilot") autoPilot = true;
                else if (args[i] == "--memory") transport = PartyTransport.Memory;
                else if (args[i] == "--transport" && hasValue)
                {
                    string v = args[i + 1].ToLowerInvariant();
                    if (v == "ws" || v == "websocket") transport = PartyTransport.WebSocket;
                    else if (v == "local" || v == "memory") transport = PartyTransport.Memory;
                    else transport = PartyTransport.Kcp;
                }
                else if (args[i] == "--weather" && hasValue && int.TryParse(args[i + 1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int weather))
                {
                    serverOptions.WeatherLock = weather >= 0 && weather < PartyWeather.KindCount ? weather : -1;
                }
                else if (args[i] == "--fast-rounds")
                {
                    fastRounds = true;
                    ApplyFastRounds(serverOptions.Rules);
                }
            }
            EnsureSupportedTransport();
        }

        void EnsureSupportedTransport()
        {
            PartyTransport[] supported = platform.SupportedTransports;
            if (supported == null || supported.Length == 0) return;
            for (int i = 0; i < supported.Length; i++)
                if (supported[i] == transport) return;
            Debug.LogWarning("[PartyIsland] 当前平台不支持传输 " + transport + "，回落到 " + supported[0]);
            transport = supported[0];
        }

        static bool IsPortFree(int port)
        {
            try
            {
                using (var probe = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetworkV6, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp))
                {
                    probe.DualMode = true;
                    probe.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.IPv6Any, port));
                }
                return true;
            }
            catch (System.NotSupportedException)
            {
                try
                {
                    using (var probe = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp))
                        probe.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, port));
                    return true;
                }
                catch (System.Net.Sockets.SocketException) { return false; }
            }
            catch (System.Net.Sockets.SocketException) { return false; }
        }

        PartyTransportSettings CurrentTransportSettings() => new PartyTransportSettings
        {
            Kind = transport,
            Memory = memoryNetwork,
            Kcp = kcpConfig,
            WebSocket = webSocketConfig
        };

        /// <summary>起服务端（可选）和机器人。</summary>
        public void Start()
        {
            if (!initialBotCountCaptured)
            {
                initialBotCount = botCount;
                initialBotCountCaptured = true;
            }
            LoadConfig();
            EnsureSupportedTransport();
            LocalLanIp = transport == PartyTransport.Memory ? "" : PartyLanDiscovery.GetPrimaryLanIPv4();
            if (startLocalServer && !platform.CanHostLocalServer && transport != PartyTransport.Memory)
            {
                Debug.LogWarning("[PartyIsland] 当前平台无法监听真实网络端口，单机改用进程内假网络");
                transport = PartyTransport.Memory;
            }
            if (transport == PartyTransport.Memory) memoryNetwork = new MemoryNetwork { DefaultLatencyMs = 25 };
            if (startLocalServer && transport != PartyTransport.Memory && !IsPortFree(serverOptions.BusinessPort))
            {
                // 本机已经有一个派对小岛在运行：不再另起服务端和机器人，直接加入它，这样多开就在同一个世界里
                startLocalServer = false;
                serverHost = "127.0.0.1";
                botCount = 0;
                JoinedExisting = true;
                Debug.Log("[PartyIsland] 本机端口 " + serverOptions.BusinessPort + " 已有服务端，作为第二个客户端加入");
            }
            if (startLocalServer && (platform.CanHostLocalServer || transport == PartyTransport.Memory))
            {
                try
                {
                    Server = new PartyServer(CreateServerTransport(), CreateServerTransport(), serverOptions);
                    Server.Start();
                    Server.HostPlayerId = -1;
                }
                catch (System.Net.Sockets.SocketException e)
                {
                    if (transport != PartyTransport.Memory)
                    {
                        try { Server?.Stop(); } catch { }
                        Debug.LogWarning("[PartyIsland] 启动组合服务端监听失败（" + e.Message + "），退回仅开 KCP");
                        Server = new PartyServer(new KcpServerTransport(kcpConfig), new KcpServerTransport(kcpConfig), serverOptions);
                        Server.Start();
                        Server.HostPlayerId = -1;
                    }
                    else throw;
                }
            }

            for (int i = 0; i < botCount; i++)
            {
                var peer = new BotPeer { Client = CreateClient(BotNames[i % BotNames.Length]), Brain = new PartyBot(i + 1) };
                peer.Client.Start(serverHost, serverOptions.BusinessPort);
                bots.Add(peer);
            }
        }

        IServerTransport CreateServerTransport() => platform.CreateServerTransport(CurrentTransportSettings());
        IClientTransport CreateClientTransport() => platform.CreateClientTransport(CurrentTransportSettings());

        PartyClient CreateClient(string playerName) =>
            new PartyClient(CreateClientTransport(), CreateClientTransport(), playerName, serverOptions.Rules, clientConfig, null, serverOptions.Config);

        /// <summary>登录：创建本地客户端，接好网络事件转发到 INetEvent。</summary>
        public PartyClient Login(string playerName, int color, int look)
        {
            if (LocalClient != null) return LocalClient;
            LocalClient = CreateClient(playerName);
            LocalClient.PreferredColor = color;
            LocalClient.PreferredLook = look;
            if (PartySettings.CustomAppearance >= 0 && PartyLook.HasCustom(PartySettings.CustomAppearance))
                LocalClient.PreferredAppearance = PartySettings.CustomAppearance;
            LocalClient.PreferredPetKind = PartySettings.PetKind;
            LocalClient.PreferredPetColor = PartySettings.PetColor;
            LocalClient.PreferredPetName = PartySettings.PetName;

            PartyClient local = LocalClient;
            local.OnLoggedIn = playerId =>
            {
                if (Server != null)
                {
                    Server.HostPlayerId = playerId;
                    local.SendHomeLayout(PartySettings.Home.Serialize());
                }
            };
            local.OnEnvironmentChanged = (fromId, weather, time) =>
            {
                PartyWeatherSource.ServerWeatherOverride = weather;
                PartyWeatherSource.TimeOverride = time;
                PartyWeatherSource.LocalWeatherOverride = -2;
                PartyWeatherSource.HasServerEnvironment = true;
                OnEnvironmentSynced?.Invoke(fromId, local.PlayerId, weather, time);
            };
            local.OnHomeLayoutChanged = (fromId, raw) => OnHomeLayoutSynced?.Invoke(fromId, local.PlayerId, raw);
            local.OnWorldAction = (fromId, actionKind, param, xmm, ymm, zmm) => OnWorldActionSynced?.Invoke(fromId, local.PlayerId, actionKind, param, xmm, ymm, zmm);
            local.OnChat = (from, text) =>
            {
                GameEvent.Get<INetEvent>()?.OnChatReceived(from, local.NameOf(from), text, local.ColorOf(from));
            };
            local.OnPlayerListChanged = (id, name, joined) =>
            {
                if (id != local.PlayerId)
                {
                    if (joined) GameEvent.Get<INetEvent>()?.OnPlayerJoined(name);
                    else GameEvent.Get<INetEvent>()?.OnPlayerLeft();
                }
            };
            local.OnLoginRejected = msg =>
            {
                GameEvent.Get<INetEvent>()?.OnJoinRejected(msg);
            };
            local.Sync.OnRejected = reason =>
            {
                string why = reason == SyncRejectReason.ServerFull ? "小岛已经满员了，过一会儿再来吧" :
                    (reason == SyncRejectReason.VersionMismatch ? "版本和服务器不一致，请更新到同一个版本" :
                    (reason == SyncRejectReason.ReplacedByNewLogin ? "这个账号在别处登录了" : "进不去小岛：入场凭证无效"));
                GameEvent.Get<INetEvent>()?.OnJoinRejected(why);
            };
            local.Sync.OnFrameApplied += frame =>
            {
                if (frame % 600 == 0)
                    Debug.Log("[PartyIsland] " + local.PlayerName + " 第 " + frame + " 帧 哈希 " + local.Sync.World.ComputeHash().ToString("x16") + " 场景内 " +
                              local.Sync.World.PlayerCount + " 人，已打完 " + local.Sim.RoundsCompleted + " 局");
            };
            LocalClient.Start(serverHost, serverOptions.BusinessPort);
            if (autoPilot) autoPilotBrain = new PartyBot(97);
            return LocalClient;
        }

        /// <summary>读取本地输入。typing 时不动角色；有机器人驾驶时交给机器人。</summary>
        public PartyInput ReadLocalInput(PartyInputSource inputSource, System.Func<PartyInput> inputOverride, bool typing)
        {
            if (inputOverride != null) return inputOverride();
            if (autoPilotBrain != null) return autoPilotBrain.Think(LocalClient.Sim, LocalClient.PlayerId);
            return inputSource.Read(typing);
        }

        public bool HasAutoPilot => autoPilotBrain != null;

        void AcquireMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (androidMulticastLock != null) return;
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null) return;
                    using (var appContext = activity.Call<AndroidJavaObject>("getApplicationContext"))
                    using (var wifi = appContext?.Call<AndroidJavaObject>("getSystemService", "wifi"))
                    {
                        if (wifi == null) return;
                        androidMulticastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "PartyIslandLan");
                        if (androidMulticastLock != null)
                        {
                            androidMulticastLock.Call("setReferenceCounted", false);
                            androidMulticastLock.Call("acquire");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PartyIsland] 获取 Wi-Fi 多播锁失败（仍可手动输入 IP 加入）：" + e.Message);
            }
#endif
        }

        void ReleaseMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (androidMulticastLock != null)
                {
                    androidMulticastLock.Call("release");
                    androidMulticastLock.Dispose();
                    androidMulticastLock = null;
                }
            }
            catch
            {
                androidMulticastLock = null;
            }
#endif
        }

        /// <summary>在登录界面开启同 Wi-Fi 自动搜房。</summary>
        public void StartLanDiscovery()
        {
            if (transport == PartyTransport.Memory) return;
            LocalLanIp = PartyLanDiscovery.GetPrimaryLanIPv4();
            AcquireMulticastLock();
            if (LanScanner == null) LanScanner = new PartyLanScanner(PartyLanDiscovery.DefaultDiscoveryPort, InstanceId);
            else LanScanner.Start();
        }

        /// <summary>停止自动搜房。</summary>
        public void StopLanDiscovery()
        {
            LanScanner?.Dispose();
            LanScanner = null;
            if (lanBeacon == null) ReleaseMulticastLock();
        }

        /// <summary>房主进入小岛后向同 Wi-Fi 广播房间存在。</summary>
        public void StartLanBroadcast(string hostName)
        {
            if (!IsHostingLan) return;
            LocalLanIp = PartyLanDiscovery.GetPrimaryLanIPv4();
            AcquireMulticastLock();
            if (lanBeacon == null) lanBeacon = new PartyLanBeacon(PartyLanDiscovery.DefaultDiscoveryPort);
            string hashHex = Config != null ? Config.ComputeHash().ToString("x16") : "";
            string tag = platform.UseTouchControls ? "手机" : "PC";
            lanBeacon.Configure(InstanceId, hostName, serverOptions.BusinessPort, serverOptions.Sync.MaxPlayersPerLine, hashHex, tag);
            lanBeacon.SendNow(Math.Max(1, Server.OnlineCount));
        }

        /// <summary>停掉当前本地房间/预览机器人，切换到指定局域网房主的远端 IP 准备登录。</summary>
        public void SwitchToRemoteClient(string host, int port)
        {
            Stop();
            startLocalServer = false;
            botCount = 0;
            JoinedExisting = false;
            JoinedLanRoom = true;
            transport = PartyTransport.Kcp;
            serverHost = string.IsNullOrEmpty(host) ? "127.0.0.1" : host.Trim();
            int validPort = port > 0 && port <= 65535 ? port : 7800;
            serverOptions.BusinessPort = validPort;
            serverOptions.ScenePort = validPort + 1;
            serverOptions.AdvertisedScenePort = serverOptions.ScenePort;
            LoadConfig();
            LocalLanIp = PartyLanDiscovery.GetPrimaryLanIPv4();
            PartySettings.LastLanHost = validPort == 7800 ? serverHost : serverHost + ":" + validPort;
            PartySettings.Save();
        }

        /// <summary>断线/超时返回登录后恢复默认本地建房状态并重新开启搜房。</summary>
        public void RestartAsLocalHost()
        {
            Stop();
            startLocalServer = true;
            serverHost = "127.0.0.1";
            serverOptions.BusinessPort = 7800;
            serverOptions.ScenePort = 7801;
            serverOptions.AdvertisedScenePort = 7801;
            botCount = initialBotCountCaptured ? initialBotCount : 7;
            JoinedExisting = false;
            JoinedLanRoom = false;
            cliConnectRequested = false;
            transport = PartyTransport.Kcp;
            autoPilotBrain = null;
            Start();
            StartLanDiscovery();
        }

        /// <summary>每帧泵服务端、机器人和本地客户端。</summary>
        public void Update(double dt)
        {
            memoryNetwork?.AdvanceSeconds(dt);
            Server?.Update(dt);
            LanScanner?.Update(dt);
            if (lanBeacon != null && Server != null) lanBeacon.Update(dt, Math.Max(1, Server.OnlineCount));
            for (int i = 0; i < bots.Count; i++)
            {
                PartyClient client = bots[i].Client;
                if (client.Sync.State == SyncClientState.Running) client.Sync.SetLocalInput(bots[i].Brain.Think(client.Sim, client.PlayerId));
                client.Update(dt);
            }
            LocalClient?.Update(dt);
        }

        public void Stop()
        {
            lanBeacon?.Dispose();
            lanBeacon = null;
            LanScanner?.Dispose();
            LanScanner = null;
            ReleaseMulticastLock();
            LocalClient?.Stop();
            LocalClient = null;
            for (int i = 0; i < bots.Count; i++) bots[i].Client.Stop();
            bots.Clear();
            Server?.Stop();
            Server = null;
        }
    }
}
