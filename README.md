# PartyIslandTE · 派对小岛（TEngine + LobbySync 帧同步多人游乐园）

基于 **Unity 2022.3.62f1 + TEngine + YooAsset + HybridCLR + Luban** 的多人派对游戏主城与游乐园工程，核心同步框架 [`com.lobbysync.core`](UnityProject/Packages/com.lobbysync.core) 采用**确定性定点数（`Fix64`）帧同步**，同一份纯 C# 规则代码同时编译到 Unity 客户端（热更 DLL）、`.NET 7` 独立服务端以及无头回归测试套件。

---

## 实机预览（正式 Windows IL2CPP + HybridCLR 包实拍）

| 游乐园全景 | 过山车与站台 | 雷阵雨闪电（双端同帧同步） |
|---|---|---|
| ![游乐园全景](docs/images/park_overview.jpg) | ![过山车](docs/images/park_coaster.jpg) | ![雷阵雨闪电](docs/images/weather_thunder.jpg) |

| 雨后彩虹 | M 键全岛大地图 | 横屏触屏模拟（`--touch`） |
|---|---|---|
| ![雨后彩虹](docs/images/weather_rainbow.jpg) | ![全岛大地图](docs/images/park_bigmap.jpg) | ![横屏触屏HUD](docs/images/touch_hud.jpg) |

---

## 核心特性

- **帧同步内核（`com.lobbysync.core`）**：纯 C# `Fix64` 定点数与确定性物理（动态箱/球、运动平台、传送带、触发区、抓举投掷、`NoCollide` 防挤占），支持 KCP、RFC 6455 WebSocket、双协议融合监听（`CompositeServerTransport`）与进程内假网络（Loopback），具备入场票据、状态哈希校验、快照纠偏与中途加入/断线补帧恢复。
- **TEngine 商业框架集成**：接入 `Procedure` 启动链路、`Fsm` 状态机、`YooAsset` 资产加载、`UIModule`（12 个代码生成的 uGUI 窗口）、`GameEvent` 源生成事件、`GameModule.Audio` 音量总控、`HybridCLR` 热更新以及 `Luban` 配置表（前后端共读 70 字段 `party_*.bytes` 并做登录哈希 `7f182a2693089c38` 校验）。
- **主城与东侧游乐园（10 种设施）**：保留出生广场、传送带、渡船、电梯与沙地“抢金币”玩法，并扩展跨海大桥、大门及 10 种游乐设施——滑梯、双人秋千（支持后推切线飞出）、64 点闭合轨道过山车、6 米玻璃栈道、蹦床、小房子、咖啡厅（柜台取饮）、小超市（货架与收银台）、水上乐园（深浅水/游泳/水滑梯/喷泉上托）与假山（穿行山洞+洞内禁跳）；内置室内镜头穿墙淡出与 `MinimapUI` 小地图 / 大地图。
- **纯确定性天气系统**：`WeatherAt(frame)` 由 7 段 13800 帧（7 分 40 秒）时间表从帧号直接推演，支持晴/多云/小雨/雷阵雨/彩虹平滑过渡、闪电与延迟雷声、自定义天空/雨丝/彩虹着色器及多轨音景渐变；支持服务端 `--weather` 锁定同步（`WeatherLock` 进快照与状态指纹）。
- **多端输入与平台抽象**：内置 `PlatformProfiles`（`DesktopPlatformProfile`、`MobilePlatformProfile`、`WebGLPlatformProfile` 及桌面 `--touch` 模拟）、虚拟摇杆/动作按钮/表情托盘/刘海屏 `SafeAreaFitter`。

---

## 目录结构

