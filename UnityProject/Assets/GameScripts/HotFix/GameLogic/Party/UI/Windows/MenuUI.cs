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
        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            PartyUIBuilder.AttachButtonFx(rectTransform);
            PartyUIBuilder.AttachPop(rectTransform, "m_rect_Card");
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
