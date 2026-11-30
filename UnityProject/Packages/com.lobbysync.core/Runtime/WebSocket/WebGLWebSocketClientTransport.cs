// 【未验证】本文件只在 WebGL 打包里参与编译（UNITY_WEBGL && !UNITY_EDITOR），
// 写这份代码的那一轮没有条件运行 Unity/浏览器，所以它既没有被编译过，也没有被运行过。
// 合入后第一次打 WebGL 包时请按 README 的“WebGL 首次验证清单”逐项检查。
// 配套的浏览器端脚本：Plugins/WebGL/LobbySyncWebSocket.jslib。
#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;

namespace LobbySync.WebSockets
{
    /// <summary>
    /// 浏览器里的 WebSocket 客户端传输层：通过 jslib 调浏览器自带的 WebSocket。
    /// 浏览器没有线程，jslib 把“已连接 / 收到消息 / 已关闭”按顺序排队，这里在 Tick() 里轮询取出，
    /// 所以对上层的用法和 WebSocketClientTransport 完全一样。
    /// 心跳由 jslib 用定时器发（内容为 "h" 的文本帧），超时在这里判断。
    /// </summary>
    public sealed class WebGLWebSocketClientTransport : IClientTransport
    {
        const int EvNone = 0, EvOpen = 1, EvMessage = 2, EvClose = 3;

        [DllImport("__Internal")] static extern int LobbySyncWS_Create(string url, int heartbeatMs);
        [DllImport("__Internal")] static extern int LobbySyncWS_Send(int id, byte[] data, int length);
        [DllImport("__Internal")] static extern int LobbySyncWS_NextEvent(int id);
        [DllImport("__Internal")] static extern int LobbySyncWS_NextSize(int id);
        [DllImport("__Internal")] static extern int LobbySyncWS_PopEvent(int id, byte[] buffer, int capacity);
        [DllImport("__Internal")] static extern int LobbySyncWS_IdleMs(int id);
        [DllImport("__Internal")] static extern void LobbySyncWS_Close(int id);

        readonly WebSocketTransportConfig config;
        byte[] receiveBuffer = new byte[16384];
        byte[] sendBuffer = new byte[4096];
        int socket; // 0 表示没有连接；jslib 的编号从 1 开始

        public WebGLWebSocketClientTransport(WebSocketTransportConfig config = null)
        {
            this.config = config ?? new WebSocketTransportConfig();
        }

        public Action OnConnected { get; set; }
        public Action<ArraySegment<byte>> OnData { get; set; }
        public Action OnDisconnected { get; set; }
        public bool IsConnected { get; private set; }

        public void Connect(string host, int port)
        {
            Disconnect();
            string path = string.IsNullOrEmpty(config.Path) ? "/" : config.Path;
            if (path[0] != '/') path = "/" + path;
            if (host.IndexOf(':') >= 0 && host[0] != '[') host = "[" + host + "]";
            socket = LobbySyncWS_Create((config.UseTls ? "wss://" : "ws://") + host + ":" + port + path, config.HeartbeatIntervalMs);
        }

        public void Send(ArraySegment<byte> data)
        {
            if (socket == 0 || !IsConnected) return;
            if (data.Count > config.MaxMessageBytes)
            {
                SyncLog.Warn("[LobbySync] WebSocket 要发送的消息 " + data.Count + " 字节，超过上限，已丢弃");
                return;
            }
            byte[] source = data.Array;
            if (data.Offset != 0 || source == null)
            {
                if (sendBuffer.Length < data.Count) sendBuffer = new byte[Math.Max(data.Count, sendBuffer.Length * 2)];
                if (data.Count > 0) Buffer.BlockCopy(data.Array, data.Offset, sendBuffer, 0, data.Count);
                source = sendBuffer;
            }
            LobbySyncWS_Send(socket, source, data.Count);
        }

        public void Disconnect()
        {
            if (socket == 0) return;
            LobbySyncWS_Close(socket);
            socket = 0;
            IsConnected = false;
        }

        public void Tick()
        {
            while (socket != 0)
            {
                int kind = LobbySyncWS_NextEvent(socket);
                if (kind == EvNone) break;
                if (kind == EvMessage)
                {
                    int size = LobbySyncWS_NextSize(socket);
                    if (size > config.MaxMessageBytes)
                    {
                        SyncLog.Warn("[LobbySync] WebSocket 收到的消息超过 " + config.MaxMessageBytes + " 字节，断开");
                        Drop();
                        return;
                    }
                    if (receiveBuffer.Length < size) receiveBuffer = new byte[Math.Max(size, receiveBuffer.Length * 2)];
                    LobbySyncWS_PopEvent(socket, receiveBuffer, receiveBuffer.Length);
                    if (IsConnected) OnData?.Invoke(new ArraySegment<byte>(receiveBuffer, 0, size));
                }
                else
                {
                    LobbySyncWS_PopEvent(socket, receiveBuffer, 0);
                    if (kind == EvOpen)
                    {
                        IsConnected = true;
                        OnConnected?.Invoke();
                    }
                    else if (kind == EvClose)
                    {
                        Drop();
                        return;
                    }
                }
            }

            if (socket == 0) return;
            // jslib 记着最近一次“创建 / 连上 / 收到任何帧”距今多久：连接中用连接超时，连上后用静默超时
            int limit = IsConnected ? config.TimeoutMs : config.ConnectTimeoutMs;
            if (limit > 0 && LobbySyncWS_IdleMs(socket) > limit)
            {
                SyncLog.Warn("[LobbySync] WebSocket " + (IsConnected ? "超时没有收到服务端数据" : "连接超时") + "，断开");
                Drop();
            }
        }

        /// <summary>被动断开：释放浏览器端对象并通知上层。</summary>
        void Drop()
        {
            LobbySyncWS_Close(socket);
            socket = 0;
            IsConnected = false;
            OnDisconnected?.Invoke();
        }
    }
}
#endif
