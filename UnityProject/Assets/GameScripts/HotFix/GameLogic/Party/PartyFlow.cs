using Cysharp.Threading.Tasks;
using GameLogic;
using TEngine;
using UnityEngine;
using UnityEngine.UI;

namespace LobbySync.Demo.PartyIsland
{
    /// <summary>
    /// 加载窗口（System 层）：进小岛前预载资源时显示进度。
    /// </summary>
    [Window(UILayer.System, "PartyLoadingUI")]
    public class PartyLoadingUI : UIWindow
    {
        RectTransform _fill;
        Text _progress;

        protected override void ScriptGenerator()
        {
            PartyUIBuilder.ApplyRuntimeFont(rectTransform);
            _fill = (RectTransform)FindChild("m_img_Back/m_go_BarBack/m_img_BarFill");
            _progress = FindChildComponent<Text>("m_img_Back/m_text_Progress");
        }

        /// <summary>0~1。</summary>
        public void SetProgress(float t)
        {
            _fill.sizeDelta = new Vector2(560f * Mathf.Clamp01(t), 26f);
            _progress.text = Mathf.RoundToInt(t * 100f) + "%";
        }
    }

    /// <summary>进入小岛前的资源预载：PartyCatalog（连带的模型/贴图/音效依赖一起进来）。</summary>
    public sealed class FlowLoad : FsmState<PartyGame>
    {
        protected override void OnEnter(IFsm<PartyGame> fsm)
        {
            Load(fsm).Forget();
        }

        async UniTaskVoid Load(IFsm<PartyGame> fsm)
        {
            var loading = await GameModule.UI.ShowUIAsyncAwait<PartyLoadingUI>();
            loading.SetProgress(0.1f);
            PartyCatalog catalog = await GameModule.Resource.LoadAssetAsync<PartyCatalog>("PartyCatalog");
            loading.SetProgress(0.7f);
            if (catalog == null)
            {
                Log.Fatal("[PartyIsland] PartyCatalog 加载失败：请先用 PartyIslandBuilder 生成 AssetRaw/Configs/PartyCatalog.asset");
                GameModule.UI.CloseUI<PartyLoadingUI>();
                var overlay = await GameModule.UI.ShowUIAsyncAwait<OverlayUI>();
                overlay?.ShowOverlay("资源目录加载失败，请检查资源包是否完整");
                return;
            }
            PartyGame.SetCatalog(catalog);
            loading.SetProgress(1f);
            GameModule.UI.CloseUI<PartyLoadingUI>();
            ChangeState<FlowLogin>(fsm);
        }
    }

    /// <summary>登录界面：起会话（服务端 + 机器人）、造预览世界、开登录窗口。</summary>
    public sealed class FlowLogin : FsmState<PartyGame>
    {
        IFsm<PartyGame> _fsm;

        protected override void OnEnter(IFsm<PartyGame> fsm)
        {
            _fsm = fsm;
            if (!fsm.Owner.Initialized)
                fsm.Owner.BeginLogin(System.Environment.GetCommandLineArgs());
        }

        /// <summary>登录成功后由 PartyGame 调用，切到已登岛状态。</summary>
        public void GoIsland()
        {
            if (_fsm != null) ChangeState<FlowIsland>(_fsm);
        }
    }

    /// <summary>已登岛：正常游玩阶段。游戏循环由 PartyGame.Update 驱动。</summary>
    public sealed class FlowIsland : FsmState<PartyGame>
    {
        IFsm<PartyGame> _fsm;

        protected override void OnEnter(IFsm<PartyGame> fsm)
        {
            _fsm = fsm;
        }

        /// <summary>断线/连接超时退出房间时，切回登录状态。</summary>
        public void GoLogin()
        {
            if (_fsm != null) ChangeState<FlowLogin>(_fsm);
        }
    }
}
