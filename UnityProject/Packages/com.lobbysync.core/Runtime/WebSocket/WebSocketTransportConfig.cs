using System;
using System.Diagnostics;

namespace LobbySync.WebSockets
{
    /// <summary>WebSocket 传输层参数，服务端和客户端共用一份（各取所需）。</summary>
    [Serializable]
    public sealed class WebSocketTransportConfig
    {
        /// <summary>客户端请求的路径。服务端不校验路径。</summary>
        public string Path = "/";
        /// <summary>客户端是否用 wss://。本实现的服务端不做 TLS，要 wss 请在前面放反向代理。</summary>
        public bool UseTls = false;
        /// <summary>单条消息最大字节数，超过就断开（防止恶意大包）。</summary>
        public int MaxMessageBytes = 4 * 1024 * 1024;
        /// <summary>单个连接待发送数据的上限，超过说明对方收得太慢，断开。</summary>
        public int MaxPendingSendBytes = 32 * 1024 * 1024;
        /// <summary>心跳间隔。服务端发一个 1 字节的文本帧，客户端用 WebSocket 自带的保活帧。</summary>
        public int HeartbeatIntervalMs = 2000;
        /// <summary>这么久没收到对方任何帧就判定断线。0 表示不检测。</summary>
        public int TimeoutMs = 10000;
        /// <summary>客户端连接超时；服务端等握手请求的超时。</summary>
        public int ConnectTimeoutMs = 5000;
        /// <summary>主动断开时，最多等这么久把还没发完的消息和关闭帧发出去。</summary>
        public int CloseFlushMs = 1000;
        /// <summary>关闭 Nagle 合包（帧同步要低延迟）。只对服务端生效，.NET 的客户端默认就是关闭的。</summary>
        public bool NoDelay = true;
        /// <summary>服务端监听地址。null 表示所有网卡（IPv4 和 IPv6）。</summary>
        public string BindAddress = null;
        /// <summary>服务端：允许的网页来源（Origin 头）。null 表示不限制；没带 Origin 头的（非浏览器）客户端始终放行。</summary>
        public string[] AllowedOrigins = null;
    }

    static class WsClock
    {
        static readonly Stopwatch watch = Stopwatch.StartNew();
        public static long NowMs => watch.ElapsedMilliseconds;
    }

    static class WsWire
    {
        public const int OpContinuation = 0, OpText = 1, OpBinary = 2, OpClose = 8, OpPing = 9, OpPong = 10;
        /// <summary>传输层自己的心跳：一个内容为 "h" 的文本帧。业务消息只用二进制帧，所以不会混淆。</summary>
        public const byte HeartbeatByte = (byte)'h';
    }
}
