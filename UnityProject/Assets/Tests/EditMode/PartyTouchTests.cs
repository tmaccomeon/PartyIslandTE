using System;
using LobbySync.Demo.PartyIsland;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.DemoEditTests
{
    /// <summary>
    /// 触屏输入状态机、尺寸安全区换算与多平台画像的 EditMode 单元测试（迁移自 Staging/Touch/_verify）。
    /// </summary>
    public class PartyTouchTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector2 StickCenter = new Vector2(160f, 160f);
        static readonly Rect JumpRect = new Rect(1430f, 40f, 130f, 130f);
        static readonly Rect DashRect = new Rect(1300f, 40f, 104f, 104f);
        static readonly Rect GrabRect = new Rect(1456f, 190f, 104f, 104f);
        static readonly Rect EmoteRect = new Rect(1300f, 160f, 104f, 104f);
        static readonly Rect ChatRect = new Rect(1250f, 770f, 104f, 104f);
        static readonly Rect MapRect = new Rect(1370f, 770f, 104f, 104f);

        static TouchInput Make(out ScriptedTouchSource touches)
        {
            touches = new ScriptedTouchSource { ScreenSize = new Vector2(1600f, 900f), Dpi = 160f };
            var input = new TouchInput(touches);
            TouchControlsModel m = input.Model;
            m.StickCenter = StickCenter;
            m.StickRadius = 90f;
            m.StickGrabRadius = 150f;
            m.StickDeadZone = 0.18f;
            m.SetButtonRect(TouchButtonId.Jump, JumpRect);
            m.SetButtonRect(TouchButtonId.Dash, DashRect);
            m.SetButtonRect(TouchButtonId.Grab, GrabRect);
            m.SetButtonRect(TouchButtonId.Emote, EmoteRect);
            m.SetButtonRect(TouchButtonId.Chat, ChatRect);
            m.SetButtonRect(TouchButtonId.Map, MapRect);
            for (int i = 0; i < PartyInput.MaxEmote; i++)
                m.SetButtonRect(TouchButtonId.Emote1 + i, new Rect(1100f + i * 118f, 320f, 104f, 104f));
            return input;
        }

        static void Run(TouchInput input, int frames, Action<int> eachFrame = null, bool blocked = false)
        {
            for (int i = 0; i < frames; i++)
            {
                input.Tick(Dt, blocked);
                eachFrame?.Invoke(i);
            }
        }

        static void AssertNear(float actual, float expected, float tol = 0.01f, string msg = "")
            => Assert.AreEqual(expected, actual, tol, msg);

        [Test]
        public void T1_摇杆死区_线性过渡_推满奔跑_松手归零()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            t.Begin(0, StickCenter, 0f).MoveTo(StickCenter + new Vector2(45f, 0f), 0.5f).Hold(0.2f).MoveTo(StickCenter + new Vector2(300f, 0f), 0.5f).Hold(0.2f);

            input.Tick(Dt, false);
            Assert.IsTrue(input.Model.StickActive);
            Assert.AreEqual(0f, input.Move.magnitude);

            Run(input, 5);
            Assert.AreEqual(0f, input.Move.magnitude, "死区内应为零");

            Run(input, 30);
            AssertNear(input.Move.x, 0.3902f, 0.01f, "推一半扣死区约 0.39");
            Assert.IsFalse(input.Sprint);
            AssertNear(input.Model.StickKnobOffset.x, 45f, 0.5f);

            Run(input, 42);
            AssertNear(input.Move.x, 1f);
            AssertNear(input.Model.StickKnobOffset.x, 90f, 0.05f);
            Assert.IsTrue(input.Sprint);
            Assert.AreEqual(0f, input.LookDelta.magnitude);

            Run(input, 20);
            Assert.IsTrue(t.IsDone);
            Assert.IsFalse(input.Model.StickActive);
            Assert.AreEqual(0f, input.Move.magnitude);
            Assert.AreEqual(0f, input.Model.StickKnobOffset.magnitude);
        }

        [Test]
        public void T2_摇杆斜向归一化()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            t.Begin(0, StickCenter + new Vector2(20f, -30f), 0f).MoveTo(StickCenter + new Vector2(-200f, 200f), 0.1f).Hold(0.5f);
            Run(input, 20);
            AssertNear(input.Move.magnitude, 1f);
            AssertNear(input.Move.x, -0.7071f);
            AssertNear(input.Move.y, 0.7071f);
        }

        [Test]
        public void T3_按钮按住_多指与滑出取消()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            t.Begin(0, StickCenter, 0f).MoveTo(StickCenter + new Vector2(0f, 200f), 0.05f).Hold(1f);
            t.Tap(1, JumpRect.center, 0.2f, 0.3f);
            t.Tap(2, DashRect.center, 0.3f, 0.1f);
            t.Drag(3, MapRect.center, MapRect.center + new Vector2(0f, -300f), 0.6f, 0.1f);

            int jumpPressed = 0, jumpHeld = 0, dashHeld = 0, mapClicks = 0, mapHeld = 0;
            bool movedWhileJumping = false, lookedEver = false;
            Run(input, 70, _ =>
            {
                if (input.Model.WasPressed(TouchButtonId.Jump)) jumpPressed++;
                if (input.Jump) { jumpHeld++; if (input.Move.y > 0.9f) movedWhileJumping = true; }
                if (input.Dash) dashHeld++;
                if (input.OpenMapPressed) mapClicks++;
                if (input.Model.IsHeld(TouchButtonId.Map)) mapHeld++;
                if (input.LookDelta.sqrMagnitude > 0f) lookedEver = true;
            });
            Assert.AreEqual(1, jumpPressed);
            Assert.That(jumpHeld, Is.InRange(17, 20));
            Assert.That(dashHeld, Is.InRange(5, 8));
            Assert.IsTrue(movedWhileJumping);
            Assert.Greater(mapHeld, 0);
            Assert.AreEqual(0, mapClicks, "按钮按下滑出松开不算点击");
            Assert.IsFalse(lookedEver, "按钮起点滑出不转镜头");
            Assert.IsFalse(input.Jump || input.Dash || input.Grab);
        }

        [Test]
        public void T4_点击聊天地图与表情盘()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            Vector2 emote3 = new Rect(1100f + 2 * 118f, 320f, 104f, 104f).center;
            t.Tap(0, emote3, 0.0f);
            t.Tap(1, ChatRect.center, 0.2f);
            t.Tap(2, MapRect.center, 0.4f);
            t.Tap(3, EmoteRect.center, 0.6f);
            t.Tap(4, emote3, 0.9f);

            int chat = 0, map = 0;
            byte early = 0, late = 0;
            bool openAt08 = false, openAtEnd = true;
            Run(input, 80, f =>
            {
                if (input.OpenChatPressed) chat++;
                if (input.OpenMapPressed) map++;
                byte e = input.ConsumeEmote();
                if (e != 0) { if (f < 50) early = e; else late = e; }
                if (f == 48) openAt08 = input.EmoteTrayOpen;
                if (f == 79) openAtEnd = input.EmoteTrayOpen;
            });
            Assert.AreEqual(1, chat);
            Assert.AreEqual(1, map);
            Assert.AreEqual(0, early);
            Assert.IsTrue(openAt08);
            Assert.AreEqual(3, late);
            Assert.IsFalse(openAtEnd);
            Assert.AreEqual(0, input.ConsumeEmote());
        }

        [Test]
        public void T5_右半屏单指滑转镜头与左半屏及界面遮挡屏蔽()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            t.UiHitTest = p => p.x > 600f && p.x < 1000f && p.y > 780f;

            t.Drag(0, new Vector2(1000f, 500f), new Vector2(1160f, 580f), 0f, 0.5f);
            float sumX = 0f, sumY = 0f;
            Run(input, 40, _ => { sumX += input.LookDelta.x; sumY += input.LookDelta.y; });
            float expected = 2.54f * TouchInput.LookUnitsPerCentimeter;
            AssertNear(sumX, expected, 0.05f);
            AssertNear(sumY, expected * 0.5f, 0.05f);

            t.Clear();
            t.Drag(0, new Vector2(500f, 500f), new Vector2(700f, 500f), 0f, 0.3f);
            float sum = 0f;
            Run(input, 30, _ => sum += Mathf.Abs(input.LookDelta.x) + Mathf.Abs(input.LookDelta.y));
            Assert.AreEqual(0f, sum, "左半边滑动不转镜头");

            t.Clear();
            t.Drag(0, new Vector2(900f, 820f), new Vector2(1300f, 500f), 0f, 0.3f);
            sum = 0f;
            Run(input, 30, _ => sum += Mathf.Abs(input.LookDelta.x) + Mathf.Abs(input.LookDelta.y));
            Assert.AreEqual(0f, sum, "按在界面上不转镜头");
        }

        [Test]
        public void T6_双指捏合缩放与屏蔽后不恢复()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            t.Pinch(0, 1, new Vector2(1100f, 500f), 100f, 420f, 0f, 0.5f);
            float zoom = 0f, look = 0f;
            Run(input, 40, _ => { zoom += input.ZoomDelta; look += Mathf.Abs(input.LookDelta.x) + Mathf.Abs(input.LookDelta.y); });
            AssertNear(zoom, 5.08f * TouchInput.ZoomUnitsPerCentimeter, 0.05f);
            Assert.AreEqual(0f, look);

            t.Clear();
            t.Begin(0, StickCenter, 0f).MoveTo(StickCenter + new Vector2(90f, 0f), 0.05f).Hold(2f);
            t.Tap(1, JumpRect.center, 0.1f, 2f);
            Run(input, 20);
            Assert.IsTrue(input.Move.x > 0.99f && input.Jump);
            Run(input, 30, null, true);
            Assert.IsTrue(input.Move.magnitude == 0f && !input.Jump);
            Run(input, 20);
            Assert.IsTrue(input.Move.magnitude == 0f && !input.Jump, "解除屏蔽后仍按着的手指不应突然生效");
        }

        [Test]
        public void T7_物理尺寸9毫米换算_安全区锚点与多平台画像()
        {
            AssertNear(TouchMetrics.MillimetersToPixels(25.4f, 160f), 160f);
            float minUnits = TouchMetrics.MinCanvasUnits(9f, 420f, 1.2f);
            AssertNear(minUnits, 124.02f, 0.05f);
            TouchMetrics.SafeAnchors(new Rect(132f, 63f, 2172f, 1062f), 2436f, 1125f, out Vector2 min, out Vector2 max);
            AssertNear(min.x, 0.0542f, 0.001f);
            AssertNear(min.y, 0.056f, 0.001f);
            AssertNear(max.x, 0.9458f, 0.001f);
            AssertNear(max.y, 1f, 0.001f);

            var win = new DesktopPlatformProfile(false);
            Assert.IsFalse(win.UseTouchControls);
            Assert.IsTrue(win.CanHostLocalServer);
            Assert.AreEqual(PartyTransport.Kcp, win.SupportedTransports[0]);
            Assert.AreEqual(2, win.DefaultQuality);

            var touchWin = PlatformProfiles.DesktopTouch();
            Assert.IsTrue(touchWin.UseTouchControls);
            Assert.IsInstanceOf<TouchInput>(touchWin.CreateInput());

            var mob = new MobilePlatformProfile();
            Assert.IsTrue(mob.UseTouchControls);
            Assert.IsTrue(mob.CanHostLocalServer, "移动端现在应支持作为局域网 KCP 房主开房");
            LobbySync.IServerTransport mobSrv = mob.CreateServerTransport(new PartyTransportSettings { Kind = PartyTransport.Kcp });
            Assert.IsNotNull(mobSrv);
            Assert.AreEqual("LobbySync.Kcp.KcpServerTransport", mobSrv.GetType().FullName);
            Assert.AreEqual(PartyAssetDelivery.Offline, mob.Assets.DefaultDelivery);

            var web = new WebGLPlatformProfile();
            Assert.IsFalse(web.CanHostLocalServer);
            Assert.AreEqual(PartyTransport.WebSocket, web.SupportedTransports[0]);
        }

        [Test]
        public void T8_浮动摇杆_左下空白随按随跟_松手回位()
        {
            TouchInput input = Make(out ScriptedTouchSource t);
            input.Model.FloatingStickBounds = new Rect(0f, 0f, 700f, 520f);

            Vector2 dynamicPos = new Vector2(460f, 340f);
            t.Begin(0, dynamicPos, 0f).MoveTo(dynamicPos + new Vector2(90f, 0f), 0.1f).Hold(0.3f);
            Run(input, 15);
            Assert.IsTrue(input.Model.StickActive);
            AssertNear(input.Model.ActiveStickCenter.x, dynamicPos.x, 1f);
            AssertNear(input.Model.ActiveStickCenter.y, dynamicPos.y, 1f);
            AssertNear(input.Move.x, 1f, 0.02f);
            Assert.IsTrue(input.Sprint);
            Assert.AreEqual(0f, input.LookDelta.magnitude, "浮动摇杆区域拖动不应触发转视角");

            Run(input, 25);
            Assert.IsFalse(input.Model.StickActive);
            AssertNear(input.Model.ActiveStickCenter.x, StickCenter.x, 0.5f);
            AssertNear(input.Model.ActiveStickCenter.y, StickCenter.y, 0.5f);
            Assert.AreEqual(0f, input.Move.magnitude);
        }

        [Test]
        public void T9_移动端UI按钮字号放大与防截断校验()
        {
            string[] windows =
            {
                "LoginUI", "IslandHudUI", "MinimapUI", "TouchControlsUI",
                "WardrobeUI", "PetUI", "ShopUI", "HomeUI",
                "PhotoUI", "ArcadeUI", "MailboxUI", "SettingsUI", "MenuUI"
            };

            foreach (string w in windows)
            {
                string path = "Assets/AssetRaw/UI/" + w + ".prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, "缺少界面 Prefab：" + path);
                GameObject instance = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    PartyMobileUiScale.ApplyUnconditional(instance.transform);
                    if (w == "IslandHudUI")
                        PartyMobileUiScale.ApplyHud(instance.transform);

                    Button[] buttons = instance.GetComponentsInChildren<Button>(true);
                    foreach (Button btn in buttons)
                    {
                        if (!btn.gameObject.activeSelf) continue;
                        Text[] texts = btn.GetComponentsInChildren<Text>(true);
                        foreach (Text t in texts)
                        {
                            if (!t.gameObject.activeSelf) continue;
                            if (string.IsNullOrEmpty(t.text)) continue;
                            bool multiLine = t.text.IndexOf('\n') >= 0;
                            int minExpected = multiLine ? 19 : 19;
                            if (!multiLine && t.transform.name == "m_text_Label")
                                minExpected = 20;
                            Assert.GreaterOrEqual(t.fontSize, minExpected,
                                w + "/" + btn.name + "/" + t.name + " 字号过小: " + t.fontSize);
                            Assert.IsTrue(t.resizeTextForBestFit,
                                w + "/" + btn.name + "/" + t.name + " 应开启 resizeTextForBestFit 防截断");
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }
        }

        [Test]
        public void T10_局域网联机UI节点与移动端字号校验()
        {
            GameObject loginPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetRaw/UI/LoginUI.prefab");
            Assert.IsNotNull(loginPrefab, "缺少 LoginUI.prefab");
            GameObject loginInst = UnityEngine.Object.Instantiate(loginPrefab);
            try
            {
                Transform card = loginInst.transform.Find("m_rect_Card");
                Assert.IsNotNull(card?.Find("m_btn_Lan"), "LoginUI 缺少 m_btn_Lan");
                Transform lanPanel = loginInst.transform.Find("m_go_LanPanel");
                Assert.IsNotNull(lanPanel, "LoginUI 缺少 m_go_LanPanel");
                Transform lanCard = lanPanel.Find("m_rect_LanCard");
                Assert.IsNotNull(lanCard?.Find("m_input_LanHost"), "LoginUI 缺少手动 IP 输入框 m_input_LanHost");
                Assert.IsNotNull(lanCard?.Find("m_btn_LanJoin"), "LoginUI 缺少加入按钮 m_btn_LanJoin");
                for (int i = 0; i < 4; i++)
                    Assert.IsNotNull(lanCard.Find("m_go_RoomList/m_btn_LanRoom" + i), "LoginUI 缺少房间槽位 m_btn_LanRoom" + i);

                lanPanel.gameObject.SetActive(true);
                for (int i = 0; i < 4; i++)
                    lanCard.Find("m_go_RoomList/m_btn_LanRoom" + i).gameObject.SetActive(true);
                PartyMobileUiScale.ApplyUnconditional(loginInst.transform);

                foreach (Button btn in loginInst.GetComponentsInChildren<Button>(true))
                {
                    if (!btn.gameObject.activeSelf) continue;
                    foreach (Text t in btn.GetComponentsInChildren<Text>(true))
                    {
                        if (!t.gameObject.activeSelf || string.IsNullOrEmpty(t.text)) continue;
                        if (t.transform.name == "m_text_Label")
                            Assert.GreaterOrEqual(t.fontSize, 20, "LoginUI/" + btn.name + " 字号过小：" + t.fontSize);
                        Assert.IsTrue(t.resizeTextForBestFit, "LoginUI/" + btn.name + " 应开启 BestFit");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(loginInst);
            }

            GameObject menuPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetRaw/UI/MenuUI.prefab");
            Assert.IsNotNull(menuPrefab, "缺少 MenuUI.prefab");
            Assert.IsNotNull(menuPrefab.transform.Find("m_rect_Card/m_text_LanInfo"), "MenuUI 缺少 m_text_LanInfo");

            GameObject overlayPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetRaw/UI/OverlayUI.prefab");
            Assert.IsNotNull(overlayPrefab, "缺少 OverlayUI.prefab");
            GameObject ovInst = UnityEngine.Object.Instantiate(overlayPrefab);
            try
            {
                Transform backT = ovInst.transform.Find("m_rect_Card/m_btn_BackLogin");
                Assert.IsNotNull(backT, "OverlayUI 缺少 m_btn_BackLogin");
                backT.gameObject.SetActive(true);
                PartyMobileUiScale.ApplyUnconditional(ovInst.transform);
                Text backLabel = backT.Find("m_text_Label")?.GetComponent<Text>();
                Assert.IsNotNull(backLabel);
                Assert.GreaterOrEqual(backLabel.fontSize, 20, "OverlayUI m_btn_BackLogin 字号过小");
                Assert.IsTrue(backLabel.resizeTextForBestFit);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ovInst);
            }
        }
    }
}
