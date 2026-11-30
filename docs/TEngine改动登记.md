# TEngine 改动登记

骨架来源：`D:\Project\WorkProject\TEngine`（git 分支 local，commit ad3daa04）。
原则：尽量不改 TEngine 自有文件；凡改动登记在此。

## 对 TEngine 原文件的改动

| 文件 | 改了什么 | 为什么 |
|---|---|---|
| `UnityProject/ProjectSettings/ProjectSettings.asset` | `companyName` DefaultCompany→LobbySyncDemo；`productName` Unity→PartyIslandTE | 与存档版 PartyIsland 的 PlayerPrefs/安装标识隔离（重构方案第八节） |
| `UnityProject/Packages/manifest.json` | 加 `"com.unity.test-framework": "1.1.33"`；加 `"testables": ["com.lobbysync.core"]` | EditMode 测试需要测试框架；让包内 Tests.Shared 程序集进入测试编译 |
| `UnityProject/Assets/TEngine/Settings/UpdateSetting.asset` | `HotUpdateAssemblies` 改为 `GameProto.dll, PartyLogic.dll, GameLogic.dll`；`AOTMetaAssemblies` 追加 `LobbySync.Core.dll, LobbySync.Kcp.dll, LobbySync.Unity.dll` | 热更程序集清单按重构方案第二节 |
| `UnityProject/ProjectSettings/HybridCLRSettings.asset` | `hotUpdateAssemblies` 加 `PartyLogic` | 与 UpdateSetting 同步 |
| `UnityProject/Assets/GameScripts/HotFix/GameLogic/GameLogic.asmdef` | references 追加 PartyLogic、LobbySync.Core、LobbySync.Kcp、LobbySync.Unity（GUID 引用，沿用原风格） | GameLogic 要能用规则层和同步框架 |
| `Configs/GameConfig/Defines/builtin.xml` | 5 个 vector bean 加 `group="c,s,e"` | Luban v2.1.0 只导出 group 命中目标的 bean；原文件无 group → `GameConfig.vector2` 等不生成，`ExternalTypeUtil.cs` 编译失败（CS0234）。补上 group 后正常生成 |

## 新增文件（非 TEngine 原文件）

- `Packages/com.lobbysync.core/`：从 UnityLobbySync 复制的嵌入式包（含 .meta，GUID 与旧工程一致）。
- `Assets/GameScripts/HotFix/PartyLogic/`：规则代码（原 `Assets/Demo/PartyIsland/Logic`，命名空间未改），新 asmdef `PartyLogic`（引用 LobbySync.Core，noEngineReferences=true）。
- `Assets/GameScripts/HotFix/PartyLogic.Tests/`：`PartyTestCases.cs`（默认端口 7780/7781→7810/7811），新 asmdef `PartyLogic.Tests`（沿用旧 PartyIsland.Tests 的 defineConstraints/约束）。
- `Assets/Tests/EditMode/`：EditMode 包装类 `PartyIslandEditTests.cs` + `LobbySync.DemoEditTests.asmdef`（引用改指 PartyLogic/PartyLogic.Tests）。
- `Assets/Samples/LobbyDemoLogic/`、`Assets/Samples/Minimal/`：命令行测试和服务端引用的示例逻辑源码（含原 asmdef）。
- `TestRunner/`、`Server/`：.NET 7 工程，csproj 链接路径指向 UnityProject 内源码；端口全部改到 7800/7801（服务端）与 7820–7863（测试）。
- `Configs/GameConfig/`：原样复制 TEngine；`Tools/`：FileServer、GameEventSourceGenerator 原样复制；`Tools/luban-src/`（git 克隆，不入库）编译出 `Tools/Luban/Luban.dll`（luban v2.1.0 tag，net7.0，本机 .NET SDK 7.0.202）。
- Luban 生成物：`Assets/GameScripts/HotFix/GameProto/GameConfig/`（代码 + ConfigSystem.cs / ExternalTypeUtil.cs）、`Assets/AssetRaw/Configs/bytes/item_tbitem.bytes`。

## 未改的部分

- `Assets/TEngine/`、`Assets/Launcher/`、`Assets/GameScripts/GameEntry.cs`、`Assets/GameScripts/Procedure/`：原样。
- HybridCLR 保持 gitee git 包引用（首次导入已正常解析，未走嵌入式兜底）。

| `UnityProject/Assets/Editor/AssetBundleCollector/AssetBundleCollectorSetting.asset` | 追加收集组：AssetRaw（Scenes/Configs/Textures/Audios/UI/Shaders/Materials/Models/Fonts）、AssetArt、ThirdParty/Kenney | 第二批资源目录要进 YooAsset 包 |
| `UnityProject/Assets/TEngine/Settings/Prefab/UIRoot.prefab` | CanvasScaler `m_ReferenceResolution` 改 1600×900、`m_ScreenMatchMode` 改 1（Expand） | 派对小岛界面按 1600×900 基准 Expand 缩放（与存档版一致） |
| `UnityProject/Assets/TEngine/Settings/Prefab/GameEntry.prefab` | Debugger 组件 `activeWindow` 改 2（OnlyOpenInEditor） | 打包截图不带调试浮层 |

