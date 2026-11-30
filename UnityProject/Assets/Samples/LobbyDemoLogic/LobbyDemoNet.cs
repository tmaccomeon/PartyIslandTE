using System;
using System.Text;

namespace LobbySync.Samples.LobbyDemo
{
    /// <summary>业务通道上的方法号。你的项目自己定义自己的。</summary>
    public static class LobbyRpc
    {
        public const ushort Login = 1;
        public const ushort LoginResult = 2;
        public const ushort Chat = 3;
        public const ushort ChatBroadcast = 4;
    }

    [Serializable]
    public sealed class LobbyDemoServerOptions
    {
        public int BusinessPort = 7770;
        public int ScenePort = 7771;
        /// <summary>告诉客户端去哪里连场景服。业务服和场景服可以在不同机器上。</summary>
        public string AdvertisedSceneHost = "127.0.0.1";
        public int AdvertisedScenePort = 7771;
        /// <summary>入场票签名密钥。示例值，正式项目必须换成自己的并放在配置里。</summary>
        public string TicketSecret = "lobbysync-demo-secret-change-me!";
        public int TicketTtlSeconds = 3600;
        public SyncServerConfig Sync = new SyncServerConfig();
        public RpcConfig Rpc = new RpcConfig();
    }

    /// <summary>示例服务端：一个业务服（登录、聊天）加一个场景服（帧同步），跑在同一个进程里。</summary>
    public sealed class LobbyDemoServer
    {
        sealed class Account
        {
            public int PlayerId;
            public string Name;
        }

        readonly LobbyDemoServerOptions options;
        readonly HmacTicketAuthority tickets;
        int nextPlayerId = 1;

        public LobbyDemoServer(IServerTransport businessTransport, IServerTransport sceneTransport, LobbyDemoServerOptions options = null)
        {
            this.options = options ?? new LobbyDemoServerOptions();
            tickets = new HmacTicketAuthority(Encoding.UTF8.GetBytes(this.options.TicketSecret));
            Rpc = new RpcServer(businessTransport, this.options.Rpc);
            int tickRate = this.options.Sync.TickRate;
            Sync = new FrameSyncServer<MoveInput>(sceneTransport, () => new LobbySim(tickRate), new MoveInputCodec(), tickets, this.options.Sync);

            Rpc.On(LobbyRpc.Login, (session, args) =>
            {
                string name = args.ReadString();
                if (name.Length > 24) name = name.Substring(0, 24);
                var account = session.UserData as Account;
                if (account == null)
                {
                    account = new Account { PlayerId = nextPlayerId++, Name = name };
                    session.UserData = account;
                }
                string ticket = tickets.Issue(account.PlayerId, this.options.TicketTtlSeconds);
                session.Call(LobbyRpc.LoginResult, w =>
                {
                    w.WriteInt(account.PlayerId);
                    w.WriteString(ticket);
                    w.WriteString(this.options.AdvertisedSceneHost);
                    w.WriteInt(this.options.AdvertisedScenePort);
                });
            });

            Rpc.On(LobbyRpc.Chat, (session, args) =>
            {
                var account = session.UserData as Account;
                if (account == null) return;
                string text = args.ReadString();
                if (text.Length > 200) text = text.Substring(0, 200);
                ChatCount++;
                foreach (RpcSession other in Rpc.Sessions)
                {
                    if (other.UserData == null) continue;
                    other.Call(LobbyRpc.ChatBroadcast, w =>
                    {
                        w.WriteInt(account.PlayerId);
                        w.WriteString(account.Name);
                        w.WriteString(text);
                    });
                }
            });
        }

        public RpcServer Rpc { get; }
        public FrameSyncServer<MoveInput> Sync { get; }
        public int ChatCount { get; private set; }

        public void Start()
        {
            Rpc.Start(options.BusinessPort);
            Sync.Start(options.ScenePort);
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

    /// <summary>示例客户端：先连业务服登录拿票，再拿着票连场景服进主城。</summary>
    public sealed class LobbyDemoClient
    {
        readonly string playerName;
        bool loginSent;

        public LobbyDemoClient(IClientTransport businessTransport, IClientTransport sceneTransport, string playerName,
            int tickRate = 30, SyncClientConfig syncConfig = null, RpcConfig rpcConfig = null)
        {
            this.playerName = playerName;
            Sim = new LobbySim(tickRate);
            Rpc = new RpcClient(businessTransport, rpcConfig);
            Sync = new FrameSyncClient<MoveInput>(sceneTransport, Sim, new MoveInputCodec(), syncConfig);

            Rpc.OnConnected = () =>
            {
                if (loginSent) return;
                loginSent = true;
                Rpc.Session.Call(LobbyRpc.Login, w => w.WriteString(this.playerName));
            };
            Rpc.On(LobbyRpc.LoginResult, (session, args) =>
            {
                PlayerId = args.ReadInt();
                string ticket = args.ReadString();
                string host = args.ReadString();
                int port = args.ReadInt();
                Sync.Connect(SceneHostOverride ?? host, ScenePortOverride > 0 ? ScenePortOverride : port, ticket);
            });
            Rpc.On(LobbyRpc.ChatBroadcast, (session, args) =>
            {
                int from = args.ReadInt();
                string name = args.ReadString();
                string text = args.ReadString();
                ChatReceived++;
                OnChat?.Invoke(from, name, text);
            });
        }

        public LobbySim Sim { get; }
        public RpcClient Rpc { get; }
        public FrameSyncClient<MoveInput> Sync { get; }
        public int PlayerId { get; private set; } = -1;
        public int ChatReceived { get; private set; }
        public Action<int, string, string> OnChat;
        /// <summary>调试用：不用服务器告知的场景服地址，改连指定地址（例如弱网模拟器）。</summary>
        public string SceneHostOverride;
        public int ScenePortOverride;

        public void Start(string businessHost, int businessPort) => Rpc.Connect(businessHost, businessPort);

        public void SendChat(string text) => Rpc.Session.Call(LobbyRpc.Chat, w => w.WriteString(text));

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
