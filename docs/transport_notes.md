# 传输层说明：KCP / WebSocket / 进程内假网络

本文写给接客户端（`GameLogic` 的 `PartySession`、平台配置）的人。框架包和服务端已经合入 WebSocket；
客户端这一侧（`GameLogic`）本轮没有改，下面是接线建议。

## 1. 现在有什么

| 传输 | 服务端类 | 客户端类 | 程序集 | 验证情况 |
|---|---|---|---|---|
| KCP（UDP） | `KcpServerTransport` | `KcpClientTransport` | `LobbySync.Kcp` | 原有 |
| WebSocket（TCP） | `WebSocketServerTransport` | `WebSocketClientTransport`（.NET `ClientWebSocket`） | `LobbySync.WebSocket`（命名空间 `LobbySync.WebSockets`） | .NET 7 控制台测过；Unity 里没跑过 |
| WebSocket（浏览器） | 同上 | `WebGLWebSocketClientTransport` + `Plugins/WebGL/LobbySyncWebSocket.jslib` | `LobbySync.WebSocket` | **未验证**，见第 5 节 |
| 进程内假网络 | `MemoryServerTransport` | `MemoryClientTransport` | `LobbySync.Core`（`MemoryNetwork`） | 原有，测试 3 覆盖 |
| 组合 | `CompositeServerTransport` | — | `LobbySync.Core` | 让一个服务端同时听几种协议 |

- `LobbySync.WebSocket` 只引用 `LobbySync.Core`，`noEngineReferences: true`。asmdef 的 guid 是 `a1fd80642a734ecf85a6d56f4b372efe`。
- 新文件的 `.meta` 是手写的（这条线没有开 Unity）。jslib 的 `.meta` 按 Unity 2022 的 `PluginImporter` 格式写成“只对 WebGL 启用”，
  **没有经过 Unity 导入验证**：第一次打开工程后请在 Inspector 里确认它只勾了 WebGL；Unity 可能会重写这些 `.meta` 的字段顺序，guid 不变即可。

## 2. 服务端

```
LobbySync.Server.exe --party [--port 7800] [--ws-port N] [--seconds N]
LobbySync.Server.exe --party-bot 名字 秒数 [--port N] [--host H] [--transport kcp|ws]
```

- `--ws-port` 不给时等于 `--port`：KCP 走 UDP、WebSocket 走 TCP，同一个端口号互不冲突。场景通道是各自端口 + 1。
  这样登录应答里下发的场景端口对两种客户端都对，**客户端不需要知道自己用的是哪种传输**。
- `--ws-port 0`：只开 KCP（和合入前的行为一样）。
- `--ws-port` 和 `--port` 不同时，WebSocket 客户端要自己设 `PartyClient.ScenePortOverride = wsPort + 1`（服务端启动时会打一行提醒）。
- 启动日志有一行 `[监听] KCP（UDP）业务 7800 / 场景 7801；WebSocket（TCP）业务 7800 / 场景 7801`。
- 默认听所有网卡，Windows 第一次运行会弹防火墙提示（TCP）。没有 TLS，只支持 `ws://`；要 `wss://` 在前面放反向代理。
- 机器人结束时打印一行：状态、卡顿次数、往返延迟、传输、总帧数、重连次数、不一致次数（多进程测试靠它核对）。

## 3. 客户端按平台选传输（给 PartySession 的建议）

`GameLogic` 里已经有 `PartyTransport { Kcp, Memory }` 和 `IPlatformProfile.CreateClientTransport/CreateServerTransport`，建议在这上面最小改动：

```csharp
public enum PartyTransport { Kcp, WebSocket, Memory }

/// 一次会话里传输层要用到的全部参数，替代现在分开传的 memoryNetwork + kcpConfig
public sealed class PartyTransportSettings
{
    public PartyTransport Kind = PartyTransport.Kcp;
    public MemoryNetwork Memory;                                              // Kind == Memory 时必填，整个会话共用一个
    public KcpTransportConfig Kcp = new KcpTransportConfig();
    public WebSocketTransportConfig WebSocket = new WebSocketTransportConfig();
}

public interface IPlatformProfile
{
    /// 这个平台能用哪些传输；第一个是默认值。桌面：Kcp, WebSocket, Memory；WebGL：WebSocket, Memory
    PartyTransport[] SupportedTransports { get; }
    IClientTransport CreateClientTransport(PartyTransportSettings settings);
    /// 本机服务端的一条通道。Kcp 和 WebSocket 都返回“KCP + WebSocket 同号”的组合传输，Memory 返回假网络
    IServerTransport CreateServerTransport(PartyTransportSettings settings);
    bool CanHostLocalServer { get; }   // 含义改成“能不能开真实端口”；Memory 模式下任何平台都能内嵌服务端
    ...
}
```