## 第二批新增文件（非 TEngine 原文件）

- `Assets/GameScripts/HotFix/GameLogic/Party/`：派对小岛玩法迁移——PartyGame（MonoBehaviour 入口+Update 驱动）、PartySession（本机服务端+机器人+本地客户端，端口 7800/7801）、PartyFlow（GameModule.Fsm 三态：FlowLoad→FlowLogin→FlowIsland）、PartyHud（facade 转接 UIWindow）、UI/Windows 下 10 个 UIWindow（LoginUI/IslandHudUI/MiniGameUI/ResultUI/SettingsUI/MenuUI/ToastUI/OverlayUI/NameplateLayer/PartyLoadingUI，均带 [Window]）、UI/PartyUIBuilder（运行时窗口节点工具）、World/PartyWorldView.*（partial 拆：WorldBuilder/ActorView/PropView/DecorView/FxPool/WorldAudio/CameraRig）、Party/Events/PartyEvents.cs（INetEvent/IWorldEvent/ISettingsEvent，GameLogic 命名空间）、Platform/IPlatformProfile.cs+PlatformProfiles.cs（桌面实现，条件编译）、PartyShotDirector（UniTask 化）、PartySettings（PlayerPrefs 前缀 PartyIslandTE.）、PartyAudio/PartyFx/PartyInputSource/PartyMeshes/PartyCatalog。
- `Assets/GameScripts/HotFix/GameLogic/GameApp.Party.cs`：GameApp partial，Entrance 后 StartParty() 起 PartyGame（示例 BattleMainUI 不再打开，示例文件保留）。
- `Assets/Editor/PartyIsland/`：PartyIslandBuilder.cs（材质/模型/场景/PartyCatalog 生成 + Luban→YooAsset→BuildPlayer 全链）、PartyUIPrefabBuilder.cs（把 PartyUIBuilder 布局跑成 Prefab，m_ 前缀命名）、KenneyImportSettings.cs。
- `Assets/AssetRaw/`：Scenes/PartyIsland.unity、Configs/PartyCatalog.asset、Textures/Audios/UI/Shaders/Materials/Models（程序生成资源）。
- `Assets/ThirdParty/Kenney/`：CC0 素材（含导入设置）。
- `Assets/Tests/PlayMode/`：PartyIslandPlayModeTests（7870 起端口）+ LobbySync.PlayModeTests.asmdef + UIDumpProbe（[Explicit] 调试探针）。
- `Tools/run_layout_shots.sh`：5 种比例布局截图脚本。

## 第二批关键取舍（写在这免得翻记录）

- 窗口 Prefab 原第二批只挂 Canvas（不带 CanvasScaler/GraphicRaycaster）；**后续收口提交中已修正**：可交互窗口统一挂 `GraphicRaycaster` 并整棵树设为 `UI` 第 5 层（纯展示层不挂射线检测），缩发放 UIRoot。
- batchmode 生成 Prefab 的坑与修法、动态字体资产不能进 YooAsset 的坑与修法，均整理在 `docs/迁移与构建踩坑记录.md` 与 `PartyUIPrefabBuilder.cs` 注释中。
- 音频：音乐/界面音走 GameModule.Audio；世界 3D 音效、限频、交叉淡化保留 PartyAudio 自实现（AudioModule 不支持 3D 位置和限频），音量统一以 GameModule.Audio 的 Music/Sound/UISound 为准。
- 事件：INetEvent/IWorldEvent/ISettingsEvent 走 [EventInterface]+GameEvent 源生成（接口在 GameLogic 命名空间），界面内用 AddUIEvent。

## 第三批：HybridCLR 启用 + 节奏/排名/镜头（A+B）

### TEngine 原文件改动
- `UnityProject/ProjectSettings/ProjectSettings.asset`：各平台 define 追加 `ENABLE_HYBRIDCLR`（`BuildDLLCommand.EnableHybridCLR` 自动写入）。
- `UnityProject/ProjectSettings/HybridCLRSettings.asset`：`enable` 置 1（同一命令设置）。
- `UnityProject/Assets/GameScripts/Procedure/` 未改；加载逻辑即 `ProcedureLoadAssembly` 原生流程。

