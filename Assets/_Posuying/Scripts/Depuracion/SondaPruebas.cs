using System.IO;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// Herramienta de pruebas de red. NO hace nada en una partida normal: solo se
// activa si el juego se arranca con argumentos en la linea de comandos.
//
//   -autohost            crea una partida local (127.0.0.1) nada mas arrancar
//   -autocliente         se une a esa partida local
//   -sala                con -autohost: no saltarse la sala de espera
//   -autolisto           el invitado (local u online) marca LISTO al entrar en la sala
//   -salira <segundos>   con -autocliente: salir de la partida (por las buenas) y cerrar el juego
//   -codigo <CODIGO>     se une a una partida ONLINE por su codigo (por Relay, como un jugador normal)
//   -online <fichero>    crea una partida ONLINE privada y escribe su codigo en el fichero
//   -empezar             el anfitrion empieza solo cuando ya hay dos jugadores
//   -region <region>     con -online: servidor de Relay que se usa (p. ej. us-central1)
//   -sonda <fichero>     escribe dos veces por segundo lo que ESTA maquina ve de
//                        los demas jugadores: animacion, manos, pasos y disparos
//
// Sirve para comprobar el multijugador con dos copias del juego en el mismo PC
// sin tener que jugar con las dos a la vez: una se arranca con estos argumentos
// y deja escrito lo que ve.
public class SondaPruebas : MonoBehaviour
{
    public static int PasosOidos;      // los suma PasosRemotos
    public static int DisparosOidos;   // los suma NetworkPlayer

    private string _fichero;
    private bool _autoHost, _autoCliente, _arrancado;
    private string _codigo, _online;
    private float _siguiente;
    private float _proximoListo, _empiezaEn;
    private float _saleEn = -1f, _conectadoDesde = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Arrancar()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        bool host = System.Array.IndexOf(args, "-autohost") >= 0;
        bool cliente = System.Array.IndexOf(args, "-autocliente") >= 0;
        int i = System.Array.IndexOf(args, "-sonda");
        string fichero = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;

        int k = System.Array.IndexOf(args, "-codigo");
        string codigo = k >= 0 && k + 1 < args.Length ? args[k + 1] : null;

        int o = System.Array.IndexOf(args, "-online");
        string online = o >= 0 && o + 1 < args.Length ? args[o + 1] : null;
        int g = System.Array.IndexOf(args, "-region");
        if (g >= 0 && g + 1 < args.Length) OnlineSession.RegionForzada = args[g + 1];

        if (!host && !cliente && fichero == null && codigo == null && online == null) return;   // partida normal: nada

