# 游乐园规则层：给画面层的接口说明

规则都在 `UnityProject/Assets/GameScripts/HotFix/PartyLogic/`（纯 C#、定点数）。画面层只读，下面是要读的东西。
命名空间：`LobbySync.Demo.PartyIsland`（设施的状态类型在 `LobbySync.Demo.PartyIsland.Rides`）。

## 文件

| 文件 | 内容 |
|---|---|
| `Park/PartyParkLevel.cs` | 关卡数据（坐标、碰撞块、触发区、路径、轨道、水域、座位）。画面按它摆模型 |
| `Park/PartyPark.cs` | 设施参数集合（坐标来自关卡数据，数值来自 `PartyConfig` / `TbFacility`）。`sim.Park` |
| `Park/PartySim.Park.cs` | `PartySim` 的游乐园部分（partial）：乘坐、蹦床、喷泉、水、物品、存读 |
| `Park/RideState.cs` `PathRide.cs` `Swing.cs` `Coaster.cs` `Seat.cs` `Water.cs` `Trampoline.cs` `Carryables.cs` `RideMath.cs` | 各设施的运动规则和状态 |
| `Park/PartyBot.Park.cs` | 机器人的游乐园部分 |
| `Park/PartyFacilityStats.cs` | 设施使用统计（从事件里数），服务端日志和测试用 |

新增的 `.cs` 没有 `.meta`，Unity 打开工程时会自动生成，记得一起提交。

## 玩家

`sim.Players[i]`（`PartyPlayer`）和 `sim.Physics.GetBody(id)`（`FixBody`）：

| 要画什么 | 读什么 |
|---|---|
| 在不在坐设施 | `player.State == PartyPlayerState.Riding`，或 `player.Ride.Riding` |
| 坐的是什么 | `player.Ride.Kind`（`RideKind`：`Slide` 滑梯、`WaterSlide` 水滑梯、`Swing` 秋千、`Coaster` 过山车、`Seat` 椅子）、`player.Ride.RideId`（第几个：秋千 0/1，椅子 0~9，其余 0）、`player.Ride.Seat`（过山车座位号 0~7 = 车厢 × 2 + 左右；其余 0） |
| 乘坐时身体在哪 | 直接用 `body.Position`（规则每帧摆好了：座位面 / 滑道上的点）。朝向用 `player.FacingX/FacingZ`（滑梯沿滑道、秋千朝前、过山车沿轨道、椅子朝桌子） |
| 滑梯上的进度和速度 | `player.Slide.S`（弧长，米）、`player.Slide.Speed`（米/秒）、`player.Slide.Ticks` |
| 在不在水里 | `player.Water.State`：`Land` / `Shallow`（浅水，照常走，速度 ×0.7）/ `Swimming`（深水） |
| 游泳动画 | `player.State == PartyPlayerState.Swimming`（深水里漂着；冲出水面在空中的那一小段是 `Normal`）。漂着时脚底在水面下 0.55 米，`body.Grounded` 为 false |
| 手上拿的东西 | `sim.TryGetHeldItem(playerId, out CarryItem item)`：`item.Kind`（`Drink` 饮料 / `Goods` 商品）、`item.Variant`（外观：饮料 0~2，商品 0~3）、`item.TicksLeft`（还剩多少帧消失）、`item.Id` |
| 乘坐时不参与碰撞 | `body.NoCollide == true`（框架 `FixBody` 新加的标记）。乘坐时 `body.Velocity` 恒为 0，要速度感请用位置差 |

`PartyPlayerState` 新增 `Riding = 5`、`Swimming = 6`。现有的 `switch (player.State)` 要给这两个值配动画：
乘坐建议按 `Ride.Kind` 选（滑梯 = 坐着滑、秋千 / 过山车 / 椅子 = `sit`），游泳用游泳或踩水动画。

操作（都是现有的键，不用加输入）：

