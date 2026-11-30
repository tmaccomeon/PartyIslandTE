# LobbySync 接口说明

命名空间：核心 `LobbySync`，物理 `LobbySync.Physics`，KCP `LobbySync.Kcp`，Unity 工具 `LobbySync.Unity`。

整个框架是单线程的：所有回调都在你调用 `Update()` 的那个线程里触发。

## 你要实现的接口

### `ISimulation<TInput>`
世界规则，客户端和服务端共用一份实现。

| 成员 | 说明 |
|---|---|
| `OnPlayerJoined(int playerId)` | 有玩家进入本线 |
| `OnPlayerLeft(int playerId)` | 玩家离开（主动离开，或掉线超过保留时间） |
| `Step(int frame, IReadOnlyList<PlayerInput<TInput>> inputs)` | 推进一帧。`inputs` 按玩家号升序，包含线内所有玩家的当前输入 |
| `Save(ByteWriter)` / `Load(ByteReader)` | 写出 / 读回全部状态。快照、哈希都靠它 |

### `IInputCodec<TInput>`
`Write(ByteWriter, in TInput)` 和 `TInput Read(ByteReader)`。服务端用 `Read` 解码客户端输入，解码抛异常的输入会被丢弃。

### `ITicketVerifier`
`bool TryVerify(string ticket, out int playerId)`。场景服用它确认连接是谁。自带实现 `HmacTicketAuthority`：
`Issue(playerId, ttlSeconds)` 签发，`TryVerify` 验证，密钥至少 16 字节。

## 场景同步

### `FrameSyncClient<TInput>`

| 成员 | 说明 |
|---|---|
| 构造 `(IClientTransport, ISimulation<TInput>, IInputCodec<TInput>, SyncClientConfig = null)` | |
| `Connect(host, port, ticket)` | 连接场景服并进入分线 |
| `Disconnect()` | 主动离开（角色立即从世界移除） |
| `SetLocalInput(in TInput)` | 设置本地玩家当前想要的输入，变化时才会发给服务端 |
| `Update(double deltaSeconds)` | 每个渲染帧调用一次 |
| `State` | `Disconnected` / `Connecting` / `Recovering`（装快照、追帧）/ `Running` |
| `World` | 本地的 `LockstepWorld<TInput>`；`World.Simulation` 就是你传进来的规则对象 |
| `PlayerId` / `LineId` / `TickRate` / `Backlog` | 玩家号、分线号、帧率、还没消费的帧数 |
| `InterpolationAlpha` | 0~1，当前逻辑帧走到一半的比例，表现层插值用 |
| `Stats` | `SyncClientStats`，见下 |
| `OnFrameApplied(int frame)` | 每应用一帧触发 |
| `OnSnapshotLoaded()` | 装载了快照（首次加入、离线太久后重连、被纠错），应当重建显示对象 |
| `OnStateChanged` / `OnRejected(SyncRejectReason)` / `OnDesync(int frame)` | 状态变化 / 被拒绝 / 被服务端判定不一致 |

`SyncClientStats`：`StallCount`、`StallSeconds`（卡顿次数和累计时长）、`CatchUpFrames`、`MaxBacklog`、
`FramesFromRedundancy`、`FramesApplied`、`Reconnects`、`Desyncs`、`SnapshotsLoaded`、`RttMs`。

`SyncRejectReason`：`BadTicket`、`ServerFull`、`VersionMismatch`、`ReplacedByNewLogin`。

### `FrameSyncServer<TInput>`

| 成员 | 说明 |
|---|---|
| 构造 `(IServerTransport, Func<ISimulation<TInput>> 每条线新建一个规则对象, IInputCodec<TInput>, ITicketVerifier, SyncServerConfig = null)` | |
| `Start(port)` / `Stop()` | |
| `Update(double deltaSeconds)` | 循环调用，内部按固定帧率推进所有分线 |
| `LineCount` / `PlayerCount` / `GetLinePlayerCount(lineId)` / `GetLineWorld(lineId)` | 运行状态 |
| `DesyncCount` | 发现过多少次客户端状态不一致 |
| `OnLineFrame(lineId, frame, world)` | 每条线每推进一帧触发，可用于录像、统计 |

### `LockstepWorld<TInput>`
把“帧数据”变成对 `ISimulation` 的调用。通常不用直接操作它，常用的只有：
`Frame`、`PlayerCount`、`HasPlayer(id)`、`Simulation`、`ComputeHash()`、`SaveToBytes()` / `Load(reader)`。

## 业务通道

### `RpcClient`
`On(ushort method, RpcHandler)` 注册处理函数；`Connect(host, port)`；`Update(delta)`；
`Session.Call(method, payload 或 writer => ..., needAck = true)` 发起调用；`OnConnected` / `OnDisconnected`。断线后自动重连。

### `RpcServer`
`On(method, handler)`；`Start(port)`；`Update(delta)`；`Sessions`；`OnSessionOpened` / `OnSessionClosed`。

### `RpcSession`
一个玩家的会话，断线重连后仍是同一个。`Call(...)`、`IsOnline`、`PendingCount`、`UserData`（挂你自己的账号对象）、`OnCallFailed(method)`。

