using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>局域网广播发现的房间信息。</summary>
    public sealed class PartyLanRoomInfo
    {
        public string InstanceId;
        public string HostIp;
        public string HostName;
        public int BusinessPort;
        public int PlayerCount;
        public int MaxPlayers;
        public string ConfigHashHex;
        public string PlatformTag;
        public double LastSeenSeconds;
    }

    /// <summary>
    /// 同局域网（Wi-Fi）UDP 自动发现协议与局域网 IP 工具：纯 C#，零外部依赖，支持 PC 与 Android。
    /// 协议格式：PILAN1|instanceId|hostName|port|playerCount|maxPlayers|configHashHex|platformTag
    /// </summary>
    public static class PartyLanDiscovery
    {
        public const int DefaultDiscoveryPort = 7809;
        public const string PacketMagic = "PILAN1";

        static readonly string[] IgnoredAdapterKeywords =
        {
            "vethernet", "wsl", "hyper-v", "vmware", "virtualbox", "vbox",
            "loopback", "tailscale", "zerotier", "clash", "mihomo", "tunnel", "tun0", "tap-", "npcap", "bluetooth"
        };

        public static string SanitizeField(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(Math.Min(s.Length, maxLen));
            for (int i = 0; i < s.Length && sb.Length < maxLen; i++)
            {
                char ch = s[i];
                if (ch == '|' || ch == '\r' || ch == '\n' || char.IsControl(ch)) continue;
                sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        public static byte[] EncodeBeacon(string instanceId, string hostName, int businessPort, int playerCount, int maxPlayers, string configHashHex, string platformTag)
        {
            string id = SanitizeField(instanceId, 16);
            string name = SanitizeField(hostName, 16);
            if (string.IsNullOrEmpty(name)) name = "派对小岛";
            string hash = SanitizeField(configHashHex, 16);
            string tag = SanitizeField(platformTag, 8);
            string payload = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}",
                PacketMagic, id, name, businessPort, Math.Max(0, playerCount), Math.Max(1, maxPlayers), hash, tag);
            return Encoding.UTF8.GetBytes(payload);
        }

        public static bool TryDecodeBeacon(byte[] data, int length, string senderIp, out PartyLanRoomInfo info)
        {
            info = null;
            if (data == null || length <= 0 || length > 512) return false;
            string text;
            try { text = Encoding.UTF8.GetString(data, 0, length); }
            catch { return false; }

            string[] parts = text.Split('|');
            if (parts.Length < 8 || !string.Equals(parts[0], PacketMagic, StringComparison.Ordinal)) return false;

            if (!int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535) return false;
            if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) || count < 0) count = 1;
            if (!int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int maxPlayers) || maxPlayers < 1) maxPlayers = 16;

            string ip = SanitizeField(senderIp, 48);
            if (string.IsNullOrEmpty(ip)) return false;

            info = new PartyLanRoomInfo
            {
                InstanceId = SanitizeField(parts[1], 16),
                HostIp = ip,
                HostName = string.IsNullOrEmpty(SanitizeField(parts[2], 16)) ? "派对小岛" : SanitizeField(parts[2], 16),
                BusinessPort = port,
                PlayerCount = count,
                MaxPlayers = maxPlayers,
                ConfigHashHex = SanitizeField(parts[6], 16),
                PlatformTag = SanitizeField(parts[7], 8)
            };
            return true;
        }

        public static IPAddress ComputeSubnetBroadcast(IPAddress ip, IPAddress mask)
        {
            if (ip == null || mask == null || ip.AddressFamily != AddressFamily.InterNetwork || mask.AddressFamily != AddressFamily.InterNetwork)
                return null;
            byte[] ipBytes = ip.GetAddressBytes();
            byte[] maskBytes = mask.GetAddressBytes();
            byte[] bcast = new byte[4];
            for (int i = 0; i < 4; i++)
                bcast[i] = (byte)(ipBytes[i] | (maskBytes[i] ^ 0xFF));
            return new IPAddress(bcast);
        }

        static bool IsVirtualAdapter(string name, string desc)
        {
            string combined = ((name ?? "") + " " + (desc ?? "")).ToLowerInvariant();
            for (int i = 0; i < IgnoredAdapterKeywords.Length; i++)
                if (combined.Contains(IgnoredAdapterKeywords[i])) return true;
            return false;
        }

        static bool IsPrivateLanIPv4(IPAddress ip)
        {
            if (ip == null || ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) return false;
            byte[] b = ip.GetAddressBytes();
            if (b[0] == 10) return true;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            if (b[0] == 192 && b[1] == 168) return true;
            return false;
        }

        static IPAddress ProbeOutboundIPv4(string targetHost)
        {
            try
            {
                using (var sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    sock.Connect(targetHost, 65530);
                    if (sock.LocalEndPoint is IPEndPoint ep && ep.Address != null && !IPAddress.IsLoopback(ep.Address))
                        return ep.Address;
                }
            }
            catch { }
            return null;
        }

        /// <summary>获取本机最可能是当前 Wi-Fi / 局域网网卡的 IPv4 地址（获取不到返回空串）。</summary>
        public static string GetPrimaryLanIPv4()
        {
            IPAddress probed = ProbeOutboundIPv4("8.8.8.8") ?? ProbeOutboundIPv4("192.168.1.1") ?? ProbeOutboundIPv4("10.0.0.1");
            if (probed != null && IsPrivateLanIPv4(probed)) return probed.ToString();

            IPAddress fallbackPrivate = null;
            IPAddress fallbackOther = null;
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic == null || nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    if (IsVirtualAdapter(nic.Name, nic.Description)) continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null) continue;
                    UnicastIPAddressInformationCollection addrs = props.UnicastAddresses;
                    for (int j = 0; j < addrs.Count; j++)
                    {
                        IPAddress addr = addrs[j].Address;
                        if (addr == null || addr.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr)) continue;
                        if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && IsPrivateLanIPv4(addr))
                            return addr.ToString();
                        if (fallbackPrivate == null && IsPrivateLanIPv4(addr)) fallbackPrivate = addr;
                        else if (fallbackOther == null) fallbackOther = addr;
                    }
                }
            }
            catch { }

            if (fallbackPrivate != null) return fallbackPrivate.ToString();
            if (probed != null) return probed.ToString();
            if (fallbackOther != null) return fallbackOther.ToString();
            return "";
        }

        /// <summary>收集当前所有活跃 LAN 网卡的子网广播地址与全局 255.255.255.255。</summary>
        public static List<IPAddress> GetBroadcastTargets()
        {
            var result = new List<IPAddress>();
            var seen = new HashSet<string>();

            void Add(IPAddress addr)
            {
                if (addr == null) return;
                string key = addr.ToString();
                if (seen.Add(key)) result.Add(addr);
            }

            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic == null || nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    if (IsVirtualAdapter(nic.Name, nic.Description)) continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null) continue;
                    UnicastIPAddressInformationCollection addrs = props.UnicastAddresses;
                    for (int j = 0; j < addrs.Count; j++)
                    {
                        IPAddress addr = addrs[j].Address;
                        if (addr == null || addr.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr)) continue;
                        IPAddress mask = addrs[j].IPv4Mask;
                        if (mask != null && mask.AddressFamily == AddressFamily.InterNetwork)
                            Add(ComputeSubnetBroadcast(addr, mask));
                        else
                        {
                            byte[] b = addr.GetAddressBytes();
                            Add(new IPAddress(new[] { b[0], b[1], b[2], (byte)255 }));
                        }
                    }
                }
            }
            catch { }

            string primary = GetPrimaryLanIPv4();
            if (!string.IsNullOrEmpty(primary) && IPAddress.TryParse(primary, out IPAddress pAddr))
            {
                byte[] b = pAddr.GetAddressBytes();
                Add(new IPAddress(new[] { b[0], b[1], b[2], (byte)255 }));
            }

            Add(IPAddress.Broadcast);
            return result;
        }

        /// <summary>解析手动输入的 "IP" 或 "IP:端口"（自动清理空格与全角冒号）。</summary>
        public static bool TryParseHostPort(string input, int defaultPort, out string host, out int port)
        {
            host = "";
            port = defaultPort > 0 && defaultPort <= 65535 ? defaultPort : 7800;
            if (string.IsNullOrWhiteSpace(input)) return false;

            string trimmed = input.Trim().Replace('：', ':').Replace('。', '.');
            int colon = trimmed.LastIndexOf(':');
            if (colon > 0 && colon < trimmed.Length - 1)
            {
                string portPart = trimmed.Substring(colon + 1).Trim();
                if (!int.TryParse(portPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedPort) || parsedPort < 1 || parsedPort > 65535)
                    return false;
                port = parsedPort;
                trimmed = trimmed.Substring(0, colon).Trim();
            }
            if (string.IsNullOrEmpty(trimmed) || trimmed.IndexOf(' ') >= 0) return false;
            host = trimmed;
            return true;
        }
    }

    /// <summary>房主广播器：按固定间隔向同 Wi-Fi 子网广播房间心跳。</summary>
    public sealed class PartyLanBeacon : IDisposable
    {
        readonly int discoveryPort;
        Socket socket;
        List<IPAddress> targets = new List<IPAddress>();
        double refreshTargetsTimer;
        double sendTimer;
        bool configured;
        string instanceId = "";
        string hostName = "派对小岛";
        int businessPort = 7800;
        int maxPlayers = 16;
        string configHashHex = "";
        string platformTag = "PC";

        public PartyLanBeacon(int discoveryPort = PartyLanDiscovery.DefaultDiscoveryPort)
        {
            this.discoveryPort = discoveryPort;
        }

        public void Configure(string instanceId, string hostName, int businessPort, int maxPlayers, string configHashHex, string platformTag)
        {
            this.instanceId = instanceId ?? "";
            this.hostName = hostName ?? "派对小岛";
            this.businessPort = businessPort;
            this.maxPlayers = Math.Max(1, maxPlayers);
            this.configHashHex = configHashHex ?? "";
            this.platformTag = platformTag ?? "PC";
            configured = true;
            sendTimer = 0.0;
            EnsureSocket();
        }

        void EnsureSocket()
        {
            if (socket != null) return;
            try
            {
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.EnableBroadcast = true;
                socket.Blocking = false;
                targets = PartyLanDiscovery.GetBroadcastTargets();
                refreshTargetsTimer = 15.0;
            }
            catch
            {
                Stop();
            }
        }

        public void Update(double dt, int playerCount)
        {
            if (!configured) return;
            refreshTargetsTimer -= dt;
            if (refreshTargetsTimer <= 0.0 || targets.Count == 0)
            {
                targets = PartyLanDiscovery.GetBroadcastTargets();
                refreshTargetsTimer = 15.0;
            }
            sendTimer -= dt;
            if (sendTimer <= 0.0)
            {
                sendTimer = 1.0;
                SendNow(playerCount);
            }
        }

        public void SendNow(int playerCount, IEnumerable<IPAddress> extraTargets = null)
        {
            if (!configured) return;
            EnsureSocket();
            if (socket == null) return;
            byte[] bytes = PartyLanDiscovery.EncodeBeacon(instanceId, hostName, businessPort, playerCount, maxPlayers, configHashHex, platformTag);
            if (extraTargets != null)
            {
                foreach (IPAddress ip in extraTargets)
                    TrySend(ip, bytes);
                return;
            }
            for (int i = 0; i < targets.Count; i++)
                TrySend(targets[i], bytes);
        }

        void TrySend(IPAddress target, byte[] bytes)
        {
            if (target == null || socket == null) return;
            try { socket.SendTo(bytes, new IPEndPoint(target, discoveryPort)); }
            catch { }
        }

        public void Stop()
        {
            try { socket?.Close(); } catch { }
            socket = null;
            configured = false;
        }

        public void Dispose() => Stop();
    }

    /// <summary>局域网房间扫描器：主线程非阻塞 Poll 读取 UDP 广播并维护活跃房间列表。</summary>
    public sealed class PartyLanScanner : IDisposable
    {
        readonly int discoveryPort;
        readonly List<PartyLanRoomInfo> rooms = new List<PartyLanRoomInfo>();
        readonly byte[] recvBuffer = new byte[1024];
        Socket socket;
        double clock;
        bool active;

        public PartyLanScanner(int discoveryPort = PartyLanDiscovery.DefaultDiscoveryPort, string ignoreInstanceId = null)
        {
            this.discoveryPort = discoveryPort;
            IgnoreInstanceId = ignoreInstanceId ?? "";
            Start();
        }

        public string IgnoreInstanceId { get; }
        public IReadOnlyList<PartyLanRoomInfo> Rooms => rooms;
        public bool Dirty { get; private set; }
        public void ClearDirty() => Dirty = false;

        public bool Bound => socket != null;

        public void Start()
        {
            if (active && socket != null) return;
            active = true;
            try
            {
                socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                socket.EnableBroadcast = true;
                socket.Blocking = false;
                socket.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
            }
            catch
            {
                // 若 7809 已被同机另一个开着的窗口绑定占用，静默降级（仍支持手动输 IP；单开手机/PC 均正常绑定）
                try { socket?.Close(); } catch { }
                socket = null;
            }
        }

        public void Update(double dt)
        {
            if (!active) return;
            clock += Math.Max(0.0, dt);

            if (socket != null)
            {
                EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                int maxReads = 32;
                try
                {
                    while (maxReads-- > 0 && socket.Poll(0, SelectMode.SelectRead))
                    {
                        int n = socket.ReceiveFrom(recvBuffer, ref remote);
                        if (n <= 0) continue;
                        string senderIp = remote is IPEndPoint ep ? ep.Address.ToString() : "";
                        if (!PartyLanDiscovery.TryDecodeBeacon(recvBuffer, n, senderIp, out PartyLanRoomInfo info)) continue;
                        if (!string.IsNullOrEmpty(IgnoreInstanceId) && string.Equals(info.InstanceId, IgnoreInstanceId, StringComparison.Ordinal))
                            continue;
                        UpsertRoom(info);
                    }
                }
                catch { }
            }

            for (int i = rooms.Count - 1; i >= 0; i--)
            {
                if (clock - rooms[i].LastSeenSeconds > 4.5)
                {
                    rooms.RemoveAt(i);
                    Dirty = true;
                }
            }
        }

        void UpsertRoom(PartyLanRoomInfo info)
        {
            info.LastSeenSeconds = clock;
            for (int i = 0; i < rooms.Count; i++)
            {
                PartyLanRoomInfo cur = rooms[i];
                if ((string.IsNullOrEmpty(info.InstanceId) ? cur.HostIp == info.HostIp : cur.InstanceId == info.InstanceId)
                    && cur.BusinessPort == info.BusinessPort)
                {
                    bool changed = cur.HostName != info.HostName || cur.PlayerCount != info.PlayerCount || cur.HostIp != info.HostIp;
                    rooms[i] = info;
                    if (changed) Dirty = true;
                    return;
                }
            }
            rooms.Add(info);
            Dirty = true;
        }

        /// <summary>供截图模式预览多房间列表时注入演示条目。</summary>
        public void InjectMockRoomForShot(PartyLanRoomInfo room)
        {
            if (room == null) return;
            UpsertRoom(room);
        }

        public void Stop()
        {
            active = false;
            try { socket?.Close(); } catch { }
            socket = null;
            if (rooms.Count > 0)
            {
                rooms.Clear();
                Dirty = true;
            }
        }

        public void Dispose() => Stop();
    }
}
