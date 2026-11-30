using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LobbySync.WebSockets
{
    /// <summary>
    /// WebSocket 服务端传输层。只用 TcpListener，自己做 RFC 6455 的握手和帧编解码，
    /// 所以不需要 HttpListener 的 URL 保留（管理员权限），也不依赖任何第三方库。
    ///
    /// 约定：一条业务消息 = 一个二进制消息（允许对方分片发来，这边总是整帧发出）。
    /// 文本帧只当作心跳，内容被忽略。
    ///
    /// 线程模型：接受连接、握手、收帧、发帧都在线程池的异步任务里；
    /// 对外和 KCP 实现一样——所有回调只在 Tick() 里触发，Send/Disconnect/Tick 都从主线程调用。
    ///
    /// 断开语义（和进程内假网络一致）：对方断开、超时、协议错误会触发 OnDisconnected；
    /// 自己调 Disconnect(连接号) 不会再回调，之后这个连接号的数据也不再上报。
    /// </summary>
    public sealed class WebSocketServerTransport : IServerTransport
    {
        const string AcceptGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
        const byte EvConnected = 1, EvData = 2, EvDisconnected = 3;
        static readonly byte[] HeartbeatFrame = { 0x80 | WsWire.OpText, 1, WsWire.HeartbeatByte };
        static readonly byte[] Empty = new byte[0];

        struct Event
        {
            public byte Kind;
            public int Id;
            public byte[] Data;
        }

        sealed class Connection
        {
            public int Id;
            public TcpClient Tcp;
            public NetworkStream Stream;
            public readonly Queue<byte[]> SendQueue = new Queue<byte[]>();
            public readonly SemaphoreSlim SendSignal = new SemaphoreSlim(0);
            public long PendingBytes;
            public bool CloseQueued;
            public int Closed;
            /// <summary>已经开始关闭：不再上报数据，只等把剩下的发完。</summary>
            public volatile bool Closing;
            /// <summary>是服务端自己要断的：不回调 OnDisconnected。</summary>
            public volatile bool Silent;
            public long LastReceiveMs;
            public long LastHeartbeatMs;
        }

        /// <summary>带缓冲的读取器：握手读多了的字节留给后面的帧解析。</summary>
        sealed class Reader
        {
            readonly Stream stream;
            readonly byte[] buffer = new byte[8192];
            int start, end;

            public Reader(Stream stream) { this.stream = stream; }

            /// <summary>读到空行为止，返回请求头文本；太长或对方关闭返回 null。</summary>
            public async Task<string> ReadHttpHeaderAsync()
            {
                while (true)
                {
                    for (int i = start; i + 3 < end; i++)
                    {
                        if (buffer[i] != '\r' || buffer[i + 1] != '\n' || buffer[i + 2] != '\r' || buffer[i + 3] != '\n') continue;
                        string text = Encoding.ASCII.GetString(buffer, start, i - start);
                        start = i + 4;
                        return text;
                    }
                    if (end == buffer.Length) return null;
                    int n = await stream.ReadAsync(buffer, end, buffer.Length - end).ConfigureAwait(false);
                    if (n <= 0) return null;
                    end += n;
                }
            }

            public async Task ReadExactAsync(byte[] target, int offset, int count)
            {
                while (count > 0)
                {
                    if (start < end)
                    {
                        int n = Math.Min(count, end - start);
                        Buffer.BlockCopy(buffer, start, target, offset, n);
                        start += n;
                        offset += n;
                        count -= n;
                    }
                    else if (count >= buffer.Length)
                    {
                        int n = await stream.ReadAsync(target, offset, count).ConfigureAwait(false);
                        if (n <= 0) throw new EndOfStreamException();
                        offset += n;
                        count -= n;
                    }
                    else
                    {
                        start = 0;
                        end = 0;
                        int n = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                        if (n <= 0) throw new EndOfStreamException();
                        end = n;
                    }
                }
            }

            /// <summary>把对方剩下的数据读掉直到对方关闭（关闭阶段用，避免直接关套接字导致对方收不到最后几条）。</summary>
            public async Task DrainAsync()
            {
                while (true)
                {
                    int n = await stream.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false);
                    if (n <= 0) return;
                }
            }
        }

        sealed class ProtocolException : Exception
        {
            public readonly ushort Code;
            public ProtocolException(ushort code, string message) : base(message) { Code = code; }
        }

        readonly WebSocketTransportConfig config;
        readonly ConcurrentQueue<Event> events = new ConcurrentQueue<Event>();
        readonly ConcurrentDictionary<int, Connection> connections = new ConcurrentDictionary<int, Connection>();
        readonly ConcurrentDictionary<TcpClient, bool> handshaking = new ConcurrentDictionary<TcpClient, bool>();
        /// <summary>主线程已经通知过上层、还没断开的连接号。只在 Tick/Disconnect/Stop 里访问。</summary>
        readonly HashSet<int> live = new HashSet<int>();
        TcpListener listener;
        int nextConnectionId;
        /// <summary>每次 Start 加一，旧一轮遗留的任务据此作废。</summary>
        volatile int generation;
        long lastHousekeepingMs;

        public WebSocketServerTransport(WebSocketTransportConfig config = null)
        {
            this.config = config ?? new WebSocketTransportConfig();
        }

        public Action<int> OnConnected { get; set; }
        public Action<int, ArraySegment<byte>> OnData { get; set; }
        public Action<int> OnDisconnected { get; set; }

        /// <summary>实际监听的端口（没启动时为 0）。</summary>
        public int Port { get; private set; }
        /// <summary>当前握手完成、还没断开的连接数（可在任意线程读）。</summary>
        public int ConnectionCount => connections.Count;

        public void Start(int port)
        {
            Stop();
            TcpListener created;
            if (config.BindAddress != null)
            {
                created = new TcpListener(IPAddress.Parse(config.BindAddress), port);
                created.Start();
            }
            else
            {
                try
                {
                    created = new TcpListener(IPAddress.IPv6Any, port);
                    created.Server.DualMode = true;
                    created.Start();
                }
                catch (Exception e) when (!(e is SocketException se && se.SocketErrorCode == SocketError.AddressAlreadyInUse))
                {
                    // 系统不支持 IPv6 或双栈：退回只听 IPv4
                    created = new TcpListener(IPAddress.Any, port);
                    created.Start();
                }
            }
            listener = created;
            Port = ((IPEndPoint)created.LocalEndpoint).Port;
            int gen = ++generation;
            Task.Run(() => AcceptLoop(created, gen));
        }

        public void Stop()
        {
            generation++;
            TcpListener old = listener;
            listener = null;
            Port = 0;
            if (old != null)
            {
                try { old.Stop(); } catch (Exception) { }
            }
            foreach (KeyValuePair<TcpClient, bool> pair in handshaking) CloseTcp(pair.Key);
            foreach (KeyValuePair<int, Connection> pair in connections)
            {
                pair.Value.Silent = true;
                Close(pair.Value);
            }
            live.Clear();
            while (events.TryDequeue(out Event _)) { }
        }

        public void Send(int connectionId, ArraySegment<byte> data)
        {
            if (!connections.TryGetValue(connectionId, out Connection c) || c.Closing) return;
            if (data.Count > config.MaxMessageBytes)
            {
                SyncLog.Warn("[LobbySync] WebSocket 连接 " + connectionId + " 要发送的消息 " + data.Count + " 字节，超过上限，已丢弃");
                return;
            }
            Enqueue(c, BuildFrame(WsWire.OpBinary, data), false);
        }

        public void Disconnect(int connectionId)
        {
            live.Remove(connectionId);
            if (!connections.TryGetValue(connectionId, out Connection c)) return;
            c.Silent = true;
            BeginClose(c, 1000);
        }

        public void Tick()
        {
            while (events.TryDequeue(out Event e))
            {
                switch (e.Kind)
                {
                    case EvConnected:
                        live.Add(e.Id);
                        OnConnected?.Invoke(e.Id);
                        break;
                    case EvData:
                        if (live.Contains(e.Id)) OnData?.Invoke(e.Id, new ArraySegment<byte>(e.Data));
                        break;
                    case EvDisconnected:
                        if (live.Remove(e.Id)) OnDisconnected?.Invoke(e.Id);
                        break;
                }
            }

            long now = WsClock.NowMs;
            if (now - lastHousekeepingMs < 100) return;
            lastHousekeepingMs = now;
            foreach (KeyValuePair<int, Connection> pair in connections)
            {
                Connection c = pair.Value;
                if (c.Closing) continue;
                if (config.TimeoutMs > 0 && now - Volatile.Read(ref c.LastReceiveMs) > config.TimeoutMs)
                {
                    SyncLog.Warn("[LobbySync] WebSocket 连接 " + c.Id + " 超过 " + config.TimeoutMs + " ms 没有任何数据，断开");
                    Close(c);
                    continue;
                }
                if (config.HeartbeatIntervalMs > 0 && now - c.LastHeartbeatMs >= config.HeartbeatIntervalMs)
                {
                    c.LastHeartbeatMs = now;
                    Enqueue(c, HeartbeatFrame, false);
                }
            }
        }

        // ---- 后台：接受连接、握手 ------------------------------------------

        async Task AcceptLoop(TcpListener source, int gen)
        {
            while (gen == generation)
            {
                TcpClient tcp;
                try
                {
                    tcp = await source.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    if (gen != generation) return;
                    await Task.Delay(50).ConfigureAwait(false);
                    continue;
                }
                Task ignored = RunConnection(tcp, gen);
            }
        }

        async Task RunConnection(TcpClient tcp, int gen)
        {
            Connection c = null;
            try
            {
                handshaking[tcp] = true;
                if (gen != generation) return;
                tcp.NoDelay = config.NoDelay;
                NetworkStream stream = tcp.GetStream();
                var reader = new Reader(stream);

                // 握手超时用“到点关套接字”实现，不依赖读操作是否支持取消
                bool accepted;
                using (var timeout = new CancellationTokenSource())
                using (timeout.Token.Register(() => CloseTcp(tcp)))
                {
                    timeout.CancelAfter(config.ConnectTimeoutMs);
                    accepted = await Handshake(reader, stream).ConfigureAwait(false);
                }
                if (!accepted || gen != generation) return;

                c = new Connection { Id = Interlocked.Increment(ref nextConnectionId), Tcp = tcp, Stream = stream };
                long now = WsClock.NowMs;
                c.LastReceiveMs = now;
                c.LastHeartbeatMs = now;
                connections[c.Id] = c;
                handshaking.TryRemove(tcp, out bool _);
                events.Enqueue(new Event { Kind = EvConnected, Id = c.Id });
                if (gen != generation)
                {
                    // 握手期间服务端被停掉了
                    c.Silent = true;
                    return;
                }
                Task pump = SendPump(c);
                await ReceiveLoop(c, reader).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // 对方断开、套接字被关：统一在 finally 里收尾
            }
            finally
            {
                handshaking.TryRemove(tcp, out bool _);
                if (c != null) Close(c);
                else CloseTcp(tcp);
            }
        }

        async Task<bool> Handshake(Reader reader, NetworkStream stream)
        {
            string header = await reader.ReadHttpHeaderAsync().ConfigureAwait(false);
            if (header == null) return false;
            string[] lines = header.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] request = lines[0].Split(' ');
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0) continue;
                fields[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
            }
            fields.TryGetValue("Upgrade", out string upgrade);
            fields.TryGetValue("Connection", out string connection);
            fields.TryGetValue("Sec-WebSocket-Key", out string key);
            fields.TryGetValue("Sec-WebSocket-Version", out string version);
            fields.TryGetValue("Origin", out string origin);

            string refuse = null;
            if (request.Length < 3 || request[0] != "GET" || string.IsNullOrEmpty(key) ||
                upgrade == null || upgrade.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) < 0 ||
                connection == null || connection.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) < 0)
                refuse = "HTTP/1.1 400 Bad Request\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";
            else if (version != "13")
                refuse = "HTTP/1.1 426 Upgrade Required\r\nSec-WebSocket-Version: 13\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";
            else if (config.AllowedOrigins != null && origin != null && Array.IndexOf(config.AllowedOrigins, origin) < 0)
                refuse = "HTTP/1.1 403 Forbidden\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";

            if (refuse != null)
            {
                byte[] bytes = Encoding.ASCII.GetBytes(refuse);
                await stream.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                return false;
            }

            string accept;
            using (SHA1 sha = SHA1.Create())
                accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + AcceptGuid)));
            byte[] response = Encoding.ASCII.GetBytes(
                "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            await stream.WriteAsync(response, 0, response.Length).ConfigureAwait(false);
            return true;
        }

        // ---- 后台：收帧 ----------------------------------------------------

        async Task ReceiveLoop(Connection c, Reader reader)
        {
            var head = new byte[8];
            var mask = new byte[4];
            List<byte[]> fragments = null;
            int fragmentBytes = 0;
            bool inMessage = false, isText = false;
            try
            {
                while (true)
                {
                    if (c.Closing)
                    {
                        await reader.DrainAsync().ConfigureAwait(false);
                        return;
                    }
                    await reader.ReadExactAsync(head, 0, 2).ConfigureAwait(false);
                    bool fin = (head[0] & 0x80) != 0;
                    int opcode = head[0] & 0x0F;
                    bool masked = (head[1] & 0x80) != 0;
                    long length = head[1] & 0x7F;
                    if ((head[0] & 0x70) != 0) throw new ProtocolException(1002, "不支持扩展位");
                    if (!masked) throw new ProtocolException(1002, "客户端的帧必须带掩码");
                    if (length == 126)
                    {
                        await reader.ReadExactAsync(head, 0, 2).ConfigureAwait(false);
                        length = (head[0] << 8) | head[1];
                    }
                    else if (length == 127)
                    {
                        await reader.ReadExactAsync(head, 0, 8).ConfigureAwait(false);
                        length = 0;
                        for (int i = 0; i < 8; i++) length = (length << 8) | head[i];
                        if (length < 0) throw new ProtocolException(1002, "长度非法");
                    }
                    await reader.ReadExactAsync(mask, 0, 4).ConfigureAwait(false);

                    bool control = opcode >= 8;
                    if (control)
                    {
                        if (!fin || length > 125) throw new ProtocolException(1002, "控制帧不合法");
                    }
                    else
                    {
                        if (opcode == WsWire.OpContinuation)
                        {
                            if (!inMessage) throw new ProtocolException(1002, "多余的后续帧");
                        }
                        else if (opcode == WsWire.OpBinary || opcode == WsWire.OpText)
                        {
                            if (inMessage) throw new ProtocolException(1002, "上一条消息还没结束");
                            inMessage = true;
                            isText = opcode == WsWire.OpText;
                            fragments = null;
                            fragmentBytes = 0;
                        }
                        else throw new ProtocolException(1002, "未知的帧类型 " + opcode);
                        if (isText && fragmentBytes + length > 125) throw new ProtocolException(1003, "只接受二进制消息");
                        if (fragmentBytes + length > config.MaxMessageBytes) throw new ProtocolException(1009, "消息超过 " + config.MaxMessageBytes + " 字节");
                    }

                    byte[] payload = length == 0 ? Empty : new byte[length];
                    if (length > 0)
                    {
                        await reader.ReadExactAsync(payload, 0, (int)length).ConfigureAwait(false);
                        for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];
                    }
                    Volatile.Write(ref c.LastReceiveMs, WsClock.NowMs);

                    if (control)
                    {
                        if (opcode == WsWire.OpClose)
                        {
                            ushort code = payload.Length >= 2 ? (ushort)((payload[0] << 8) | payload[1]) : (ushort)1000;
                            BeginClose(c, code);
                        }
                        else if (opcode == WsWire.OpPing) Enqueue(c, BuildFrame(WsWire.OpPong, new ArraySegment<byte>(payload)), false);
                        else if (opcode != WsWire.OpPong) throw new ProtocolException(1002, "未知的控制帧 " + opcode);
                        continue;
                    }

                    if (!fin)
                    {
                        if (fragments == null) fragments = new List<byte[]>();
                        fragments.Add(payload);
                        fragmentBytes += payload.Length;
                        continue;
                    }
                    inMessage = false;
                    if (isText) continue; // 文本帧只是心跳
                    byte[] message = payload;
                    if (fragments != null)
                    {
                        message = new byte[fragmentBytes + payload.Length];
                        int at = 0;
                        foreach (byte[] part in fragments)
                        {
                            Buffer.BlockCopy(part, 0, message, at, part.Length);
                            at += part.Length;
                        }
                        Buffer.BlockCopy(payload, 0, message, at, payload.Length);
                        fragments = null;
                        fragmentBytes = 0;
                    }
                    events.Enqueue(new Event { Kind = EvData, Id = c.Id, Data = message });
                }
            }
            catch (ProtocolException e)
            {
                SyncLog.Warn("[LobbySync] WebSocket 连接 " + c.Id + " 协议错误（" + e.Code + "）：" + e.Message);
                BeginClose(c, e.Code);
                await reader.DrainAsync().ConfigureAwait(false);
            }
        }

        // ---- 发送 ----------------------------------------------------------

        static byte[] BuildFrame(int opcode, ArraySegment<byte> payload)
        {
            int n = payload.Count;
            int head = n < 126 ? 2 : n <= 0xFFFF ? 4 : 10;
            var frame = new byte[head + n];
            frame[0] = (byte)(0x80 | opcode);
            if (n < 126) frame[1] = (byte)n;
            else if (n <= 0xFFFF)
            {
                frame[1] = 126;
                frame[2] = (byte)(n >> 8);
                frame[3] = (byte)n;
            }
            else
            {
                frame[1] = 127;
                frame[6] = (byte)(n >> 24);
                frame[7] = (byte)(n >> 16);
                frame[8] = (byte)(n >> 8);
                frame[9] = (byte)n;
            }
            if (n > 0) Buffer.BlockCopy(payload.Array, payload.Offset, frame, head, n);
            return frame;
        }

        void Enqueue(Connection c, byte[] frame, bool closeAfter)
        {
            bool overflow;
            lock (c.SendQueue)
            {
                if (c.CloseQueued) return;
                c.SendQueue.Enqueue(frame);
                c.PendingBytes += frame.Length;
                if (closeAfter) c.CloseQueued = true;
                overflow = c.PendingBytes > config.MaxPendingSendBytes;
            }
            if (overflow)
            {
                SyncLog.Warn("[LobbySync] WebSocket 连接 " + c.Id + " 待发送数据超过上限（对方收得太慢），断开");
                Close(c);
                return;
            }
            c.SendSignal.Release();
        }

        async Task SendPump(Connection c)
        {
            try
            {
                while (true)
                {
                    await c.SendSignal.WaitAsync().ConfigureAwait(false);
                    if (c.Closed != 0) return;
                    while (true)
                    {
                        byte[] frame;
                        bool last;
                        lock (c.SendQueue)
                        {
                            if (c.SendQueue.Count == 0) break;
                            frame = c.SendQueue.Dequeue();
                            c.PendingBytes -= frame.Length;
                            last = c.CloseQueued && c.SendQueue.Count == 0;
                        }
                        await c.Stream.WriteAsync(frame, 0, frame.Length).ConfigureAwait(false);
                        if (!last) continue;
                        // 关闭帧已发出：只关发送方向，等对方读完再彻底关（收帧任务读到对方关闭，或超时定时器到点）
                        try { c.Tcp.Client.Shutdown(SocketShutdown.Send); } catch (Exception) { }
                        return;
                    }
                }
            }
            catch (Exception)
            {
                Close(c);
            }
        }

        /// <summary>有序关闭：排在已有待发消息之后发一个关闭帧，发完再关。</summary>
        void BeginClose(Connection c, ushort code)
        {
            if (c.Closing) return;
            c.Closing = true;
            var payload = new[] { (byte)(code >> 8), (byte)code };
            Enqueue(c, BuildFrame(WsWire.OpClose, new ArraySegment<byte>(payload)), true);
            Task.Delay(config.CloseFlushMs).ContinueWith(_ => Close(c));
        }

        void Close(Connection c)
        {
            if (Interlocked.Exchange(ref c.Closed, 1) != 0) return;
            c.Closing = true;
            connections.TryRemove(c.Id, out Connection _);
            CloseTcp(c.Tcp);
            c.SendSignal.Release();
            if (!c.Silent) events.Enqueue(new Event { Kind = EvDisconnected, Id = c.Id });
        }

        static void CloseTcp(TcpClient tcp)
        {
            try { tcp.Close(); } catch (Exception) { }
        }
    }
}
