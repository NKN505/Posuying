using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

// Conexion por internet con Unity Multiplayer Services (Relay + codigo de partida).
// El host crea una sesion y recibe un codigo; el companero entra con ese codigo,
// sin necesidad de IPs ni de abrir puertos en el router.
//
// OJO: la API de Sessions ya configura el transporte y arranca el host/cliente,
// por eso aqui NO se llama a StartHost() ni StartClient().
public class OnlineSession : MonoBehaviour
{
    // Todas las partidas del juego comparten este tipo. Es lo que permite
    // encontrarlas al listar: por defecto el SDK pone un GUID aleatorio y
    // entonces ninguna partida veria a las demas.
    //
    // OJO: el tipo NO filtra la lista de partidas (el SDK no lo usa al buscar). Para
    // que solo salgan las de tu MISMA version, cada partida lleva la version en una
    // propiedad publica indexada (PropiedadVersion) y la busqueda filtra por ella.
    public static string SessionType => "posuying-" + Plataforma.Version;

    private const string PropiedadVersion = "version";
    public const string PropiedadModo = "modo";

    // Cada uno habla con el Relay a su manera y el Relay los junta en la misma partida:
    // el navegador por WebSocket seguro (no puede de otra forma) y PC y movil por DTLS.
    // OJO: no volver a poner WSS en PC/movil. Con el, el invitado se queda sordo al
    // recibir de golpe el estado inicial y se cae a los 30 s (Unity Transport 2.7.3).
    private static RelayProtocol Protocolo => Plataforma.EsWeb ? RelayProtocol.WSS : RelayProtocol.DTLS;
    private static NetworkOptions RedDeEstaMaquina() => new NetworkOptions { RelayProtocol = Protocolo };

    /// <summary>Solo pruebas: obliga a usar esa region del Relay.</summary>
    public static string RegionForzada;

    // En el navegador C# cree estar siempre en UTC: hay que preguntarselo a la pagina
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] private static extern int PosuyingMinutosUtc();
    private static double HorasDeDiferencia() => PosuyingMinutosUtc() / 60.0;
#else
    private static double HorasDeDiferencia() => (System.DateTime.Now - System.DateTime.UtcNow).TotalHours;