```text
PartyIslandTE/
├── UnityProject/                   # Unity 2022.3.62f1 工程
│   ├── Packages/
│   │   ├── com.lobbysync.core/     # 帧同步核心包 (Core / Kcp / WebSocket / Unity) [AOT]
│   │   ├── UniTask/                # 异步任务支持
│   │   ├── YooAsset/               # 资源管理
│   │   └── MCPForUnity/            # 编辑器辅助包
│   ├── Assets/
│   │   ├── TEngine/                # TEngine 运行时、编辑器与 Settings
│   │   ├── Launcher/               # 启动加载界面 [AOT]
│   │   ├── GameScripts/
│   │   │   ├── Procedure/          # 启动与热更加载流程 [AOT]
│   │   │   └── HotFix/
│   │   │       ├── GameProto/      # Luban 客户端配置代码 [热更]
│   │   │       ├── PartyLogic/     # 纯 C# 游戏规则、天气与 Park/ 游乐园 [热更]
│   │   │       └── GameLogic/      # 表现、视角、音效、输入/平台、12 个 UI 窗口 [热更]
│   │   ├── AssetRaw/               # 收集进 YooAsset 的模型、贴图、音频、着色器、UI 与 DLL
│   │   ├── ThirdParty/Kenney/      # CC0 角色/场景/音效/粒子与游乐园模型包
│   │   ├── Editor/PartyIsland/     # PartyIslandBuilder / PartyUIPrefabBuilder 构建器
│   │   └── Tests/                  # EditMode (62) 与 PlayMode (10) 自动化测试
├── Configs/GameConfig/             # Luban 配置定义 (Defines/party.xml) 与 Datas/party/*.json
├── Server/                         # .NET 7 独立服务端 (--party) 与多开机器人 (--party-bot)
├── TestRunner/                     # .NET 7 无头逻辑/物理/KCP/弱网回归与测量 (52 项)
├── TransportTests/                 # .NET 7 WebSocket / KCP 混合 / 假网 / 多进程测试 (6 项)
├── Tools/                          # Luban 生成脚本、天气贴图/音频/小地图生成脚本、assets.lock.json
└── docs/                           # 架构重构方案、玩法设计、TEngine 改动登记、资源清单与预览图
```

---

## 快速开始

### 环境要求

- **Unity**：`2022.3.62f1`（Windows IL2CPP + HybridCLR 打包需安装 Windows Build Support (IL2CPP)）
- **.NET SDK**：`.NET 7.0`（用于运行独立服务端与命令行测试套件）
- **Python 3**（可选）：仅重新生成程序纹理/音频/小地图底图或拉取 `Kenney` 素材缓存时需要

### 1. 运行 .NET 无头回归测试

```powershell
# 全量规则、游乐园设施、130s 真实 KCP 与弱网测试（52 项，约 5 分钟）
dotnet build TestRunner -c Release
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll

# 按关键字快速过滤测试（例如只测游乐园或配置一致性）
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll 游乐园
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll 派对小岛·配置

# 规则耗时、机器人行为统计与确定性指纹检查
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll --step-cost
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll --bot-stats
dotnet TestRunner/bin/Release/net7.0/LobbySync.TestRunner.dll --measure

# WebSocket / KCP 混合、进程内假网络、多进程与弱网测试（6 项，约 3 分钟）
dotnet run -c Release --project TransportTests/LobbySync.TransportTests.csproj
```

### 2. 启动独立 .NET 服务端与机器人

```powershell
dotnet build Server -c Release

# 同时监听 KCP (7800/7801 UDP) 与 WebSocket (7800/7801 TCP)
.\Server\bin\Release\net7.0\LobbySync.Server.exe --party --port 7800

# 启动独立机器人客户端加入（支持 --transport kcp 或 ws）
.\Server\bin\Release\net7.0\LobbySync.Server.exe --party-bot 小蛋Bot 60 --port 7800 --transport ws
```

### 3. 在 Unity 中测试、生成界面与打包

1. 用 Unity `2022.3.62f1` 打开 `UnityProject/`，启动场景为 `Assets/Scenes/main.unity`。
2. 编辑界面或资源后，可通过菜单或命令行重新生成预制体与构建正式包：
   - 生成界面 Prefab：`LobbySync/派对小岛/生成界面 Prefab`（方法 `PartyUIPrefabBuilder.BuildAllMenu`）
   - 正式 Windows IL2CPP + HybridCLR 一键打包：`PartyIslandBuilder.BuildWindowsFormalHybrid`，输出至 `Builds/Windows/PartyIslandTE.exe`（本地打包目录在 `.gitignore` 中忽略）。
3. 命令行运行 Unity 自动化测试：
   ```powershell
   # EditMode 测试（62 项；不要加 -quit，否则初始化后直接退出、不会真正执行测试）
   Unity.exe -batchmode -nographics -projectPath UnityProject -runTests -testPlatform EditMode -testResults editmode.xml -logFile editmode.log

   # PlayMode 测试（10 项：9 通过 + 1 手动辅助 Explicit 跳过；注意 PlayMode 不要加 -quit）
   Unity.exe -batchmode -projectPath UnityProject -runTests -testPlatform PlayMode -testResults playmode.xml -logFile playmode.log
   ```

