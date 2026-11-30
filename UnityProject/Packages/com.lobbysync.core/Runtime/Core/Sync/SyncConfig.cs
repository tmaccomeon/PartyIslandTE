using System;

namespace LobbySync
{
    /// <summary>场景同步服务端配置。所有数值都可以改，框架里没有写死的常量。</summary>
    [Serializable]
    public sealed class SyncServerConfig
    {
        /// <summary>每秒逻辑帧数。</summary>
        public int TickRate = 30;
        /// <summary>单条分线最多容纳的玩家数，满了自动开新线。</summary>
        public int MaxPlayersPerLine = 40;
        /// <summary>最多开几条分线，全满后新玩家会被拒绝。</summary>
        public int MaxLines = 8;
        /// <summary>每隔多少帧核对一次各端的状态哈希；0 表示不核对。</summary>
        public int HashCheckInterval = 30;
        /// <summary>服务端保留最近多少帧，断线重连时帧号还在这个范围内就只补帧，不重发快照。</summary>
        public int HistoryFrames = 600;
        /// <summary>玩家掉线后角色在世界里保留多少秒，超时才算离开。</summary>
        public float ReconnectGraceSeconds = 20f;
        /// <summary>快照按多大的块拆开发送（字节）。</summary>
        public int SnapshotChunkBytes = 16384;
        /// <summary>单个输入允许的最大字节数，超过直接丢弃。</summary>
        public int MaxInputBytes = 64;
        /// <summary>一次更新里最多补跑多少帧（服务器卡顿后的追赶上限）。</summary>
        public int MaxTicksPerUpdate = 10;
        /// <summary>
        /// 冗余帧数：每帧额外用不可靠小包把最近这么多帧再发一遍（传输层支持时才生效）。
        /// 丢一两个包不用等重传，弱网下明显更流畅，代价是多一些流量。0 表示关闭。
        /// </summary>
        public int RedundantFrames = 3;
        /// <summary>没人的分线是否自动关闭。</summary>
        public bool CloseEmptyLines = true;
    }

    /// <summary>场景同步客户端配置。</summary>
    [Serializable]
    public sealed class SyncClientConfig
    {
        /// <summary>延迟缓冲：本地攒着不急着消费的帧数，用来抹平网络抖动。</summary>
        public int BufferFrames = 1;
        /// <summary>积压超过“缓冲 + 这个值”就开始加速追帧。</summary>
        public int CatchUpBacklog = 3;
        /// <summary>正常运行时一次更新最多追多少帧。</summary>
        public int MaxCatchUpStepsPerUpdate = 6;
        /// <summary>刚加入或重连恢复时一次更新最多追多少帧。</summary>
        public int RecoverStepsPerUpdate = 200;
        /// <summary>卡顿恢复后故意多等多少帧再继续（0.5 表示半帧），让本地节奏略晚于到帧节奏，避免反复卡顿。</summary>
        public float StallBackoffFrames = 0.5f;
        public bool AutoReconnect = true;
        public float ReconnectDelaySeconds = 1f;
        public float PingIntervalSeconds = 1f;
    }

    public enum SyncRejectReason : byte
    {
        BadTicket = 1,
        ServerFull = 2,
        VersionMismatch = 3,
        ReplacedByNewLogin = 4
    }

    static class SyncMsg
    {
        public const int ProtocolVersion = 1;

        public const byte Hello = 1;
        public const byte Input = 2;
        public const byte Hash = 3;
        public const byte Ping = 4;
        public const byte Leave = 5;

        public const byte Welcome = 10;
        public const byte SnapshotChunk = 11;
        public const byte Frames = 12;
        public const byte Reject = 13;
        public const byte Pong = 14;
        public const byte Desync = 15;
        public const byte FramesFast = 16;

        public const byte ModeSnapshot = 0;
        public const byte ModeResume = 1;
    }
}
