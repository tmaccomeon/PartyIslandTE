using System.Collections.Generic;
using System.Text;
using GameLogic;
using LobbySync.Demo.PartyIsland.Rides;
using LobbySync.Physics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 主城 HUD：状态面板、玩家列表、聊天、表情栏、动作徽标、操作提示。
    /// </summary>
    [Window(UILayer.UI, "IslandHudUI")]
    public class IslandHudUI : UIWindow
    {
        Text _statusText, _rosterText, _chatText, _grabLabel, _hintText, _aerialBtnText, _aerialAltText, _aerialOrbitText, _aerialPhotoText, _envBadgeText, _interactLabel, _quickToyLabel, _shopLabel, _shopCoinsText, _ridePovLabel, _raceMainText, _raceSubText;
        Image _stallDot, _dashFill, _grabIcon, _weatherIcon, _raceFill;
        InputField _chatField;
        RectTransform _rosterPanel, _chatPanel, _statusPanel, _gearRect, _aerialRect, _wardrobeRect, _petRect, _shopRect, _homeRect, _photoRect, _coinBadgeRect;
        GameObject _emoteBar, _dashBadge, _grabBadge, _aerialBar, _photoRestoreBtn, _envPanel, _interactBtn, _quickToyBtn, _ridePovBtn, _raceBanner;
        readonly Image[] _timeBtnImgs = new Image[4];
        readonly Image[] _weatherBtnImgs = new Image[6];
        bool _touchMode, _wasAerial, _wasPhoto;
        readonly List<string> _chatLines = new List<string>();
        readonly StringBuilder _builder = new StringBuilder();
        string _lastRoster = "";
        readonly List<RectTransform> _layoutPanels = new List<RectTransform>();
        const string DefaultHint = "WASD 移动 · 空格 跳/二段跳 · J 冲刺 · K 抓举 · M 地图";
        const string SwimHint = "正在游泳 · WASD 划水前进 · 空格 跃出水面/上岸 · V 航拍";
        const string ShallowHint = "涉水漫步 · 继续前进进入深水游泳 · 空格 跳跃 · V 航拍";

        public IReadOnlyList<RectTransform> LayoutPanels => _layoutPanels;
        public bool IsTyping => _chatField != null && _chatField.gameObject.activeInHierarchy && _chatField.isFocused;
        public bool ChatHasText => _chatField != null && _chatField.text.Length > 0;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _statusText = FindChildComponent<Text>("m_go_StatusPanel/m_text_Status");
            _stallDot = FindChildComponent<Image>("m_go_StatusPanel/m_img_StallDot");
            _weatherIcon = FindChildComponent<Image>("m_go_StatusPanel/m_btn_WeatherToggle/m_img_WeatherIcon");
            _envBadgeText = FindChildComponent<Text>("m_go_StatusPanel/m_btn_WeatherToggle/m_text_EnvBadge");
            if (_envBadgeText != null)
            {
                _envBadgeText.color = PartyUIBuilder.Ivory;
                PartyUIBuilder.ApplyUnifiedTextShadow(_envBadgeText);
            }
            _rosterPanel = (RectTransform)FindChild("m_go_RosterPanel");
            _rosterText = FindChildComponent<Text>("m_go_RosterPanel/m_text_Roster");
            _chatPanel = (RectTransform)FindChild("m_go_ChatPanel");
            _chatText = FindChildComponent<Text>("m_go_ChatPanel/m_text_Chat");
            _chatField = FindChildComponent<InputField>("m_go_ChatPanel/m_input_Chat");
            _emoteBar = FindChild("m_go_EmoteBar").gameObject;
            _dashBadge = FindChild("m_go_EmoteBar/m_go_DashBadge")?.gameObject;
            _dashFill = FindChildComponent<Image>("m_go_EmoteBar/m_go_DashBadge/m_img_DashCooldown");
            _grabBadge = FindChild("m_go_EmoteBar/m_go_GrabBadge")?.gameObject;
            _grabIcon = FindChildComponent<Image>("m_go_EmoteBar/m_go_GrabBadge/m_img_GrabIcon");
            _grabLabel = FindChildComponent<Text>("m_go_EmoteBar/m_go_GrabBadge/m_text_GrabKey");
            _statusPanel = (RectTransform)FindChild("m_go_StatusPanel");
            _gearRect = (RectTransform)FindChild("m_btn_Gear");
            _aerialRect = (RectTransform)FindChild("m_btn_Aerial");
            _wardrobeRect = (RectTransform)FindChild("m_btn_Wardrobe");
            _petRect = (RectTransform)FindChild("m_btn_Pet");
            _shopRect = (RectTransform)FindChild("m_btn_Shop");
            _homeRect = (RectTransform)FindChild("m_btn_Home");
            _photoRect = (RectTransform)FindChild("m_btn_Photo");
            _shopLabel = _shopRect != null ? FindChildComponent<Text>("m_btn_Shop/m_text_Label") : null;
            _coinBadgeRect = (RectTransform)(FindChild("m_go_CoinBadge") ?? FindChild("m_btn_Shop/m_go_CoinBadge"));
            _shopCoinsText = FindChildComponent<Text>("m_go_CoinBadge/m_text_Coins") ?? FindChildComponent<Text>("m_btn_Shop/m_go_CoinBadge/m_text_Coins");
            _aerialBtnText = _aerialRect != null ? FindChildComponent<Text>("m_btn_Aerial/m_text_Label") : null;
            _aerialBar = FindChild("m_go_AerialBar")?.gameObject;
            _aerialAltText = FindChildComponent<Text>("m_go_AerialBar/m_go_AerialDeck/m_text_AerialAlt");
            _aerialOrbitText = FindChildComponent<Text>("m_go_AerialBar/m_go_AerialDeck/m_btn_AerialOrbit/m_text_Label");
            _aerialPhotoText = FindChildComponent<Text>("m_go_AerialBar/m_go_AerialDeck/m_btn_AerialPhoto/m_text_Label");
            _photoRestoreBtn = FindChild("m_btn_AerialPhotoRestore")?.gameObject;
            _envPanel = FindChild("m_go_EnvPanel")?.gameObject;
            _interactBtn = FindChild("m_btn_Interact")?.gameObject;
            _interactLabel = _interactBtn != null ? FindChildComponent<Text>("m_btn_Interact/m_text_Label") : null;
            if (_interactLabel != null)
            {
                _interactLabel.resizeTextForBestFit = true;
                _interactLabel.resizeTextMinSize = 14;
                _interactLabel.resizeTextMaxSize = 22;
            }
            _quickToyBtn = FindChild("m_btn_QuickToy")?.gameObject;
            _quickToyLabel = _quickToyBtn != null ? FindChildComponent<Text>("m_btn_QuickToy/m_text_Label") : null;
            if (_quickToyLabel != null)
            {
                _quickToyLabel.resizeTextForBestFit = true;
                _quickToyLabel.resizeTextMinSize = 13;
                _quickToyLabel.resizeTextMaxSize = 18;
            }
            _ridePovBtn = FindChild("m_btn_RidePov")?.gameObject;
            _ridePovLabel = _ridePovBtn != null ? FindChildComponent<Text>("m_btn_RidePov/m_text_Label") : null;
            if (_ridePovLabel != null)
            {
                _ridePovLabel.resizeTextForBestFit = true;
                _ridePovLabel.resizeTextMinSize = 14;
                _ridePovLabel.resizeTextMaxSize = 20;
            }
            _raceBanner = FindChild("m_go_RaceBanner")?.gameObject;
            _raceMainText = _raceBanner != null ? FindChildComponent<Text>("m_go_RaceBanner/m_text_RaceMain") : null;
            _raceSubText = _raceBanner != null ? FindChildComponent<Text>("m_go_RaceBanner/m_text_RaceSub") : null;
            _raceFill = _raceBanner != null ? FindChildComponent<Image>("m_go_RaceBanner/m_go_RaceBar/m_img_RaceFill") : null;
            if (_raceMainText != null)
            {
                _raceMainText.verticalOverflow = VerticalWrapMode.Truncate;
                _raceMainText.resizeTextForBestFit = true;
                _raceMainText.resizeTextMinSize = 12;
                _raceMainText.resizeTextMaxSize = 19;
            }
            if (_raceSubText != null)
            {
                _raceSubText.verticalOverflow = VerticalWrapMode.Truncate;
                _raceSubText.resizeTextForBestFit = true;
                _raceSubText.resizeTextMinSize = 10;
                _raceSubText.resizeTextMaxSize = 13;
            }
            string[] tNames = { "m_btn_TimeAuto", "m_btn_TimeDay", "m_btn_TimeSunset", "m_btn_TimeNight" };
            for (int i = 0; i < tNames.Length; i++) _timeBtnImgs[i] = FindChildComponent<Image>("m_go_EnvPanel/" + tNames[i]);
            string[] wNames = { "m_btn_WeatherAuto", "m_btn_Weather0", "m_btn_Weather1", "m_btn_Weather2", "m_btn_Weather3", "m_btn_Weather4" };
            for (int i = 0; i < wNames.Length; i++) _weatherBtnImgs[i] = FindChildComponent<Image>("m_go_EnvPanel/" + wNames[i]);
            _hintText = FindChildComponent<Text>("m_go_EmoteBar/m_text_Hint");
            if (_hintText != null)
            {
                _hintText.verticalOverflow = VerticalWrapMode.Truncate;
                _hintText.resizeTextForBestFit = true;
                _hintText.resizeTextMinSize = 9;
                _hintText.resizeTextMaxSize = 12;
            }

            _layoutPanels.Add(_statusPanel);
            _layoutPanels.Add(_gearRect);
            if (_aerialRect != null) _layoutPanels.Add(_aerialRect);
            if (_wardrobeRect != null) _layoutPanels.Add(_wardrobeRect);
            if (_petRect != null) _layoutPanels.Add(_petRect);
            if (_shopRect != null) _layoutPanels.Add(_shopRect);
            if (_homeRect != null) _layoutPanels.Add(_homeRect);
            if (_photoRect != null) _layoutPanels.Add(_photoRect);
            if (_coinBadgeRect != null && _coinBadgeRect.parent == rectTransform) _layoutPanels.Add(_coinBadgeRect);
            _layoutPanels.Add(_rosterPanel);
            _layoutPanels.Add(_chatPanel);
            _layoutPanels.Add((RectTransform)_emoteBar.transform);
            PartyUIBuilder.AttachButtonFx(rectTransform);
        }

        /// <summary>切换触屏适配布局：隐藏键盘提示与右下栏、收起聊天到左中、2×3 紧凑排列功能胶囊、去快捷键后缀并启用安全区适配。</summary>
        public void SetTouchMode(bool touch)
        {
            _touchMode = touch;
            if (_emoteBar != null) _emoteBar.SetActive(!touch);
            if (!touch) return;

            if (_rosterPanel != null)
            {
                _rosterPanel.anchoredPosition = new Vector2(-18f, -148f);
                _rosterPanel.sizeDelta = new Vector2(268f, 208f);
            }
            if (_rosterText != null)
            {
                _rosterText.fontSize = 16;
                _rosterText.lineSpacing = 1.15f;
            }
            if (_chatPanel != null)
            {
                _chatPanel.anchoredPosition = new Vector2(18f, 316f);
                _chatPanel.gameObject.SetActive(false);
            }
            if (_chatField != null && _chatField.placeholder is Text chatPlaceholder)
                chatPlaceholder.text = "点此输入聊天...";

            void PlaceMedallion(RectTransform r, float x, float y, string label)
            {
                if (r == null) return;
                r.anchorMin = PartyUIBuilder.TL;
                r.anchorMax = PartyUIBuilder.TL;
                r.pivot = PartyUIBuilder.TL;
                r.anchoredPosition = new Vector2(x, y);
                r.sizeDelta = new Vector2(74f, 84f);
                Text txt = r.Find("m_text_Label")?.GetComponent<Text>();
                if (txt != null && !string.IsNullOrEmpty(label)) txt.text = label;
            }

            PlaceMedallion(_wardrobeRect, 252f, -120f, "装扮");
            PlaceMedallion(_shopRect, 336f, -120f, _shopCoinsText != null ? "商场" : ("商场·" + PartySettings.Wallet.Coins + "币"));
            PlaceMedallion(_petRect, 420f, -120f, "萌宠");
            PlaceMedallion(_homeRect, 252f, -212f, "家园");
            PlaceMedallion(_photoRect, 336f, -212f, "拍照");
            PlaceMedallion(_aerialRect, 420f, -212f, "航拍");
            if (_coinBadgeRect != null)
            {
                _coinBadgeRect.anchorMin = PartyUIBuilder.TL;
                _coinBadgeRect.anchorMax = PartyUIBuilder.TL;
                _coinBadgeRect.pivot = PartyUIBuilder.TL;
                _coinBadgeRect.anchoredPosition = new Vector2(406f, -28f);
                _coinBadgeRect.sizeDelta = new Vector2(132f, 48f);
            }

            if (_envPanel != null && _envPanel.transform is RectTransform envRect)
                envRect.anchoredPosition = new Vector2(18f, -314f);
            Text envTitle = FindChildComponent<Text>("m_go_EnvPanel/m_text_EnvTitle");
            if (envTitle != null) envTitle.text = "环境调节 · 自由切换时段与天气";

            if (_interactBtn != null && _interactBtn.transform is RectTransform intRect)
            {
                intRect.anchoredPosition = new Vector2(0f, 134f);
                intRect.sizeDelta = new Vector2(320f, 72f);
            }
            if (_quickToyBtn != null && _quickToyBtn.transform is RectTransform toyRect)
            {
                toyRect.anchoredPosition = new Vector2(0f, 56f);
                toyRect.sizeDelta = new Vector2(272f, 58f);
            }

            Text aerialHelp = FindChildComponent<Text>("m_go_AerialBar/m_go_AerialHelpBg/m_text_AerialHelp");
            if (aerialHelp != null) aerialHelp.text = "左摇杆飞行 · 右侧滑屏转视角 · 上升/下降或双指缩放调海拔";
            Text aerialExit = FindChildComponent<Text>("m_go_AerialBar/m_go_AerialDeck/m_btn_AerialExit/m_text_Label");
            if (aerialExit != null) aerialExit.text = "返回地面";
            Text restoreTxt = FindChildComponent<Text>("m_btn_AerialPhotoRestore/m_text_Label");
            if (restoreTxt != null) restoreTxt.text = "恢复界面";

            if (gameObject.GetComponent<SafeAreaFitter>() == null)
                gameObject.AddComponent<SafeAreaFitter>();
            PartyMobileUiScale.ApplyHud(rectTransform);
        }

        public void ToggleTouchChat()
        {
            if (_chatPanel == null) return;
            bool next = !_chatPanel.gameObject.activeSelf;
            _chatPanel.gameObject.SetActive(next);
            if (next) ActivateChat();
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_btn_Gear").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("open");
                PartyHud.Current?.ShowPause(true);
            });
            FindChildComponent<Button>("m_btn_Aerial")?.onClick.AddListener(() => PartyHud.Current?.OnToggleAerial?.Invoke());
            FindChildComponent<Button>("m_btn_Wardrobe")?.onClick.AddListener(() => { PartyHud.PlaySound("open"); PartyHud.Current?.OpenWardrobe(); });
            FindChildComponent<Button>("m_btn_Pet")?.onClick.AddListener(() => { PartyHud.PlaySound("open"); PartyHud.Current?.OpenPet(); });
            FindChildComponent<Button>("m_btn_Shop")?.onClick.AddListener(() => { PartyHud.PlaySound("open"); PartyHud.Current?.OpenShop(); });
            FindChildComponent<Button>("m_btn_Home")?.onClick.AddListener(() => { PartyHud.PlaySound("open"); PartyHud.Current?.OpenHome(); });
            FindChildComponent<Button>("m_btn_Photo")?.onClick.AddListener(() => { PartyHud.PlaySound("open"); PartyHud.Current?.OpenPhotoMode(); });
            FindChildComponent<Button>("m_go_StatusPanel/m_btn_WeatherToggle")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                SetEnvPanelOpen(_envPanel != null && !_envPanel.activeSelf);
            });
            FindChildComponent<Button>("m_btn_Interact")?.onClick.AddListener(() => PartyHud.Current?.TriggerInteract());
            FindChildComponent<Button>("m_btn_QuickToy")?.onClick.AddListener(() => PartyHud.Current?.TriggerQuickToy());
            FindChildComponent<Button>("m_btn_RidePov")?.onClick.AddListener(() => PartyHud.Current?.ToggleRidePov());

            int[] timePresets = { (int)TimeOfDayPreset.Auto, (int)TimeOfDayPreset.Day, (int)TimeOfDayPreset.Sunset, (int)TimeOfDayPreset.Night };
            for (int i = 0; i < _timeBtnImgs.Length; i++)
            {
                int preset = timePresets[i];
                _timeBtnImgs[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    if (PartyHud.Current?.OnTimePresetSelected != null)
                        PartyHud.Current.OnTimePresetSelected(preset);
                    else
                    {
                        PartyWeatherSource.TimeOverride = preset;
                        PartyHud.Current?.Toast("时段已切换：" + PartyTimeOfDay.PresetName(preset));
                    }
                });
            }
            int[] weatherPresets = { -1, 0, 1, 2, 3, 4 };
            string[] wNames = { "自动循环", "晴天", "多云", "小雨", "雷雨", "彩虹" };
            for (int i = 0; i < _weatherBtnImgs.Length; i++)
            {
                int preset = weatherPresets[i];
                string wLabel = wNames[i];
                _weatherBtnImgs[i]?.GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    if (PartyHud.Current?.OnWeatherPresetSelected != null)
                        PartyHud.Current.OnWeatherPresetSelected(preset);
                    else
                    {
                        PartyWeatherSource.LocalWeatherOverride = preset == -1 ? -2 : preset;
                        PartyHud.Current?.Toast("天气已切换：" + wLabel);
                    }
                });
            }

            FindChildComponent<Button>("m_go_AerialBar/m_go_AerialDeck/m_btn_AerialOrbit")?.onClick.AddListener(() => PartyHud.Current?.OnToggleAerialOrbit?.Invoke());
            FindChildComponent<Button>("m_go_AerialBar/m_go_AerialDeck/m_btn_AerialPhoto")?.onClick.AddListener(() => PartyHud.Current?.OnToggleAerialPhoto?.Invoke());
            FindChildComponent<Button>("m_go_AerialBar/m_go_AerialDeck/m_btn_AerialExit")?.onClick.AddListener(() => PartyHud.Current?.OnToggleAerial?.Invoke());
            FindChildComponent<Button>("m_btn_AerialPhotoRestore")?.onClick.AddListener(() => PartyHud.Current?.OnToggleAerialPhoto?.Invoke());
            FindChildComponent<Button>("m_go_ChatPanel/m_btn_ChatSend").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                SubmitChat();
            });
            for (byte i = 1; i <= 4; i++)
            {
                byte emote = i;
                FindChildComponent<Button>("m_go_EmoteBar/m_btn_Emote" + i).onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    PartyHud.Current?.SubmitEmote(emote);
                });
            }

            AddUIEvent<int, string, string, int>(INetEvent_Event.OnChatReceived, OnChatReceived);
            AddUIEvent<string>(INetEvent_Event.OnPlayerJoined, name => PartyHud.Current?.Toast(name + " 来到了小岛"));
            AddUIEvent(INetEvent_Event.OnPlayerLeft, () => PartyHud.Current?.Toast("有位朋友离开了小岛"));
        }

        void OnChatReceived(int fromId, string name, string text, int colorIndex)
        {
            PartyHud.Current?.AddChat(fromId, name, text, PartyWorldView.PlayerColors[Mathf.Abs(colorIndex) % PartyWorldView.PlayerColors.Length]);
            PartyHud.PlaySound("chat");
        }

        public void ActivateChat() => _chatField.ActivateInputField();

        public void SubmitChat()
        {
            string text = _chatField.text.Trim();
            _chatField.text = "";
            _chatField.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (_touchMode && _chatPanel != null) _chatPanel.gameObject.SetActive(false);
            if (text.Length > 0) PartyHud.Current?.SubmitChat(text);
        }

        public void AddChat(string name, string text, Color color)
        {
            _chatLines.Add("<color=#" + PartyUIBuilder.Hex(color) + ">" + name + "</color>：" + text);
            while (_chatLines.Count > 6) _chatLines.RemoveAt(0);
            _chatText.text = string.Join("\n", _chatLines);
        }

        public void AddSystemLine(string text)
        {
            _chatLines.Add("<color=#EBD4A3>" + text + "</color>");
            while (_chatLines.Count > 6) _chatLines.RemoveAt(0);
            _chatText.text = string.Join("\n", _chatLines);
        }

        /// <summary>每帧刷新状态栏、玩家列表、动作徽标。返回是否断线（wasRunning && !running）。</summary>
        public void Refresh(PartyClient client, PartyWorldView view)
        {
            FrameSyncClient<PartyInput> sync = client.Sync;
            PartySim sim = client.Sim;

            bool running = sync.State == SyncClientState.Running;
            string state = running ? "已同步" : (sync.State == SyncClientState.Recovering ? "追帧中" : "连接中");
            _statusText.text = "分线 " + (sync.LineId > 0 ? sync.LineId.ToString() : "-") + " · " + sim.Players.Count + "人\n" +
                              (sync.Stats.RttMs >= 0 ? sync.Stats.RttMs + "ms" : "-ms") + " · " + state;
            _stallDot.color = !running ? PartyUIBuilder.Bad : (sync.Stats.RttMs > 180 ? PartyUIBuilder.Warn : PartyUIBuilder.Good);

            _builder.Length = 0;
            _builder.Append("<color=#EBD4A3>✦ 联机队伍</color> · ").Append(sim.Players.Count).Append("人\n");
            int shown = 0;
            for (int i = 0; i < sim.Players.Count && shown < 6; i++, shown++)
            {
                PartyPlayer p = sim.Players[i];
                _builder.Append("<color=#").Append(PartyUIBuilder.Hex(view.ColorFor(p.Id))).Append(">●</color> ");
                _builder.Append(p.Id == client.PlayerId ? "<color=#F7DC9C>" : "<color=#F5F0E6>").Append(client.NameOf(p.Id)).Append("</color>");
                _builder.Append("  <color=#E7BE67>").Append(p.TotalCoins).Append("币</color>\n");
            }
            if (sim.Players.Count > shown) _builder.Append("<color=#B6B0A2>…还有 ").Append(sim.Players.Count - shown).Append(" 人</color>");
            string rosterNow = _builder.ToString();
            if (rosterNow != _lastRoster)
            {
                _lastRoster = rosterNow;
                _rosterText.text = rosterNow;
            }

            RefreshActions(client, view);
            RefreshWeatherIcon(view);
            RefreshAerial(view);
        }

        public void SetEnvPanelOpen(bool open)
        {
            if (_envPanel != null && _envPanel.activeSelf != open) _envPanel.SetActive(open);
        }

        public void SetWardrobeHidden(bool hidden)
        {
            if (gameObject != null && gameObject.activeSelf == hidden) gameObject.SetActive(!hidden);
        }

        void RefreshAerial(PartyWorldView view)
        {
            bool aerial = view != null && view.Aerial.Active;
            bool photo = aerial && view.Aerial.PhotoMode;
            bool suppressHint = aerial && view.Aerial.SuppressRestoreHint;
            if (aerial != _wasAerial || photo != _wasPhoto)
            {
                _wasAerial = aerial;
                _wasPhoto = photo;
                if (_statusPanel != null) _statusPanel.gameObject.SetActive(!photo);
                if (_gearRect != null) _gearRect.gameObject.SetActive(!photo);
                if (_aerialRect != null) _aerialRect.gameObject.SetActive(!photo);
                if (_wardrobeRect != null) _wardrobeRect.gameObject.SetActive(!photo);
                if (_petRect != null) _petRect.gameObject.SetActive(!photo);
                if (_shopRect != null) _shopRect.gameObject.SetActive(!photo);
                if (_homeRect != null) _homeRect.gameObject.SetActive(!photo);
                if (_photoRect != null) _photoRect.gameObject.SetActive(!photo);
                if (_coinBadgeRect != null) _coinBadgeRect.gameObject.SetActive(!photo);
                if (photo && _envPanel != null) _envPanel.SetActive(false);
                // 航拍期间收起玩家榜和聊天面板：避免左下聊天栏与航拍底栏“海拔 XXm”重叠且不遮挡西岛全景
                if (_rosterPanel != null) _rosterPanel.gameObject.SetActive(!aerial);
                if (_chatPanel != null) _chatPanel.gameObject.SetActive(!aerial && !_touchMode);
                if (_emoteBar != null && !_touchMode) _emoteBar.SetActive(!aerial);
            }
            if (_aerialBar != null && _aerialBar.activeSelf != (aerial && !photo))
                _aerialBar.SetActive(aerial && !photo);
            bool showRestore = photo && !suppressHint;
            if (_photoRestoreBtn != null && _photoRestoreBtn.activeSelf != showRestore)
                _photoRestoreBtn.SetActive(showRestore);
            if (_aerialBtnText != null) _aerialBtnText.text = aerial ? "返回" : "航拍";
            if (aerial && !photo && view != null)
            {
                if (_aerialAltText != null) _aerialAltText.text = "海拔 " + Mathf.RoundToInt(view.Aerial.Altitude) + "m";
                if (_aerialOrbitText != null) _aerialOrbitText.text = view.Aerial.AutoOrbit ? "停止绕岛" : (_touchMode ? "自动绕岛" : "绕岛 R");
                if (_aerialPhotoText != null) _aerialPhotoText.text = _touchMode ? "纯享" : "纯享 H";
            }
        }

        void RefreshWeatherIcon(PartyWorldView view)
        {
            if (_weatherIcon == null || view?.Weather == null) return;
            string spriteName = "weather_sunny";
            string wShort = "晴";
            Color tint = Color.white;
            switch (view.Weather.Sample.Dominant)
            {
                case WeatherKind.Cloudy:
                    spriteName = "weather_cloudy";
                    wShort = "云";
                    tint = new Color(1f, 1f, 1f, 0.92f);
                    break;
                case WeatherKind.LightRain:
                    spriteName = "weather_rain";
                    wShort = "雨";
                    tint = new Color(0.72f, 0.9f, 1f, 1f);
                    break;
                case WeatherKind.Thunderstorm:
                    spriteName = "weather_thunder";
                    wShort = "雷";
                    tint = new Color(1f, 0.94f, 0.58f, 1f);
                    break;
                case WeatherKind.Rainbow:
                    spriteName = "weather_rainbow";
                    wShort = "虹";
                    break;
            }
            if (view.Weather.Sample.Dominant == WeatherKind.Sunny && view.Weather.TimeLook.Night >= 0.55f)
            {
                spriteName = "weather_night";
                tint = Color.white;
            }
            Sprite sprite = view.Assets.GetSprite(spriteName);
            if (sprite != null) _weatherIcon.sprite = sprite;
            _weatherIcon.color = tint;
            if (_envBadgeText != null) _envBadgeText.text = wShort + "·" + view.Weather.TimeLook.Label;

            if (_envPanel != null && _envPanel.activeSelf)
            {
                Text envTitle = FindChildComponent<Text>("m_go_EnvPanel/m_text_EnvTitle");
                if (envTitle != null)
                {
                    bool isHost = PartyHud.Current?.IsHostController == null || PartyHud.Current.IsHostController();
                    envTitle.text = isHost ? "环境调节 · 房主切换将同步给全房成员" : "环境调节 · 由房主同步全房（点击仅本地预览）";
                }
                int[] tMap = { (int)TimeOfDayPreset.Auto, (int)TimeOfDayPreset.Day, (int)TimeOfDayPreset.Sunset, (int)TimeOfDayPreset.Night };
                for (int i = 0; i < _timeBtnImgs.Length; i++)
                    if (_timeBtnImgs[i] != null) PartyUIBuilder.SetButtonSprite(_timeBtnImgs[i], PartyWeatherSource.TimeOverride == tMap[i] ? "button_green" : "hud_pill");
                int[] wMap = { -1, 0, 1, 2, 3, 4 };
                int activeWeather = PartyWeatherSource.EffectiveUiWeather;
                for (int i = 0; i < _weatherBtnImgs.Length; i++)
                    if (_weatherBtnImgs[i] != null) PartyUIBuilder.SetButtonSprite(_weatherBtnImgs[i], activeWeather == wMap[i] ? "button_green" : "hud_pill");
            }
        }

        void RefreshActions(PartyClient client, PartyWorldView view)
        {
            PartyPlayer me = client.Sim.GetPlayer(client.PlayerId);
            FixBody body = client.Sim.Physics.GetBody(client.PlayerId);
            if (me == null || body == null) return;
            _dashFill.fillAmount = Mathf.Clamp01(me.DashCooldown / (float)client.Sim.DashCooldownTicks);
            bool carrying = body.Carrying != 0;
            _grabIcon.color = carrying ? PartyUIBuilder.Gold : PartyUIBuilder.Ivory;
            _grabLabel.text = carrying ? "K 扔出去" : "K 抓举";

            InteractOption opt = view != null ? view.CurrentInteract : default;
            bool showInteract = opt.Valid && view != null && !view.Aerial.Active && !view.WardrobeCameraActive && !view.PetCameraActive && !view.HomeCameraActive && (PartyHud.Current == null || (!PartyHud.Current.MenuOpen && !PartyHud.Current.BigMapOpen));
            if (_interactBtn != null && _interactBtn.activeSelf != showInteract) _interactBtn.SetActive(showInteract);
            if (showInteract && _interactLabel != null)
                _interactLabel.text = (_touchMode ? "" : "F ") + opt.Verb + " " + opt.TargetName;

            int quickId = PartySettings.GetPreferredQuickUseItemId();
            bool showQuickToy = quickId > 0 && view != null && !view.VehicleDriveActive && !me.Ride.Riding && !view.Aerial.Active && !view.BalloonRideActive && !view.WardrobeCameraActive && !view.PetCameraActive && !view.HomeCameraActive
                && (PartyHud.Current == null || (!PartyHud.Current.MenuOpen && !PartyHud.Current.BigMapOpen))
                && PartyShop.TryGetItem(quickId, out ShopItemDef quickDef);
            if (_quickToyBtn != null && _quickToyBtn.activeSelf != showQuickToy) _quickToyBtn.SetActive(showQuickToy);
            if (showQuickToy && _quickToyLabel != null && PartyShop.TryGetItem(quickId, out quickDef))
                _quickToyLabel.text = (_touchMode ? "用·" : "Q 用·") + quickDef.Name + " ×" + PartySettings.Wallet.GetCount(quickId);

            bool menuClosed = PartyHud.Current == null || (!PartyHud.Current.MenuOpen && !PartyHud.Current.BigMapOpen);
            bool camFree = view != null && !view.Aerial.Active && !view.WardrobeCameraActive && !view.PetCameraActive && !view.HomeCameraActive && !view.PhotoCameraActive && menuClosed;
            bool canRidePov = me.State == PartyPlayerState.Riding && PartyRidePov.SupportsFirstPerson(me.Ride.Kind) && camFree;
            bool canVehiclePov = camFree && view.VehicleDriveActive;
            bool showPovBtn = canRidePov || canVehiclePov;
            if (_ridePovBtn != null && _ridePovBtn.activeSelf != showPovBtn) _ridePovBtn.SetActive(showPovBtn);
            if (showPovBtn && _ridePovLabel != null)
            {
                bool isFirstPerson = canVehiclePov ? view.VehicleFirstPersonActive : view.RidePov.Active;
                _ridePovLabel.text = isFirstPerson ? (_touchMode ? "切第三视角" : "V 切第三视角") : (_touchMode ? "切第一视角" : "V 切第一视角");
            }

            bool showRaceBanner = camFree && view.VehicleDriveActive;
            if (_raceBanner != null && _raceBanner.activeSelf != showRaceBanner) _raceBanner.SetActive(showRaceBanner);
            if (_dashBadge != null && _dashBadge.activeSelf == view.VehicleDriveActive) _dashBadge.SetActive(!view.VehicleDriveActive);
            if (_grabBadge != null && _grabBadge.activeSelf == view.VehicleDriveActive) _grabBadge.SetActive(!view.VehicleDriveActive);
            if (showRaceBanner)
            {
                view.GetDrivingTelemetry(out string rMain, out string rSub, out float rFill);
                if (_raceFill != null) _raceFill.color = rFill > 0.25f ? new Color(0.28f, 0.86f, 1f, 1f) : new Color(1f, 0.56f, 0.22f, 1f);
                if (_raceMainText != null && _raceMainText.text != rMain) _raceMainText.text = rMain;
                if (_raceSubText != null && _raceSubText.text != rSub) _raceSubText.text = rSub;
                if (_raceFill != null) _raceFill.fillAmount = Mathf.Clamp01(rFill);
            }

            if (_shopCoinsText != null)
            {
                string wantCoins = PartySettings.Wallet.Coins.ToString();
                if (_shopCoinsText.text != wantCoins) _shopCoinsText.text = wantCoins;
                if (_shopLabel != null && _shopLabel.text != "商场") _shopLabel.text = "商场";
            }
            else if (_shopLabel != null)
            {
                string wantShop = "商场·" + PartySettings.Wallet.Coins + "币";
                if (_shopLabel.text != wantShop) _shopLabel.text = wantShop;
            }

            if (_hintText != null && (view == null || !view.Aerial.Active))
            {
                string shortName = !string.IsNullOrEmpty(opt.TargetName) && opt.TargetName.Length > 8 ? opt.TargetName.Substring(0, 8) + "…" : opt.TargetName;
                bool isSlidePov = canRidePov && (me.Ride.Kind == Rides.RideKind.Slide || me.Ride.Kind == Rides.RideKind.WaterSlide);
                string want = canVehiclePov
                    ? "W/S 油门刹车 · Shift 氮气 · Space 漂移 · R 扶正 · V 视角 · F 下车"
                    : canRidePov
                    ? (isSlidePov ? "V 切换第一/第三视角 · 拖动环顾四周 · 享受俯冲滑行" : "拖动环顾四周 · V 切换第一/第三视角 · 空格/F 下车")
                    : (showInteract && body.Grounded) ? ("发现 [" + shortName + "] · F 使用 · B 装扮 · G 商场 · H 家园")
                    : (me.State == PartyPlayerState.Swimming ? SwimHint
                    : (me.Water.State == WaterState.Shallow ? ShallowHint : DefaultHint));
                if (_hintText.text != want) _hintText.text = want;
            }
        }
    }
}
