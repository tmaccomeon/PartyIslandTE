using System.Collections.Generic;
using System.Text;
using GameLogic;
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
        Text _statusText, _rosterText, _chatText, _grabLabel;
        Image _stallDot, _dashFill, _grabIcon, _weatherIcon;
        InputField _chatField;
        RectTransform _rosterPanel, _chatPanel;
        GameObject _emoteBar;
        bool _touchMode;
        readonly List<string> _chatLines = new List<string>();
        readonly StringBuilder _builder = new StringBuilder();
        string _lastRoster = "";
        readonly List<RectTransform> _layoutPanels = new List<RectTransform>();

        public IReadOnlyList<RectTransform> LayoutPanels => _layoutPanels;
        public bool IsTyping => _chatField != null && _chatField.gameObject.activeInHierarchy && _chatField.isFocused;
        public bool ChatHasText => _chatField != null && _chatField.text.Length > 0;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _statusText = FindChildComponent<Text>("m_go_StatusPanel/m_text_Status");
            _stallDot = FindChildComponent<Image>("m_go_StatusPanel/m_img_StallDot");
            _weatherIcon = FindChildComponent<Image>("m_go_StatusPanel/m_img_WeatherIcon");
            _rosterPanel = (RectTransform)FindChild("m_go_RosterPanel");
            _rosterText = FindChildComponent<Text>("m_go_RosterPanel/m_text_Roster");
            _chatPanel = (RectTransform)FindChild("m_go_ChatPanel");
            _chatText = FindChildComponent<Text>("m_go_ChatPanel/m_text_Chat");
            _chatField = FindChildComponent<InputField>("m_go_ChatPanel/m_input_Chat");
            _emoteBar = FindChild("m_go_EmoteBar").gameObject;
            _dashFill = FindChildComponent<Image>("m_go_EmoteBar/m_go_DashBadge/m_img_DashCooldown");
            _grabIcon = FindChildComponent<Image>("m_go_EmoteBar/m_go_GrabBadge/m_img_GrabIcon");
            _grabLabel = FindChildComponent<Text>("m_go_EmoteBar/m_go_GrabBadge/m_text_GrabKey");
            _layoutPanels.Add((RectTransform)FindChild("m_go_StatusPanel"));
            _layoutPanels.Add((RectTransform)FindChild("m_btn_Gear"));
            _layoutPanels.Add(_rosterPanel);
            _layoutPanels.Add(_chatPanel);
            _layoutPanels.Add((RectTransform)_emoteBar.transform);
            PartyUIBuilder.AttachButtonFx(rectTransform);
        }

        /// <summary>切换触屏适配布局：隐藏键盘提示与右下栏、收起聊天到左中、下移玩家列表避开右上触屏按钮、启用安全区适配。</summary>
        public void SetTouchMode(bool touch)
        {
            _touchMode = touch;
            if (_emoteBar != null) _emoteBar.SetActive(!touch);
            if (touch)
            {
                if (_rosterPanel != null)
                {
                    _rosterPanel.anchoredPosition = new Vector2(-24f, -156f);
                    _rosterPanel.sizeDelta = new Vector2(290f, 206f);
                }
                if (_chatPanel != null)
                {
                    _chatPanel.anchoredPosition = new Vector2(24f, 300f);
                    _chatPanel.gameObject.SetActive(false);
                }
                if (gameObject.GetComponent<SafeAreaFitter>() == null)
                    gameObject.AddComponent<SafeAreaFitter>();
            }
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
            _chatLines.Add("<color=#" + PartyUIBuilder.Hex(color) + "><b>" + name + "</b></color>：" + text);
            while (_chatLines.Count > 5) _chatLines.RemoveAt(0);
            _chatText.text = string.Join("\n", _chatLines);
        }

        public void AddSystemLine(string text)
        {
            _chatLines.Add("<color=#2f7fbf>" + text + "</color>");
            while (_chatLines.Count > 5) _chatLines.RemoveAt(0);
            _chatText.text = string.Join("\n", _chatLines);
        }

        /// <summary>每帧刷新状态栏、玩家列表、动作徽标。返回是否断线（wasRunning && !running）。</summary>
        public void Refresh(PartyClient client, PartyWorldView view)
        {
            FrameSyncClient<PartyInput> sync = client.Sync;
            PartySim sim = client.Sim;

            bool running = sync.State == SyncClientState.Running;
            string state = running ? "已同步" : (sync.State == SyncClientState.Recovering ? "追帧中" : "连接中");
            _statusText.text = "分线 " + (sync.LineId > 0 ? sync.LineId.ToString() : "-") + "　在线 " + sim.Players.Count + " 人\n" +
                              (sync.Stats.RttMs >= 0 ? sync.Stats.RttMs + " ms" : "- ms") + "　" + state;
            _stallDot.color = !running ? PartyUIBuilder.Bad : (sync.Stats.RttMs > 180 ? PartyUIBuilder.Warn : PartyUIBuilder.Good);

            _builder.Length = 0;
            _builder.Append("<b>岛上的玩家</b>　").Append(sim.Players.Count).Append(" 人\n");
            int shown = 0;
            for (int i = 0; i < sim.Players.Count && shown < 8; i++, shown++)
            {
                PartyPlayer p = sim.Players[i];
                _builder.Append("<color=#").Append(PartyUIBuilder.Hex(view.ColorFor(p.Id))).Append(">●</color> ");
                _builder.Append(p.Id == client.PlayerId ? "<color=#e8890c><b>" : "<color=#33414f>").Append(client.NameOf(p.Id)).Append(p.Id == client.PlayerId ? "</b></color>" : "</color>");
                _builder.Append("　<color=#d97706>").Append(p.TotalCoins).Append("</color>\n");
            }
            if (sim.Players.Count > shown) _builder.Append("…还有 ").Append(sim.Players.Count - shown).Append(" 人");
            string rosterNow = _builder.ToString();
            if (rosterNow != _lastRoster)
            {
                _lastRoster = rosterNow;
                _rosterText.text = rosterNow;
            }

            RefreshActions(client);
            RefreshWeatherIcon(view);
        }

        void RefreshWeatherIcon(PartyWorldView view)
        {
            if (_weatherIcon == null || view?.Weather == null) return;
            string spriteName = "weather_sunny";
            Color tint = Color.white;
            switch (view.Weather.Sample.Dominant)
            {
                case WeatherKind.Cloudy:
                    spriteName = "weather_cloudy";
                    tint = new Color(1f, 1f, 1f, 0.92f);
                    break;
                case WeatherKind.LightRain:
                    spriteName = "weather_rain";
                    tint = new Color(0.72f, 0.9f, 1f, 1f);
                    break;
                case WeatherKind.Thunderstorm:
                    spriteName = "weather_thunder";
                    tint = new Color(1f, 0.94f, 0.58f, 1f);
                    break;
                case WeatherKind.Rainbow:
                    spriteName = "weather_rainbow";
                    break;
            }
            Sprite sprite = view.Assets.GetSprite(spriteName);
            if (sprite != null) _weatherIcon.sprite = sprite;
            _weatherIcon.color = tint;
        }

        void RefreshActions(PartyClient client)
        {
            PartyPlayer me = client.Sim.GetPlayer(client.PlayerId);
            FixBody body = client.Sim.Physics.GetBody(client.PlayerId);
            if (me == null || body == null) return;
            _dashFill.fillAmount = Mathf.Clamp01(me.DashCooldown / (float)client.Sim.DashCooldownTicks);
            bool carrying = body.Carrying != 0;
            _grabIcon.color = carrying ? PartyUIBuilder.Gold : Color.white;
            _grabLabel.text = carrying ? "K 扔出去" : "K 抓举";
        }
    }
}
