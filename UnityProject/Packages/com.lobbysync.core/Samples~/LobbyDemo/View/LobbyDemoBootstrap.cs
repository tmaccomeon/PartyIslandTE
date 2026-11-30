using System.Collections.Generic;
using LobbySync.Kcp;
using UnityEngine;

namespace LobbySync.Samples.LobbyDemo
{
    public enum LobbyDemoTransport
    {
        /// <summary>真实网络（KCP 可靠 UDP）。</summary>
        Kcp,
        /// <summary>进程内假网络，不占端口，适合不能用 UDP 的平台做演示。</summary>
        Memory
    }

    /// <summary>
    /// 主城示例入口。挂在场景里任意一个物体上就能跑：
    /// 默认在本进程里起一个服务端，再起 3 个客户端，每个客户端一个分屏视角。
    /// 白色胶囊是该视角自己的角色。WASD 移动、空格跳、Tab 切换操控哪个客户端，其余客户端由机器人控制。
    /// 把 startLocalServer 关掉并填上地址，就变成连接外部服务端（比如 Server 目录下的 .NET 控制台）。
    /// </summary>
    public class LobbyDemoBootstrap : MonoBehaviour
    {
        public LobbyDemoTransport transport = LobbyDemoTransport.Kcp;
        public bool startLocalServer = true;
        public string serverHost = "127.0.0.1";
        [Range(1, 6)] public int localClients = 3;
        public bool botsControlOthers = true;
        public bool showHud = true;
        public LobbyDemoServerOptions serverOptions = new LobbyDemoServerOptions();
        public SyncClientConfig clientConfig = new SyncClientConfig();
        public KcpTransportConfig kcpConfig = new KcpTransportConfig();

        readonly List<LobbyClientView> views = new List<LobbyClientView>();
        MemoryNetwork memoryNetwork;
        int controlled;
        int botTick;
        float quitAfterSeconds;

        public LobbyDemoServer Server { get; private set; }
        public IReadOnlyList<LobbyClientView> Views => views;

        /// <summary>
        /// 打包后的命令行参数（方便多开验证）：
        ///   --connect 地址   不在本进程起服务端，改连外部服务端
        ///   --clients 数量   本进程起几个客户端
        ///   --all-bots       所有客户端都由机器人控制
        ///   --quit-after 秒  运行多少秒后自动退出
        /// </summary>
        void ApplyCommandLine()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                bool hasValue = i + 1 < args.Length;
                if (args[i] == "--connect" && hasValue) { startLocalServer = false; serverHost = args[i + 1]; }
                else if (args[i] == "--clients" && hasValue) localClients = Mathf.Clamp(int.Parse(args[i + 1]), 1, 6);
                else if (args[i] == "--quit-after" && hasValue) quitAfterSeconds = float.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                else if (args[i] == "--all-bots") controlled = -1;
            }
        }

        void Start()
        {
            if (!Application.isEditor) ApplyCommandLine();
            Application.runInBackground = true;
            if (transport == LobbyDemoTransport.Memory) memoryNetwork = new MemoryNetwork { DefaultLatencyMs = 30 };

            if (startLocalServer)
            {
                Server = new LobbyDemoServer(CreateServerTransport(), CreateServerTransport(), serverOptions);
                Server.Start();
            }

            if (FindObjectOfType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            for (int i = 0; i < localClients; i++)
            {
                var client = new LobbyDemoClient(CreateClientTransport(), CreateClientTransport(), "玩家" + (i + 1), serverOptions.Sync.TickRate, clientConfig);
                var viewport = new Rect((float)i / localClients, 0f, 1f / localClients, 1f);
                views.Add(new LobbyClientView(client, new Vector3(i * 500f, 0f, 0f), viewport, (i + 1).ToString()));
                client.Sync.OnFrameApplied += frame =>
                {
                    if (frame % 150 == 0)
                        Debug.Log("[LobbyDemo] 玩家号 " + client.PlayerId + " 第 " + frame + " 帧 哈希 " + client.Sync.World.ComputeHash().ToString("x16") + " 场景内 " + client.Sync.World.PlayerCount + " 人");
                };
                client.Start(serverHost, serverOptions.BusinessPort);
            }
        }

        IServerTransport CreateServerTransport()
        {
            if (transport == LobbyDemoTransport.Memory) return memoryNetwork.CreateServer();
            return new KcpServerTransport(kcpConfig);
        }

        IClientTransport CreateClientTransport()
        {
            if (transport == LobbyDemoTransport.Memory) return memoryNetwork.CreateClient();
            return new KcpClientTransport(kcpConfig);
        }

        /// <summary>读取本地玩家输入。默认用旧版输入系统的键盘；用新版 Input System 的项目重写这个方法即可。</summary>
        protected virtual MoveInput ReadLocalInput()
        {
            var input = new MoveInput();
#if ENABLE_LEGACY_INPUT_MANAGER
            int x = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            int z = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            input.X = (sbyte)(x * 127);
            input.Z = (sbyte)(z * 127);
            input.Jump = Input.GetKey(KeyCode.Space);
            if (Input.GetKeyDown(KeyCode.Tab)) controlled = (Mathf.Max(controlled, 0) + 1) % Mathf.Max(1, views.Count);
#endif
            return input;
        }

        void Update()
        {
            double dt = Time.unscaledDeltaTime;
            memoryNetwork?.AdvanceSeconds(dt);
            Server?.Update(dt);

            botTick = (int)(Time.unscaledTime * 30f);
            MoveInput local = ReadLocalInput();
            for (int i = 0; i < views.Count; i++)
            {
                LobbyDemoClient client = views[i].Client;
                if (i == controlled) client.Sync.SetLocalInput(local);
                else if (botsControlOthers) client.Sync.SetLocalInput(BotBrain.GetInput(client.PlayerId > 0 ? client.PlayerId * 31 : i + 1, botTick));
                client.Update(dt);
                views[i].Render();
            }

            if (quitAfterSeconds > 0 && Time.realtimeSinceStartup > quitAfterSeconds) Application.Quit();
        }

        void OnGUI()
        {
            if (!showHud) return;
            GUILayout.BeginArea(new Rect(8, 8, Mathf.Min(Screen.width - 16, 900), 40 + views.Count * 24), GUI.skin.box);
            GUILayout.Label("LobbySync 主城示例  |  WASD 移动  空格 跳  Tab 切换操控的客户端（当前：" + (controlled < 0 ? "全部机器人" : (controlled + 1).ToString()) + "）");
            for (int i = 0; i < views.Count; i++)
            {
                FrameSyncClient<MoveInput> sync = views[i].Client.Sync;
                GUILayout.Label("客户端 " + (i + 1) + "：" + sync.State + "  玩家号 " + sync.PlayerId + "  分线 " + sync.LineId + "  第 " + sync.World.Frame +
                                " 帧  场景内 " + sync.World.PlayerCount + " 人  往返延迟 " + sync.Stats.RttMs + " ms  卡顿 " + sync.Stats.StallCount +
                                " 次  状态哈希 " + sync.World.ComputeHash().ToString("x8"));
            }
            GUILayout.EndArea();
        }

        void OnDestroy()
        {
            for (int i = 0; i < views.Count; i++)
            {
                views[i].Client.Stop();
                views[i].Dispose();
            }
            views.Clear();
            Server?.Stop();
        }
    }
}
