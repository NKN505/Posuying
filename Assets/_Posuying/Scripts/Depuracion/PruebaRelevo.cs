using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEngine;

// Prueba automatica del cambio de anfitrion, por internet y con dos o mas copias del juego.
// NO hace nada en una partida normal: solo con el argumento -pruebarelevo y una carpeta.
//
//   Posuying.exe -pruebarelevo C:\tmp\p -crea -caso arcade -profile pruebaA     (esta, la primera)
//   Posuying.exe -pruebarelevo C:\tmp\p       -caso arcade -profile pruebaB
//
// Casos:
//   arcade    nivel 2 con una llave cogida; el anfitrion se va y vuelve a entrar; luego se va el otro
//   historia  igual, con vidas gastadas, puertas abiertas, una llave y la bomba en manos del que se va
//   cuelgue   como arcade, pero el juego del anfitrion muere de golpe
//   sala      el anfitrion se va antes de empezar
//   derrota   el anfitrion se va en la pantalla de derrota
//   nube      como arcade, pero el que sigue olvida todo lo que ha visto y recibido: es como
//             si acabara de entrar, y solo le queda la foto de la nube de Unity. La nube
//             falla a veces: si no llega la foto, vuelve a probar
//   nueva     una sola copia (-crea -jugadores 1): pierde una partida y crea otras dos, que
//             tienen que empezar de cero
//
// Con -twitch el anfitrion enciende ademas el chat (inventado), que tambien tiene que seguir.
// Con -jugadores 3 espera a dos invitados. Cada copia escribe <carpeta>/<perfil>.txt con lo que
// tenia antes y despues, y acaba en "HECHO fallos=0 errores=0". No vale probarlo sin internet:
// en local no hay cambio de anfitrion, y simularlo ya escondio una vez el fallo.
public class PruebaRelevo : MonoBehaviour
{
    private string _carpeta, _fichero, _caso;
    private static bool _twitch;
    private bool _crea;
    private int _jugadores = 2, _errores, _fallos, _relevos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Arrancar()
    {
        string carpeta = Argumento("-pruebarelevo");
        if (carpeta == null) return;
        var go = new GameObject("PruebaRelevo");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<PruebaRelevo>();
        p._carpeta = carpeta;
        p._caso = Argumento("-caso") ?? "arcade";
        p._crea = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-crea") >= 0;
        _twitch = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-twitch") >= 0;
        if (_twitch) GameSettings.TwitchDePrueba = ChatTwitch.Simulado = true;
        if (int.TryParse(Argumento("-jugadores"), out int n)) p._jugadores = n;
        p._fichero = Path.Combine(carpeta, (Argumento("-profile") ?? "copia") + ".txt");
        if (p._crea)    // lo que quede de la prueba anterior
            foreach (string f in Directory.GetFiles(carpeta))
                if (Path.GetFileName(f) == "codigo.txt" || f.EndsWith(".listo")) File.Delete(f);
        Application.runInBackground = true;
        Application.logMessageReceived += p.AlRegistrar;
        p.StartCoroutine(p.Guion());
    }

