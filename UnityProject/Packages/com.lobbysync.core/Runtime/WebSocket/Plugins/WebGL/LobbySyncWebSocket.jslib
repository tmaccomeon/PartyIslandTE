// 【未验证】LobbySync 的浏览器端 WebSocket 桥。写这份脚本的那一轮没有条件打 WebGL 包，
// 所以它没有在任何浏览器里运行过。配套的 C# 端：WebGLWebSocketClientTransport.cs。
//
// 约定：
//   - 业务消息只用二进制帧（ArrayBuffer），一条消息一帧；
//   - 文本帧是传输层心跳（内容 "h"），收到只刷新“最近有数据”的时间，不交给 C#；
//   - 浏览器事件（连上 / 收到消息 / 关闭）按到达顺序排队，C# 每帧轮询取走。
// 事件类型：1 = 已连接，2 = 收到消息，3 = 已关闭（含连接失败）。

var LibraryLobbySyncWS = {
  $LobbySyncWS: {
    next: 1,
    sockets: {}
  },

  // 创建并开始连接，返回编号（从 1 开始）。连接失败会排一个“已关闭”事件。
  LobbySyncWS_Create: function (urlPtr, heartbeatMs) {
    var url = UTF8ToString(urlPtr);
    var id = LobbySyncWS.next++;
    var entry = { ws: null, events: [], last: Date.now(), timer: 0, closed: false };
    LobbySyncWS.sockets[id] = entry;

    var pushClosed = function () {
      if (entry.timer) { clearInterval(entry.timer); entry.timer = 0; }
      if (entry.closed) return;
      entry.closed = true;
      entry.events.push({ kind: 3, data: null });
    };

    var ws;
    try {
      ws = new WebSocket(url);
    } catch (e) {
      // 例如 https 页面里连 ws://（混合内容）会直接抛异常
      console.warn('[LobbySync] WebSocket 创建失败: ' + e);
      pushClosed();
      return id;
    }
    ws.binaryType = 'arraybuffer';
    entry.ws = ws;

    ws.onopen = function () {
      entry.last = Date.now();
      entry.events.push({ kind: 1, data: null });
      if (heartbeatMs > 0) {
        entry.timer = setInterval(function () {
          if (ws.readyState === 1) ws.send('h');
        }, heartbeatMs);
      }
    };
    ws.onmessage = function (e) {
      entry.last = Date.now();
      if (e.data instanceof ArrayBuffer) entry.events.push({ kind: 2, data: new Uint8Array(e.data) });
    };
    ws.onerror = function () { /* 之后一定会触发 onclose，在那里统一处理 */ };
    ws.onclose = pushClosed;
    return id;
  },

  // 发送一条二进制消息。成功返回 1，连接不可用返回 0。
  LobbySyncWS_Send: function (id, dataPtr, length) {
    var entry = LobbySyncWS.sockets[id];
    if (!entry || !entry.ws || entry.ws.readyState !== 1) return 0;
    // 必须拷贝一份：HEAPU8 是 Unity 堆的视图，堆扩容后会失效；开了线程时也不能直接发共享内存的视图
    entry.ws.send(HEAPU8.slice(dataPtr, dataPtr + length));
    return 1;
  },

  // 队首事件的类型，没有事件返回 0（不出队）。
  LobbySyncWS_NextEvent: function (id) {
    var entry = LobbySyncWS.sockets[id];
    if (!entry || entry.events.length === 0) return 0;
    return entry.events[0].kind;
  },

  // 队首事件带的数据长度（只有“收到消息”有数据）。
  LobbySyncWS_NextSize: function (id) {
    var entry = LobbySyncWS.sockets[id];
    if (!entry || entry.events.length === 0 || !entry.events[0].data) return 0;
    return entry.events[0].data.length;
  },

  // 把队首事件的数据拷进 C# 给的缓冲区并出队。返回拷贝的字节数；缓冲区不够时返回 -1 且不出队。
  LobbySyncWS_PopEvent: function (id, bufferPtr, capacity) {
    var entry = LobbySyncWS.sockets[id];
    if (!entry || entry.events.length === 0) return 0;
    var data = entry.events[0].data;
    if (data && data.length > capacity) return -1;
    entry.events.shift();
    if (!data) return 0;
    HEAPU8.set(data, bufferPtr);
    return data.length;
  },

  // 距离最近一次“创建 / 连上 / 收到任何帧”过了多少毫秒，C# 用它判断连接超时和静默超时。
  LobbySyncWS_IdleMs: function (id) {
    var entry = LobbySyncWS.sockets[id];
    if (!entry) return 0;
    return Date.now() - entry.last;
  },

  // 关闭并释放。之后这个编号作废。
  LobbySyncWS_Close: function (id) {
    var entry = LobbySyncWS.sockets[id];
    if (!entry) return;
    delete LobbySyncWS.sockets[id];
    if (entry.timer) { clearInterval(entry.timer); entry.timer = 0; }
    if (entry.ws) {
      entry.ws.onopen = entry.ws.onmessage = entry.ws.onerror = entry.ws.onclose = null;
      try { entry.ws.close(1000); } catch (e) { }
    }
  }
};

autoAddDeps(LibraryLobbySyncWS, '$LobbySyncWS');
mergeInto(LibraryManager.library, LibraryLobbySyncWS);
