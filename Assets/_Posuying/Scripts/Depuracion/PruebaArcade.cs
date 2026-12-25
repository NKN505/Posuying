using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEngine;

// Prueba automatica del Arcade con dos copias del juego. NO hace nada en una partida
// normal: solo con el argumento -pruebaarcade <fichero>, junto a los de SondaPruebas:
//
//   Posuying.exe -autohost    -sala -pruebaarcade anfitrion.txt
//   Posuying.exe -autocliente -pruebaarcade invitado.txt
//
// Entre las dos cogen las llaves, abren la salida, pasan los tres niveles, ven el final
// y el invitado pulsa "Jugar otra vez". Cada una apunta lo que ve: comparando los dos
// ficheros se sabe si el mapa y los objetos son iguales en las dos.
public class PruebaArcade : MonoBehaviour
{
    private string _fichero;
    private int _errores;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Arrancar()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-pruebaarcade");
        if (i < 0 || i + 1 >= args.Length) return;
        ModoArcade.Elegido = true;
        var go = new GameObject("PruebaArcade");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<PruebaArcade>();
        p._fichero = args[i + 1];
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

    private static bool Servidor => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
    private static ModoArcade Modo => ModoArcade.Instance;
    private static MapaArcade Mapa => MapaArcade.Actual;
    private static bool Jugando => ModoArcade.Activo && SalaEspera.EnJuego && !ModoArcade.SinMapa;

    private bool _bien;
    private IEnumerator Espera(string que, System.Func<bool> hasta, float segundos)
    {
        float fin = Time.unscaledTime + segundos;
        while (!hasta() && Time.unscaledTime < fin) yield return null;
        _bien = hasta();
        if (!_bien) Apunta("FALLO: no llega " + que);
    }

    private static void Accionar() =>
        typeof(ModoArcade).GetMethod("AccionarServerRpc", BindingFlags.NonPublic | BindingFlags.Instance)
                          .Invoke(Modo, new object[] { default(ServerRpcParams) });

    private static bool Cogida(int k) =>
        (((NetworkVariable<int>)typeof(ModoArcade).GetField("netCogidas", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Modo)).Value & (1 << k)) != 0;

    private static void Ir(Vector3 p) => NetworkPlayer.LocalPlayer.TeleportarA(p + Vector3.up * 0.2f, 0f);

    private static float Reserva()
    {
        foreach (var a in NetworkPlayer.LocalPlayer.GetComponentsInChildren<Weapon>(true))
            if (a.Municion == TipoMunicion.Balas) return a.GetReserveAmmo();
        return -1f;
    }

