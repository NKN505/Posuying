using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

// Controla el menu DENTRO de la partida (tecla Escape): cuando esta abierto y
// la desconexion. El menu en si lo dibuja MainMenuUI, igual que el de inicio,
// para que los dos tengan el mismo aspecto; aqui solo queda el aviso de la
// esquina y el cartel de cambio de anfitrion.
//
// Este script tambien manda sobre el cursor y sobre si el jugador puede moverse.
public class NetworkUI : MonoBehaviour
{
    [Header("Conexion local (pruebas en el mismo PC, sin Relay)")]
    public string joinIp = "127.0.0.1";
    public ushort port = 7777;

    [Header("Referencias")]
    public OnlineSession onlineSession;

    [Header("Teclas")]
    public KeyCode menuKey = KeyCode.Escape;
    public KeyCode hostKey = KeyCode.F1;
    public KeyCode clientKey = KeyCode.F2;

    // Lo consulta PlayerController para no moverse mientras el menu esta abierto
    public static bool MenuOpen { get; private set; }

    private const float ReferenceHeight = 1080f;

    private bool _menuOpen = true;
    private bool _wasConnected = false;

    void Awake()
    {
        _instance = this;
        if (onlineSession == null)
            onlineSession = GetComponent<OnlineSession>();
    }

    void Update()
    {
        bool connected = IsConnected();

        if (!connected)
        {
            // Fuera de partida manda el menu principal: cursor libre
            _menuOpen = true;

            // Volviendo a la partida tras un corte o un cambio de anfitrion: Escape se rinde
            if (onlineSession != null && onlineSession.Reconectando)
            {
                if (Input.GetKeyDown(menuKey) || Controles.BotonPulsado(BotonMando.Este)) onlineSession.LeaveOnlineGame();
            }
            // Atajos de partida local para pruebas rapidas en un mismo PC
            else if (Input.GetKeyDown(hostKey)) StartHost();
            else if (Input.GetKeyDown(clientKey)) StartClient();
        }
        else
        {
            if (!_wasConnected) _menuOpen = false;   // al entrar, a jugar

            // Con las opciones abiertas, Escape las cierra en vez de volver al juego
            // Escape cierra antes el chat o cancela la eleccion de una tecla: ahi no es "abrir el menu"
            // (en el mando la pausa es el boton Start/Options, fijo)
            // En movil: el boton de pausa en pantalla o el boton "atras" del sistema (llega como Escape)
            bool pausa = Input.GetKeyDown(menuKey) || Controles.BotonPulsado(BotonMando.Start) || ControlesTactiles.PausaPulsada ||
                         (_menuOpen && Controles.BotonPulsado(BotonMando.Este));   // B: atras
            // Con el inventario abierto, Escape cierra el inventario (lo hace InventoryPanel)
            if (pausa && !UIState.ChatOpen && !MainMenuUI.CapturingKey && !InventoryPanel.CapturaEscape)
            {
                if (MainMenuUI.Instance != null && MainMenuUI.Instance.OptionsOverlayOpen)
                    MainMenuUI.Instance.CloseOptionsOverlay();
                // En la sala, con la taquilla abierta, Escape la cierra
                else if (MainMenuUI.Instance != null && MainMenuUI.Instance.TaquillaAbierta && !_menuOpen)
                    MainMenuUI.Instance.CerrarTaquilla();
                else if (MainMenuUI.Instance != null && MainMenuUI.Instance.TwitchAbierto && !_menuOpen)
                    MainMenuUI.Instance.CerrarTwitch();
                else
                    _menuOpen = !_menuOpen;
            }
        }

        _wasConnected = connected;
        MenuOpen = _menuOpen;
        UIState.NetMenuOpen = _menuOpen;

        // Con los dedos no hay cursor que encerrar (y en el navegador bloquearlo pide permiso al usuario)
        // En la pantalla de derrota hacen falta los botones
        bool derrota = connected && SalaEspera.EnJuego && MatchManager.Instance != null && MatchManager.Instance.MatchOver;
        bool freeCursor = UIState.BlocksGameplay || Plataforma.Tactil || derrota;
        Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = freeCursor;
    }

