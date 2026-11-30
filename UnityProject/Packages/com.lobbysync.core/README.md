# LobbySync 多人主城同步框架

一套通用的“多人主城”同步框架：很多玩家待在同一个场景里走、跳、互相推，所有人看到的结果完全一样。
它只管“同步”这件事，不含任何具体游戏的角色、玩法和美术。

- Unity 2022.3 及以上；逻辑核心是纯 C#，同一份代码也能在 .NET 控制台服务端里跑。
- 唯一的第三方代码是 kcp2k（MIT 许可，源码已内置在 `Runtime/Kcp/ThirdParty/kcp2k`）。

## 它是怎么工作的

1. **两条连接**。业务通道管登录、聊天、组队这类请求；场景通道只管同步。两条互不影响。
2. **帧同步**。服务端每秒固定走 30 帧（可配置），每帧把“谁进来了、谁走了、谁的输入变了”广播给同一条分线的所有人。
   每个客户端按同样的顺序、用同样的规则算一遍，于是大家的世界一模一样。
3. **确定性**。逻辑层只用定点数（`Fix64`），不用浮点数和 Unity 物理，所以不同机器算出来逐位相同。
4. **中途加入和断线恢复**。新来的人先收一份“当前世界的快照”，再把之后的帧追上；
   短暂断线只补缺的帧，离线太久才重发快照。
5. **服务端也跑一份**。服务端自己也算同样的世界，用来发快照，并定期核对每个客户端的状态哈希，
   发现谁不一致就给谁重发快照纠正。
6. **表现层只读**。Unity 这边只负责把逻辑状态画出来，并在两帧之间做插值，不能反过来改逻辑。

## 目录

| 位置 | 内容 |
|---|---|
| `Runtime/Core` | 纯 C# 核心：定点数、序列化、帧同步、业务通道、入场票、可选物理、进程内假网络 |
| `Runtime/Kcp` | KCP 传输层和弱网模拟器 |
| `Runtime/Unity` | 表现层小工具：定点数转 Vector3、插值、日志接到 Unity 控制台 |
| `Samples~/LobbyDemo` | 主城示例：多个客户端互相看到对方走、跳、推 |
| `Samples~/Minimal` | 最小示例：从零接入只需要写哪几个类 |
| `Tests` | 自动化测试（Unity Test Runner 和 .NET 命令行共用一份用例） |
| `Documentation~/API.md` | 接口说明 |

## 五分钟跑起来

1. 把整个 `com.lobbysync.core` 文件夹拷进你工程的 `Packages/` 目录。
2. 打开 Unity，菜单 Window > Package Manager，选中 LobbySync，在 Samples 里导入“最小示例”。
3. 打开导入的 `Minimal.unity`，点播放。A/D 控制红方块，左右方向键控制蓝方块；上下两排是两个客户端各自看到的世界，应当始终一样。
4. 再导入“主城示例”，打开 `LobbyDemo.unity` 点播放：三个分屏是三个客户端，WASD 移动、空格跳、Tab 切换操控哪一个。

> 示例的键盘输入用的是旧版输入系统。只启用了新版 Input System 的工程，示例能运行但读不到按键，
> 重写 `LobbyDemoBootstrap.ReadLocalInput()` 接上你自己的输入即可。框架本体不依赖任何输入系统。

## 接入你自己的游戏：要写三样东西

完整可运行的例子在 `Samples~/Minimal/MinimalLogic.cs`，一共一百来行。

### 1. 输入结构和它的编解码

```csharp
public struct MoveInput { public sbyte X, Z; public bool Jump; }

public sealed class MoveInputCodec : IInputCodec<MoveInput>
{
    public void Write(ByteWriter w, in MoveInput i) { w.WriteSByte(i.X); w.WriteSByte(i.Z); w.WriteBool(i.Jump); }
    public MoveInput Read(ByteReader r) => new MoveInput { X = r.ReadSByte(), Z = r.ReadSByte(), Jump = r.ReadBool() };
}
```

输入越小越好：它每次变化都会广播给全线的人。服务端也用 `Read` 解码客户端发来的输入，
所以**不要相信读到的值**，在 `Read` 或 `Step` 里把它限制在合法范围内。

### 2. 世界规则

```csharp
public sealed class MySim : ISimulation<MoveInput>
{
    public void OnPlayerJoined(int playerId) { /* 创建这个玩家的逻辑数据 */ }
    public void OnPlayerLeft(int playerId)   { /* 删除 */ }
    public void Step(int frame, IReadOnlyList<PlayerInput<MoveInput>> inputs) { /* 推进一帧 */ }
    public void Save(ByteWriter w) { /* 写出全部状态 */ }
    public void Load(ByteReader r) { /* 清空后读回全部状态 */ }
}
```