### 新增（本工程文件，非 TEngine 原文件）
- `PartyLogic/PartyConfig.cs`：纯数据配置 + `Default` + FNV-1a `ComputeHash()`。
- `GameLogic/Party/PartyConfigLoader.cs`：从 Luban `Tables` 解 PartyConfig；客户端经 ConfigSystem+YooAsset 读 bytes，服务端/TestRunner 读 `Server/GameConfig/*.bytes`。
- `Configs/GameConfig/Defines/party.xml`：TbTuning/TbMiniGame/TbWeather/TbFacility 四表。
- `Tools/gen_config.sh`：一键跑 client+server 两侧 Luban 生成。
- `UnityProject/doskey.bat`：Bee 编译节点环境隔离导致用户 cmd AutoRun 里的 `doskey` 找不到而全节点失败，工程根的 shim 借 cmd "先搜当前目录" 规则满足 AutoRun（详见 memory 问题 7）。
- `PartyIslandBuilder` 新增：`BuildHybridDlls`（GenerateAll+CompileDll+拷 DLL 到 AssetRaw/DLL）、`BuildDevHybrid`（一条龙）、`BuildWindowsPlayerIL2CPP`；`BuildWindowsPlayer` 重构出 `BuildPlayerImpl(backend, output)`。
- `Assets/AssetRaw/DLL/*.dll.bytes`：10 个 AOT 补充元数据 dll + 3 个热更 dll（GameProto/PartyLogic/GameLogic）。
- `PartyRpc.Login` 增加 config 哈希校验：客户端发 `PartyConfig.ComputeHash()`，服务端不一致则 `OnJoinRejected`。

### 关键事实
- 启用后所有播放器构建被 `CheckSettings` 强制 IL2CPP（Mono 只存在于编辑器和禁用 HybridCLR 的分支）。
- 热更程序集不进包体：`ScriptingAssemblies.json` 仅保留名字供反序列化，`GameAssembly.dll` 不含 GameProto/PartyLogic/GameLogic 代码；运行时日志 `LoadAssetSuccess, assetName: [ GameLogic.dll ]` + `Assembly [ GameLogic ] loaded` 证明从 YooAsset 加载。


## 四、后续合入（里程碑 2~6）及对上文“未修改 TEngine”描述的勘误

1. **勘误说明（对早期章节自相矛盾处的统一澄清）**：
   - 上文“未修改目录”一栏原误将 `Assets/TEngine/Settings/` 写入其中，现正式更正为：**`Assets/TEngine/Runtime/` 与 `Assets/TEngine/Editor/` 源码、`Assets/GameScripts/Procedure/`、`Assets/GameScripts/GameEntry.cs` 以及 `Assets/Launcher/` 未改**；而 **`Assets/TEngine/Settings/` 实际共修改 3 个资产文件**：
     1. `Assets/TEngine/Settings/UpdateSetting.asset`：登记热更程序集（`GameProto.dll`、`PartyLogic.dll`、`GameLogic.dll`）与 AOT 补充元数据清单（后追加 `LobbySync.WebSocket.dll`）。
     2. `Assets/TEngine/Settings/Prefab/GameEntry.prefab`：调整 Debugger 模块仅在编辑器环境下激活，避免打包运行自带调试浮层。
     3. `Assets/TEngine/Settings/Prefab/UIRoot.prefab`：将 UI 基准分辨率设為 1600×900。
   - `ProjectSettings/HybridCLRSettings.asset` 随后续新增 `LobbySync.WebSocket` 同步补充了元数据配置；`HotFix/GameProto/GameConfig/party.Facility.cs` 由 Luban 重新导出设施配置字段（`TbFacility`）。

2. **里程碑 2~6 主工程新增/改动摘要（全部在框架包、热更目录或 `Editor/PartyIsland/` 业务侧，不改 TEngine 核心）**：
   - **同步框架包扩展（`Packages/com.lobbysync.core/`）**：新增 `Runtime/WebSocket/` 程序集（`LobbySync.WebSocket.asmdef`、RFC 6455 `WebSocketServerTransport`、`WebSocketClientTransport`、`WebGLWebSocketClientTransport`、`Plugins/WebGL/LobbySyncWebSocket.jslib`）、`Runtime/Core/Net/CompositeServerTransport.cs`，以及 `FixPhysicsWorld.cs` 的 `NoCollide` 乘坐防挤标记。
   - **配置与工具链（`Configs/GameConfig/`、`Tools/`）**：补充 `TbWeather`（7 段 13800 帧）、`TbFacility`（16 项设施参数）并重新生成客户端 `AssetRaw/Configs/bytes` 与服务端 `Server/GameConfig/`；新增 `Tools/gen_weather_textures.py`、`gen_weather_audio.py`、`gen_minimap.py`。
   - **热更规则与表现扩展（`HotFix/PartyLogic/`、`HotFix/GameLogic/Party/`）**：合入 `PartyWeather`、`Party/Park/`（10 种游乐设施 + 170 静态盒关卡）、`WeatherView` + `Shaders/`（`PartyWeatherSky`、`PartyRain`、`PartyRainbow`）、`PartyWorldView.Park` + `ParkOcclusionMath`、`MinimapUI`、`TouchControlsUI`、`Party/Input/`（`TouchInput`、`KeyboardMouseInput`、`SafeAreaFitter`）、统一 `Platform/PlatformProfiles`（Desktop/Mobile/WebGL）。
   - **正式打包入口（`Assets/Editor/PartyIsland/PartyIslandBuilder.cs`）**：新增 `BuildWindowsFormalHybrid` 正式打包入口（强制 IL2CPP + 生成 HybridCLR 热更 DLL & AOT 元数据 + 输出到 `../Builds/Windows/PartyIslandTE.exe`），以及 `PartyUIPrefabBuilder` 新增 `MinimapUI`、`TouchControlsUI` Prefab 生成。