`needAck = true` 的调用：对方确认前会按 `RetryIntervalSeconds` 重发，重连后立即补发，对方按序号去重，保证只执行一次；
超过 `MaxRetries` 次仍未确认则放弃并触发 `OnCallFailed`。`needAck = false` 的调用只发一次，掉线时直接丢弃。

## 传输层

### `IClientTransport` / `IServerTransport`
可靠、有序、按消息收发。回调属性 `OnConnected`、`OnData`、`OnDisconnected` 必须在 `Tick()` 里触发。
服务端的连接号可以是任意 `int`（包括负数）。

### `IUnreliableServerTransport`（可选）
`UnreliableMaxBytes` 和 `SendUnreliable(connectionId, data)`。服务端传输层实现它之后，场景服会自动多发一份带冗余的帧数据。

### 自带实现
- `KcpClientTransport` / `KcpServerTransport`（`LobbySync.Kcp`）：KCP 可靠 UDP，参数见 `KcpTransportConfig`。
- `MemoryNetwork`：进程内假网络。`CreateServer()`、`CreateClient(latencyMs)`、`Advance(ms)` / `AdvanceSeconds(s)` 手动推进时间；
  客户端传输层的 `SimulateDrop()` 模拟断线；`UnreliableLossRate` 模拟冗余小包丢失。
- `LossyUdpRelay`（`LobbySync.Kcp`）：夹在客户端和服务端之间的 UDP 中转，按比例丢包、按时间延迟，用于弱网测试。

## 定点数与序列化

- `Fix64`：48 位整数 + 16 位小数。`FromInt`、`FromRatio(分子, 分母)`、四则运算、比较、`Abs`/`Min`/`Max`/`Clamp`/`Sqrt`、
  `ToFloat()`（只给表现层用）。精度约 0.000015；两个数相乘时，乘数的绝对值都应小于约 4 万，否则会溢出。
- `FixVec3`：三维定点向量，`Dot`、`Magnitude`、`SqrMagnitude`、`Normalized`。
- `ByteWriter` / `ByteReader`：小端读写 `Byte/Bool/SByte/UShort/Int/UInt/Long/ULong/Fix/Vec3/Bytes/String`。
- `StateHash.Compute(ArraySegment<byte>)`：64 位哈希。

## 物理（可选，`LobbySync.Physics`）

`FixPhysicsWorld`（每帧调用 `Step(dt)`；`Save` / `Load` 存读全部物体状态和帧计数）：

| 成员 | 说明 |
|---|---|
| `AddBody(id, 位置, 半径, 高度)` | 添加角色（竖直圆柱）。`Id` 必须大于 0 |
| `AddBall(id, 位置, 半径, 质量, 弹性, 摩擦)` | 添加可以被撞开的球 |
| `AddCrate(id, 位置, 尺寸, 质量, 摩擦)` | 添加可以被推动的箱子（不旋转），角色可以站上去 |
| `RemoveBody(id)` / `GetBody(id)` / `Bodies` | 移除时会自动解除抓举关系 |
| `AddBox(FixBox)` | 静态盒子，返回序号。`FixBox.SurfaceVelocity` 非零就是传送带 |
| `AddPlatform(FixPlatform)` | 运动平台：`Size`、`From`、`To`、`PeriodTicks`（来回一趟的帧数）、`PhaseTicks` |
| `AddTrigger(triggerId, FixBox)` | 触发区 |
| `TriggerEvents` | 最近一帧的触发区事件（`Enter` / `Stay` / `Exit`），按触发区 Id、物体 Id 升序 |
| `IsInside(triggerId, bodyId)` | 物体当前是否在触发区里 |
| `Contacts` | 最近一帧的碰撞（`BodyA`、`BodyB`、相向速度 `Speed`） |
| `ApplyImpulse(body, 冲量)` | 速度立刻改变“冲量 ÷ 质量” |
| `FindGrabTarget(holderId, 朝向, 距离)` | 找面前能举起来的物体，返回 Id（没有返回 0） |
| `Grab(holderId, targetId)` / `Throw(holderId, 速度)` / `Release(holderId)` | 举起、扔出、放下 |
| `Tick` / `Config` | 帧计数；`FixPhysicsConfig`（重力、是否有地面、是否限制边界、推挤迭代次数等） |

`FixBody` 的主要字段：`Position`（底面中心）、`Velocity`（惯性速度，受重力、摩擦、冲量影响）、
`MoveVelocity`（操控速度，每帧由你的规则设置）、`Mass`、`Dynamic`（是否是会被撞走的道具）、`GroundFriction`、`Bounce`、
`Grounded` / `GroundKind` / `GroundIndex`（踩着什么）、`HeldBy` / `Carrying`（抓举关系）、`Tag`（留给你用）。

不支持：斜坡、旋转的盒子、箱子叠箱子、角色踩在角色头上。

## Unity 工具（`LobbySync.Unity`）

- `FixVec3.ToVector3()` 扩展方法。
- `InterpolatedVector3`：`Reset(value)`、`Push(value)`、`Sample(alpha)`。
- 框架日志自动接到 `Debug.Log` / `Debug.LogWarning`；非 Unity 环境下自己给 `SyncLog.Info` / `SyncLog.Warn` 赋值。