桌面实现：

```csharp
public IClientTransport CreateClientTransport(PartyTransportSettings s)
{
    switch (s.Kind)
    {
        case PartyTransport.Memory: return s.Memory.CreateClient();
        case PartyTransport.WebSocket: return new WebSocketClientTransport(s.WebSocket);
        default: return new KcpClientTransport(s.Kcp);
    }
}

public IServerTransport CreateServerTransport(PartyTransportSettings s)
{
    if (s.Kind == PartyTransport.Memory) return s.Memory.CreateServer();
    // 偏移 0：Start(端口) 时 KCP 听 UDP 端口、WebSocket 听同号 TCP 端口
    return new CompositeServerTransport()
        .Add(new KcpServerTransport(s.Kcp), 0, "KCP")
        .Add(new WebSocketServerTransport(s.WebSocket), 0, "WebSocket");
}
```

WebGL 实现：

```csharp
public IClientTransport CreateClientTransport(PartyTransportSettings s)
{
    if (s.Kind == PartyTransport.Memory) return s.Memory.CreateClient();
#if UNITY_WEBGL && !UNITY_EDITOR
    return new WebGLWebSocketClientTransport(s.WebSocket);   // 浏览器里只有这一个能用
#else
    return new WebSocketClientTransport(s.WebSocket);        // 编辑器里切到 WebGL 平台时走 .NET 实现
#endif
}
public IServerTransport CreateServerTransport(PartyTransportSettings s) => s.Memory.CreateServer(); // 浏览器不能监听端口
public bool CanHostLocalServer => false;
```

命令行（`PartySession.ApplyCommandLine`）：

| 参数 | 含义 |
|---|---|
| `--transport kcp` | 默认（桌面）。真实 UDP |
| `--transport ws` | WebSocket。和 `--connect 主机 --port N` 搭配连外部服务端；不带 `--connect` 时本机起的服务端同时听两种协议 |
| `--transport local` | 进程内假网络单机，不开任何端口。保留 `--memory` 作为它的别名 |

要点：

- 平台不支持的取值（WebGL 上的 `kcp`）回落到 `SupportedTransports[0]` 并打一行日志，不要抛异常。
- `PartySession.Start` 里的 `IsPortFree` 只探了 UDP。本机服务端改成组合传输后，TCP 同号端口被别的程序占着会让 `Server.Start()` 抛异常
  （`CompositeServerTransport.Start` 会把已经起来的子传输层停掉再抛）。建议探测时 UDP、TCP 都试一下，或者接住异常后退回只开 KCP。
- “本机已有服务端就作为第二个客户端加入”的逻辑对 `ws` 同样适用（端口号相同）。
- WebSocket 客户端建议把 `SyncClientConfig.StallBackoffFrames` 调到 1（见第 6 节，**这个取值没有测过**）。
- 线程模型和 KCP 一样：`Connect/Send/Disconnect/Tick` 都在主线程调，回调只在 `Tick()` 里触发。主动 `Disconnect()` 不回调 `OnDisconnected`。
- `WebSocketClientTransport.SimulateDrop()` 可以用来做断线重连的手动测试。

## 4. 进程内假网络单机模式怎么起

不开任何端口、不碰套接字，WebGL 单机和编辑器自测都用它。测试 3（“假网络单机”）就是这个结构：

```csharp
var network = new MemoryNetwork { DefaultLatencyMs = 25 };          // 单程延迟，0 也可以
var options = new PartyServerOptions { BusinessPort = 1, ScenePort = 2, AdvertisedScenePort = 2 }; // “端口”只是编号
var server = new PartyServer(network.CreateServer(), network.CreateServer(), options);
server.Start();

PartyClient NewClient(string name) =>
    new PartyClient(network.CreateClient(), network.CreateClient(), name, options.Rules, clientConfig, null, options.Config);

var local = NewClient("玩家");
local.Start("memory", options.BusinessPort);                        // 主机名随便填，假网络只认端口号
var bots = new List<(PartyClient client, PartyBot brain)>();
for (int i = 0; i < 5; i++) { var c = NewClient(BotNames[i]); c.Start("memory", options.BusinessPort); bots.Add((c, new PartyBot(i + 1))); }

// 每个渲染帧：
network.AdvanceSeconds(dt);      // 假网络的时钟要自己推，否则带延迟的包永远到不了
server.Update(dt);
foreach (var (c, brain) in bots)
{
    if (c.Sync.State == SyncClientState.Running) c.Sync.SetLocalInput(brain.Think(c.Sim, c.PlayerId));
    c.Update(dt);
}
local.Update(dt);
```

