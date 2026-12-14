using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameLogic;
using TEngine;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 界面外观（facade）：对外还是存档版 PartyHud 的那套 API（OnLogin/OnChatSubmit/HandleKeys/Refresh…），
    /// 对内把每个页面转给各自的 UIWindow：LoginUI、IslandHudUI、MiniGameUI、ResultUI、SettingsUI、MenuUI、
    /// ToastUI、OverlayUI、NameplateLayer。窗口通过 GameEvent 或这里的转发方法互相沟通。
    /// </summary>
    public sealed class PartyHud
    {
        public static PartyHud Current { get; private set; }
        /// <summary>界面字体（平台提供，动态创建的名字牌/飘字用）。PartyHud 未建时（加载界面）也按平台创建一份共享字体。</summary>
        public static Font UIFont => Current?._font ?? (_earlyFont != null ? _earlyFont : (_earlyFont = PlatformProfiles.Current.CreateUIFont()));
        /// <summary>美术资源目录（窗口运行时换图用）。</summary>
        public static PartyCatalog Catalog => PartyGame.Catalog;

        public static void PlaySound(string name) => Current?.OnSound?.Invoke(name);

        static Font _earlyFont;
        readonly Font _font;
        readonly PartySession session;

        LoginUI loginUI;
        IslandHudUI hudUI;
        MiniGameUI miniGameUI;
        ResultUI resultUI;
        ToastUI toastUI;
        OverlayUI overlayUI;
        NameplateLayer nameplates;
        MinimapUI minimapUI;
        TouchControlsUI touchUI;
        WardrobeUI wardrobeUI;
        PetUI petUI;
        ShopUI shopUI;
        HomeUI homeUI;
        ArcadeUI arcadeUI;
        MailboxUI mailboxUI;
        PhotoUI photoUI;

        bool chatSubmitGuard, escGuard, wasRunning, lostConnection, gameStarted;
        int sessionGeneration;
        string pendingOverlayMessage;
        bool pendingOverlayReturn;
        readonly List<string> pendingSystemLines = new List<string>();

        /// <summary>点了“进入小岛”：名字、颜色编号（-1 表示随便）、造型编号。</summary>
        public Action<string, int, int> OnLogin;
        /// <summary>选择加入局域网房间：host, port, name, color, look。</summary>
        public Action<string, int, string, int, int> OnJoinLanRoom;
        public Action OnReturnToLogin;
        public PartySession Session => session;
        public Action<string> OnChatSubmit;
        public Action<byte> OnEmote;
        /// <summary>界面想播一个声音（click、hover、open、close、toast）。</summary>
        public Action<string> OnSound;
        public Action OnQuit;
        public Func<bool> IsAerialActive;
        public Action OnToggleAerial;
        public Action OnToggleAerialOrbit;
        public Action OnToggleAerialPhoto;
        public Action OnToggleRidePov;
        public Func<PartyWorldView> ViewProvider;
        public Action OnInteractRequested;
        public Action<int> OnAppearanceSaved;
        public Action<int, int, string> OnPetSaved;
        public Action<int> OnPetActionRequested;
        public Action OnGoHomeRequested;
        public Action<byte> OnWarpRequested;
        public Func<bool> IsHostController;
        public Action<int> OnTimePresetSelected;
        public Action<int> OnWeatherPresetSelected;

        public PartyHud(Font font, PartySession session)
        {
            Current = this;
            this.session = session;
            _font = font;
            PartyButtonFx.Sound = name => OnSound?.Invoke(name);
        }

        public bool IsTyping => (hudUI != null && hudUI.IsTyping) || (loginUI != null && loginUI.IsTyping && LoginVisible) || (petUI != null && petUI.IsTyping && PetVisible);
        public bool LoginVisible => loginUI != null && loginUI.gameObject != null && IsLoginCardVisible();
        public bool MenuOpen => SettingsVisible || PauseVisible || WardrobeVisible || PetVisible || ShopVisible || HomeVisible || ArcadeVisible || MailboxVisible || PhotoVisible;
        public bool SettingsVisible { get; private set; }
        public bool PauseVisible { get; private set; }
        public bool WardrobeVisible { get; private set; }
        public bool PetVisible { get; private set; }
        public bool ShopVisible { get; private set; }
        public bool HomeVisible { get; private set; }
        public bool ArcadeVisible { get; private set; }
        public bool MailboxVisible { get; private set; }
        public bool PhotoVisible { get; private set; }
        public ArcadeUI ArcadeWindow => arcadeUI;
        public MailboxUI MailboxWindow => mailboxUI;
        public PhotoUI PhotoWindow => photoUI;
        public bool BigMapOpen => minimapUI != null && minimapUI.BigMapOpen;
        public void SetBigMap(bool open) => minimapUI?.SetBigMap(open);
        public void ToggleBigMap() { if (minimapUI != null) { minimapUI.ToggleBigMap(); OnSound?.Invoke(minimapUI.BigMapOpen ? "open" : "close"); } }
        public void ToggleTouchChat() => hudUI?.ToggleTouchChat();
        public void SetEnvPanelOpen(bool open) => hudUI?.SetEnvPanelOpen(open);
        public void TriggerInteract() => OnInteractRequested?.Invoke();
        public void ToggleRidePov() => OnToggleRidePov?.Invoke();
        public void OpenWardrobe() => ShowWardrobe(!WardrobeVisible);
        public void OpenPet() => ShowPet(!PetVisible);
        public void OpenShop() => ShowShop(!ShopVisible);
        public void OpenShopTab(int mode, int catFilter) => ShowShop(true, mode, catFilter);
        public void OpenHome() => ShowHome(!HomeVisible);
        public void OpenArcade() => ShowArcade(!ArcadeVisible);
        public void OpenMailbox() => ShowMailbox(!MailboxVisible);
        public void OpenPhotoMode() => ShowPhoto(!PhotoVisible);
        public void RequestWarp(byte island) => OnWarpRequested?.Invoke(island);
        public void ShowNpcGreeting(int actorId, string text) => nameplates?.ShowNpcGreeting(actorId, text);
        public void SpawnCoinRewardEffect(Vector3 worldPos, int coins) => nameplates?.SpawnCoinRewardEffect(worldPos, coins, ViewProvider?.Invoke());

        public void TriggerQuickToy()
        {
            int itemId = PartySettings.GetPreferredQuickUseItemId();
            if (itemId <= 0 || !PartyShop.TryGetItem(itemId, out ShopItemDef def)) return;
            if (!PartySettings.TryUseShopItem(itemId)) return;
            PartyWorldView view = ViewProvider?.Invoke();
            if (view != null && view.Alive) view.PlayShopItemWorldEffect(def, this);
            Toast(def.UseToast);
        }
        public void RequestGoHome() => OnGoHomeRequested?.Invoke();
        public void SelectWardrobeTab(int tab) => wardrobeUI?.SelectTab(tab);

        public void RotateWardrobe(float deltaYaw)
        {
            PartyWorldView v = ViewProvider?.Invoke();
            if (v != null) v.WardrobeTurnYaw += deltaYaw;
        }

        public void SetWardrobePreview(int? packed)
        {
            PartyWorldView v = ViewProvider?.Invoke();
            if (v != null) v.WardrobePreviewAppearance = packed;
        }

        public void RotatePet(float deltaYaw)
        {
            PartyWorldView v = ViewProvider?.Invoke();
            if (v != null) v.PetTurnYaw += deltaYaw;
        }

        public void SetPetPreview(int? kind, int? color)
        {
            PartyWorldView v = ViewProvider?.Invoke();
            if (v == null) return;
            v.PetPreviewKind = kind;
            v.PetPreviewColor = color;
        }

        public PartyPetInfo GetCurrentPet()
        {
            PartyClient c = session?.LocalClient;
            if (c != null && c.PlayerId >= 0) return c.PetOf(c.PlayerId);
            return new PartyPetInfo { Kind = PartySettings.PetKind, Color = PartySettings.PetColor, Name = PartySettings.PetName };
        }

        public void SavePet(int kind, int color, string petName)
        {
            SetPetPreview(null, null);
            PartySettings.PetKind = PartyPet.ClampKind(kind);
            PartySettings.PetColor = PartyPet.ClampColor(color);
            PartySettings.PetName = PartyPet.SanitizeName(petName, PartySettings.PetKind);
            PartySettings.Save();
            OnPetSaved?.Invoke(PartySettings.PetKind, PartySettings.PetColor, PartySettings.PetName);
        }

        public void TriggerPetAction(int actionKind)
        {
            OnSound?.Invoke(actionKind == PartyPet.ActionFeed ? "coin" : (actionKind == PartyPet.ActionSpin ? "spring" : "toast"));
            OnPetActionRequested?.Invoke(PartyPet.ClampAction(actionKind));
        }

        public int GetCurrentAppearance()
        {
            PartyClient c = session?.LocalClient;
            if (c != null && c.PlayerId >= 0) return c.AppearanceOf(c.PlayerId);
            return PartySettings.CustomAppearance >= 0 ? PartySettings.CustomAppearance : 0;
        }

        public void SaveWardrobeAppearance(int packed)
        {
            SetWardrobePreview(null);
            PartySettings.CustomAppearance = packed;
            PartySettings.LookIndex = PartyLook.GetOutfit(packed);
            PartySettings.ColorIndex = PartyLook.GetColor(packed);
            PartySettings.Save();
            OnAppearanceSaved?.Invoke(packed);
        }
        public LoginUI LoginWindow => loginUI;
        public TouchControlsUI TouchControls => touchUI;
        public bool OverlayVisible => overlayUI != null && overlayUI.OverlayVisible;
        public bool IsConnectingOverlay => !string.IsNullOrEmpty(pendingOverlayMessage) && pendingOverlayMessage.StartsWith("正在连接房主", StringComparison.Ordinal);
        public string TypedName { get => loginUI != null ? loginUI.TypedName : ""; set { if (loginUI != null) loginUI.TypedName = value; } }
        public RectTransform ScoreRect => miniGameUI != null ? miniGameUI.ScoreRect : null;
        public float ScorePunch { set { if (miniGameUI != null) miniGameUI.ScorePunch = value; } }

        bool IsLoginCardVisible() => loginUI != null && loginUI.transform.Find("m_rect_Card").gameObject.activeSelf;

        /// <summary>主界面里互相不能重叠的几块区域（测试用）：HUD 五块 + MiniGameUI 的横幅，和 ComputeLayout 量的是同一套。</summary>
        public IReadOnlyList<RectTransform> LayoutPanels
        {
            get
            {
                if (hudUI == null) return Array.Empty<RectTransform>();
                var list = new List<RectTransform>(hudUI.LayoutPanels);
                if (miniGameUI?.LayoutBanner != null) list.Add(miniGameUI.LayoutBanner);
                if (minimapUI?.LayoutPanel != null) list.Add(minimapUI.LayoutPanel);
                return list;
            }
        }

        /// <summary>登录阶段：打开登录窗口（内含启动画面）。</summary>
        public async UniTask ShowLogin()
        {
            loginUI = await GameModule.UI.ShowUIAsyncAwait<LoginUI>();
            loginUI?.ShowLogin();
        }

        /// <summary>登岛后：收起登录卡片，开主城界面、小游戏界面、结算、名字牌、小地图、提示条、遮罩，以及触屏控件。</summary>
        public async UniTask ShowGame(TouchInput touchInput = null)
        {
            int gen = sessionGeneration;
            if (loginUI != null) loginUI.HideLogin();
            hudUI = await GameModule.UI.ShowUIAsyncAwait<IslandHudUI>();
            miniGameUI = await GameModule.UI.ShowUIAsyncAwait<MiniGameUI>();
            resultUI = await GameModule.UI.ShowUIAsyncAwait<ResultUI>();
            nameplates = await GameModule.UI.ShowUIAsyncAwait<NameplateLayer>();
            minimapUI = await GameModule.UI.ShowUIAsyncAwait<MinimapUI>();
            if (touchInput != null)
            {
                hudUI?.SetTouchMode(true);
                touchUI = await GameModule.UI.ShowUIAsyncAwait<TouchControlsUI>();
                touchUI?.Bind(touchInput);
            }
            toastUI = await GameModule.UI.ShowUIAsyncAwait<ToastUI>();
            overlayUI = await GameModule.UI.ShowUIAsyncAwait<OverlayUI>();
            if (gen != sessionGeneration)
            {
                CloseInGameWindows();
                return;
            }
            for (int i = 0; i < pendingSystemLines.Count; i++)
                hudUI?.AddSystemLine(pendingSystemLines[i]);
            pendingSystemLines.Clear();
            if (!string.IsNullOrEmpty(pendingOverlayMessage))
                overlayUI?.ShowOverlay(pendingOverlayMessage, pendingOverlayReturn);
            gameStarted = true;
        }

        // ---- 窗口回调转发 -------------------------------------------------

        public void SubmitLogin(string name, int color, int look) => OnLogin?.Invoke(name, color, look);
        public void SubmitJoinLan(string host, int port, string name, int color, int look) => OnJoinLanRoom?.Invoke(host, port, name, color, look);
        public void RequestReturnToLogin() => OnReturnToLogin?.Invoke();
        public void SubmitChat(string text) => OnChatSubmit?.Invoke(text);
        public void SubmitEmote(byte emote) => OnEmote?.Invoke(emote);
        public void RequestQuit() => OnQuit?.Invoke();
        /// <summary>一局开始（世界事件 GameStart）：MiniGameUI 显示“开始！”。</summary>
        public void NotifyGameStart() { if (miniGameUI != null) miniGameUI.GoTimer = 1.1f; }
        public void ClearGoSplashForShot() { if (miniGameUI != null) miniGameUI.GoTimer = 0f; }
        public void ClearToastForShot() => toastUI?.Clear();

        // ---- 开关窗口 -----------------------------------------------------

        public async void ShowSettings(bool show)
        {
            SettingsVisible = show;
            if (show) await GameModule.UI.ShowUIAsyncAwait<SettingsUI>();
            else GameModule.UI.CloseUI<SettingsUI>();
        }

        public async void ShowPause(bool show)
        {
            if (show && (SettingsVisible || WardrobeVisible || PetVisible || ShopVisible || HomeVisible || ArcadeVisible || MailboxVisible || PhotoVisible)) return;
            PauseVisible = show;
            if (show) await GameModule.UI.ShowUIAsyncAwait<MenuUI>();
            else GameModule.UI.CloseUI<MenuUI>();
        }

        public async void ShowWardrobe(bool show)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && PetVisible) ShowPet(false);
            if (show && ShopVisible) ShowShop(false);
            if (show && HomeVisible) ShowHome(false);
            if (show && ArcadeVisible) ShowArcade(false);
            if (show && MailboxVisible) ShowMailbox(false);
            if (show && PhotoVisible) ShowPhoto(false);
            WardrobeVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                if (view != null)
                {
                    view.FaceCameraToPlayerFront();
                    view.WardrobeCameraActive = true;
                    view.WardrobePreviewAppearance = null;
                }
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                wardrobeUI = await GameModule.UI.ShowUIAsyncAwait<WardrobeUI>();
                if (!WardrobeVisible)
                {
                    GameModule.UI.CloseUI<WardrobeUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                wardrobeUI?.SyncFromCurrentPlayer();
            }
            else
            {
                if (view != null)
                {
                    view.WardrobeCameraActive = false;
                    view.WardrobePreviewAppearance = null;
                }
                GameModule.UI.CloseUI<WardrobeUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        public async void ShowPet(bool show)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && WardrobeVisible) ShowWardrobe(false);
            if (show && ShopVisible) ShowShop(false);
            if (show && HomeVisible) ShowHome(false);
            if (show && ArcadeVisible) ShowArcade(false);
            if (show && MailboxVisible) ShowMailbox(false);
            if (show && PhotoVisible) ShowPhoto(false);
            PetVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                if (view != null)
                {
                    view.FaceCameraToPetFront();
                    view.PetCameraActive = true;
                    view.PetPreviewKind = null;
                    view.PetPreviewColor = null;
                }
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                petUI = await GameModule.UI.ShowUIAsyncAwait<PetUI>();
                if (!PetVisible)
                {
                    GameModule.UI.CloseUI<PetUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                petUI?.SyncFromCurrentPlayer();
            }
            else
            {
                if (view != null)
                {
                    view.PetCameraActive = false;
                    view.PetPreviewKind = null;
                    view.PetPreviewColor = null;
                }
                GameModule.UI.CloseUI<PetUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        public async void ShowShop(bool show, int mode = 0, int catFilter = 0)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && WardrobeVisible) ShowWardrobe(false);
            if (show && PetVisible) ShowPet(false);
            if (show && HomeVisible) ShowHome(false);
            if (show && ArcadeVisible) ShowArcade(false);
            if (show && MailboxVisible) ShowMailbox(false);
            if (show && PhotoVisible) ShowPhoto(false);
            ShopVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                shopUI = await GameModule.UI.ShowUIAsyncAwait<ShopUI>();
                if (!ShopVisible)
                {
                    GameModule.UI.CloseUI<ShopUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                shopUI?.OpenWith(mode, catFilter);
            }
            else
            {
                GameModule.UI.CloseUI<ShopUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        public async void ShowHome(bool show)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && WardrobeVisible) ShowWardrobe(false);
            if (show && PetVisible) ShowPet(false);
            if (show && ShopVisible) ShowShop(false);
            if (show && ArcadeVisible) ShowArcade(false);
            if (show && MailboxVisible) ShowMailbox(false);
            if (show && PhotoVisible) ShowPhoto(false);
            HomeVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                if (view != null)
                {
                    view.HomeCameraActive = true;
                    view.OnHomeStateChanged = () => homeUI?.RefreshView();
                    view.OnHomeToast = Toast;
                }
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                homeUI = await GameModule.UI.ShowUIAsyncAwait<HomeUI>();
                if (!HomeVisible)
                {
                    if (view != null)
                    {
                        view.HomeCameraActive = false;
                        view.OnHomeStateChanged = null;
                        view.OnHomeToast = null;
                    }
                    GameModule.UI.CloseUI<HomeUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                homeUI?.SyncAndRefresh();
            }
            else
            {
                if (view != null)
                {
                    view.HomeCameraActive = false;
                    view.OnHomeStateChanged = null;
                    view.OnHomeToast = null;
                }
                GameModule.UI.CloseUI<HomeUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        public async void ShowArcade(bool show)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && WardrobeVisible) ShowWardrobe(false);
            if (show && PetVisible) ShowPet(false);
            if (show && ShopVisible) ShowShop(false);
            if (show && HomeVisible) ShowHome(false);
            if (show && MailboxVisible) ShowMailbox(false);
            if (show && PhotoVisible) ShowPhoto(false);
            ArcadeVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                arcadeUI = await GameModule.UI.ShowUIAsyncAwait<ArcadeUI>();
                if (!ArcadeVisible)
                {
                    GameModule.UI.CloseUI<ArcadeUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                arcadeUI?.OpenAndStart();
            }
            else
            {
                GameModule.UI.CloseUI<ArcadeUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        public async void ShowMailbox(bool show)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && WardrobeVisible) ShowWardrobe(false);
            if (show && PetVisible) ShowPet(false);
            if (show && ShopVisible) ShowShop(false);
            if (show && HomeVisible) ShowHome(false);
            if (show && ArcadeVisible) ShowArcade(false);
            if (show && PhotoVisible) ShowPhoto(false);
            MailboxVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                mailboxUI = await GameModule.UI.ShowUIAsyncAwait<MailboxUI>();
                if (!MailboxVisible)
                {
                    GameModule.UI.CloseUI<MailboxUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                mailboxUI?.RefreshView();
            }
            else
            {
                GameModule.UI.CloseUI<MailboxUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        public async void ShowPhoto(bool show)
        {
            if (show && SettingsVisible) return;
            if (show && PauseVisible) ShowPause(false);
            if (show && WardrobeVisible) ShowWardrobe(false);
            if (show && PetVisible) ShowPet(false);
            if (show && ShopVisible) ShowShop(false);
            if (show && HomeVisible) ShowHome(false);
            if (show && ArcadeVisible) ShowArcade(false);
            if (show && MailboxVisible) ShowMailbox(false);
            if (show && BigMapOpen) SetBigMap(false);
            PhotoVisible = show;
            PartyWorldView view = ViewProvider?.Invoke();
            if (show)
            {
                if (view != null && view.Aerial.Active) view.SetAerialMode(false);
                if (view != null) view.BeginPhotoMode();
                hudUI?.SetEnvPanelOpen(false);
                hudUI?.SetWardrobeHidden(true);
                photoUI = await GameModule.UI.ShowUIAsyncAwait<PhotoUI>();
                if (!PhotoVisible)
                {
                    if (view != null) view.EndPhotoMode();
                    GameModule.UI.CloseUI<PhotoUI>();
                    hudUI?.SetWardrobeHidden(false);
                    return;
                }
                photoUI?.SyncFromWorld();
            }
            else
            {
                if (view != null) view.EndPhotoMode();
                GameModule.UI.CloseUI<PhotoUI>();
                hudUI?.SetWardrobeHidden(false);
            }
        }

        /// <summary>显示一条需要玩家知道的提示（断线、进不去）。传空字符串收起。</summary>
        public void ShowOverlay(string message, bool allowReturnToLogin = false)
        {
            pendingOverlayMessage = message;
            pendingOverlayReturn = allowReturnToLogin;
            GameEvent.Get<INetEvent>()?.OnConnectionOverlay(message);
            overlayUI?.ShowOverlay(message, allowReturnToLogin);
        }

        /// <summary>顶部滑出一条提示（有人加入、离开）。</summary>
        public void Toast(string message) => toastUI?.Toast(message);

        // ---- 聊天、名字牌、飘字 ------------------------------------------

        public void AddChat(int playerId, string name, string text, Color color)
        {
            hudUI?.AddChat(name, text, color);
            nameplates?.AddChatBubble(playerId, text);
        }

        public void AddSystemLine(string text)
        {
            if (hudUI != null) hudUI.AddSystemLine(text);
            else pendingSystemLines.Add(text);
        }

        /// <summary>逻辑里发生的事：捡到金币冒“+1”，做表情时头顶冒一个符号。</summary>
        public void HandleWorldEvent(PartyEvent e, Vector3 at, PartyClient client, PartyWorldView view)
        {
            if (!gameStarted) return;
            if ((e.Kind == PartyEventKind.Coin || e.Kind == PartyEventKind.CrownPoint) && client != null && e.A == client.PlayerId)
                PartySettings.AddWalletCoins(5);
            nameplates?.HandleWorldEvent(e, at, client, view);
        }

        // ---- 每帧刷新 ----------------------------------------------------

        /// <summary>每帧调用一次（包括登录前）：处理回车、Esc。</summary>
        public void AddPetPopup(Vector3 world, string text, Color color) => nameplates?.AddPetPopup(world, text, color);

        public void HandleKeys()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            bool esc = Input.GetKeyDown(KeyCode.Escape);
            if (esc && !escGuard && gameStarted)
            {
                PartyWorldView vEsc = ViewProvider?.Invoke();
                if (ArcadeVisible) { ShowArcade(false); OnSound?.Invoke("close"); }
                else if (MailboxVisible) { ShowMailbox(false); OnSound?.Invoke("close"); }
                else if (ShopVisible) { ShowShop(false); OnSound?.Invoke("close"); }
                else if (HomeVisible)
                {
                    if (vEsc != null && (vEsc.HomeBrushItemId > 0 || vEsc.HomeMovingUid > 0))
                    {
                        vEsc.SelectHomeBrush(0);
                        OnSound?.Invoke("close");
                    }
                    else
                    {
                        ShowHome(false);
                        OnSound?.Invoke("close");
                    }
                }
                else if (PetVisible) { ShowPet(false); OnSound?.Invoke("close"); }
                else if (WardrobeVisible) { ShowWardrobe(false); OnSound?.Invoke("close"); }
                else if (PhotoVisible) { ShowPhoto(false); OnSound?.Invoke("close"); }
                else if (SettingsVisible) { ShowSettings(false); OnSound?.Invoke("close"); }
                else if (BigMapOpen) { minimapUI.SetBigMap(false); OnSound?.Invoke("close"); }
                else if (vEsc != null && vEsc.BalloonRideActive) { vEsc.StopBalloonScenicRide(); OnSound?.Invoke("close"); }
                else if (IsAerialActive != null && IsAerialActive()) { OnToggleAerial?.Invoke(); }
                else { ShowPause(!PauseVisible); OnSound?.Invoke(PauseVisible ? "open" : "close"); }
            }
            escGuard = esc;

            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (!enter) { chatSubmitGuard = false; return; }
            if (LoginVisible)
            {
                if (loginUI.LanPanelOpen) return;
                loginUI.SubmitLogin();
                return;
            }
            if (chatSubmitGuard || MenuOpen || hudUI == null) return;
            chatSubmitGuard = true;
            if (hudUI.IsTyping || hudUI.ChatHasText) hudUI.SubmitChat();
            else hudUI.ActivateChat();
#endif
        }

        /// <summary>每帧刷新全部界面。loginOnly 时只刷断线检测。</summary>
        public void Refresh(PartyClient client, PartyWorldView view, int serverPlayers)
        {
            float dt = Time.unscaledDeltaTime;
            bool running = client.Sync.State == SyncClientState.Running;

            // 断线遮罩：曾经连上过、现在不在运行状态
            if (running) wasRunning = true;
            if (wasRunning && !running && !lostConnection)
            {
                lostConnection = true;
                bool canBack = session != null && (session.JoinedLanRoom || session.JoinedExisting);
                ShowOverlay(canBack ? "与房主的连接已断开，可等待重连或返回登录" : "连接中断了，正在重新连接…", canBack);
            }
            else if (running && lostConnection) { lostConnection = false; ShowOverlay("", false); }

            hudUI?.Refresh(client, view);
            miniGameUI?.RefreshGame(client, view, dt);
            PartySim sim = client.Sim;
            // 结算面板出不出来由配置表控制（TbMiniGame.show_results）；不弹时冒字/音效/聊天播报照常
            bool results = sim.Phase == PartyGamePhase.Results && sim.Config.ShowResults != 0;
            resultUI?.RefreshResult(client, view, results, results ? sim.PhaseTimer / sim.Rules.TickRate + 1 : 0);
            nameplates?.RefreshPlates(client, view);
            nameplates?.RefreshPopups(view, dt);
            bool photoHide = (view != null && ((view.Aerial.Active && view.Aerial.PhotoMode) || view.BalloonRideActive || view.PhotoCameraActive)) || WardrobeVisible || PetVisible || ShopVisible || HomeVisible || ArcadeVisible || MailboxVisible || PhotoVisible;
            miniGameUI?.SetPhotoHidden(photoHide);
            nameplates?.SetPhotoHidden(photoHide);
            minimapUI?.SetPhotoHidden(photoHide);
            if (!photoHide) minimapUI?.Refresh(client, view);
            bool hideTouch = photoHide || BigMapOpen || MenuOpen;
            touchUI?.SetVisible(!hideTouch);
            if (!hideTouch) touchUI?.RefreshCombatState(client, view);
        }

        /// <summary>
        /// 算出主界面几块区域在某个窗口大小下的位置（画布坐标），用来自动检查会不会重叠或出界。
        /// </summary>
        public Rect[] ComputeLayout(float screenWidth, float screenHeight, out Vector2 canvasSize, out float scale)
        {
            scale = Mathf.Min(screenWidth / PartyUIBuilder.ReferenceWidth, screenHeight / PartyUIBuilder.ReferenceHeight);
            canvasSize = new Vector2(screenWidth / scale, screenHeight / scale);
            var panels = new List<RectTransform>();
            if (hudUI != null) panels.AddRange(hudUI.LayoutPanels);
            if (miniGameUI != null && miniGameUI.LayoutBanner != null) panels.Add(miniGameUI.LayoutBanner);
            if (minimapUI != null && minimapUI.LayoutPanel != null) panels.Add(minimapUI.LayoutPanel);
            var rects = new Rect[panels.Count];
            for (int i = 0; i < panels.Count; i++)
            {
                RectTransform r = panels[i];
                Vector2 anchor = new Vector2(r.anchorMin.x * canvasSize.x, r.anchorMin.y * canvasSize.y);
                Vector2 min = anchor + r.anchoredPosition - new Vector2(r.pivot.x * r.sizeDelta.x, r.pivot.y * r.sizeDelta.y);
                rects[i] = new Rect(min, r.sizeDelta);
            }
            return rects;
        }

        void CloseInGameWindows()
        {
            GameModule.UI.CloseUI<IslandHudUI>();
            GameModule.UI.CloseUI<MiniGameUI>();
            GameModule.UI.CloseUI<ResultUI>();
            GameModule.UI.CloseUI<NameplateLayer>();
            GameModule.UI.CloseUI<MinimapUI>();
            GameModule.UI.CloseUI<TouchControlsUI>();
            GameModule.UI.CloseUI<ToastUI>();
            GameModule.UI.CloseUI<OverlayUI>();
            GameModule.UI.CloseUI<SettingsUI>();
            GameModule.UI.CloseUI<MenuUI>();
            GameModule.UI.CloseUI<WardrobeUI>();
            GameModule.UI.CloseUI<PetUI>();
            GameModule.UI.CloseUI<ShopUI>();
            GameModule.UI.CloseUI<HomeUI>();
            GameModule.UI.CloseUI<ArcadeUI>();
            GameModule.UI.CloseUI<MailboxUI>();
            GameModule.UI.CloseUI<PhotoUI>();
            hudUI = null; miniGameUI = null; resultUI = null; wardrobeUI = null; petUI = null; shopUI = null; homeUI = null; arcadeUI = null; mailboxUI = null; photoUI = null;
            nameplates = null; minimapUI = null; touchUI = null; toastUI = null; overlayUI = null;
            SettingsVisible = PauseVisible = WardrobeVisible = PetVisible = ShopVisible = HomeVisible = ArcadeVisible = MailboxVisible = PhotoVisible = false;
        }

        /// <summary>关闭局内界面并回到登录态。</summary>
        public void ResetToLogin()
        {
            sessionGeneration++;
            pendingOverlayMessage = null;
            pendingOverlayReturn = false;
            pendingSystemLines.Clear();
            wasRunning = false;
            lostConnection = false;
            gameStarted = false;
            CloseInGameWindows();
        }

        /// <summary>关闭自己开过的所有窗口——UIModule 里窗口是复用的，不关的话下一次开局会拿到隐藏的残留窗口。</summary>
        public void Dispose()
        {
            sessionGeneration++;
            GameModule.UI.CloseUI<LoginUI>();
            CloseInGameWindows();
            loginUI = null;
            if (Current == this) Current = null;
        }
    }
}