    // Lo que tiene que ser igual en las dos maquinas
    private string Estado()
    {
        var plano = Mapa.Plano;
        int h = 17;
        foreach (var s in plano.solares)
        {
            string n = s.bloque != null ? s.bloque.name : "-";
            foreach (char c in n) h = h * 31 + c;
            h = h * 31 + s.giro; h = h * 31 + Mathf.RoundToInt(s.altura);
        }
        foreach (var l in plano.llaves) h = h * 31 + Mathf.RoundToInt(l.x * 10f) * 7 + Mathf.RoundToInt(l.z * 10f);
        if (plano.alijo != null) h = h * 31 + Mathf.RoundToInt(plano.alijo.Value.x * 10f) + Mathf.RoundToInt(plano.alijo.Value.z * 10f);
        int b = 0, c2 = 0, bo = 0;
        foreach (var o in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None))
            if (o.tipo == TipoSoltado.Municion) b++; else if (o.tipo == TipoSoltado.Cartuchos) c2++; else if (o.tipo == TipoSoltado.Botiquin) bo++;
        return "nivel=" + Modo.Nivel + " mapa=" + h.ToString("X8") + " balas=" + b + " cartuchos=" + c2 + " botiquines=" + bo +
               " enemigos=" + FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None).Length + " jugadores=" + NetworkPlayer.AllPlayers.Count +
               " reserva=" + Reserva() + " msMapa=" + Mapa.Milisegundos;
    }

    private float _fpsDesde; private int _fpsFotogramas; private float _peor;
    void Update()
    {
        _fpsFotogramas++;
        _peor = Mathf.Max(_peor, Time.unscaledDeltaTime);
        // Que nadie caiga a mitad de la prueba
        if (Servidor && Jugando)
            foreach (var p in NetworkPlayer.AllPlayers) if (p != null && p.GetHealth() < p.GetMaxHealth()) p.SetHealth(p.GetMaxHealth());
    }
    private void EmpezarFps() { _fpsDesde = Time.unscaledTime; _fpsFotogramas = 0; _peor = 0f; }
    private string Fps() => " fps=" + (_fpsFotogramas / Mathf.Max(0.01f, Time.unscaledTime - _fpsDesde)).ToString("0") + " peorMs=" + (_peor * 1000f).ToString("0");

    private void Foto(string n) => ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_fichero, null) + "_" + n + ".png");

    private IEnumerator Guion()
    {
        yield return Espera("conexion de los dos", () => NetworkPlayer.LocalPlayer != null && NetworkPlayer.AllPlayers.Count >= 2, 60f);
        if (!_bien) yield break;
        yield return new WaitForSecondsRealtime(2f);
        if (Servidor && SalaEspera.Instance != null) SalaEspera.Instance.EmpezarAhora();
        if (Servidor) Modo.resistirPorNivel = new[] { 12f, 12f, 12f };
        int yo = Servidor ? 0 : 1;

        for (int n = 1; n <= ModoArcade.Niveles; n++)
        {
            int nivel = n;
            yield return Espera("nivel " + n, () => Jugando && Modo.Nivel == nivel, 60f);
            if (!_bien) yield break;
            yield return new WaitForSecondsRealtime(3f);
            Apunta("EMPIEZA " + Estado());
            Foto("nivel" + n);
            EmpezarFps();

            if (n == 1) yield return Coger(yo);

            // Varios intentos: un especial que te agarra o un tiron del PC pueden estropear uno
            for (int k = yo; k < Mapa.Plano.llaves.Count; k += 2)
                for (int intento = 1; intento <= 6 && !Cogida(k); intento++)
                {
                    Vector3 llave = Mapa.AEscena(Mapa.Plano.llaves[k]);
                    Ir(llave);
                    yield return new WaitForSecondsRealtime(1f);
                    float lejos = Vector3.Distance(NetworkPlayer.LocalPlayer.transform.position, llave);
                    bool puede = NetworkPlayer.LocalPlayer.GetComponent<PlayerDownedState>().CanAct;
                    Accionar();
                    yield return new WaitForSecondsRealtime(0.7f);
                    if (!Cogida(k)) Apunta("llave " + k + ", intento " + intento + " en balde: a " + lejos.ToString("0.0") + " m, libre=" + puede);
                }
            yield return Espera("todas las llaves", () => Modo.LlavesCogidas >= Mapa.Plano.llaves.Count, 20f);
            Apunta("LLAVES " + Modo.LlavesCogidas + "/" + Mapa.Plano.llaves.Count);

            Vector3 puerta = Mapa.PuntoSalida + new Vector3(yo * 2f - 1f, 0f, 0f);
            Ir(puerta);
            yield return new WaitForSecondsRealtime(1.5f);
            // Una vez abre cada uno
            for (int intento = 1; intento <= 4 && yo == n % 2 && Modo.Nivel == nivel && Modo.FaseActual == ModoArcade.Fase.Llaves; intento++)
            {
                Ir(puerta);
                yield return new WaitForSecondsRealtime(0.8f);
                Accionar();
                yield return new WaitForSecondsRealtime(0.7f);
            }
            yield return Espera("resistir", () => Modo.FaseActual != ModoArcade.Fase.Llaves || Modo.Nivel != nivel, 8f);
            float tope = Time.unscaledTime + 30f;
            while (Modo.Nivel == nivel && !MatchManager.Victoria && Time.unscaledTime < tope)
            {
                if (Vector3.Distance(NetworkPlayer.LocalPlayer.transform.position, puerta) > 5f) Ir(puerta);
                yield return new WaitForSecondsRealtime(0.5f);
            }
            Apunta("SALE del nivel " + n + Fps());
        }

        yield return Espera("victoria", () => MatchManager.Victoria, 10f);
        yield return new WaitForSecondsRealtime(3f);
        var sb = new StringBuilder("FINAL victoria=" + MatchManager.Victoria + " cursor=" + Cursor.lockState + " filas=" + ResumenPartida.Filas.Count);
        foreach (var f in ResumenPartida.Filas) sb.Append(" [bajas ").Append(f.bajas).Append(" caidas ").Append(f.caidas).Append(']');
        Apunta(sb.ToString());
        Foto("final");
        yield return new WaitForSecondsRealtime(2f);
        if (!Servidor) MatchManager.Instance.RestartMatchServerRpc();
        yield return Espera("otra partida", () => Jugando && Modo.Nivel == 1 && !MatchManager.Instance.MatchOver, 40f);
        yield return new WaitForSecondsRealtime(3f);
        Apunta("OTRA VEZ " + Estado() + " cursor=" + Cursor.lockState);
        Foto("otra");
        yield return new WaitForSecondsRealtime(Servidor ? 5f : 2f);
        Apunta("HECHO errores=" + _errores);
        Application.Quit();
    }

    // Cada uno coge una caja de balas distinta: tiene que sumarle a el y desaparecer para los dos
    private IEnumerator Coger(int yo)
    {
        var sitios = Mapa.Plano.balas;
        if (sitios.Count < 2) yield break;
        float antes = Reserva();
        Ir(Mapa.AEscena(sitios[yo]));
        yield return new WaitForSecondsRealtime(2.5f);
        Apunta("COGE reserva " + antes + " -> " + Reserva());
        yield return new WaitForSecondsRealtime(1.5f);
        Apunta("TRAS COGER " + Estado());
    }
}