- 顺序固定为“推时钟 → 服务端 → 机器人 → 本地玩家”。
- 一个会话只建一个 `MemoryNetwork`，服务端两条通道和所有客户端都从它创建。
- `PartySession` 现在的 `--memory` 路径已经是这个做法；要改的只是让 WebGL 平台（`CanHostLocalServer == false`）在 `local` 模式下也能起内嵌服务端。
- `network.CreateClient(延迟毫秒)` 可以给单个客户端设不同延迟；`UnreliableLossRate` 模拟不可靠包丢失；`MemoryClientTransport.SimulateDrop()` 模拟断线。

## 5. WebGL 部分：未验证

`WebGLWebSocketClientTransport.cs`（整个文件包在 `#if UNITY_WEBGL && !UNITY_EDITOR` 里）和 `LobbySyncWebSocket.jslib`
**从来没有被编译过，也没有在浏览器里运行过**。命令行的 dotnet 构建不会编到它们，所以现有的测试通过不代表它们没问题。
jslib 的 `.meta` 也是手写的。

将来打 WebGL 包的检查清单：

构建前

1. 打开工程，确认新文件的 `.meta` 被 Unity 接受：没有 guid 冲突的报错；jslib 在 Inspector 里只勾了 WebGL。
2. `GameLogic.asmdef` 加上对 `LobbySync.WebSocket` 的引用（guid `a1fd80642a734ecf85a6d56f4b372efe`）。
3. HybridCLR：`LobbySync.Core/Kcp/Unity` 现在都在 `HybridCLRSettings.asset` 的 `patchAOTAssemblies` 和 `UpdateSetting.asset` 的 `AOTMetaAssemblies` 里，
   `LobbySync.WebSocket.dll` 要照样加上；它只被热更程序集引用，要确认没有被裁剪掉（`link.xml` 或重新生成）。
4. `LobbySync.Kcp` 在 WebGL 上能不能编过要看一眼（它用 UDP 套接字；编不过就给它的 asmdef 排除 WebGL，同时 `GameLogic` 里引用 KCP 的地方加平台宏）。
5. `PlatformProfiles.Create()` 的 `UNITY_WEBGL` 分支换成真正的 WebGL 平台配置（第 3 节）。

构建

6. WebGL 包能编译通过；jslib 的 7 个函数（`LobbySyncWS_Create/Send/NextEvent/NextSize/PopEvent/IdleMs/Close`）都链接上，没有 undefined symbol。
7. jslib 里用到 `HEAPU8`、`UTF8ToString`，Unity 2022 的 Emscripten 版本下可用，但要看浏览器控制台有没有报错。

运行

8. `--transport local`（或默认）单机模式能进主城，机器人在动，不发起任何网络连接。
9. 连外部服务端：`LobbySync.Server.exe --party --port 7800` 起在本机，网页用 `ws://127.0.0.1:7800` 能连上、登录、进场景。
   注意 https 页面只能连 `wss://`（混合内容会被浏览器拦掉），本地测试用 http 页面。
10. 0 字节消息和大消息（快照，几十 KB）收发正确：进场景成功就说明快照通过了。
11. 和一个 KCP 机器人（`--party-bot 名字 60`）在同一个世界里跑 1 分钟，服务端 `[状态]` 行“不一致 0 次”。
12. 关掉服务端：客户端在 `TimeoutMs`（默认 10 秒）内收到断线并开始重连；重新启动服务端后能连回去。
13. 标签页切到后台 1 分钟再回来：浏览器会降低后台定时器频率，心跳可能断，预期表现是超时后自动重连并追帧，不应该卡死。
14. 需要限制来源时，服务端 `WebSocketTransportConfig.AllowedOrigins` 填网页的来源（服务端命令行还没有对应参数）。

## 6. “WebSocket 客户端有卡顿、KCP 没有”的原因

结论：**不是 Nagle，也不是握手期间帧积压，传输层没有问题**。原因在帧同步客户端的节奏：WebSocket 客户端的到帧余量几乎是 0。

依据（`docs/evidence/transport_stall_diag.txt`，`LobbySync.TransportTests.dll --stall-diag`，25 轮、每轮 2 秒）：

- Nagle 已经关了：服务端 `tcp.NoDelay = true`；.NET 的 `ClientWebSocket` 底层默认也是 `NoDelay`。往返延迟 15~30 ms 也说明没有 40 ms 级的合包延迟。
- 两种客户端进入运行状态时积压都是 0 帧（25 轮全是），所以不是握手期间攒了帧。
- 卡顿每次只有一圈主循环那么长（约 16 ms，Windows 上 `Sleep(1)` 的实际粒度），发生在进入运行后几十毫秒到一秒多，不只是第一帧。
- KCP 客户端的帧全部先从**不可靠冗余包**到达（118 帧里 118 帧），这条路不经过 KCP 的 10 ms 刷新间隔，比可靠通道早到；
  而“进入运行”的时刻由可靠通道送来的快照决定。于是 KCP 客户端天然比到帧节奏晚十几毫秒，有余量。
  WebSocket 的快照和帧走同一条 TCP，没有这个余量，每帧还要多过两次线程切换（发送任务、接收任务）才进到 `Tick()`，
  到帧时刻抖一圈主循环就会晚于该走帧的时刻，记一次卡顿。
