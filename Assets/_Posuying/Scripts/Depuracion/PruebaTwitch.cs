using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEngine;

// Prueba automatica del modo Twitch. NO hace nada en una partida normal: solo con uno de
// estos argumentos, junto a los de SondaPruebas:
//
//   Posuying.exe -autohost    -sala [-arcade] -pruebatwitch anfitrion.txt
//   Posuying.exe -autocliente       [-arcade] -pruebatwitch invitado.txt
//       Con un chat inventado: una votacion y todas las ordenes, una detras de otra. Cada
//       copia apunta lo que ve; comparando los ficheros se sabe si llega igual a las dos.
//
//   Posuying.exe -pruebachat <canal> <fichero>
//       Se conecta de verdad a ese canal 25 s y apunta el estado y CUANTOS mensajes llegan
//       (nunca quien ni que). Con -segundos N, mas rato: Twitch saluda cada 5 minutos y, si no
//       se le contesta, corta. Con -servidor ws://127.0.0.1:8770, un Twitch de mentira para
//       probar cortes y mensajes raros; entonces si apunta lo que llega.
public class PruebaTwitch : MonoBehaviour
{
    private string _fichero, _canal;
    private int _errores;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Arrancar()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-pruebatwitch"), j = System.Array.IndexOf(args, "-pruebachat");
        bool partida = i >= 0 && i + 1 < args.Length, chat = j >= 0 && j + 2 < args.Length;
        // En la web no hay argumentos: solo en una build de desarrollo, con ?pruebachat=<canal>, y escribe en la consola
        string web = null;
        if (Plataforma.EsWeb && Debug.isDebugBuild)
        {
            int k = Application.absoluteURL.IndexOf("pruebachat=");
            if (k >= 0) web = Application.absoluteURL.Substring(k + 11);
        }
        if (!partida && !chat && web == null) return;
        chat |= web != null;

