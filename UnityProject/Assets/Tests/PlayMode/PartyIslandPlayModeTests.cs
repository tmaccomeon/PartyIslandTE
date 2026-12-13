using System.Collections;
using System.Collections.Generic;
using LobbySync.Demo.PartyIsland;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LobbySync.PlayModeTests
{
    /// <summary>
    /// 派对小岛 PlayMode 测试：走 TEngine 启动链（main 场景 → 流程 → PartyGame → FlowLoad/FlowLogin），
    /// 覆盖真实的 YooAsset 资源加载路径。端口用 7870 段，互不重复。
    /// </summary>
    public class PartyIslandPlayModeTests
    {
        /// <summary>首个用例加载 main 场景走完整 TEngine 启动链（GameEntry→Procedure→Entrance→PartyGame）。
        /// GameEntry 是 DontDestroyOnLoad，后续用例再 LoadScene 会让新 GameEntry 重跑
        /// ProcedureSetting.StartProcedure 撞 "Already exist FSM IProcedureModule"——模块生命周期是一次性的。
        /// 所以 GameEntry 已存在时改为直接销毁旧 PartyGame 再造新的（StartFlow 只依赖已初始化的模块）。</summary>
        static readonly HashSet<int> UsedPorts = new HashSet<int>();

        static bool IsSinglePortFree(int port, System.Net.Sockets.SocketType sockType, System.Net.Sockets.ProtocolType proto)
        {
            try
            {
                using (var s = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetworkV6, sockType, proto))
                {
                    s.DualMode = true;
                    s.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.IPv6Any, port));
                }
                return true;
            }
            catch (System.NotSupportedException)
            {
                try
                {
                    using (var s = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, sockType, proto))
                        s.Bind(new System.Net.IPEndPoint(System.Net.IPAddress.Any, port));
                    return true;
                }
                catch (System.Net.Sockets.SocketException) { return false; }
            }
            catch (System.Net.Sockets.SocketException) { return false; }
        }

        static bool IsPairFree(int port) =>
            !UsedPorts.Contains(port) && !UsedPorts.Contains(port + 1)
            && IsSinglePortFree(port, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp)
            && IsSinglePortFree(port + 1, System.Net.Sockets.SocketType.Dgram, System.Net.Sockets.ProtocolType.Udp)
            && IsSinglePortFree(port, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp)
            && IsSinglePortFree(port + 1, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);

        static int PickFreePortPair(int preferred)
        {
            for (int i = 0; i < 80; i++)
            {
                int candidate = preferred + i * 2;
                if (IsPairFree(candidate)) { UsedPorts.Add(candidate); UsedPorts.Add(candidate + 1); return candidate; }
            }
            for (int i = 0; i < 80; i++)
            {
                int candidate = 18400 + i * 2;
                if (IsPairFree(candidate)) { UsedPorts.Add(candidate); UsedPorts.Add(candidate + 1); return candidate; }
            }
            return preferred;
        }

        static IEnumerator LoadGame(int port, System.Action<PartyGame> ready, params string[] extraArgs)
        {
            int actualPort = PickFreePortPair(port);
            var args = new List<string> { "--port", actualPort.ToString(), "--bots", "5" };
            args.AddRange(extraArgs);
            PartyGame.CommandLineOverride = args.ToArray();
            PartySettings.Prefix = "PartyIslandTE.Test.";
            if (GameObject.Find("GameEntry") != null)
            {
                foreach (var old in Object.FindObjectsOfType<PartyGame>())
                    Object.Destroy(old.gameObject);
                yield return null;  // 等旧 PartyGame 的 OnDestroy 跑完（注销 "Party" FSM、收 view/session）再造新的
                var go = new GameObject("PartyGame");
                Object.DontDestroyOnLoad(go);
                go.AddComponent<PartyGame>().StartFlow();
            }
            else
            {
                SceneManager.LoadScene("main");
            }
            float deadline = Time.realtimeSinceStartup + 60f;
            PartyGame game = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                game = Object.FindObjectOfType<PartyGame>();
                if (game != null && game.Hud != null && game.Hud.LoginVisible) break;
                yield return null;
            }
            Assert.IsNotNull(game, "TEngine 流程应该起出 PartyGame");
            Assert.IsNotNull(PartyGame.Catalog, "资源目录应该已经加载（FlowLoad 经 GameModule.Resource）");
            Assert.IsNotNull(GameObject.Find("m_btn_Enter"), "登录面板应该有进入按钮");
            ready(game);
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (var old in Object.FindObjectsOfType<PartyGame>())
                Object.Destroy(old.gameObject);
            var logUi = GameObject.Find("LogUI") ?? GameObject.Find("LogUI(Clone)");
            if (logUi != null) logUi.transform.Find("m_btnClose")?.GetComponent<Button>()?.onClick.Invoke();
            PartyGame.CommandLineOverride = null;
            PartySettings.Prefix = "PartyIslandTE.";
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator 派对小岛_进主城_机器人互动_打完一局_界面齐全()
        {
            PartyGame game = null;
            yield return LoadGame(7870, g => game = g, "--fast-rounds");

            game.Session.autoPilot = true;
            game.Login("测试员");
            PartyClient client = game.LocalClient;
            var serverHashes = new Dictionary<int, ulong>();
            var clientHashes = new Dictionary<int, ulong>();
            var seen = new HashSet<PartyEventKind>();
            game.Session.Server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();
            client.Sync.OnFrameApplied += frame =>
            {
                clientHashes[frame] = client.Sync.World.ComputeHash();
                foreach (PartyEvent e in client.Sim.Events) seen.Add(e.Kind);
            };

            float end = Time.realtimeSinceStartup + 200f;
            bool chatted = false, sawCoins = false, sawBanner = false, sawResult = false;
            while (Time.realtimeSinceStartup < end && !(client.Sim.RoundsCompleted >= 1 && sawResult && client.Sim.Phase == PartyGamePhase.Idle
                   && seen.Contains(PartyEventKind.Jump) && seen.Contains(PartyEventKind.Dash) && seen.Contains(PartyEventKind.Hit)))
            {
                if (!chatted && client.Sync.State == SyncClientState.Running && client.Names.Count > 1)
                {
                    chatted = true;
                    client.SendChat("测试聊天");
                }
                if (client.Sim.Phase == PartyGamePhase.Playing)
                {
                    sawCoins |= game.View.CoinCount > 0;
                    sawBanner |= GameObject.Find("m_go_GameBanner") != null;
                }
                if (client.Sim.Phase == PartyGamePhase.Results)
                {
                    var chatObj = GameObject.Find("m_text_Chat");
                    // 结算面板默认关闭（TbMiniGame.show_results=false），改为聊天播报“拿了最多金币”
                    sawResult |= GameObject.Find("m_text_ResultTitle") != null
                        || (chatObj != null && chatObj.GetComponent<Text>().text.Contains("拿了最多金币"));
                }
                yield return null;
            }

            Assert.AreEqual(SyncClientState.Running, client.Sync.State, "应该进入主城并保持同步");
            Assert.AreEqual(game.Session.BotCount + 1, client.Sync.World.PlayerCount, "应该看到所有机器人和自己");
            Assert.AreEqual(game.Session.BotCount + 1 + PartyLevel.Props.Length, game.View.ActorCount, "每个玩家和道具都应该画出来");
            Assert.GreaterOrEqual(client.Sim.RoundsCompleted, 1, "应该打完一局小游戏");
            Assert.IsTrue(sawCoins && sawBanner && sawResult, "小游戏期间应该出现金币、顶部横幅和结算播报");
            foreach (PartyEventKind kind in new[] { PartyEventKind.Jump, PartyEventKind.Dash, PartyEventKind.Hit, PartyEventKind.Coin, PartyEventKind.GameStart, PartyEventKind.GameEnd })
                Assert.IsTrue(seen.Contains(kind), "机器人互动应该触发过 " + kind);

            foreach (string name in new[] { "m_go_StatusPanel", "m_go_RosterPanel", "m_go_ChatPanel", "m_input_Chat", "m_go_EmoteBar", "m_btn_Emote1", "m_btn_Emote4", "m_text_Hint", "m_go_Plates" })
                Assert.IsNotNull(GameObject.Find(name), "界面上应该有 " + name);
            StringAssert.Contains("分线 1", GameObject.Find("m_text_Status").GetComponent<Text>().text);
            StringAssert.Contains("测试员", GameObject.Find("m_text_Roster").GetComponent<Text>().text);
            StringAssert.Contains("测试聊天", GameObject.Find("m_text_Chat").GetComponent<Text>().text);
            GameObject plate = GameObject.Find("Plate " + client.PlayerId);
            Assert.IsNotNull(plate, "自己头顶应该有名字牌");
            Assert.AreEqual(LayerMask.NameToLayer("UI"), plate.layer, "名字牌必须在 UI 层才能被 UICamera 渲染");

            int compared = 0;
            foreach (KeyValuePair<int, ulong> pair in clientHashes)
            {
                if (!serverHashes.TryGetValue(pair.Key, out ulong expected)) continue;
                compared++;
                Assert.AreEqual(expected, pair.Value, "第 " + pair.Key + " 帧与服务端不一致");
            }
            Assert.Greater(compared, 600, "核对的帧数太少");
            Assert.AreEqual(0, game.Session.Server.Sync.DesyncCount, "服务端不应该发现不一致");
            Debug.Log("[PlayMode] 派对小岛：核对 " + compared + " 帧全部一致，打完 " + client.Sim.RoundsCompleted + " 局，卡顿 " + client.Sync.Stats.StallCount + " 次，画出 " + game.View.ActorCount + " 个角色和道具");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 界面_五种窗口比例下各区域不重叠不出界_页面齐全()
        {
            PartyGame game = null;
            yield return LoadGame(7874, g => game = g, "--bots", "2");
            PartyHud hud = game.Hud;

            // 页面齐全：启动画面、登录面板
            Assert.IsNotNull(GameObject.Find("m_go_Splash"), "应该有启动画面");
            Assert.IsTrue(hud.LoginVisible);
            foreach (string name in new[] { "m_input_Name", "m_btn_Color0", "m_btn_Color7", "m_btn_Look0", "m_btn_Look4", "m_btn_Enter" })
                Assert.IsNotNull(GameObject.Find(name), "登录面板应该有 " + name);
            game.Login("布局测试", 2, 1);

            // 主城 HUD（IslandHudUI）登岛后才打开，等它出来再量布局
            float untilPanels = Time.realtimeSinceStartup + 10f;
            while (hud.LayoutPanels.Count < 6 && Time.realtimeSinceStartup < untilPanels) yield return null;
            Assert.GreaterOrEqual(hud.LayoutPanels.Count, 6, "应该登记了状态、设置按钮、玩家列表、聊天、动作栏、横幅");
            int[,] sizes = { { 1600, 900 }, { 1440, 900 }, { 1200, 900 }, { 1890, 810 }, { 960, 960 }, { 1280, 720 }, { 2560, 1080 }, { 800, 600 } };
            for (int s = 0; s < sizes.GetLength(0); s++)
            {
                Rect[] rects = hud.ComputeLayout(sizes[s, 0], sizes[s, 1], out Vector2 canvas, out float scale);
                string label = sizes[s, 0] + "x" + sizes[s, 1];
                for (int i = 0; i < rects.Length; i++)
                {
                    string name = hud.LayoutPanels[i].name;
                    Assert.GreaterOrEqual(rects[i].xMin, -0.5f, label + " " + name + " 左边出界");
                    Assert.GreaterOrEqual(rects[i].yMin, -0.5f, label + " " + name + " 下边出界");
                    Assert.LessOrEqual(rects[i].xMax, canvas.x + 0.5f, label + " " + name + " 右边出界");
                    Assert.LessOrEqual(rects[i].yMax, canvas.y + 0.5f, label + " " + name + " 上边出界");
                    for (int j = i + 1; j < rects.Length; j++)
                        Assert.IsFalse(rects[i].Overlaps(rects[j]), label + "：" + name + " 和 " + hud.LayoutPanels[j].name + " 重叠");
                }
                Assert.GreaterOrEqual(22f * scale, 9.5f, label + " 下正文字号太小");
            }

            hud.ShowSettings(true);
            float until = Time.realtimeSinceStartup + 5f;
            while (GameObject.Find("m_toggle_Invert") == null && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(hud.SettingsVisible);
            foreach (string name in new[] { "m_slider_Music", "m_slider_Sfx", "m_slider_Sensitivity", "m_toggle_Invert", "m_toggle_Shake", "m_toggle_Mute", "m_toggle_Fullscreen", "m_btn_Quality0", "m_btn_Quality2", "m_btn_Resolution", "m_go_KeyHelp", "m_btn_Close" })
                Assert.IsNotNull(GameObject.Find(name), "设置页应该有 " + name);
            hud.ShowSettings(false);
            hud.ShowPause(true);
            until = Time.realtimeSinceStartup + 5f;
            while (GameObject.Find("m_btn_Resume") == null && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(hud.PauseVisible && hud.MenuOpen);
            foreach (string name in new[] { "m_btn_Resume", "m_btn_Settings", "m_btn_Quit" })
                Assert.IsNotNull(GameObject.Find(name), "暂停菜单应该有 " + name);
            hud.ShowPause(false);
            hud.ShowOverlay("测试提示");
            Assert.IsTrue(hud.OverlayVisible);
            hud.ShowOverlay("");
            Assert.IsFalse(hud.OverlayVisible);
            hud.Toast("测试提示条");
            Assert.IsNotNull(GameObject.Find("m_go_Toast"));
            foreach (string name in new[] { "m_btn_Gear", "m_btn_Shop", "m_btn_Home", "m_go_DashBadge", "m_go_GrabBadge", "m_go_StatusPanel", "m_go_RosterPanel", "m_go_ChatPanel", "m_go_EmoteBar" })
                Assert.IsNotNull(GameObject.Find(name), "主界面应该有 " + name);
            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 资源目录_每一项都能加载_没有缺失的材质和着色器()
        {
            PartyGame game = null;
            yield return LoadGame(7878, g => game = g, "--bots", "2");
            PartyCatalog assets = PartyGame.Catalog;
            Assert.AreEqual(12, assets.characters.Length);
            foreach (GameObject character in assets.characters)
            {
                Assert.IsNotNull(character, "角色模型缺失");
                var animator = character.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(animator, character.name + " 应该带 Animator");
                Assert.IsNotNull(animator.runtimeAnimatorController, character.name + " 缺少 AnimatorController");
                Assert.IsTrue(animator.avatar != null && animator.avatar.isHuman, character.name + " 应该配置 Humanoid Avatar");
                Assert.Greater(animator.runtimeAnimatorController.animationClips.Length, 0, character.name + " 的 AnimatorController 缺少动画片段");
                foreach (Renderer renderer in character.GetComponentsInChildren<Renderer>(true))
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        Assert.IsNotNull(material, character.name + " 有缺失的材质");
                        Assert.IsTrue(material.shader != null && material.shader.isSupported && material.shader.name != "Hidden/InternalErrorShader", character.name + " 的着色器不可用");
                    }
            }
            GameObject sample = Object.Instantiate(assets.characters[0]);
            try
            {
                var sampleAnim = sample.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(sampleAnim, "实例化角色缺少 Animator");
                Assert.IsFalse(sampleAnim.stabilizeFeet, "Avatar Animator 应与 gmsassets 一致关闭 stabilizeFeet");
                Assert.GreaterOrEqual(sampleAnim.layerCount, 2, "实例化角色应该包含 UpperHold 叠加层");
                Assert.AreEqual("UpperHold", sampleAnim.GetLayerName(1), "实例化角色第 2 层应该是 UpperHold");
                bool hasWalkLoop = false, hasRunLoop = false, hasSmoothWalk = false;
                foreach (AnimationClip clip in sampleAnim.runtimeAnimatorController.animationClips)
                {
                    if (clip == null) continue;
                    if (clip.name == "WalkLoop") hasWalkLoop = true;
                    else if (clip.name == "RunLoop") hasRunLoop = true;
                    else if (clip.name == "PartyWalkSmooth") hasSmoothWalk = true;
                }
                Assert.IsTrue(hasWalkLoop, "AnimatorController 应包含原始 WalkLoop 动画");
                Assert.IsTrue(hasRunLoop, "AnimatorController 应包含原始 RunLoop 动画");
                Assert.IsFalse(hasSmoothWalk, "AnimatorController 不应再引用废弃的 PartyWalkSmooth 动画");
#if UNITY_EDITOR
                var ctrl = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/AssetRaw/Actor/PartyAvatars/PartyHumanoid.controller");
                Assert.IsNotNull(ctrl, "缺少 PartyHumanoid.controller");
                UnityEditor.Animations.AnimatorStateMachine baseSm = ctrl.layers[0].stateMachine;
                Assert.IsNotNull(baseSm.defaultState, "Base Layer 缺少默认状态");
                Assert.AreEqual("IdleLoop", baseSm.defaultState.name, "Base Layer 默认状态应为 IdleLoop");
                UnityEditor.Animations.ChildAnimatorState locoChild = System.Array.Find(baseSm.states, s => s.state != null && s.state.name == "Locomotion");
                Assert.IsNotNull(locoChild.state, "Base Layer 缺少 Locomotion 状态");
                Assert.IsFalse(locoChild.state.iKOnFeet, "Locomotion 状态应与 gmsassets 一致关闭 iKOnFeet");
                var locoTree = locoChild.state.motion as UnityEditor.Animations.BlendTree;
                Assert.IsNotNull(locoTree, "Locomotion 状态应该关联 BlendTree");
                Assert.AreEqual(2, locoTree.children.Length, "Locomotion BlendTree 应仅包含 WalkLoop 与 RunLoop 两个子节点");
                Assert.AreEqual("WalkLoop", locoTree.children[0].motion.name);
                Assert.Greater(locoTree.children[0].timeScale, 0f, "WalkLoop 前向行走 timeScale 应为正值");
                Assert.AreEqual(0.5f, locoTree.children[0].cycleOffset, 0.001f, "WalkLoop 应配置 cycleOffset=0.5 与 RunLoop 步态相位对齐");
                Assert.AreEqual("RunLoop", locoTree.children[1].motion.name);
                Assert.Greater(locoTree.children[1].timeScale, 0f, "RunLoop 前向奔跑 timeScale 应为正值");
                Assert.AreEqual(0f, locoTree.children[1].cycleOffset, 0.001f, "RunLoop cycleOffset 应为 0");
                Assert.AreEqual(0f, ctrl.layers[1].defaultWeight, 0.001f, "UpperHold 叠加层默认权重应为 0");
#endif
            }
            finally
            {
                Object.Destroy(sample);
            }
            foreach (PartyCatalog.Model model in assets.models)
            {
                Assert.IsNotNull(model.prefab, "模型缺失：" + model.name);
                foreach (Renderer renderer in model.prefab.GetComponentsInChildren<Renderer>())
                {
                    if (renderer is ParticleSystemRenderer && !renderer.enabled) continue;
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        Assert.IsNotNull(material, model.name + " 有缺失的材质");
                        Assert.IsTrue(material.shader != null && material.shader.isSupported && material.shader.name != "Hidden/InternalErrorShader", model.name + " 的着色器不可用");
                    }
                }
            }
            foreach (PartyCatalog.NamedMaterial item in assets.materials)
            {
                Assert.IsNotNull(item.material, "材质缺失：" + item.name);
                Assert.IsTrue(item.material.shader != null && item.material.shader.isSupported && item.material.shader.name != "Hidden/InternalErrorShader", "材质 " + item.name + " 的着色器不可用");
            }
            foreach (string name in new[] { "sky", "water", "grass", "dirt", "sand", "stone", "stone_top", "path", "conveyor", "pad_stripes", "ball_a", "ball_b", "ball_c", "blob_shadow", "ring", "glow", "fx_smoke", "fx_star" })
            {
                Material material = assets.GetMaterial(name);
                Assert.IsNotNull(material, "缺少材质 " + name);
                if (material.HasProperty("_MainTex")) Assert.IsNotNull(material.mainTexture, "材质 " + name + " 应该带贴图");
                else if (material.HasProperty("_NoiseTex")) Assert.IsNotNull(material.GetTexture("_NoiseTex"), "材质 " + name + " 应该带噪声贴图");
            }
            foreach (PartyCatalog.NamedSprite item in assets.sprites) Assert.IsNotNull(item.sprite, "界面图片缺失：" + item.name);
            foreach (string name in new[] { "panel", "panel_light", "panel_banner", "bubble", "input", "button", "button_pressed", "button_green", "button_yellow", "button_red", "button_grey", "badge", "round", "bar_back", "bar_fill",
                         "icon_gear", "icon_sound", "icon_music", "icon_coin", "icon_ping", "icon_people", "icon_trophy", "icon_close", "icon_dash", "icon_grab", "app_icon" })
                Assert.IsNotNull(assets.GetSprite(name), "缺少界面图片 " + name);
            foreach (PartyCatalog.Sound sound in assets.sounds)
            {
                Assert.IsTrue(sound.clips != null && sound.clips.Length > 0, "声音缺失：" + sound.name);
                foreach (AudioClip clip in sound.clips) Assert.IsNotNull(clip, "声音文件缺失：" + sound.name);
            }
            foreach (string name in new[] { "music_lobby", "music_game", "music_results", "ambience", "belt", "chime", "scrape", "boing", "whoosh", "hover", "beep", "go", "coin", "thud", "step", "jump", "land", "hit", "spring", "grab", "click", "open", "close", "toast" })
                Assert.IsNotNull(assets.GetSound(name, 0), "缺少声音 " + name);
            foreach (string name in new[] { "music_lobby", "music_game", "music_results" })
                Assert.Greater(assets.GetSound(name, 0).length, 10f, name + " 应该是一段完整的音乐");
            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        [Timeout(90000)]
        public IEnumerator 表现先行_自己的角色画面领先但逻辑不变_音乐随阶段切换_镜头不钻地()
        {
            PartyGame game = null;
            yield return LoadGame(7882, g => game = g, "--bots", "3");
            var serverHashes = new Dictionary<int, ulong>();
            var clientHashes = new Dictionary<int, ulong>();
            game.Session.Server.Sync.OnLineFrame = (line, frame, world) => serverHashes[frame] = world.ComputeHash();

            // 用脚本模拟“玩家一直按着方向键绕圈走”，并打开表现先行
            float angle = 0f;
            game.LeadWithOverride = true;
            game.InputOverride = () =>
            {
                angle += Time.unscaledDeltaTime * 0.9f;
                return new PartyInput { X = (sbyte)(Mathf.Cos(angle) * 127f), Z = (sbyte)(Mathf.Sin(angle) * 127f) };
            };
            game.Login("领先测试", 4, 0);
            PartyClient client = game.LocalClient;
            client.Sync.OnFrameApplied += frame => clientHashes[frame] = client.Sync.World.ComputeHash();

            float end = Time.realtimeSinceStartup + 12f, maxLead = 0f, minCameraHeight = float.MaxValue, minDistance = float.MaxValue;
            bool sawLobbyMusic = false;
            while (Time.realtimeSinceStartup < end)
            {
                if (client.Sync.State == SyncClientState.Running)
                {
                    maxLead = Mathf.Max(maxLead, game.View.LocalLeadDistance);
                    minCameraHeight = Mathf.Min(minCameraHeight, game.View.Camera.transform.position.y);
                    if (game.View.TryGetActorPosition(client.PlayerId, out Vector3 me) && Time.realtimeSinceStartup > end - 6f)
                        minDistance = Mathf.Min(minDistance, Vector3.Distance(game.View.Camera.transform.position, me));
                    sawLobbyMusic |= game.View.Audio.CurrentTrack == "lobby" || game.View.Audio.CurrentTrack == "game";
                    // 中途转一下镜头、缩放一下，确认不影响同步
                    game.View.Rig.Orbit(0.2f, 0.02f, 0f);
                }
                yield return null;
            }

            Assert.AreEqual(SyncClientState.Running, client.Sync.State);
            Assert.Greater(maxLead, 0.1f, "按着方向键时，自己的角色在画面上应该领先逻辑位置一小段");
            Assert.LessOrEqual(maxLead, 0.61f, "领先量有上限（0.6 米）");
            Assert.Greater(minCameraHeight, 0.39f, "镜头不应该钻到地面以下（新规范离地不低于 0.4 米）");
            Assert.Greater(minDistance, 3f, "镜头不应该贴到角色脸上");
            Assert.IsTrue(sawLobbyMusic, "进主城后应该在放背景音乐");
            Assert.Greater(game.View.Audio.PlayedCount, 0, "应该播放过音效");

            int compared = 0;
            foreach (KeyValuePair<int, ulong> pair in clientHashes)
            {
                if (!serverHashes.TryGetValue(pair.Key, out ulong expected)) continue;
                compared++;
                Assert.AreEqual(expected, pair.Value, "第 " + pair.Key + " 帧与服务端不一致");
            }
            Assert.Greater(compared, 200, "核对的帧数太少");
            Assert.AreEqual(0, game.Session.Server.Sync.DesyncCount, "表现先行、转镜头都不应该造成不一致");
            Debug.Log("[PlayMode] 表现先行：画面最多领先 " + maxLead.ToString("0.00") + " 米，核对 " + compared + " 帧全部一致，镜头最低 " + minCameraHeight.ToString("0.0") + " 米、最近 " + minDistance.ToString("0.0") + " 米");

            Object.Destroy(game.gameObject);
            yield return null;
        }

        [UnityTest]
        [Timeout(90000)]
        public IEnumerator 界面_登录按钮可被射线命中并点击登录()
        {
            PartyGame game = null;
            yield return LoadGame(7888, g => game = g, "--fast-rounds");

            float splashDeadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < splashDeadline && GameObject.Find("m_go_Splash") != null)
                yield return null;
            Assert.IsNull(GameObject.Find("m_go_Splash"), "启动遮罩应在 1.4 秒后淡出销毁");

            GameObject btnObj = GameObject.Find("m_btn_Enter");
            Assert.IsNotNull(btnObj, "应找到登录进入按钮 m_btn_Enter");
            Assert.IsNotNull(EventSystem.current, "场景里应有激活的 EventSystem");

            Canvas canvas = btnObj.GetComponentInParent<Canvas>();
            Assert.IsNotNull(canvas, "登录按钮应位于 Canvas 下");
            Assert.IsNotNull(btnObj.GetComponentInParent<GraphicRaycaster>(), "LoginUI 必须有 GraphicRaycaster 才能接收鼠标与触控点击");

            var btnRect = (RectTransform)btnObj.transform;
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, btnRect.TransformPoint(btnRect.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = screenPos };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, results);

            Assert.IsNotEmpty(results, "EventSystem.RaycastAll 在进入按钮中心位置应命中结果");
            GameObject topHit = results[0].gameObject;
            Assert.IsTrue(topHit == btnObj || topHit.transform.IsChildOf(btnObj.transform),
                "射线命中的最顶层对象应为 m_btn_Enter 或其子节点，实际为：" + topHit.name);

            ExecuteEvents.Execute(btnObj, pointer, ExecuteEvents.pointerClickHandler);
            yield return null;
            Assert.IsNotNull(game.LocalClient, "通过指针点击 m_btn_Enter 应成功触发登录并进入小岛");

            Object.Destroy(game.gameObject);
            yield return null;
        }
    }

    /// <summary>打磨阶段测试：相机方向换算、设置读写（纯逻辑，不用进场景）。</summary>
    public class PartyPolishTests
    {
        [Test]
        public void 相机_按键方向按镜头朝向换算成世界方向()
        {
            sbyte x, z;
            PartyCameraRig.InputToWorld(0, 127, 0f, out x, out z);
            Assert.AreEqual(0, x); Assert.AreEqual(127, z, "镜头朝北时，按 W 是往北走");
            PartyCameraRig.InputToWorld(0, 127, 90f, out x, out z);
            Assert.AreEqual(127, x); Assert.AreEqual(0, z, "镜头朝东时，按 W 是往东走");
            PartyCameraRig.InputToWorld(127, 0, 90f, out x, out z);
            Assert.AreEqual(0, x); Assert.AreEqual(-127, z, "镜头朝东时，按 D 是往南走");
            PartyCameraRig.InputToWorld(0, 127, 180f, out x, out z);
            Assert.AreEqual(0, x); Assert.AreEqual(-127, z, "镜头朝南时，按 W 是往南走");
            PartyCameraRig.InputToWorld(0, 0, 37f, out x, out z);
            Assert.AreEqual(0, x); Assert.AreEqual(0, z, "不按键就不动");
            for (int yaw = -180; yaw <= 180; yaw += 15)
            {
                PartyCameraRig.InputToWorld(127, 127, yaw, out x, out z);
                Assert.LessOrEqual(Mathf.Abs(x), 127); Assert.LessOrEqual(Mathf.Abs(z), 127);
                PartyCameraRig.InputToWorld(0, 127, yaw, out x, out z);
                Assert.AreEqual(127f, Mathf.Sqrt(x * x + z * z), 1.5f, "换算不应该改变力度（" + yaw + " 度）");
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Assert.AreEqual(forward.x * 127f, x, 1.5f); Assert.AreEqual(forward.z * 127f, z, 1.5f, "按 W 应该等于镜头的前方");
            }
        }

        [Test]
        public void 相机_旋转缩放有上下限()
        {
            string prefix = PartySettings.Prefix;
            PartySettings.Prefix = "PartyIslandTE.Test.";
            PartySettings.ResetToDefaults();
            var rig = new PartyCameraRig();
            rig.Orbit(0f, 1000f, 0f);
            Assert.AreEqual(PartyCameraRig.MinPitch, rig.Pitch, "俯角有下限");
            rig.Orbit(0f, -1000f, 0f);
            Assert.AreEqual(PartyCameraRig.MaxPitch, rig.Pitch, "俯角有上限");
            rig.Orbit(0f, 0f, 100f);
            Assert.AreEqual(PartyCameraRig.MinDistance, rig.Distance, "拉近有限度");
            rig.Orbit(0f, 0f, -100f);
            Assert.AreEqual(PartyCameraRig.MaxDistance, rig.Distance, "拉远有限度");
            float before = rig.Yaw;
            rig.Orbit(10f, 0f, 0f);
            Assert.AreNotEqual(before, rig.Yaw, "水平拖动应该转视角");
            Assert.That(rig.Yaw, Is.InRange(-180f, 180f));
            PartySettings.InvertY = true;
            float pitch = rig.Pitch;
            rig.Orbit(0f, -2f, 0f);
            Assert.Less(rig.Pitch, pitch, "反向后同样的拖动方向相反");
            PartySettings.ResetToDefaults();
            PartySettings.Prefix = prefix;
        }

        [Test]
        public void 相机_仰视镜頭焦点抬高且不钻地面()
        {
            var rig = new PartyCameraRig { Pitch = PartyCameraRig.MinPitch, Yaw = 0f, Distance = 14.5f };
            var camGo = new GameObject("PartyTestCam");
            Camera cam = camGo.AddComponent<Camera>();
            try
            {
                rig.Snap(new Vector3(0f, 0f, 0f));
                for (int i = 0; i < 60; i++)
                    rig.Update(cam, new Vector3(0f, 0f, 0f), true, 1f / 30f, (from, dir, wanted) => wanted);
                Assert.GreaterOrEqual(cam.transform.position.y, PartyCameraRig.MinHeightAboveGround - 0.001f,
                    "仰视时镜头不能钻进地面，实际高度 " + cam.transform.position.y);
                Assert.Less(cam.transform.position.y, 3f, "仰视时镜头应该压低贴地，实际高度 " + cam.transform.position.y);
                Vector3 lookDir = cam.transform.forward;
                Assert.Greater(lookDir.y, 0.05f, "仰视时视线应该朝上，实际 forward.y=" + lookDir.y);
            }
            finally
            {
                Object.DestroyImmediate(camGo);
            }
        }

        [Test]
        public void 设置_保存后重新读取还在_非法值被限制()
        {
            string prefix = PartySettings.Prefix;
            PartySettings.Prefix = "PartyIslandTE.Test.";
            try
            {
                PartySettings.DeleteSaved();
                PartySettings.Load();
                Assert.AreEqual(0.6f, PartySettings.MusicVolume, 0.001f, "没存过时是默认值");
                Assert.IsTrue(PartySettings.Shake);

                PartySettings.MusicVolume = 0.25f;
                PartySettings.SfxVolume = 0.4f;
                PartySettings.CameraSensitivity = 1.7f;
                PartySettings.InvertY = true;
                PartySettings.Shake = false;
                PartySettings.Quality = 0;
                PartySettings.PlayerName = "测试名字";
                PartySettings.ColorIndex = 6;
                PartySettings.LookIndex = 3;
                PartySettings.Save();
                PartySettings.ResetToDefaults();
                Assert.AreEqual(0.6f, PartySettings.MusicVolume, 0.001f);
                PartySettings.Load();
                Assert.AreEqual(0.25f, PartySettings.MusicVolume, 0.001f);
                Assert.AreEqual(0.4f, PartySettings.SfxVolume, 0.001f);
                Assert.AreEqual(1.7f, PartySettings.CameraSensitivity, 0.001f);
                Assert.IsTrue(PartySettings.InvertY);
                Assert.IsFalse(PartySettings.Shake);
                Assert.AreEqual(0, PartySettings.Quality);
                Assert.AreEqual("测试名字", PartySettings.PlayerName);
                Assert.AreEqual(6, PartySettings.ColorIndex);
                Assert.AreEqual(3, PartySettings.LookIndex);

                PlayerPrefs.SetFloat(PartySettings.Prefix + "music", 9f);
                PlayerPrefs.SetFloat(PartySettings.Prefix + "sensitivity", -3f);
                PlayerPrefs.SetInt(PartySettings.Prefix + "quality", 77);
                PlayerPrefs.SetInt(PartySettings.Prefix + "color", 99);
                PartySettings.Load();
                Assert.AreEqual(1f, PartySettings.MusicVolume, 0.001f, "音量最大是 1");
                Assert.AreEqual(0.3f, PartySettings.CameraSensitivity, 0.001f, "灵敏度有下限");
                Assert.AreEqual(2, PartySettings.Quality);
                Assert.AreEqual(7, PartySettings.ColorIndex);
            }
            finally
            {
                PartySettings.DeleteSaved();
                PartySettings.Prefix = prefix;
                PartySettings.Load();
            }
        }
    }
}