这个类客户端和服务端共用。它必须是确定性的，规则见下面“确定性守则”。

### 3. 谁能进来

实现 `ITicketVerifier`，或者直接用自带的 `HmacTicketAuthority`：业务服签发带签名的入场票，
场景服只要有同一个密钥就能验证，不需要两边互相通信。

### 客户端接线

```csharp
var sync = new FrameSyncClient<MoveInput>(new KcpClientTransport(), new MySim(), new MoveInputCodec());
sync.OnFrameApplied   += frame => { /* 记录这一帧的位置，供插值 */ };
sync.OnSnapshotLoaded += ()    => { /* 按世界状态重建显示对象 */ };
sync.Connect(host, port, ticket);

// 每个渲染帧：
sync.SetLocalInput(ReadInput());
sync.Update(Time.unscaledDeltaTime);
float alpha = sync.InterpolationAlpha;   // 0~1，表现层在前后两帧之间插值
```

### 服务端接线

```csharp
var server = new FrameSyncServer<MoveInput>(
    new KcpServerTransport(), () => new MySim(), new MoveInputCodec(), ticketVerifier, new SyncServerConfig());
server.Start(7771);
while (running) { server.Update(deltaSeconds); Thread.Sleep(1); }
```

服务端可以是 .NET 控制台程序（参考工程里的 `Server/`），也可以直接跑在 Unity 里。

### 业务通道（可选）

```csharp
// 服务端
var rpc = new RpcServer(new KcpServerTransport());
rpc.On(1, (session, args) => { string text = args.ReadString(); /* ... */ });
// 客户端
var client = new RpcClient(new KcpClientTransport());
client.Connect(host, 7770);
client.Session.Call(1, w => w.WriteString("你好"));   // 默认需要确认：掉线会在重连后补发，且只执行一次
```

## 确定性守则

世界规则（`ISimulation`）里：

- 只用 `Fix64`、`FixVec3` 和整数。不要出现 `float`、`double`、`Mathf`、`Vector3`。
- 不读时钟（`Time.*`、`DateTime.Now`），不用 `System.Random` / `UnityEngine.Random`。要随机，就把种子放进状态里自己算。
- 不用 Unity 物理（PhysX）和动画做逻辑判断。需要简单物理可以用自带的 `FixPhysicsWorld`。
- 遍历顺序要固定：用 `List`、`SortedDictionary`，或者先按 Id 排序。不要直接遍历 `Dictionary`、`HashSet`。
- `Save` 必须写出会影响后续计算的**全部**状态，`Load` 必须先清空再读。
- 关卡里的静态数据（地形、障碍）不进快照，但两端必须用同样的数据创建世界。

违反任何一条，表现都是“过一会儿各端哈希不一致”。服务端会发现并用快照纠正，同时 `DesyncCount` 加一，
开发期间应当把它当成错误来查。

## 自带物理能做什么

`LobbySync.Physics.FixPhysicsWorld` 是可选模块，全部定点数、可存读，够做一个有互动的主城：

| 能力 | 用法 |
|---|---|
| 角色走、跳、落地、互相推挤 | `AddBody`；每帧设 `MoveVelocity`（操控速度），跳跃改 `Velocity.Y` |
| 可以推的箱子和球 | `AddCrate` / `AddBall`：有质量（重的更难推）、摩擦、弹性；角色能站到箱子上 |
| 静态地形 | `AddBox`：挡路、可站。设 `SurfaceVelocity` 就是传送带 |
| 运动平台 | `AddPlatform`：在两点间来回，站在上面的人和道具会被带着走（水平、升降都行） |
| 触发区 | `AddTrigger`；每帧读 `TriggerEvents`（进入、停留、离开，顺序固定）或 `IsInside` |
| 冲量 | `ApplyImpulse`：弹跳垫、击飞 |
| 抓举和投掷 | `FindGrabTarget` → `Grab` → `Throw` / `Release`；被举着的物体跟在头顶，不参与碰撞 |
| 碰撞事件 | 每帧读 `Contacts`（谁撞了谁、多快），用来判定冲撞、播音效 |
| 掉出场外 | 关掉 `GroundEnabled` 和 `ClampToWorld`，自己判断高度后重置位置 |

关卡数据（静态盒子、平台、触发区）不进快照，各端必须按同样的顺序添加。完整用法见示例工程的 `Assets/Demo/PartyIsland/Logic`。

## 配置

所有数值都在配置对象里，没有写死的常量。

