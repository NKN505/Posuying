using System;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#endif

// La conexion (WebSocket) por la que ChatTwitch lee el chat. Solo mueve texto: lo que
// significa lo sabe ChatTwitch. En PC y movil va en otro hilo; en el navegador, con
// Plugins/WebGL/ChatTwitch.jslib. Todos los metodos se llaman desde el hilo del juego.
public class CableTwitch
{
    public enum Fase { Abriendo = 0, Abierto = 1, Cerrado = 2 }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void PosuyingWsAbrir(string url);
    [DllImport("__Internal")] private static extern int PosuyingWsEstado();
    [DllImport("__Internal")] private static extern void PosuyingWsEnviar(string texto);
    [DllImport("__Internal")] private static extern string PosuyingWsLeer();
    [DllImport("__Internal")] private static extern void PosuyingWsCerrar();

    public CableTwitch(string url) { PosuyingWsAbrir(url); }
    public Fase Estado => (Fase)PosuyingWsEstado();
    public string Error => "";
    public void Enviar(string texto) => PosuyingWsEnviar(texto);
    public bool Leer(out string texto) { texto = PosuyingWsLeer(); return !string.IsNullOrEmpty(texto); }
    public void Cerrar() => PosuyingWsCerrar();
#else
    private readonly ClientWebSocket _ws = new ClientWebSocket();
    private readonly CancellationTokenSource _corte = new CancellationTokenSource();
    private readonly ConcurrentQueue<string> _llegan = new ConcurrentQueue<string>();
    private Task _ultimo = Task.CompletedTask;   // el ultimo envio pedido (solo desde el hilo principal)
    private volatile int _estado;
    private volatile string _error = "";

    public CableTwitch(string url) { Task.Run(() => Escuchar(new Uri(url))); }

    public Fase Estado => (Fase)_estado;
    public string Error => _error;
    public bool Leer(out string texto) => _llegan.TryDequeue(out texto);

    public void Enviar(string texto)
    {
        if (_estado != 1) return;
        var anterior = _ultimo;
        _ultimo = Task.Run(async () =>
        {
            try
            {
                await anterior;   // en el orden en que se piden, y uno cada vez
                await _ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(texto)), WebSocketMessageType.Text, true, _corte.Token);
            }
            catch (Exception) { }   // si se ha cortado, lo nota Escuchar
        });
    }

    public void Cerrar()
    {
        _estado = 2;
        _corte.Cancel();
        _ws.Abort();
    }

    private async Task Escuchar(Uri url)
    {
        try
        {
            using (var plazo = CancellationTokenSource.CreateLinkedTokenSource(_corte.Token))
            {
                plazo.CancelAfter(12000);
                await _ws.ConnectAsync(url, plazo.Token);
            }
            if (_corte.IsCancellationRequested) return;
            _estado = 1;

            var trozo = new byte[16384];
            var entero = new MemoryStream();
            while (true)
            {
                var r = await _ws.ReceiveAsync(new ArraySegment<byte>(trozo), _corte.Token);
                if (r.MessageType == WebSocketMessageType.Close) break;
                entero.Write(trozo, 0, r.Count);
                if (!r.EndOfMessage) continue;
                if (_llegan.Count < 5000) _llegan.Enqueue(Encoding.UTF8.GetString(entero.GetBuffer(), 0, (int)entero.Length));
                entero.SetLength(0);
            }
        }
        catch (Exception e) { _error = e.GetType().Name + ": " + e.Message; }
        finally { _estado = 2; _ws.Dispose(); }
    }
#endif
}