    private static string Argumento(string cual)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, cual);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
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

    // ---------- Lo que ve esta copia ----------

    private static NetworkManager Red => NetworkManager.Singleton;
    private static bool Servidor => Red != null && Red.IsServer;
    private static bool Dentro => Red != null && (Red.IsConnectedClient || (Red.IsServer && Red.IsListening));
    private static OnlineSession Sesion => FindFirstObjectByType<OnlineSession>();
    private static bool Jugando => Dentro && SalaEspera.Instance != null && SalaEspera.Instance.IsSpawned && SalaEspera.EnJuego &&
                                   NetworkPlayer.LocalPlayer != null && !ModoArcade.SinMapa;

    private const BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Instance;
    private static T Valor<T>(object de, string campo) =>
        ((NetworkVariable<T>)de.GetType().GetField(campo, Privado).GetValue(de)).Value;
    private static void Poner<T>(object de, string campo, T valor) =>
        ((NetworkVariable<T>)de.GetType().GetField(campo, Privado).GetValue(de)).Value = valor;

    private Dictionary<string, string> Foto()
    {
        var f = new Dictionary<string, string>();
        f["arcade"] = ModoArcade.Activo.ToString();
        f["mapa"] = ModoArcade.MapaActual.ToString();
        f["sala"] = SalaEspera.Instance.FaseActual.ToString();
        f["vidas"] = MatchManager.Instance.Lives.ToString();
        f["fin"] = MatchManager.Instance.MatchOver.ToString();
        if (_twitch)
        {
            var t = ModoTwitch.Instance;
            f["twitch"] = ModoTwitch.Activo + "/" + t.Canal + "/" + t.Tono + "/" + Valor<byte>(t, "netPuede");
        }
        if (ModoArcade.Activo)
        {
            f["nivel"] = ModoArcade.Instance.Nivel.ToString();
            f["llaves"] = Valor<int>(ModoArcade.Instance, "netCogidas").ToString();
            f["faseArcade"] = ModoArcade.Instance.FaseActual.ToString();
        }
        else
        {
            f["tercio"] = ProgresoTercios.Instance.TercioAlcanzado.ToString();
            int sinLlave = 0, portones = 0, cogidas = 0;
            foreach (var d in FindObjectsByType<Door>(FindObjectsSortMode.None)) if (d.cerrada && !Valor<bool>(d, "netCerrada")) sinLlave++;
            foreach (var d in FindObjectsByType<PuertaTarjeta>(FindObjectsSortMode.None)) if (Valor<bool>(d, "netAbierta")) portones++;
            foreach (var k in FindObjectsByType<Key>(FindObjectsSortMode.None)) if (Valor<bool>(k, "taken")) cogidas++;
            f["puertasSinLlave"] = sinLlave.ToString();
            f["portones"] = portones.ToString();
            f["llavesCogidas"] = cogidas.ToString();
        }
        return f;
    }

    // Lo que es de cada jugador, y lo que solo se apunta
    private string Mio()
    {
        var yo = NetworkPlayer.LocalPlayer;
        if (yo == null) return "sin personaje";
        var sb = new StringBuilder("pos=" + yo.transform.position.ToString("0.0") + " vida=" + yo.GetHealth().ToString("0"));
        var estado = yo.GetComponent<PlayerDownedState>();
        sb.Append(" abatido=").Append(estado != null && !estado.CanAct).Append(" balas=");
        foreach (var a in yo.GetComponentsInChildren<Weapon>(true)) sb.Append(a.GetCurrentAmmo()).Append('+').Append(a.GetReserveAmmo()).Append(' ');
        sb.Append("huecos=").Append(Cosas());
        sb.Append("| enemigos=").Append(FindObjectsByType<EnemyBehaviour>(FindObjectsSortMode.None).Length)
          .Append(" suelo=").Append(FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None).Length)
          .Append(" jugadores=").Append(NetworkPlayer.AllPlayers.Count).Append(" servidor=").Append(Servidor)
          .Append(" mision=").Append(MisionBomba.Instance.Fase).Append(" caida=").Append(MisionBomba.Instance.BombaCaida)
          .Append(" explotaEn=").Append(MisionBomba.Instance.SegundosRestantes.ToString("0"))
          .Append(" bajas=").Append(Bajas());
        return sb.ToString();
    }

    // Sin la bomba: si se va quien la lleva, se queda en el suelo
    private static string Cosas()
    {
        var sb = new StringBuilder();
        int bomba = CatalogoObjetosSoltados.Instance.database.GetId(MisionBomba.Instance.itemBomba);
        if (NetworkPlayer.LocalInventory != null)
            foreach (var s in NetworkPlayer.LocalInventory.ExportSlots())
                if (s.y > 0 && s.x != bomba) sb.Append(s.x).Append('x').Append(s.y).Append(' ');
        return sb.ToString();
    }

    private static string Bajas()
    {
        var t = new WorldState.PlayerState();
        EstadisticasPartida.Instance.Guardar(Red.LocalClientId, t);
        return t.bajas + " t=" + EstadisticasPartida.Instance.Segundos.ToString("0");
    }

    private void Comprobar(bool bien, string que)
    {
        if (!bien) _fallos++;
        Apunta((bien ? "  bien  " : "  FALLO ") + que);
    }

    private void Comparar(string cuando, Dictionary<string, string> antes)
    {
        var ahora = Foto();
        foreach (var par in antes)
        {
            ahora.TryGetValue(par.Key, out string v);
            Comprobar(v == par.Value, cuando + " " + par.Key + ": " + par.Value + (v == par.Value ? "" : " -> " + v));
        }
        if (antes["arcade"] == "True") Comprobar(ModoArcade.Instance.MapaListo, cuando + " mapa del Arcade hecho");
    }

    private bool _bien;
    private IEnumerator Espera(string que, System.Func<bool> hasta, float segundos)
    {
        float fin = Time.unscaledTime + segundos;
        while (!hasta() && Time.unscaledTime < fin) yield return null;
        _bien = hasta();
        if (!_bien) { _fallos++; Apunta("  FALLO no llega: " + que); }
    }

    private void Captura(string n) => ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_fichero, null) + "_" + n + ".png");

    void Update()
    {
        // Poca grafica: suelen correr varias copias a la vez
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 30;
        // Que nadie caiga a mitad de la prueba
        if (Servidor && Jugando && _caso != "derrota")
            foreach (var p in NetworkPlayer.AllPlayers) if (p != null && p.GetHealth() < 300f) p.SetHealth(300f);
        if (!Dentro && _corteDesde < 0f) _corteDesde = Time.unscaledTime;
        if (Dentro && _corteDesde >= 0f) { _corte = Time.unscaledTime - _corteDesde; _corteDesde = -1f; }

        // Gente en el chat, para que salgan zombis con nombre antes y despues del cambio
        if (_twitch && Servidor && Jugando && ModoTwitch.Activo && Time.unscaledTime >= _hablan)
        {
            _hablan = Time.unscaledTime + 2f;
            foreach (string q in new[] { "Ana", "Bea_99", "Carlos", "Dani", "Eva", "Fran" }) ChatTwitch.Simular(q, "hola");
        }

        if (_caso == "nube" && !Servidor && Sesion != null && WorldRestorer.Instance != null)
        {
            typeof(OnlineSession).GetField("_partidaVista", Privado).SetValue(Sesion, null);
            typeof(WorldRestorer).GetField("_copia", Privado).SetValue(WorldRestorer.Instance, null);
        }
    }
    private float _corteDesde = -1f, _corte, _hablan;

    // Los zombis con nombre, ordenados: "Ana Bea_99 Carlos"
    private static List<string> Nombres()
    {
        var lista = new List<string>();
        foreach (var e in EnemyBehaviour.All) if (e != null && !e.IsDead && e.Nombre.Length > 0) lista.Add(e.Nombre);
        lista.Sort();
        return lista;
    }

    // ---------- El guion ----------

    private IEnumerator Guion()
    {
        yield return new WaitForSecondsRealtime(3f);
        Screen.SetResolution(960, 540, false);    // los ajustes ponen la del jugador
        bool arcade = _caso != "historia" && _caso != "nueva";
        // Lo contrario de lo que es la partida: el modo no puede salir de lo que esta maquina
        // eligio la ultima vez en su menu
        ModoArcade.Elegido = !arcade;

        string ficheroCodigo = Path.Combine(_carpeta, "codigo.txt");
        if (_crea) Sesion.CreateOnlineGame(new OnlineSession.GameConfig { name = "Prueba", isPrivate = true, arcade = arcade });
        else
        {
            yield return Espera("codigo", () => File.Exists(ficheroCodigo), 60f);
            yield return new WaitForSecondsRealtime(0.5f);
            Sesion.JoinOnlineGame(File.ReadAllText(ficheroCodigo));
        }
        yield return Espera("sesion", () => !string.IsNullOrEmpty(Sesion.JoinCode), 60f);
        if (!_bien) { Fin(); yield break; }
        string codigo = Sesion.JoinCode;
        if (_crea) File.WriteAllText(ficheroCodigo, codigo);

        yield return Espera("jugadores", () => NetworkPlayer.LocalPlayer != null && NetworkPlayer.AllPlayers.Count >= _jugadores, 90f);
        if (!_bien) { Fin(); yield break; }
        yield return new WaitForSecondsRealtime(3f);

        if (_caso == "sala")
        {
            yield return new WaitForSecondsRealtime(4f);
            yield return Relevo(codigo, _crea, false);
            Fin(); yield break;
        }

        if (_caso == "nueva")
        {
            yield return PartidaNueva();
            Fin(); yield break;
        }

        if (Servidor) SalaEspera.Instance.EmpezarAhora();
        yield return Espera("empezar", () => Jugando, 60f);
        yield return new WaitForSecondsRealtime(2f);

        // Algo avanzada, para que se note si algo vuelve a empezar
        if (Servidor) Avanzar(arcade);
        yield return new WaitForSecondsRealtime(3f);
        yield return Espera("nivel", () => Jugando, 40f);
        yield return MiParte(arcade);
        yield return new WaitForSecondsRealtime(6f);    // que salga una foto de la partida

        // Primer cambio: se va quien la creo
        yield return Relevo(codigo, _crea, _caso == "cuelgue");
        if (_caso == "cuelgue" || _caso == "derrota" || _caso == "nube") { Fin(); yield break; }

        // Segundo: se va el que habia cogido el relevo, y sigue uno que ya fue anfitrion
        if (Servidor && !arcade)
        {
            MisionBomba.Instance.RecogerBomba(NetworkPlayer.LocalPlayer.GetComponent<NetworkPlayer>());
            typeof(MisionBomba).GetMethod("ColocarBomba", Privado).Invoke(MisionBomba.Instance, new object[] { NetworkPlayer.LocalPlayer.GetComponent<NetworkPlayer>() });
        }
        yield return new WaitForSecondsRealtime(8f);
        yield return Relevo(codigo, Servidor, false);
        Fin();
    }

    // Los objetos de la escena guardan lo de la partida anterior: una nueva no lo puede heredar
    private IEnumerator PartidaNueva()
    {
        var alEmpezar = Foto();
        Apunta("PRIMERA " + Resumen(alEmpezar) + " | " + Mio());
        SalaEspera.Instance.EmpezarAhora();
        yield return Espera("empezar", () => Jugando, 60f);
        Avanzar(false);
        Poner(FindFirstObjectByType<Key>(), "taken", true);
        Poner(FindFirstObjectByType<Tarjeta>(), "taken", true);
        MatchManager.Instance.DeclararDerrota();
        yield return new WaitForSecondsRealtime(3f);
        Apunta("PERDIDA " + Resumen(Foto()) + " | " + Mio());

        foreach (bool arcade in new[] { false, true })
        {
            NetworkUI.LeaveGame();
            yield return Espera("salir", () => !Dentro && !Sesion.HasSession, 15f);
            yield return new WaitForSecondsRealtime(3f);
            Sesion.CreateOnlineGame(new OnlineSession.GameConfig { name = "Prueba", isPrivate = true, arcade = arcade });
            yield return Espera("otra partida", () => Dentro && !Sesion.Busy && NetworkPlayer.LocalPlayer != null, 40f);
            if (!_bien) yield break;
            yield return new WaitForSecondsRealtime(3f);
            Apunta("NUEVA   " + Resumen(Foto()) + " | " + Mio());
            if (!arcade) Comparar("partida nueva,", alEmpezar);
            else Comprobar(ModoArcade.Activo && ModoArcade.Instance.Nivel == 1 && !SalaEspera.EnJuego &&
                           MatchManager.Instance.Lives == 5 && !MatchManager.Instance.MatchOver, "partida nueva, Arcade desde el nivel 1");
            Comprobar(MisionBomba.Instance.Fase == FaseBomba.BuscarBomba && !MisionBomba.Instance.BombaCaida, "la bomba, en su sitio");
            foreach (var t in FindObjectsByType<Tarjeta>(FindObjectsSortMode.None)) Comprobar(!Valor<bool>(t, "taken"), "tarjeta sin coger");
        }
        NetworkUI.LeaveGame();
        yield return Espera("salir", () => !Dentro && !Sesion.HasSession, 15f);
    }

    private void Avanzar(bool arcade)
    {
        MatchManager.Instance.TryConsumeLife();
        MatchManager.Instance.TryConsumeLife();
        if (_twitch)
        {
            ModoTwitch.Instance.Encender(true, "canal_de_prueba");
            ModoTwitch.Instance.PonerTono(TonoTwitch.Cruel);
            ModoTwitch.Instance.PonerPuede(ModoTwitch.Votos, false);
        }
        foreach (var p in NetworkPlayer.AllPlayers)
        {
            EstadisticasPartida.SumarBaja(p.OwnerClientId);
            EstadisticasPartida.SumarBaja(p.OwnerClientId);
            p.GetComponent<Inventory>().AddItem(CatalogoObjetosSoltados.Instance.itemBotiquin, 2);
        }
        if (arcade)
        {
            typeof(ModoArcade).GetMethod("PasarA", Privado).Invoke(ModoArcade.Instance, new object[] { 2 });
            return;
        }
        ProgresoTercios.Instance.Restaurar(2);
        int abiertas = 0;
        foreach (var d in FindObjectsByType<Door>(FindObjectsSortMode.None))
            if (d.cerrada && abiertas < 2) { Poner(d, "netCerrada", false); abiertas++; }
        Poner(FindFirstObjectByType<PuertaTarjeta>(), "netAbierta", true);
        MisionBomba.Instance.RecogerBomba(NetworkPlayer.LocalPlayer.GetComponent<NetworkPlayer>());
    }

    private IEnumerator MiParte(bool arcade)
    {
        var yo = NetworkPlayer.LocalPlayer;
        foreach (var a in yo.GetComponentsInChildren<Weapon>(true)) Pertenencias.Recargar(a, 3f, 77f);
        // Cada copia con su nombre, para ver si los avisos dicen la verdad. No se guarda: en
        // el mismo PC todas comparten los ajustes del jugador
        string nombre = Path.GetFileNameWithoutExtension(_fichero);
        Poner(yo.GetComponent<PlayerName>(), "netName", new Unity.Collections.FixedString32Bytes("Copia " + nombre[nombre.Length - 1]));
        if (Servidor) { if (_caso == "derrota") MatchManager.Instance.DeclararDerrota(); yield break; }

        // Un invitado coge una llave: en Arcade del mapa generado, en Historia de las del mapa
        if (arcade)
        {
            var mapa = MapaArcade.Actual;
            yo.TeleportarA(mapa.AEscena(mapa.Plano.llaves[0]) + Vector3.up * 0.2f, 40f);
            yield return new WaitForSecondsRealtime(1.5f);
            typeof(ModoArcade).GetMethod("AccionarServerRpc", Privado).Invoke(ModoArcade.Instance, new object[] { default(ServerRpcParams) });
        }
        else
        {
            Key libre = null;
            foreach (var k in FindObjectsByType<Key>(FindObjectsSortMode.None)) if (!Valor<bool>(k, "taken")) libre = k;
            if (libre != null) yo.TeleportarA(libre.transform.position + Vector3.up * 0.2f, 40f);
        }
    }

    // El anfitrion se va (o muere) y los demas tienen que seguir en la misma partida
    private IEnumerator Relevo(string codigo, bool meVoy, bool deGolpe)
    {
        var antes = Foto();
        bool jugaba = Jugando;
        Vector3 donde = NetworkPlayer.LocalPlayer != null ? NetworkPlayer.LocalPlayer.transform.position : Vector3.zero;
        string balas = Balas(), cosas = Cosas();
        Apunta("ANTES   " + Resumen(antes) + " | " + Mio() + (_twitch ? " zombis=" + string.Join(" ", Nombres()) : ""));
        // Quien se va espera a que todos hayan apuntado lo que tenian
        string aviso = Path.Combine(_carpeta, "relevo" + ++_relevos + "_");
        File.WriteAllText(aviso + Path.GetFileNameWithoutExtension(_fichero) + ".listo", "");

        if (meVoy)
        {
            yield return Espera("los demas", () => Directory.GetFiles(_carpeta, Path.GetFileName(aviso) + "*.listo").Length >= _jugadores, 40f);
            yield return new WaitForSecondsRealtime(1f);
            Apunta(deGolpe ? "MUERO DE GOLPE" : "ME VOY");
            if (deGolpe) { System.Diagnostics.Process.GetCurrentProcess().Kill(); yield break; }
            NetworkUI.LeaveGame();
            yield return Espera("salir", () => !Dentro && !Sesion.HasSession, 15f);
            yield return new WaitForSecondsRealtime(8f);
            Sesion.JoinOnlineGame(codigo);
            yield return Espera("volver a entrar", () => Dentro && !Sesion.Busy && NetworkPlayer.LocalPlayer != null && (!jugaba || Jugando), 60f);
            if (!_bien) yield break;
            yield return new WaitForSecondsRealtime(4f);
            Apunta("VUELVO  " + Resumen(Foto()) + " | " + Mio());
            Comparar("al volver,", antes);
            if (jugaba) Comprobar(Cosas() == cosas, "al volver, mismas cosas: " + cosas + "/ " + Cosas());
            Captura("vuelvo_" + Time.frameCount);
            yield break;
        }

        // Los demas: primero se corta y luego vuelve, con un anfitrion que ya no es el de antes
        yield return Espera("corte", () => !Dentro, 90f);
        if (!_bien) yield break;
        yield return new WaitForSecondsRealtime(0.6f);
        Captura("corte_" + Time.frameCount);
        yield return Espera("seguir", () => Dentro && NetworkPlayer.LocalPlayer != null && (!jugaba || Jugando), 90f);
        if (!_bien) { Apunta("   estado: " + Sesion.Status); yield break; }
        yield return new WaitForSecondsRealtime(4f);
        Apunta("DESPUES " + Resumen(Foto()) + " | " + Mio() + " | corte=" + _corte.ToString("0.0") + " s");
        Comparar("tras el cambio,", antes);
        if (jugaba)
        {
            float lejos = Vector3.Distance(NetworkPlayer.LocalPlayer.transform.position, donde);
            Comprobar(lejos < 3f, "sigue en su sitio (a " + lejos.ToString("0.0") + " m)");
            Comprobar(Balas() == balas, "misma municion: " + balas + " / " + Balas());
            Comprobar(Cosas() == cosas, "mismas cosas: " + cosas + "/ " + Cosas());
            if (Servidor) Comprobar(Bajas().StartsWith("2 "), "mismo marcador: " + Bajas());
        }
        Comprobar(!SalaEspera.Instance.EsperandoPermiso, "no tiene que pedir permiso");
        if (_twitch)
        {
            var nombres = Nombres();
            Comprobar(new HashSet<string>(nombres).Count == nombres.Count, "nadie en dos zombis a la vez: " + string.Join(" ", nombres));
        }
        Captura("despues_" + Time.frameCount);
        yield return new WaitForSecondsRealtime(18f);    // a que vuelva el que se fue
    }

    private static string Balas()
    {
        var sb = new StringBuilder();
        if (NetworkPlayer.LocalPlayer != null)
            foreach (var a in NetworkPlayer.LocalPlayer.GetComponentsInChildren<Weapon>(true)) sb.Append(a.GetCurrentAmmo()).Append('+').Append(a.GetReserveAmmo()).Append(' ');
        return sb.ToString();
    }

    private static string Resumen(Dictionary<string, string> f)
    {
        var sb = new StringBuilder();
        foreach (var par in f) sb.Append(par.Key).Append('=').Append(par.Value).Append(' ');
        return sb.ToString();
    }

    private void Fin()
    {
        Apunta("HECHO fallos=" + _fallos + " errores=" + _errores);
        Application.Quit();
    }
}
