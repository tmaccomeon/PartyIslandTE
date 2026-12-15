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
        public const ushort SetEnvironment = 10;
        public const ushort EnvironmentBroadcast = 11;
        public const ushort UpdatePlayerPose = 12;
        public const ushort PlayerPoseRoster = 13;
        public const ushort SyncHomeLayout = 14;
        public const ushort HomeLayoutBroadcast = 15;
        public const ushort WorldAction = 16;
        public const ushort WorldActionBroadcast = 17;
        public const ushort VehicleState = 18;
        public const ushort VehicleStateBroadcast = 19;
        public const ushort VehicleImpact = 20;
        public const ushort VehicleImpactBroadcast = 21;
    }

    public static class PartyPlayerPoseKind
    {
        public const int None = 0;
        public const int Sit = 1;
        public const int Sleep = 2;
        public const int BalloonRide = 3;
        public const int Driving = 4;
    }

    public struct PartyPlayerPose
    {
        public int Kind;
        public int Xmm;
        public int Ymm;
        public int Zmm;
        public int YawDeg10;
        public int FloorYmm;
        public int SeatUid;
    }

    public static class PartyWorldActionKind
    {
        public const int ShopToy = 1;
        public const int PropFx = 2;
        public const int LampSet = 3;
        public const int PianoFinish = 4;
        public const int SprintRaceStart = 10;
        public const int SprintRaceFinish = 11;
        public const int CarHorn = 12;
    }

    public struct PartyVehicleSyncPacket
    {
        public int PlayerId;
        public int VehicleIndex;
        public int PosXmm, PosYmm, PosZmm;
        public short PitchDeg10, YawDeg10, RollDeg10;
        public short VelXcm, VelYcm, VelZcm;
        public short YawRateDeg10;
        public short SteerDeg10;
        public byte Flags; // bit 0: Nitro (1), bit 1: Braking (2), bit 2: Drifting (4), bit 3: Grounded (8)

        public void Write(ByteWriter w)
        {
            w.WriteInt(PlayerId);
            w.WriteInt(VehicleIndex);
            w.WriteInt(PosXmm);
            w.WriteInt(PosYmm);
            w.WriteInt(PosZmm);
            w.WriteUShort((ushort)PitchDeg10);
            w.WriteUShort((ushort)YawDeg10);
            w.WriteUShort((ushort)RollDeg10);
            w.WriteUShort((ushort)VelXcm);
            w.WriteUShort((ushort)VelYcm);
            w.WriteUShort((ushort)VelZcm);
            w.WriteUShort((ushort)YawRateDeg10);
            w.WriteUShort((ushort)SteerDeg10);
            w.WriteByte(Flags);
        }

        public static PartyVehicleSyncPacket Read(ByteReader r)
        {
            return new PartyVehicleSyncPacket
            {
                PlayerId = r.ReadInt(),
                VehicleIndex = r.ReadInt(),
                PosXmm = r.ReadInt(),
                PosYmm = r.ReadInt(),
                PosZmm = r.ReadInt(),
                PitchDeg10 = (short)r.ReadUShort(),
                YawDeg10 = (short)r.ReadUShort(),
                RollDeg10 = (short)r.ReadUShort(),
                VelXcm = (short)r.ReadUShort(),
                VelYcm = (short)r.ReadUShort(),
                VelZcm = (short)r.ReadUShort(),
                YawRateDeg10 = (short)r.ReadUShort(),
                SteerDeg10 = (short)r.ReadUShort(),
                Flags = r.ReadByte()
            };
        }
    }

    public struct PartyVehicleImpactPacket
    {
        public int FromPlayerId;
        public int TargetVehicleIndex;
        public short ImpulseXcm, ImpulseYcm, ImpulseZcm;
        public int PointXmm, PointYmm, PointZmm;

        public void Write(ByteWriter w)
        {
            w.WriteInt(FromPlayerId);
            w.WriteInt(TargetVehicleIndex);
            w.WriteUShort((ushort)ImpulseXcm);
            w.WriteUShort((ushort)ImpulseYcm);
            w.WriteUShort((ushort)ImpulseZcm);
            w.WriteInt(PointXmm);
            w.WriteInt(PointYmm);
            w.WriteInt(PointZmm);
        }

        public static PartyVehicleImpactPacket Read(ByteReader r)
        {
            return new PartyVehicleImpactPacket
            {
                FromPlayerId = r.ReadInt(),
                TargetVehicleIndex = r.ReadInt(),
                ImpulseXcm = (short)r.ReadUShort(),
                ImpulseYcm = (short)r.ReadUShort(),
                ImpulseZcm = (short)r.ReadUShort(),
                PointXmm = r.ReadInt(),
                PointYmm = r.ReadInt(),
                PointZmm = r.ReadInt()
            };
        }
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
        readonly Dictionary<int, PartyPlayerPose> poses = new Dictionary<int, PartyPlayerPose>();
        int nextPlayerId = 1;
        int serverWeatherOverride = -2;
        int serverTimeOverride = -1;
        bool environmentConfigured;
        string serverHomeLayout = "";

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
                SendPosesTo(session);
                if (environmentConfigured) SendEnvironmentTo(session);
                if (!string.IsNullOrEmpty(serverHomeLayout)) SendHomeLayoutTo(session);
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
                    poses.Remove(account.PlayerId);
                    BroadcastRoster();
                    BroadcastPets();
                    BroadcastPoses();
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

            Rpc.On(PartyRpc.SetEnvironment, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                if (HostPlayerId < 0 || (HostPlayerId > 0 && account.PlayerId != HostPlayerId)) return;
                int weather = args.ReadInt();
                int time = args.ReadInt();
                SetEnvironmentState(weather, time, account.PlayerId);
            });

            Rpc.On(PartyRpc.UpdatePlayerPose, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                int kind = args.ReadInt();
                int xmm = args.ReadInt();
                int ymm = args.ReadInt();
                int zmm = args.ReadInt();
                int yawDeg10 = args.ReadInt();
                int floorYmm = args.ReadInt();
                int seatUid = args.ReadInt();
                if (kind <= PartyPlayerPoseKind.None || kind > PartyPlayerPoseKind.Driving)
                    poses.Remove(account.PlayerId);
                else
                    poses[account.PlayerId] = new PartyPlayerPose { Kind = kind, Xmm = xmm, Ymm = ymm, Zmm = zmm, YawDeg10 = yawDeg10, FloorYmm = floorYmm, SeatUid = seatUid };
                BroadcastPoses();
            });

            Rpc.On(PartyRpc.SyncHomeLayout, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                string raw = args.ReadString() ?? "";
                if (raw.Length == 0 || raw.Length > 8192 || !raw.StartsWith("v1|", StringComparison.Ordinal)) return;
                serverHomeLayout = raw;
                foreach (RpcSession other in Rpc.Sessions)
                    if (other.UserData != null) SendHomeLayoutTo(other, account.PlayerId);
            });

            Rpc.On(PartyRpc.WorldAction, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                int actionKind = args.ReadInt();
                int param = args.ReadInt();
                int xmm = args.ReadInt();
                int ymm = args.ReadInt();
                int zmm = args.ReadInt();
                foreach (RpcSession other in Rpc.Sessions)
                {
                    if (other.UserData == null) continue;
                    other.Call(PartyRpc.WorldActionBroadcast, w =>
                    {
                        w.WriteInt(account.PlayerId);
                        w.WriteInt(actionKind);
                        w.WriteInt(param);
                        w.WriteInt(xmm);
                        w.WriteInt(ymm);
                        w.WriteInt(zmm);
                    });
                }
            });

            Rpc.On(PartyRpc.VehicleState, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                PartyVehicleSyncPacket pkt = PartyVehicleSyncPacket.Read(args);
                pkt.PlayerId = account.PlayerId;
                pkt.VehicleIndex = ClampInt(pkt.VehicleIndex, 0, 15);
                pkt.PosXmm = ClampInt(pkt.PosXmm, -500000, 500000);
                pkt.PosYmm = ClampInt(pkt.PosYmm, -500000, 500000);
                pkt.PosZmm = ClampInt(pkt.PosZmm, -500000, 500000);
                int floorYmm = poses.TryGetValue(account.PlayerId, out PartyPlayerPose prevPose) && prevPose.Kind == PartyPlayerPoseKind.Driving
                    ? prevPose.FloorYmm
                    : 2000180;
                poses[account.PlayerId] = new PartyPlayerPose
                {
                    Kind = PartyPlayerPoseKind.Driving,
                    Xmm = pkt.PosXmm,
                    Ymm = pkt.PosYmm,
                    Zmm = pkt.PosZmm,
                    YawDeg10 = pkt.YawDeg10,
                    FloorYmm = floorYmm,
                    SeatUid = pkt.VehicleIndex
                };
                foreach (RpcSession other in Rpc.Sessions)
                {
                    if (other == session || other.UserData == null) continue;
                    other.Call(PartyRpc.VehicleStateBroadcast, w => pkt.Write(w), needAck: false);
                }
            });

            Rpc.On(PartyRpc.VehicleImpact, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                PartyVehicleImpactPacket pkt = PartyVehicleImpactPacket.Read(args);
                pkt.FromPlayerId = account.PlayerId;
                pkt.TargetVehicleIndex = ClampInt(pkt.TargetVehicleIndex, 0, 15);
                pkt.ImpulseXcm = (short)ClampInt(pkt.ImpulseXcm, -2500, 2500);
                pkt.ImpulseYcm = (short)ClampInt(pkt.ImpulseYcm, -2500, 2500);
                pkt.ImpulseZcm = (short)ClampInt(pkt.ImpulseZcm, -2500, 2500);
                foreach (RpcSession other in Rpc.Sessions)
                {
                    if (other == session || other.UserData == null) continue;
                    other.Call(PartyRpc.VehicleImpactBroadcast, w => pkt.Write(w));
                }
            });
        }

        public RpcServer Rpc { get; }
        public FrameSyncServer<PartyInput> Sync { get; }
        public int ChatCount { get; private set; }
        public int OnlineCount => roster.Count;
        public int MaxPlayers => options.Sync.MaxPlayersPerLine;
        public int BusinessPort => options.BusinessPort;
        /// <summary>有权限同步全房环境的房主玩家号；0 = 开放，&lt;0 = 未就绪拒绝，&gt;0 = 仅该玩家。</summary>
        public int HostPlayerId { get; set; }
        public int ServerWeatherOverride => serverWeatherOverride;
        public int ServerTimeOverride => serverTimeOverride;
        public bool HasServerEnvironment => environmentConfigured;
        public string ServerHomeLayout => serverHomeLayout;

        void SendPosesTo(RpcSession session)
        {
            if (session == null || session.UserData == null) return;
            session.Call(PartyRpc.PlayerPoseRoster, w =>
            {
                w.WriteInt(poses.Count);
                foreach (KeyValuePair<int, PartyPlayerPose> pair in poses)
                {
                    w.WriteInt(pair.Key);
                    w.WriteInt(pair.Value.Kind);
                    w.WriteInt(pair.Value.Xmm);
                    w.WriteInt(pair.Value.Ymm);
                    w.WriteInt(pair.Value.Zmm);
                    w.WriteInt(pair.Value.YawDeg10);
                    w.WriteInt(pair.Value.FloorYmm);
                    w.WriteInt(pair.Value.SeatUid);
                }
            });
        }

        void BroadcastPoses()
        {
            foreach (RpcSession other in Rpc.Sessions)
                if (other.UserData != null) SendPosesTo(other);
        }

        void SendHomeLayoutTo(RpcSession session, int senderId = 0)
        {
            if (session == null || session.UserData == null || string.IsNullOrEmpty(serverHomeLayout)) return;
            int who = senderId > 0 ? senderId : (HostPlayerId > 0 ? HostPlayerId : 0);
            session.Call(PartyRpc.HomeLayoutBroadcast, w =>
            {
                w.WriteInt(who);
                w.WriteString(serverHomeLayout);
            });
        }

        public void SetEnvironmentState(int weather, int time, int actorPlayerId = 0)
        {
            serverWeatherOverride = weather >= -1 && weather < PartyWeather.KindCount ? weather : -1;
            serverTimeOverride = time >= -1 && time <= 3 ? time : -1;
            environmentConfigured = true;
            BroadcastEnvironment(actorPlayerId > 0 ? actorPlayerId : HostPlayerId);
        }

        void SendEnvironmentTo(RpcSession session, int senderId = 0)
        {
            if (session == null || session.UserData == null) return;
            int who = senderId > 0 ? senderId : (HostPlayerId > 0 ? HostPlayerId : 0);
            session.Call(PartyRpc.EnvironmentBroadcast, w =>
            {
                w.WriteInt(who);
                w.WriteInt(serverWeatherOverride);
                w.WriteInt(serverTimeOverride);
            });
        }

        void BroadcastEnvironment(int senderId)
        {
            foreach (RpcSession other in Rpc.Sessions)
                if (other.UserData != null) SendEnvironmentTo(other, senderId);
        }

        static int ClampInt(int value, int min, int max) => value < min ? min : (value > max ? max : value);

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
                OnLoggedIn?.Invoke(PlayerId);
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
            Rpc.On(PartyRpc.EnvironmentBroadcast, (session, args) =>
            {
                int fromId = args.ReadInt();
                int weather = args.ReadInt();
                int time = args.ReadInt();
                ServerWeatherOverride = weather >= -1 && weather < PartyWeather.KindCount ? weather : -1;
                ServerTimeOverride = time >= -1 && time <= 3 ? time : -1;
                HasServerEnvironment = true;
                OnEnvironmentChanged?.Invoke(fromId, ServerWeatherOverride, ServerTimeOverride);
            });
            Rpc.On(PartyRpc.PlayerPoseRoster, (session, args) =>
            {
                Poses.Clear();
                int count = args.ReadInt();
                for (int i = 0; i < count; i++)
                {
                    int id = args.ReadInt();
                    int kind = args.ReadInt();
                    int xmm = args.ReadInt();
                    int ymm = args.ReadInt();
                    int zmm = args.ReadInt();
                    int yawDeg10 = args.ReadInt();
                    int floorYmm = args.ReadInt();
                    int seatUid = args.ReadInt();
                    if (kind > PartyPlayerPoseKind.None && kind <= PartyPlayerPoseKind.Driving)
                        Poses[id] = new PartyPlayerPose { Kind = kind, Xmm = xmm, Ymm = ymm, Zmm = zmm, YawDeg10 = yawDeg10, FloorYmm = floorYmm, SeatUid = seatUid };
                }
                OnPosesUpdated?.Invoke();
            });
            Rpc.On(PartyRpc.HomeLayoutBroadcast, (session, args) =>
            {
                int fromId = args.ReadInt();
                string raw = args.ReadString() ?? "";
                if (raw.Length > 0 && raw.StartsWith("v1|", StringComparison.Ordinal))
                {
                    ServerHomeLayout = raw;
                    OnHomeLayoutChanged?.Invoke(fromId, raw);
                }
            });
            Rpc.On(PartyRpc.WorldActionBroadcast, (session, args) =>
            {
                int fromId = args.ReadInt();
                int actionKind = args.ReadInt();
                int param = args.ReadInt();
                int xmm = args.ReadInt();
                int ymm = args.ReadInt();
                int zmm = args.ReadInt();
                OnWorldAction?.Invoke(fromId, actionKind, param, xmm, ymm, zmm);
            });
            Rpc.On(PartyRpc.VehicleStateBroadcast, (session, args) =>
            {
                PartyVehicleSyncPacket pkt = PartyVehicleSyncPacket.Read(args);
                OnVehicleState?.Invoke(pkt);
            });
            Rpc.On(PartyRpc.VehicleImpactBroadcast, (session, args) =>
            {
                PartyVehicleImpactPacket pkt = PartyVehicleImpactPacket.Read(args);
                OnVehicleImpact?.Invoke(pkt);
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
        public Dictionary<int, PartyPlayerPose> Poses { get; } = new Dictionary<int, PartyPlayerPose>();
        public string ServerHomeLayout { get; private set; } = "";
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
        public Action<int> OnLoggedIn;
        public Action<int, int, int> OnEnvironmentChanged;
        public Action OnPosesUpdated;
        public Action<int, string> OnHomeLayoutChanged;
        public Action<int, int, int, int, int, int> OnWorldAction;
        public event Action<PartyVehicleSyncPacket> OnVehicleState;
        public event Action<PartyVehicleImpactPacket> OnVehicleImpact;
        public int ServerWeatherOverride { get; private set; } = -2;
        public int ServerTimeOverride { get; private set; } = -1;
        public bool HasServerEnvironment { get; private set; }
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

        /// <summary>房主切换全房天气或时段，广播给所有在线玩家。</summary>
        public void SendEnvironment(int weatherOverride, int timeOverride)
        {
            int wv = weatherOverride >= -1 && weatherOverride < PartyWeather.KindCount ? weatherOverride : -1;
            int tv = timeOverride >= -1 && timeOverride <= 3 ? timeOverride : -1;
            if (PlayerId >= 0 && Rpc.Session != null)
            {
                Rpc.Session.Call(PartyRpc.SetEnvironment, w =>
                {
                    w.WriteInt(wv);
                    w.WriteInt(tv);
                });
            }
        }

        /// <summary>同步玩家表现层姿态（沙发/长椅坐姿、床上卧姿、热气球观景、赛车驾驶），广播给全房所有客户端。</summary>
        public void SendPlayerPose(int kind, int xmm, int ymm, int zmm, int yawDeg10, int floorYmm, int seatUid)
        {
            int clamped = kind > PartyPlayerPoseKind.None && kind <= PartyPlayerPoseKind.Driving ? kind : PartyPlayerPoseKind.None;
            if (PlayerId >= 0)
            {
                if (clamped == PartyPlayerPoseKind.None) Poses.Remove(PlayerId);
                else Poses[PlayerId] = new PartyPlayerPose { Kind = clamped, Xmm = xmm, Ymm = ymm, Zmm = zmm, YawDeg10 = yawDeg10, FloorYmm = floorYmm, SeatUid = seatUid };
            }
            if (PlayerId >= 0 && Rpc.Session != null)
            {
                Rpc.Session.Call(PartyRpc.UpdatePlayerPose, w =>
                {
                    w.WriteInt(clamped);
                    w.WriteInt(xmm);
                    w.WriteInt(ymm);
                    w.WriteInt(zmm);
                    w.WriteInt(yawDeg10);
                    w.WriteInt(floorYmm);
                    w.WriteInt(seatUid);
                });
            }
        }

        /// <summary>同步梦幻家园家具布局和灯光开关状态到全房。</summary>
        public void SendHomeLayout(string serialized)
        {
            if (string.IsNullOrEmpty(serialized) || serialized.Length > 8192 || !serialized.StartsWith("v1|", StringComparison.Ordinal)) return;
            ServerHomeLayout = serialized;
            if (PlayerId >= 0 && Rpc.Session != null)
                Rpc.Session.Call(PartyRpc.SyncHomeLayout, w => w.WriteString(serialized));
        }

        /// <summary>同步手持玩具（如彩虹泡泡机）、场景道具互动特效或彩虹钢琴完成庆祝。</summary>
        public void SendWorldAction(int actionKind, int param, int xmm, int ymm, int zmm)
        {
            if (PlayerId >= 0 && Rpc.Session != null)
            {
                Rpc.Session.Call(PartyRpc.WorldAction, w =>
                {
                    w.WriteInt(actionKind);
                    w.WriteInt(param);
                    w.WriteInt(xmm);
                    w.WriteInt(ymm);
                    w.WriteInt(zmm);
                });
            }
        }

        /// <summary>高频同步 7 号极速赛车岛的车辆位置、姿态、速度与控制状态。</summary>
        public void SendVehicleState(in PartyVehicleSyncPacket pkt)
        {
            if (PlayerId >= 0 && Rpc.Session != null)
            {
                PartyVehicleSyncPacket copy = pkt;
                Rpc.Session.Call(PartyRpc.VehicleState, w => copy.Write(w), needAck: false);
            }
        }

        /// <summary>同步赛车碰撞产生的冲量与接触点，实现联机双车对撞物理反馈。</summary>
        public void SendVehicleImpact(in PartyVehicleImpactPacket pkt)
        {
            if (PlayerId >= 0 && Rpc.Session != null)
            {
                PartyVehicleImpactPacket copy = pkt;
                Rpc.Session.Call(PartyRpc.VehicleImpact, w => copy.Write(w));
            }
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