- **互动 = 抓举键**（`PartyInput.Grab` 新按下）。身边有能抓的东西（箱子、球、别的玩家）时仍然是抓；没有时按固定优先级：
  秋千空座位 → 过山车（停站且有空座）→ 1.1 米内的空椅子 → 站在秋千后面就是推 → 咖啡柜台（拿饮料）/ 货架（拿商品）→ 收银台（交商品）→ 都不是且手上有东西就扔掉。
  手上拿着饮料 / 商品时不能抓别的东西；游泳时抓举键无效。
- **滑梯、水滑梯**：走进平台上的入口触发区自动开滑，中途不能下。
- **秋千**：推摇杆（任意方向，镜头方向不进规则）= 加力；跳 = 跳出（沿切线飞出去）。
- **过山车**：只能在停站时上下；跳 = 下车（放到站台上）。运行中按什么都没用。
- **椅子**：跳 = 站起来（坐下 10 帧以后才行），放到椅子南侧 0.7 米的地上（`sim.Park.SeatExits[i]`）。
- **蹦床**：落到蹦床面上就弹；按着跳越弹越高（上限约 5.76 米，不超过 6），不按就越弹越低直到停。
- **游泳**：跳 = 冲出水面（最高约 0.73 米），靠着池边冲一下就能上岸；不能翻滚。
- **山洞**（触发区 115）里跳跃键无效。

## 各设施的状态

| 设施 | 读什么 |
|---|---|
| 滑梯 / 水滑梯 | 没有世界状态（每个人各滑各的，见上面 `player.Slide`）。路径：`PartyParkLevel.SlidePath` / `WaterSlidePath`（折线），或 `sim.Park.Slide.Path` / `sim.Park.WaterSlide.Path`（`RidePath.PositionAt(s)`、`TangentAt(s)`） |
| 秋千（2 个座位，互相独立） | `sim.Swings[i].Angle`（弧度，0 垂直向下，正的朝前 = +Z）、`.AngVel`（弧度/秒）。座位位置 `sim.SwingSeatPosition(i)`；支点、绳长、朝向：`sim.Park.Swings[i].Pivot / Length / DirX / DirZ`（同 `PartyParkLevel.Swings[i]`）。没人坐也在摆。上限 60° 是硬夹住的（角速度清零），画面上会顿一下 |
| 过山车（1 列 4 节 × 2 座） | `sim.Coaster`：`Phase`（`Station` 停站开门 / `Running` 运行）、`PhaseTicks`（这个阶段还剩多少帧，可做倒计时）、`HeadS`（车头弧长）、`Speed`（米/秒）、`Laps`。**每节车厢的位置和朝向：`sim.CoasterCar(car)`**（car 0~3，0 是车头）→ `CoasterPose { Position（轨道上的点）, Forward（单位向量，带俯仰）}`；座位：`sim.CoasterSeat(seat)`（比轨道高 0.4 米、左右各偏 0.3 米）。轨道折线 `PartyParkLevel.CoasterTrack`（64 点闭合）。停站 180 帧，一圈 840 帧（28 秒），最快约 2.75 米/秒，没人坐也发车 |
| 椅子（10 把：小房子 0、1，咖啡厅 2~9） | `sim.Seats[i].OccupantId`（0 = 空）、`.SitTicks`。位置和朝向：`sim.Park.Seats[i].Position / FacingX / FacingZ`（同 `PartyParkLevel.Seats[i]`，`Id = i + 1`） |
| 饮料和商品 | `sim.Carryables.Items`（按 Id 升序）：`Id`、`Kind`、`Variant`、`TicksLeft`、`HolderId`。现在物品只会在手上（`HolderId` 一定不是 0），没有“放在地上”的状态。上限饮料 12、商品 16，存在 1800 帧 |
| 蹦床 | 没有状态。范围 `PartyParkLevel.Trampolines[i]`（两张）。弹起看事件 |
| 喷泉 | 没有状态。范围 `PartyParkLevel.Fountains[i]`（两个，在浅水区）。在水柱里的人被以 5 米/秒往上托，到 2.5 米出水柱后落回来，反复 |
| 水域 | `PartyParkLevel.Waters`（[0] 浅水 x 57~64、池底 -0.6；[1] 深水 x 64~73、池底 -1.5；水面 Y=0）；也可以用 `sim.Park.Water.Zones` |
| 玻璃栈道电梯 | 是 `FixPlatform`：`sim.Physics.Platforms[2]`（主城的渡船 [0]、电梯 [1] 之后），`.Current` 是最小角 |
| 山洞、山顶 | `PartyParkLevel.CaveArea`、`RockTopArea` |
| 天气锁定 | `sim.WeatherLock`（-1 不锁；0~4 = WeatherKind）。服务端 `--weather N` → `PartyServerOptions.WeatherLock` → 世界状态，客户端加入时从快照拿到。天气函数本身不在这次范围里 |

