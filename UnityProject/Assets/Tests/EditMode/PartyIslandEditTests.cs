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
            var ridePovBtn = hud.transform.Find("m_btn_RidePov");
            Assert.IsNotNull(ridePovBtn, "IslandHudUI.prefab 缺少 m_btn_RidePov 视角切换按钮");
            Assert.IsFalse(ridePovBtn.gameObject.activeSelf, "m_btn_RidePov 默认未乘坐时应隐藏");
            var raceBanner = hud.transform.Find("m_go_RaceBanner");
            Assert.IsNotNull(raceBanner, "IslandHudUI.prefab 缺少 m_go_RaceBanner 赛跑/驾驶遥测横幅");
            Assert.IsFalse(raceBanner.gameObject.activeSelf, "m_go_RaceBanner 默认未在赛道计时时应隐藏");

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
            for (int i = 1; i <= 7; i++)
                Assert.IsNotNull(minimap.transform.Find("m_go_BigPanel/m_rect_Card/m_btn_Warp" + i), "MinimapUI.prefab 缺少全岛传送按钮 m_btn_Warp" + i);
            Assert.IsNull(minimap.transform.Find("m_go_BigPanel/m_rect_Card/m_btn_Warp8"), "删除田径岛后 MinimapUI.prefab 不应再存在 m_btn_Warp8");
        }

        [Test]
        public void 全局UI规范_无加粗字体与冲刺技能命名正确()
        {
            string[] guids = UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/AssetRaw/UI" });
            Assert.Greater(guids.Length, 0, "Assets/AssetRaw/UI 下应存在 UI Prefab");
            foreach (string guid in guids)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("/BattleMainUI.prefab", StringComparison.OrdinalIgnoreCase)) continue; // TEngine 原生遗留示例，非派对小岛窗口
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
                if (prefab == null) continue;
                var texts = prefab.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    UnityEngine.UI.Text t = texts[i];
                    Assert.AreEqual(UnityEngine.FontStyle.Normal, t.fontStyle, $"{path}/{t.name} 不应使用加粗字体样式");
                    string txt = t.text ?? "";
                    Assert.IsFalse(txt.Contains("<b>") || txt.Contains("</b>"), $"{path}/{t.name} 文本不应包含加粗富文本标签：{txt}");
                    Assert.IsFalse(txt.Contains("翻滚"), $"{path}/{t.name} 技能命名应统一为冲刺而非翻滚：{txt}");
                    var shadows = t.GetComponents<UnityEngine.UI.Shadow>();
                    bool hasEnabledShadow = false;
                    for (int s = 0; s < shadows.Length; s++)
                    {
                        if (shadows[s] is UnityEngine.UI.Outline)
                            Assert.IsFalse(shadows[s].enabled, $"{path}/{t.name} 应统一使用 Shadow 而非 Outline");
                        else if (shadows[s].enabled)
                            hasEnabledShadow = true;
                    }
                    Assert.IsTrue(hasEnabledShadow, $"{path}/{t.name} 应启用统一的 Shadow 字体阴影组件");
                }
            }
        }

        [Test]
        public void 游乐设施第一视角_支持判断与自动进入切换关闭生命周期()
        {
            Assert.IsTrue(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster));
            Assert.IsTrue(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.FerrisWheel));
            Assert.IsTrue(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.Slide));
            Assert.IsTrue(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.WaterSlide));
            Assert.IsTrue(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.Swing));
            Assert.IsFalse(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.Seat));
            Assert.IsFalse(LobbySync.Demo.PartyIsland.PartyRidePov.SupportsFirstPerson(LobbySync.Demo.PartyIsland.Rides.RideKind.None));

            var pov = new LobbySync.Demo.PartyIsland.PartyRidePov();
            var pos = new UnityEngine.Vector3(1f, 2f, 3f);
            var rot = UnityEngine.Quaternion.identity;

            // 上过山车自动进入第一视角
            Assert.IsTrue(pov.SyncRideState(LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster, false, pos, rot, out bool ended1));
            Assert.IsFalse(ended1);
            Assert.AreEqual(LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster, pov.ActiveKind);

            // 一键切回第三视角并记住偏好
            Assert.IsFalse(pov.Toggle(LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster, pos, rot));
            Assert.IsFalse(pov.Active);
            Assert.IsFalse(pov.PreferredFirstPerson);

            // 切回第一视角
            Assert.IsTrue(pov.Toggle(LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster, pos, rot));
            Assert.IsTrue(pov.Active);
            Assert.IsTrue(pov.PreferredFirstPerson);

            // 被航拍/其他镜头接管或下车时自动退出第一视角
            Assert.IsFalse(pov.SyncRideState(LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster, true, pos, rot, out bool ended2));
            Assert.IsTrue(ended2);
            Assert.IsFalse(pov.SyncRideState(LobbySync.Demo.PartyIsland.Rides.RideKind.None, false, pos, rot, out _));
        }

        [Test]
        public void 游乐设施第一视角_转头范围限制与过山车舒适侧倾抑制()
        {
            var pov = new LobbySync.Demo.PartyIsland.PartyRidePov();

            // 摩天轮支持 360 度无限制环顾与俯仰限幅
            pov.ApplyLookInput(100f, -50f, 0.016f, LobbySync.Demo.PartyIsland.Rides.RideKind.FerrisWheel);
            Assert.AreEqual(UnityEngine.Mathf.Repeat(100f * 2.8f + 180f, 360f) - 180f, pov.LookYawOffset, 0.01f);
            Assert.LessOrEqual(pov.LookPitchOffset, 55f);
            Assert.GreaterOrEqual(pov.LookPitchOffset, -45f);

            // 过山车限幅在 ±65°，静止超 1.35 秒后温和回正
            pov.SetLookOffsetForShot(0f, 0f);
            pov.ApplyLookInput(60f, 30f, 0.016f, LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster);
            Assert.LessOrEqual(pov.LookYawOffset, 65f);
            Assert.GreaterOrEqual(pov.LookYawOffset, 60f);
            float peakYaw = pov.LookYawOffset;
            pov.ApplyLookInput(0f, 0f, 1.5f, LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster);
            pov.ApplyLookInput(0f, 0f, 0.5f, LobbySync.Demo.PartyIsland.Rides.RideKind.Coaster);
            Assert.Less(pov.LookYawOffset, peakYaw, "过山车停止转头后应自动温和回正");

            // 26° 侧倾经 0.65 舒适阻尼后约保留 16.9°
            UnityEngine.Quaternion banked = UnityEngine.Quaternion.Euler(15f, 45f, 26f);
            UnityEngine.Quaternion comfort = LobbySync.Demo.PartyIsland.PartyRidePov.ComputeComfortCoasterRotation(banked, 0.65f);
            UnityEngine.Quaternion upright = UnityEngine.Quaternion.LookRotation(banked * UnityEngine.Vector3.forward, UnityEngine.Vector3.up);
            float comfortRoll = UnityEngine.Mathf.Abs(UnityEngine.Vector3.SignedAngle(upright * UnityEngine.Vector3.up, comfort * UnityEngine.Vector3.up, banked * UnityEngine.Vector3.forward));
            Assert.AreEqual(26f * 0.65f, comfortRoll, 0.6f);
        }

        [Test]
        public void 双新岛屿_EVP5组件与赛车田径资源完整()
        {
            Assert.IsNotNull(typeof(EVP.VehicleController), "EVP.VehicleController 类型应可用于 8 号赛车岛");
            foreach (string car in new[]
            {
                "Assets/ThirdParty/GmsAssets/Vehicles/Exotic1_Real.prefab",
                "Assets/ThirdParty/GmsAssets/Vehicles/Sports1_Real.prefab",
                "Assets/ThirdParty/GmsAssets/Vehicles/Monster_Truck_Pink_Pre.prefab",
                "Assets/ThirdParty/GmsAssets/Vehicles/Sedan1_Real.prefab",
                "Assets/ThirdParty/GmsAssets/Vehicles/Muscle1_Real.prefab",
                "Assets/ThirdParty/GmsAssets/Vehicles/Sports2_Real.prefab"
            })
                Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(car), "缺少赛车 Prefab：" + car);

            Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>(
                "Assets/ThirdParty/GmsAssets/Avatar/Clips/CarDriveIdle_loop.anim"), "缺少驾驶坐姿动画 CarDriveIdle_loop.anim");
            Assert.IsNotNull(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(
                "Assets/AssetRaw/UI/minimap_base.png"), "缺少七岛小地图底图 minimap_base.png");
            Assert.AreEqual(-124f, LobbySync.Demo.PartyIsland.ParkMinimapMath.WorldMinX);
            Assert.AreEqual(84f, LobbySync.Demo.PartyIsland.ParkMinimapMath.WorldMaxX);
            Assert.AreEqual(-58f, LobbySync.Demo.PartyIsland.ParkMinimapMath.WorldMinZ);
            Assert.AreEqual(104f, LobbySync.Demo.PartyIsland.ParkMinimapMath.WorldMaxZ);

            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<LobbySync.Demo.PartyIsland.PartyCatalog>("Assets/AssetRaw/Configs/PartyCatalog.asset");
            Assert.IsNotNull(catalog, "PartyCatalog.asset 应存在");
            var tempRoot = new UnityEngine.GameObject("EditTestVehiclesTemp");
            try
            {
                for (int i = 0; i < LobbySync.Demo.PartyIsland.PartyVehicleController.FleetSpecs.Length; i++)
                {
                    var spec = LobbySync.Demo.PartyIsland.PartyVehicleController.FleetSpecs[i];
                    var prefab = catalog.GetModel(spec.ModelKey);
                    Assert.IsNotNull(prefab, "缺少舰队车型：" + spec.ModelKey);
                    var ctrl = LobbySync.Demo.PartyIsland.PartyVehicleController.Spawn(i, tempRoot.transform, prefab, catalog, null, new UnityEngine.Vector3(i * 6f, 0f, 0f), 0f);
                    Assert.IsNotNull(ctrl, "生成车失败：" + spec.ModelKey);
                    var b = LobbySync.Demo.PartyIsland.PartyVehicleController.MeasureBounds(ctrl.Transform);
                    UnityEngine.Assertions.Assert.IsTrue(true);
                    string wheelLog = "";
                    for (int w = 0; w < 4; w++)
                    {
                        var wt = ctrl.Transform.Find("WheelPivot_" + (w == 0 ? "FrontLeft" : w == 1 ? "FrontRight" : w == 2 ? "RearLeft" : "RearRight"));
                        Assert.IsNotNull(wt, spec.ModelKey + " 缺少 WheelPivot " + w);
                        var wb = LobbySync.Demo.PartyIsland.PartyVehicleController.MeasureBounds(wt);
                        Assert.Greater(wb.size.y, 0.35f, spec.ModelKey + " 车轮高度异常过小：" + wb.size);
                        wheelLog += $" w{w}=({wb.center.x:F2},{wb.center.y:F2},{wb.center.z:F2} sz={wb.size.x:F2}x{wb.size.y:F2}x{wb.size.z:F2})";
                    }
                    UnityEngine.Debug.Log($"[CarAudit] {spec.ModelKey} totalCenter={b.center} size={b.size} minY={b.min.y:F3}{wheelLog}");
                    Assert.LessOrEqual(b.size.y, 2.75f, spec.ModelKey + " 车身过高会穿出车棚：" + b.size.y);
                    Assert.GreaterOrEqual(b.min.y, -0.02f, spec.ModelKey + " 底盘/车轮沉入地面以下：" + b.min.y);
                    Assert.LessOrEqual(b.min.y, 0.08f, spec.ModelKey + " 车辆悬空：" + b.min.y);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }
        }

        [Test]
        public void 新岛传送_驾驶触屏与外海帆船防穿模回归()
        {
            var src = new LobbySync.Demo.PartyIsland.PartyInputSource();
            src.QueueWarp(7);
            var w7 = src.Read(false);
            Assert.IsTrue((w7.Buttons & LobbySync.Demo.PartyIsland.PartyInput.Warp) != 0, "7号极速赛车岛应触发 Warp");
            Assert.AreEqual(7, w7.Emote, "7号岛 Emote 携带编号应为 7");

            src.QueueWarp(0);
            src.QueueWarp(8);
            var stale = src.Read(false);
            Assert.AreEqual(7, stale.Emote, "越界岛号不应覆盖有效队列");

            var touches = new LobbySync.Demo.PartyIsland.ScriptedTouchSource { ScreenSize = new UnityEngine.Vector2(1600f, 900f), Dpi = 160f };
            var touchInput = new LobbySync.Demo.PartyIsland.TouchInput(touches) { SuppressEmoteTray = true };
            var emoteRect = new UnityEngine.Rect(1300f, 160f, 104f, 104f);
            touchInput.Model.SetButtonRect(LobbySync.Demo.PartyIsland.TouchButtonId.Emote, emoteRect);
            touches.Begin(1, emoteRect.center, 0f).Hold(0.05f);
            for (int f = 0; f < 6; f++)
            {
                touchInput.Tick(1f / 60f, false);
                Assert.IsFalse(touchInput.EmoteTrayOpen, "驾驶抑制期间点击漂移/表情键不能弹出表情盘");
            }

            touchInput.SuppressEmoteTray = false;
            touches.Clear();
            touches.Begin(2, emoteRect.center, 0f).Hold(0.05f);
            for (int f = 0; f < 6; f++) touchInput.Tick(1f / 60f, false);
            Assert.IsTrue(touchInput.EmoteTrayOpen, "非驾驶状态下点击表情键应正常打开表情盘");

            var islandRects = new[]
            {
                new UnityEngine.Rect(-16f, -16f, 32f, 32f),
                new UnityEngine.Rect(30f, -24f, 44f, 48f),
                new UnityEngine.Rect(-68f, -22f, 46f, 44f),
                new UnityEngine.Rect(-24f, 26f, 48f, 38f),
                new UnityEngine.Rect(-24f, -54f, 48f, 36f),
                new UnityEngine.Rect(27f, -52f, 32f, 28f),
                new UnityEngine.Rect(-118f, 26f, 96f, 72f)
            };
            for (int deg = 0; deg < 360; deg++)
            {
                float rad = deg * UnityEngine.Mathf.Deg2Rad;
                float bx = LobbySync.Demo.PartyIsland.PartyWorldView.CruisingBoatCenterXZ.x + UnityEngine.Mathf.Cos(rad) * LobbySync.Demo.PartyIsland.PartyWorldView.CruisingBoatRadiusX;
                float bz = LobbySync.Demo.PartyIsland.PartyWorldView.CruisingBoatCenterXZ.y + UnityEngine.Mathf.Sin(rad) * LobbySync.Demo.PartyIsland.PartyWorldView.CruisingBoatRadiusZ;
                for (int r = 0; r < islandRects.Length; r++)
                {
                    UnityEngine.Rect ir = islandRects[r];
                    float ox = UnityEngine.Mathf.Max(ir.xMin - bx, bx - ir.xMax, 0f);
                    float oz = UnityEngine.Mathf.Max(ir.yMin - bz, bz - ir.yMax, 0f);
                    Assert.GreaterOrEqual(ox * ox + oz * oz, 8f * 8f, $"航船角度 {deg}° 位置 ({bx:F1},{bz:F1}) 过于贴近/侵入岛 #{r + 1}");
                }
            }
        }
    }
}