        var go = new GameObject("SondaPruebas");
        DontDestroyOnLoad(go);
        var sonda = go.AddComponent<SondaPruebas>();
        sonda._autoHost = host;
        sonda._autoCliente = cliente;
        sonda._fichero = fichero;
        sonda._codigo = codigo;
        sonda._online = online;
        Application.runInBackground = true;
        int j = System.Array.IndexOf(args, "-salira");
        if (j >= 0 && j + 1 < args.Length) float.TryParse(args[j + 1], out sonda._saleEn);
    }

    private void Cerrar() { Application.Quit(); }

    void Update()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        if (!_arrancado && Time.unscaledTime > 3f && _codigo != null)
        {
            _arrancado = true;
            var sesion = FindFirstObjectByType<OnlineSession>();
            if (sesion != null) sesion.JoinOnlineGame(_codigo);
        }

        if (_online != null && Time.unscaledTime > 3f)
        {
            var sesion = FindFirstObjectByType<OnlineSession>();
            if (!_arrancado && sesion != null)
            {
                _arrancado = true;
                sesion.CreateOnlineGame(new OnlineSession.GameConfig { name = "Prueba", isPrivate = true });
            }
            else if (sesion != null && !string.IsNullOrEmpty(sesion.JoinCode))
            {
                File.WriteAllText(_online, sesion.JoinCode);
                _online = null;
            }
        }

        if (!_arrancado && Time.unscaledTime > 3f && (_autoHost || _autoCliente))
        {
            _arrancado = true;
            var transporte = nm.GetComponent<UnityTransport>();
            if (transporte != null) transporte.SetConnectionData("127.0.0.1", 7777);
            if (_autoHost) nm.StartHost(); else nm.StartClient();
        }

        // Las pruebas automaticas van directas a la partida, sin pasar por la sala
        if (_autoHost && _arrancado && nm.IsServer && SalaEspera.Instance != null && !SalaEspera.EnJuego &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sala") < 0)
            SalaEspera.Instance.EmpezarAhora();

        if (nm.IsServer && NetworkPlayer.AllPlayers.Count >= 2 && SalaEspera.Instance != null && !SalaEspera.EnJuego &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-empezar") >= 0)
        {
            _empiezaEn += Time.unscaledDeltaTime;
            if (_empiezaEn > 5f) { _empiezaEn = 0f; SalaEspera.Instance.EmpezarAhora(); }
        }

        // Salida limpia tras un rato conectado, para probar que luego puede entrar otro
        if (_saleEn > 0f && nm.IsConnectedClient)
        {
            if (_conectadoDesde < 0f) _conectadoDesde = Time.unscaledTime;
            if (Time.unscaledTime - _conectadoDesde > _saleEn) { _saleEn = -1f; nm.Shutdown(); Invoke(nameof(Cerrar), 1.5f); }
        }

        if (!nm.IsServer && SalaEspera.Instance != null && SalaEspera.Instance.IsSpawned && !SalaEspera.EnJuego &&
            NetworkPlayer.LocalPlayer != null && !SalaEspera.Instance.LocalListo && Time.unscaledTime > _proximoListo &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autolisto") >= 0)
        {
            _proximoListo = Time.unscaledTime + 2f;
            SalaEspera.Instance.CambiarListo();
        }

        if (_fichero == null || Time.unscaledTime < _siguiente) return;
        _siguiente = Time.unscaledTime + 0.5f;

        var sb = new StringBuilder();
        sb.Append("t=").Append(Time.unscaledTime.ToString("0.0"))
          .Append(" servidor=").Append(nm.IsServer).Append(" conectado=").Append(nm.IsConnectedClient || nm.IsServer)
          .Append(" jugadores=").Append(NetworkPlayer.AllPlayers.Count)
          .Append(" pasosOidos=").Append(PasosOidos).Append(" disparosOidos=").Append(DisparosOidos);

        var sala = SalaEspera.Instance;
        var yo = NetworkPlayer.LocalPlayer;
        if (sala != null && sala.IsSpawned)
            sb.Append(" | sala fase=").Append(sala.FaseActual).Append(" visible=").Append(sala.Visible)
              .Append(" esperandoPermiso=").Append(sala.EsperandoPermiso).Append(" listo=").Append(sala.LocalListo);
        sb.Append(" tengoPersonaje=").Append(yo != null);
        if (yo != null) sb.Append(" miPos=").Append(yo.transform.position.ToString("0.0"));
        sb.Append('\n');

        foreach (var p in NetworkPlayer.AllPlayers)
        {
            if (p == null || p.IsOwner) continue;

            var anim = p.GetComponent<Animator>();
            var cam = p.GetComponentInChildren<Camera>(true);

            // Lo que se dibuja de sus manos de primera persona (deberia ser 0)
            int manos = 0;
            if (cam != null)
                foreach (var r in cam.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled) manos++;

            sb.Append("  remoto ").Append(p.OwnerClientId)
              .Append(" pos=").Append(p.transform.position.ToString("0.0"))
              .Append(" MoveX=").Append(anim.GetFloat("MoveX").ToString("0.00"))
              .Append(" MoveZ=").Append(anim.GetFloat("MoveZ").ToString("0.00"))
              .Append(" IsAiming=").Append(anim.GetBool("IsAiming"))
              .Append(" Crouch=").Append(anim.GetBool("Crouch"))
              .Append(" estado=").Append(anim.GetCurrentAnimatorStateInfo(0).shortNameHash)
              .Append(" manosVisibles=").Append(manos).Append('\n');
        }

        try { File.AppendAllText(_fichero, sb.ToString()); } catch (System.Exception) { }
    }
}
