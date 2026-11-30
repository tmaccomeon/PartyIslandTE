using System;

namespace LobbySync
{
    /// <summary>
    /// 客户端传输层接口：可靠、有序、按消息收发。默认实现是 KCP（LobbySync.Kcp），
    /// 也可以换成 TCP、WebSocket 或任何你自己的实现。
    /// 回调都在 Tick() 里触发，所以整个框架是单线程的。
    /// </summary>
    public interface IClientTransport
    {
        Action OnConnected { get; set; }
        Action<ArraySegment<byte>> OnData { get; set; }
        Action OnDisconnected { get; set; }
        bool IsConnected { get; }
        void Connect(string host, int port);
        void Send(ArraySegment<byte> data);
        void Disconnect();
        void Tick();
    }

    /// <summary>服务端传输层接口，每个连接用一个 int 连接号区分。</summary>
    public interface IServerTransport
    {
        Action<int> OnConnected { get; set; }
        Action<int, ArraySegment<byte>> OnData { get; set; }
        Action<int> OnDisconnected { get; set; }
        void Start(int port);
        void Send(int connectionId, ArraySegment<byte> data);
        void Disconnect(int connectionId);
        void Tick();
        void Stop();
    }

    /// <summary>
    /// 可选能力：服务端传输层如果还能发“不保证送达”的小包，场景服会用它额外发带冗余的帧数据，
    /// 丢包时不用等重传，明显减少卡顿。不实现这个接口也能正常工作，只是弱网下更容易卡。
    /// </summary>
    public interface IUnreliableServerTransport
    {
        int UnreliableMaxBytes { get; }
        void SendUnreliable(int connectionId, ArraySegment<byte> data);
    }

    public static class SyncLog
    {
        public static Action<string> Info = _ => { };
        public static Action<string> Warn = _ => { };
    }
}