`SyncServerConfig`（场景服）：

| 字段 | 默认 | 含义 |
|---|---|---|
| `TickRate` | 30 | 每秒逻辑帧数 |
| `MaxPlayersPerLine` | 40 | 单条分线人数上限，满了自动开新线 |
| `MaxLines` | 8 | 最多几条线，全满后拒绝新玩家 |
| `HashCheckInterval` | 30 | 每隔多少帧核对一次状态哈希，0 为关闭 |
| `HistoryFrames` | 600 | 保留最近多少帧供断线重连补帧 |
| `ReconnectGraceSeconds` | 20 | 掉线后角色保留多少秒 |
| `RedundantFrames` | 3 | 每帧额外用不可靠小包重发最近几帧，弱网下减少卡顿，0 为关闭 |
| `SnapshotChunkBytes` | 16384 | 快照分块大小 |
| `MaxInputBytes` | 64 | 单个输入的最大字节数 |
| `MaxTicksPerUpdate` | 10 | 服务端卡顿后一次最多补跑几帧 |
| `CloseEmptyLines` | true | 没人的分线是否自动关闭 |

`SyncClientConfig`（客户端）：

| 字段 | 默认 | 含义 |
|---|---|---|
| `BufferFrames` | 1 | 延迟缓冲帧数，越大越抗抖动、操作延迟越高 |
| `CatchUpBacklog` | 3 | 积压超过“缓冲 + 这个值”开始加速追帧 |
| `MaxCatchUpStepsPerUpdate` | 6 | 正常运行时一次更新最多追几帧 |
| `RecoverStepsPerUpdate` | 200 | 加入或恢复时一次更新最多追几帧 |
| `StallBackoffFrames` | 0.5 | 卡顿恢复后多等多少帧，避免反复卡顿 |
| `AutoReconnect` / `ReconnectDelaySeconds` | true / 1 | 断线自动重连 |
| `PingIntervalSeconds` | 1 | 测往返延迟的间隔 |

另有 `RpcConfig`（业务通道重试和去重）、`KcpTransportConfig`（KCP 参数）、`FixPhysicsConfig`（重力、边界等）。

## 可以替换和扩展的地方

| 想做的事 | 做法 |
|---|---|
| 不用 KCP，换 TCP / WebSocket / 平台自带网络 | 实现 `IClientTransport` 和 `IServerTransport`（可靠、有序、按消息收发） |
| 弱网下更流畅 | 服务端传输层再实现 `IUnreliableServerTransport`，框架会自动发冗余帧 |
| 自己的账号体系 | 实现 `ITicketVerifier` |
| 自己的物理或完全不要物理 | `FixPhysicsWorld` 是可选模块，`ISimulation` 里不引用它就不会用到 |
| 分线策略 | 目前是“先填满前面的线”；要按好友、按地区分线，改 `FrameSyncServer.FindLineWithRoom` |
| 调试面板、上报 | 读 `FrameSyncClient.Stats`（卡顿次数和时长、追帧数、往返延迟、重连次数等） |

## 适合和不适合

适合：几十人同场的主城、大厅、派对房间、休闲对战，互动规则不复杂，要求所有人看到的物理互动完全一致。

不适合或需要另外设计：

- 单场景几百上千人。帧同步里每个人都要算所有人，人数上去后流量和计算量都按人数增长，应当拆线或改用按视野裁剪的状态同步。
- 需要复杂三维物理（布娃娃、载具、大量刚体）。自带物理只有圆柱体和不旋转的盒子，没有斜坡，箱子不能叠箱子。
- 对操作手感要求极高的竞技玩法。纯帧同步没有本地预测，按键到生效之间有“半个往返延迟 + 1 帧”的延迟。
- 不可信客户端下的强对抗。服务端会校验哈希，但输入本身的合法性要你在规则里自己限制。

## 测试

- Unity：Window > General > Test Runner，EditMode 里是框架自带用例。要让它出现，在工程 `Packages/manifest.json` 里加
  `"testables": ["com.lobbysync.core"]`，并安装 Test Framework。
- 命令行：示例工程根目录下 `dotnet run --project TestRunner -c Release`，除框架用例外还会跑真实 KCP 和弱网测试。

## 第三方

| 名称 | 版本 | 许可 | 位置 |
|---|---|---|---|
| kcp2k | V1.41（上游提交 66efda6，2024-10-12） | MIT | `Runtime/Kcp/ThirdParty/kcp2k` |

仅删除了上游的 `AssemblyInfo.cs`（它只为上游自己的测试工程开放内部成员），其余源码未改动。
