using LobbySync.Demo.PartyIsland;
using TEngine;
using UnityEngine;

// 事件接口必须放在 GameLogic 命名空间：GameEvent 源生成器把 *_Gen 代码固定生成到 GameLogic 里。
namespace GameLogic
{
    /// <summary>网络层事件：聊天、有人进出、入场被拒、连接状态变化。界面通过 AddUIEvent 监听。</summary>
    [EventInterface(EEventGroup.GroupLogic)]
    public interface INetEvent
    {
        /// <summary>收到一条聊天：发送者 id、显示名、内容、玩家主色序号。</summary>
        void OnChatReceived(int fromId, string name, string text, int colorIndex);

        /// <summary>有玩家加入小岛。</summary>
        void OnPlayerJoined(string name);

        /// <summary>有玩家离开小岛。</summary>
        void OnPlayerLeft();

        /// <summary>入场被拒（满员、版本不一致、顶号等）。reason 是已经翻译好的提示文案。</summary>
        void OnJoinRejected(string reason);

        /// <summary>断线遮罩显隐：message 为空表示恢复。</summary>
        void OnConnectionOverlay(string message);
    }

    /// <summary>设置事件：玩家改了本地设置（音量、画质、镜头等）。</summary>
    [EventInterface(EEventGroup.GroupLogic)]
    public interface ISettingsEvent
    {
        void OnSettingsChanged();
    }
}