关卡数据的总表（坐标、触发区 Id、每块的 `Kind` 和 `Group`）见 `PartyParkLevel.cs` 顶部和暂存目录里的 `Staging/ParkLevel/README.md`；这次没有改动任何坐标。
`PartyParkLevel.Blocks` 里 `Kind == Floor` 的只给画面用（不进物理）。

## 事件

`sim.Events`（每帧清空，和原来一样的取法）。`PartyEvent` 多了一个字段 `C`。新增的种类：

| `Kind` | 什么时候 | `A` | `B` | `C` | `Position` |
|---|---|---|---|---|---|
| `RideEnter` | 上车 / 坐下 / 开滑 | 玩家 | `(int)RideKind` | 设施号 × 100 + 座位号 | 上车前站的位置 |
| `RideExit` | 下车 / 站起 / 滑到底 / 跳出秋千 | 玩家 | `(int)RideKind` | 同上 | 放下的位置 |
| `Bounce` | 蹦床弹起（每弹一下一次） | 玩家 | 第几张蹦床 | 弹起速度（毫米/秒，可换算力度） | 蹦床面上的位置 |
| `Fountain` | 走进喷泉水柱 | 玩家 | 第几个喷泉 | — | |
| `WaterEnter` | 入水（脚从水面以上到水里） | 玩家 | 1 浅水 / 2 深水 | 入水时向下的速度（毫米/秒，可决定水花大小） | 入水位置 |
| `WaterExit` | 出水（脚回到水面以上，或走上岸） | 玩家 | — | — | |
| `WaterLeap` | 游泳时按跳冲出水面 | 玩家 | — | — | |
| `ItemGet` | 拿到饮料 / 商品 | 玩家 | 物品 Id | `(int)CarryKind` × 100 + 外观 | |
| `ItemCheckout` | 商品放到收银台（“叮”） | 玩家 | 物品 Id | 同上 | |
| `ItemDrop` | 把手上的东西扔掉 | 玩家 | 物品 Id | 同上 | |
| `ItemExpire` | 物品到期消失 | 拿着它的玩家 | 物品 Id | 同上 | |
| `SwingPush` | 推到了秋千 | 推的人 | 第几个秋千 | — | 座位位置 |
| `CoasterDepart` / `CoasterArrive` | 过山车关门出站 / 回站开门 | 0 | — | — | 车头位置 |

注意：

- 在浅水里跳、游泳时冲出水面，都会先 `WaterExit` 再 `WaterEnter`（脚离开水面又落回去）。
- 从秋千跳出、滑梯滑到底都是 `RideExit`，之后人带着速度飞出去，落地时有原来的 `Land` 事件。
- 乘坐期间没有 `Land` / `Jump` 事件。
- 掉进海里重生仍然是 `Respawn`：落点 X > 25 回游乐园（`PartyParkLevel.Spawns`），否则回主城。掉进水池不重生。
- 事件不进快照：中途加入的客户端看不到加入之前的事件，要画的持续状态（谁坐着、车在哪、手上有什么）都从上面的状态读。