#endif

    // El SDK mide que servidor de Relay queda mas cerca, pero en el navegador no puede y
    // cogia siempre uno de Estados Unidos (250 ms desde Espana). Alli se elige por la
    // zona horaria. null = que lo mida el SDK.
    private static async Task<string> RegionAsync()
    {
        if (!string.IsNullOrEmpty(RegionForzada)) return RegionForzada;
        if (!Plataforma.EsWeb) return null;
        try
        {
            double horas = HorasDeDiferencia();
            string zona = horas < -1.5 ? "us" : horas < 4.5 ? "europe" : horas < 9.5 ? "asia" : "australia";
            string elegida = null;
            foreach (var r in await Unity.Services.Relay.RelayService.Instance.ListRegionsAsync())
                if (r.Id.StartsWith(zona) && (elegida == null || r.Id.Contains("west"))) elegida = r.Id;
            Debug.Log("[Red] Region del Relay: " + (elegida ?? "la de siempre") + " (UTC" + horas.ToString("+0;-0") + ")");
            return elegida;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Red] No se pudo elegir region: " + e.Message);
            return null;
        }
    }

    [Tooltip("Jugadores máximos por defecto (se puede cambiar al crear la partida)")]
    public int maxPlayers = 4;

    // Ajustes elegidos al crear una partida
    public class GameConfig
    {
        public string name = "Partida";
        public int maxPlayers = 4;
        public bool isPrivate = false;
        public string password = "";
        public bool arcade = false;      // mapas generados en vez del de Historia
    }

    // Partidas encontradas al buscar
    public System.Collections.Generic.IList<ISessionInfo> AvailableSessions { get; private set; }
        = new System.Collections.Generic.List<ISessionInfo>();

    public bool IsHost => _session != null && _session.IsHost;

    // ---------- Partida nueva o relevo ----------
    //
    // La red arranca aqui como anfitrion por dos motivos muy distintos: una partida NUEVA,
    // o el RELEVO de un anfitrion que se ha ido (la partida sigue y ahora la llevamos
    // nosotros). Los objetos de la escena guardan sus ultimos valores aunque la red se
    // apague, asi que cada uno, al aparecer en el servidor, mira esto:
    //   relevo  -> se queda con lo que tenia: es lo ultimo que mando el anfitrion anterior
    //   nueva   -> se pone a cero: lo que tiene es de la partida de antes
    //
    // OJO: el aviso del SDK (SessionMigrated) no sirve para saberlo. Llega un par de
    // segundos DESPUES de arrancar la red, cuando los objetos ya han decidido: por eso el
    // Arcade se convertia en Historia si salia el anfitrion.

    private static OnlineSession _instancia;
    private string _partidaVista;   // id de la sesion cuya partida hemos llegado a tener delante

    /// <summary>La red arranca en una sesion que ya existia: antes el anfitrion era otro.
    /// (Al crear una partida, _session aun es null cuando arranca la red.)</summary>
    public static bool EsRelevo => _instancia != null && _instancia._session != null;

    /// <summary>Relevo de una partida que esta maquina ya tenia delante: sus valores son los buenos.</summary>
    public static bool SigueLaPartida => EsRelevo && _instancia._partidaVista == _instancia._session.Id;

    /// <summary>Id de la sesion online, o null si no hay (partida local o menu).</summary>
    public static string IdSesion => EsRelevo ? _instancia._session.Id : null;

    /// <summary>El modo que puso quien creo la partida (true = Arcade). null sin sesion online.</summary>
    public static bool? SesionArcade
    {
        get
        {
            if (!EsRelevo || _instancia._session.Properties == null ||
                !_instancia._session.Properties.TryGetValue(PropiedadModo, out var modo)) return null;
            return modo.Value == "arcade";
        }
    }

    // True mientras se rehace la conexion tras un cambio de anfitrion
    public bool IsMigrating { get; private set; }

    /// <summary>Sin conexion, pero con la partida todavia viva: estamos volviendo a ella.</summary>
    public bool Reconectando => _session != null && (IsMigrating || _disconnectedAt >= 0f);

    /// <summary>Esta cambiando el anfitrion, o acaba de cambiar: los que entran no son nuevos, vuelven.</summary>
    public static bool CambioReciente =>
        _instancia != null && (_instancia.IsMigrating || Time.unscaledTime - _instancia._ultimoCambio < 8f);

    private const float MigrationTimeout = 30f;
    private float _migrationStart;
    private bool _redCaida;         // la conexion con el anfitrion anterior ya se ha cortado
    private float _ultimoCambio = -100f;

    // Quien es quien. Cuando cambia el anfitrion los personajes ya han desaparecido, y hay que
    // poder decir su nombre
    private readonly System.Collections.Generic.Dictionary<string, string> _nombres =
        new System.Collections.Generic.Dictionary<string, string>();
    private string _anfitrion;
    private float _proximosNombres;

    // Al perder la conexion no podemos concluir nada de inmediato: en una migracion
    // Netcode tambien te desconecta. Esperamos un poco a ver si vuelve. Si el juego del
    // anfitrion se cierra de golpe, Unity tarda unos 16 s en nombrar a otro.
    private const float ReconnectGrace = 40f;
    private float _disconnectedAt = -1f;
    private bool _leavingOnPurpose;

    [Header("Perfil de identidad")]
    [Tooltip("Dejar vacio para que se elija solo. Dos instancias con perfiles distintos " +
             "cuentan como jugadores distintos, y asi puedes probar en un mismo PC.")]
    public string profileName = "";

    public string CurrentProfile { get; private set; } = "";

    public string JoinCode { get; private set; } = "";
    public string Status { get; private set; } = "";
    public bool Busy { get; private set; }

    private ISession _session;

    // Netcode no puede arrancar si ya estaba arrancado (por ejemplo si antes se
    // pulso "Cliente local" y se quedo intentando conectar). Lo apagamos antes.
    private async Task EnsureNetworkStoppedAsync()
    {
        // MUY IMPORTANTE: si hay una sesion del SDK viva, NO se puede llamar a
        // NetworkManager.Shutdown(). El SDK lo detecta como un apagado "por fuera"
        // y aborta su propio arranque con "Failed to start the network manager",
        // dejando la red inservible hasta reiniciar. Se sale por la sesion.
        if (_session != null)
        {
            try { await _session.LeaveAsync(); }
            catch (System.Exception e) { Debug.LogWarning("Al salir de la sesión: " + e.Message); }

            UnhookSessionEvents();
            _session = null;
            return;
        }

        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        if (!nm.IsListening && !nm.IsClient && !nm.IsServer) return;

        // Aqui no hay sesion: solo puede venir de una partida local (F1/F2),
        // que si se apaga con Shutdown porque el SDK no esta involucrado.
        Debug.Log("Cerrando una partida local previa.");
        nm.Shutdown();

        // Netcode necesita frames completos para soltarlo todo, no basta con ceder el turno
        await Task.Delay(300);

        int guard = 0;
        while ((nm.ShutdownInProgress || nm.IsListening || nm.IsClient || nm.IsServer) && guard < 40)
        {
            guard++;
            await Task.Delay(50);
        }

        if (nm.IsListening || nm.IsClient || nm.IsServer)
            Debug.LogWarning("Netcode sigue activo tras el apagado; la conexión puede fallar.");
    }

    // Las partidas locales (F1/F2) fijan el puerto 7777 en el transporte. Si en el
    // mismo equipo hay otra instancia usandolo, la siguiente no consigue arrancar
    // la red. Para las partidas online no necesitamos puerto fijo: que lo elija
    // el sistema (0) y asi nunca chocan dos instancias.
    private void FreeLocalPort()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        var transport = nm.GetComponent<UnityTransport>();
        if (transport == null) return;

        transport.SetConnectionData("0.0.0.0", 0);
        transport.UseWebSockets = Protocolo == RelayProtocol.WSS;
    }

    // Unity exige identificarse antes de usar Relay (basta con un login anonimo)
    private async Task<bool> EnsureSignedInAsync()
    {
        try
        {
            // El perfil define QUIEN eres para Unity. Sin esto, el editor y la
            // build del mismo PC comparten identidad y no puedes unirte a tu
            // propia partida ("ya estas conectado"). Si hay una sesion guardada
            // en este dispositivo, se entra en esa cuenta.
            await Cuenta.Preparar(ResolveProfileName());

            // Para jugar online hace falta cuenta (en el editor y en builds de
            // desarrollo vale el anonimo, para las pruebas)
            if (Cuenta.Obligatoria && !Cuenta.Conectada)
            {
                Status = "Inicia sesión en " + Cuenta.Donde + " para jugar online";
                return false;
            }

            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            CurrentProfile = AuthenticationService.Instance.Profile;

            // Licencia: sin el juego en la cuenta no se crea ni se une a partidas
            // (en el editor y builds de desarrollo no hace falta, para las pruebas)
            if (Licencia.Obligatoria)
            {
                string error = await Licencia.Comprobar();
                if (error != null) { Status = error; return false; }
                if (!Licencia.Tiene)
                {
                    Status = "Tu cuenta no tiene Posuying: canjea un código en " + Cuenta.Donde;
                    return false;
                }
            }

            // El ticket viaja con la peticion de conexion: el anfitrion lo comprueba
            SalaEspera.PrepararDatosConexion(Licencia.Obligatoria ? await Licencia.TicketVigente() : "");

            return true;
        }
        catch (System.Exception e)
        {
            Status = "No se pudo conectar con Unity: " + e.Message;
            Debug.LogException(e);
            return false;
        }
    }

    public void CreateOnlineGame() => CreateOnlineGame(new GameConfig { maxPlayers = maxPlayers });

    public async void CreateOnlineGame(GameConfig config)
    {
        if (Busy) return;
        Busy = true;
        JoinCode = "";
        Status = "Conectando con Unity...";

        await EnsureNetworkStoppedAsync();
        FreeLocalPort();

        if (await EnsureSignedInAsync())
        {
            try
            {
                // Sin esto, cualquier cierre en seco anterior nos deja fuera de juego
                await SessionCleanup.PurgeGhostSessionsAsync();

                Status = "Creando partida...";

                var options = new SessionOptions
                {
                    Name = string.IsNullOrWhiteSpace(config.name) ? "Partida" : config.name.Trim(),
                    MaxPlayers = Mathf.Max(2, config.maxPlayers),
                    IsPrivate = config.isPrivate,
                    Type = SessionType
                };
                // Indice de texto 3: el SDK se reserva el 1 y el 2
                options.SessionProperties[PropiedadVersion] = new SessionProperty(
                    Plataforma.VersionRed, VisibilityPropertyOptions.Public, PropertyIndex.String3);

                options.SessionProperties[PropiedadModo] = new SessionProperty(
                    config.arcade ? "arcade" : "historia", VisibilityPropertyOptions.Public);
                ModoArcade.Elegido = config.arcade;   // lo lee al arrancar la red

                if (!string.IsNullOrWhiteSpace(config.password))
                    options.Password = config.password.Trim();

                options = options
                    .WithRelayNetwork(new RelayNetworkOptions(await RegionAsync()))
                    .WithNetworkOptions(RedDeEstaMaquina())
                    .WithHostMigration(new WorldMigrationHandler());

                _session = await MultiplayerService.Instance.CreateSessionAsync(options);
                HookSessionEvents();

                JoinCode = _session.Code;
                Status = config.isPrivate
                    ? "Partida privada creada: pasa el código a tus compañeros"
                    : "Partida creada y visible en la lista";
            }
            catch (System.Exception e)
            {
                HandleNetworkError(e, "Error al crear la partida: ");
            }
        }

        Busy = false;
    }

    // Si Netcode se ha quedado en mal estado, reintentar no sirve de nada:
    // hay que reconstruirlo entero (destruir el NetworkManager y recargar).
    private void HandleNetworkError(System.Exception e, string prefix)
    {
        Debug.LogException(e);

        if (NetworkReset.LooksLikeBrokenNetwork(e.Message))
        {
            Status = "La red se quedo en mal estado: reiniciandola...";
            NetworkReset.HardReset(e.Message);
            return;
        }

        Status = prefix + e.Message;
    }

    // ---------- Buscar partidas ----------

    public async void RefreshSessionList()
    {
        if (Busy) return;
        Busy = true;
        Status = "Buscando partidas...";

        if (await EnsureSignedInAsync())
        {
            try
            {
                var query = new QuerySessionsOptions { Count = 25 };
                query.FilterOptions.Add(new FilterOption(FilterField.StringIndex3, Plataforma.VersionRed, FilterOperation.Equal));
                QuerySessionsResults results = await MultiplayerService.Instance
                    .QuerySessionsAsync(query);

                AvailableSessions = results.Sessions;
                Status = AvailableSessions.Count == 0
                    ? "No hay partidas abiertas ahora mismo"
                    : AvailableSessions.Count + " partida(s) encontradas";
            }
            catch (System.Exception e)
            {
                Status = "No se pudo buscar: " + e.Message;
                Debug.LogException(e);
            }
        }

        Busy = false;
    }

    public async void JoinSessionById(string sessionId, string password = "")
    {
        if (Busy || string.IsNullOrEmpty(sessionId)) return;

        Busy = true;
        Status = "Entrando en la partida...";

        await EnsureNetworkStoppedAsync();
        FreeLocalPort();

        if (await EnsureSignedInAsync())
        {
            try
            {
                // Si seguimos apuntados en una partida vieja, el servidor
                // respondera "conflicto" y el SDK se rompe con un null.
                await SessionCleanup.PurgeGhostSessionsAsync();

                var joinOptions = new JoinSessionOptions()
                    .WithNetworkOptions(RedDeEstaMaquina())
                    .WithHostMigration(new WorldMigrationHandler());

                if (!string.IsNullOrWhiteSpace(password))
                    joinOptions.Password = password.Trim();

                _session = await MultiplayerService.Instance
                    .JoinSessionByIdAsync(sessionId, joinOptions);
                HookSessionEvents();

                JoinCode = _session.Code;
                Status = "Conectado";
            }
            catch (System.Exception e)
            {
                HandleNetworkError(e, "No se pudo entrar: ");
            }
        }

        Busy = false;
    }

    // ---------- Abrir / cerrar la partida (hotjoin) ----------

    public bool IsGameLocked => _session != null && _session.IsLocked;

    public void SetGameLocked(bool locked)
    {
        if (_session is IHostSession host)
        {
            host.IsLocked = locked;
            Status = locked
                ? "Partida cerrada: no puede entrar nadie más"
                : "Partida abierta: se puede entrar sobre la marcha";
        }
    }

    public async void JoinOnlineGame(string code)
    {
        if (Busy) return;

        if (string.IsNullOrWhiteSpace(code))
        {
            Status = "Escribe el código de la partida";
            return;
        }

        Busy = true;
        Status = "Conectando con Unity...";

        await EnsureNetworkStoppedAsync();
        FreeLocalPort();

        if (await EnsureSignedInAsync())
        {
            string cleanCode = code.Trim().ToUpperInvariant();

            try
            {
                await SessionCleanup.PurgeGhostSessionsAsync();

                Status = "Entrando en la partida " + cleanCode + "...";

                // Tambien aqui: cualquiera de los dos puede acabar siendo el host
                var joinOptions = new JoinSessionOptions()
                    .WithNetworkOptions(RedDeEstaMaquina())
                    .WithHostMigration(new WorldMigrationHandler());

                _session = await MultiplayerService.Instance
                    .JoinSessionByCodeAsync(cleanCode, joinOptions);
                HookSessionEvents();

                JoinCode = _session.Code;
                Status = "Conectado";
            }
            catch (SessionException e) when (e.Message.Contains("not found"))
            {
                // El caso mas habitual con diferencia
                Status = "No existe la partida '" + cleanCode + "'.\n" +
                         "Comprueba el código y que el host siga dentro:\n" +
                         "la partida se cierra en cuanto el host sale.";
                Debug.LogWarning("Lobby no encontrado con el código: " + cleanCode);
            }
            catch (System.Exception e)
            {
                HandleNetworkError(e, "No se pudo entrar: ");
            }
        }

        Busy = false;
    }

    public void LeaveOnlineGame()
    {
        if (_session == null) return;
        Salir("Desconectado");
    }

    private async void Salir(string estadoFinal)
    {
        if (_leavingOnPurpose) return;   // doble clic en "Salir"
        _leavingOnPurpose = true;   // que no lo confunda con una caida
        UnhookSessionEvents();

        // Si sale el anfitrion y queda gente, esto dispara la migracion en los
        // demas. Si no queda nadie, la partida se borra en vez de quedar
        // huerfana en la lista.
        try { await CloseSessionAsync(_session); }
        catch (System.Exception e) { Debug.LogException(e); }

        _session = null;
        _anfitrion = null;
        JoinCode = "";
        IsMigrating = false;
        _disconnectedAt = -1f;
        Status = estadoFinal;

        // El SDK ya apaga Netcode al dejar la sesion. Hacerlo tambien nosotros
        // es justo lo que rompia la siguiente conexion.
        _leavingOnPurpose = false;
    }

    public bool HasSession => _session != null;

    // ---------- Avisos de la sesion ----------

    private void HookSessionEvents()
    {
        if (_session == null) return;

        _session.SessionHostChanged += OnHostChanged;
        _session.PlayerHasLeft += OnPlayerLeftSession;
        _session.SessionMigrated += OnSessionMigrated;
        _session.RemovedFromSession += OnRemovedFromSession;
        _session.Deleted += OnSessionDeleted;
    }

    private void UnhookSessionEvents()
    {
        if (_session == null) return;

        _session.SessionHostChanged -= OnHostChanged;
        _session.PlayerHasLeft -= OnPlayerLeftSession;
        _session.SessionMigrated -= OnSessionMigrated;
        _session.RemovedFromSession -= OnRemovedFromSession;
        _session.Deleted -= OnSessionDeleted;
    }

    // Nos han sacado de la sesion (por ejemplo al migrar el host).
    // Hay que soltar la sesion vieja o al intentar volver a entrar Unity dira
    // que ya somos miembros y nos rechazara.
    private void OnRemovedFromSession()
    {
        Debug.Log("Nos han sacado de la sesión: limpiando estado local.");
        ClearSessionState("Te han sacado de la partida");
    }

    private void OnSessionDeleted()
    {
        Debug.Log("La sesión ya no existe: limpiando estado local.");
        ClearSessionState("La partida se ha cerrado");
    }

    // Dejar una partida que TODAVIA nos tiene apuntados.
    //
    // Es distinto de ClearSessionState: alli el servidor ya nos habia sacado y
    // solo quedaba tirar la referencia. Aqui seguimos siendo miembros, asi que
    // hay que avisar a Unity o quedaremos como jugadores fantasma y no nos
    // dejara entrar en ninguna otra partida.
    private async void AbandonSession(string message)
    {
        var leaving = _session;
        UnhookSessionEvents();
        ClearSessionState(message);

        if (leaving == null) return;

        try { await leaving.LeaveAsync(); }
        catch (System.Exception e)
        {
            Debug.LogWarning("No se pudo salir limpiamente: " + e.Message);

            // Ultimo recurso: sacarnos por el servicio de lobbies, que no
            // necesita que la sesion local siga viva.
            await SessionCleanup.PurgeGhostSessionsAsync();
        }
    }

    private async void ClearSessionState(string message)
    {
        UnhookSessionEvents();

        _session = null;
        _anfitrion = null;
        JoinCode = "";
        IsMigrating = false;
        Busy = false;
        _disconnectedAt = -1f;
        Status = message;

        // Nos han sacado: el SDK ya ha desmontado la red por su cuenta.
        // No tocamos NetworkManager para no romper la siguiente conexion.
        await Task.Yield();
    }

    // Al cambiar de anfitrion la conexion se rehace: todos salen y vuelven a entrar.
    // No es un fallo, pero sin avisar parece que el juego se ha colgado.
    private void OnHostChanged(string hostId)
    {
        bool soyYo = _session != null && _session.CurrentPlayer != null && _session.CurrentPlayer.Id == hostId;
        Debug.Log("[Red] Cambia el anfitrión: " + (soyYo ? "ahora soy yo" : "ahora es otro"));

        var nm = NetworkManager.Singleton;
        if (soyYo && nm != null && nm.IsServer && nm.IsListening) return;   // ya lo era

        if (_anfitrion != null && _anfitrion != hostId) Notifications.Show(NombreDe(_anfitrion) + " ha salido de la partida");
        Notifications.Show(soyYo ? "Ahora el anfitrión eres tú" : NombreDe(hostId) + " es ahora el anfitrión");
        if (soyYo && WorldRestorer.Instance != null) WorldRestorer.Instance.UsarCopia();
        IsMigrating = true;
        _migrationStart = Time.time;
        // Si el anfitrion se ha colgado, su conexion aun parece viva: no dar el cambio por
        // hecho hasta que esa se corte y llegue la nueva
        _redCaida = nm == null || !nm.IsConnectedClient;
        Status = "Cambiando de anfitrión...";
    }

    // El SDK ya ha rehecho la red: si estamos conectados, es con el anfitrion nuevo
    private void OnSessionMigrated()
    {
        Debug.Log("[Red] Conexión rehecha con el anfitrión nuevo");
        _redCaida = true;
    }

    // ---------- Vigilancia de la conexion ----------

    void Awake() => _instancia = this;

    void Start()
    {
        Application.wantsToQuit += OnWantsToQuit;

        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        nm.OnClientDisconnectCallback += OnNetcodeDisconnect;
        nm.OnTransportFailure += OnTransportFailure;
    }

    void OnDestroy()
    {
        if (_instancia == this) _instancia = null;
        Application.wantsToQuit -= OnWantsToQuit;

        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        nm.OnClientDisconnectCallback -= OnNetcodeDisconnect;
        nm.OnTransportFailure -= OnTransportFailure;
    }

    // ---------- Salir del juego sin dejar rastro ----------

    private bool _readyToQuit;

    // Cerrar el juego estando en una partida es lo que nos convertia en
    // jugadores fantasma. Aqui frenamos el cierre (devolviendo false),
    // avisamos a Unity de que salimos, y despues ya cerramos de verdad.
    //
    // Funciona con Alt+F4 y con la X de la ventana. Un cuelgue o un corte de
    // luz se lo salta, claro: para eso esta la limpieza al volver a entrar.
    private bool OnWantsToQuit()
    {
        if (_readyToQuit || _session == null) return true;

        LeaveThenQuitAsync();
        return false;
    }

    private async void LeaveThenQuitAsync()
    {
        Status = "Cerrando la partida...";
        _leavingOnPurpose = true;
        UnhookSessionEvents();

        var leaving = _session;
        _session = null;

        try
        {
            // Con tope de tiempo: si el servidor no responde, preferimos que el
            // juego cierre a que se quede colgado sin poder hacer nada.
            var timeout = Task.Delay(4000);
            if (await Task.WhenAny(CloseSessionAsync(leaving), timeout) == timeout)
                Debug.LogWarning("Se agoto el tiempo al cerrar la partida.");
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Error al cerrar la partida al salir: " + e.Message);
        }

        _readyToQuit = true;
        Application.Quit();
    }

    // Cerrar bien una partida en la que seguimos dentro.
    //
    // Si somos el anfitrion y no queda nadie mas, hay que BORRARLA. Con solo
    // salir, el lobby no muere: se queda huerfano esperando un anfitrion que ya
    // no va a volver, y sigue apareciendo en la lista de partidas de todos.
    private async Task CloseSessionAsync(ISession session)
    {
        if (session == null) return;

        bool aloneAsHost = session.IsHost && session.PlayerCount <= 1;

        if (aloneAsHost && session is IHostSession host)
        {
            try
            {
                await host.DeleteAsync();
                Debug.Log("Partida borrada: no quedaba nadie más dentro.");
                return;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("No se pudo borrar la partida: " + e.Message);
            }
        }

        // Hay mas gente: que siga sin nosotros. Se les manda la partida tal y como esta y se
        // le da un momento a llegar (sin Task.Delay: en el navegador no siempre vuelve)
        if (session.IsHost && WorldRestorer.Instance != null)
        {
            WorldRestorer.Instance.Repartir();
            float fin = Time.realtimeSinceStartup + 0.3f;
            while (Time.realtimeSinceStartup < fin) await Awaitable.NextFrameAsync();
        }
        await session.LeaveAsync();
    }

    private void OnNetcodeDisconnect(ulong clientId)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        // Si seguimos dentro es que se fue OTRO jugador: no es asunto nuestro
        if (nm.IsServer || nm.IsConnectedClient) return;

        // Rechazados por el anfitrion (otra version, sin licencia, cuenta repetida...):
        // no tiene sentido esperar a reconectar
        string motivo = nm.DisconnectReason;
        if (!string.IsNullOrEmpty(motivo) && ((motivo.Contains("versión") || motivo.Contains("version")) || motivo.StartsWith("No puedes entrar") ||
                                              motivo.StartsWith("No se pudo comprobar tu licencia") ||
                                              motivo.StartsWith("Has entrado con tu cuenta")))
        {
            Notifications.Show(motivo);
            SalirConMotivo(motivo);
            return;
        }

        BeginReconnectWatch();
    }

    // Sale de la partida dejando el motivo a la vista (con LeaveOnlineGame a secas,
    // el "Desconectado" del final borraba al instante el motivo del rechazo)
    private void SalirConMotivo(string motivo)
    {
        Status = motivo;
        if (_session != null) Salir(motivo);
    }

    private void OnTransportFailure() => BeginReconnectWatch();

    private void BeginReconnectWatch()
    {
        if (_leavingOnPurpose || _session == null) return;   // salida voluntaria: normal
        if (_disconnectedAt >= 0f) return;                   // ya estabamos vigilando

        _disconnectedAt = Time.time;
        Status = "Conexión perdida: intentando volver...";
    }

    // El ticket de licencia dura 30 min. Si cambia el anfitrion, todos vuelven a
    // pedir entrar con el ticket guardado: se mira cada minuto (sin llamar al servidor)
    // y se renueva cuando le quedan menos de 6, para que siempre valga.
    private float _proximoTicket;

    private async void RenovarTicket()
    {
        try { SalaEspera.PrepararDatosConexion(await Licencia.TicketVigente()); }
        catch (System.Exception e) { Debug.LogWarning("[Licencia] " + e.Message); }
    }

    void Update()
    {
        if (_session != null && Licencia.Obligatoria && Licencia.Tiene && Time.unscaledTime > _proximoTicket)
        {
            _proximoTicket = Time.unscaledTime + 60f;
            RenovarTicket();
        }

        var nm = NetworkManager.Singleton;
        bool backInGame = nm != null && (nm.IsConnectedClient || (nm.IsServer && nm.IsListening));

        if (_session != null && backInGame && SalaEspera.Instance != null && SalaEspera.Instance.IsSpawned)
        {
            _partidaVista = _session.Id;
            if (!IsMigrating && Time.unscaledTime >= _proximosNombres) ApuntarNombres();
        }

        // 1) Cambio de anfitrion en curso
        if (IsMigrating)
        {
            if (!backInGame) _redCaida = true;

            if (backInGame && _redCaida)
            {
                IsMigrating = false;
                _disconnectedAt = -1f;
                _ultimoCambio = Time.unscaledTime;
                Status = "Reconectado";
                Notifications.Show("Reconectado a la partida");
            }
            else if (Time.time - _migrationStart > MigrationTimeout)
            {
                IsMigrating = false;

                // OJO: aqui no nos ha echado nadie, solo hemos tardado demasiado.
                // Si soltamos la sesion sin abandonarla, seguimos apuntados en
                // ella y no podremos entrar en ninguna otra.
                AbandonSession("No se pudo reconectar tras el cambio de anfitrión");
            }
            return;
        }

        // 2) Nos hemos quedado sin conexion sin que sea una migracion
        if (_disconnectedAt < 0f) return;

        if (backInGame)
        {
            _disconnectedAt = -1f;   // volvio sola
            Status = "Reconectado";
            return;
        }

        if (Time.time - _disconnectedAt > ReconnectGrace)
        {
            _disconnectedAt = -1f;
            Notifications.Show("Se ha perdido la conexión con la partida");

            // Igual que en la migracion: nadie nos ha echado, asi que hay que
            // salir de verdad y no limitarse a olvidar la sesion.
            AbandonSession("Se ha perdido la conexión");
        }
    }

    private void OnPlayerLeftSession(string playerId)
    {
        // El aviso normal de salida lo da PlayerName al desaparecer su personaje.
        // Aqui solo cubrimos el caso de que se fuera sin llegar a aparecer.
        Debug.Log("Ha salido de la sesión el jugador " + playerId);
    }

    // El id de sesion es el mismo que guarda PersistentPlayerId, asi que
    // podemos traducirlo al nombre visible del jugador.
    private void ApuntarNombres()
    {
        _proximosNombres = Time.unscaledTime + 1f;
        _anfitrion = _session.Host;
        foreach (var player in NetworkPlayer.AllPlayers)
        {
            var id = player != null ? player.GetComponent<PersistentPlayerId>() : null;
            var nombre = player != null ? player.GetComponent<PlayerName>() : null;
            if (id != null && nombre != null && !string.IsNullOrEmpty(id.Id)) _nombres[id.Id] = nombre.Name;
        }
    }

    private string NombreDe(string sessionPlayerId) =>
        _nombres.TryGetValue(sessionPlayerId, out string nombre) ? nombre : "Otro jugador";

    // Elige el perfil por orden de prioridad:
    //   1) argumento de arranque  -profile <nombre>   (para lanzar 2 builds a la vez)
    //   2) el campo del Inspector
    //   3) automatico: el editor y la build usan perfiles distintos
    public string ResolveProfileName()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-profile")
                return Sanitize(args[i + 1]);
        }

        if (!string.IsNullOrWhiteSpace(profileName))
            return Sanitize(profileName);

        return Application.isEditor ? "editor" : "build";
    }

    // Unity solo admite letras, numeros, guion y guion bajo (maximo 30 caracteres)
    private string Sanitize(string raw)
    {
        var clean = new System.Text.StringBuilder();

        foreach (char c in raw)
        {
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
                clean.Append(c);

            if (clean.Length >= 30) break;
        }

        return clean.ToString();
    }
}
