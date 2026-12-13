using GameLogic;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 暂停菜单窗口：继续游戏、设置、退出游戏。
    /// </summary>
    [Window(UILayer.Top, "MenuUI")]
    public class MenuUI : UIWindow
    {
        Text _lanInfoText;
        float _refreshTimer;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _lanInfoText = FindChildComponent<Text>("m_rect_Card/m_text_LanInfo");
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
        }

        protected override void OnCreate()
        {
            RefreshLanInfo();
        }

        void RefreshLanInfo()
        {
            if (_lanInfoText == null) return;
            PartySession session = PartyHud.Current?.Session;
            if (session == null) { _lanInfoText.text = ""; return; }
            if (session.JoinedLanRoom)
                _lanInfoText.text = "已加入局域网房间：" + session.ServerHost;
            else if (session.JoinedExisting)
                _lanInfoText.text = "已加入本机局域网房间（127.0.0.1）";
            else if (session.IsHostingLan)
            {
                string ip = !string.IsNullOrEmpty(session.LocalLanIp) ? session.LocalLanIp : PartyLanDiscovery.GetPrimaryLanIPv4();
                _lanInfoText.text = string.IsNullOrEmpty(ip)
                    ? "局域网房主已开启（端口 " + session.serverOptions.BusinessPort + "）"
                    : "房主 IP：" + ip + "（同 Wi-Fi 可加入）";
            }
            else
                _lanInfoText.text = "当前为单机离线模式";
        }

        protected override void OnUpdate()
        {
            _refreshTimer += UnityEngine.Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.8f)
            {
                _refreshTimer = 0f;
                RefreshLanInfo();
            }
        }

        protected override void RegisterEvent()
        {
            FindChildComponent<Button>("m_rect_Card/m_btn_Resume").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("close");
                PartyHud.Current?.ShowPause(false);
            });
            FindChildComponent<Button>("m_rect_Card/m_btn_Wardrobe")?.onClick.AddListener(() =>
            {
                PartyHud.PlaySound("open");
                PartyHud.Current?.ShowPause(false);
                PartyHud.Current?.OpenWardrobe();
            });
            FindChildComponent<Button>("m_rect_Card/m_btn_Settings").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("open");
                PartyHud.Current?.ShowPause(false);
                PartyHud.Current?.ShowSettings(true);
            });
            FindChildComponent<Button>("m_rect_Card/m_btn_Quit").onClick.AddListener(() =>
            {
                PartyHud.PlaySound("click");
                PartyHud.Current?.RequestQuit();
            });
        }
    }
}