- 对照一：把服务端的 `RedundantFrames` 设成 0（KCP 不发冗余包），KCP 客户端也开始卡顿（两次运行分别是 25 轮 3 次和 6 次，原来 0 次），WebSocket 不变（5~6 次）。
- 对照二：临时把 `FrameSyncClient` 进入运行时的 `accumulator = 0` 改成 `-(1.0 / tickRate) * config.StallBackoffFrames`
  （开局就留半帧余量，和卡顿恢复后的做法一样），25 轮里 WebSocket 卡顿从 5 次降到 0 次。**这个改动试完就还原了，没有提交**：
  `Runtime/Core/Sync/FrameSyncClient.cs` 不在这条线允许修改的范围内。这一次运行的输出没有存档，只有上面这个数字。

影响：每次卡顿约 16 ms，60 秒里 WebSocket 直连客户端 0~4 次、累计几十毫秒，肉眼基本看不出来；不影响一致性。

建议（需要有权改 `Core/Sync` 的人决定）：

1. 合入上面对照二的一行改动。它只在 2 秒的短跑里验证过；60 秒的运行里卡顿恢复后（同样是半帧余量）WebSocket 仍然偶尔再卡，所以它大概只能消掉开局那一次。
2. 想进一步压低，给 WebSocket 客户端用更大的 `SyncClientConfig.StallBackoffFrames`（例如 1）。代价是多 16 ms 左右的操作延迟。**没有测过。**

## 7. 测试

```
dotnet build TransportTests -c Release          # 会顺带编出 Server（多进程用例要启动它）
dotnet TransportTests/bin/Release/net7.0/LobbySync.TransportTests.dll [用例名过滤]     # 全部约 3 分钟
```

| 用例 | 端口 | 结果 |
|---|---|---|
| WebSocket 回环 1000 条 | 7880 TCP | 通过 |
| 混合世界 60 秒：2 KCP + 2 WebSocket + 1 中途加入 | 7870/7871 | 通过 |
| 假网络单机 1800 帧 | 无 | 通过 |
| 断线：掐断 / 不出声 / 乱发握手 | 7874/7875 | 通过 |
| 多进程：服务端进程 + 2 KCP 机器人进程 + 2 WebSocket 机器人进程，各 40 秒 | 7880/7881 | 通过 |
| WebSocket 弱网：TCP 中转，单程 100~130 ms，每 7 秒卡住 300 ms，60 秒 | 服务端 7882/7883，中转 7884/7885 | 通过 |

输出原文：`docs/evidence/transport_tests.txt`。

各用例核对的内容：

- 多进程：机器人每 600 帧打印一次世界哈希，用例比较各进程同一帧的哈希（第 600 帧 4 个进程都有；第 1200 帧只有跑到的进程有），
  再检查每个机器人结束行的“不一致 0 次、重连 0 次、状态 Running”和服务端每 10 秒状态行的“不一致 0 次”。它**不是逐帧核对**，逐帧核对由进程内的混合世界用例负责。
- 弱网：两个 WebSocket 客户端经中转、一个 KCP 和一个 WebSocket 直连。每端每帧的哈希都和服务端比过，全部一致。
  弱网端往返延迟 230~270 ms，60 秒里卡顿 9 次（8 次对应 8 次人为卡住，1 次开局）、累计约 1.5 秒，没有重连。
  TCP 不丢包，所以这里模拟的是延迟、抖动和突发卡顿，不是真丢包；真实丢包下 TCP 的队头阻塞会更重，没有测。

## 8. 已知限制

- Unity（Mono / IL2CPP）下一次都没跑过，`ClientWebSocket` 在各平台的表现要实测。
- 没有 TLS；没有不可靠通道；不支持压缩扩展和子协议；握手请求头上限 8 KB；不校验请求路径。
- 没有做大连接数压测（每个连接两个异步任务和一个 8 KB 读缓冲）。
- 60 秒的用例里一局小游戏都没打完，结算流程没有经过 WebSocket 客户端验证。
- 服务端命令行没有 `--ws-origin`（限制网页来源）和“只听本机”的参数。
- `Server/LobbySync.Server.csproj`、`TransportTests/LobbySync.TransportTests.csproj` 被 `.gitignore` 的 `*.csproj` 规则挡着，是用 `git add -f` 强制入库的。
