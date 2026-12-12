using System;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland.Tests;
using NUnit.Framework;

namespace LobbySync.DemoEditTests
{
    /// <summary>把派对小岛的玩法规则测试接入 Unity 的 Test Runner（EditMode）。</summary>
    public class PartyIslandEditTests
    {
        static IEnumerable<TestCaseData> Cases()
        {
            foreach (KeyValuePair<string, Action> test in PartyTestCases.All())
                yield return new TestCaseData(test.Value).SetName(test.Key);
        }

        [TestCaseSource(nameof(Cases))]
        public void Run(Action test) => test();

        /// <summary>确定性回放的编辑器入口：6000 帧固定输入，每 100 帧一个状态指纹，写到 docs/evidence/determinism/。</summary>
        [Test]
        public void 确定性回放指纹_编辑器入口()
        {
            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(
                UnityEngine.Application.dataPath, "../../docs/evidence/determinism/replay_editmode.txt"));
            LobbySync.Demo.PartyIsland.PartyReplay.WriteFingerprints(path);
            Assert.IsTrue(System.IO.File.Exists(path), "指纹文件应该写出来");
            string[] lines = System.IO.File.ReadAllLines(path);
            Assert.Greater(lines.Length, 10, "应该有几十行指纹，实际 " + lines.Length);
        }

        [Test]
        public void 家园DIY面板_Prefab结构和控件齐全()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/AssetRaw/UI/HomeUI.prefab");
            Assert.IsNotNull(prefab, "HomeUI.prefab 应该已经生成");
            Assert.IsNotNull(prefab.GetComponent<UnityEngine.UI.GraphicRaycaster>(), "HomeUI 需要 GraphicRaycaster 响应点地与按钮交互");
            foreach (string child in new[]
            {
                "m_go_TopBar", "m_go_Dock", "m_go_SelectBar", "m_go_Dock/m_go_ItemRow", "m_go_Dock/m_go_StyleRow",
                "m_go_TopBar/m_btn_GoHome", "m_go_TopBar/m_btn_Photo", "m_go_TopBar/m_btn_HomeClose",
                "m_go_Dock/m_btn_Tab0", "m_go_Dock/m_btn_Tab5", "m_go_Dock/m_btn_Rotate", "m_go_Dock/m_btn_ResetDefault",
                "m_go_Dock/m_go_ItemRow/m_btn_Card0", "m_go_Dock/m_go_StyleRow/m_btn_Style0"
            })
                Assert.IsNotNull(prefab.transform.Find(child), "HomeUI.prefab 缺少节点：" + child);
        }

        [Test]
        public void 街机打地鼠与邮筒心愿单_Prefab结构齐全()
        {
            var arcade = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/AssetRaw/UI/ArcadeUI.prefab");
            Assert.IsNotNull(arcade, "ArcadeUI.prefab 应该已经生成");
            Assert.IsNotNull(arcade.GetComponent<UnityEngine.UI.GraphicRaycaster>(), "ArcadeUI 需要 GraphicRaycaster");
            foreach (string child in new[] { "m_rect_Card/m_text_Score", "m_rect_Card/m_text_Timer", "m_rect_Card/m_btn_Start", "m_rect_Card/m_btn_Hole0", "m_rect_Card/m_btn_Hole8" })
                Assert.IsNotNull(arcade.transform.Find(child), "ArcadeUI.prefab 缺少节点：" + child);

            var mailbox = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/AssetRaw/UI/MailboxUI.prefab");
            Assert.IsNotNull(mailbox, "MailboxUI.prefab 应该已经生成");
            Assert.IsNotNull(mailbox.GetComponent<UnityEngine.UI.GraphicRaycaster>(), "MailboxUI 需要 GraphicRaycaster");
            foreach (string child in new[] { "m_rect_Card/m_text_Summary", "m_rect_Card/m_go_Quest0/m_btn_Claim", "m_rect_Card/m_go_Quest5/m_btn_Claim", "m_rect_Card/m_btn_ResetRound" })
                Assert.IsNotNull(mailbox.transform.Find(child), "MailboxUI.prefab 缺少节点：" + child);

            var hud = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/AssetRaw/UI/IslandHudUI.prefab");
            Assert.IsNotNull(hud, "IslandHudUI.prefab 应该存在");
            Assert.IsNotNull(hud.transform.Find("m_btn_QuickToy"), "IslandHudUI.prefab 缺少 m_btn_QuickToy 快捷玩具按钮");
            Assert.IsNotNull(hud.transform.Find("m_btn_Photo"), "IslandHudUI.prefab 缺少 m_btn_Photo 拍照按钮");

            var photo = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/AssetRaw/UI/PhotoUI.prefab");
            Assert.IsNotNull(photo, "PhotoUI.prefab 应该已经生成");
            Assert.IsNotNull(photo.GetComponent<UnityEngine.UI.GraphicRaycaster>(), "PhotoUI 需要 GraphicRaycaster");
            foreach (string child in new[]
            {
                "m_go_FrameOverlay", "m_img_Flash", "m_go_Dock/m_btn_Pose0", "m_go_Dock/m_btn_Pose5",
                "m_go_Dock/m_btn_Frame0", "m_go_Dock/m_btn_Frame3", "m_go_Dock/m_btn_PetToggle",
                "m_go_Dock/m_btn_Shutter", "m_go_Dock/m_btn_Close"
            })
                Assert.IsNotNull(photo.transform.Find(child), "PhotoUI.prefab 缺少节点：" + child);

            var minimap = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/AssetRaw/UI/MinimapUI.prefab");
            Assert.IsNotNull(minimap, "MinimapUI.prefab 应该已经生成");
            for (int i = 1; i <= 6; i++)
                Assert.IsNotNull(minimap.transform.Find("m_go_BigPanel/m_rect_Card/m_btn_Warp" + i), "MinimapUI.prefab 缺少全岛传送按钮 m_btn_Warp" + i);
        }
    }
}