        GameSettings.TwitchDePrueba = true;
        if (System.Array.IndexOf(args, "-arcade") >= 0) ModoArcade.Elegido = true;
        var go = new GameObject("PruebaTwitch");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<PruebaTwitch>();
        p._fichero = partida ? args[i + 1] : web != null ? null : args[j + 2];
        p._canal = web ?? (chat ? args[j + 1] : null);
        Application.runInBackground = true;
        Application.logMessageReceived += p.AlRegistrar;
        p.StartCoroutine(chat ? p.Chat() : p.Partida());
    }

    private void AlRegistrar(string texto, string traza, LogType tipo)
    {
        if (tipo != LogType.Exception && tipo != LogType.Error) return;
        if (++_errores <= 15) Apunta("ERROR " + texto + " @ " + traza.Split('\n')[0]);
    }

    private void Apunta(string s)
    {
        if (_fichero == null) { Debug.Log("PRUEBACHAT " + s); return; }
        try { File.AppendAllText(_fichero, Time.unscaledTime.ToString("0.0") + " " + s + "\n"); } catch (System.Exception) { }
    }

    private void Foto(string n) => ScreenCapture.CaptureScreenshot(Path.ChangeExtension(_fichero, null) + "_" + n + ".png");

    // ---------- Chat de verdad ----------

    private IEnumerator Chat()
    {
        yield return new WaitForSecondsRealtime(2f);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 30;
        string[] args = System.Environment.GetCommandLineArgs();
        int segundos = 25, n = System.Array.IndexOf(args, "-segundos"), v = System.Array.IndexOf(args, "-servidor");
        if (n >= 0 && n + 1 < args.Length) int.TryParse(args[n + 1], out segundos);
        if (v >= 0 && v + 1 < args.Length)
        {
            ChatTwitch.Direccion = args[v + 1];
            ChatTwitch.Llega += m => Apunta("LLEGA " + m.login + "|" + m.nombre + "|" + m.texto + "|" + m.manda +
                                            "|voto " + EventosTwitch.Voto(m.texto) + "|orden " + EventosTwitch.Orden(m.texto));
            ChatTwitch.Expulsado += q => Apunta("EXPULSADO " + q);
        }

        ChatTwitch.Conectar(_canal);
        string antes = "";
        float fin = Time.unscaledTime + segundos, proximo = 0f;
        while (Time.unscaledTime < fin)
        {
            // Cada cambio, y un repaso cada segundo (cada 20 si va para largo)
            string ahora = ChatTwitch.Estado.ToString();
            if (ahora != antes || Time.unscaledTime >= proximo)
            {
                Apunta(ahora + " mensajes=" + ChatTwitch.Mensajes);
                antes = ahora;
                proximo = Time.unscaledTime + (segundos > 60 ? 20f : 1f);
            }
            yield return null;
        }
        ChatTwitch.Desconectar();
        Apunta("HECHO " + ChatTwitch.Estado + " errores=" + _errores);
        Application.Quit();
    }

    // ---------- Partida con chat inventado ----------

    private static bool Servidor => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
    private static ModoTwitch Modo => ModoTwitch.Instance;

    private bool _cuidar = true;
    void Update()
    {
        if (!_cuidar || _canal != null || !Servidor || !SalaEspera.EnJuego) return;
        foreach (var p in NetworkPlayer.AllPlayers) if (p != null && p.GetHealth() < p.GetMaxHealth()) p.SetHealth(p.GetMaxHealth());
    }

    private static Flashlight Linterna() => NetworkPlayer.LocalPlayer.GetComponentInChildren<Flashlight>();
    private static Weapon Arma => NetworkPlayer.LocalPlayer.GetComponentInChildren<Weapon>(false);

    // Lo que tiene que ser igual en las dos maquinas (y algo de cada una)
    private string Estado()
    {
        var v = Modo.Voto;
        var s = new StringBuilder();
        s.Append("activo=" + ModoTwitch.Activo + " estado=" + Modo.Estado);
        s.Append(" voto=[" + v.a + " " + v.va + ", " + v.b + " " + v.vb + ", " + v.c + " " + v.vc + " gana " + v.gana + "]");
        s.Append(" efectos=");
        foreach (var e in Modo.Efectos) s.Append(e.tipo + " ");
        s.Append(" niebla=" + ModoTwitch.FactorBruma.ToString("0.00") + "/" + Bruma.Visibilidad.ToString("0") + "m");
        int encendidas = 0, cajas = 0, con = 0, n = 0;
        foreach (var l in FindObjectsByType<Flashlight>(FindObjectsSortMode.None)) if (l.spotLight != null && l.spotLight.enabled) encendidas++;
        foreach (var o in FindObjectsByType<ObjetoSoltado>(FindObjectsSortMode.None)) cajas++;
        var nombres = new System.Collections.Generic.List<string>();
        foreach (var e in EnemyBehaviour.All) { if (e == null || e.IsDead) continue; n++; if (e.Nombre.Length > 0) { con++; nombres.Add(e.Nombre + ":" + e.name.Replace("(Clone)", "")); } }
        nombres.Sort();
        s.Append(" linternas=" + encendidas + " cajas=" + cajas + " vidas=" + MatchManager.Instance.Lives +
                 " horda=" + MatchManager.Instance.FaseHorda + " dano=" + ModoTwitch.FactorDano + " enemigos=" + n + " connombre=" + con + " " + string.Join(",", nombres));
        return s.ToString();
    }

    private IEnumerator Partida()
    {
        float tope = Time.unscaledTime + 60f;
        while ((NetworkPlayer.LocalPlayer == null || NetworkPlayer.AllPlayers.Count < 2) && Time.unscaledTime < tope) yield return null;
        yield return new WaitForSecondsRealtime(3f);
        if (NetworkPlayer.AllPlayers.Count < 2) { Apunta("FALLO: no estan los dos"); yield break; }

        if (Servidor)
        {
            ChatTwitch.Simulado = true;
            GameSettings.TwitchTono = 1;
            Modo.PonerTono(TonoTwitch.Normal);
            Modo.PonerPuede(ModoTwitch.Votos, true); Modo.PonerPuede(ModoTwitch.Nombres, true); Modo.PonerPuede(ModoTwitch.Ordenes, true);
            MainMenuUI.Instance.AbrirTwitch();
            yield return new WaitForSecondsRealtime(1.5f);
            Foto("sala_apagado");
            yield return new WaitForSecondsRealtime(0.5f);
            Modo.Encender(true, "https://www.twitch.tv/Canal_De_Prueba");
            yield return new WaitForSecondsRealtime(1f);
            Foto("sala_panel");
            yield return new WaitForSecondsRealtime(0.5f);
            MainMenuUI.Instance.CerrarTwitch();
        }
        else yield return new WaitForSecondsRealtime(3f);
        yield return new WaitForSecondsRealtime(1.5f);
        Foto("sala");
        yield return new WaitForSecondsRealtime(1f);

        if (Servidor)
        {
            Modo.primeraVotacion = 4f; Modo.segundosVotacion = 9f;
            Modo.pausaPorTono = new[] { 999f, 999f, 999f };
            Modo.entreOrdenes = new float[3]; Modo.repetirOrden = new float[3];
            var horda = FindFirstObjectByType<HordeDirector>();
            horda.ritmo.primeraCalma = 999f;
            SalaEspera.Instance.EmpezarAhora();
        }
        tope = Time.unscaledTime + 40f;
        while ((!SalaEspera.EnJuego || ModoArcade.SinMapa || (Servidor && ModoArcade.Preparando)) && Time.unscaledTime < tope) yield return null;
        yield return new WaitForSecondsRealtime(1f);
        // La linterna encendida, para ver que el apagon la quita y vuelve
        typeof(Flashlight).GetMethod("Toggle", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(NetworkPlayer.LocalPlayer.GetComponentInChildren<Flashlight>(), null);

        StartCoroutine(Mirar());
        if (!Servidor) yield break;

        // ---- Una votacion: 3 al primero, 1 al segundo, y Ana cambia de idea ----
        tope = Time.unscaledTime + 20f;
        while (Modo.Voto.numero == 0 && Time.unscaledTime < tope) yield return null;
        ChatTwitch.Simular("Ana", "2"); ChatTwitch.Simular("Bea_99", "1!"); ChatTwitch.Simular("Carlos", "1 1 1");
        ChatTwitch.Simular("Dani", "#2"); ChatTwitch.Simular("Ana", "1"); ChatTwitch.Simular("Eva", "1 hora llevo aqui");
        ChatTwitch.Simular("nightbot", "3");
        yield return new WaitForSecondsRealtime(4f);
        Apunta("ESPERADO votos 3-1-0, tengo " + Modo.Voto.va + "-" + Modo.Voto.vb + "-" + Modo.Voto.vc);
        Foto("votacion");
        yield return new WaitForSecondsRealtime(7f);
        Foto("resultado");
        yield return new WaitForSecondsRealtime(6f);
        Modo.Reiniciar();
        Modo.PonerPuede(ModoTwitch.Votos, false);

        foreach (var orden in new[] { "!Niebla", "!CLARO", "!apagón", "!rapidos", "!lentos", "!atasco", "!doble", "!balas", "!botiquin", "!especial", "!horda" })
        {
            Modo.Reiniciar();
            yield return new WaitForSecondsRealtime(0.3f);
            if (orden == "!lentos") Apunta("LINTERNA tras el apagon: " + Linterna().spotLight.enabled + ", bateria " + Linterna().GetBatteryRatio().ToString("0.00"));
            if (orden == "!apagón")
            {
                typeof(Flashlight).GetField("_battery", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(Linterna(), 100f);   // con poca parpadea, y no se sabria si vuelve
                if (!Linterna().IsOn()) typeof(Flashlight).GetMethod("Toggle", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Linterna(), null);
                yield return null;
            }
            var arma = Arma;
            float balas = arma != null ? arma.GetCurrentAmmo() : -1f;
            ChatTwitch.Simular("Pedro_" + orden.Length, orden);
            yield return new WaitForSecondsRealtime(4f);
            if (arma != null) { arma.Fire(); balas -= arma.GetCurrentAmmo(); }
            var rapidez = new StringBuilder();
            foreach (var e in EnemyBehaviour.All) if (e != null && !e.IsDead) rapidez.Append(e.GetComponent<UnityEngine.AI.NavMeshAgent>().speed.ToString("0.0") + " ");
            Apunta("ORDEN " + orden + " balasGastadas=" + balas + " velocidades=" + rapidez + " | " + Estado());
            Foto("orden_" + orden.Substring(1).Replace("ó", "o"));
            yield return new WaitForSecondsRealtime(1.5f);
        }
        // La horda, con los nombres; y el que la modera expulsa a uno y la para
        yield return new WaitForSecondsRealtime(9f);
        // Mirando al mas cercano: asi se ve el nombre de alguien pegado a la cara
        var yo = NetworkPlayer.LocalPlayer;
        EnemyBehaviour cerca = null;
        foreach (var e in EnemyBehaviour.All)
            if (e != null && !e.IsDead && e.Nombre.Length > 0 && (cerca == null ||
                (e.transform.position - yo.transform.position).sqrMagnitude < (cerca.transform.position - yo.transform.position).sqrMagnitude)) cerca = e;
        if (cerca != null)
        {
            Vector3 hacia = cerca.transform.position - yo.transform.position;
            yo.TeleportarA(yo.transform.position, Quaternion.LookRotation(new Vector3(hacia.x, 0f, hacia.z)).eulerAngles.y);
            yield return new WaitForSecondsRealtime(0.4f);
            Apunta("CERCA " + cerca.Nombre + " a " + hacia.magnitude.ToString("0.0") + " m");
        }
        Foto("horda");
        Expulsar("ana");
        ChatTwitch.Simular("Mod", "!parar", true);
        yield return new WaitForSecondsRealtime(1.5f);
        Apunta("EXPULSADA ana, parado=" + Modo.Parado + " | " + Estado());
        ChatTwitch.Simular("Mod", "!seguir", true);

        // Cura y vida: hace falta estar mal
        _cuidar = false;
        foreach (var p in NetworkPlayer.AllPlayers) p.SetHealth(p.GetMaxHealth() * 0.3f);
        MatchManager.Instance.TryConsumeLife();
        int vidas = MatchManager.Instance.Lives;
        ChatTwitch.Simular("Lola", "!cura"); ChatTwitch.Simular("Luis", "!vida");
        yield return null;
        var vida = new StringBuilder();
        foreach (var p in NetworkPlayer.AllPlayers) vida.Append((p.GetHealth() / p.GetMaxHealth()).ToString("0.00") + " ");
        Apunta("CURA 0.3 -> " + vida + " VIDA " + vidas + " -> " + MatchManager.Instance.Lives);
        _cuidar = true;
        yield return new WaitForSecondsRealtime(2f);
        MatchManager.Instance.RestartMatchServerRpc();
        yield return new WaitForSecondsRealtime(3f);
        Apunta("REINICIADA | " + Estado());
    }

    private static void Expulsar(string login) =>
        ((System.Action<string>)typeof(ChatTwitch).GetField("Expulsado", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))?.Invoke(login);

    private IEnumerator Mirar()
    {
        string antes = "";
        float fin = Time.unscaledTime + 115f;
        while (Time.unscaledTime < fin)
        {
            string e = Estado();
            if (e != antes) { antes = e; Apunta(e); }
            if (!Servidor && Mathf.Abs(fin - Time.unscaledTime - 100f) < 0.5f) Foto("votacion");
            yield return new WaitForSecondsRealtime(1f);
        }
        Apunta("HECHO errores=" + _errores);
        Application.Quit();
    }
}
