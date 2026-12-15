using System;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using LobbySync.Physics;
using LobbySync.Unity;
using UnityEngine;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 自动演示脚本：带上 "--shots 目录" 启动打包程序时，它会自己登录、自己操作角色去和每种道具互动、
    /// 打开每个界面页面、摆镜头看每个区域，并在每个环节截一张图，最后自动退出。
    /// 用来在没人操作的情况下检查画面。原版用协程，这里改成 UniTask，行为不变。
    ///   --shots 目录            完整流程（页面、区域、道具近景、互动、小游戏、结算）
    ///   --shots-layout 目录     只截界面布局相关的几张，文件名带窗口尺寸；配合 -screen-width/-screen-height 检查比例
    ///   --shots-weather 目录    天气一组：5 种天气 × 平视/仰视、过渡 3 张、闪电 1 张（约 80 秒）
    ///   --shots-weather-sync 目录  双开对照：主机和加入者在同样的世界帧号上截图并记录天气（约 6 分半）
    /// </summary>
    public class PartyShotDirector : MonoBehaviour
    {
        string folder, prefix = "";
        bool layoutOnly, enabledRun;
        int specialMode;    // 0=正常/布局流程，1=仰视三张，2=抢金币局末和局后
        PartyGame game;
        PartyClient client;
        PartySim sim;
        PartyBot brain;
        float deadline;

        // 演示脚本对自己角色的操控
        bool useBrain;
        Vector2? walkTarget;
        bool sprint;
        byte tapButtons, holdButtons, emote;
        float tapUntil;
        readonly List<PartyEvent> recent = new List<PartyEvent>();

        // --perf：周期性输出平均帧率
        bool logPerformance;
        float perfTimer, perfWorst;
        int perfFrames;

        public static PartyShotDirector Create(PartyGame game)
        {
            var director = game.gameObject.AddComponent<PartyShotDirector>();
            director.game = game;
            return director;
        }

        public void Enable(string outputFolder)
        {
            folder = outputFolder;
            enabledRun = true;
            Run().Forget();
        }

        public void EnableLayout(string outputFolder)
        {
            folder = outputFolder;
            layoutOnly = true;
            enabledRun = true;
            Run().Forget();
        }

        /// <summary>--shots-uplook 目录：登录后把镜头俯角压到 -25°，在广场/高台旁/海边各截一张仰视图。</summary>
        public void EnableUpLook(string outputFolder) { folder = outputFolder; specialMode = 1; enabledRun = true; Run().Forget(); }

        /// <summary>--shots-gameend 目录：打一局抢金币，在结算开始瞬间和回到主城后各截一张（验证不弹结算面板）。</summary>
        public void EnableGameEnd(string outputFolder) { folder = outputFolder; specialMode = 2; enabledRun = true; Run().Forget(); }

        /// <summary>--shots-weather 目录：5 种天气 × 平视/仰视、多云→小雨过渡 3 张、闪电瞬间 1 张。</summary>
        public void EnableWeather(string outputFolder) { folder = outputFolder; specialMode = 3; enabledRun = true; Run().Forget(); }

        /// <summary>--shots-weather-sync 目录：双开对照用，在固定的世界帧号上截图并记录天气（要跑 6 分钟多）。</summary>
        public void EnableWeatherSync(string outputFolder) { folder = outputFolder; specialMode = 4; enabledRun = true; Run().Forget(); }

        /// <summary>--shots-park 目录：游乐园大门、三大室内建筑遮挡淡出、全部游乐设施与大小地图。</summary>
        public void EnablePark(string outputFolder) { folder = outputFolder; specialMode = 5; enabledRun = true; Run().Forget(); }

        /// <summary>--shots-touch 目录：触屏布局、摇杆/按钮响应、表情盘、收起聊天、大地图与刘海安全区截图。</summary>
        public void EnableTouch(string outputFolder) { folder = outputFolder; specialMode = 6; enabledRun = true; Run().Forget(); }

        /// <summary>--shots-upgrade 目录：群岛扩建（东西北四岛）、航拍俯瞰+纯享模式、写实水体瀑布与游泳专项截图。</summary>
        public void EnableUpgrade(string outputFolder) { folder = outputFolder; specialMode = 7; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-polish 目录：写实海水、黄昏夜晚星月灯塔、暴风雨涟漪与雷电、环境弹窗、互动物件按钮与局内 Avatar 换装。</summary>
        public void EnablePolish(string outputFolder) { folder = outputFolder; specialMode = 8; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-kids 目录：梦幻衣橱 2.0（翅膀/爱心眼镜/新发型/最爱收藏夹）与跟屁虫萌宠系统全流程验收截图。</summary>
        public void EnableKids(string outputFolder) { folder = outputFolder; specialMode = 9; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-feedback 目录：6 项女儿体验改进验收截图（地坪接缝/行走动画/南岛商场买卖/小地图/无拉镜头/交互/宠物泳圈）。</summary>
        public void EnableFeedback(string outputFolder) { folder = outputFolder; specialMode = 10; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-home 目录：6 号岛「梦幻家园」外观、室内淡出、DIY网格虚影、换风格摆家具、互动、夜景与六岛全览图。</summary>
        public void EnableHome(string outputFolder) { folder = outputFolder; specialMode = 11; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-detail 目录：长椅真坐姿、萌宠打地鼠街机、童话邮筒心愿单、泡泡机+烟花特效、夜灯开关与6号岛家具防穿模。</summary>
        public void EnableDetail(string outputFolder) { folder = outputFolder; specialMode = 12; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-quality2 目录：奶油糖果风全景、彩虹钢琴步道、拍立得自拍模式、六岛全览快速传送、夜景流萤串灯、日落生态海面与雨天湿滑反光。</summary>
        public void EnableQuality2(string outputFolder) { folder = outputFolder; specialMode = 13; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-audit 目录：滑梯/水滑梯坐姿与穿模修复、床卧姿、六岛碰撞体与摆件审计、皇冠争夺战与彩虹抢地盘专项截图。</summary>
        public void EnableAudit(string outputFolder) { folder = outputFolder; specialMode = 14; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-fix4 目录：4 项试玩反馈专检（树木稀疏比例、家园/小屋雨天无室内雨、彩虹钢琴音阶播放）。</summary>
        public void EnableFix4(string outputFolder) { folder = outputFolder; specialMode = 15; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-lan 目录：局域网联机登录卡片、同 Wi-Fi 弹窗列表与暂停菜单本机 IP 截图。</summary>
        public void EnableLan(string outputFolder) { folder = outputFolder; specialMode = 16; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-feat3 目录：角色二段跳、房主环境同步面板、海滨摩天轮日/夜全景与乘坐特写和大地图验证。</summary>
        public void EnableFeat3(string outputFolder) { folder = outputFolder; specialMode = 17; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-pov 目录：过山车、摩天轮（日/夜）、水滑梯与秋千第一视角及一键切换第三视角验证。</summary>
        public void EnablePov(string outputFolder) { folder = outputFolder; specialMode = 18; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-race 目录：7 号极速赛车岛 EVP5 驾驶、碰撞、第一/第三视角及七岛大地图专项验收。</summary>
        public void EnableRace(string outputFolder) { folder = outputFolder; specialMode = 19; enabledRun = true; Run().Forget(); }
        /// <summary>--shots-revamp 目录：10 项全量改版验收（登录/桌面精简HUD/二段跳冲刺/七岛大地图/西南开阔海/无穿模驾驶/车撞火花/衣橱/商店/设置）。</summary>
        public void EnableRevamp(string outputFolder) { folder = outputFolder; specialMode = 20; enabledRun = true; Run().Forget(); }

        public void EnablePerf() => logPerformance = true;

        FixBody Me => sim.Physics.GetBody(client.PlayerId);
        Vector2 MyPosition => new Vector2(Me.Position.X.ToFloat(), Me.Position.Z.ToFloat());

        PartyInput Drive()
        {
            if (useBrain) return brain.Think(sim, client.PlayerId);
            var input = new PartyInput { Buttons = holdButtons, Emote = emote };
            if (Time.realtimeSinceStartup < tapUntil)
                input.Buttons |= tapButtons;
            if (walkTarget.HasValue && Me != null)
            {
                Vector2 delta = walkTarget.Value - MyPosition;
                if (delta.magnitude > 0.25f)
                {
                    delta.Normalize();
                    input.X = (sbyte)Mathf.RoundToInt(delta.x * 127f);
                    input.Z = (sbyte)Mathf.RoundToInt(delta.y * 127f);
                    if (sprint) input.Buttons |= PartyInput.Sprint;
                }
            }
            return input;
        }

        void Tap(byte buttons)
        {
            tapButtons = buttons;
            tapUntil = Time.realtimeSinceStartup + 0.09f;
        }

        static UniTask WaitRealtime(float seconds) => UniTask.Delay(TimeSpan.FromSeconds(seconds), ignoreTimeScale: true);

        async UniTask WalkTo(float x, float z, float seconds = 9f, float near = 0.5f, bool run = true)
        {
            walkTarget = new Vector2(x, z);
            sprint = run;
            float until = Time.realtimeSinceStartup + seconds;
            Vector2 last = MyPosition;
            float stuck = 0f;
            while (Time.realtimeSinceStartup < until && (MyPosition - walkTarget.Value).magnitude > near)
            {
                await UniTask.Yield();
                stuck = (MyPosition - last).magnitude < 0.01f ? stuck + Time.unscaledDeltaTime : 0f;
                last = MyPosition;
                if (stuck > 0.7f)
                {
                    Tap(PartyInput.Jump);      // 被矮东西挡住就跳一下
                    stuck = 0f;
                }
            }
            walkTarget = null;
        }

        async UniTask WaitEvent(PartyEventKind kind, bool mine, float seconds)
        {
            recent.Clear();
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                for (int i = 0; i < recent.Count; i++)
                    if (recent[i].Kind == kind && (!mine || recent[i].A == client.PlayerId)) return;
                await UniTask.Yield();
            }
            Debug.Log("[截图] 没等到事件 " + kind);
        }

        async UniTask ActShot(string name, float settle = 0f)
        {
            // 互动截图：等结算面板和冠军镜头过去再截
            while (sim.Phase == PartyGamePhase.Results && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            game.View.Rig.StopCinematic();
            await Shot(name, settle);
        }

        async UniTask Shot(string name, float settle = 0f)
        {
            if (settle > 0f) await WaitRealtime(settle);
            await UniTask.WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + name + ".png"));
            Debug.Log("[截图] " + prefix + name);
            await WaitRealtime(0.45f);
        }

        async UniTask ShotImmediate(string name)
        {
            await UniTask.WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + name + ".png"));
            Debug.Log("[截图] " + prefix + name);
        }

        async UniTask Look(string name, Vector3 from, Vector3 at, float settle = 1.6f)
        {
            game.View.OverviewPosition = from;
            game.View.OverviewTarget = at;
            game.View.Camera.transform.position = from;
            game.View.Camera.transform.LookAt(at);
            await Shot(name, settle);
            game.View.OverviewPosition = null;
        }

        FixBody Nearest(Func<FixBody, bool> filter)
        {
            FixBody best = null;
            float bestDistance = float.MaxValue;
            foreach (FixBody body in sim.Physics.Bodies)
            {
                if (body.Id == client.PlayerId || body.HeldBy != 0 || !filter(body)) continue;
                float d = (new Vector2(body.Position.X.ToFloat(), body.Position.Z.ToFloat()) - MyPosition).magnitude;
                if (d >= bestDistance || body.Position.Y.ToFloat() > 0.6f || body.Position.Y.ToFloat() < -0.5f) continue;
                bestDistance = d;
                best = body;
            }
            return best;
        }

        async UniTaskVoid Run()
        {
            await UniTask.Yield();      // 等首帧画出来
            PartySettings.Prefix = "PartyIslandTE.Shots.";
            PartySettings.ResetToDefaults();
            Directory.CreateDirectory(folder);
            if (layoutOnly) prefix = Screen.width + "x" + Screen.height + "_";
            deadline = Time.realtimeSinceStartup + (layoutOnly ? 150f : (specialMode == 4 ? 460f : (specialMode == 14 ? 420f : (specialMode == 10 ? 360f : 330f))));

            if (!layoutOnly && specialMode != 16 && specialMode != 20)
            {
                await WaitRealtime(0.35f);
                await Shot("00_splash");
            }
            await WaitRealtime(layoutOnly ? 4f : (specialMode == 20 ? 2.8f : 3.5f));
            game.Hud.TypedName = "小明";
            if (specialMode == 16) { await LanShots(); return; }
            if (specialMode == 20) await Shot("01_login_clean");
            else await Shot("01_login");

            brain = new PartyBot(97);
            game.InputOverride = Drive;
            if (specialMode == 4 && game.Session.JoinedExisting) game.Login("小红", 0, 1);      // 双开对照：加入者换个名字和颜色
            else game.Login("小明", 5, 2);
            client = game.LocalClient;
            sim = client.Sim;
            client.Sync.OnFrameApplied += _ => { foreach (PartyEvent e in sim.Events) recent.Add(e); if (recent.Count > 400) recent.RemoveRange(0, 200); };
            while (client.Sync.State != SyncClientState.Running && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            if (specialMode != 0) { await SpecialShots(); return; }
            if (!layoutOnly) await Shot("01b_intro_camera", 0.9f);
            await WaitRealtime(3f);

            // ---- 聊天和表情 ----
            emote = 4;
            await WaitRealtime(0.4f);
            client.SendChat("大家好，一起来抢金币吧！");
            if (game.Session.BotCount > 0) game.Session.GetBotClient(0).SendChat("来了来了～");
            await Shot("04_chat_emote", 0.9f);
            emote = 0;

            // ---- 界面页面 ----
            game.Hud.ShowSettings(true);
            await Shot("40_settings", 0.6f);
            game.Hud.ShowSettings(false);
            game.Hud.ShowPause(true);
            await Shot("41_pause", 0.6f);
            game.Hud.ShowPause(false);
            if (!layoutOnly)
            {
                game.Hud.Toast("糯米 来到了小岛");
                await Shot("42_toast", 0.5f);
                game.Hud.ShowOverlay("连接中断了，正在重新连接…");
                await Shot("43_reconnect_overlay", 0.5f);
                game.Hud.ShowOverlay("小岛已经满员了，过一会儿再来吧");
                await Shot("43b_full_overlay", 0.4f);
                game.Hud.ShowOverlay("");

                await Regions();
                await Props();
            }

            // ---- 小游戏：交给机器人脑子去参加 ----
            useBrain = true;
            game.View.Rig.Distance = 14.5f;
            while (sim.Phase != PartyGamePhase.Countdown && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            while (sim.Phase == PartyGamePhase.Countdown && sim.PhaseTimer > sim.Rules.TickRate * 2 + 10 && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            await Shot("44_countdown");
            while (sim.Phase != PartyGamePhase.Playing && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            if (!layoutOnly) await Shot("44b_go", 0.25f);
            if (!layoutOnly)
            {
                await WaitEvent(PartyEventKind.Coin, true, 25f);
                await Shot("46_coin_popup", 0.08f);
            }
            await Shot("05_coin_game", 2f);
            if (!layoutOnly)
            {
                await Look("05b_coin_game_arena", new Vector3(9f, 13f, -20f), new Vector3(9f, 0f, -7f));
                while (sim.Phase == PartyGamePhase.Playing && sim.PhaseTimer > sim.Rules.TickRate * 7 && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
                await Shot("45_last_seconds");
            }
            while (sim.Phase != PartyGamePhase.Results && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            await Shot("06_results", 1.6f);

            Debug.Log("[截图] 完成：第 " + client.Sync.World.Frame + " 帧，打完 " + sim.RoundsCompleted + " 局，卡顿 " + client.Sync.Stats.StallCount + " 次，服务端不一致 " +
                      (game.Session.Server != null ? game.Session.Server.Sync.DesyncCount : -1) + " 次");
            Application.Quit();
        }

        /// <summary>特殊截图流程：1=仰视三张（天空、云、太阳要能看到），2=抢金币局末和局后（不弹结算面板的证据）。</summary>
        async UniTask SpecialShots()
        {
            if (specialMode == 1)
            {
                game.View.Rig.Pitch = PartyCameraRig.MinPitch;
                game.View.Rig.Distance = 11f;
                await WalkTo(0f, 2f, 8f);
                // 朝开阔天空方向（天空贴图本身没有画太阳，全景 u=(yaw+rot)/360+0.5 取云少的方位）
                float skyRot = RenderSettings.skybox != null ? RenderSettings.skybox.GetFloat("_Rotation") : 0f;
                game.View.Rig.Yaw = Mathf.Repeat(83f - skyRot, 360f);
                await Shot("uplook_plaza", 1.8f);
                await WalkTo(-7f, -5f, 10f);
                game.View.Rig.Yaw = -125f;      // 朝高台和太阳方向看
                await Shot("uplook_tower", 1.8f);
                await WalkTo(23f, 0f, 12f);
                game.View.Rig.Yaw = 95f;        // 朝海边看
                await Shot("uplook_seaside", 1.8f);
            }
            else if (specialMode == 2)
            {
                useBrain = true;
                while (sim.Phase != PartyGamePhase.Results && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
                await Shot("gameend_moment", 0.8f);
                while (sim.Phase == PartyGamePhase.Results && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
                await Shot("gameend_after", 2.5f);
            }
            else if (specialMode == 3) await WeatherShots();
            else if (specialMode == 4) await WeatherSyncShots();
            else if (specialMode == 5) await ParkShots();
            else if (specialMode == 6) await TouchShots();
            else if (specialMode == 7) await UpgradeShots();
            else if (specialMode == 8) await PolishShots();
            else if (specialMode == 9) await KidsShots();
            else if (specialMode == 10) await FeedbackShots();
            else if (specialMode == 11) await HomeShots();
            else if (specialMode == 12) await DetailShots();
            else if (specialMode == 13) await Quality2Shots();
            else if (specialMode == 14) await AuditShots();
            else if (specialMode == 15) await Fix4Shots();
            else if (specialMode == 17) await Feat3Shots();
            else if (specialMode == 18) await PovShots();
            else if (specialMode == 19) await RaceShots();
            else if (specialMode == 20) await RevampShots();
            Debug.Log("[截图] 完成：第 " + client.Sync.World.Frame + " 帧，打完 " + sim.RoundsCompleted + " 局");
            Application.Quit();
        }

        // ------------------------------------------------------------ 天气截图

        static readonly string[] WeatherNames = { "sunny", "cloudy", "lightrain", "thunderstorm", "rainbow" };

        /// <summary>
        /// 天气截图：在渲染之前（PreLateUpdate，这一帧的天气已经算完）下截图指令，并把这一帧画的是什么记到日志里——
        /// 世界帧号、算天气用的帧号、WeatherAt 的结果、闪光、粒子数。
        /// </summary>
        async UniTask WeatherShot(string name)
        {
            await UniTask.Yield(PlayerLoopTiming.PreLateUpdate);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + name + ".png"));
            LogWeather(name);
            await WaitRealtime(0.45f);
        }

        void LogWeather(string name)
        {
            WeatherView w = game.View.Weather;
            PartyWeatherSegment[] schedule = sim.Config.WeatherSchedule;
            int lockKind = PartyWeatherSource.LockFor(sim);
            WeatherSample direct = PartyWeather.WeatherAt(w.Frame, schedule, lockKind);      // 现算一遍，和画面层用的应当相同
            Debug.Log("[天气截图] " + prefix + name + "：世界第 " + client.Sync.World.Frame + " 帧，天气帧 " + w.Frame + "，锁定 " + lockKind +
                      "，WeatherAt = " + direct.Current + "→" + direct.Next + " " + direct.BlendPermil + "‰" +
                      (direct.Current == w.Sample.Current && direct.Next == w.Sample.Next && direct.BlendPermil == w.Sample.BlendPermil ? "" : "（和画面层不一致！）") +
                      "，闪光 " + w.Flash.ToString("0.00") + "，雨量 " + w.Look.RainAmount.ToString("0.00") + "，雨丝 " + w.RainParticleCount + " 条，水花 " + w.SplashParticleCount +
                      " 个，云量 " + w.Look.CloudAmount.ToString("0.00") + "，太阳光 " + w.Look.SunIntensity.ToString("0.00") + "，画质 " + PartySettings.Quality +
                      "，已响雷 " + game.View.Audio.ThunderCount + " 次");
        }

        async UniTask WaitNoFlash()
        {
            float until = Time.realtimeSinceStartup + 4f;
            while (game.View.Weather.Flash > 0.02f && Time.realtimeSinceStartup < until) await UniTask.Yield();
        }

        /// <summary>
        /// --shots-weather 目录：5 种天气各截平视、仰视两张（本机临时锁定天气），晴天再加一张正对太阳的；
        /// 然后把天气帧拨到“多云→小雨”的过渡段截 3 张；最后锁定雷阵雨，等到闪电最亮的那一帧截 1 张，并记下雷声比闪光晚多久。
        /// </summary>
        async UniTask WeatherShots()
        {
            PartyCameraRig rig = game.View.Rig;
            await WalkTo(0f, 2f, 8f);
            rig.StopCinematic();
            const float sunYaw = -142f;       // 朝太阳（主光来的方向：主光水平角 38°，反方向 218° 即 -142°）
            const float rainbowYaw = 38f;     // 背对太阳，彩虹在这边

            for (int kind = 0; kind < WeatherNames.Length; kind++)
            {
                PartyWeatherSource.PreviewFrameOffset = 0;
                PartyWeatherSource.ShotLockOverride = kind;
                rig.Yaw = kind == (int)WeatherKind.Rainbow ? rainbowYaw : sunYaw;
                rig.Pitch = 5f;
                rig.Distance = 11f;
                await WaitRealtime(3.2f);      // 等镜头转过去、雨落满
                await WaitNoFlash();
                rig.StopCinematic();
                await WeatherShot("w" + kind + "_" + WeatherNames[kind] + "_level");
                rig.Pitch = PartyCameraRig.MinPitch;
                rig.Distance = 7f;
                await WaitRealtime(2.2f);
                await WaitNoFlash();
                rig.StopCinematic();
                await WeatherShot("w" + kind + "_" + WeatherNames[kind] + "_uplook");

                if (kind == (int)WeatherKind.Sunny)
                {
                    // 跟随镜头在平地上最多只能仰 20° 左右（镜头不钻地），太阳在 46° 高，所以另用固定镜头正对太阳方向截一张
                    Vector3 from = new Vector3(2f, 1.2f, 4f);
                    Vector3 toward = Quaternion.Euler(-36f, sunYaw + 6f, 0f) * Vector3.forward;      // 太阳落在画面中间偏左上，不被顶上的界面挡住
                    game.View.OverviewPosition = from;
                    game.View.OverviewTarget = from + toward * 20f;
                    await WaitRealtime(2f);
                    await WeatherShot("w0_sunny_sun");
                    game.View.OverviewPosition = null;
                }
            }

            // ---- 多云 → 小雨 的过渡：不锁定，把天气帧拨到过渡段（第 7800~8100 帧）里的 25% / 50% / 75% ----
            PartyWeatherSource.ShotLockOverride = -1;
            rig.Yaw = sunYaw;
            rig.Pitch = 5f;
            rig.Distance = 11f;
            int[] transitionFrames = { 7875, 7950, 8025 };
            for (int i = 0; i < transitionFrames.Length; i++)
            {
                PartyWeatherSource.PreviewFrameOffset = transitionFrames[i] - 60 - client.Sync.World.Frame;      // 留 2 秒让雨量跟上
                float until = Time.realtimeSinceStartup + 6f;
                while (game.View.Weather.Frame < transitionFrames[i] && Time.realtimeSinceStartup < until) await UniTask.Yield();
                await WeatherShot("t" + (i + 1) + "_cloudy_to_rain_" + (25 * (i + 1)));
            }
            PartyWeatherSource.PreviewFrameOffset = 0;

            // ---- 闪电：锁定雷阵雨，等闪光够亮的那一帧 ----
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Thunderstorm;
            await WaitRealtime(2.5f);
            await WaitNoFlash();
            await WeatherShot("l0_before_lightning");
            float give = Time.realtimeSinceStartup + 60f;
            float threshold = 0.6f;
            bool caught = false;
            while (Time.realtimeSinceStartup < give)
            {
                await UniTask.Yield(PlayerLoopTiming.PreLateUpdate);
                if (Time.realtimeSinceStartup > give - 25f) threshold = 0.3f;      // 一直没等到强的，弱一点的也收
                if (game.View.Weather.Flash < threshold) continue;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + "l1_lightning_flash.png"));
                LogWeather("l1_lightning_flash");
                caught = true;
                break;
            }
            if (!caught) Debug.Log("[天气截图] 60 秒内没等到闪电");
            else
            {
                // 雷声在闪光之后才响：记下实际晚了多久
                float flashAt = Time.realtimeSinceStartup;
                int before = game.View.Audio.ThunderCount;
                int strikeFrame = PartyWeather.LastThunderFrame(game.View.Weather.Frame);
                ThunderStrike strike = PartyWeather.ThunderAt(strikeFrame);
                while (game.View.Audio.ThunderCount == before && Time.realtimeSinceStartup < flashAt + 4f) await UniTask.Yield();
                Debug.Log("[天气截图] 闪电在天气帧 " + strikeFrame + "（强度 " + strike.IntensityPermil + "‰，远近 " + strike.DistancePermil + "‰，规则给的雷声延迟 " +
                          PartyWeather.ThunderDelayFrames(strike.DistancePermil) + " 帧）；雷声" +
                          (game.View.Audio.ThunderCount > before ? "在闪光后 " + (Time.realtimeSinceStartup - flashAt).ToString("0.00") + " 秒响起" : "4 秒内没响（音量为 0 时不播）"));
            }
            PartyWeatherSource.ShotLockOverride = -2;
        }

        /// <summary>
        /// --shots-weather-sync 目录：两个实例（主机和加入者）各带这个参数启动，都不锁定天气、不拨帧，
        /// 用同一个固定镜头，在同样的世界帧号上各截一张，并把帧号和 WeatherAt 的结果记到日志里，用来对照两边天气一致。
        /// 帧号选在：晴、多云、多云→小雨过渡一半、小雨、雷阵雨里时刻表上打雷的那一帧、彩虹。要跑到第 10800 帧（6 分钟）。
        /// </summary>
        async UniTask WeatherSyncShots()
        {
            PartyWeatherSegment[] schedule = sim.Config.WeatherSchedule;
            int strike = -1;
            for (int f = 9900; f < 10350 && strike < 0; f++)
                if (PartyWeather.ThunderAt(f, schedule, -1).Strike) strike = f;
            var frames = new List<int> { 1500, 6000, 7950, 9000 };
            var names = new List<string> { "s1_sunny", "s2_cloudy", "s3_cloudy_to_rain_50", "s4_lightrain" };
            if (strike >= 0) { frames.Add(strike); names.Add("s5_thunder_flash"); }
            frames.Add(10200); names.Add("s6_thunderstorm");
            frames.Add(10800); names.Add("s7_rainbow");
            // 时刻表上打雷的帧可能排在 10200 之后，按帧号排个序
            for (int i = 1; i < frames.Count; i++)
                for (int j = i; j > 0 && frames[j] < frames[j - 1]; j--)
                {
                    (frames[j], frames[j - 1]) = (frames[j - 1], frames[j]);
                    (names[j], names[j - 1]) = (names[j - 1], names[j]);
                }
            Debug.Log("[天气同步] " + (game.Session.JoinedExisting ? "加入者" : "主机") + "，玩家号 " + client.PlayerId + "，登录时世界第 " + client.Sync.World.Frame +
                      " 帧；计划在这些帧截图：" + string.Join(", ", frames) + "；配置哈希 " + sim.Config.ComputeHash().ToString("x16"));

            // 固定镜头：背对太阳看岛和天（彩虹在这个方向），两边画面可以直接对比
            game.View.OverviewPosition = new Vector3(-6f, 3.2f, -24f);
            game.View.OverviewTarget = new Vector3(6f, 4.5f, 6f);
            for (int i = 0; i < frames.Count; i++)
            {
                if (client.Sync.World.Frame > frames[i]) { Debug.Log("[天气同步] 第 " + frames[i] + " 帧已经过了，跳过 " + names[i]); continue; }
                while (Time.realtimeSinceStartup < deadline)
                {
                    await UniTask.Yield(PlayerLoopTiming.PreLateUpdate);
                    if (game.View.Weather.Frame >= frames[i]) break;
                }
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, prefix + names[i] + ".png"));
                LogWeather(names[i]);
                await WaitRealtime(0.3f);
            }
            game.View.OverviewPosition = null;
        }

        async UniTask ParkShots()
        {
            game.View.Rig.Pitch = 28f;
            game.View.Rig.Yaw = 18f;
            await Look("01_park_overview", new Vector3(46f, 34f, -35f), new Vector3(54f, 1.5f, 0f), 0.7f);
            await Look("02_park_gate_bridge", new Vector3(23f, 5.5f, 1.5f), new Vector3(36f, 2.5f, 8f), 0.7f);
            await Look("03_park_shop_exterior", new Vector3(38.5f, 4.5f, 5.5f), new Vector3(38.5f, 1.5f, 15.5f), 0.8f);

            // 过桥去游乐园（若出生在主城就跑过桥），依次走近三座建筑室内验证遮挡淡出
            if (MyPosition.x < 34f)
            {
                await WalkTo(16f, 8f, 14f, 0.8f);
                await WalkTo(35.5f, 8f, 14f, 0.8f);
            }
            await WalkTo(38.5f, 10.8f, 10f, 0.6f);
            await WalkTo(38.5f, 14.5f, 8f, 0.6f, false);
            await Shot("04_park_shop_interior", 1.1f);
            await WalkTo(38.5f, 10.8f, 6f, 0.6f);

            await WalkTo(40f, -11.5f, 14f, 0.7f);
            await WalkTo(40f, -15.5f, 8f, 0.6f, false);
            await Shot("05_park_house_interior", 1.1f);
            await WalkTo(40f, -11.5f, 6f, 0.6f);

            await WalkTo(50f, -11.5f, 10f, 0.7f);
            await WalkTo(50f, -15.5f, 8f, 0.6f, false);
            await Shot("06_park_cafe_interior", 1.1f);
            await WalkTo(50f, -11.5f, 6f, 0.6f);

            // 蹦床互动 + 各设施中景
            await WalkTo(43f, -8f, 8f, 0.5f);
            await WaitEvent(PartyEventKind.Bounce, true, 2.5f);
            await Shot("07_park_trampoline", 0.25f);

            await Look("08_park_slide_swing", new Vector3(45f, 7f, -14f), new Vector3(45f, 2f, -6f), 1.2f);
            await Look("09_park_coaster", new Vector3(52f, 11f, -3f), new Vector3(52f, 3.5f, 11f), 1.3f);
            await Look("10_park_rockery_waterpark", new Vector3(61f, 14f, -24f), new Vector3(64f, 2.5f, -3f), 1.3f);
            await Look("11_park_glasswalk", new Vector3(62f, 9f, -19f), new Vector3(64f, 6f, -11f), 1.2f);

            game.Hud.SetBigMap(true);
            await Shot("12_park_minimap_big", 0.6f);
            game.Hud.SetBigMap(false);
        }

        async UniTask TouchShots()
        {
            while ((game.Hud.TouchControls == null || !(game.InputDevice is TouchInput)) && Time.realtimeSinceStartup < deadline)
                await UniTask.Yield();
            var touchInput = (TouchInput)game.InputDevice;
            TouchControlsUI touchUI = game.Hud.TouchControls;
            game.InputOverride = null;
            await WaitRealtime(0.5f);

            await Shot("01_touch_hud", 0.4f);

            var touches = new ScriptedTouchSource();
            touches.UseRealScreen();
            touchInput.SetSource(touches);

            Vector2 stickCenter = touchInput.Model.StickCenter;
            Vector2 emoteCenter = touchInput.Model.GetButtonRect(TouchButtonId.Emote).center;
            Vector2 jumpCenter = touchInput.Model.GetButtonRect(TouchButtonId.Jump).center;
            Vector2 chatCenter = touchInput.Model.GetButtonRect(TouchButtonId.Chat).center;
            Vector2 mapCenter = touchInput.Model.GetButtonRect(TouchButtonId.Map).center;

            // 点表情按钮展开四格表情盘
            touches.Tap(0, emoteCenter, 0.02f, 0.1f);
            await WaitRealtime(0.25f);
            await Shot("02_touch_emote_tray", 0.1f);

            // 左手推摇杆 + 右手按跳
            touches.Clear();
            touches.Begin(0, stickCenter, 0f).MoveTo(stickCenter + new Vector2(110f, 30f), 0.15f).Hold(0.8f);
            touches.Tap(1, jumpCenter, 0.25f, 0.45f);
            await WaitRealtime(0.42f);
            await Shot("03_touch_stick_jump", 0f);
            await WaitRealtime(0.6f);

            // 点右上聊天按钮弹出聊天面板
            touches.Clear();
            touches.Tap(2, chatCenter, 0.02f, 0.1f);
            await WaitRealtime(0.25f);
            await Shot("04_touch_chat_open", 0.15f);
            game.Hud.ToggleTouchChat();
            await WaitRealtime(0.2f);

            // 点右上地图按钮展开全岛大地图
            touches.Clear();
            touches.Tap(3, mapCenter, 0.02f, 0.1f);
            await WaitRealtime(0.25f);
            await Shot("05_touch_minimap_big", 0.25f);
            game.Hud.SetBigMap(false);
            await WaitRealtime(0.2f);

            // 模拟横屏刘海安全区（左右各 5.4%、底部 5.6%）
            SafeAreaFitter.SafeAreaOverride = () => new Rect(Screen.width * 0.054f, Screen.height * 0.056f, Screen.width * 0.892f, Screen.height * 0.944f);
            await Shot("06_touch_notch_safearea", 0.35f);
            SafeAreaFitter.SafeAreaOverride = null;

            // 打开拍立得自拍模式：验证摇杆与动作按钮自动隐藏且相机边框完整
            game.Hud.OpenPhotoMode();
            await WaitRealtime(0.45f);
            await Shot("07_touch_photo_hidden_controls", 0.15f);
            game.Hud.ShowPhoto(false);
            await WaitRealtime(0.30f);

            // 进入航拍模式：验证右下角切为“上升/下降”且隐藏抓举/表情按钮
            game.View.SetAerialMode(true);
            await WaitRealtime(0.75f);
            await Shot("08_touch_aerial_ascend_descend", 0.15f);
            game.View.SetAerialMode(false);
            await WaitRealtime(0.35f);

            // 打开环境调节弹窗
            game.Hud.SetEnvPanelOpen(true);
            await WaitRealtime(0.30f);
            await Shot("09_touch_env_panel", 0.10f);
            game.Hud.SetEnvPanelOpen(false);
            await WaitRealtime(0.20f);

            // 打开梦幻衣橱、萌宠小屋、阳光商场、梦幻家园 DIY、设置（核对移动端按钮字号与自适应布局）
            game.Hud.OpenWardrobe();
            await WaitRealtime(0.60f);
            await Shot("10_touch_wardrobe", 0.15f);
            game.Hud.ShowWardrobe(false);
            await WaitRealtime(0.30f);

            game.Hud.OpenPet();
            await WaitRealtime(0.60f);
            await Shot("11_touch_pet", 0.15f);
            game.Hud.ShowPet(false);
            await WaitRealtime(0.30f);

            game.Hud.OpenShop();
            await WaitRealtime(0.60f);
            await Shot("12_touch_shop", 0.15f);
            game.Hud.ShowShop(false);
            await WaitRealtime(0.30f);

            game.Hud.OpenHome();
            await WaitRealtime(0.75f);
            await Shot("13_touch_home_diy", 0.20f);
            game.Hud.ShowHome(false);
            await WaitRealtime(0.35f);

            game.Hud.ShowSettings(true);
            await WaitRealtime(0.55f);
            await Shot("14_touch_settings", 0.15f);
            game.Hud.ShowSettings(false);
            await WaitRealtime(0.20f);
        }

        async UniTask UpgradeShots()
        {
            game.View.Rig.Yaw = 15f;
            game.View.Rig.Pitch = 28f;
            game.View.Rig.Distance = 13.5f;
            await Shot("01_main_hud_aerial_btn", 0.7f);

            // 1. 航拍俯瞰工具栏模式（全景四岛同框）
            game.View.SetAerialMode(true);
            game.View.Aerial.SetPreset(new Vector3(4f, 0f, 14f), 88f, 2f, 52f, false, false);
            await Shot("02_aerial_archipelago_hud", 0.9f);

            // 2. 航拍纯享隐藏界面模式（确保 4 岛完整居于画面中央、0 HUD 残留）
            game.View.Aerial.SuppressRestoreHint = true;
            game.View.Aerial.SetPreset(new Vector3(5f, 0f, 13f), 90f, -8f, 50f, false, true);
            await Shot("03_aerial_photo_mode", 0.7f);
            game.View.SetAerialMode(false);
            await WaitRealtime(0.4f);

            // 3. 过西海木桥前往阳光海滨嘉年华岛
            await WalkTo(-10f, -0.5f, 8f, 0.7f);
            await WalkTo(-26f, 0f, 8f, 0.7f);
            await Look("04_west_beach_overview", new Vector3(-20f, 16f, -23f), new Vector3(-46f, 0.5f, 0f), 1.0f);

            // 4. 从沙滩走入西岛深水泳湾北半侧（避开中心木浮台 z:-2..2），拍摄正面/斜侧游泳姿态+水平波纹
            await WalkTo(-43.2f, 4.5f, 8f, 0.6f);
            await WalkTo(-53.0f, 4.8f, 9f, 0.7f);
            game.View.Rig.Yaw = 32f;
            game.View.Rig.Pitch = 26f;
            game.View.Rig.Distance = 6.8f;
            walkTarget = new Vector2(-58.0f, 5.2f);
            sprint = false;
            await WaitRealtime(0.95f);
            await Shot("05_west_lagoon_swimming", 0f);
            walkTarget = null;

            // 5. 游向西岛礁石大瀑布前拍摄弯曲水帘+水雾飞溅+游泳角色（俯角抬高，顶岩与水帘完整露出在顶部横幅之下）
            await WalkTo(-58.0f, 5.8f, 7f, 0.6f, false);
            walkTarget = new Vector2(-60.2f, 6.8f);
            sprint = false;
            await Look("06_west_waterfall_swim", new Vector3(-49.2f, 6.6f, 1.5f), new Vector3(-60.8f, 2.0f, 7.2f), 0.85f);
            walkTarget = null;

            // 先从泳湾上岸走过主城去东岸桥头，恢复地面状态提示再拍北岛与假山
            await WalkTo(-49f, 4.5f, 8f, 0.9f, false);
            await WalkTo(-42.5f, 3.0f, 8f, 0.9f);
            await WalkTo(-24f, 0f, 8f, 1.2f);
            await WalkTo(-15.5f, -0.5f, 8f, 1.0f);
            await WalkTo(12f, 8f, 12f, 1.2f);
            await WalkTo(36f, 8f, 12f, 1.2f);

            // 6. 北岛天空浮岛与热气球观景港全景 + 游乐园假山新弯曲瀑布近景（避开椰树遮阳伞）
            await Look("07_north_sky_island", new Vector3(-25f, 15.5f, 16f), new Vector3(2f, 5.8f, 44f), 1.0f);
            await Look("08_park_waterfall_closeup", new Vector3(63.8f, 3.3f, 0.8f), new Vector3(67.2f, 2.2f, 6.2f), 1.0f);

            // 7. 进入游乐园深水泳池南半区（避开 WaterSlide 出口 (66.8,-16.4) 与玻璃栈道），同时入画喷泉+池底瓷砖+游泳角色
            await WalkTo(52f, 1f, 10f, 1.0f);
            await WalkTo(69.5f, -3.2f, 9f, 0.9f);
            await WalkTo(69.5f, -17.9f, 10f, 0.8f, false);
            await WalkTo(67.6f, -18.0f, 6f, 0.6f, false);
            game.View.Rig.Yaw = -52f;
            game.View.Rig.Pitch = 24f;
            game.View.Rig.Distance = 6.4f;
            walkTarget = new Vector2(64.4f, -18.0f);
            sprint = false;
            await WaitRealtime(0.85f);
            await Shot("09_park_pool_swimming", 0f);
            walkTarget = null;

            // 沿深水区游向东北空旷水域，避免大地图上玩家箭头遮挡“水上乐园”图标或文字
            await WalkTo(70.0f, -7.5f, 8f, 0.8f, false);
            game.Hud.SetBigMap(true);
            await Shot("10_big_minimap_4islands", 0.6f);
            game.Hud.SetBigMap(false);
        }

        static bool HasAncestorNamed(Transform t, string prefix)
        {
            while (t != null)
            {
                if (t.name.StartsWith(prefix, StringComparison.Ordinal)) return true;
                t = t.parent;
            }
            return false;
        }

        static bool ClickUiButton(string buttonName, string ancestorPrefix = null)
        {
            UnityEngine.UI.Button[] buttons = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>(false);
            for (int i = 0; i < buttons.Length; i++)
            {
                UnityEngine.UI.Button btn = buttons[i];
                if (btn == null || !btn.IsInteractable()) continue;
                if (btn.gameObject.name != buttonName) continue;
                if (ancestorPrefix != null && !HasAncestorNamed(btn.transform, ancestorPrefix)) continue;
                btn.onClick.Invoke();
                return true;
            }
            Debug.LogWarning("[截图] 未找到可点击按钮 " + buttonName + (ancestorPrefix != null ? " @" + ancestorPrefix : ""));
            return false;
        }

        async UniTask PolishShots()
        {
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 晴日自然海水（多八度法线 + 三带水深过渡 + 菲涅尔反射 + 沿岸浪花）
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            await WaitRealtime(1.2f);
            await Look("01_ocean_day_natural", new Vector3(-22f, 9.5f, -24f), new Vector3(-16f, 0.2f, 2f), 1.0f);

            // 2. 金红黄昏与海岸夕照倒影
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Sunset;
            await Look("02_sunset_golden", new Vector3(-25f, 11.5f, -25f), new Vector3(4f, 2.2f, 8f), 1.4f);

            // 3. 璀璨星月黑夜 + 暖色路灯 + 建筑暖窗 + 北岛旋转探照灯塔光束
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            game.View.PulseLighthouseBeacon();
            await Look("03_night_lights_lighthouse", new Vector3(-16f, 8.2f, 15f), new Vector3(0.5f, 11.2f, 48f), 1.8f);

            // 4. 阴天白天狂风暴雨（厚暗阴云、密集双层雨丝、雾气、水洼飞溅与海面雨滴涟漪）
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Thunderstorm;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Thunderstorm;
            await WalkTo(12f, -3f, 8f, 0.7f);
            rig.StopCinematic();
            rig.Yaw = -128f;
            rig.Pitch = 10f;
            rig.Distance = 9.5f;
            await WaitRealtime(3.2f);
            await Shot("04_rain_storm_day", 0.2f);

            // 5. 夜雨灯光氛围（雨幕中路灯、建筑暖窗与灯塔亮起）
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            await WaitRealtime(1.8f);
            await Shot("05_rain_storm_night", 0.2f);

            // 6. 左上角“环境/天气”快捷切换弹窗
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            await WalkTo(-4f, 0f, 8f, 0.7f);
            rig.StopCinematic();
            rig.Yaw = 24f;
            rig.Pitch = 28f;
            rig.Distance = 11.5f;
            await WaitRealtime(1.2f);
            ClickUiButton("m_btn_WeatherToggle");
            await WaitRealtime(0.45f);
            await Shot("06_env_panel_popover", 0.1f);
            ClickUiButton("m_btn_WeatherToggle");
            await WaitRealtime(0.25f);

            // 7. 西侧嘉年华街机旁：金色 3D 交互标 + 底部 “[F] 游玩 街机游戏” 按钮
            await WalkTo(-10f, -0.5f, 8f, 0.7f);
            await WalkTo(-26f, 0f, 8f, 0.7f);
            await WalkTo(-35.2f, 11.2f, 8f, 0.6f);
            Tap(PartyInput.Jump);
            await WalkTo(-35.2f, 14.9f, 7f, 0.65f, false);
            rig.StopCinematic();
            rig.Yaw = 18f;
            rig.Pitch = 25f;
            rig.Distance = 7.4f;
            await WaitRealtime(0.8f);
            await Shot("07_interact_arcade_btn", 0.2f);

            // 8. 返回主城出生广场换装镜旁：底部 “[F] 使用 换装镜” 按钮
            await WalkTo(-26f, 0f, 8f, 0.7f);
            await WalkTo(-10f, -0.5f, 8f, 0.7f);
            await WalkTo(-3.2f, 3.0f, 8f, 0.65f, false);
            rig.StopCinematic();
            rig.Yaw = -56f;
            rig.Pitch = 20f;
            rig.Distance = 5.8f;
            await WaitRealtime(0.8f);
            await Shot("08_interact_mirror_btn", 0.2f);

            // 9. 点击交互按钮触发换装镜打开局内 Avatar 换装工作室并逐一换装（帽子+圆框眼镜+背包+条纹围巾+发色）
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.8f);
            if (!game.Hud.WardrobeVisible)
            {
                game.Hud.ShowWardrobe(true);
                await WaitRealtime(0.8f);
            }
            ClickUiButton("m_btn_Tab0", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item2", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab2", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item3", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab3", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item2", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab4", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item2", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab5", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item2", "WardrobeUI");
            ClickUiButton("m_btn_SubColor3", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab2", "WardrobeUI");
            await Shot("09_wardrobe_studio_live", 0.45f);

            // 10. 保存并广播新装扮，回到海岛近景展示应用后的完整 3D Avatar
            ClickUiButton("m_btn_Save", "WardrobeUI");
            await WaitRealtime(0.55f);
            await WalkTo(-2.65f, 2.35f, 5f, 0.45f, false);
            rig.StopCinematic();
            rig.Yaw = -36f;
            rig.Pitch = 15f;
            rig.Distance = 4.6f;
            await WaitRealtime(0.55f);
            await Shot("10_wardrobe_applied_world", 0.25f);

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask KidsShots()
        {
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 出生广场全景：HUD 萌宠 P 按钮 + 默认“小布丁”跟屁虫 + 萌宠小屋与院子散步小动物
            await WalkTo(2.4f, 1.4f, 6f, 0.5f, false);
            rig.Yaw = 48f;
            rig.Pitch = 18f;
            rig.Distance = 7.4f;
            await WaitRealtime(0.8f);
            await Shot("01_hud_plaza_pet_house", 0.25f);

            // 2. 打开梦幻衣橱 2.0：挑独角兽套装 + 樱花粉双丸子发型 + 公主皇冠 + 爱心眼镜 + 粉紫仙翼
            game.Hud.ShowWardrobe(true);
            await WaitRealtime(0.75f);
            ClickUiButton("m_btn_Tab0", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item3", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab1", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item7", "WardrobeUI");
            ClickUiButton("m_btn_SubColor4", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab2", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item8", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab3", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item5", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Tab4", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item7", "WardrobeUI");
            game.Hud.RotateWardrobe(20f);
            await WaitRealtime(0.45f);
            await Shot("02_wardrobe_wings_hair", 0.25f);

            // 3. 保存进“最爱 1”，切换后再一键加载最爱并穿上出门近景正面看
            ClickUiButton("m_btn_FavSave0", "WardrobeUI");
            await WaitRealtime(0.25f);
            ClickUiButton("m_btn_Tab0", "WardrobeUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_Item2", "WardrobeUI");
            await WaitRealtime(0.20f);
            ClickUiButton("m_btn_FavLoad0", "WardrobeUI");
            await WaitRealtime(0.35f);
            ClickUiButton("m_btn_Save", "WardrobeUI");
            await WaitRealtime(0.55f);

            await WalkTo(1.2f, 1.5f, 5f, 0.45f, false);
            await WalkTo(1.2f, 0.0f, 5f, 0.45f, false);
            rig.Yaw = 20f;
            rig.Pitch = 13f;
            rig.Distance = 4.6f;
            await WaitRealtime(0.55f);
            await Shot("03_wardrobe_favorites_applied", 0.2f);

            // 4. 背面近景：仙女粉紫翅膀 + 双丸子发髻背面 + 跟随的小布丁
            rig.Yaw = -160f;
            rig.Pitch = 16f;
            rig.Distance = 4.6f;
            await WaitRealtime(0.55f);
            await Shot("04_wardrobe_back_view", 0.2f);

            // 5. 走向萌宠小屋：金色浮标 + [F] 领养 萌宠小屋 按钮 + 小屋与散步宠物
            await WalkTo(1.5f, 4.4f, 6f, 0.5f, false);
            await WalkTo(5.5f, 3.2f, 7f, 0.55f, false);
            rig.Yaw = 50f;
            rig.Pitch = 17f;
            rig.Distance = 5.6f;
            await WaitRealtime(0.65f);
            await Shot("05_pethouse_interact", 0.2f);

            // 6. 点交互按钮打开“萌宠小屋”界面：选小兔兔 + 樱花粉项圈 + 随机起名
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.75f);
            if (!game.Hud.PetVisible)
            {
                game.Hud.ShowPet(true);
                await WaitRealtime(0.75f);
            }
            ClickUiButton("m_btn_Pet3", "PetUI");
            await WaitRealtime(0.2f);
            ClickUiButton("m_btn_Collar0", "PetUI");
            await WaitRealtime(0.15f);
            ClickUiButton("m_btn_RandomName", "PetUI");
            game.Hud.RotatePet(16f);
            await WaitRealtime(0.45f);
            await Shot("06_pet_ui_studio", 0.25f);

            // 7. 试玩舞台内互动“喂零食 + 摸摸头”：捕捉粉红爱心、金星粒子与飞舞草莓甜甜圈
            ClickUiButton("m_btn_ActFeed", "PetUI");
            await WaitRealtime(0.22f);
            await Shot("07_pet_interact_hearts", 0.08f);

            // 8. 带小兔兔出发，跑动跟随并显示粉色宠物名字牌与 [F] 摸摸 按钮
            ClickUiButton("m_btn_Save", "PetUI");
            await WaitRealtime(0.55f);
            await WalkTo(-2.2f, -0.4f, 6f, 0.45f, false);
            rig.Yaw = 95f;
            rig.Pitch = 16f;
            rig.Distance = 4.6f;
            await WaitRealtime(0.6f);
            await Shot("08_pet_rabbit_follow", 0.2f);

            // 9. 切换粉小猪搭配薄荷绿项圈，并加拍蓝小鸟近景，确认多款萌宠模型、尺寸、项圈与朝向
            game.Hud.ShowPet(true);
            await WaitRealtime(0.65f);
            ClickUiButton("m_btn_Pet2", "PetUI");
            ClickUiButton("m_btn_Collar2", "PetUI");
            await WaitRealtime(0.2f);
            ClickUiButton("m_btn_Save", "PetUI");
            await WaitRealtime(0.55f);
            await WalkTo(2.2f, 0.8f, 5f, 0.45f, false);
            await WalkTo(2.2f, -0.6f, 5f, 0.45f, false);
            rig.Yaw = 24f;
            rig.Pitch = 14f;
            rig.Distance = 4.5f;
            await WaitRealtime(0.55f);
            await Shot("09_pet_pig_and_bird", 0.2f);

            game.Hud.ShowPet(true);
            await WaitRealtime(0.6f);
            ClickUiButton("m_btn_Pet4", "PetUI");
            ClickUiButton("m_btn_Collar1", "PetUI");
            await WaitRealtime(0.2f);
            ClickUiButton("m_btn_Save", "PetUI");
            await WaitRealtime(0.55f);
            await Shot("09b_pet_bird", 0.2f);

            // 10. 切回布丁狗配樱花粉泳圈，过西桥去西岛海滨泳湾下水游泳，宠物自动戴可爱泳圈漂浮伴游
            game.Hud.ShowPet(true);
            await WaitRealtime(0.6f);
            ClickUiButton("m_btn_Pet1", "PetUI");
            ClickUiButton("m_btn_Collar0", "PetUI");
            ClickUiButton("m_btn_Save", "PetUI");
            await WaitRealtime(0.4f);

            await WalkTo(-10f, -0.5f, 8f, 0.7f);
            await WalkTo(-26f, 0f, 8f, 0.7f);
            await WalkTo(-43.2f, 4.5f, 8f, 0.6f);
            await WalkTo(-53.5f, 4.8f, 9f, 0.7f);
            rig.Yaw = 36f;
            rig.Pitch = 24f;
            rig.Distance = 6.2f;
            walkTarget = new Vector2(-57.0f, 5.0f);
            sprint = false;
            await WaitRealtime(1.1f);
            await Shot("10_pet_swim_ring", 0.1f);
            walkTarget = null;

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask FeedbackShots()
        {
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 主城地坪/萌宠小屋通道/竞技场接缝近景 + 顶部商店按钮布局
            await WalkTo(3.2f, 0.2f, 6f, 0.45f, false);
            rig.Yaw = 62f;
            rig.Pitch = 28f;
            rig.Distance = 8.4f;
            await WaitRealtime(0.6f);
            await Shot("01_seam_plaza_petyard", 0.2f);

            // 2-3. 走路与奔跑侧面 3/4 近景连拍（走 0.19s 间隔拍 a/mid/b 覆盖半个完整步态周期，再加速跑拍对比帧）
            await WalkTo(-3.5f, 0.0f, 5f, 0.4f, false);
            rig.Yaw = -18f;
            rig.Pitch = 10f;
            rig.Distance = 3.8f;
            walkTarget = new Vector2(5.5f, 0.0f);
            sprint = false;
            await WaitRealtime(0.42f);
            await ShotImmediate("02_walk_stride_a");
            await WaitRealtime(0.19f);
            await ShotImmediate("02b_walk_stride_mid");
            await WaitRealtime(0.19f);
            await ShotImmediate("03_walk_stride_b");
            sprint = true;
            await WaitRealtime(0.45f);
            await Shot("03b_run_stride", 0.0f);
            walkTarget = null;

            // 4. 过南桥并在南岛东入口花丛采摘阳光小花（无路灯遮挡，镜头斜向俯拍花朵与爱心特效）
            await WalkTo(-1.25f, -8.5f, 8f, 0.6f, true);
            await WalkTo(-1.25f, -22.2f, 10f, 0.7f, true);
            await WalkTo(6.6f, -23.5f, 8f, 0.5f, false);
            rig.Yaw = -135f;
            rig.Pitch = 20f;
            rig.Distance = 4.8f;
            await WaitRealtime(0.45f);
            ClickUiButton("m_btn_Interact");
            await Shot("04_prop_interact_harvest", 0.14f);

            // 5. 阳光商场岛全览（抬高角度，完整呈现南桥、四面海岸碧水白浪、4 座彩棚柜台与双面招牌、喷泉、双面糖果售货机）
            await WalkTo(0.0f, -28.0f, 8f, 0.7f, true);
            await Look("05_south_bridge_mall_overview", new Vector3(0f, 30.0f, -6.0f), new Vector3(0f, 0.5f, -35.0f), 1.0f);

            // 6. 走到 1 号店「甜甜甜品屋」柜台前展示金色浮标 + [F] 逛店 按钮 + 清晰双面招牌
            await WalkTo(-12.5f, -31.3f, 9f, 0.55f, true);
            rig.Yaw = -16f;
            rig.Pitch = 13f;
            rig.Distance = 7.8f;
            await WaitRealtime(0.55f);
            await Shot("06_mall_shop_counter_prompt", 0.2f);

            // 7. 打开商场“买买买”界面并买一份商品
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.65f);
            if (!game.Hud.ShopVisible)
            {
                game.Hud.OpenShopTab(0, 1);
                await WaitRealtime(0.65f);
            }
            await Shot("07_shop_ui_buy", 0.2f);
            ClickUiButton("m_btn_Action", "m_go_Slot0");
            await WaitRealtime(0.25f);

            // 8. 切换到“卖宝藏”页签（补充采集品后截屏验证一键全卖）
            PartySettings.AddBagItem(17, 2);
            PartySettings.AddBagItem(19, 1);
            ClickUiButton("m_btn_Mode1", "ShopUI");
            await WaitRealtime(0.35f);
            await Shot("08_shop_ui_sell", 0.2f);

            // 9. 切换到“打开背包”页签并使用购买的商品
            ClickUiButton("m_btn_Mode2", "ShopUI");
            await WaitRealtime(0.35f);
            await Shot("09_shop_ui_bag_use", 0.2f);
            ClickUiButton("m_btn_Action", "m_go_Slot0");
            await WaitRealtime(0.25f);
            ClickUiButton("m_btn_Close", "ShopUI");
            if (game.Hud.ShopVisible) game.Hud.ShowShop(false);
            await WaitRealtime(0.3f);

            // 10. 打开 5 岛全岛大地图
            game.Hud.SetBigMap(true);
            await Shot("10_big_map_5islands", 0.55f);
            game.Hud.SetBigMap(false);
            await WaitRealtime(0.3f);

            // 11. 留在南岛中央喷泉旁等待一轮抢金币开局，验证镜头不被拉去抢金币场地
            await WalkTo(-1.2f, -31.0f, 6f, 0.5f, false);
            rig.StopCinematic();
            rig.Yaw = 0f;
            rig.Pitch = 22f;
            rig.Distance = 7.2f;
            float waitPlayUntil = Mathf.Min(deadline - 35f, Time.realtimeSinceStartup + 55f);
            while (sim.Phase != PartyGamePhase.Playing && Time.realtimeSinceStartup < waitPlayUntil)
                await UniTask.Yield();
            await Shot("11_no_cam_yank_coingrab", 0.45f);

            // 12. 走过南桥与西桥前往西岛海滨泳湾，检查海滩/球场接缝与宠物泳圈
            await WalkTo(-1.25f, -21.0f, 9f, 0.7f, true);
            await WalkTo(-1.25f, -2.0f, 10f, 0.7f, true);
            await WalkTo(-26.0f, 0.0f, 12f, 0.75f, true);
            await WalkTo(-43.2f, 4.5f, 10f, 0.7f, true);
            await WalkTo(-53.5f, 4.8f, 9f, 0.6f, true);
            rig.Yaw = 42f;
            rig.Pitch = 22f;
            rig.Distance = 4.9f;
            walkTarget = new Vector2(-56.8f, 5.0f);
            sprint = false;
            await WaitRealtime(1.1f);
            await Shot("12_west_lagoon_pet_swimring", 0.15f);
            walkTarget = null;

            // 13-14. 横穿主城过东桥去游乐园：检查东园拼缝，并由东侧无障碍路径入深水泳池（(67.2, -7.0) 远离水滑梯与玻璃栈道，南向俯视绝无遮挡）
            await WalkTo(-26.0f, 0.0f, 12f, 0.75f, true);
            await WalkTo(0.0f, 0.0f, 12f, 0.75f, true);
            await WalkTo(14.5f, 7.8f, 10f, 0.7f, true);
            await WalkTo(43.8f, 1.8f, 14f, 0.6f, true);
            rig.Yaw = 8f;
            rig.Pitch = 20f;
            rig.Distance = 5.8f;
            await WaitRealtime(0.45f);
            await Shot("13_east_park_seam", 0.2f);

            await WalkTo(63.0f, 1.4f, 10f, 0.65f, true);
            await WalkTo(63.0f, -7.2f, 10f, 0.65f, true);
            await WalkTo(68.2f, -6.8f, 10f, 0.65f, true);
            rig.Yaw = 55f;
            rig.Pitch = 22f;
            rig.Distance = 4.8f;
            walkTarget = new Vector2(70.2f, -6.4f);
            sprint = false;
            await WaitRealtime(0.75f);
            await Shot("14_east_pool_pet_swimring", 0.12f);
            walkTarget = null;

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask HomeShots()
        {
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartySettings.Wallet.Reset(PartyShop.DefaultCoins);
            PartySettings.AddWalletCoins(150, false);
            PartySettings.Home.ApplyStarterLayout(false);
            game.View.RebuildHomeFurniture(0);

            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 南岛东桥头远眺 6 号梦幻家园岛：花园木桥、花园路牌、完整屋顶童话小屋
            Tap(PartyInput.GoHome);
            await WaitRealtime(0.45f);
            await WalkTo(20.4f, -34.0f, 9f, 0.45f, true);
            rig.Yaw = 80f;
            rig.Pitch = 10f;
            rig.Distance = 10.6f;
            await WaitRealtime(0.55f);
            await Shot("01_home_bridge_exterior", 0.2f);

            // 2. 过花园木桥穿过敞开西门走进小屋室内：屋顶平滑淡出，完整可见初始卧室/客厅布置
            await WalkTo(26.0f, -34.0f, 8f, 0.55f, true);
            await WalkTo(35.0f, -36.8f, 9f, 0.55f, true);
            await WalkTo(44.2f, -37.0f, 8f, 0.45f, true);
            rig.Yaw = 68f;
            rig.Pitch = 36f;
            rig.Distance = 8.6f;
            await WaitRealtime(0.75f);
            await Shot("02_home_interior_starter", 0.2f);

            // 3. 打开 HomeUI 梦幻家园 DIY 模式：俯视视角、地面网格、绿色 3D 预览虚影与底部家具工具坞
            game.Hud.OpenHome();
            await WaitRealtime(0.65f);
            game.View.SelectHomeBrush(8); // 柔软单人椅（已解锁）
            game.View.HomeShotHoverGridX = 13;
            game.View.HomeShotHoverGridZ = 10;
            await WaitRealtime(0.55f);
            await Shot("03_home_diy_mode_grid", 0.2f);
            game.View.HomeShotHoverGridX = null;
            game.View.HomeShotHoverGridZ = null;

            // 4. 切换樱花粉甜心风格 + 解锁摆放迷你小厨房/暖暖小壁炉/许愿小喷泉/花园大凉亭 + 金色选环与操作浮条
            game.View.SetHomeStyle(1);
            PartySettings.Home.TryUnlock(10, PartySettings.Wallet);
            PartySettings.Home.TryUnlock(13, PartySettings.Wallet);
            PartySettings.Home.TryUnlock(21, PartySettings.Wallet);
            PartySettings.Home.TryUnlock(22, PartySettings.Wallet);
            PartySettings.Home.TryPlace(10, 11, 13, 2, out _);
            PartySettings.Home.TryPlace(13, 15, 13, 2, out HomePlacement fireplacePl);
            PartySettings.Home.TryPlace(21, 1, 15, 0, out _);
            PartySettings.Home.TryPlace(22, 0, 1, 0, out _);
            game.View.RebuildHomeFurniture(fireplacePl != null ? fireplacePl.Uid : 0);
            if (fireplacePl != null) game.View.SelectHomePlacement(fireplacePl.Uid);
            await WaitRealtime(0.55f);
            await Shot("04_home_diy_pink_theme_placed", 0.2f);

            // 5. 点击「回家逛逛」关闭 DIY 并靠近紫沙发展示 [F] 交互与坐下爱心反馈
            ClickUiButton("m_btn_GoHome", "HomeUI");
            await WaitRealtime(0.65f);
            await WalkTo(35.0f, -36.8f, 9f, 0.5f, false);
            await WalkTo(44.2f, -37.0f, 8f, 0.5f, false);
            await WalkTo(47.0f, -39.6f, 6f, 0.45f, false);
            rig.Yaw = 152f;
            rig.Pitch = 24f;
            rig.Distance = 5.4f;
            await WaitRealtime(0.45f);
            await Shot("05a_home_interact_prompt", 0.1f);
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.60f);
            await Shot("05_home_interact_furniture", 0.2f);

            // 6. 黑夜时段小屋暖窗灯火、点亮壁炉暖光、庭院路灯、明月星空与自然夜海
            game.View.ClearHomeSit();
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            await WalkTo(44.2f, -37.0f, 8f, 0.55f, false);
            await WalkTo(38.5f, -37.0f, 8f, 0.55f, false);
            await WalkTo(38.5f, -45.5f, 8f, 0.55f, false);
            await WalkTo(40.5f, -45.5f, 8f, 0.55f, false);
            rig.Yaw = 23.2f;
            rig.Pitch = 0.5f;
            rig.Distance = 16.5f;
            await WaitRealtime(0.85f);
            await Shot("06_home_night_cozy", 0.25f);

            // 7. 切回白天并打开全岛大地图展示六岛全览与主城 Home 按钮布局
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            await WaitRealtime(0.45f);
            game.Hud.SetBigMap(true);
            await Shot("07_home_six_island_map", 0.55f);
            game.Hud.SetBigMap(false);
            await WaitRealtime(0.25f);

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask DetailShots()
        {
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartySettings.Wallet.Reset(PartyShop.DefaultCoins);
            PartySettings.AddWalletCoins(150, false);
            PartySettings.AddBagItem(6, 3, false); // 彩虹泡泡机
            PartySettings.AddBagItem(7, 2, false); // 魔法烟花棒
            PartySettings.QuickUseItemId = 6;
            PartySettings.Quests.ResetAll(DateTime.Now.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture));
            PartySettings.Quests.RecordProgress(1, 3);
            PartySettings.Home.ApplyStarterLayout(false);
            game.View.RebuildHomeFurniture(0);

            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 主城广场长椅真实坐姿：走到广场长椅 (-5.8, 0, 3.6) 南侧避开换装镜，按 [F] 坐下，宠物坐在身旁
            await WalkTo(-5.8f, 2.35f, 10f, 0.45f, false);
            rig.Yaw = 42f;
            rig.Pitch = 22f;
            rig.Distance = 5.4f;
            await WaitRealtime(0.45f);
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.65f);
            await Shot("01_sit_bench_main", 0.2f);
            game.View.ClearWorldSeat();
            await WaitRealtime(0.25f);

            // 2. 西岛海滨街机「萌宠打地鼠」：过西桥登上嘉年华舞台走到街机旁打开挑战并拍中萌宠
            await WalkTo(-15.2f, -0.4f, 10f, 0.55f, true);
            await WalkTo(-26.5f, 0.0f, 10f, 0.6f, true);
            await WalkTo(-33.0f, 10.5f, 9f, 0.5f, true);
            await WalkTo(-33.0f, 14.5f, 7f, 0.5f, false);
            await WalkTo(-34.8f, 15.6f, 6f, 0.5f, false);
            rig.Yaw = 0f;
            rig.Pitch = 18f;
            rig.Distance = 6.2f;
            await WaitRealtime(0.35f);
            game.Hud.OpenArcade();
            await WaitRealtime(0.65f);
            ArcadeUI arcadeWin = game.Hud.ArcadeWindow;
            if (arcadeWin != null)
            {
                for (int step = 0; step < 360; step++)
                {
                    if (!arcadeWin.Game.Running || arcadeWin.Game.TimeLeft < 4.5f)
                        ClickUiButton("m_btn_Start", "ArcadeUI");
                    if (arcadeWin.Game.Score == 0)
                    {
                        for (int h = 0; h < PartyArcadeGame.HoleCount; h++)
                        {
                            if (arcadeWin.Game.Holes[h].Kind == ArcadeMoleKind.CutePet && !arcadeWin.Game.Holes[h].Whacked)
                            {
                                arcadeWin.HitHole(h);
                                break;
                            }
                        }
                    }
                    arcadeWin.AdvanceForTest(0.12f);
                    int cuteCount = 0;
                    bool hasGold = false, hasBee = false;
                    for (int h = 0; h < PartyArcadeGame.HoleCount; h++)
                    {
                        ArcadeHoleState hs = arcadeWin.Game.Holes[h];
                        if (hs.Whacked || hs.TimeLeft < 0.65f) continue;
                        if (hs.Kind == ArcadeMoleKind.CutePet) cuteCount++;
                        else if (hs.Kind == ArcadeMoleKind.GoldenPet) hasGold = true;
                        else if (hs.Kind == ArcadeMoleKind.SleepyBee) hasBee = true;
                    }
                    if (arcadeWin.Game.Score >= 10 && cuteCount >= 2 && hasGold && hasBee) break;
                }
            }
            await Shot("02_arcade_whackamole", 0.1f);
            game.Hud.ShowArcade(false);
            await WaitRealtime(0.25f);

            // 3. 6号岛童话邮筒「每日海岛小冒险」心愿单：一键回家走到邮筒前打开心愿单，展示可领奖与进度
            Tap(PartyInput.GoHome);
            await WaitRealtime(0.45f);
            PartySettings.RecordQuestProgress(2, 1);
            await WalkTo(31.2f, -37.2f, 8f, 0.55f, false);
            rig.Yaw = -72f;
            rig.Pitch = 18f;
            rig.Distance = 5.6f;
            await WaitRealtime(0.35f);
            game.Hud.OpenMailbox();
            await WaitRealtime(0.65f);
            await Shot("03_mailbox_quests", 0.25f);
            game.Hud.ShowMailbox(false);
            await WaitRealtime(0.25f);

            // 4. 商店玩具真 3D 特效 + HUD 快捷使用按钮：同时放彩虹泡泡机气泡与魔法烟花棒绚丽礼花
            await WalkTo(34.5f, -35.8f, 8f, 0.5f, false);
            rig.Yaw = 45f;
            rig.Pitch = 14f;
            rig.Distance = 6.8f;
            await WaitRealtime(0.35f);
            game.Hud.TriggerQuickToy();
            if (PartyShop.TryGetItem(7, out ShopItemDef fwDef))
                game.View.PlayShopItemWorldEffect(fwDef, game.Hud);
            await WaitRealtime(0.32f);
            await Shot("04_toy_bubbles_firework", 0.15f);

            // 5. 夜晚单盏路灯独立开关灯交互与发光提示
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            await WalkTo(29.8f, -32.1f, 9f, 0.5f, false);
            rig.Yaw = -35f;
            rig.Pitch = 26f;
            rig.Distance = 13.5f;
            await WaitRealtime(1.0f);
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.35f);
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.45f);
            await Shot("05_night_lamp_toggle", 0.2f);

            // 6. 6号岛梦幻家园家具防穿模与彩篱实体展示
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            await WalkTo(41.6f, -37.0f, 8f, 0.5f, false);
            await WalkTo(44.8f, -38.3f, 7f, 0.45f, false);
            await WalkTo(45.5f, -39.2f, 1.2f, 0.4f, false);
            rig.Yaw = 48f;
            rig.Pitch = 36f;
            rig.Distance = 7.6f;
            await WaitRealtime(0.55f);
            await Shot("06_home_diy_collision", 0.2f);

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask Quality2Shots()
        {
            if (client.PetOf(client.PlayerId).Kind <= 0)
                client.SendPet(3, 0, "棉花糖");

            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;

            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 白天奶油糖果风主城广场：Shader 柔和阴影与风吹树叶、彩蝶、门头串灯、海岸礁石与 HUD“拍照 C”按钮
            await WalkTo(0.5f, -3.5f, 8f, 0.45f, false);
            rig.Yaw = 22f;
            rig.Pitch = 19f;
            rig.Distance = 9.2f;
            await WaitRealtime(0.85f);
            game.Hud.ClearGoSplashForShot();
            await WaitRealtime(0.08f);
            await Shot("01_creamy_main_plaza", 0.2f);

            // 2. 交互特色 1：踏上主城东侧通道旁「彩虹钢琴步道」（12.2, z=2.0..7.6）演奏发光琴键、光柱、音符晶钻与 ♪ 飘字
            await WalkTo(12.2f, 1.3f, 9f, 0.5f, false);
            await WalkTo(12.2f, 4.4f, 8f, 0.42f, false);
            rig.Yaw = 42f;
            rig.Pitch = 24f;
            rig.Distance = 7.4f;
            await WaitRealtime(0.22f);
            game.View.TriggerPianoKeyVisual(4, false);
            await Shot("02_rainbow_piano", 0.08f);

            // 3. 交互特色 2：萌趣拍立得「海岛自拍模式」（朝阳光照向东北面微笑比耶、主动看镜头、宠物合拍、四角贴纸与拍立得白框）
            await WalkTo(-2.4f, -3.6f, 9f, 0.5f, false);
            await WalkTo(0.2f, -1.2f, 7f, 0.42f, false);
            await WaitRealtime(0.40f);
            game.Hud.OpenPhotoMode();
            await WaitRealtime(0.65f);
            game.Hud.PhotoWindow?.SelectPoseForShot(1);
            game.Hud.PhotoWindow?.SelectFrameForShot(1);
            game.View.FrameShotForTest(1, 1, 8f, 3.45f);
            await WaitRealtime(0.55f);
            await Shot("03_polaroid_photo_mode", 0.15f);
            game.Hud.ShowPhoto(false);
            await WaitRealtime(0.35f);

            // 4. 全岛大地图 1~6 号岛确定性快速传送按钮栏
            game.Hud.SetBigMap(true);
            await Shot("04_bigmap_six_warp", 0.5f);
            game.Hud.SetBigMap(false);
            await WaitRealtime(0.25f);

            // 5. 黑夜流萤微光、串灯暖光光晕、明月星空与灯塔光束
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            await WalkTo(1.8f, 4.6f, 8f, 0.45f, false);
            rig.Yaw = 22f;
            rig.Pitch = 1.5f;
            rig.Distance = 6.8f;
            game.View.SetLighthouseBeamYawForShot(88f);
            await WaitRealtime(1.1f);
            game.View.SetLighthouseBeamYawForShot(88f);
            await Shot("05_night_fireflies_lights", 0.25f);

            // 6. 黄昏生态海面：外海慢航帆船、高空海鸥群与夕阳奶油暖调泛光
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Sunset;
            game.View.FrameLivingOceanForShot();
            await Look("06_sunset_living_ocean", new Vector3(-26f, 8.8f, -24f), new Vector3(-78f, 0.6f, -36f), 0.95f);

            // 7. 暴风雨湿地反光与雨滴粒子
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Thunderstorm;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Thunderstorm;
            await WalkTo(1.5f, -2.5f, 6f, 0.45f, false);
            rig.Yaw = 34f;
            rig.Pitch = 17f;
            rig.Distance = 7.4f;
            await WaitRealtime(2.1f);
            await Shot("07_rain_wet_sheen", 0.25f);

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask WarpToIslandForShot(byte island)
        {
            emote = island;
            Tap(PartyInput.Warp);
            await WaitRealtime(0.32f);
            emote = 0;
        }

        async UniTask ClimbStairsTo(float x, float z, float seconds = 10f, float near = 0.45f)
        {
            walkTarget = new Vector2(x, z);
            sprint = false;
            float until = Time.realtimeSinceStartup + seconds;
            float nextHop = Time.realtimeSinceStartup + 0.15f;
            while (Time.realtimeSinceStartup < until && (MyPosition - walkTarget.Value).magnitude > near)
            {
                PartyPlayer meP = sim.GetPlayer(client.PlayerId);
                if (meP != null && meP.State == PartyPlayerState.Riding) break;
                if (Time.realtimeSinceStartup >= nextHop)
                {
                    Tap(PartyInput.Jump);
                    nextHop = Time.realtimeSinceStartup + 0.42f;
                }
                await UniTask.Yield();
            }
            walkTarget = null;
        }

        async UniTask AuditShots()
        {
            game.View.RidePov.DisableAutoForShot = true;
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 滑梯坐姿动画与坡度贴合：传送至东岛滑梯旁并登阶滑下（即时检测 Riding，避免 WaitEvent 超时错过滑道中段）
            await WarpToIslandForShot(2);
            await WalkTo(38.0f, -1.3f, 10f, 0.5f, true);
            await ClimbStairsTo(38.0f, -5.65f, 12f, 0.35f);
            float enterUntil = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < enterUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding) break;
                walkTarget = new Vector2(38.0f, -6.0f);
                await UniTask.Yield();
            }
            walkTarget = null;
            rig.Yaw = -55f;
            rig.Pitch = 20f;
            rig.Distance = 5.4f;
            float slideUntil = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < slideUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding || mp.Slide.S.ToFloat() >= 1.8f) break;
                await UniTask.Yield();
            }
            await Shot("01_slide_sit_pose", 0.02f);
            float exitUntil = Time.realtimeSinceStartup + 4.0f;
            while (Time.realtimeSinceStartup < exitUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                await UniTask.Yield();
            }
            await WaitRealtime(0.3f);

            // 2. 水滑梯塔台入口净空 + 曲线坐姿下滑
            await WalkTo(54.0f, 1.0f, 10f, 0.6f, true);
            await WalkTo(58.25f, -0.3f, 8f, 0.45f, false);
            await ClimbStairsTo(58.25f, -6.5f, 14f, 0.35f);
            enterUntil = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < enterUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding) break;
                walkTarget = new Vector2(58.25f, -7.1f);
                await UniTask.Yield();
            }
            walkTarget = null;
            rig.Yaw = -16f;
            rig.Pitch = 14f;
            rig.Distance = 5.8f;
            slideUntil = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < slideUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding || mp.Slide.S.ToFloat() >= 3.0f) break;
                await UniTask.Yield();
            }
            await Shot("02_waterslide_clearance", 0.02f);
            exitUntil = Time.realtimeSinceStartup + 5.0f;
            while (Time.realtimeSinceStartup < exitUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                await UniTask.Yield();
            }
            await WaitRealtime(0.35f);

            // 3. 秋千双绳坐姿（绕开西侧 A 字支架腿从正面走入）与无遮挡视角 + 过山车上车实拍
            await WarpToIslandForShot(2);
            await WalkTo(47.0f, -5.0f, 8f, 0.5f, true);
            await WalkTo(50.0f, -5.3f, 6f, 0.45f, false);
            await WalkTo(50.0f, -6.8f, 5f, 0.35f, false);
            float swingTryUntil = Time.realtimeSinceStartup + 5.0f;
            float swingStart = Time.realtimeSinceStartup;
            float nextSwingGrab = 0f;
            while (Time.realtimeSinceStartup < swingTryUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding) break;
                walkTarget = new Vector2(Time.realtimeSinceStartup - swingStart < 2.2f ? 50.0f : 52.0f, -6.9f);
                if (Time.realtimeSinceStartup >= nextSwingGrab)
                {
                    Tap(PartyInput.Grab);
                    nextSwingGrab = Time.realtimeSinceStartup + 0.3f;
                }
                await UniTask.Yield();
            }
            // 秋千双绳用前推输入蓄力摆动（按 Jump 会直接跳下秋千！）
            walkTarget = new Vector2(50.0f, -2.0f);
            sprint = false;
            rig.Yaw = 26f;
            rig.Pitch = 18f;
            rig.Distance = 5.4f;
            await WaitRealtime(0.85f);
            await Shot("03_swing_coaster_fit", 0.05f);
            walkTarget = null;
            float swingLeaveUntil = Time.realtimeSinceStartup + 2.0f;
            while (Time.realtimeSinceStartup < swingLeaveUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                Tap(PartyInput.Jump);
                await WaitRealtime(0.25f);
            }
            await WaitRealtime(0.45f);

            // 3b. 过山车车厢坐姿贴合度
            await WalkTo(47.0f, -4.5f, 6f, 0.5f, true);
            await WalkTo(47.0f, 1.5f, 8f, 0.5f, true);
            await WalkTo(50.5f, 3.4f, 8f, 0.45f, false);
            float coasterTryUntil = Time.realtimeSinceStartup + 36.0f;
            float nextCoasterGrab = 0f;
            float nextCoasterHop = Time.realtimeSinceStartup + 0.4f;
            while (Time.realtimeSinceStartup < coasterTryUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding && mp.Ride.Kind == Rides.RideKind.Coaster) break;
                walkTarget = new Vector2(50.5f, 4.1f);
                if (Time.realtimeSinceStartup >= nextCoasterHop)
                {
                    Tap(PartyInput.Jump);
                    nextCoasterHop = Time.realtimeSinceStartup + 0.65f;
                }
                if (Time.realtimeSinceStartup >= nextCoasterGrab)
                {
                    Tap(PartyInput.Grab);
                    nextCoasterGrab = Time.realtimeSinceStartup + 0.35f;
                }
                await UniTask.Yield();
            }
            walkTarget = null;
            float runUntil = Time.realtimeSinceStartup + 8.5f;
            while (Time.realtimeSinceStartup < runUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                if (sim.Coaster.Phase == Rides.CoasterPhase.Running && sim.Coaster.Travelled.ToFloat() >= 4.0f) break;
                await UniTask.Yield();
            }
            rig.Yaw = -35f;
            rig.Pitch = 24f;
            rig.Distance = 8.2f;
            await WaitRealtime(0.25f);
            await Shot("03b_coaster_rider_fit", 0.05f);
            // 等过山车回到站台（CanLeave == true）再跳下，避免中途滞留在车厢中影响后续截图
            float leaveUntil = Time.realtimeSinceStartup + 34.0f;
            float nextLeaveJump = 0f;
            while (Time.realtimeSinceStartup < leaveUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                if (sim.Coaster.CanLeave && Time.realtimeSinceStartup >= nextLeaveJump)
                {
                    Tap(PartyInput.Jump);
                    nextLeaveJump = Time.realtimeSinceStartup + 0.35f;
                }
                await UniTask.Yield();
            }
            await WaitRealtime(0.45f);

            // 4. 小屋暖床仰卧休眠姿态（经中庭通道绕开秋千与蹦床再进入小屋，不穿枕头/被面）
            await WalkTo(47.0f, 1.5f, 8f, 0.6f, true);
            await WalkTo(41.2f, -4.5f, 8f, 0.6f, true);
            await WalkTo(40.0f, -11.5f, 10f, 0.5f, true);
            await WalkTo(39.4f, -16.8f, 8f, 0.45f, false);
            await WalkTo(38.6f, -18.5f, 6f, 0.4f, false);
            await WaitRealtime(0.35f);
            ClickUiButton("m_btn_Interact");
            rig.Yaw = -35f;
            rig.Pitch = 24f;
            rig.Distance = 4.6f;
            await WaitRealtime(0.5f);
            await Shot("04_bed_lie_pose", 0.1f);
            game.View.ClearWorldSeat();
            await WaitRealtime(2.4f);

            // 5. 主城广场、竞技场围栏朝向、告示牌与彩虹钢琴高度
            await WarpToIslandForShot(1);
            await Look("05_hub_arena_colliders", new Vector3(11.5f, 9.2f, 13.5f), new Vector3(9.5f, 0.6f, -5.5f), 0.7f);

            // 6. 东游乐园水池喷泉、瀑布底座与玻璃栈道电梯护栏
            await Look("06_park_audit_fixes", new Vector3(61.5f, 8.6f, -21.5f), new Vector3(65.5f, 2.0f, -4.5f), 0.7f);

            // 7. 西岛摊位、旗帜、海滨篝火与缓坡浅滩
            await Look("07_west_beach_audit", new Vector3(-20.5f, 11.5f, 3.5f), new Vector3(-42.0f, 0.6f, 3.0f), 0.7f);

            // 8. 北岛锚定热气球、天梯与灯塔顶灯
            await Look("08_north_sky_audit", new Vector3(-16.5f, 16.5f, 25.0f), new Vector3(2.0f, 7.2f, 46.5f), 0.7f);

            // 9. 6号梦幻家园室内透视（齐高书架 + 地毯地板）与庭院可步入凉亭、暖木围栏、珊瑚雨棚
            await WarpToIslandForShot(6);
            PartySettings.Home.ApplyStarterLayout(false);
            PartySettings.Wallet.Coins += 100;
            PartySettings.Home.TryUnlock(15, PartySettings.Wallet);
            PartySettings.Home.TryUnlock(22, PartySettings.Wallet);
            if (!PartySettings.Home.TryPlace(15, 16, 13, 2, out _))
            {
                for (int gz = 13; gz >= 4 && PartySettings.Home.CountPlaced(15) == 0; gz--)
                    for (int gx = 11; gx <= 19 && PartySettings.Home.CountPlaced(15) == 0; gx++)
                        PartySettings.Home.TryPlace(15, gx, gz, 2, out _);
            }
            if (!PartySettings.Home.TryPlace(22, 1, 3, 0, out _))
            {
                for (int gz = 0; gz <= 16 && PartySettings.Home.CountPlaced(22) == 0; gz++)
                    for (int gx = 0; gx <= 6 && PartySettings.Home.CountPlaced(22) == 0; gx++)
                        PartySettings.Home.TryPlace(22, gx, gz, 0, out _);
            }
            game.View.RebuildHomeFurniture(0);
            await WaitRealtime(0.3f);
            await WalkTo(38.5f, -37.0f, 8f, 0.5f, true);
            await WalkTo(46.2f, -36.5f, 8f, 0.45f, false);
            rig.Yaw = 15f;
            rig.Pitch = 36f;
            rig.Distance = 9.0f;
            await WaitRealtime(0.75f);
            await Shot("09_south_home_audit", 0.05f);

            await WalkTo(38.5f, -37.0f, 8f, 0.5f, false);
            await WalkTo(35.0f, -39.5f, 8f, 0.45f, false);
            rig.Yaw = 146f;
            rig.Pitch = 24f;
            rig.Distance = 9.4f;
            await WaitRealtime(0.55f);
            await Shot("09b_home_courtyard_gazebo", 0.05f);

            // 10. 竞技场新玩法1：皇冠争夺战（CrownHold）
            await WarpToIslandForShot(1);
            float waitIdle = Time.realtimeSinceStartup + 28f;
            while (sim.Phase != PartyGamePhase.Idle && Time.realtimeSinceStartup < waitIdle) await UniTask.Yield();
            int guard = 0;
            while (sim.CurrentMode != PartyMiniGameMode.CrownHold && sim.Phase == PartyGamePhase.Idle && guard++ < 6)
            {
                Tap(PartyInput.SwitchMode);
                await WaitRealtime(0.22f);
            }
            await WalkTo(8.5f, -6.5f, 10f, 0.6f, true);
            float waitPlay = Time.realtimeSinceStartup + 18f;
            while (sim.Phase != PartyGamePhase.Playing && Time.realtimeSinceStartup < waitPlay) await UniTask.Yield();
            float seekUntil = Time.realtimeSinceStartup + 4.0f;
            while (Time.realtimeSinceStartup < seekUntil && sim.Phase == PartyGamePhase.Playing)
            {
                walkTarget = new Vector2(sim.CrownX.ToFloat(), sim.CrownZ.ToFloat());
                sprint = true;
                if (sim.CrownHolderId != 0 && sim.GetPlayer(sim.CrownHolderId)?.Score >= 1) break;
                await UniTask.Yield();
            }
            walkTarget = null;
            rig.Yaw = -22f;
            rig.Pitch = 30f;
            rig.Distance = 10.2f;
            await WaitRealtime(0.45f);
            await Shot("10_minigame_crownhold", 0.1f);

            // 11. 竞技场新玩法2：彩虹抢地盘（ColorTurf）
            waitIdle = Time.realtimeSinceStartup + 35f;
            while (sim.Phase != PartyGamePhase.Idle && Time.realtimeSinceStartup < waitIdle) await UniTask.Yield();
            guard = 0;
            while (sim.CurrentMode != PartyMiniGameMode.ColorTurf && sim.Phase == PartyGamePhase.Idle && guard++ < 6)
            {
                Tap(PartyInput.SwitchMode);
                await WaitRealtime(0.22f);
            }
            await WalkTo(6.0f, -9.5f, 8f, 0.6f, true);
            waitPlay = Time.realtimeSinceStartup + 18f;
            while (sim.Phase != PartyGamePhase.Playing && Time.realtimeSinceStartup < waitPlay) await UniTask.Yield();
            await WalkTo(7.2f, -9.2f, 3.0f, 0.45f, true);
            await WalkTo(9.2f, -7.2f, 3.0f, 0.45f, true);
            await WalkTo(11.2f, -5.2f, 3.0f, 0.45f, true);
            rig.Yaw = 18f;
            rig.Pitch = 36f;
            rig.Distance = 13.5f;
            await WaitRealtime(0.35f);
            await Shot("11_minigame_colorturf", 0.1f);

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
            game.View.RidePov.DisableAutoForShot = false;
        }

        async UniTask Fix4Shots()
        {
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 全岛航拍：检查树木数量精简、统一缩放比例与视野通透度
            await WaitRealtime(0.45f);
            game.Hud.ClearGoSplashForShot();
            game.View.SetAerialMode(true);
            game.View.Aerial.SuppressRestoreHint = true;
            game.View.Aerial.SetPreset(new Vector3(4f, 0f, -6f), 96f, 2f, 52f, false, true);
            await Shot("01_aerial_trees", 0.7f);
            game.View.SetAerialMode(false);
            await WaitRealtime(0.3f);

            // 2. 6 号岛家园 DIY 模式下的雷暴雨：室内地板干爽、零雨丝、零水花，屋外庭院可见暴雨湿地
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Thunderstorm;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Thunderstorm;
            await WarpToIslandForShot(6);
            game.Hud.OpenHome();
            await WaitRealtime(2.0f);
            await Shot("02_home_diy_rainstorm", 0.1f);
            ClickUiButton("m_btn_GoHome", "HomeUI");
            await WaitRealtime(0.35f);

            // 3. 游乐园小房子室内雷暴雨：屋顶切开透视下室内同样零雨丝、零水洼
            await WarpToIslandForShot(2);
            await WalkTo(40.0f, -11.8f, 10f, 0.5f, true);
            await WalkTo(40.0f, -16.5f, 8f, 0.5f, true);
            rig.Yaw = 28f;
            rig.Pitch = 34f;
            rig.Distance = 9.0f;
            await WaitRealtime(1.6f);
            await Shot("03_park_house_rainstorm", 0.1f);

            // 4. 主城晴天彩虹钢琴踩奏：确认琴键高亮、飘字与 Audio.PlayedCount 正常递增
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            await WarpToIslandForShot(1);
            int playedBefore = game.View.Audio.PlayedCount;
            await WalkTo(12.2f, 1.4f, 8f, 0.45f, false);
            await WalkTo(12.2f, 6.2f, 8f, 0.42f, true);
            int playedAfter = game.View.Audio.PlayedCount;
            Debug.Log("[Fix4] Piano Audio.PlayedCount before=" + playedBefore + " after=" + playedAfter + " delta=" + (playedAfter - playedBefore));
            rig.Yaw = 42f;
            rig.Pitch = 24f;
            rig.Distance = 7.4f;
            await WaitRealtime(0.15f);
            await Shot("04_rainbow_piano_and_plaza", 0.1f);

            PartyWeatherSource.ShotLockOverride = -1;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask LanShots()
        {
            game.Session.StartLanDiscovery();
            if (game.Session.LanScanner != null)
            {
                game.Session.LanScanner.InjectMockRoomForShot(new PartyLanRoomInfo
                {
                    InstanceId = "mockpc01",
                    HostIp = "192.168.1.105",
                    HostName = "爸爸的电脑",
                    BusinessPort = 7800,
                    PlayerCount = 2,
                    MaxPlayers = 40,
                    ConfigHashHex = game.Session.Config.ComputeHash().ToString("x16"),
                    PlatformTag = "PC"
                });
                game.Session.LanScanner.InjectMockRoomForShot(new PartyLanRoomInfo
                {
                    InstanceId = "mockmb02",
                    HostIp = "192.168.1.108",
                    HostName = "妈妈的手机",
                    BusinessPort = 7800,
                    PlayerCount = 1,
                    MaxPlayers = 40,
                    ConfigHashHex = game.Session.Config.ComputeHash().ToString("x16"),
                    PlatformTag = "手机"
                });
            }
            await WaitRealtime(0.45f);
            await Shot("01_login_card");

            game.Hud.LoginWindow?.OpenLanPanel(true);
            await Shot("02_lan_modal", 0.45f);
            game.Hud.LoginWindow?.OpenLanPanel(false);

            brain = new PartyBot(97);
            game.InputOverride = Drive;
            game.Login("小明", 5, 2);
            client = game.LocalClient;
            sim = client.Sim;
            while (client.Sync.State != SyncClientState.Running && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            await WaitRealtime(0.6f);

            game.Hud.ShowPause(true);
            await Shot("03_menu_lan_ip", 0.55f);
            game.Hud.ShowPause(false);

            Debug.Log("[截图] LAN完成：第 " + client.Sync.World.Frame + " 帧，LocalLanIp=" + game.Session.LocalLanIp);
            Application.Quit();
        }

        async UniTask Feat3Shots()
        {
            game.View.RidePov.DisableAutoForShot = true;
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 主城广场：连续起跳触发空中二段跳空翻 + 彩色光环特效
            await WaitRealtime(0.45f);
            game.Hud.ClearGoSplashForShot();
            await WalkTo(1.8f, -1.8f, 6f, 0.45f, true);
            rig.Yaw = 18f;
            rig.Pitch = 20f;
            rig.Distance = 5.4f;
            await WaitRealtime(0.45f);
            Tap(PartyInput.Jump);
            await WaitRealtime(0.28f);
            Tap(PartyInput.Jump);
            await WaitRealtime(0.18f);
            await Shot("01_double_jump_midair", 0f);
            await WaitRealtime(0.85f);

            // 2. 确定性传送到 2 号岛游乐园并拍下海滨摩天轮白日全景
            emote = 2;
            Tap(PartyInput.Warp);
            await WaitRealtime(0.20f);
            emote = 0;
            await WaitRealtime(0.45f);
            game.View.OverviewPosition = new Vector3(49.5f, 7.6f, 47.5f);
            game.View.OverviewTarget = new Vector3(53.0f, 8.2f, 25.5f);
            game.View.Camera.transform.position = game.View.OverviewPosition.Value;
            game.View.Camera.transform.LookAt(game.View.OverviewTarget);
            await WaitRealtime(0.75f);
            float waitCd = Time.realtimeSinceStartup + 6.0f;
            while (sim.Phase == PartyGamePhase.Countdown && Time.realtimeSinceStartup < waitCd) await UniTask.Yield();
            game.Hud.ClearGoSplashForShot();
            await Shot("02_ferris_wheel_day_exterior", 0f);
            game.View.OverviewPosition = null;

            // 3. 走向北岸摩天轮栈桥并上车乘坐，升空后拍乘坐特写与交互提示
            rig.StopCinematic();
            await WalkTo(43.2f, 8.5f, 5f, 0.5f, true);
            await WalkTo(43.2f, 18.0f, 6f, 0.5f, true);
            await WalkTo(53.0f, 18.0f, 6f, 0.5f, true);
            await WalkTo(53.0f, 23.6f, 6f, 0.5f, false);
            await WaitRealtime(0.25f);
            Tap(PartyInput.Grab);
            await WaitEvent(PartyEventKind.RideEnter, true, 3.0f);
            await WaitRealtime(5.6f);
            rig.Yaw = -22f;
            rig.Pitch = 12f;
            rig.Distance = 4.6f;
            await WaitRealtime(0.45f);
            await Shot("03_ferris_wheel_riding_closeup", 0f);

            // 4. 下车回到栈桥并切换夜晚检查摩天轮 24 颗暖光彩灯、灯塔式点光源与夜海倒影
            Tap(PartyInput.Jump);
            await WaitEvent(PartyEventKind.RideExit, true, 2.5f);
            await WaitRealtime(0.35f);
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            await Look("04_ferris_wheel_night_lights", new Vector3(49.5f, 7.6f, 47.5f), new Vector3(53.0f, 8.2f, 25.5f), 0.75f);

            // 5. 房主环境调节同步面板 + 夜晚/雷雨切换（确认房主同步提示文本与高亮按钮）
            PartyWeatherSource.ShotLockOverride = -2;
            game.Hud.OnWeatherPresetSelected?.Invoke((int)WeatherKind.Thunderstorm);
            game.Hud.OnTimePresetSelected?.Invoke((int)TimeOfDayPreset.Night);
            game.Hud.SetEnvPanelOpen(true);
            await WaitRealtime(0.50f);
            await Shot("05_env_sync_panel", 0.1f);
            game.Hud.SetEnvPanelOpen(false);
            await WaitRealtime(0.20f);

            // 6. 切回晴朗白天打开全岛大地图确认“摩天轮”海滨栈桥轮廓、图标与文字不重叠
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            await WaitRealtime(0.35f);
            game.Hud.ClearToastForShot();
            game.Hud.SetBigMap(true);
            await Shot("06_bigmap_ferris", 0.55f);
            game.Hud.SetBigMap(false);

            // 7. 东侧游乐园：体验新版 11.4m 双落差过山车同框与蹦床 8.7m 空中翻滚跃起
            rig.StopCinematic();
            await WalkTo(53.0f, 19.0f, 5f, 0.45f, true);
            await WalkTo(43.2f, 19.0f, 6f, 0.45f, true);
            await WalkTo(43.2f, 5.0f, 7f, 0.45f, true);
            await WalkTo(43.0f, -5.8f, 6f, 0.45f, true);
            await WalkTo(43.0f, -8.0f, 4f, 0.30f, false);
            game.View.OverviewPosition = new Vector3(39.4f, 3.1f, -12.2f);
            game.View.OverviewTarget = new Vector3(49.2f, 2.4f, 2.0f);
            game.View.Camera.transform.position = game.View.OverviewPosition.Value;
            game.View.Camera.transform.LookAt(game.View.OverviewTarget);
            holdButtons = PartyInput.Jump;
            await WaitEvent(PartyEventKind.Bounce, true, 3.5f);
            await WaitEvent(PartyEventKind.Bounce, true, 3.5f);
            await WaitRealtime(0.24f);
            holdButtons = 0;
            await Shot("07_thrill_coaster_trampoline", 0f);
            game.View.OverviewPosition = null;

            // 8. 6号梦幻家园庭院黄昏：篝火火焰与自然暖烟（无白方块）+ 手持彩虹泡泡机与天空烟花
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Sunset;
            Tap(PartyInput.GoHome);
            await WaitRealtime(0.55f);
            await WalkTo(32.2f, -43.6f, 8f, 0.45f, true);
            rig.Yaw = 148f;
            rig.Pitch = 14f;
            rig.Distance = 5.6f;
            await WaitRealtime(0.35f);
            if (PartyShop.TryGetItem(6, out ShopItemDef bubbleDef))
                game.View.PlayShopItemWorldEffect(bubbleDef, game.Hud);
            game.View.Fx.SkyFirework(new Vector3(37.5f, -0.9f, -52.5f));
            await WaitRealtime(0.34f);
            await Shot("08_vfx_bubbles_campfire_fixed", 0f);

            // 9. 6号梦幻家园室内沙发互动坐姿 + 金币/弹跳纯净光效（无过曝大黄光与巨型图标）
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            await WalkTo(35.0f, -36.8f, 8f, 0.5f, true);
            await WalkTo(44.2f, -37.0f, 7f, 0.5f, true);
            await WalkTo(47.0f, -39.6f, 6f, 0.45f, false);
            rig.Yaw = 152f;
            rig.Pitch = 22f;
            rig.Distance = 5.2f;
            await WaitRealtime(0.35f);
            ClickUiButton("m_btn_Interact");
            await WaitRealtime(0.45f);
            game.View.Fx.Coin(new Vector3(45.6f, 0.55f, -38.8f));
            game.View.Fx.Spring(new Vector3(48.4f, 0.20f, -38.8f));
            await WaitRealtime(0.18f);
            await Shot("09_home_sit_and_vfx_coin", 0f);
            game.View.ClearHomeSit();

            PartyWeatherSource.ShotLockOverride = -2;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
            game.View.RidePov.DisableAutoForShot = false;
        }

        async UniTask PovShots()
        {
            game.View.RidePov.DisableAutoForShot = false;
            game.View.RidePov.PreferredFirstPerson = true;
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 1. 过山车第一视角：登上 2 号游乐园并乘坐 11.4m 双落差过山车，过顶俯冲时拍第一视角
            await WarpToIslandForShot(2);
            await WaitRealtime(0.45f);
            float waitCd = Time.realtimeSinceStartup + 4.5f;
            while (sim.Phase == PartyGamePhase.Countdown && Time.realtimeSinceStartup < waitCd) await UniTask.Yield();
            game.Hud.ClearGoSplashForShot();

            await WalkTo(43.2f, 6.0f, 6f, 0.55f, true);
            await WalkTo(47.0f, 4.0f, 6f, 0.5f, true);
            await WalkTo(50.5f, 3.8f, 6f, 0.45f, false);
            float coasterTryUntil = Time.realtimeSinceStartup + 36.0f;
            float nextCoasterGrab = 0f;
            float nextCoasterHop = Time.realtimeSinceStartup + 0.4f;
            while (Time.realtimeSinceStartup < coasterTryUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding && mp.Ride.Kind == Rides.RideKind.Coaster) break;
                walkTarget = new Vector2(50.5f, 4.1f);
                if (Time.realtimeSinceStartup >= nextCoasterHop)
                {
                    Tap(PartyInput.Jump);
                    nextCoasterHop = Time.realtimeSinceStartup + 0.65f;
                }
                if (Time.realtimeSinceStartup >= nextCoasterGrab)
                {
                    Tap(PartyInput.Grab);
                    nextCoasterGrab = Time.realtimeSinceStartup + 0.35f;
                }
                await UniTask.Yield();
            }
            walkTarget = null;
            float dropUntil = Time.realtimeSinceStartup + 24.0f;
            while (Time.realtimeSinceStartup < dropUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                if (sim.Coaster.Phase == Rides.CoasterPhase.Running && sim.Coaster.Travelled.ToFloat() >= 19.6f) break;
                await UniTask.Yield();
            }
            await WaitRealtime(0.22f);
            await Shot("01_pov_coaster_drop", 0f);

            // 2. 一键切换第三视角：验证底部按钮文字、角色模型重新显现与平滑过渡
            ClickUiButton("m_btn_RidePov");
            await WaitRealtime(0.55f);
            await Shot("02_pov_coaster_toggle_3rd", 0f);
            ClickUiButton("m_btn_RidePov");

            float leaveUntil = Time.realtimeSinceStartup + 34.0f;
            float nextLeaveJump = 0f;
            while (Time.realtimeSinceStartup < leaveUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                if (sim.Coaster.CanLeave && Time.realtimeSinceStartup >= nextLeaveJump)
                {
                    Tap(PartyInput.Jump);
                    nextLeaveJump = Time.realtimeSinceStartup + 0.35f;
                }
                await UniTask.Yield();
            }
            await WaitRealtime(0.45f);

            // 3. 摩天轮日间第一视角全景（走向北岸栈桥上车并升空，俯瞰六岛与大海）
            await WalkTo(53.0f, 18.2f, 8f, 0.5f, true);
            await WalkTo(53.0f, 23.6f, 6f, 0.5f, false);
            await WaitRealtime(0.25f);
            Tap(PartyInput.Grab);
            await WaitEvent(PartyEventKind.RideEnter, true, 3.0f);
            float ferrisClimbUntil = Time.realtimeSinceStartup + 16.5f;
            while (Time.realtimeSinceStartup < ferrisClimbUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                Vector3 pos = sim.Physics.GetBody(client.PlayerId)?.Position.ToVector3() ?? Vector3.zero;
                if (pos.y >= 14.3f) break;
                await UniTask.Yield();
            }
            await WaitRealtime(0.35f);
            await Shot("03_pov_ferris_day_panorama", 0f);

            // 4. 摩天轮夜间高空第一视角 + 微偏西南俯瞰全岛灯火、彩虹拱门与星空夜海
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            game.View.RidePov.SetLookOffsetForShot(6f, -6f);
            await WaitRealtime(0.90f);
            await Shot("04_pov_ferris_night_lights", 0f);

            Tap(PartyInput.Jump);
            await WaitEvent(PartyEventKind.RideExit, true, 2.5f);
            await WaitRealtime(0.35f);
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;

            // 5. 水滑梯第一视角俯冲
            await WarpToIslandForShot(2);
            await WaitRealtime(0.35f);
            await WalkTo(54.0f, 1.0f, 8f, 0.6f, true);
            await WalkTo(58.25f, -0.3f, 8f, 0.45f, false);
            await ClimbStairsTo(58.25f, -6.5f, 14f, 0.35f);
            float enterUntil = Time.realtimeSinceStartup + 2.5f;
            while (Time.realtimeSinceStartup < enterUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding) break;
                walkTarget = new Vector2(58.25f, -7.1f);
                await UniTask.Yield();
            }
            walkTarget = null;
            float wsUntil = Time.realtimeSinceStartup + 2.0f;
            while (Time.realtimeSinceStartup < wsUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding || mp.Slide.S.ToFloat() >= 2.8f) break;
                await UniTask.Yield();
            }
            await Shot("05_pov_waterslide_rush", 0.02f);
            float wsExitUntil = Time.realtimeSinceStartup + 5.0f;
            while (Time.realtimeSinceStartup < wsExitUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding) break;
                await UniTask.Yield();
            }
            await WaitRealtime(0.35f);

            // 6. 双人秋千第一视角前荡高飞
            await WarpToIslandForShot(2);
            await WaitRealtime(0.35f);
            await WalkTo(47.0f, -5.0f, 8f, 0.5f, true);
            await WalkTo(50.0f, -5.3f, 6f, 0.45f, false);
            await WalkTo(50.0f, -6.8f, 5f, 0.35f, false);
            float swingTryUntil = Time.realtimeSinceStartup + 5.0f;
            float swingStart = Time.realtimeSinceStartup;
            float nextSwingGrab = 0f;
            while (Time.realtimeSinceStartup < swingTryUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp != null && mp.State == PartyPlayerState.Riding) break;
                walkTarget = new Vector2(Time.realtimeSinceStartup - swingStart < 2.2f ? 50.0f : 52.0f, -6.9f);
                if (Time.realtimeSinceStartup >= nextSwingGrab)
                {
                    Tap(PartyInput.Grab);
                    nextSwingGrab = Time.realtimeSinceStartup + 0.3f;
                }
                await UniTask.Yield();
            }
            walkTarget = new Vector2(50.0f, 6.0f);
            sprint = false;
            float swingSoarUntil = Time.realtimeSinceStartup + 5.5f;
            while (Time.realtimeSinceStartup < swingSoarUntil)
            {
                PartyPlayer mp = sim.GetPlayer(client.PlayerId);
                if (mp == null || mp.State != PartyPlayerState.Riding || mp.Ride.Kind != Rides.RideKind.Swing) break;
                int rid = mp.Ride.RideId;
                if (rid >= 0 && rid < sim.Swings.Count && sim.Swings[rid].Angle.ToFloat() >= 0.40f && sim.Swings[rid].AngVel.ToFloat() >= 0f)
                    break;
                await UniTask.Yield();
            }
            await Shot("06_pov_swing_soar", 0.02f);
            walkTarget = null;

            PartyWeatherSource.ShotLockOverride = -2;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
        }

        async UniTask RaceShots()
        {
            game.View.RidePov.DisableAutoForShot = true;
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();
            await WaitRealtime(0.45f);
            game.Hud.ClearGoSplashForShot();

            // 1. 七岛全景航拍：验证西南原田径岛及幽灵浪花已彻底移除，西北 7 号极速赛车岛完整入镜
            game.View.SetAerialMode(true);
            game.View.Aerial.SuppressRestoreHint = false;
            game.View.Aerial.SetPreset(new Vector3(-18f, 0f, 8f), 112f, -14f, 48f, false, false);
            await Shot("01_archipelago_7islands_aerial", 0.75f);

            // 2. 西南海域特写：确认原田径岛与两座连桥海岸白浪完全消失
            game.View.Aerial.SetPreset(new Vector3(-52f, 0f, -46f), 46f, -20f, 44f, false, false);
            await Shot("02_southwest_ocean_clean", 0.65f);
            game.View.SetAerialMode(false);
            await WaitRealtime(0.35f);

            // 3. 7 号极速赛车岛全景：GP 沥青闭合赛道、红白路肩、高净空龙门、维修区车棚与 AI 领航车
            await WarpToIslandForShot(7);
            await WaitRealtime(0.40f);
            await Look("03_driving_circuit_aerial", new Vector3(-28f, 34f, 22f), new Vector3(-72f, 0.5f, 64f), 0.85f);

            // 4. 维修区车库旁交互特写：[F] 驾驶 红焰超跑 + 5 辆 EVP5 真物理赛车同框接地检查
            await WalkTo(-57.0f, 36.5f, 8f, 0.45f, true);
            rig.Yaw = 152f;
            rig.Pitch = 14f;
            rig.Distance = 12.2f;
            await WaitRealtime(0.55f);
            await Shot("04_driving_pit_garage_interact", 0.1f);

            // 5. 上车实机 EVP5 第三视角疾驰 + 氮气漂移：确认零裸角色/宠物穿模 + 顶部车速遥测条
            game.View.EnterVehicle(0, game.Hud);
            game.View.StageActiveVehicleOnCircuitForShot(new Vector3(-47f, 0.12f, 43f), -90f);
            game.View.VehicleScriptedOverride = true;
            game.View.VehicleScriptedThrottle = 1f;
            game.View.VehicleScriptedBrake = 0f;
            game.View.VehicleScriptedSteer = 0.25f;
            game.View.VehicleScriptedHandbrake = 0.65f;
            game.View.VehicleScriptedNitro = true;
            await WaitRealtime(0.55f);
            game.Hud.ClearToastForShot();
            await Shot("05_driving_evp_chase_action", 0.05f);

            // 6. 车辆真物理撞击测试：在直道前方摆放停放车，全速氮气撞击触发物理弹飞与火花
            game.View.StageVehicleOnCircuitForShot(1, new Vector3(-61.5f, 0.08f, 43f), -35f);
            game.View.StageActiveVehicleOnCircuitForShot(new Vector3(-49.5f, 0.08f, 43f), -90f);
            game.View.VehicleScriptedThrottle = 1f;
            game.View.VehicleScriptedBrake = 0f;
            game.View.VehicleScriptedSteer = 0f;
            game.View.VehicleScriptedHandbrake = 0f;
            game.View.VehicleScriptedNitro = true;
            await WaitRealtime(0.72f);
            game.Hud.ClearToastForShot();
            await Shot("06_driving_collision_sparks", 0.04f);

            // 7. 切第一视角引擎盖机位：沿 GP 沥青西弯入弯，确认零角色穿模与“V 切第三视角”按钮
            game.View.ToggleVehicleFirstPerson();
            game.View.StageActiveVehicleOnCircuitFractionForShot(0.25f, 0f, true);
            game.View.VehicleScriptedNitro = false;
            game.View.VehicleScriptedThrottle = 0.65f;
            game.View.VehicleScriptedSteer = 0.04f;
            await WaitRealtime(0.45f);
            game.Hud.ClearToastForShot();
            await Shot("07_driving_first_person_pov", 0.05f);

            // 8. 切换黑夜与第三视角：在发车沥青直道行驶，验证车头聚光灯柱+光束投地与赛道泛光灯塔照明
            game.View.ToggleVehicleFirstPerson();
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Night;
            game.View.VehicleScriptedThrottle = 0.65f;
            game.View.VehicleScriptedSteer = 0f;
            game.View.VehicleScriptedNitro = false;
            game.View.StageActiveVehicleOnCircuitForShot(new Vector3(-47f, 0.08f, 43f), -90f);
            await WaitRealtime(0.55f);
            game.Hud.ClearToastForShot();
            await Shot("08_driving_night_headlights", 0.05f);

            // 9. 下车恢复白天，打开七岛全览大地图（含 7 岛图面标签与 Warp 1..7 按钮栏）
            game.View.VehicleScriptedOverride = false;
            game.View.ExitVehicle(game.Hud);
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            await WaitRealtime(0.45f);
            game.Hud.SetBigMap(true);
            await WaitRealtime(0.35f);
            await Shot("09_bigmap_7islands_warp", 0.1f);
            game.Hud.SetBigMap(false);
            await WaitRealtime(0.20f);

            PartyWeatherSource.ShotLockOverride = -2;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
            game.View.RidePov.DisableAutoForShot = false;
        }

        async UniTask RevampShots()
        {
            game.View.RidePov.DisableAutoForShot = true;
            PartyWeatherSource.TimeOverride = (int)TimeOfDayPreset.Day;
            PartyWeatherSource.LocalWeatherOverride = (int)WeatherKind.Sunny;
            PartyWeatherSource.ShotLockOverride = (int)WeatherKind.Sunny;
            PartyCameraRig rig = game.View.Rig;
            rig.StopCinematic();

            // 01_login_clean 已在登录页捕获
            // 02. 精简 4 区桌面主 HUD（主城广场晴朗白天）
            await WaitRealtime(0.55f);
            game.Hud.ClearGoSplashForShot();
            game.Hud.ClearToastForShot();
            rig.Yaw = 14f;
            rig.Pitch = 20f;
            rig.Distance = 9.2f;
            await Shot("02_hud_desktop_streamlined", 0.35f);

            // 03. 空中二段跳 + 空中冲刺 VFX 与右下角“J 冲刺”徽章
            await WalkTo(0.8f, -1.5f, 4.5f, 0.45f, true);
            rig.Yaw = 28f;
            rig.Pitch = 16f;
            rig.Distance = 5.6f;
            await WaitRealtime(0.25f);
            walkTarget = new Vector2(-4.5f, 3.5f);
            sprint = true;
            Tap(PartyInput.Jump);
            await WaitRealtime(0.24f);
            Tap(PartyInput.Jump);
            await WaitRealtime(0.11f);
            Tap(PartyInput.Dash);
            await WaitRealtime(0.10f);
            await Shot("03_skill_double_jump_air_dash", 0f);
            walkTarget = null;
            sprint = false;
            await WaitRealtime(0.55f);

            // 04. 七岛全览大地图（含 Warp 1..7 与纯净西南海域）
            game.Hud.SetBigMap(true);
            await WaitRealtime(0.35f);
            await Shot("04_bigmap_7islands", 0.05f);
            game.Hud.SetBigMap(false);
            await WaitRealtime(0.20f);

            // 05. 高空航拍验证七岛全景且西南原田径岛与海岸白浪彻底消失
            game.View.SetAerialMode(true);
            game.View.Aerial.SuppressRestoreHint = false;
            game.View.Aerial.SetPreset(new Vector3(-28f, 0f, -8f), 114f, -22f, 47f, false, false);
            await Shot("05_aerial_7islands_ocean", 0.65f);
            game.View.SetAerialMode(false);
            await WaitRealtime(0.25f);

            // 06. 7 号极速赛车岛第三视角驾驶：车辆 + 车顶名牌 + 遥测横幅，零角色/宠物外露穿模
            await WarpToIslandForShot(7);
            await WaitRealtime(0.35f);
            game.View.EnterVehicle(0, game.Hud);
            game.View.StageActiveVehicleOnCircuitForShot(new Vector3(-47f, 0.10f, 43f), -90f);
            game.View.VehicleScriptedOverride = true;
            game.View.VehicleScriptedThrottle = 1f;
            game.View.VehicleScriptedBrake = 0f;
            game.View.VehicleScriptedSteer = 0f;
            game.View.VehicleScriptedHandbrake = 0f;
            game.View.VehicleScriptedNitro = true;
            await WaitRealtime(0.55f);
            game.Hud.ClearToastForShot();
            await Shot("06_driving_3p_no_char_clip", 0.05f);

            // 07. 7 号岛真实车辆碰撞与火花：全速撞击停放车辆产生真实物理滑移与撞击火花
            game.View.StageVehicleOnCircuitForShot(1, new Vector3(-61.5f, 0.08f, 43f), -42f);
            game.View.StageActiveVehicleOnCircuitForShot(new Vector3(-49.5f, 0.08f, 43f), -90f);
            game.View.VehicleScriptedThrottle = 1f;
            game.View.VehicleScriptedBrake = 0f;
            game.View.VehicleScriptedSteer = 0f;
            game.View.VehicleScriptedHandbrake = 0f;
            game.View.VehicleScriptedNitro = true;
            await WaitRealtime(0.72f);
            game.Hud.ClearToastForShot();
            await Shot("07_driving_collision_sparks", 0.04f);

            game.View.VehicleScriptedOverride = false;
            game.View.ExitVehicle(game.Hud);
            await WaitRealtime(0.30f);

            // 08. 梦幻衣橱弹窗（升级版柔和 UI 皮肤 + 全常规字体）
            await WarpToIslandForShot(1);
            await WaitRealtime(0.30f);
            game.Hud.ShowWardrobe(true);
            await WaitRealtime(0.45f);
            await Shot("08_wardrobe_modal_clean", 0.05f);
            game.Hud.ShowWardrobe(false);
            await WaitRealtime(0.20f);

            // 09. 阳光商店弹窗（升级版 UI 皮肤 + 零粗体字）
            game.Hud.OpenShop();
            await WaitRealtime(0.40f);
            await Shot("09_shop_modal_clean", 0.05f);
            game.Hud.ShowShop(false);
            await WaitRealtime(0.20f);

            // 10. 设置与键位说明弹窗（核验“J 冲刺撞击”文案与清爽常规字体）
            game.Hud.ShowSettings(true);
            await WaitRealtime(0.40f);
            await Shot("10_settings_menu_clean", 0.05f);
            game.Hud.ShowSettings(false);
            await WaitRealtime(0.20f);

            PartyWeatherSource.ShotLockOverride = -2;
            PartyWeatherSource.LocalWeatherOverride = -2;
            PartyWeatherSource.TimeOverride = -1;
            game.View.RidePov.DisableAutoForShot = false;
        }

        async UniTask Regions()
        {
            await Look("02_overview", new Vector3(4f, 27f, -31f), new Vector3(4f, 0f, -1f), 2f);
            await Look("02b_sky_horizon", new Vector3(-6f, 3.2f, -24f), new Vector3(6f, 4.5f, 6f), 1.2f);
            await Look("10_region_plaza", new Vector3(0f, 8f, -9.5f), new Vector3(0f, 0.5f, 0.5f));
            await Look("11_region_playground", new Vector3(-1f, 7.5f, -2.5f), new Vector3(-1f, 0.3f, 7.5f));
            await Look("12_region_arena", new Vector3(1f, 8f, 3.5f), new Vector3(9f, 0.5f, -6f));
            await Look("13_region_tower", new Vector3(-4.5f, 8f, -1f), new Vector3(-12f, 2f, -8f));
            await Look("14_region_islet", new Vector3(19f, 6.5f, -9f), new Vector3(26.5f, 0.5f, 0f));
            await Look("15_sea_and_cliff", new Vector3(-22f, 1.2f, -17f), new Vector3(-8f, -0.6f, -6f));
        }

        async UniTask Props()
        {
            // 静止时的近景
            await Look("20_prop_conveyor", new Vector3(-1f, 3.6f, 1.2f), new Vector3(-1f, 0f, 6f));
            await Look("21_prop_spring", new Vector3(-0.25f, 2.6f, 6.6f), new Vector3(-0.25f, 0.3f, 9.75f));
            await Look("22_prop_ferry", new Vector3(14.5f, 5.2f, -8.5f), new Vector3(20.5f, 0f, 2.5f));
            await Look("23_prop_elevator", new Vector3(-5.5f, 4.5f, -3f), new Vector3(-9.2f, 1.2f, -7f));
            FixBody crate = Nearest(b => b.Shape == FixShape.Box);
            if (crate != null)
            {
                Vector3 c = crate.Position.ToVector3();
                await Look("24_prop_crates", c + new Vector3(0.5f, 3f, -4.5f), c + Vector3.up * 0.4f);
            }
            FixBody ball = Nearest(b => b.Shape == FixShape.Cylinder && b.Dynamic);
            if (ball != null)
            {
                Vector3 c = ball.Position.ToVector3();
                await Look("25_prop_ball", c + new Vector3(0.5f, 2.6f, -4f), c + Vector3.up * 0.5f);
            }

            // 互动时：自己操作角色过去
            game.View.Rig.Distance = 7.5f;
            game.View.Rig.Pitch = 34f;

            while (sim.Phase == PartyGamePhase.Results && Time.realtimeSinceStartup < deadline) await UniTask.Yield();
            game.View.Rig.StopCinematic();
            await WalkTo(-0.25f, 8.2f);
            await WalkTo(-0.25f, 9.75f, 4f, 0.3f, false);
            await WaitEvent(PartyEventKind.Spring, true, 3f);
            await ActShot("30_act_spring", 0.22f);
            await WaitRealtime(1.2f);

            await WalkTo(-4.5f, 6f, 8f, 0.4f);
            await ActShot("31_act_conveyor", 0.7f);

            crate = Nearest(b => b.Shape == FixShape.Box);
            if (crate != null)
            {
                float cx = crate.Position.X.ToFloat(), cz = crate.Position.Z.ToFloat();
                await WalkTo(cx - 1.6f, cz, 9f, 0.4f);
                walkTarget = new Vector2(cx + 4f, cz);
                sprint = false;
                await ActShot("32_act_push_crate", 0.9f);
                walkTarget = null;
                await WaitRealtime(0.3f);
                Tap(PartyInput.Grab);
                await WaitEvent(PartyEventKind.Grab, true, 1.5f);
                walkTarget = MyPosition + new Vector2(2.2f, -2.2f);
                await ActShot("33_act_carry", 0.6f);
                Tap(PartyInput.Grab);
                await WaitEvent(PartyEventKind.Throw, true, 1.5f);
                walkTarget = null;
                await Shot("34_act_throw", 0.25f);
                await WaitRealtime(0.8f);
            }

            ball = Nearest(b => b.Shape == FixShape.Cylinder && b.Dynamic);
            if (ball != null)
            {
                float bx = ball.Position.X.ToFloat(), bz = ball.Position.Z.ToFloat();
                await WalkTo(bx - 1.8f, bz, 9f, 0.4f);
                walkTarget = new Vector2(bx + 3f, bz);
                sprint = true;
                await ActShot("35_act_kick_ball", 0.55f);
                walkTarget = null;
            }

            // 翻滚冲撞：朝最近的玩家冲过去
            FixBody victim = Nearest(b => b.Id < PartyLevel.FirstPropId);
            if (victim != null)
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    float until = Time.realtimeSinceStartup + 6f;
                    sprint = true;
                    while (Time.realtimeSinceStartup < until)
                    {
                        var v = new Vector2(victim.Position.X.ToFloat(), victim.Position.Z.ToFloat());
                        walkTarget = v;
                        if ((v - MyPosition).magnitude < 2f) break;
                        await UniTask.Yield();
                    }
                    Tap(PartyInput.Dash);
                    await WaitEvent(PartyEventKind.Hit, false, 0.8f);
                    bool hit = false;
                    for (int i = 0; i < recent.Count; i++) hit |= recent[i].Kind == PartyEventKind.Hit && recent[i].A == client.PlayerId;
                    if (hit || attempt == 2) break;
                    walkTarget = null;
                    await WaitRealtime(2.2f);
                }
                walkTarget = null;
                await Shot("36_act_dash_hit", 0.05f);
                await Shot("36b_after_hit", 0.5f);
            }

            // 坐渡船
            await WalkTo(14.6f, 0f, 12f, 0.5f);
            FixPlatform ferry = sim.Physics.Platforms[0];
            float wait = Time.realtimeSinceStartup + 9f;
            while (ferry.Current.X.ToFloat() > 16.3f && Time.realtimeSinceStartup < wait) await UniTask.Yield();
            wait = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < wait)
            {
                float cx = ferry.Current.X.ToFloat() + 1.5f;
                walkTarget = new Vector2(cx, 0f);
                if (Mathf.Abs(MyPosition.x - cx) < 0.25f && ferry.Current.X.ToFloat() >= 18.6f) break;
                await UniTask.Yield();
            }
            walkTarget = null;
            await ActShot("37_act_ferry_ride", 0.1f);
            wait = Time.realtimeSinceStartup + 7f;
            while (Time.realtimeSinceStartup < wait)
            {
                float cx = ferry.Current.X.ToFloat() + 1.5f;
                walkTarget = new Vector2(cx, 0f);
                if (ferry.Current.X.ToFloat() >= 20.6f) break;
                await UniTask.Yield();
            }
            await WalkTo(24.8f, 0f, 5f, 0.4f);
            await WalkTo(26.75f, -0.25f, 5f, 0.35f, false);
            await WaitEvent(PartyEventKind.Spring, true, 3f);
            await Shot("38_act_islet_spring", 0.22f);
            walkTarget = null;
            game.View.Rig.Pitch = 40f;
        }

        void Update()
        {
            if (!enabledRun || !logPerformance) return;
            float dt = Time.unscaledDeltaTime;
            perfTimer += dt;
            perfFrames++;
            perfWorst = Mathf.Max(perfWorst, dt);
            if (perfTimer < 5f) return;
            Debug.Log("[性能] 平均 " + (perfFrames / perfTimer).ToString("0.0") + " 帧/秒，最慢一帧相当于 " + (1f / perfWorst).ToString("0.0") +
                      " 帧/秒，场景内 " + (client != null ? client.Sim.Players.Count : game.Session.BotCount) + " 人");
            perfTimer = 0f;
            perfFrames = 0;
            perfWorst = 0f;
        }
    }
}