### 4. 客户端启动参数与操作按键

打包后的 `PartyIslandTE.exe` 支持以下常用参数：

```powershell
# 直接双击默认单开本地服 + 机器人；双开第二个窗口会自动作为客户端连入本机 7800 端口
PartyIslandTE.exe

# 连接独立服务端（不再本机附带机器人）
PartyIslandTE.exe --connect 127.0.0.1 --port 7800 --bots 0 --transport kcp

# 锁定天气测试（0=晴, 1=多云, 2=小雨, 3=雷阵雨, 4=彩虹）
PartyIslandTE.exe --weather 3

# 桌面模拟横屏触屏控制（1890x810）
PartyIslandTE.exe --touch -screen-width 1890 -screen-height 810 -screen-fullscreen 0
```

| 操作 | 按键 / 方式 |
|---|---|
| 移动 / 冲刺 | `WASD` 或方向键 / 按住 `Shift` |
| 跳跃 / 下座 | `空格`（台阶需走跳；深水中冲出水面；秋千/座位按跳退出） |
| 翻滚冲撞 | `J` |
| 互动 / 抓举 / 投掷 | `K`（乘坐滑梯/秋千/过山车/椅子、拿取咖啡/商品、推秋千、举人与箱球） |
| 镜头旋转 / 仰视 / 缩放 | 鼠标右键拖动或 `Q` / `E`，滚轮缩放（支持仰视 -25° 看天空与天气） |
| 小地图 / 全岛大地图 | 按 `M` 键开关全岛大地图（跨海大桥在主城东北角） |
| 表情 / 聊天 / 设置菜单 | `1`~`4` / `回车` / `Esc` |

---

## 架构与热更边界

| 程序集 / 模块 | 位置 | 热更 | 说明 |
|---|---|---|---|
| `LobbySync.Core` / `Kcp` / `WebSocket` / `Unity` | `UnityProject/Packages/com.lobbysync.core` | AOT（主包） | 帧同步核心、固定点物理、KCP 与 WebSocket 传输 |
| `TEngine` / `Launcher` / `Procedure` | `UnityProject/Assets/` | AOT（主包） | 启动链、YooAsset、HybridCLR 加载与全局管理器 |
| `GameProto` | `HotFix/GameProto` | **是（热更）** | Luban 生成的配置读取代码 |
| `PartyLogic` | `HotFix/PartyLogic` | **是（热更）** | 纯 C#（`noEngineReferences: true`），与 `.NET` 服务端源码共用 |
| `GameLogic` | `HotFix/GameLogic` | **是（热更）** | 表现层、天气视图、游乐园视图、音频、输入/平台、12 个 UI 窗口 |

---

## 文档索引

更多设计细节与改动记录请参阅 [docs/README.md](docs/README.md)：

- [架构重构方案](docs/重构方案.md)
- [第三阶段玩法设计（节奏、天气、游乐园与 Luban 配置）](docs/玩法设计.md)
- [TEngine 原工程改动登记](docs/TEngine改动登记.md)
- [迁移与构建踩坑记录](docs/迁移与构建踩坑记录.md)
- [美术方向与界面规范](docs/美术方向与界面规范.md) · [资源清单与 CC0 来源](docs/资源清单.md)
- [游乐园逻辑说明](docs/park_logic_notes.md) · [WebSocket 与混合传输说明](docs/transport_notes.md)

---

## 已知局限与后续规划

- **Android 与 WebGL 出包刻意延后**：代码已完成 `PlatformProfiles` 抽象与 `LobbySyncWebSocket.jslib` 源码准备，但未安装目标平台 Unity 模块、未出端包，也未在真机/浏览器实跑及内置开源中文字体。
- **热更与验证范围**：当前资源与热更字节均内置离线运行，未搭建远端 HTTP CDN 演练在线下载；调慢后的操作手感与程序合成音频尚待人工佩戴耳机进一步试听微调。
- **第三方许可**：框架基于 [TEngine](https://github.com/ALEXTANGXIAO/TEngine)、YooAsset、HybridCLR、Luban、UniTask、`kcp2k`（MIT）搭建；第三方角色/道具/音效素材来自 [Kenney.nl](https://kenney.nl/)（CC0 1.0）。
