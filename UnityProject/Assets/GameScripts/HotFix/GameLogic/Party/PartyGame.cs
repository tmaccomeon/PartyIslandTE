using Cysharp.Threading.Tasks;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 派对小岛的总指挥：一个 MonoBehaviour，由 GameApp.Party 在登录流程里创建。
    /// 负责读命令行和本地设置、创建会话（服务端 + 机器人 + 本地客户端）、
    /// 登录前的预览世界、登录、每帧驱动网络/输入/画面/界面、自动退出和截图。
    /// </summary>
    public sealed class PartyGame : MonoBehaviour
    {
        /// <summary>资源目录（FlowLoad 载入后可用）。</summary>
        public static PartyCatalog Catalog { get; private set; }
        /// <summary>把资源目录交回（FlowLoad 载入后调用）。</summary>
        public static void SetCatalog(PartyCatalog catalog) => Catalog = catalog;

        readonly PartySession session = new PartySession();
        IFsm<PartyGame> fsm;
        FlowLogin flowLogin;
        FlowIsland flowIsland;
        PartyInputSource inputSource;
        IPartyInput inputDevice;
        IPlatformProfile platform;
        PartyShotDirector shotDirector;
        PartyWorldView view;
        PartyHud hud;
        Camera fallbackCamera;

        /// <summary>测试注入的输入（优先于键盘）。</summary>
        public System.Func<PartyInput> InputOverride;
        /// <summary>测试模式下即使给了 InputOverride 也让角色“表现先行”。</summary>
        public bool LeadWithOverride;
        double quitAfterSeconds;
        bool started;
        bool firstFrameLogged;
        bool perfClock;
        float clockTimer;
        bool joiningRemote;
        float remoteConnectTimer;
        PartyInput localInput;

        public bool Initialized => started;
        public PartyClient LocalClient => session.LocalClient;
        public PartyWorldView View => view;
        public PartyHud Hud => hud;
        public PartySession Session => session;
        public IPlatformProfile Platform => platform;
        public IPartyInput InputDevice => inputDevice;

        /// <summary>由 GameApp.Party 创建后调用：建流程状态机，从预载开始。</summary>
        public void StartFlow()
        {
            flowLogin = new FlowLogin();
            flowIsland = new FlowIsland();
            fsm = GameModule.Fsm.CreateFsm<PartyGame>("Party", this, new FlowLoad(), flowLogin, flowIsland);
            fsm.Start<FlowLoad>();
        }

        /// <summary>测试注入的命令行（优先于真实的进程参数）。</summary>
        public static string[] CommandLineOverride;

        /// <summary>入口：解析命令行，起服务端和机器人，造预览世界，打开登录界面。</summary>
        public void BeginLogin(string[] args)
        {
            if (CommandLineOverride != null) args = CommandLineOverride;
            for (int i = 0; i < args.Length; i++)
                if (args[i] == "--touch" || args[i] == "--shots-touch")
                {
                    PlatformProfiles.Override = PlatformProfiles.DesktopTouch();
                    break;
                }
            platform = PlatformProfiles.Current;
            PartySettings.Prefix = "PartyIslandTE.";
            PartySettings.Load();
            PartySettings.ApplyQuality();

            inputSource = platform.CreateInputSource();
            inputDevice = (inputSource as PartyInputAdapter)?.Device;
            Debug.Log("[PartyIsland] 平台画像：" + platform.Name + "（触屏=" + platform.UseTouchControls + "，输入=" + (inputDevice != null ? inputDevice.GetType().Name : "null") + "）");
            shotDirector = PartyShotDirector.Create(this);
            PartyWeatherSource.Reset();
            ApplyCommandLine(args);      // 含 --weather N（写入服务端 WeatherLock，经快照同步）

            session.Start();
            if (!session.CliConnectRequested) session.StartLanDiscovery();
            hud = new PartyHud(platform.CreateUIFont(), session);
            hud.OnLogin = Login;
            hud.OnJoinLanRoom = JoinLanRoom;
            hud.OnReturnToLogin = ReturnToLogin;
            hud.OnChatSubmit = text => LocalClient?.SendChat(text);
            hud.OnEmote = emote => inputSource.QueueEmote(emote);
            hud.OnSound = sound => view?.PlayUi(sound);
            hud.OnQuit = QuitGame;
            hud.IsAerialActive = () => view != null && view.Aerial.Active;
            hud.ViewProvider = () => view;
            hud.OnInteractRequested = TriggerLocalInteract;
            hud.OnAppearanceSaved = packed => LocalClient?.SendAppearance(packed);
            hud.OnPetSaved = (kind, color, petName) => LocalClient?.SendPet(kind, color, petName);
            hud.OnPetActionRequested = HandleLocalPetAction;
            hud.OnGoHomeRequested = () =>
            {
                if (view != null && view.Alive && view.VehicleDriveActive) view.ExitVehicle(hud);
                inputSource?.QueueButton(PartyInput.GoHome, 0.15f);
                hud?.Toast("已回到梦幻家园，快进小屋看看吧！");
            };
            string[] islandNames = { "", "主城广场", "东游乐园", "西海滨岛", "北天空岛", "南商场岛", "梦幻家园", "极速赛车岛" };
            hud.OnWarpRequested = island =>
            {
                if (view != null && view.Alive && view.VehicleDriveActive) view.ExitVehicle(hud);
                if (view != null && view.Alive && view.Aerial.Active) view.SetAerialMode(false);
                inputSource?.QueueWarp(island);
                if (island >= 1 && island < islandNames.Length)
                    hud?.Toast("彩虹传送 → " + islandNames[island] + "！");
            };
            hud.OnToggleAerial = ToggleAerialMode;
            hud.OnToggleAerialOrbit = () => { if (view != null && view.Aerial.Active) { view.Aerial.AutoOrbit = !view.Aerial.AutoOrbit; view.PlayUi("click"); } };
            hud.OnToggleAerialPhoto = () => { if (view != null && view.Aerial.Active) { view.Aerial.PhotoMode = !view.Aerial.PhotoMode; view.PlayUi("click"); } };
            hud.OnToggleRidePov = ToggleRidePov;
            hud.IsHostController = IsRoomHost;
            hud.OnTimePresetSelected = ApplyTimePreset;
            hud.OnWeatherPresetSelected = ApplyWeatherPreset;
            session.OnEnvironmentSynced = (fromId, myId, weather, time) =>
            {
                if (fromId != myId && hud != null && !hud.LoginVisible)
                    hud.Toast("已同步房主环境：" + PartyTimeOfDay.PresetName(time) + " · " + WeatherPresetName(weather));
            };
            session.OnHomeLayoutSynced = (fromId, myId, raw) =>
            {
                if (fromId == myId) return;
                if (IsRoomHost())
                {
                    PartySettings.Home.Deserialize(raw);
                    PartySettings.Save();
                }
                else
                {
                    PartySettings.ApplyRemoteHomeLayout(raw);
                }
                if (view != null && view.Alive) view.RebuildHomeFurniture(0);
            };
            session.OnWorldActionSynced = (fromId, myId, actionKind, param, xmm, ymm, zmm) =>
            {
                if (fromId == myId || view == null || !view.Alive) return;
                view.HandleRemoteWorldAction(fromId, actionKind, param, new Vector3(xmm * 0.001f, ymm * 0.001f, zmm * 0.001f));
            };
            hud.ShowLogin().Forget();

            if (session.BotCount > 0) ShowPreview();
            else
            {
                fallbackCamera = new GameObject("Fallback Camera").AddComponent<Camera>();
                fallbackCamera.clearFlags = CameraClearFlags.SolidColor;
                fallbackCamera.backgroundColor = new Color(0.36f, 0.66f, 0.97f);
            }
            started = true;
        }

        void ApplyCommandLine(string[] args)
        {
            session.ApplyCommandLine(args);
            for (int i = 0; i < args.Length; i++)
            {
                bool hasValue = i + 1 < args.Length;
                if (args[i] == "--perf") { shotDirector.EnablePerf(); perfClock = true; }
                else if (args[i] == "--quit-after" && hasValue) quitAfterSeconds = double.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                else if (args[i] == "--shots" && hasValue) shotDirector.Enable(args[i + 1]);
                else if (args[i] == "--shots-layout" && hasValue) shotDirector.EnableLayout(args[i + 1]);
                else if (args[i] == "--shots-uplook" && hasValue) shotDirector.EnableUpLook(args[i + 1]);
                else if (args[i] == "--shots-gameend" && hasValue) shotDirector.EnableGameEnd(args[i + 1]);
                else if (args[i] == "--shots-weather" && hasValue) shotDirector.EnableWeather(args[i + 1]);
                else if (args[i] == "--shots-weather-sync" && hasValue) shotDirector.EnableWeatherSync(args[i + 1]);
                else if (args[i] == "--shots-park" && hasValue) shotDirector.EnablePark(args[i + 1]);
                else if (args[i] == "--shots-touch" && hasValue) shotDirector.EnableTouch(args[i + 1]);
                else if (args[i] == "--shots-upgrade" && hasValue) shotDirector.EnableUpgrade(args[i + 1]);
                else if (args[i] == "--shots-polish" && hasValue) shotDirector.EnablePolish(args[i + 1]);
                else if (args[i] == "--shots-kids" && hasValue) shotDirector.EnableKids(args[i + 1]);
                else if (args[i] == "--shots-feedback" && hasValue) shotDirector.EnableFeedback(args[i + 1]);
                else if (args[i] == "--shots-home" && hasValue) shotDirector.EnableHome(args[i + 1]);
                else if (args[i] == "--shots-detail" && hasValue) shotDirector.EnableDetail(args[i + 1]);
                else if (args[i] == "--shots-quality2" && hasValue) shotDirector.EnableQuality2(args[i + 1]);
                else if (args[i] == "--shots-audit" && hasValue) shotDirector.EnableAudit(args[i + 1]);
                else if (args[i] == "--shots-fix4" && hasValue) shotDirector.EnableFix4(args[i + 1]);
                else if (args[i] == "--shots-lan" && hasValue) shotDirector.EnableLan(args[i + 1]);
                else if (args[i] == "--shots-feat3" && hasValue) shotDirector.EnableFeat3(args[i + 1]);
                else if (args[i] == "--shots-pov" && hasValue) shotDirector.EnablePov(args[i + 1]);
                else if (args[i] == "--shots-race" && hasValue) shotDirector.EnableRace(args[i + 1]);
                else if (args[i] == "--shots-revamp" && hasValue) shotDirector.EnableRevamp(args[i + 1]);
                else if (args[i] == "--time" && hasValue && int.TryParse(args[i + 1], out int timePreset))
                    PartyWeatherSource.TimeOverride = timePreset;
                else if (args[i] == "--replay-hash" && hasValue)
                {
                    // 确定性回放：6000 帧固定输入每 100 帧一个状态指纹，写完退出（验证各端一致用）
                    string replayPath = args[i + 1];
                    PartyReplay.WriteFingerprints(replayPath);
                    Debug.Log("[PartyIsland] 确定性回放指纹已写到 " + replayPath);
                    Application.Quit();
                }
                else if (args[i] == "--dump-ui") DumpUI();
            }
        }

        /// <summary>--dump-ui：6 秒后把每个 Canvas/Graphic 的状态打出来，查界面不显示的问题。</summary>
        async void DumpUI()
        {
            await Cysharp.Threading.Tasks.UniTask.Delay(System.TimeSpan.FromSeconds(6));
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>(true))
            {
                RectTransform r = c.transform as RectTransform;
                Debug.Log("[探针] canvas=" + Full(c.transform) + " root=" + c.isRootCanvas + " mode=" + c.renderMode +
                          " cam=" + (c.worldCamera != null ? c.worldCamera.name : "null") + " order=" + c.sortingOrder +
                          " layer=" + c.gameObject.layer + " scale=" + (r != null ? r.lossyScale.ToString() : "-") +
                          " rect=" + (r != null ? r.rect.ToString() : "-") + " active=" + c.gameObject.activeInHierarchy + " enabled=" + c.enabled);
            }
            foreach (var g in Object.FindObjectsOfType<UnityEngine.UI.Graphic>(true))
            {
                RectTransform r = g.transform as RectTransform;
                Debug.Log("[探针] graphic=" + Full(g.transform) + " rect=" + r.rect + " lossy=" + r.lossyScale +
                          " active=" + g.gameObject.activeInHierarchy + " raycast=" + g.raycastTarget + " sprite=" + (g is UnityEngine.UI.Image im && im.sprite != null ? im.sprite.name : "-") + " font=" + (g is UnityEngine.UI.Text tx && tx.font != null ? tx.font.name : "null"));
            }
            string Full(Transform t) { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
        }

        /// <summary>登录前：用第一个机器人的视角慢慢绕着小岛看，当作登录界面的背景。</summary>
        void ShowPreview()
        {
            view = new PartyWorldView(session.GetBotClient(0), Catalog)
            {
                OverviewPosition = new Vector3(4f, 24f, -36f),
                OverviewTarget = new Vector3(4f, 0f, -1f),
                MuteWorld = true
            };
            view.Camera.transform.position = view.OverviewPosition.Value;
            view.Camera.transform.LookAt(view.OverviewTarget);
        }

        /// <summary>登录：创本地客户端，换上正式的画面层，从俯瞰全岛落到自己身后。</summary>
        public void Login(string playerName) => Login(playerName, -1, -1);

        public void Login(string playerName, int color, int look)
        {
            if (session.LocalClient != null) return;
            Vector3 fromPosition = new Vector3(2f, 17f, -27f);
            Quaternion fromRotation = Quaternion.LookRotation(new Vector3(0f, -17f, 26f));
            session.StopLanDiscovery();
            if (view != null)
            {
                fromPosition = view.Camera.transform.position;
                fromRotation = view.Camera.transform.rotation;
                view.Dispose();
            }
            if (fallbackCamera != null) { Destroy(fallbackCamera.gameObject); fallbackCamera = null; }

            PartyClient client = session.Login(playerName, color, look);
            view = new PartyWorldView(client, Catalog) { InputDevice = inputDevice };
            view.Camera.transform.SetPositionAndRotation(fromPosition, fromRotation);
            view.Rig.BlendFrom(fromPosition, fromRotation, 2.4f);      // 开场运镜：从俯瞰全岛慢慢落到自己身后
            view.OnEvent = (e, at) => hud.HandleWorldEvent(e, at, client, view);

            flowLogin.GoIsland();
            hud.ShowGame(inputDevice as TouchInput).Forget();
            if (session.JoinedExisting) hud.AddSystemLine("已加入本机正在运行的小岛（先开的那个窗口是主机，关掉它这边会断线）。");
            else if (session.JoinedLanRoom) hud.AddSystemLine("正在连接局域网房主 " + session.ServerHost + " …");
            else if (session.IsHostingLan && !string.IsNullOrEmpty(session.LocalLanIp))
                hud.AddSystemLine("同 Wi-Fi 房间已开启 · 本机 IP：" + session.LocalLanIp);
            if (session.IsHostingLan) session.StartLanBroadcast(playerName);
            hud.AddSystemLine("欢迎登岛！沙地 2 人开赛，按 M 打开七岛地图传送");
            view.PlayUi("start");
        }

        /// <summary>从登录页局域网弹窗加入同 Wi-Fi 好友或指定 IP 房间。</summary>
        public void JoinLanRoom(string host, int port, string playerName, int color, int look)
        {
            if (session.LocalClient != null) return;
            if (view != null) { view.Dispose(); view = null; }
            session.SwitchToRemoteClient(host, port);
            joiningRemote = true;
            remoteConnectTimer = 0f;
            Login(playerName, color, look);
            hud.ShowOverlay("正在连接房主 " + session.ServerHost + " …", true);
        }

        /// <summary>连房失败或房主断开时退回登录页并重开本地可玩房间。</summary>
        public void ReturnToLogin()
        {
            joiningRemote = false;
            remoteConnectTimer = 0f;
            if (view != null) { view.Dispose(); view = null; }
            PartyWeatherSource.Reset();
            PartySettings.RestorePersonalHomeLayout();
            hud.ResetToLogin();
            session.RestartAsLocalHost();
            flowIsland?.GoLogin();
            hud.ShowLogin().Forget();
            if (session.BotCount > 0) ShowPreview();
            else if (fallbackCamera == null)
            {
                fallbackCamera = new GameObject("Fallback Camera").AddComponent<Camera>();
                fallbackCamera.clearFlags = CameraClearFlags.SolidColor;
                fallbackCamera.backgroundColor = new Color(0.36f, 0.66f, 0.97f);
            }
        }

        void ToggleAerialMode()
        {
            if (view == null || !view.Alive) return;
            if (view.VehicleDriveActive)
            {
                hud?.Toast("请先按 F 下车再开启航拍");
                return;
            }
            bool next = !view.Aerial.Active;
            view.SetAerialMode(next);
            view.PlayUi(next ? "open" : "close");
        }

        void ToggleRidePov()
        {
            if (view == null || !view.Alive || !view.ToggleRideFirstPerson()) return;
            bool fp = view.VehicleDriveActive ? view.VehicleFirstPersonActive : view.RidePov.Active;
            hud?.Toast(fp ? "已切换第一视角（拖动画面自由环顾）" : "已切换第三视角");
        }

        void HandleLocalPetAction(int actionKind)
        {
            PartyClient c = session.LocalClient;
            if (c == null || view == null || !view.Alive) return;
            c.SendPetAction(actionKind);
            view.TriggerPetActionVisual(c.PlayerId, actionKind);
            if (!view.PetCameraActive && view.TryGetPetHeadPosition(c.PlayerId, out Vector3 headPos))
            {
                PartyPetInfo info = c.PetOf(c.PlayerId);
                string petName = PartyPet.DisplayName(in info);
                string msg = actionKind == PartyPet.ActionFeed ? "真好吃 ★" : (actionKind == PartyPet.ActionSpin ? "转圈圈 ♪" : "好开心 ♥");
                hud?.AddPetPopup(headPos, msg, PartyWorldView.PetCollarColors[PartyPet.ClampColor(info.Color)]);
                if (!string.IsNullOrEmpty(petName))
                    hud?.Toast("摸了摸「" + petName + "」，它开心地直摇尾巴！");
            }
        }

        void TriggerLocalInteract()
        {
            if (view == null || !view.Alive || !view.CurrentInteract.Valid) return;
            PartyInteractables.Execute(view.CurrentInteract, inputSource, view, hud);
        }

        static string WeatherPresetName(int weatherPreset)
        {
            switch (weatherPreset)
            {
                case 0: return "晴天";
                case 1: return "多云";
                case 2: return "小雨";
                case 3: return "雷雨";
                case 4: return "彩虹";
                default: return "自动循环";
            }
        }

        bool IsRoomHost() => session != null && session.Server != null;

        void ApplyTimePreset(int preset)
        {
            if (IsRoomHost() && LocalClient != null && LocalClient.PlayerId >= 0)
            {
                int curWeather = PartyWeatherSource.HasServerEnvironment
                    ? PartyWeatherSource.ServerWeatherOverride
                    : (PartyWeatherSource.LocalWeatherOverride >= -1 ? PartyWeatherSource.LocalWeatherOverride : -1);
                PartyWeatherSource.TimeOverride = preset;
                PartyWeatherSource.ServerWeatherOverride = curWeather;
                PartyWeatherSource.HasServerEnvironment = true;
                PartyWeatherSource.LocalWeatherOverride = -2;
                LocalClient.SendEnvironment(curWeather, preset);
                hud?.Toast("全房时段已同步：" + PartyTimeOfDay.PresetName(preset));
            }
            else
            {
                PartyWeatherSource.TimeOverride = preset;
                hud?.Toast(IsRoomHost()
                    ? "时段已切换：" + PartyTimeOfDay.PresetName(preset)
                    : "仅房主可同步全房 · 已本地预览：" + PartyTimeOfDay.PresetName(preset));
            }
        }

        void ApplyWeatherPreset(int preset)
        {
            int normalized = preset >= -1 && preset < PartyWeather.KindCount ? preset : -1;
            if (IsRoomHost() && LocalClient != null && LocalClient.PlayerId >= 0)
            {
                int curTime = PartyWeatherSource.TimeOverride;
                PartyWeatherSource.ServerWeatherOverride = normalized;
                PartyWeatherSource.HasServerEnvironment = true;
                PartyWeatherSource.LocalWeatherOverride = -2;
                LocalClient.SendEnvironment(normalized, curTime);
                hud?.Toast("全房天气已同步：" + WeatherPresetName(normalized));
            }
            else
            {
                PartyWeatherSource.LocalWeatherOverride = normalized == -1 ? (PartyWeatherSource.HasServerEnvironment ? -1 : -2) : normalized;
                hud?.Toast(IsRoomHost()
                    ? "天气已切换：" + WeatherPresetName(normalized)
                    : "仅房主可同步全房 · 已本地预览：" + WeatherPresetName(normalized));
            }
        }

        void CycleTimePreset()
        {
            int[] order = { (int)TimeOfDayPreset.Auto, (int)TimeOfDayPreset.Day, (int)TimeOfDayPreset.Sunset, (int)TimeOfDayPreset.Night };
            int idx = System.Array.IndexOf(order, PartyWeatherSource.TimeOverride);
            int next = order[(idx + 1) % order.Length];
            view?.PlayUi("click");
            ApplyTimePreset(next);
        }

        void CycleWeatherPreset()
        {
            int[] order = { -1, 0, 1, 2, 3, 4 };
            int idx = System.Array.IndexOf(order, PartyWeatherSource.EffectiveUiWeather);
            int next = order[(idx + 1) % order.Length];
            view?.PlayUi("click");
            ApplyWeatherPreset(next);
        }

        PartyInput ReadLocalInput()
        {
            if (InputOverride != null) return InputOverride();
            if (session.HasAutoPilot) return session.ReadLocalInput(inputSource, null, false);
            if ((inputSource == null || !inputSource.HasQueuedWarp) && view != null && view.TryConsumeDriveSyncInput(out PartyInput driveSync)) return driveSync;
            if (view != null && view.VehicleDriveActive) return default(PartyInput);
            if (view != null && (view.Aerial.Active || view.BalloonRideActive || view.PhotoCameraActive)) return default(PartyInput);

            // 键盘给的是“相对镜头”的方向，这里按相机的水平角换算成世界方向再发出去。
            // 相机角度只在本机用，发给服务器的输入里没有它。
            PartyInput input = inputSource.Read(hud.IsTyping || hud.MenuOpen);
            PartyCameraRig.InputToWorld(input.X, input.Z, view.Rig.Yaw, out sbyte worldX, out sbyte worldZ);
            if (view != null && view.Alive && !view.HomeSitActive && (worldX != 0 || worldZ != 0) && view.TryGetLocalActorPosition(out Vector3 lp))
            {
                Vector2 deflected = view.DeflectHomeFurnitureMove(lp, new Vector2(worldX / 127f, worldZ / 127f));
                worldX = (sbyte)Mathf.Clamp(Mathf.RoundToInt(deflected.x * 127f), -127, 127);
                worldZ = (sbyte)Mathf.Clamp(Mathf.RoundToInt(deflected.y * 127f), -127, 127);
            }
            input.X = worldX;
            input.Z = worldZ;
            return input;
        }

        void Update()
        {
            if (!started) return;
            double dt = Time.unscaledDeltaTime;
            if (!firstFrameLogged)
            {
                firstFrameLogged = true;
                Debug.Log("[性能] 启动到界面可操作 " + Time.realtimeSinceStartup.ToString("0.00") + " 秒");
            }

            hud.HandleKeys();
#if ENABLE_LEGACY_INPUT_MANAGER
            if (view != null && view.Alive && !hud.IsTyping && !hud.SettingsVisible && !hud.PauseVisible && !hud.BigMapOpen && !hud.LoginVisible)
            {
                if (Input.GetKeyDown(KeyCode.B) && !view.VehicleDriveActive)
                {
                    hud.OpenWardrobe();
                    view.PlayUi(hud.WardrobeVisible ? "open" : "close");
                }
                else if (Input.GetKeyDown(KeyCode.P) && !view.VehicleDriveActive)
                {
                    hud.OpenPet();
                    view.PlayUi(hud.PetVisible ? "open" : "close");
                }
                else if (Input.GetKeyDown(KeyCode.G) && !view.VehicleDriveActive)
                {
                    hud.OpenShop();
                    view.PlayUi(hud.ShopVisible ? "open" : "close");
                }
                else if (Input.GetKeyDown(KeyCode.H) && !view.Aerial.Active && !view.VehicleDriveActive)
                {
                    hud.OpenHome();
                    view.PlayUi(hud.HomeVisible ? "open" : "close");
                }
                else if (Input.GetKeyDown(KeyCode.C) && !view.Aerial.Active && !view.VehicleDriveActive && !hud.WardrobeVisible && !hud.PetVisible && !hud.ShopVisible && !hud.HomeVisible && !hud.ArcadeVisible && !hud.MailboxVisible)
                {
                    hud.OpenPhotoMode();
                    view.PlayUi(hud.PhotoVisible ? "open" : "close");
                }
                else if (!hud.WardrobeVisible && !hud.PetVisible && !hud.ShopVisible && !hud.HomeVisible && !hud.ArcadeVisible && !hud.MailboxVisible && !hud.PhotoVisible)
                {
                    if (Input.GetKeyDown(KeyCode.F)) TriggerLocalInteract();
                    else if (view.VehicleDriveActive && Input.GetKeyDown(KeyCode.H)) view.TriggerVehicleHorn();
                    else if (view.VehicleDriveActive && Input.GetKeyDown(KeyCode.R)) view.ResetActiveVehicle(hud);
                    else if (Input.GetKeyDown(KeyCode.M))
                    {
                        if (session.LocalClient != null && session.LocalClient.Sim.Phase != PartyGamePhase.Idle)
                            hud?.Toast("比赛进行中，本局结束后即可切换玩法！");
                        else
                        {
                            inputSource?.QueueButton(PartyInput.SwitchMode, 0.12f);
                            view.PlayUi("click");
                        }
                    }
                    else if (Input.GetKeyDown(KeyCode.Q) && !view.Aerial.Active && !view.BalloonRideActive && !view.VehicleDriveActive) hud.TriggerQuickToy();
                    else if (Input.GetKeyDown(KeyCode.T)) CycleTimePreset();
                    else if (Input.GetKeyDown(KeyCode.Y)) CycleWeatherPreset();
                    else if (Input.GetKeyDown(KeyCode.V))
                    {
                        if (!view.Aerial.Active && view.ToggleRideFirstPerson())
                        {
                            bool fp = view.VehicleDriveActive ? view.VehicleFirstPersonActive : view.RidePov.Active;
                            hud?.Toast(fp ? "已切换第一视角（拖动画面自由环顾）" : "已切换第三视角");
                        }
                        else
                            ToggleAerialMode();
                    }
                    else if (Input.GetKeyDown(KeyCode.Tab)) ToggleRidePov();
                    else if (view.Aerial.Active)
                    {
                        if (Input.GetKeyDown(KeyCode.R)) { view.Aerial.AutoOrbit = !view.Aerial.AutoOrbit; view.PlayUi("click"); }
                        if (Input.GetKeyDown(KeyCode.H)) { view.Aerial.PhotoMode = !view.Aerial.PhotoMode; view.PlayUi("click"); }
                    }
                }
            }
#endif
            if (inputDevice != null)
            {
                if (inputDevice is TouchInput touchDev)
                    touchDev.SuppressEmoteTray = view != null && view.Alive && (view.VehicleDriveActive || view.Aerial.Active);
                bool blocked = hud.IsTyping || hud.MenuOpen || hud.BigMapOpen;
                inputDevice.Tick(Time.unscaledDeltaTime, blocked);
                if (!hud.IsTyping && !hud.MenuOpen && inputDevice.OpenMapPressed) hud.ToggleBigMap();
                if (!hud.MenuOpen && !hud.BigMapOpen && inputDevice.OpenChatPressed) hud.ToggleTouchChat();
            }
            session.Update(dt);

            PartyClient client = session.LocalClient;
            if (client != null)
            {
                if (joiningRemote)
                {
                    if (client.Sync.State == SyncClientState.Running)
                    {
                        joiningRemote = false;
                        hud.ShowOverlay("", false);
                        hud.Toast("已成功加入局域网房间：" + session.ServerHost);
                    }
                    else
                    {
                        float prevTimer = remoteConnectTimer;
                        remoteConnectTimer += (float)dt;
                        if (remoteConnectTimer >= 10f && prevTimer < 10f && hud.IsConnectingOverlay)
                        {
                            hud.ShowOverlay(
                                "连接房主 " + session.ServerHost + " 超时\n请确认连在同一 Wi-Fi，且电脑防火墙允许派对小岛联网",
                                true);
                        }
                    }
                }
                if (client.Sync.State == SyncClientState.Running)
                {
                    if (view != null && view.Aerial.Active && client.Sim.Phase == PartyGamePhase.Playing)
                    {
                        PartyPlayer me = client.Sim.GetPlayer(client.PlayerId);
                        if (me != null && me.InGame)
                        {
                            view.SetAerialMode(false);
                            hud.Toast(MiniGameUI.ModeName(client.Sim.CurrentMode) + "开始，已切回角色视角");
                        }
                    }
                    PartyInput input = ReadLocalInput();
                    client.Sync.SetLocalInput(input);
                    bool manual = !session.HasAutoPilot && (InputOverride == null || LeadWithOverride);
                    if (view != null)
                    {
                        view.LocalMoveHint = manual ? Vector2.ClampMagnitude(new Vector2(input.X, input.Z) / 127f, 1f) : Vector2.zero;
                        view.LocalSprintHint = manual && input.Has(PartyInput.Sprint);
                    }
                }

                if (view != null)
                {
                    view.CameraInputBlocked = hud.IsTyping || hud.BigMapOpen || hud.SettingsVisible || hud.PauseVisible || hud.WardrobeVisible || hud.PetVisible || hud.ShopVisible || hud.ArcadeVisible || hud.MailboxVisible;
                    if (view.Alive) view.Render((float)client.Sync.InterpolationAlpha, Time.unscaledDeltaTime);
                }
                hud.Refresh(client, view, session.Server != null ? session.Server.Sync.PlayerCount : 0);
            }
            else if (view != null && view.Alive && session.BotCount > 0)
            {
                // 登录界面的背景：镜头慢慢绕岛转
                float angle = Time.unscaledTime * 0.07f;
                view.OverviewPosition = new Vector3(4f + Mathf.Sin(angle) * 38f, 24f, -1f - Mathf.Cos(angle) * 36f);
                view.Render((float)session.GetBotClient(0).Sync.InterpolationAlpha, Time.unscaledDeltaTime);
            }

            if (perfClock)
            {
                clockTimer += (float)dt;
                if (clockTimer >= 5f)
                {
                    clockTimer = 0f;
                    var serverWorld = session.Server?.Sync.GetLineWorld(1);
                    var c = session.LocalClient;
                    Debug.Log("[时钟] 真实 " + Time.realtimeSinceStartup.ToString("0.0") + " 秒" +
                        (serverWorld != null ? "，服务端第 " + serverWorld.Frame + " 帧" : "") +
                        (c != null ? "，客户端第 " + c.Sync.World.Frame + " 帧，应用 " + c.Sync.Stats.FramesApplied +
                            "，追帧 " + c.Sync.Stats.CatchUpFrames + "，积压 " + c.Sync.Backlog +
                            "，最大积压 " + c.Sync.Stats.MaxBacklog + "，卡顿 " + c.Sync.Stats.StallCount : ""));
                }
            }

            if (quitAfterSeconds > 0 && Time.realtimeSinceStartupAsDouble > quitAfterSeconds) QuitGame();
        }

        /// <summary>退出游戏（编辑器里停播放，打包版退进程）。</summary>
        void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnDestroy()
        {
            if (fsm != null) { GameModule.Fsm.DestroyFsm<PartyGame>("Party"); fsm = null; }
            hud?.Dispose();
            GameModule.UI.CloseUI<PartyLoadingUI>();
            view?.Dispose();
            session.Stop();
            if (Catalog != null)
            {
                GameModule.Resource.UnloadAsset(Catalog);  // 与 FlowLoad 的 LoadAssetAsync<PartyCatalog> 成对
                Catalog = null;
            }
            PlatformProfiles.Override = null;
        }

        void OnApplicationFocus(bool focus)
        {
            AudioListener.volume = focus || !PartySettings.MuteOnFocusLoss ? 1f : 0f;
        }
    }
}
