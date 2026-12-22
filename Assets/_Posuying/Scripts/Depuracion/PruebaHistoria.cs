using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

// Prueba automatica de la Historia con dos copias del juego. NO hace nada en una partida
// normal: solo con el argumento -pruebahistoria <fichero>, junto a los de SondaPruebas:
//
//   Posuying.exe -autohost    -sala -pruebahistoria anfitrion.txt
//   Posuying.exe -autocliente -pruebahistoria invitado.txt
//
// Cogen las llaves y tarjetas, abren una puerta de cada, hacen la mision de la bomba
// pasandosela de uno a otro, escapan, ven el final, vuelven al menu y empiezan otra
// partida. Cada copia apunta lo que ve, para comparar los dos ficheros.
public class PruebaHistoria : MonoBehaviour
{
    private const BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;

    private string _fichero;
    private int _errores;
    private bool _soyAnfitrion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Arrancar()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-pruebahistoria");
        if (i < 0 || i + 1 >= args.Length) return;
        ModoArcade.Elegido = false;
        var go = new GameObject("PruebaHistoria");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<PruebaHistoria>();
        p._fichero = args[i + 1];
        p._soyAnfitrion = System.Array.IndexOf(args, "-autohost") >= 0;
        Application.runInBackground = true;
        Application.logMessageReceived += p.AlRegistrar;
        p.StartCoroutine(p.Guion());
    }

    private void AlRegistrar(string texto, string traza, LogType tipo)
    {
        if (tipo != LogType.Exception && tipo != LogType.Error) return;
        if (++_errores <= 15) Apunta("ERROR " + texto + " @ " + traza.Split('\n')[0]);
    }

    private void Apunta(string s)
    {
        try { File.AppendAllText(_fichero, Time.unscaledTime.ToString("0.0") + " " + s + "\n"); } catch (System.Exception) { }
    }

    private void Foto(string n) => ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_fichero, null) + "_" + n + ".png");

    private static MisionBomba Mision => MisionBomba.Instance;
    private static PlayerController Yo => NetworkPlayer.LocalPlayer;
    private static bool Conectados => Yo != null && NetworkPlayer.AllPlayers.Count >= 2;

    private bool _bien;
    private IEnumerator Espera(string que, System.Func<bool> hasta, float segundos)
    {
        float fin = Time.unscaledTime + segundos;
        while (!hasta() && Time.unscaledTime < fin) yield return null;
        _bien = hasta();
        Apunta((_bien ? "ok " : "FALLO: no llega ") + que);
    }

    private static WaitForSecondsRealtime Pausa(float s) => new WaitForSecondsRealtime(s);

    private static void Ir(Vector3 p) => Yo.TeleportarA(p + Vector3.up * 0.2f, 0f);

    private static bool Cogida(NetworkBehaviour b) =>
        ((NetworkVariable<bool>)b.GetType().GetField("taken", Privado).GetValue(b)).Value;

    private static bool Abierta(NetworkBehaviour b) =>
        ((NetworkVariable<bool>)b.GetType().GetField("netAbierta", Privado).GetValue(b)).Value;

    private static ulong Portador() =>
        ((NetworkVariable<ulong>)typeof(MisionBomba).GetField("netPortador", Privado).GetValue(Mision)).Value;

    // Lo que tiene que ser igual en las dos maquinas, menos lo que lleva cada uno
    private string Estado()
    {
        var sb = new StringBuilder();
        sb.Append("fase=").Append(Mision.Fase).Append(" tercio=").Append(ProgresoTercios.Instance.TercioAlcanzado)
          .Append(" vidas=").Append(MatchManager.Instance.Lives)
          .Append(" portador=").Append(Portador() == ulong.MaxValue ? "nadie" : Portador().ToString())
          .Append(" caida=").Append(Mision.BombaCaida ? Mision.DondeCayo.ToString("0.0") : "no")
          .Append(" quedan=").Append(Mision.SegundosRestantes.ToString("0"))
          .Append(" enemigos=").Append(FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None).Length)
          .Append(" | yo: laLlevo=").Append(MisionBomba.LocalLlevaBomba)
          .Append(" enInventario=").Append(Yo.GetComponent<Inventory>().HasItem(Mision.itemBomba))
          .Append(" vida=").Append(Yo.GetHealth().ToString("0"));
        return sb.ToString();
    }

    private static PuntoBomba Punto(PuntoBomba.Tipo tipo)
    {
        foreach (var p in PuntoBomba.Todos) if (p != null && p.tipo == tipo) return p;
        return null;
    }

    private int _maxEnemigos; private float _proximaCuenta;
    private float _fpsDesde, _peor; private int _fpsFotogramas;
    void Update()
    {
        _fpsFotogramas++;
        _peor = Mathf.Max(_peor, Time.unscaledDeltaTime);
        if (Time.unscaledTime > _proximaCuenta)
        {
            _proximaCuenta = Time.unscaledTime + 1f;
            _maxEnemigos = Mathf.Max(_maxEnemigos, FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None).Length);
        }
        // Que nadie caiga a mitad de la prueba
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsServer && SalaEspera.EnJuego)
            foreach (var p in NetworkPlayer.AllPlayers) if (p != null && p.GetHealth() < p.GetMaxHealth()) p.SetHealth(p.GetMaxHealth());
    }
    private void EmpezarFps() { _fpsDesde = Time.unscaledTime; _fpsFotogramas = 0; _peor = 0f; }
    private string Fps() => " fps=" + (_fpsFotogramas / Mathf.Max(0.01f, Time.unscaledTime - _fpsDesde)).ToString("0") + " peorMs=" + (_peor * 1000f).ToString("0");

    private IEnumerator Guion()
    {
        yield return Espera("conexion de los dos", () => Conectados, 60f);
        if (!_bien) yield break;
        yield return Pausa(2f);
        if (_soyAnfitrion) SalaEspera.Instance.EmpezarAhora();
        yield return Espera("empieza la partida", () => SalaEspera.EnJuego, 30f);
        yield return Pausa(3f);
        Apunta("EMPIEZA " + Estado());
        Foto("1_empieza");
        EmpezarFps();

        yield return Objetos();
        yield return Puertas();
        yield return Bomba();
        if (_bien) yield return Final();
        Apunta("HECHO errores=" + _errores);
        yield return Pausa(_soyAnfitrion ? 4f : 1f);
        Application.Quit();
    }

    private static int Orden(Component a, Component b)
    {
        Vector3 p = a.transform.position, q = b.transform.position;
        int c = p.x.CompareTo(q.x);
        return c != 0 ? c : p.z.CompareTo(q.z);
    }

    // Se reparten las llaves y tarjetas: cada uno coge las suyas y los dos las ven desaparecer
    private IEnumerator Objetos()
    {
        var todos = new List<NetworkBehaviour>();
        todos.AddRange(FindObjectsByType<Key>(FindObjectsSortMode.None));
        todos.AddRange(FindObjectsByType<Tarjeta>(FindObjectsSortMode.None));
        todos.Sort(Orden);
        for (int i = _soyAnfitrion ? 0 : 1; i < todos.Count; i += 2)
        {
            Ir(todos[i].transform.position);
            float fin = Time.unscaledTime + 4f;
            while (!Cogida(todos[i]) && Time.unscaledTime < fin) yield return null;
            yield return Pausa(0.4f);
            var k = todos[i] as Key;
            var item = k != null ? CatalogoObjetosSoltados.ItemDeLlave(k.tipo) : CatalogoObjetosSoltados.ItemDeTarjeta(((Tarjeta)todos[i]).color);
            Apunta("COJO " + todos[i].name + " cogida=" + Cogida(todos[i]) + " enInventario=" + Yo.GetComponent<Inventory>().HasItem(item));
        }
        yield return Espera("llaves y tarjetas cogidas (" + todos.Count + ")", () => todos.TrueForAll(Cogida), 20f);
        yield return Pausa(1f);
    }

    // Cada uno se acerca a todas las que puede abrir; se cuenta cuantas ve abrirse
    private IEnumerator Puertas()
    {
        var puertas = new List<NetworkBehaviour>();
        puertas.AddRange(FindObjectsByType<Door>(FindObjectsSortMode.None));
        puertas.AddRange(FindObjectsByType<PuertaTarjeta>(FindObjectsSortMode.None));
        puertas.Sort(Orden);
        var vistas = new HashSet<NetworkBehaviour>();
        int mias = 0;
        for (int i = 0; i < puertas.Count; i++)
        {
            Vector3 centro = Centro(puertas[i]), lado = Vector3.forward;
            var conTarjeta = puertas[i] as PuertaTarjeta;
            if (conTarjeta != null) conTarjeta.Geometria(out centro, out lado);
            else
            {
                var hoja = ((Door)puertas[i]).hoja;
                if (hoja != null) { Vector3 a = centro - hoja.position; a.y = 0f; if (a.sqrMagnitude > 0.01f) lado = Vector3.Cross(Vector3.up, a.normalized); }
            }
            centro.y = puertas[i].transform.position.y;
            // Por los dos lados: las hay que solo se abren desde uno
            for (int l = 0; l < 2 && !vistas.Contains(puertas[i]); l++)
            {
                Ir(centro + lado.normalized * ((l == 0) == _soyAnfitrion ? 1f : -1f));
                float fin = Time.unscaledTime + 1f;
                while (!vistas.Contains(puertas[i]) && Time.unscaledTime < fin)
                {
                    foreach (var p in puertas) if (Abierta(p)) vistas.Add(p);
                    yield return null;
                }
            }
            if (vistas.Contains(puertas[i])) mias++;
            else Apunta("CERRADA " + puertas[i].name + " en " + puertas[i].transform.position.ToString("0"));
        }
        // El companero puede ir por detras
        float tope = Time.unscaledTime + 15f;
        while (mias < puertas.Count && Time.unscaledTime < tope)
        {
            foreach (var p in puertas) if (Abierta(p) && vistas.Add(p)) mias++;
            yield return null;
        }
        Apunta("PUERTAS abiertas " + vistas.Count + "/" + puertas.Count + " maxEnemigos=" + _maxEnemigos);
        // Que los dos hayan acabado antes de ir a por la bomba
        yield return Pausa(3f);
        _bien = true;
    }

    private static Vector3 Centro(Component c)
    {
        var rs = c.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return c.transform.position;
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b.center;
    }

    // La coge el anfitrion, la suelta, la recoge el invitado y la coloca el
    private IEnumerator Bomba()
    {
        Vector3 bomba = Punto(PuntoBomba.Tipo.Recoger).transform.position;
        var sitio = Punto(PuntoBomba.Tipo.Colocar);
        Vector3 aparte = bomba + new Vector3(4f, 0f, 0f);

        Ir(_soyAnfitrion ? bomba : aparte);
        yield return Espera("bomba cogida por el anfitrion", () => Mision.Fase == FaseBomba.LlevarBomba, 30f);
        if (!_bien) yield break;
        yield return Pausa(2f);
        Apunta("LLEVA " + Estado());
        if (!_soyAnfitrion) Yo.TeleportarA(aparte + Vector3.up * 0.2f, -90f);
        yield return Pausa(0.7f);
        Foto("2_lleva");
        yield return Pausa(1f);

        if (_soyAnfitrion) Mision.PedirSoltar();
        yield return Espera("bomba en el suelo", () => Mision.Fase == FaseBomba.BuscarBomba && Mision.BombaCaida, 10f);
        yield return Pausa(1.5f);
        Apunta("SUELTA " + Estado());
        if (!_soyAnfitrion) Ir(Mision.DondeCayo);
        yield return Espera("bomba cogida por el invitado", () => Mision.Fase == FaseBomba.LlevarBomba && Portador() != 0, 15f);
        if (!_bien) yield break;
        yield return Pausa(1.5f);
        Apunta("PASADA " + Estado());

        Ir(sitio.transform.position + (_soyAnfitrion ? new Vector3(2f, 0f, 0f) : Vector3.zero));
        yield return Pausa(2f);
        yield return Espera("tercer tercio", () => ProgresoTercios.Instance.TercioAlcanzado == 3, 5f);
        Apunta("EN EL SITIO " + Estado());
        // El que no la lleva tambien lo intenta: el servidor no debe hacerle caso
        if (_soyAnfitrion) Colocar();
        yield return Pausa(1f);
        Apunta("tras intentarlo quien no la lleva: fase=" + Mision.Fase);
        if (!_soyAnfitrion) Colocar();
        yield return Espera("bomba colocada", () => Mision.Fase == FaseBomba.Escapar, 10f);
        if (!_bien) yield break;
        yield return Pausa(3f);
        Apunta("COLOCADA " + Estado() + Fps());
        Foto("3_colocada");
        yield return Pausa(5f);
    }

    private static void Colocar() =>
        typeof(MisionBomba).GetMethod("PedirColocarServerRpc", Privado).Invoke(Mision, new object[] { default(ServerRpcParams) });

    private IEnumerator Final()
    {
        var salida = FindFirstObjectByType<DisparadorFinal>();
        Apunta("SALIDA " + Estado());
        // Sale el invitado; el anfitrion se va con el
        if (!_soyAnfitrion) Ir(salida.transform.position);
        yield return Espera("escena final", () => SceneManager.GetActiveScene().name == "Final", 15f);
        if (!_bien) yield break;
        yield return Pausa(3f);
        var escena = FindFirstObjectByType<EscenaFinal>();
        Foto("4_video");
        yield return Pausa(1f);
        typeof(EscenaFinal).GetMethod("AlAcabarElVideo", Privado).Invoke(escena, null);
        yield return Pausa(1f);
        var sb = new StringBuilder("RESULTADOS victoria=" + ResumenPartida.Victoria + " cursor=" + Cursor.lockState + " filas=" + ResumenPartida.Filas.Count);
        foreach (var f in ResumenPartida.Filas) sb.Append(" [bajas ").Append(f.bajas).Append(" caidas ").Append(f.caidas).Append(']');
        Apunta(sb.ToString());
        Foto("5_resultados");
        yield return Pausa(1f);
        typeof(EscenaFinal).GetMethod("VolverAlMenu", Privado).Invoke(escena, null);
        yield return Espera("menu", () => SceneManager.GetActiveScene().name != "Final" && NetworkManager.Singleton != null, 20f);
        yield return Pausa(4f);
        Apunta("MENU cursor=" + Cursor.lockState + " red=" + NetworkManager.Singleton.IsListening);
        Foto("6_menu");

        // Y se puede jugar otra sin cerrar el juego
        if (!_soyAnfitrion) yield return Pausa(4f);
        var nm = NetworkManager.Singleton;
        nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7777);
        if (_soyAnfitrion) nm.StartHost(); else nm.StartClient();
        yield return Espera("segunda partida, conexion", () => Conectados, 30f);
        if (!_bien) yield break;
        yield return Pausa(2f);
        if (_soyAnfitrion) SalaEspera.Instance.EmpezarAhora();
        yield return Espera("segunda partida empezada", () => SalaEspera.EnJuego, 20f);
        yield return Pausa(3f);
        int cogidas = 0;
        foreach (var k in FindObjectsByType<Key>(FindObjectsSortMode.None)) if (Cogida(k)) cogidas++;
        foreach (var t in FindObjectsByType<Tarjeta>(FindObjectsSortMode.None)) if (Cogida(t)) cogidas++;
        Apunta("OTRA VEZ " + Estado() + " llavesYaCogidas=" + cogidas);
        Foto("7_otra");
        yield return Pausa(2f);
    }
}
