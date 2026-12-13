using System;
using System.Collections.Generic;
using System.Text;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>业务通道上的方法号。</summary>
    public static class PartyRpc
    {
        public const ushort Login = 1;
        public const ushort LoginResult = 2;
        public const ushort Chat = 3;
        public const ushort ChatBroadcast = 4;
        public const ushort Roster = 5;
        public const ushort UpdateAppearance = 6;
        public const ushort UpdatePet = 7;
        public const ushort PetRoster = 8;
        public const ushort PetAction = 9;
    }

    [Serializable]
    public sealed class PartyServerOptions
    {
        public int BusinessPort = 7780;
        public int ScenePort = 7781;
        /// <summary>告诉客户端去哪里连场景服。</summary>
        public string AdvertisedSceneHost = "127.0.0.1";
        public int AdvertisedScenePort = 7781;
        /// <summary>入场票签名密钥。示例值，正式项目必须换成自己的。</summary>
        public string TicketSecret = "party-island-demo-secret-change-me";
        public int TicketTtlSeconds = 3600;
        public SyncServerConfig Sync = new SyncServerConfig { MaxPlayersPerLine = 16 };
        public RpcConfig Rpc = new RpcConfig();
        /// <summary>数值配置（来自 party 配置表）。null 时用 PartyConfig.Default。登录时校验它的哈希。</summary>
        public PartyConfig Config;
        /// <summary>一局流程参数（按默认配置生成；加载配置表后由 LoadConfig 重建；--fast-rounds 再覆盖字段）。</summary>
        public PartyRules Rules = new PartyRules();
        /// <summary>锁定天气（WeatherKind 的整数值 0~4，只用于截图）；-1 不锁定。写进世界状态，客户端从快照拿到。</summary>
        public int WeatherLock = -1;
    }

    /// <summary>派对小岛的服务端：业务服（登录、名单、聊天）加场景服（帧同步）。</summary>
    public sealed class PartyServer
    {
        sealed class Account
        {
            public int PlayerId;
            public string Name;
            public int Color, Look;
        }

        readonly PartyServerOptions options;
        readonly HmacTicketAuthority tickets;
        readonly SortedDictionary<int, string> roster = new SortedDictionary<int, string>();
        readonly Dictionary<int, int> looks = new Dictionary<int, int>();
        readonly Dictionary<int, PartyPetInfo> pets = new Dictionary<int, PartyPetInfo>();
        int nextPlayerId = 1;

        public PartyServer(IServerTransport businessTransport, IServerTransport sceneTransport, PartyServerOptions options = null)
        {
            this.options = options ?? new PartyServerOptions();
            PartyConfig config = this.options.Config ?? PartyConfig.Default;
            this.options.Config = config;
            PartyRules rules = this.options.Rules ?? new PartyRules(config);
            this.options.Rules = rules;
            this.options.Sync.TickRate = rules.TickRate;
            ulong configHash = config.ComputeHash();
            tickets = new HmacTicketAuthority(Encoding.UTF8.GetBytes(this.options.TicketSecret));
            Rpc = new RpcServer(businessTransport, this.options.Rpc);
            Sync = new FrameSyncServer<PartyInput>(sceneTransport, () => new PartySim(rules, config) { WeatherLock = this.options.WeatherLock }, new PartyInputCodec(), tickets, this.options.Sync);

            Rpc.On(PartyRpc.Login, (session, args) =>
            {
                string name = Clean(args.ReadString(), 12);
                int color = args.ReadInt(), look = args.ReadInt();
                ulong clientConfigHash = args.ReadULong();
                if (clientConfigHash != configHash)
                {
                    // 配置表哈希不一致：两边数值不同，进来也会不同步，直接拒掉
                    session.Call(PartyRpc.LoginResult, w =>
                    {
                        w.WriteInt(-1);
                        w.WriteString("");
                        w.WriteString("");
                        w.WriteInt(0);
                    });
                    return;
                }
                var account = session.UserData as Account;
                if (account == null)
                {
                    account = new Account { PlayerId = nextPlayerId++, Name = name.Length > 0 ? name : "玩家" + (nextPlayerId - 1) };
                    account.Color = color >= 0 && color < 8 ? color : (account.PlayerId - 1) % 8;
                    account.Look = look >= 0 && look < PartyLook.Count ? look : account.PlayerId % PartyLook.Count;
                    looks[account.PlayerId] = account.Color * 16 + account.Look;
                    session.UserData = account;
                    roster[account.PlayerId] = account.Name;
                }
                string ticket = tickets.Issue(account.PlayerId, this.options.TicketTtlSeconds);
                session.Call(PartyRpc.LoginResult, w =>
                {
                    w.WriteInt(account.PlayerId);
                    w.WriteString(ticket);
                    w.WriteString(this.options.AdvertisedSceneHost);
                    w.WriteInt(this.options.AdvertisedScenePort);
                });
                BroadcastRoster();
                BroadcastPets();
            });

            Rpc.On(PartyRpc.Chat, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                string text = Clean(args.ReadString(), 60);
                if (text.Length == 0) return;
                ChatCount++;
                foreach (RpcSession other in Rpc.Sessions)
                {
                    if (other.UserData == null) continue;
                    other.Call(PartyRpc.ChatBroadcast, w =>
                    {
                        w.WriteInt(account.PlayerId);
                        w.WriteString(text);
                    });
                }
            });

            Rpc.OnSessionClosed = session =>
            {
                if (session.UserData is Account account && roster.Remove(account.PlayerId))
                {
                    pets.Remove(account.PlayerId);
                    BroadcastRoster();
                    BroadcastPets();
                }
            };

            Rpc.On(PartyRpc.UpdateAppearance, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                int packed = PartyLook.SanitizePacked(args.ReadInt());
                account.Color = PartyLook.GetColor(packed);
                account.Look = PartyLook.GetOutfit(packed);
                looks[account.PlayerId] = packed;
                BroadcastRoster();
            });

            Rpc.On(PartyRpc.UpdatePet, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                int kind = PartyPet.ClampKind(args.ReadInt());
                int color = PartyPet.ClampColor(args.ReadInt());
                string petName = PartyPet.SanitizeName(args.ReadString(), kind);
                if (kind == 0) pets.Remove(account.PlayerId);
                else pets[account.PlayerId] = new PartyPetInfo { Kind = kind, Color = color, Name = petName };
                BroadcastPets();
            });

            Rpc.On(PartyRpc.PetAction, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                int action = PartyPet.ClampAction(args.ReadInt());
                foreach (RpcSession other in Rpc.Sessions)
                {
                    if (other.UserData == null) continue;
                    other.Call(PartyRpc.PetAction, w =>
                    {
                        w.WriteInt(account.PlayerId);
                        w.WriteInt(action);
                    });
                }
            });
        }

        public RpcServer Rpc { get; }
        public FrameSyncServer<PartyInput> Sync { get; }
        public int ChatCount { get; private set; }
        public int OnlineCount => roster.Count;
        public int MaxPlayers => options.Sync.MaxPlayersPerLine;
        public int BusinessPort => options.BusinessPort;

        static string Clean(string text, int max)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < text.Length && sb.Length < max; i++)
                if (!char.IsControl(text[i])) sb.Append(text[i]);
            return sb.ToString().Trim();
        }

        void BroadcastRoster()
        {
            foreach (RpcSession session in Rpc.Sessions)
            {
                if (session.UserData == null) continue;
                session.Call(PartyRpc.Roster, w =>
                {
                    w.WriteInt(roster.Count);
                    foreach (KeyValuePair<int, string> pair in roster)
                    {
                        w.WriteInt(pair.Key);
                        w.WriteString(pair.Value);
                        w.WriteInt(looks.TryGetValue(pair.Key, out int packed) ? packed : 0);
                    }
                });
            }
        }

        void BroadcastPets()
        {
            foreach (RpcSession session in Rpc.Sessions)
            {
                if (session.UserData == null) continue;
                session.Call(PartyRpc.PetRoster, w =>
                {
                    w.WriteInt(pets.Count);
                    foreach (KeyValuePair<int, PartyPetInfo> pair in pets)
                    {
                        w.WriteInt(pair.Key);
                        w.WriteInt(pair.Value.Kind);
                        w.WriteInt(pair.Value.Color);
                        w.WriteString(pair.Value.Name ?? "");
                    }
                });
            }
        }

        public void Start()
        {
            Rpc.Start(options.BusinessPort);
            try { Sync.Start(options.ScenePort); }
            catch
            {
                Rpc.Stop();
                throw;
            }
        }

        public void Update(double deltaSeconds)
        {
            Rpc.Update(deltaSeconds);
            Sync.Update(deltaSeconds);
        }

        public void Stop()
        {
            Rpc.Stop();
            Sync.Stop();
        }
    }

    /// <summary>派对小岛的客户端：先连业务服登录拿票，再拿着票连场景服；名单和聊天走业务通道。</summary>
    public sealed class PartyClient
    {
        readonly string playerName;
        string connectedBusinessHost;
        bool loginSent;

        public PartyClient(IClientTransport businessTransport, IClientTransport sceneTransport, string playerName,
            PartyRules rules = null, SyncClientConfig syncConfig = null, RpcConfig rpcConfig = null, PartyConfig config = null)
        {
            this.playerName = playerName;
            Sim = new PartySim(rules, config);
            Rpc = new RpcClient(businessTransport, rpcConfig);
            Sync = new FrameSyncClient<PartyInput>(sceneTransport, Sim, new PartyInputCodec(), syncConfig);

            Rpc.OnConnected = () =>
            {
                if (loginSent) return;
                loginSent = true;
                Rpc.Session.Call(PartyRpc.Login, w =>
                {
                    w.WriteString(this.playerName);
                    w.WriteInt(PreferredColor);
                    w.WriteInt(PreferredLook);
                    w.WriteULong(Sim.Config.ComputeHash());
                });
            };
            Rpc.On(PartyRpc.LoginResult, (session, args) =>
            {
                PlayerId = args.ReadInt();
                string ticket = args.ReadString();
                string host = args.ReadString();
                int port = args.ReadInt();
                if (PlayerId < 0)
                {
                    OnLoginRejected?.Invoke("配置版本和服务器不一致，请更新到同一个版本");
                    return;
                }
                if (PreferredAppearance >= 0 && PartyLook.HasCustom(PreferredAppearance))
                    SendAppearance(PreferredAppearance);
                if (PreferredPetKind > 0)
                    SendPet(PreferredPetKind, PreferredPetColor, PreferredPetName);
                Sync.Connect(ResolveSceneHost(host, connectedBusinessHost, SceneHostOverride), ScenePortOverride > 0 ? ScenePortOverride : port, ticket);
            });
            Rpc.On(PartyRpc.Roster, (session, args) =>
            {
                var before = new HashSet<int>(Names.Keys);
                Names.Clear();
                Looks.Clear();
                int count = args.ReadInt();
                for (int i = 0; i < count; i++)
                {
                    int id = args.ReadInt();
                    Names[id] = args.ReadString();
                    Looks[id] = args.ReadInt();
                    if (rosterReady && !before.Contains(id)) OnPlayerListChanged?.Invoke(id, Names[id], true);
                }
                foreach (int id in before)
                    if (!Names.ContainsKey(id)) OnPlayerListChanged?.Invoke(id, "", false);
                rosterReady = true;
                OnRoster?.Invoke();
            });
            Rpc.On(PartyRpc.ChatBroadcast, (session, args) =>
            {
                int from = args.ReadInt();
                string text = args.ReadString();
                ChatReceived++;
                OnChat?.Invoke(from, text);
            });
            Rpc.On(PartyRpc.PetRoster, (session, args) =>
            {
                Pets.Clear();
                int count = args.ReadInt();
                for (int i = 0; i < count; i++)
                {
                    int id = args.ReadInt();
                    int kind = PartyPet.ClampKind(args.ReadInt());
                    int color = PartyPet.ClampColor(args.ReadInt());
                    string petName = PartyPet.SanitizeName(args.ReadString(), kind);
                    if (kind > 0) Pets[id] = new PartyPetInfo { Kind = kind, Color = color, Name = petName };
                }
                OnPetsUpdated?.Invoke();
            });
            Rpc.On(PartyRpc.PetAction, (session, args) =>
            {
                int id = args.ReadInt();
                int action = PartyPet.ClampAction(args.ReadInt());
                OnPetAction?.Invoke(id, action);
            });
        }

        public PartySim Sim { get; }
        public RpcClient Rpc { get; }
        public FrameSyncClient<PartyInput> Sync { get; }
        public int PlayerId { get; private set; } = -1;
        public string PlayerName => playerName;
        /// <summary>玩家号到名字的对照表，由业务服下发。</summary>
        public Dictionary<int, string> Names { get; } = new Dictionary<int, string>();
        /// <summary>玩家号到外观的对照表（颜色编号 × 16 + 造型编号），由业务服下发。</summary>
        public Dictionary<int, int> Looks { get; } = new Dictionary<int, int>();
        public Dictionary<int, PartyPetInfo> Pets { get; } = new Dictionary<int, PartyPetInfo>();
        /// <summary>登录时想要的颜色（0~7）和造型（0~4）；-1 表示让服务器按玩家号分配。连接前设置。</summary>
        public int PreferredColor = -1, PreferredLook = -1, PreferredAppearance = -1;
        public int PreferredPetKind, PreferredPetColor;
        public string PreferredPetName = "";
        /// <summary>有人加入或离开（玩家号、名字、是否加入）。第一次收到名单时不触发。</summary>
        public Action<int, string, bool> OnPlayerListChanged;
        bool rosterReady;
        public int ColorOf(int playerId) => Looks.TryGetValue(playerId, out int packed) ? PartyLook.GetColor(packed) : (playerId - 1 + 8000) % 8;
        public int LookOf(int playerId) => Looks.TryGetValue(playerId, out int packed) ? PartyLook.GetOutfit(packed) : (playerId + 5000) % PartyLook.Count;
        public int AppearanceOf(int playerId) => Looks.TryGetValue(playerId, out int packed) ? packed : (ColorOf(playerId) * 16 + LookOf(playerId));
        public PartyPetInfo PetOf(int playerId) => Pets.TryGetValue(playerId, out PartyPetInfo info) ? info : default;
        public int ChatReceived { get; private set; }
        public Action<int, string> OnChat;
        public Action OnRoster;
        public Action OnPetsUpdated;
        public Action<int, int> OnPetAction;
        /// <summary>登录被服务端拒绝（目前是配置哈希不一致）；参数是给玩家看的提示。</summary>
        public Action<string> OnLoginRejected;
        /// <summary>调试用：不用服务器告知的场景服地址，改连指定地址（例如弱网模拟器）。</summary>
        public string SceneHostOverride;
        public int ScenePortOverride;

        public string NameOf(int playerId) => Names.TryGetValue(playerId, out string name) ? name : "玩家" + playerId;

        public static string ResolveSceneHost(string advertisedHost, string businessHost, string overrideHost = null)
        {
            if (!string.IsNullOrEmpty(overrideHost)) return overrideHost;
            bool isLoopback = string.IsNullOrEmpty(advertisedHost)
                || advertisedHost == "127.0.0.1"
                || advertisedHost == "localhost"
                || advertisedHost == "::1"
                || advertisedHost == "0.0.0.0";
            if (isLoopback && !string.IsNullOrEmpty(businessHost)) return businessHost;
            return string.IsNullOrEmpty(advertisedHost) ? "127.0.0.1" : advertisedHost;
        }

        public void Start(string businessHost, int businessPort)
        {
            connectedBusinessHost = businessHost;
            Rpc.Connect(businessHost, businessPort);
        }

        public void SendChat(string text) => Rpc.Session.Call(PartyRpc.Chat, w => w.WriteString(text));

        /// <summary>局内实时换装：发送打包后的外观编码到业务服并广播给全房在线玩家。</summary>
        public void SendAppearance(int packed)
        {
            int sanitized = PartyLook.SanitizePacked(packed);
            if (PlayerId >= 0) Looks[PlayerId] = sanitized;
            if (PlayerId >= 0 && Rpc.Session != null)
                Rpc.Session.Call(PartyRpc.UpdateAppearance, w => w.WriteInt(sanitized));
        }

        /// <summary>领养、改名、切换项圈颜色或让萌宠回小屋休息：广播给房间内所有玩家。</summary>
        public void SendPet(int kind, int color, string name)
        {
            int k = PartyPet.ClampKind(kind);
            int c = PartyPet.ClampColor(color);
            string cleanName = PartyPet.SanitizeName(name, k);
            if (PlayerId >= 0)
            {
                if (k == 0) Pets.Remove(PlayerId);
                else Pets[PlayerId] = new PartyPetInfo { Kind = k, Color = c, Name = cleanName };
            }
            if (PlayerId >= 0 && Rpc.Session != null)
            {
                Rpc.Session.Call(PartyRpc.UpdatePet, w =>
                {
                    w.WriteInt(k);
                    w.WriteInt(c);
                    w.WriteString(cleanName ?? "");
                });
            }
        }

        /// <summary>和萌宠互动（摸摸头/喂零食/转圈圈）：广播给房间内其他玩家播放爱心特效。</summary>
        public void SendPetAction(int actionKind)
        {
            int action = PartyPet.ClampAction(actionKind);
            if (PlayerId >= 0 && Rpc.Session != null)
                Rpc.Session.Call(PartyRpc.PetAction, w => w.WriteInt(action));
        }

        public void Update(double deltaSeconds)
        {
            Rpc.Update(deltaSeconds);
            Sync.Update(deltaSeconds);
        }

        public void Stop()
        {
            Sync.Disconnect();
            Rpc.Disconnect();
        }
    }
}