    void OnGUI()
    {
        bool migrating = onlineSession != null && onlineSession.Reconectando;

        // Fuera de partida no dibujamos nada: se ve el menu principal
        if (!IsConnected() && !migrating) return;

        Matrix4x4 previousMatrix = GUI.matrix;
        float scale = Screen.height / ReferenceHeight;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

        if (migrating) DrawMigrationBanner();
        else DrawInGame();

        GUI.matrix = previousMatrix;
    }

    // Cartel a media pantalla mientras se rehace la conexion
    private void DrawMigrationBanner()
    {
        float w = 1100f;
        float h = 120f;
        float x = (ReferenceHeight * ((float)Screen.width / Screen.height) - w) / 2f;
        float y = ReferenceHeight / 2f - h / 2f;

        EstiloHud.FranjaGui(new Rect(x, y, w, h), 1.2f);
        EstiloHud.Etiqueta(new Rect(x, y + 14f, w, 54f), onlineSession.IsMigrating ? "CAMBIANDO DE ANFITRIÓN" : "SE HA CORTADO LA CONEXIÓN",
                           EstiloHud.Gui(42, TextAnchor.MiddleCenter), EstiloHud.Texto);
        string salir = Plataforma.Tactil ? "" : "      " + (Controles.UsandoMando ? Controles.NombreBoton(BotonMando.Este) : "Esc") + "  volver al menú";
        EstiloHud.Etiqueta(new Rect(x, y + 72f, w, 30f), "Volviendo a la partida..." + salir, EstiloHud.Gui(20, TextAnchor.MiddleCenter, false), EstiloHud.Suave);
    }

    private void DrawInGame()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        // Con las opciones abiertas manda esa pantalla: aqui no dibujamos nada
        if (MainMenuUI.Instance != null && MainMenuUI.Instance.OptionsOverlayOpen) return;

        if (!_menuOpen)
        {
            if (UIState.SalaAbierta) return;   // en la sala de espera, pantalla limpia

            if (MatchManager.Instance != null && MatchManager.Instance.MatchOver) return;
            string hint = Plataforma.Tactil ? "" : (Controles.UsandoMando ? Controles.NombreBoton(BotonMando.Start) : "Esc") + "  MENÚ";
            if (onlineSession != null && !string.IsNullOrEmpty(onlineSession.JoinCode) && !ModoTwitch.Activo)   // en un directo, no
                hint += (hint.Length > 0 ? "      " : "") + "CÓDIGO  " + onlineSession.JoinCode;

            EstiloHud.Etiqueta(new Rect(20f, 14f, 500f, 20f), hint, EstiloHud.Gui(13, TextAnchor.MiddleLeft), EstiloHud.Tenue);
            return;
        }

        // El menu de pausa lo dibuja MainMenuUI, con el mismo aspecto que el de inicio
    }

    // ---------- Lo que usa el menu de pausa de MainMenuUI ----------

    private static NetworkUI _instance;

    public static void CloseMenu()
    {
        if (_instance != null) _instance._menuOpen = false;
    }

    public static void LeaveGame()
    {
        if (_instance != null) _instance.Disconnect();
    }

    private void Disconnect()
    {
        if (onlineSession != null && onlineSession.HasSession)
            onlineSession.LeaveOnlineGame();   // cierra tambien la sesion de Relay
        else
            NetworkManager.Singleton.Shutdown();
    }

    // ---------- Partida local por IP (solo para pruebas en un mismo PC) ----------

    private void StartHost()
    {
        ApplyConnectionData();
        if (!NetworkManager.Singleton.StartHost())
            Debug.LogError("No se pudo crear la partida local");
    }

    private void StartClient()
    {
        ApplyConnectionData();
        if (!NetworkManager.Singleton.StartClient())
            Debug.LogError("No se pudo iniciar el cliente local");
    }

    private void ApplyConnectionData()
    {
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport == null) return;
        transport.SetConnectionData(joinIp, port);
        // La partida local (por IP) va directa, sin Relay: ahi no hacen falta WebSockets
        transport.UseWebSockets = false;
    }

    private bool IsConnected()
    {
        var nm = NetworkManager.Singleton;
        return nm != null && (nm.IsClient || nm.IsServer);
    }
}
