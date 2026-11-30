using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace LobbySync.WebSockets
{
    /// <summary>
    /// WebSocket 客户端传输层，基于 .NET 自带的 ClientWebSocket（独立包、编辑器、服务器机器人都能用；
    /// 浏览器里用 WebGLWebSocketClientTransport）。
    ///
    /// 一条业务消息 = 一个二进制消息。收到的文本帧是服务端的心跳，只用来刷新“最近收到数据”的时间。
    ///
    /// 线程模型：连接、收、发都在线程池的异步任务里；所有回调只在 Tick() 里触发，
    /// Connect/Send/Disconnect/Tick 都从主线程调用。
    ///
    /// 断开语义（和进程内假网络一致）：连接失败、对方断开、超时会触发 OnDisconnected；
    /// 自己调 Disconnect() 不回调。Disconnect() 之前 Send 的消息会尽量发完再关。
    /// </summary>
    public sealed class WebSocketClientTransport : IClientTransport
    {
        const byte EvConnected = 1, EvData = 2, EvDisconnected = 3;
        static readonly byte[] Empty = new byte[0];

        sealed class Session
        {
            public ClientWebSocket Socket;
            public readonly CancellationTokenSource Cancel = new CancellationTokenSource();
            public readonly Queue<byte[]> SendQueue = new Queue<byte[]>();
            public readonly SemaphoreSlim SendSignal = new SemaphoreSlim(0);
            public long PendingBytes;
            public bool CloseQueued;
            public int Closed;
            public volatile bool Open;
            public volatile bool Silent;
            public long LastReceiveMs;
        }

        struct Event
        {
            public byte Kind;
            public Session Session;
            public byte[] Data;
        }

        readonly WebSocketTransportConfig config;
        readonly ConcurrentQueue<Event> events = new ConcurrentQueue<Event>();
        Session current;

        public WebSocketClientTransport(WebSocketTransportConfig config = null)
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
            if (host.IndexOf(':') >= 0 && host[0] != '[') host = "[" + host + "]"; // IPv6 字面量
            var session = new Session { Socket = new ClientWebSocket() };
            current = session;
            Uri uri;
            try
            {
                uri = new Uri((config.UseTls ? "wss://" : "ws://") + host + ":" + port + path);
                if (config.HeartbeatIntervalMs > 0)
                    session.Socket.Options.KeepAliveInterval = TimeSpan.FromMilliseconds(config.HeartbeatIntervalMs);
            }
            catch (Exception e)
            {
                SyncLog.Warn("[LobbySync] WebSocket 地址不合法：" + e.Message);
                Kill(session);
                return;
            }
            Task.Run(() => Run(session, uri));
        }

        public void Send(ArraySegment<byte> data)
        {
            Session session = current;
            if (session == null || !IsConnected) return;
            if (data.Count > config.MaxMessageBytes)
            {
                SyncLog.Warn("[LobbySync] WebSocket 要发送的消息 " + data.Count + " 字节，超过上限，已丢弃");
                return;
            }
            byte[] copy = data.Count == 0 ? Empty : new byte[data.Count];
            if (data.Count > 0) Buffer.BlockCopy(data.Array, data.Offset, copy, 0, data.Count);
            bool overflow;
            lock (session.SendQueue)
            {
                if (session.CloseQueued) return;
                session.SendQueue.Enqueue(copy);
                session.PendingBytes += copy.Length;
                overflow = session.PendingBytes > config.MaxPendingSendBytes;
            }
            if (overflow)
            {
                SyncLog.Warn("[LobbySync] WebSocket 待发送数据超过上限，断开");
                Kill(session);
                return;
            }
            session.SendSignal.Release();
        }

        public void Disconnect()
        {
            Session session = current;
            if (session == null) return;
            current = null;
            IsConnected = false;
            session.Silent = true;
            if (!session.Open)
            {
                Kill(session); // 还在连接中：直接取消
                return;
            }
            lock (session.SendQueue) session.CloseQueued = true;
            session.SendSignal.Release();
            Task.Delay(config.CloseFlushMs).ContinueWith(_ => Kill(session));
        }

        /// <summary>模拟网络突然断开：不发关闭帧直接掐断。本端会收到 OnDisconnected，服务端要靠读失败或超时发现。</summary>
        public void SimulateDrop()
        {
            Session session = current;
            if (session != null) Kill(session);
        }

        public void Tick()
        {
            while (events.TryDequeue(out Event e))
            {
                if (e.Session != current) continue; // 旧连接遗留的事件
                switch (e.Kind)
                {
                    case EvConnected:
                        IsConnected = true;
                        OnConnected?.Invoke();
                        break;
                    case EvData:
                        if (IsConnected) OnData?.Invoke(new ArraySegment<byte>(e.Data));
                        break;
                    case EvDisconnected:
                        current = null;
                        IsConnected = false;
                        OnDisconnected?.Invoke();
                        break;
                }
            }

            Session session = current;
            if (session != null && IsConnected && config.TimeoutMs > 0 &&
                WsClock.NowMs - Volatile.Read(ref session.LastReceiveMs) > config.TimeoutMs)
            {
                SyncLog.Warn("[LobbySync] WebSocket 超过 " + config.TimeoutMs + " ms 没有收到服务端任何数据，断开");
                Kill(session); // 断线事件下一次 Tick 送达
            }
        }

        // ---- 后台 ----------------------------------------------------------

        async Task Run(Session session, Uri uri)
        {
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(session.Cancel.Token))
                {
                    timeout.CancelAfter(config.ConnectTimeoutMs);
                    await session.Socket.ConnectAsync(uri, timeout.Token).ConfigureAwait(false);
                }
                Volatile.Write(ref session.LastReceiveMs, WsClock.NowMs);
                events.Enqueue(new Event { Kind = EvConnected, Session = session });
                session.Open = true;
                Task pump = SendPump(session);

                var buffer = new byte[16384];
                byte[] partial = null;
                int partialBytes = 0;
                bool tooBig = false;
                while (true)
                {
                    WebSocketReceiveResult result = await session.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), session.Cancel.Token).ConfigureAwait(false);
                    Volatile.Write(ref session.LastReceiveMs, WsClock.NowMs);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    if (result.MessageType == WebSocketMessageType.Text) continue; // 心跳
                    if (partial == null && result.EndOfMessage)
                    {
                        byte[] whole = result.Count == 0 ? Empty : new byte[result.Count];
                        Buffer.BlockCopy(buffer, 0, whole, 0, result.Count);
                        events.Enqueue(new Event { Kind = EvData, Session = session, Data = whole });
                        continue;
                    }
                    if (partialBytes + result.Count > config.MaxMessageBytes) tooBig = true;
                    if (tooBig) break;
                    if (partial == null) partial = new byte[Math.Max(buffer.Length * 4, result.Count)];
                    if (partialBytes + result.Count > partial.Length) Array.Resize(ref partial, Math.Max(partial.Length * 2, partialBytes + result.Count));
                    Buffer.BlockCopy(buffer, 0, partial, partialBytes, result.Count);
                    partialBytes += result.Count;
                    if (!result.EndOfMessage) continue;
                    var message = new byte[partialBytes];
                    Buffer.BlockCopy(partial, 0, message, 0, partialBytes);
                    partial = null;
                    partialBytes = 0;
                    events.Enqueue(new Event { Kind = EvData, Session = session, Data = message });
                }
                if (tooBig) SyncLog.Warn("[LobbySync] WebSocket 收到的消息超过 " + config.MaxMessageBytes + " 字节，断开");
            }
            catch (Exception e)
            {
                if (session.Closed == 0 && !session.Silent)
                    SyncLog.Info("[LobbySync] WebSocket 连接结束：" + e.GetType().Name + " " + e.Message);
            }
            finally
            {
                Kill(session);
            }
        }

        async Task SendPump(Session session)
        {
            try
            {
                while (true)
                {
                    await session.SendSignal.WaitAsync().ConfigureAwait(false);
                    if (session.Closed != 0) return;
                    while (true)
                    {
                        byte[] message;
                        lock (session.SendQueue)
                        {
                            if (session.SendQueue.Count == 0) break;
                            message = session.SendQueue.Dequeue();
                            session.PendingBytes -= message.Length;
                        }
                        await session.Socket.SendAsync(new ArraySegment<byte>(message), WebSocketMessageType.Binary, true, session.Cancel.Token).ConfigureAwait(false);
                    }
                    bool close;
                    lock (session.SendQueue) close = session.CloseQueued && session.SendQueue.Count == 0;
                    if (!close) continue;
                    // 发关闭帧；服务端回关闭帧后收循环结束，或者 CloseFlushMs 定时器到点强制结束
                    await session.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", session.Cancel.Token).ConfigureAwait(false);
                    return;
                }
            }
            catch (Exception)
            {
                Kill(session);
            }
        }

        void Kill(Session session)
        {
            if (Interlocked.Exchange(ref session.Closed, 1) != 0) return;
            try { session.Cancel.Cancel(); } catch (Exception) { }
            try { session.Socket.Abort(); } catch (Exception) { }
            try { session.Socket.Dispose(); } catch (Exception) { }
            session.SendSignal.Release();
            if (!session.Silent) events.Enqueue(new Event { Kind = EvDisconnected, Session = session });
        }
    }
}
