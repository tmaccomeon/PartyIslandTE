using GameLogic;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 登录窗口：启动画面 + 名字/颜色/造型选择 + 进入按钮。Prefab 由 PartyUIPrefabBuilder 生成。
    /// </summary>
    [Window(UILayer.UI, "LoginUI")]
    public class LoginUI : UIWindow
    {
        GameObject _splash;
        CanvasGroup _splashGroup;
        float _splashTime;
        InputField _nameField;
        Text _tipText;
        Text _lanBtnLabel;
        GameObject _lanPanel;
        Text _localIpText;
        Text _lanEmptyText;
        Text _lanHintText;
        InputField _lanHostField;
        readonly Image[] _colorRings = new Image[8];
        readonly Image[] _lookButtons = new Image[PartyLook.Count];
        readonly Button[] _lanRoomButtons = new Button[4];
        readonly Text[] _lanRoomLabels = new Text[4];
        readonly PartyLanRoomInfo[] _lanRoomCache = new PartyLanRoomInfo[4];
        int _chosenColor = -1, _chosenLook = -1;
        float _lanRefreshTimer;
        int _lastRoomCount = -1;
        string _lastShownLocalIp = "";

        public bool LanPanelOpen => _lanPanel != null && _lanPanel.activeSelf;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _splash = FindChild("m_go_Splash").gameObject;
            _splashGroup = _splash.GetComponent<CanvasGroup>();
            _nameField = FindChildComponent<InputField>("m_rect_Card/m_input_Name");
            _tipText = FindChildComponent<Text>("m_rect_Card/m_text_Tip");
            _lanBtnLabel = FindChildComponent<Text>("m_rect_Card/m_btn_Lan/m_text_Label");
            _lanPanel = FindChild("m_go_LanPanel")?.gameObject;
            if (_lanPanel != null)
            {
                _localIpText = FindChildComponent<Text>("m_go_LanPanel/m_rect_LanCard/m_go_LocalIpBar/m_text_LocalIp");
                _lanEmptyText = FindChildComponent<Text>("m_go_LanPanel/m_rect_LanCard/m_go_RoomList/m_text_LanEmpty");
                _lanHintText = FindChildComponent<Text>("m_go_LanPanel/m_rect_LanCard/m_text_LanHint");
                _lanHostField = FindChildComponent<InputField>("m_go_LanPanel/m_rect_LanCard/m_input_LanHost");
                for (int i = 0; i < 4; i++)
                {
                    _lanRoomButtons[i] = FindChildComponent<Button>("m_go_LanPanel/m_rect_LanCard/m_go_RoomList/m_btn_LanRoom" + i);
                    _lanRoomLabels[i] = FindChildComponent<Text>("m_go_LanPanel/m_rect_LanCard/m_go_RoomList/m_btn_LanRoom" + i + "/m_text_Label");
                }
            }
            for (int i = 0; i < 8; i++)
                _colorRings[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Color" + i);
            for (int i = 0; i < PartyLook.Count; i++)
                _lookButtons[i] = FindChildComponent<Image>("m_rect_Card/m_btn_Look" + i);
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
            if (_lanPanel != null) PartyUIBuilder.AttachPop(_lanPanel.transform, "m_rect_LanCard");
            PartyUIBuilder.AttachPop(rectTransform, "m_go_Splash/m_img_Logo", 0.5f);
        }

        protected override void RegisterEvent()
        {
            for (int i = 0; i < 8; i++)
            {
                int index = i;
                _colorRings[i].GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    _chosenColor = _chosenColor == index ? -1 : index;
                    RefreshLoginChoices();
                });
            }
            for (int i = 0; i < PartyLook.Count; i++)
            {
                int index = i;
                _lookButtons[i].GetComponent<Button>().onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    _chosenLook = _chosenLook == index ? -1 : index;
                    RefreshLoginChoices();
                });
            }
            FindChildComponent<Button>("m_rect_Card/m_btn_Enter").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                SubmitLogin();
            });
            FindChildComponent<Button>("m_rect_Card/m_btn_Lan")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("open");
                OpenLanPanel(true);
            });
            if (_lanPanel != null)
            {
                FindChildComponent<Button>("m_go_LanPanel/m_rect_LanCard/m_btn_LanClose")?.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("close");
                    OpenLanPanel(false);
                });
                FindChildComponent<Button>("m_go_LanPanel/m_rect_LanCard/m_btn_LanRefresh")?.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    PartyHud.Current?.Session?.StartLanDiscovery();
                    RefreshLanUi(true);
                });
                FindChildComponent<Button>("m_go_LanPanel/m_rect_LanCard/m_btn_LanJoin")?.onClick.AddListener(() =>
                {
                    PartyHud.PlaySound("click");
                    TryJoinManualLan();
                });
                for (int i = 0; i < 4; i++)
                {
                    int slot = i;
                    _lanRoomButtons[i]?.onClick.AddListener(() =>
                    {
                        PartyHud.PlaySound("click");
                        PartyLanRoomInfo info = _lanRoomCache[slot];
                        if (info != null) JoinLanTarget(info.HostIp, info.BusinessPort);
                    });
                }
            }
        }

        protected override void OnCreate()
        {
            _chosenColor = PartySettings.ColorIndex;
            _chosenLook = PartySettings.LookIndex;
            _nameField.text = PartySettings.PlayerName;
            if (_lanHostField != null && !string.IsNullOrEmpty(PartySettings.LastLanHost))
                _lanHostField.text = PartySettings.LastLanHost;
            RefreshLoginChoices();
            RefreshLanUi(true);
        }

        void RefreshLoginChoices()
        {
            int activeColor = _chosenColor >= 0 ? _chosenColor : 0;
            int activeLook = _chosenLook >= 0 ? _chosenLook : 0;
            for (int i = 0; i < _colorRings.Length; i++)
            {
                bool active = i == activeColor;
                _colorRings[i].color = active ? PartyUIBuilder.SwatchSelected : PartyUIBuilder.SwatchIdle;
                Transform fill = _colorRings[i].transform.Find("m_img_Fill");
                if (fill != null) fill.localScale = active ? Vector3.one * 0.86f : Vector3.one;
            }
            for (int i = 0; i < _lookButtons.Length; i++)
                PartyUIBuilder.SetButtonSprite(_lookButtons[i], i == activeLook ? "button" : "button_grey");
        }

        public bool IsTyping => (_nameField != null && _nameField.isFocused) || (_lanHostField != null && _lanHostField.isFocused);
        public string TypedName { get => _nameField.text; set => _nameField.text = value; }

        string SaveProfileInputs()
        {
            string name = _nameField.text.Trim();
            if (name.Length == 0) name = "小岛客" + Random.Range(10, 99);
            PartySettings.PlayerName = name;
            PartySettings.ColorIndex = _chosenColor;
            PartySettings.LookIndex = _chosenLook;
            PartySettings.Save();
            return name;
        }

        public void SubmitLogin()
        {
            string name = SaveProfileInputs();
            PartyHud.Current?.SubmitLogin(name, _chosenColor, _chosenLook);
        }

        public void OpenLanPanel(bool open)
        {
            if (_lanPanel == null) return;
            _lanPanel.SetActive(open);
            if (_lanHintText != null)
            {
                _lanHintText.color = PartyUIBuilder.InkSoft;
                _lanHintText.text = "支持 手机↔手机、手机↔电脑 连同一个 Wi-Fi 一起玩";
                PartyUIBuilder.ApplyUnifiedTextShadow(_lanHintText);
            }
            if (open)
            {
                if (_lanHostField != null && string.IsNullOrEmpty(_lanHostField.text) && !string.IsNullOrEmpty(PartySettings.LastLanHost))
                    _lanHostField.text = PartySettings.LastLanHost;
                RefreshLanUi(true);
            }
        }

        void TryJoinManualLan()
        {
            string raw = _lanHostField != null ? _lanHostField.text : "";
            if (!PartyLanDiscovery.TryParseHostPort(raw, 7800, out string host, out int port))
            {
                if (_lanHintText != null)
                {
                    _lanHintText.color = new Color(0.76f, 0.18f, 0.22f);
                    _lanHintText.text = "请输入有效的房主 IP，例如 192.168.1.105";
                    PartyUIBuilder.ApplyUnifiedTextShadow(_lanHintText);
                }
                return;
            }
            JoinLanTarget(host, port);
        }

        void JoinLanTarget(string host, int port)
        {
            string name = SaveProfileInputs();
            OpenLanPanel(false);
            PartyHud.Current?.SubmitJoinLan(host, port, name, _chosenColor, _chosenLook);
        }

        void RefreshLanUi(bool force)
        {
            PartySession session = PartyHud.Current?.Session;
            string localIp = session != null ? session.LocalLanIp : "";
            PartyLanScanner scanner = session?.LanScanner;
            int roomCount = scanner != null ? scanner.Rooms.Count : 0;
            bool scannerDirty = scanner != null && scanner.Dirty;

            if (!force && !scannerDirty && roomCount == _lastRoomCount && localIp == _lastShownLocalIp) return;
            _lastRoomCount = roomCount;
            _lastShownLocalIp = localIp;
            if (scanner != null) scanner.ClearDirty();

            if (_lanBtnLabel != null)
                _lanBtnLabel.text = roomCount > 0 ? "局域网 (" + roomCount + ")" : "局域网联机";

            if (_tipText != null)
            {
                if (!string.IsNullOrEmpty(localIp))
                    _tipText.text = "本机 IP: " + localIp + " · 点进入直接开房，同 Wi-Fi 点右侧加入";
                else
                    _tipText.text = "点「进入小岛」直接游玩并开房 · 同 Wi-Fi 好友点右侧加入";
            }

            if (_localIpText != null)
            {
                _localIpText.text = !string.IsNullOrEmpty(localIp)
                    ? "本机局域网 IP：" + localIp + "（点「进入小岛」即作为房主等待加入）"
                    : "未检测到 Wi-Fi 局域网 IP · 请确认已连上同一个 Wi-Fi 路由器";
            }

            if (_lanEmptyText != null) _lanEmptyText.gameObject.SetActive(roomCount == 0);
            for (int i = 0; i < 4; i++)
            {
                Button btn = _lanRoomButtons[i];
                if (btn == null) continue;
                if (scanner != null && i < scanner.Rooms.Count)
                {
                    PartyLanRoomInfo r = scanner.Rooms[i];
                    _lanRoomCache[i] = r;
                    btn.gameObject.SetActive(true);
                    if (_lanRoomLabels[i] != null)
                    {
                        string tag = string.IsNullOrEmpty(r.PlatformTag) ? "" : "[" + r.PlatformTag + "] ";
                        string portSuffix = r.BusinessPort != 7800 ? ":" + r.BusinessPort : "";
                        _lanRoomLabels[i].text = tag + r.HostName + " 的小岛 · " + r.PlayerCount + "/" + r.MaxPlayers + "人 · " + r.HostIp + portSuffix + "  ▶ 加入";
                    }
                }
                else
                {
                    _lanRoomCache[i] = null;
                    btn.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>显示登录卡片（窗口被复用时卡片可能还是 HideLogin 收起的状态）。</summary>
        public void ShowLogin()
        {
            FindChild("m_img_Dim").gameObject.SetActive(true);
            FindChild("m_rect_Card").gameObject.SetActive(true);
            OpenLanPanel(false);
            RefreshLanUi(true);
        }

        /// <summary>登岛后收起登录卡片；启动画面至少再亮 0.8 秒。</summary>
        public void HideLogin()
        {
            OpenLanPanel(false);
            FindChild("m_img_Dim").gameObject.SetActive(false);
            FindChild("m_rect_Card").gameObject.SetActive(false);
            _splashTime = Mathf.Max(_splashTime, 0.8f);
        }

        protected override void OnUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _lanRefreshTimer += dt;
            if (_lanRefreshTimer >= 0.3f)
            {
                _lanRefreshTimer = 0f;
                RefreshLanUi(false);
            }

            if (_splash == null) return;
            _splashTime += Mathf.Min(dt, 0.05f);      // 启动第一帧很长，不能让它把启动画面直接跳过
            _splashGroup.alpha = 1f - Mathf.Clamp01((_splashTime - 0.9f) / 0.5f);
            if (_splashTime > 1.4f)
            {
                UnityEngine.Object.Destroy(_splash);
                _splash = null;
            }
        }
    }
}