## 数值（TbFacility → PartyConfig）

`Configs/GameConfig/Datas/party/facility.json`，一行一个数值（`id`、`value`、`desc`），进配置哈希：

| id | 值 | |
|---|---|---|
| slide_max_speed_mmps / water_slide_max_speed_mmps | 9000 | 实际滑梯途中最快约 5 米/秒（路径短，达不到上限） |
| swing_max_angle_deg / swing_push_impulse_mradps | 60 / 500 | |
| coaster_lap_frames / coaster_dwell_frames | 840 / 180 | 设计稿一圈 40 秒；轨道只有 47.7 米，40 秒平均才 1.2 米/秒，改成 28 秒 |
| trampoline_max_height_mm / trampoline_restitution_permil | 6000 / 1050 | |
| fountain_lift_mmps | 5000 | |
| swim_speed_mmps / shallow_speed_permil / swim_jump_speed_mmps | 1800 / 700 / 6500 | |
| seat_min_sit_frames | 10 | |
| max_drinks / max_goods / carry_lifetime_frames | 12 / 16 / 1800 | |

`GameLogic/Party/PartyConfigLoader.cs` 已经加了这 16 个字段的读取（客户端、服务端、测试共用这个文件）。

## 机器人

- `PartyBotMood.RideFan`（爱玩游乐设施）：过桥后一直在园里轮流玩 滑梯 → 蹦床 → 秋千 → 过山车 → 咖啡厅（拿饮料、坐一会儿）→ 游泳（一半时候从水滑梯下去）→ 爬假山。
- `new PartyBot(seed)` 按 `seed % 6` 分性格：0、3 爱玩设施，1、4 爱抢金币，2 爱捣乱，5 爱逛。所以 `PartySession` 现在的 `new PartyBot(i + 1)` 前 6 个里有 2 个（3 号、6 号）爱玩设施。
  要指定性格用 `new PartyBot(seed, PartyBotMood.RideFan)`。
- 其他性格每次挑闲逛目标时有 3% 的机会去游乐园玩一两样再回主城。
- `bot.OnParkTrip`、`bot.ParkActivity` 可以拿来在调试界面显示它正要去玩什么。

## 调试命令（在 worktree 根目录）

```
dotnet build TestRunner -c Release
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll 游乐园·        # 只跑游乐园的用例（约 5 秒）
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll --bot-trace 3 9000   # 一个爱玩设施的机器人的行程
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll --step-cost     # 每帧耗时
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll --bot-stats     # 机器人节奏和设施使用统计
LUBAN_DLL=<主目录>/Tools/Luban/Luban.dll bash Tools/gen_config.sh             # 重新生成配置表
```

## 画面层要注意 / 没做的

- 滑道、过山车轨道、秋千座位、蹦床面都**没有碰撞块**，人可以从下面穿过去；模型照着路径数据摆就行。
- 所有台阶都要跳着上（物理没有“迈台阶”），机器人上滑梯、假山、水滑梯塔时会连着跳。
- 饮料和商品只有“拿在手上”这一种状态：不能放地上、不能扔出抛物线、没有“喝”的规则（可以纯画面做：手上有饮料时做表情就播喝的动画）。
- 电梯（玻璃栈道东端）是匀速来回的平台，会短暂沉进码头里（关卡数据的已知问题，见 `Staging/ParkLevel/README.md` 第 3 条）。
- 确定性回放脚本（`PartyReplay`）现在是 10 个人（7~10 号在游乐园），指纹和以前的不同：`docs/evidence/determinism/replay_dotnet.txt` 已经重新生成，
  `replay_editmode.txt`、`replay_il2cpp.txt`、`replay_package.txt` 要在 Unity 里重新跑一遍再对照。
- 旧的快照、旧的回放和这一版不兼容（世界里多了游乐园和新的状态）。
