// Posuying: conexion por WebSocket para leer el chat de Twitch en el navegador (ver ChatTwitch.cs).
// En las demas plataformas lo hace ClientWebSocket, que en WebGL no existe.
var PosuyingWs = {
  $posuyingWs: { ws: null, llegan: [] },

  PosuyingWsAbrir: function (ptr) {
    var url = UTF8ToString(ptr);
    if (posuyingWs.ws) { posuyingWs.ws.onmessage = null; posuyingWs.ws.close(); }
    posuyingWs.llegan = [];
    try {
      var ws = new WebSocket(url);
      ws.onmessage = function (e) {
        if (typeof e.data !== "string") return;
        posuyingWs.llegan.push(e.data);
        if (posuyingWs.llegan.length > 2000) posuyingWs.llegan.shift();   // pestana en segundo plano
      };
      posuyingWs.ws = ws;
    } catch (err) { posuyingWs.ws = null; }
  },
  PosuyingWsAbrir__deps: ["$posuyingWs"],

  // 0 abriendo, 1 abierto, 2 cerrado
  PosuyingWsEstado: function () {
    if (!posuyingWs.ws) return 2;
    return posuyingWs.ws.readyState === 0 ? 0 : posuyingWs.ws.readyState === 1 ? 1 : 2;
  },
  PosuyingWsEstado__deps: ["$posuyingWs"],

  PosuyingWsEnviar: function (ptr) {
    if (posuyingWs.ws && posuyingWs.ws.readyState === 1) posuyingWs.ws.send(UTF8ToString(ptr));
  },
  PosuyingWsEnviar__deps: ["$posuyingWs"],

  // El siguiente mensaje, o vacio si no hay (Unity libera la memoria)
  PosuyingWsLeer: function () {
    var s = posuyingWs.llegan.length > 0 ? posuyingWs.llegan.shift() : "";
    var n = lengthBytesUTF8(s) + 1, p = _malloc(n);
    stringToUTF8(s, p, n);
    return p;
  },
  PosuyingWsLeer__deps: ["$posuyingWs"],

  PosuyingWsCerrar: function () {
    if (posuyingWs.ws) { posuyingWs.ws.onmessage = null; posuyingWs.ws.close(); }
    posuyingWs.ws = null;
    posuyingWs.llegan = [];
  },
  PosuyingWsCerrar__deps: ["$posuyingWs"]
};
mergeInto(LibraryManager.library, PosuyingWs);
